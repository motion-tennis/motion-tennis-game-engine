#!/usr/bin/env python3
"""Pi-side motion.v04 UDP simulator for Unity; no hardware, clock maps or TCP.

Uses a pinned copy of the physics repository's Protobuf schema, not the former
motion.unity.v04 TCP contract. F/G/K/L still decide the local practice's contacts.
"""
import argparse
import collections
import hashlib
import pathlib
import secrets
import select
import socket
import sys
import time

from motion_profiles import MOTIONS, _mul, sample_motion

ROOT = pathlib.Path(__file__).resolve().parents[2]
SCHEMA = pathlib.Path(__file__).resolve().parent / "contract" / "physics" / "motion_v04.proto"
SCHEMA_SHA256 = "66b54f4cc7755f1e39bb2f514c3cce7af0fce0b664e036d18bfb851e1cf264de"
EXPIRY_S = 0.040
SHOULDER_ABOVE_HIPS_M = 0.50  # Synthetic art reference, not a measured body calibration.


def load_protocol():
    schema = SCHEMA
    if not schema.is_file():
        raise RuntimeError(f"Pinned physics schema missing: {schema}")
    digest = hashlib.sha256(schema.read_bytes().replace(b"\r\n", b"\n")).hexdigest()
    if digest != SCHEMA_SHA256:
        raise RuntimeError("Physics schema changed. Review Unity's PhysicsCodec before using this mock.")
    from protobuf_runtime import load_motion_v04
    return load_motion_v04(schema)


