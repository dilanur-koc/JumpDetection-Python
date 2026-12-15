import contextlib
import io
import json
from pathlib import Path
import tempfile
import unittest
from types import ModuleType
from unittest.mock import Mock, patch

from radar.protocol import FrameParser, decode_frame, signed_value
from radar.__main__ import diagnose_connection, live_chunks, main


# Hi-Link manual section 6 example: X=-782 mm, Y=1713 mm, speed=-16 cm/s.
EXAMPLE = bytes.fromhex("AA FF 03 00 0E 03 B1 86 10 00 40 01" + " 00" * 16 + " 55 CC")


class RadarTests(unittest.TestCase):
    def test_manufacturer_example(self):
        target, *empty = decode_frame(EXAMPLE)
        self.assertEqual((target.x_mm, target.y_mm, target.speed_cm_s, target.resolution_mm), (-782, 1713, -16, 320))
        self.assertTrue(target.present)
        self.assertTrue(all(not t.present for t in empty))

    def test_sign_magnitude_boundaries(self):
        self.assertEqual([signed_value(v) for v in (0, 0x8000, 0x7fff, 0xffff, 0x8010)], [0, 0, -32767, 32767, 16])

    def test_every_split_and_combined_frames(self):
        for split in range(1, 30):
            parser = FrameParser()
            self.assertEqual(parser.feed(EXAMPLE[:split]), [])
            self.assertEqual(parser.feed(EXAMPLE[split:] + EXAMPLE), [EXAMPLE, EXAMPLE])

    def test_noise_bad_footer_and_recovery(self):
        parser = FrameParser()
        bad = EXAMPLE[:-2] + b"xx"
        self.assertEqual(parser.feed(b"noise" + bad + EXAMPLE), [EXAMPLE])
        self.assertGreater(parser.discarded_bytes, 0)

    def test_noise_buffer_is_bounded(self):
        parser = FrameParser()
        parser.feed(b"x" * 100000)
        self.assertLessEqual(len(parser.buffer), 3)

    def test_invalid_frame_rejected(self):
        with self.assertRaises(ValueError):
            decode_frame(EXAMPLE[:-1])

    def test_replay_writes_empty_slots_and_label(self):
        with tempfile.TemporaryDirectory() as folder:
            source = Path(folder) / "input.jsonl"
            source.write_text(json.dumps({"elapsed_s": 1.0, "utc": "2026-10-29T20:00:00Z", "hex": EXAMPLE.hex()}) + "\n", encoding="utf-8")
            out = Path(folder) / "out"
            with contextlib.redirect_stdout(io.StringIO()):
                result = main(["--replay", str(source), "--output", str(out), "--label", "normal-jump"])
            self.assertEqual(result, 0)
            rows = next(out.glob("*.csv")).read_text().splitlines()
            self.assertEqual(len(rows), 4)
            self.assertIn("normal-jump,1,1,1,-782,1713,-16,320", rows[1])

    def test_no_frame_returns_failure(self):
        with tempfile.TemporaryDirectory() as folder:
            source = Path(folder) / "empty.jsonl"
            source.write_text("", encoding="utf-8")
            with contextlib.redirect_stdout(io.StringIO()):
                self.assertEqual(main(["--replay", str(source), "--output", str(Path(folder) / "out")]), 2)

    def test_game_events_require_live_counter_window(self):
        for args in (["--game-events"], ["--counter-window", "--game-events", "--replay", "input.jsonl"],
                     ["--counter-window", "--game-events", "--game-port", "65536"]):
            with self.subTest(args=args), contextlib.redirect_stderr(io.StringIO()):
                with self.assertRaises(SystemExit) as result:
                    main(args)
                self.assertEqual(result.exception.code, 2)

    def test_game_forwarding_is_opt_in(self):
        try:
            import radar.window
        except ImportError:
            self.skipTest("Tk kurulu degil")
        with patch("radar.window.main", return_value=0) as launch:
            self.assertEqual(main(["--counter-window"]), 0)
            self.assertNotIn("game_port", launch.call_args.kwargs)
            self.assertEqual(main(["--counter-window", "--game-events", "--game-port", "5066"]), 0)
            self.assertEqual(launch.call_args.kwargs["game_port"], 5066)


