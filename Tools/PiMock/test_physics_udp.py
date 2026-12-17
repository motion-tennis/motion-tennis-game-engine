"""User-run cross-language schema/identity/mounting checks; no sockets or Unity."""
import math
import unittest

from pi_mock import load_protocol, parse_args, synthetic_input
from motion_profiles import _mul, _rotate, sample_motion

INPUT_HEX = "10041801200152230a12080110011801200128013001380140014801180120015205250000803f58017802"
RESULT_HEX = "1004180120015a1a0a12080110011801200128013001380140014801180120012801"


class PhysicsUdpTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.pb = load_protocol()

    def test_csharp_input_fixture_matches_official_protobuf(self):
        pb = self.pb
        env = pb.Envelope(minor=4, sender_session_id=1, message_seq=1)
        ri = env.racket_input
        for field in ("run_id", "pi_session_id", "controller_id", "controller_boot_session",
                      "request_sequence", "sample_id", "player_slot", "association_version", "calibration_id"):
            setattr(ri.identity, field, 1)
        ri.capture_pi_us = ri.fusion_pi_us = 1
        ri.orientation.w = 1
        ri.orientation_valid = True
        ri.quality = pb.QUALITY_IMU_ONLY
        self.assertEqual(env.SerializeToString(deterministic=True).hex(), INPUT_HEX)

    def test_csharp_result_fixture_matches_official_protobuf(self):
        pb = self.pb
        source = pb.Envelope.FromString(bytes.fromhex(INPUT_HEX))
        env = pb.Envelope(minor=4, sender_session_id=1, message_seq=1)
        result = env.input_result
        result.identity.CopyFrom(source.racket_input.identity)
        result.gesture_id = source.racket_input.gesture_id
        result.unity_session_id = result.unity_tick = 1
        result.serve = pb.SERVE_USED if source.racket_input.serve_candidate else pb.SERVE_NOT_SUPPLIED
        result.disposition = pb.APPLIED_NO_CONTACT
        self.assertEqual(env.SerializeToString(deterministic=True).hex(), RESULT_HEX)
        self.assertFalse(result.feedback_eligible)
        self.assertEqual(result.contact_id, 0)

    def test_synthetic_grip_and_sensor_mount_preserve_art_motion_for_both_hands(self):
        for right in (True, False):
            for slot in range(1, 5):
                source = sample_motion("cycle", 1.7, slot, right)
                env = synthetic_input(self.pb, 7, 8, slot, slot, 10, 5_000_000, 1.7, "cycle", 1, right, False)
                ri = env.racket_input
                self.assertAlmostEqual(ri.grip_position_m.y, source.grip[1] - .5, places=5)
                sensor = (ri.orientation.x, ri.orientation.y, ri.orientation.z, ri.orientation.w)
                pose = _mul(sensor, (0, 0, -math.sqrt(.5), math.sqrt(.5)))
                for actual, expected in zip(_rotate(pose, (0, 1, 0)), _rotate(source.orientation, (0, 1, 0))):
                    self.assertAlmostEqual(actual, expected, places=5)

    def test_defaults_match_physics_ports_and_four_slots(self):
        args = parse_args([])
        self.assertEqual((args.unity_port, args.pi_port), (41050, 41051))
        self.assertEqual(args.ids, [1, 2, 3, 4])


if __name__ == "__main__":
    unittest.main()
