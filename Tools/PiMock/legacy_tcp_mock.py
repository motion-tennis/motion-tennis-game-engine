"""Synthetic Pi endpoint for the pinned 0.4 contract. Standard library only; no hardware."""
import argparse
import asyncio
import collections
import contextlib
import math
import struct
import time
import uuid

from wire import SCHEMA, CONTRACT, body_of, decode, encode, frame, validate_envelope, verify_contract
from motion_profiles import MOTIONS, sample_motion


def now_us():
    return time.monotonic_ns() // 1000


def motion_speed(value):
    try: speed=float(value)
    except ValueError: raise argparse.ArgumentTypeError("Motion speed must be a number from 0.25 to 2.0") from None
    if not math.isfinite(speed) or not .25<=speed<=2:
        raise argparse.ArgumentTypeError("Motion speed must be finite and between 0.25 and 2.0")
    return speed


class Connection:
    def __init__(self, owner, channel, reader, writer):
        self.owner, self.channel, self.reader, self.writer = owner, channel, reader, writer
        self.queue = asyncio.Queue(maxsize=16 if channel == "control" else 4)
        self.outstanding = 0
        self.pending_status = None
        self.closed = False
        self.last_received = now_us()
        self.sender = asyncio.create_task(self.send_loop())

    async def wait_budget(self, awaitable, timeout, label):
        if self.channel != "data" or not getattr(self.owner,"timing_warnings_only",False):
            return await asyncio.wait_for(awaitable, timeout)
        # A soft timeout must not cancel a partially completed read/drain and restart
        # it from a new prefix or resend a frame. Keep exactly the same task alive.
        task = asyncio.create_task(awaitable)
        started = now_us(); warned = False
        try:
            try:
                result = await asyncio.wait_for(asyncio.shield(task), timeout)
            except asyncio.TimeoutError:
                warned = True
                self.owner.warn(f"{label} exceeded 50 ms; continuing the same operation")
                result = await task
            if not warned and now_us()-started >= int(timeout*1_000_000):
                self.owner.warn(f"{label} completed after 50 ms")
            return result
        finally:
            if not task.done():
                task.cancel()
                await asyncio.gather(task,return_exceptions=True)

    def send(self, name, body):
        if self.closed:
            raise ConnectionError(f"{self.channel} is closed")
        if name == "device_status" and self.pending_status is not None:
            self.pending_status[1], self.pending_status[2] = body, now_us()
            return
        full = self.outstanding >= self.queue.maxsize
        if full and name == "heartbeat":
            self.owner.counts["control_heartbeats_skipped"] += 1
            return
        if full:
            raise ConnectionError(f"MOCK {self.channel} transmit queue overload; no old frame was dropped")
        item = [name, body, now_us()]
        if name == "device_status": self.pending_status = item
        self.queue.put_nowait(item)
        self.outstanding += 1

    async def send_loop(self):
        try:
            while not self.closed:
                name, body, queued = await self.queue.get()
                if name == "device_status": self.pending_status = None
                try:
                    stamp = now_us()
                    if self.channel == "data" and stamp-queued > 50_000:
                        if not self.owner.timing_warnings_only: raise ConnectionError("Queued MOCK data expired")
                        self.owner.warn("Queued MOCK data exceeded 50 ms; preserving original captures")
                    self.owner.tx[self.channel] += 1
                    if name == "clock_request":
                        body = dict(body, pi_send_us=stamp)
                        self.owner.exchanges[body["exchange_id"]] = stamp
                    message = dict(minor=4, sender_id=100, sender_session_id=self.owner.session,
                                   message_seq=self.owner.tx[self.channel], sent_time_us=stamp,
                                   clock_id=1, run_id=self.owner.run_id)
                    if name != "hello": message["game_session_id"] = self.owner.game
                    message[name] = body
                    self.writer.write(frame(message))
                    await self.wait_budget(self.writer.drain(), .05 if self.channel == "data" else 1.0, "Data write/drain")
                finally:
                    self.outstanding -= 1
        except asyncio.CancelledError:
            pass
        except Exception as error:
            print(f"MOCK {self.channel} writer stopped: {error}", flush=True)
            await self.close()

    async def read(self):
        first = await self.reader.readexactly(1)
        timeout = .05 if self.channel == "data" else 1.0
        async def remainder():
            prefix = first + await self.reader.readexactly(3)
            length = struct.unpack(">I", prefix)[0]
            if not 1 <= length <= 8192: raise ValueError("Invalid frame length; close without resynchronization")
            return await self.reader.readexactly(length)
        raw = await self.wait_budget(remainder(), timeout, "Data frame assembly")
        received = now_us()
        envelope = decode("Envelope", raw)
        name, body = validate_envelope(envelope, self.channel, "unity")
        if envelope["run_id"] != self.owner.run_id: raise ValueError("Wrong run ID")
        previous = self.owner.rx[self.channel]
        if name == "hello_result" and self.channel == "control" and envelope["sender_session_id"] != self.owner.unity_session:
            previous = 0
        if envelope["message_seq"] <= previous: raise ValueError("Unity sequence restarted/replayed")
        self.owner.rx[self.channel] = envelope["message_seq"]
        if name != "hello_result":
            if envelope["sender_session_id"] != self.owner.unity_session or envelope["game_session_id"] != self.owner.game or envelope["clock_id"] != self.owner.unity_clock or envelope["sender_id"] != self.owner.unity_node:
                raise ValueError("Unity source/game fence changed")
        self.last_received = received
        return envelope, name, body, received

    async def close(self):
        if self.closed: return
        self.closed = True
        self.writer.close()
        if asyncio.current_task() != self.sender: self.sender.cancel()
        with contextlib.suppress(Exception): await asyncio.wait_for(self.writer.wait_closed(),1.0)