class RadarRangeCliTests(unittest.TestCase):
    def test_range_reaches_window_and_invalid_range_is_rejected(self):
        with patch("radar.window.main", return_value=0) as launch:
            self.assertEqual(main(["--counter-window", "--game-events", "--max-distance-mm", "2500"]), 0)
            self.assertEqual(launch.call_args.kwargs["max_distance_mm"], 2500)
        for args in (["--max-distance-mm", "2500"],
                     ["--counter-window", "--max-distance-mm", "nan"],
                     ["--counter-window", "--max-distance-mm", "0"]):
            with self.subTest(args=args), contextlib.redirect_stderr(io.StringIO()), self.assertRaises(SystemExit):
                main(args)


class SerialDiagnosticsTests(unittest.TestCase):
    def test_passive_scan_finds_valid_report_without_target(self):
        empty_frame = bytes.fromhex("AA FF 03 00" + " 00" * 24 + " 55 CC")
        def source(port, baud, seconds):
            if baud == 115200:
                for chunk in (empty_frame[:9], empty_frame[9:]):
                    yield {"hex": chunk.hex()}
        with patch("radar.__main__.live_chunks", side_effect=source), contextlib.redirect_stdout(io.StringIO()):
            result = diagnose_connection("COM5")
        self.assertEqual(result["status"], "valid_frames")
        self.assertEqual(result["results"][-1]["baud"], 115200)
        self.assertEqual(result["results"][-1]["valid_frames"], 1)
        self.assertEqual(result["results"][-1]["rx_bytes"], 30)
        self.assertEqual(result["commands_sent"], 0)

    def test_silence_and_wrong_format_are_separate_diagnostics(self):
        for chunks, expected in (([], "no_serial_data"), ([{"hex": "112233"}], "bytes_without_frames")):
            with self.subTest(expected=expected), contextlib.redirect_stdout(io.StringIO()):
                def source(*args):
                    yield from chunks
                with patch("radar.__main__.live_chunks", side_effect=source):
                    report = diagnose_connection("COM5")
            self.assertEqual(report["status"], expected)
            self.assertEqual(len(report["results"]), 8)

    def test_port_error_stops_scan_without_repeated_open_attempts(self):
        def source(*args):
            raise OSError("port busy")
            yield  # Aynı canlı kaynak sözleşmesi: hata ilk okumada oluşur.
        with patch("radar.__main__.live_chunks", side_effect=source) as stream, contextlib.redirect_stdout(io.StringIO()):
            report = diagnose_connection("COM5")
        self.assertEqual(report["status"], "port_error")
        stream.assert_called_once()

    def test_live_reader_uses_8n1_without_flow_control_or_commands(self):
        stub = ModuleType("serial")
        connection = Mock(in_waiting=0)
        connection.read.return_value = b"x"
        stub.Serial = Mock(return_value=connection)
        with patch.dict("sys.modules", {"serial": stub}), patch("radar.__main__.time.monotonic", side_effect=[0, .1, .2, 1]):
            records = list(live_chunks("COM5", 256000, .5))
        self.assertEqual(records[0]["hex"], "78")
        stub.Serial.assert_called_once_with(port=None, baudrate=256000, timeout=.25,
                                            bytesize=8, parity="N", stopbits=1,
                                            xonxoff=False, rtscts=False, dsrdtr=False)
        self.assertFalse(connection.dtr)
        self.assertFalse(connection.rts)
        connection.read.assert_called_once_with(1)
        connection.write.assert_not_called()
        connection.close.assert_called_once()

    def test_diagnostic_cli_saves_report_and_rejects_game_or_replay(self):
        with tempfile.TemporaryDirectory() as folder:
            report = {"status": "no_serial_data", "commands_sent": 0}
            with patch("radar.__main__.diagnose_connection", return_value=report), contextlib.redirect_stdout(io.StringIO()):
                self.assertEqual(main(["--diagnose", "--output", folder]), 2)
            saved = json.loads(next(Path(folder).glob("*_connection.json")).read_text(encoding="utf-8"))
            self.assertEqual(saved, report)
        for args in (["--diagnose", "--game-events"], ["--diagnose", "--replay", "file"],
                     ["--standing-check"], ["--counter-window", "--standing-check", "--game-events"]):
            with self.subTest(args=args), contextlib.redirect_stderr(io.StringIO()), self.assertRaises(SystemExit):
                main(args)

    def test_standing_check_launches_only_explicitly(self):
        with patch("radar.window.main", return_value=0) as launch:
            self.assertEqual(main(["--counter-window", "--standing-check"]), 0)
            self.assertTrue(launch.call_args.kwargs["standing_check"])
            self.assertNotIn("game_port", launch.call_args.kwargs)
