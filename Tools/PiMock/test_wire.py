"""User-run golden-byte, malformed-wire and mock-command checks; no device use."""
import argparse
import asyncio
import json
import struct
import unittest
from types import SimpleNamespace
from unittest.mock import patch

from wire import CONTRACT, decode, encode, frame, varint, verify_contract
from legacy_tcp_mock import PiMock, Connection


class WireTests(unittest.TestCase):
    def test_pinned_hashes_and_all_thirteen_golden_bytes(self):
        verify_contract()
        fixtures = json.loads((CONTRACT / "examples.json").read_text(encoding="utf-8"))
        self.assertEqual(len(fixtures), 13)
        for name, fixture in fixtures.items():
            with self.subTest(name=name):
                packet = bytes.fromhex(fixture["framed_hex"])
                self.assertEqual(struct.unpack(">I",packet[:4])[0],len(packet)-4)
                self.assertEqual(frame(decode("Envelope",packet[4:])),packet)

    def test_duplicate_unknown_enum_and_nonshortest_varint_rejected(self):
        for payload in (b"\x08\x01\x08\x02", b"\x08\x81\x00", b"\x08\x01"+varint(99<<3)+b"\x01"):
            with self.assertRaises(ValueError): decode("Heartbeat",payload)
        with self.assertRaises(ValueError): encode("Heartbeat",dict(state=99))
        with self.assertRaises(ValueError): encode("ClockMap",dict(rate=float("nan")))


class Sink:
    def __init__(self): self.messages = []
    def send(self,name,body): self.messages.append((name,body))