class PiMock:
    def __init__(self, args):
        self.args = args
        self.timing_warnings_only = not getattr(args,"strict_timing",False)
        self.last_warning = ""
        self.last_warning_print = 0
        self.run_id = uuid.UUID(args.run_id).bytes_le
        self.session = uuid.uuid4().bytes
        self.tracker = uuid.uuid4().bytes
        self.controllers = {101+i: uuid.uuid4().bytes for i in range(4)}
        self.tx = dict(control=0, data=0)
        self.rx = dict(control=0, data=0)
        self.unity_session = self.game = b""
        self.unity_clock = self.unity_node = 0
        self.control = self.data = None
        self.roster, self.commands, self.pending, self.completed = {}, {}, {}, {}
        self.roster_high = 0
        self.calibration_id = 1
        self.suspended = True
        self.suspend_reason = "awaiting Unity match_setup"
        self.request_seq = [0]*4
        self.batch = self.mapping_id = self.exchange = self.gesture_id = 0
        self.exchanges, self.maps = {}, {}
        self.latest_map = None
        self.clock_interval = None
        self.waiting_for_clock = False
        self.started = self.freeze_capture = now_us()
        self.counts = collections.Counter()
        self.task_list = []

    def warn(self, reason):
        self.counts["timing_warnings"] += 1
        self.last_warning = reason
        stamp = now_us()
        if stamp-self.last_warning_print >= 1_000_000:
            print(f"MOCK WARNING ({self.counts['timing_warnings']}): {reason}",flush=True)
            self.last_warning_print = stamp

    async def attach(self, channel, port):
        print(f"MOCK connecting {channel} TCP {self.args.host}:{port}",flush=True)
        try:
            reader, writer = await asyncio.open_connection(self.args.host, port)
        except ConnectionRefusedError as error:
            raise ConnectionRefusedError(f"Unity {channel} listener at {self.args.host}:{port} is not accepting connections. "
                "In Unity open MotionTennisPiMockCourt, enter PlayMode and check for 'PI MOCK listening'. "
                "Inspect the first Unity Console startup/compile error if that line is missing. "
                "Use --reconnect to keep retrying while Unity starts. Original error: "+str(error)) from error
        connection = Connection(self, channel, reader, writer)
        hello = dict(role=1, schema_sha256=bytes.fromhex(SCHEMA["schema_sha256"]),
                     profile_sha256=bytes.fromhex(SCHEMA["profile_sha256"]), input_hz=200, data_port=self.args.data_port)
        if self.args.scenario == "wrong-hash": hello["schema_sha256"] = bytes(32)
        connection.send("hello", hello)
        try:
            envelope, name, body, _ = await asyncio.wait_for(connection.read(), 1)
            if name != "hello_result" or not body.get("accepted"):
                raise ValueError(f"Hello rejected: {body}")
            if body.get("role") != 2 or body.get("schema_sha256") != bytes.fromhex(SCHEMA["schema_sha256"]) or body.get("profile_sha256") != bytes.fromhex(SCHEMA["profile_sha256"]):
                raise ValueError("Unity hash/role mismatch")
            if channel == "control":
                changed = self.unity_session != envelope["sender_session_id"]
                self.unity_session, self.game = envelope["sender_session_id"], envelope["game_session_id"]
                self.unity_clock, self.unity_node = envelope["clock_id"], envelope["sender_id"]
                if changed:
                    self.rx["data"] = 0
                    self.commands.clear(); self.completed.clear()
                    self.roster_high = 0
            elif envelope["game_session_id"] != self.game or envelope["sender_session_id"] != self.unity_session or envelope["clock_id"] != self.unity_clock or envelope["sender_id"] != self.unity_node:
                raise ValueError("Data attachment started another Unity session")
            print(f"MOCK {channel} attached; Unity game bytes={self.game.hex()}", flush=True)
            return connection
        except Exception:
            await connection.close()
            raise

    def capture(self, at):
        if self.args.scenario == "camera-stale" and at-self.started > 3_000_000:
            at = self.started+3_000_000
        index = max(0, (at-self.started)*60//1_000_000)
        return index+1, self.started+index*1_000_000//60

    def device_status(self):
        now = now_us(); frame_id, capture = self.capture(now)
        dropped = self.args.scenario == "controller-drop" and now-self.started > 3_000_000
        controllers = []
        for controller, session in self.controllers.items():
            failed = dropped and controller == 104
            source_time = min(now,self.started+3_000_000) if failed else now
            heartbeat_index = (source_time-self.started)//250_000
            last_seen = self.started+heartbeat_index*250_000
            controllers.append(dict(controller_id=controller, controller_session_id=session, link_state=5 if failed else 3,
                last_seen_pi_us=last_seen,
                health=dict(heartbeat_seq=1+heartbeat_index, state=3, association_version=1),
                calibration_id=self.calibration_id))
        camera = dict(state=3 if now-capture <= 1_000_000 else 5, tracking_session_id=self.tracker,
                      frame_id=frame_id, capture_pi_us=capture, last_frame_received_pi_us=capture,
                      timing_valid=True, person_ids=[1,2,3,4])
        # Ready bits follow the reviewed slot mapping, never an assumption that ID 104 is B2.
        mask = 0
        healthy = {c["controller_id"]:c for c in controllers}
        if camera["state"] == 3:
            for binding in self.roster.get("players",[]):
                source = healthy.get(binding["controller_id"])
                if (source is not None and source["link_state"] == 3 and
                    source["controller_session_id"] == binding["controller_session_id"] and
                    source["calibration_id"] == binding["calibration_id"] and
                    source["health"]["association_version"] == binding["association_version"] and
                    binding["tracking_session_id"] == camera["tracking_session_id"] and binding["person_id"] in camera["person_ids"]):
                    mask |= 1 << (binding["player_slot"]-1)
        return dict(roster_revision=self.roster.get("roster_revision",0), controllers=controllers, camera=camera, ready_slot_mask=mask)

    async def command(self, name, body):
        kind = 1 if name == "match_setup" else 2
        key = (kind, body.get("command_id",0))
        raw = encode("MatchSetup" if kind == 1 else "ControlCommand", body)
        now = now_us()
        self.commands = {k:v for k,v in self.commands.items() if now-v[2] <= 2_000_000}
        previous = self.commands.get(key)
        if previous:
            if raw != previous[0]:
                self.suspended = True
                self.suspend_reason = "changed duplicate command rejected"
                reply = dict(command_id=key[1], kind=kind, code=12, reason="Changed duplicate command", roster_revision=self.roster.get("roster_revision",0))
            else: reply = previous[1]
            self.control.send("command_result", reply); return
        accepted, code, reason = True, 0, "MOCK association ACK installed; no ESP32 hardware"
        if not key[1]: accepted, code, reason = False, 13, "Missing command ID"
        elif len(self.commands) >= 64: accepted, code, reason = False, 9, "Command retention full"
        elif kind == 1:
            self.suspended = True
            players = body.get("players",[])
            slots = [p.get("player_slot",0) for p in players]
            physical = [(p.get("tracking_session_id"),p.get("person_id")) for p in players]
            controllers = [p.get("controller_id",0) for p in players]
            valid = (slots == [1,2,3,4] and len(set(controllers)) == len(players) and
                     len(set(physical)) == len(players) and len(players) == 4 and not body.get("diagnostic_mode") and
                     body.get("roster_revision",0) > self.roster_high)
            for p in players:
                valid &= (p.get("controller_session_id") == self.controllers.get(p.get("controller_id")) and
                          p.get("tracking_session_id") == self.tracker and p.get("person_id") in (1,2,3,4) and
                          p.get("association_version") == 1 and p.get("calibration_id") == self.calibration_id and p.get("hand") in (1,2))
            if not valid or self.args.scenario == "reject-setup": accepted, code, reason = False, 7, "MOCK fixture rejected setup/binding"
            if accepted:
                await asyncio.sleep(.05)  # Explicitly simulated association-installation ACK barrier.
                self.roster = body
                self.roster_high = body["roster_revision"]
        else:
            op = body.get("operation",0)
            if body.get("expected_roster_revision") != self.roster.get("roster_revision") or not self.roster:
                accepted, code, reason = False, 7, "Roster mismatch"
            elif op == 2:
                self.suspended = True
                if self.latest_map is None or now > self.latest_map["valid_until_pi_us"] or self.data is None or self.data.closed or self.device_status()["ready_slot_mask"] != 15:
                    accepted, code, reason = False, 11, "MOCK data/clock/devices not ready"
                else: self.suspended = False; reason = "MOCK resumed; synthetic poses only"
            elif op in (1,3): self.suspended = True; reason = "MOCK paused; pending samples retired"
            elif op == 4:
                self.suspended = True; self.roster = {}; self.calibration_id += 1
                reason = "MOCK calibration fixture advanced; bindings require reinstall"
            else: accepted, code, reason = False, 13, "Unknown operation"
        reply = dict(command_id=key[1], kind=kind, accepted=accepted, code=code, reason=reason,
                     roster_revision=self.roster.get("roster_revision",0))
        if len(self.commands) < 64: self.commands[key] = (raw, reply, now_us())
        self.control.send("command_result", reply)
        self.control.send("device_status", self.device_status())
        if self.suspended:
            self.suspend_reason = "setup installed; awaiting Unity CONTROL_RESUME" if kind == 1 and accepted else reason
        print(f"MOCK command {key}: accepted={accepted}, {reason}", flush=True)

    def clock_response(self, body, received):
        exchange = body.get("exchange_id")
        start = self.exchanges.pop(exchange, None)
        if start is None or body.get("pi_send_us") != start: raise ValueError("Clock exchange correlation failed")
        b, c = body["unity_receive_us"], body["unity_send_us"]
        if c < b or received < start: raise ValueError("Clock boundary order failed")
        # Unit-rate synthetic-clock assumption. Nonnegative path delays give an OFFSET
        # INTERVAL [A-B, D-C], not an assertion that either one-way latency is RTT/2.
        low, high = start-b, received-c
        if high < low: return
        anchor = (b+c)//2
        # Combine feasible offset intervals, rather than discarding every individually
        # slow round trip. Carry forward the advertised 100 ppm rate uncertainty and
        # integer quantization; neither path delay is assumed to equal RTT/2.
        low -= 2; high += 2
        if self.clock_interval is not None:
            previous_anchor, previous_low, previous_high = self.clock_interval
            if anchor <= previous_anchor:
                self.counts["clock_older_samples"] += 1
                return
            growth = ((anchor-previous_anchor)*100_000+999_999_999)//1_000_000_000
            low, high = max(low,previous_low-growth), min(high,previous_high+growth)
            if low > high:
                self.counts["clock_interval_inconsistent"] += 1
                self.clock_interval = None
                return
        self.clock_interval = (anchor,low,high)
        uncertainty = (high-low+1)//2
        if uncertainty > 1800:
            self.counts["clock_rejected"] += 1
            return
        pi_anchor = anchor+(low+high)//2
        self.mapping_id += 1
        mapping = dict(mapping_id=self.mapping_id, unity_session_id=self.unity_session, unity_clock_id=self.unity_clock,
                       unity_anchor_us=anchor, pi_anchor_us=pi_anchor, rate=1.0,
                       uncertainty_us=uncertainty, valid_until_pi_us=pi_anchor+5_000_000, rate_uncertainty_ppb=100_000)
        self.latest_map = mapping
        self.control.send("clock_map", mapping)

    async def read_control(self):
        while not self.control.closed:
            _, name, body, received = await self.control.read()
            if name in ("match_setup", "control_command"): await self.command(name, body)
            elif name == "clock_response": self.clock_response(body, received)
            elif name == "protocol_error":
                print(f"UNITY protocol error {body.get('code')}: {body.get('reason')}", flush=True)
                self.suspended = True
                self.suspend_reason = "Unity protocol error: "+body.get("reason","")

    def racket_input(self, binding, capture, index):
        slot = binding["player_slot"]; self.request_seq[slot-1] += 1
        sample = self.request_seq[slot-1]
        frame_id, pose_capture = self.capture(capture)
        phase = (capture-self.started)/1_000_000
        motion=sample_motion(getattr(self.args,"motion","cycle"),phase,slot,binding["hand"]==1,
                             getattr(self.args,"motion_speed",1.0))
        serve = dict(kind=0)
        # Two separate synthetic recognized events, each retained while repeated, with neutral gaps.
        cycle = (capture-self.started)//10_000_000
        t = (capture-self.started)%10_000_000
        if slot == 1 and 2_000_000 <= t < 2_080_000:
            serve = dict(kind=1, gesture_id=cycle*2+1, observed_pi_us=self.started+cycle*10_000_000+2_000_000)
        elif slot == 1 and 3_000_000 <= t < 3_080_000:
            serve = dict(kind=2, gesture_id=cycle*2+2, observed_pi_us=self.started+cycle*10_000_000+3_000_000)
        return dict(transaction=dict(controller_id=binding["controller_id"], controller_session_id=binding["controller_session_id"], request_seq=sample),
                    sample_id=sample, player_slot=slot, association_version=binding["association_version"], calibration_id=binding["calibration_id"],
                    t0_controller_us=capture, imu_pi_us=capture, pose_pi_us=pose_capture, pose_frame_id=frame_id, fusion_pi_us=now_us(),
                    controller_mapping_id=1000+binding["controller_id"], tracking_mapping_id=2000, time_uncertainty_us=50,
                    pose=dict(position_m=dict(zip("xyz",motion.position)),orientation=dict(zip("xyzw",motion.orientation))),
                    linear_velocity_m_s=dict(zip("xyz",motion.linear_velocity)),
                    angular_velocity_rad_s=dict(zip("xyz",motion.angular_velocity)),velocity_valid=True,quality=1,serve=serve)

    def input_clock_ready(self, now):
        # A temporary diagnostic clock gap must not latch an extra session pause that
        # Unity cannot distinguish from valid readiness after the next map arrives.
        # Keep the existing setup/resume permission; never send against an expired map.
        if self.suspended or not self.roster:
            return False
        if self.latest_map is not None and now <= self.latest_map["valid_until_pi_us"]:
            if self.waiting_for_clock:
                self.counts["clock_wait_recovered"] += 1
            self.waiting_for_clock = False
            return True
        if not self.timing_warnings_only:
            self.suspended = True
            self.suspend_reason = "mock clock map expired"
        else:
            if not self.waiting_for_clock:
                self.counts["clock_wait_episodes"] += 1
                self.warn("Clock map unavailable/expired; waiting for a fresh map without latching a session pause. No input is sent meanwhile.")
            self.waiting_for_clock = True
            self.counts["clock_wait_releases"] += 1
        return False

    async def release_inputs(self):
        loop = asyncio.get_running_loop(); release = loop.time(); release_us = now_us()
        while not self.data.closed:
            await asyncio.sleep(max(0,release-loop.time()))
            due = max(1,int((loop.time()-release)/.005)+1)
            if due > 4:
                if not self.timing_warnings_only:
                    self.counts["scheduler_overload"] += due
                    raise ConnectionError(f"MOCK scheduler missed {due} releases; stopping instead of fabricating fresh captures")
                self.counts["scheduler_delayed_releases"] += due
                skipped = due-4
                self.counts["scheduler_skipped_releases"] += skipped
                self.warn(f"Scheduler delayed; skipped {skipped} unsent releases, retaining original capture times")
                release += skipped*.005; release_us += skipped*5000; due = 4
            self.expire_results()
            for _ in range(due):
                at = release_us; release += .005; release_us += 5000
                if self.suspended or not self.roster: continue
                if not self.input_clock_ready(now_us()): continue
                if self.timing_warnings_only and (len(self.pending)>=16 or self.data.outstanding>=self.data.queue.maxsize):
                    self.counts["backpressure_skipped_releases"] += 1
                    self.warn("Backpressure: skipped an unsent release; existing input/result buffers remain bounded")
                    continue
                self.batch += 1
                inputs = [self.racket_input(p,at,i) for i,p in enumerate(self.roster["players"])]
                body = dict(batch_id=self.batch, roster_revision=self.roster["roster_revision"], inputs=inputs)
                now = now_us()
                if len(self.pending) >= 16: raise ConnectionError("MOCK pending-input capacity exhausted")
                self.pending[self.batch] = (body, now)
                self.data.send("racket_batch", body); self.counts["sent_batches"] += 1
                if self.args.scenario == "duplicate" and self.batch%40 == 0:
                    if self.timing_warnings_only and self.data.outstanding>=self.data.queue.maxsize:
                        self.warn("Skipped optional duplicate injection while data output is full")
                    else:
                        self.data.send("racket_batch", body); self.counts["injected_duplicates"] += 1
            self.expire_results()

    def expire_results(self):
        now = now_us()
        for key,(batch, sent) in list(self.pending.items()):
            if now-min(i["t0_controller_us"] for i in batch["inputs"]) >= 50_000:
                if self.timing_warnings_only: self.warn(f"Batch {key} input lifetime exceeded 50 ms; retiring locally, retaining correlation for late results")
                self.counts["expired_inputs"] += len(batch["inputs"])
                self.completed[key] = (batch, None, now)
                del self.pending[key]
        self.completed = {k:v for k,v in self.completed.items() if now-v[2] <= 2_000_000}
        if len(self.completed) > 512: raise ConnectionError("MOCK retained-batch capacity exhausted")

    async def read_results(self):
        while not self.data.closed:
            _, name, body, received = await self.data.read()
            if name == "protocol_error": raise ValueError(f"Unity data error: {body}")
            if name != "result_batch": raise ValueError("Unexpected data body")
            batch_id = body.get("batch_id"); record = self.pending.get(batch_id)
            completed = self.completed.get(batch_id)
            if record: original, sent = record
            elif completed: original, previous, _ = completed; sent = received
            else: raise ValueError("Result names an unknown/retired batch")
            results, inputs = body.get("results",[]), original["inputs"]
            if body.get("roster_revision") != original["roster_revision"] or len(results) != len(inputs): raise ValueError("Result batch correlation failed")
            for result, source in zip(results,inputs):
                for key in ("transaction", "sample_id", "player_slot"):
                    if result.get(key) != source.get(key): raise ValueError("Result reordered/changed source identity")
                if result.get("gesture_id",0) != source["serve"].get("gesture_id",0): raise ValueError("Gesture correlation failed")
                hit = result.get("disposition") == 2
                if hit != ("contact" in result) or "cue" not in result: raise ValueError("Invalid contact/cue presence")
                if result.get("disposition",0) not in range(1,9): raise ValueError("Missing terminal disposition")
                if result.get("unity_mapping_id",0) and result["unity_mapping_id"] > self.mapping_id: raise ValueError("Unknown result map")
            raw = encode("ResultBatch",body)
            if completed and completed[1] is not None:
                if raw != completed[1]: raise ValueError("Changed duplicate result")
                self.counts["duplicate_results"] += 1; continue
            for result,source in zip(results,inputs):
                self.counts[f"disposition_{result['disposition']}"] += 1
                if result.get("gesture_id",0): self.counts[f"serve_disposition_{result.get('serve_disposition',0)}"] += 1
                if received-source["t0_controller_us"] >= 50_000:
                    self.counts["late_results"] += 1
                # This process has no electrical outputs and never invents t1 or hardware success.
                if result["cue"].get("kind",0): self.counts["semantic_cues_no_hardware"] += 1
            self.counts["result_batches"] += 1
            if self.timing_warnings_only and any(received-source["t0_controller_us"]>=50_000 for source in inputs):
                self.warn(f"Batch {batch_id} result arrived after 50 ms; counted as late, no hardware output")
            self.completed[batch_id] = (original,raw,received); self.pending.pop(batch_id,None)

    async def maintenance(self):
        next_status = next_clock = next_print = 0
        while not self.control.closed:
            now = now_us()
            if now-self.control.last_received > 1_000_000: raise ConnectionError("Unity control liveness expired")
            self.control.send("heartbeat",dict(heartbeat_seq=1+(now-self.started)//250_000,state=4 if self.suspended else 3,
                                              control_frames_dropped=self.counts["control_heartbeats_skipped"]))
            if now >= next_status:
                self.control.send("device_status", self.device_status()); next_status = now+250_000
            if now >= next_clock:
                self.exchange += 1; a = now_us(); self.exchanges[self.exchange] = a
                self.control.send("clock_request",dict(exchange_id=self.exchange,pi_send_us=a)); next_clock = now+250_000
                self.exchanges = {k:v for k,v in self.exchanges.items() if now-v < 2_000_000}
            if now >= next_print:
                state = "SUSPENDED" if self.suspended else "WAITING_FOR_CLOCK" if self.waiting_for_clock else "ACTIVE"
                reason = f" reason={self.suspend_reason}" if self.suspended else ""
                print(f"MOCK {state} map={self.mapping_id} roster={self.roster.get('roster_revision',0)}{reason} {dict(self.counts)}",flush=True)
                next_print = now+1_000_000
            self.expire_results()
            await asyncio.sleep(.25)

    async def run_once(self):
        self.suspended = True; self.roster = {}; self.latest_map = None; self.pending.clear()
        self.clock_interval = None
        self.waiting_for_clock = False
        self.suspend_reason = "awaiting Unity match_setup"
        # A new Unity process has independent sequence spaces. Its session is verified after hello.
        self.control = await self.attach("control", self.args.control_port)
        self.data = await self.attach("data", self.args.data_port)
        self.task_list = [asyncio.create_task(self.read_control()),asyncio.create_task(self.read_results()),
                          asyncio.create_task(self.maintenance()),asyncio.create_task(self.release_inputs())]
        done, _ = await asyncio.wait(self.task_list,return_when=asyncio.FIRST_COMPLETED)
        for task in done:
            error = task.exception()
            if error: raise error

    async def close(self):
        self.suspended = True
        for task in self.task_list: task.cancel()
        if self.task_list: await asyncio.gather(*self.task_list,return_exceptions=True)
        for c in (self.control,self.data):
            if c: await c.close()
        self.counts["retired_on_disconnect"] += sum(len(b[0]["inputs"]) for b in self.pending.values())
        self.pending.clear()


async def main(args):
    verify_contract()
    mock = PiMock(args)
    print("PI MOCK / synthetic controllers, tracker, calibration and unit-rate clock model / no hardware",flush=True)
    print("TIMING: "+("WARNINGS ONLY / diagnostic deviation from strict 50 ms transport deadline" if mock.timing_warnings_only else "STRICT profile deadlines"),flush=True)
    print(f"MOTION: {args.motion}, speed={args.motion_speed:g} / synthetic pose demonstration, keyboard still decides ball contacts",flush=True)
    print(f"run={args.run_id}, schema={SCHEMA['schema_sha256']}, profile={SCHEMA['profile_sha256']}",flush=True)
    while True:
        try: await mock.run_once()
        except asyncio.CancelledError: raise
        except Exception as error: print(f"MOCK link stopped: {type(error).__name__}: {error}",flush=True)
        finally: await mock.close()
        if not args.reconnect: break
        print("MOCK retry in 1 s; operator must reinstall/revalidate/resume in Unity",flush=True)
        await asyncio.sleep(1)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--host",default="127.0.0.1")
    parser.add_argument("--control-port",type=int,default=41041)
    parser.add_argument("--data-port",type=int,default=41010)
    parser.add_argument("--run-id",default="52525252-5252-5252-5252-525252525252")
    parser.add_argument("--scenario",choices=("normal","wrong-hash","reject-setup","camera-stale","controller-drop","duplicate"),default="normal")
    parser.add_argument("--reconnect",action="store_true")
    parser.add_argument("--strict-timing",action="store_true",help="Fail on timing deadlines instead of the default diagnostic warnings")
    parser.add_argument("--motion",choices=MOTIONS,default="cycle",help="Synthetic racket motion; default cycles forehand/backhand/low/overhead")
    parser.add_argument("--motion-speed",type=motion_speed,default=1.0,help="Motion tempo 0.25..2.0; does not change the 200 Hz input rate")
    arguments = parser.parse_args()
    try: asyncio.run(main(arguments))
    except KeyboardInterrupt: print("MOCK stopped by operator; no hardware outputs",flush=True)