def synthetic_input(pb, session, boot, controller, slot, sample_id, now_us, seconds, mode, speed, right_hand, imu_only):
    env = pb.Envelope(major=0, minor=4, sender_session_id=session)
    ri = env.racket_input
    ri.identity.run_id = 1
    ri.identity.pi_session_id = session
    ri.identity.controller_id = controller
    ri.identity.controller_boot_session = boot
    ri.identity.request_sequence = sample_id
    ri.identity.sample_id = sample_id
    ri.identity.player_slot = slot
    ri.identity.association_version = 1
    ri.identity.calibration_id = 1
    ri.imu_source_time_us = now_us  # Synthetic shared clock, never a claim about a real ESP32.
    ri.capture_pi_us = now_us
    ri.fusion_pi_us = now_us
    ri.camera_frame_id = 0 if imu_only else 1 + int(seconds * 30)
    ri.camera_person_id = 0 if imu_only else slot
    motion = sample_motion(mode, seconds, slot, right_hand, speed)
    # The old editable art trajectory is hip-relative. Wire now sends the GRIP
    # relative to shoulders; do not send its string-bed-centre field.
    ri.grip_position_m.x = motion.grip[0]
    ri.grip_position_m.y = motion.grip[1] - SHOULDER_ABOVE_HIPS_M
    ri.grip_position_m.z = motion.grip[2]
    ri.position_valid = not imu_only
    ri.depth_measured = False
    # Old art pose: +Y shaft. Pi integration-test sensor: +X shaft.
    # Sensor -> old pose is +90 degrees about Z; Unity uses the inverse mounting.
    q = _mul(motion.orientation, (0.0, 0.0, 2 ** -0.5, 2 ** -0.5))
    ri.orientation.x, ri.orientation.y, ri.orientation.z, ri.orientation.w = q
    ri.orientation_valid = True
    ri.angular_velocity_rad_s.x, ri.angular_velocity_rad_s.y, ri.angular_velocity_rad_s.z = motion.angular_velocity
    ri.linear_velocity_valid = False
    ri.quality = pb.QUALITY_IMU_ONLY if imu_only else pb.QUALITY_GOOD
    # Physics proposal has one general raised-racket observation, not toss/overhead kinds.
    phase = seconds % 10
    if slot == 1 and 2 <= phase < 2.15:
        ri.serve_candidate = True
        ri.gesture_id = 1 + int(seconds // 10)
        ri.serve_onset_pi_us = now_us - int((phase - 2) * 1e6)
    return env


class UdpPiMock:
    def __init__(self, pb, args):
        self.pb, self.args = pb, args
        self.session = secrets.randbelow((1 << 56) - 1) + 1
        self.boots = [secrets.randbelow((1 << 56) - 1) + 1 for _ in range(4)]
        self.sequence = 0
        self.samples = [0] * 4
        self.pending, self.expired = {}, {}
        self.stats = collections.Counter()
        self.unity_session = 0

    def send(self, sock, target, env):
        self.sequence += 1
        env.message_seq = self.sequence
        data = env.SerializeToString(deterministic=True)
        if len(data) > 1200:
            raise RuntimeError("Datagram exceeds physics contract's 1200-byte maximum.")
        sock.sendto(data, target)

    def inputs(self, sock, target, now, seconds):
        for i, controller in enumerate(self.args.ids):
            self.samples[i] += 1
            env = synthetic_input(self.pb, self.session, self.boots[i], controller, i + 1,
                                  self.samples[i], int(now * 1e6), seconds, self.args.motion,
                                  self.args.motion_speed, self.args.hands[i] == "R", self.args.imu_only)
            self.send(sock, target, env)
            identity = env.racket_input.identity
            key = (controller, self.boots[i], self.samples[i])
            self.pending[key] = (now, identity.SerializeToString(deterministic=True), env.racket_input.gesture_id)
            self.stats["sent"] += 1

    def status(self, sock, target, now):
        env = self.pb.Envelope(major=0, minor=4, sender_session_id=self.session)
        s = env.pi_status
        s.pi_session_id, s.pi_time_us = self.session, int(now * 1e6)
        s.camera_connected = not self.args.imu_only
        for slot, controller in enumerate(self.args.ids, 1):
            c = s.controllers.add()
            c.controller_id, c.player_slot, c.connected = controller, slot, True
            c.samples_per_s = self.args.rate
        s.inputs_sent = self.stats["sent"]
        s.results_accepted = self.stats["accepted"]
        s.timeouts = self.stats["timeouts"]
        s.results_rejected = self.stats["invalid"] + self.stats["late"]
        # No ESP32 exists, so neither feedback_routed nor replies_sent is fabricated.
        self.send(sock, target, env)

    def result(self, data, now):
        try:
            if len(data) > 1200:
                raise ValueError("Oversized result")
            env = self.pb.Envelope()
            env.ParseFromString(data)
            if env.major != 0 or env.minor != 4 or env.WhichOneof("body") != "input_result":
                raise ValueError("Expected motion.v04 InputResult")
            r = env.input_result
            if not r.unity_session_id or env.sender_session_id != r.unity_session_id:
                raise ValueError("Unity session mismatch")
            key = (r.identity.controller_id, r.identity.controller_boot_session, r.identity.request_sequence)
            record = self.pending.get(key)
            if record is None:
                self.stats["late" if key in self.expired else "unknown"] += 1
                return
            sent, identity, gesture = record
            if (r.identity.SerializeToString(deterministic=True) != identity or r.gesture_id != gesture
                    or r.disposition not in (1, 2, 3, 4, 5) or not r.unity_tick):
                raise ValueError("Input correlation/result invalid")
            if r.disposition != self.pb.HIT and (r.contact_id or r.contact_tick):
                raise ValueError("Non-hit with contact fields")
            if r.feedback_eligible and r.disposition not in (self.pb.HIT, self.pb.COMPLETED_MISS):
                raise ValueError("Technical/no-contact result cannot request a cue")
            del self.pending[key]
            if now - sent >= EXPIRY_S:
                self.stats["late"] += 1
                return
            self.unity_session = r.unity_session_id
            self.stats["accepted"] += 1
            self.stats[f"disposition_{r.disposition}"] += 1
            if r.feedback_eligible:
                self.stats["cue_requests"] += 1  # Diagnostic only, never electrical feedback.
        except Exception as error:
            self.stats["invalid"] += 1
            self.stats["last_error"] = str(error)

    def expire(self, now):
        for key, record in list(self.pending.items()):
            if now - record[0] >= EXPIRY_S:
                self.pending.pop(key)
                self.expired[key] = now
                self.stats["timeouts"] += 1
        for key, expired_at in list(self.expired.items()):
            if now - expired_at > 2:
                self.expired.pop(key)

    def run(self):
        target = (socket.gethostbyname(self.args.host), self.args.unity_port)
        with socket.socket(socket.AF_INET, socket.SOCK_DGRAM) as sock:
            # One bound socket, as in pi_node: receive InputResult on 41051.
            sock.bind((self.args.bind, self.args.pi_port))
            sock.setblocking(False)
            start = time.monotonic()
            next_input, next_status, next_print = start, start, start
            print("PI MOCK / PHYSICS UDP motion.v04 / synthetic inputs / no hardware", flush=True)
            print(f"Unity {target[0]}:{target[1]} / Pi result port {self.args.pi_port} / session={self.session}", flush=True)
            print(f"MOTION {self.args.motion}, speed={self.args.motion_speed:g} / ids={self.args.ids} / hands={self.args.hands}", flush=True)
            print("40 ms result cutoff; late work is counted. Poses keep streaming. Ball contacts remain F/G/K/L.", flush=True)
            try:
                while not self.args.duration_s or time.monotonic() - start < self.args.duration_s:
                    now = time.monotonic()
                    if now >= next_input:
                        self.inputs(sock, target, now, now - start)
                        # Do not burst old captures after a scheduler gap.
                        next_input += 1 / self.args.rate
                        if next_input < now:
                            self.stats["skipped_releases"] += max(1, int((now - next_input) * self.args.rate))
                            next_input = now + 1 / self.args.rate
                    if now >= next_status:
                        self.status(sock, target, now)
                        next_status = now + .1
                    if now >= next_print:
                        print("MOCK UDP " + str(dict(self.stats)) + f" pending={len(self.pending)} / Unity session={self.unity_session}", flush=True)
                        next_print = now + 2
                    self.expire(now)
                    wait = max(0, min(.002, next_input - time.monotonic()))
                    readable, _, _ = select.select([sock], [], [], wait)
                    if readable:
                        for _ in range(256):
                            try:
                                data, source = sock.recvfrom(2048)
                            except BlockingIOError:
                                break
                            except ConnectionResetError:
                                self.stats["unity_unavailable"] += 1
                                break
                            if source == target:
                                self.result(data, time.monotonic())
                            else:
                                self.stats["foreign"] += 1
            except KeyboardInterrupt:
                pass
            finally:
                print("MOCK UDP stopped / " + str(dict(self.stats)), flush=True)


def parse_args(argv=None):
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--host", default="127.0.0.1", help="Unity IPv4/hostname")
    parser.add_argument("--unity-port", type=int, default=41050)
    parser.add_argument("--pi-port", type=int, default=41051)
    parser.add_argument("--bind", default="0.0.0.0")
    parser.add_argument("--ids", default="1,2,3,4", help="four distinct IDs, in A1/A2/B1/B2 order")
    parser.add_argument("--hands", default="R,R,R,R", help="four R/L values; match Unity's visual hands")
    parser.add_argument("--motion", choices=MOTIONS, default="cycle")
    parser.add_argument("--motion-speed", type=float, default=1.0)
    parser.add_argument("--rate", type=float, default=200.0)
    parser.add_argument("--imu-only", action="store_true")
    parser.add_argument("--duration-s", type=float, default=0.0)
    parser.add_argument("--reconnect", action="store_true", help="compatibility flag; UDP already keeps sending while Unity starts")
    args = parser.parse_args(argv)
    try:
        args.ids = [int(value) for value in args.ids.split(",")]
        args.hands = [value.strip().upper() for value in args.hands.split(",")]
    except ValueError:
        parser.error("--ids must contain four integer controller IDs")
    if len(args.ids) != 4 or len(set(args.ids)) != 4 or any(not 1 <= value <= 255 for value in args.ids):
        parser.error("--ids must contain four distinct IDs in 1..255")
    if len(args.hands) != 4 or any(value not in ("R", "L") for value in args.hands):
        parser.error("--hands requires four comma-separated R/L values")
    if not .25 <= args.motion_speed <= 2 or not 1 <= args.rate <= 200 or not args.duration_s >= 0:
        parser.error("motion-speed must be .25..2, rate 1..200, duration-s nonnegative")
    if not 1 <= args.unity_port <= 65535 or not 1 <= args.pi_port <= 65535:
        parser.error("UDP ports must be in 1..65535")
    return args


def main():
    args = parse_args()
    try:
        UdpPiMock(load_protocol(), args).run()
    except (RuntimeError, OSError) as error:
        raise SystemExit(f"MOCK UDP stopped: {error}") from error


if __name__ == "__main__":
    main()