class CommandTests(unittest.IsolatedAsyncioTestCase):
    async def test_refused_attachment_names_the_missing_unity_listener_and_preserves_the_failure(self):
        mock=PiMock(argparse.Namespace(run_id="52525252-5252-5252-5252-525252525252",scenario="normal",host="127.0.0.1"))
        with patch("legacy_tcp_mock.asyncio.open_connection",side_effect=ConnectionRefusedError("connection refused")):
            with self.assertRaises(ConnectionRefusedError) as failure:
                await mock.attach("control",41041)
        self.assertIn("127.0.0.1:41041",str(failure.exception))
        self.assertIn("PI MOCK listening",str(failure.exception))
        self.assertIsNone(mock.control)
        self.assertIsNone(mock.data)

    def clock_mock(self):
        mock=PiMock(argparse.Namespace(run_id="52525252-5252-5252-5252-525252525252",scenario="normal"))
        mock.control=Sink()
        return mock

    def clock_sample(self,mock,exchange,a,b,c,d):
        mock.exchanges[exchange]=a
        mock.clock_response(dict(exchange_id=exchange,pi_send_us=a,unity_receive_us=b,unity_send_us=c),d)

    async def test_clock_fit_renews_from_delayed_observations_with_a_conservative_offset_bound(self):
        mock=self.clock_mock()
        self.clock_sample(mock,1,1_000_000,2_000_100,2_000_200,1_000_300)
        self.assertEqual(mock.latest_map["uncertainty_us"],102)
        # A 7 ms exchange is too wide alone, but is consistent with the earlier
        # feasible interval, expanded by 100 ppm over the intervening second.
        self.clock_sample(mock,2,2_000_000,3_003_000,3_003_100,2_007_000)
        mapping=mock.latest_map
        self.assertEqual(mapping["mapping_id"],2)
        self.assertEqual(mapping["unity_anchor_us"],3_003_050)
        self.assertEqual(mapping["pi_anchor_us"],2_003_050)
        self.assertEqual(mapping["uncertainty_us"],203)
        self.assertEqual(mapping["valid_until_pi_us"]-mapping["pi_anchor_us"],5_000_000)
        self.assertLessEqual(abs(mapping["pi_anchor_us"]-mapping["unity_anchor_us"]+1_000_000),mapping["uncertainty_us"])
        self.assertEqual(len(mock.control.messages),2)

    async def test_uninformative_or_inconsistent_clock_observations_do_not_invent_a_valid_fit(self):
        wide=self.clock_mock()
        self.clock_sample(wide,1,1_000_000,2_000_100,2_000_200,1_010_000)
        self.assertIsNone(wide.latest_map)
        self.assertEqual(wide.mapping_id,0)
        self.assertEqual(wide.control.messages,[])
        mock=self.clock_mock()
        self.clock_sample(mock,1,1_000_000,2_000_100,2_000_200,1_000_300)
        accepted=mock.latest_map
        self.clock_sample(mock,2,2_000_000,3_010_100,3_010_200,2_000_300)
        self.assertIs(mock.latest_map,accepted)
        self.assertIsNone(mock.clock_interval)
        self.assertEqual(mock.counts["clock_interval_inconsistent"],1)
        self.assertEqual(mock.mapping_id,1)

    async def test_warning_clock_expiry_waits_then_recovers_without_a_new_session_pause(self):
        mock=PiMock(argparse.Namespace(run_id="52525252-5252-5252-5252-525252525252",scenario="normal"))
        mock.roster=dict(roster_revision=1);mock.suspended=False
        mock.latest_map=dict(mapping_id=1,valid_until_pi_us=1000)
        self.assertTrue(mock.input_clock_ready(1000))
        self.assertFalse(mock.input_clock_ready(1001))
        self.assertFalse(mock.suspended)
        self.assertTrue(mock.waiting_for_clock)
        self.assertFalse(mock.input_clock_ready(2000))
        self.assertEqual(mock.counts["clock_wait_episodes"],1)
        mock.latest_map=dict(mapping_id=2,valid_until_pi_us=5000)
        self.assertTrue(mock.input_clock_ready(2001))
        self.assertFalse(mock.waiting_for_clock)
        self.assertFalse(mock.suspended)
        self.assertEqual(mock.counts["clock_wait_recovered"],1)
        # Fresh clocks cannot undo an operator pause or authorize an uninstalled roster.
        mock.suspended=True
        self.assertFalse(mock.input_clock_ready(2002))
        mock.suspended=False;mock.roster={}
        self.assertFalse(mock.input_clock_ready(2003))

    async def test_strict_clock_expiry_still_requires_an_explicit_resume(self):
        mock=PiMock(argparse.Namespace(run_id="52525252-5252-5252-5252-525252525252",scenario="normal",strict_timing=True))
        mock.roster=dict(roster_revision=1);mock.suspended=False
        mock.latest_map=dict(mapping_id=1,valid_until_pi_us=1000)
        self.assertFalse(mock.input_clock_ready(1001))
        self.assertTrue(mock.suspended)
        mock.latest_map=dict(mapping_id=2,valid_until_pi_us=5000)
        self.assertFalse(mock.input_clock_ready(2000))

    async def test_ready_mask_tracks_reviewed_slots_after_controller_id_reassignment(self):
        mock=PiMock(argparse.Namespace(run_id="52525252-5252-5252-5252-525252525252",scenario="controller-drop"))
        mock.started=1_000_000
        mock.roster=dict(roster_revision=1,players=[dict(player_slot=slot,controller_id=controller,
            controller_session_id=mock.controllers[controller],tracking_session_id=mock.tracker,person_id=controller-100,
            association_version=1,calibration_id=1,hand=1) for slot,controller in enumerate((104,102,103,101),1)])
        with patch("legacy_tcp_mock.now_us",return_value=5_000_000):
            status=mock.device_status()
        self.assertEqual(status["ready_slot_mask"],14,"Dropped ID 104 belongs to A1 now, so bit 0 must clear, not bit 3.")

    async def test_late_partial_data_frame_warns_and_preserves_the_next_frame(self):
        fixtures = json.loads((CONTRACT / "examples.json").read_text(encoding="utf-8"))
        raw = bytes.fromhex(fixtures["hello_result"]["framed_hex"])
        envelope = decode("Envelope",raw[4:]); warnings = []
        owner = SimpleNamespace(run_id=envelope["run_id"],rx=dict(control=0,data=0),unity_session=b"",
                                timing_warnings_only=True,warn=warnings.append)
        connection = Connection.__new__(Connection)
        connection.owner, connection.channel = owner,"data"
        connection.reader = asyncio.StreamReader()
        task = asyncio.create_task(connection.read())
        try:
            connection.reader.feed_data(raw[:1]);await asyncio.sleep(.08)
            self.assertTrue(warnings);self.assertFalse(task.done())
            envelope["message_seq"] += 1
            connection.reader.feed_data(raw[1:]+frame(envelope))
            self.assertEqual((await asyncio.wait_for(task,1))[1],"hello_result")
            self.assertEqual((await asyncio.wait_for(connection.read(),1))[0]["message_seq"],envelope["message_seq"])
        finally:
            if not task.done(): task.cancel()
            await asyncio.gather(task,return_exceptions=True)

    async def test_strict_data_frame_still_expires(self):
        connection = Connection.__new__(Connection)
        connection.owner, connection.channel = SimpleNamespace(timing_warnings_only=False),"data"
        connection.reader = asyncio.StreamReader();connection.reader.feed_data(b"\x00")
        with self.assertRaises(asyncio.TimeoutError): await connection.read()

    async def test_split_and_coalesced_frames_keep_independent_boundaries(self):
        fixtures = json.loads((CONTRACT / "examples.json").read_text(encoding="utf-8"))
        raw = bytes.fromhex(fixtures["hello_result"]["framed_hex"])
        envelope = decode("Envelope",raw[4:])
        owner = SimpleNamespace(run_id=envelope["run_id"],rx=dict(control=0,data=0),unity_session=b"")
        connection = Connection.__new__(Connection)
        connection.owner, connection.channel = owner, "control"
        connection.reader = asyncio.StreamReader()
        task = asyncio.create_task(connection.read())
        connection.reader.feed_data(raw[:2]); await asyncio.sleep(0)
        self.assertFalse(task.done())
        envelope["message_seq"] += 1
        connection.reader.feed_data(raw[2:]+frame(envelope))
        self.assertEqual((await task)[1],"hello_result")
        self.assertEqual((await connection.read())[0]["message_seq"],envelope["message_seq"])

    async def test_setup_ack_replay_and_changed_duplicate(self):
        mock = PiMock(argparse.Namespace(run_id="52525252-5252-5252-5252-525252525252",scenario="normal"))
        mock.control = Sink()
        players = [dict(player_slot=i, controller_id=100+i, controller_session_id=mock.controllers[100+i],
                        tracking_session_id=mock.tracker, person_id=i, association_version=1,calibration_id=1,hand=1) for i in range(1,5)]
        body = dict(command_id=1,roster_revision=1,players=players)
        await mock.command("match_setup",body)
        first = mock.control.messages[0][1]
        self.assertTrue(first["accepted"])
        await mock.command("match_setup",body)
        self.assertEqual(mock.control.messages[-1][1],first)
        changed = dict(body,roster_revision=2)
        await mock.command("match_setup",changed)
        self.assertEqual(mock.control.messages[-1][1]["code"],12)
        self.assertEqual(mock.roster["roster_revision"],1)


if __name__ == "__main__": unittest.main()
