"""Anlık oyun isteği, tekrar kurma ve takip kaybı; gerçek zıplama testi değildir."""
import contextlib
import io
import json
import tempfile
import unittest
from pathlib import Path
from unittest.mock import patch

from radar.__main__ import main
from radar.counter import CounterSettings, ExperimentalCounter
from radar.protocol import Target
from radar.trial import TrialRecorder


def target(x=0, speed=0, slot=1):
    return Target(slot, True, x, 1000, speed, 320)


class InstantGameTests(unittest.TestCase):
    def calibrated(self):
        c = ExperimentalCounter(CounterSettings.for_game(2500))
        for i in range(12):
            c.update(i / 10, [target()])
        self.assertTrue(c.ready)
        return c

    def test_onset_keeps_normal_thresholds_and_sends_before_landing(self):
        c = self.calibrated()
        self.assertEqual(c.settings.motion_speed_cm_s, 12)
        self.assertEqual(c.settings.displacement_mm, 30)
        self.assertEqual(c.settings.cooldown_seconds, 0)
        self.assertFalse(c.settings.demo_mode)
        self.assertFalse(c.update(1.2, [target(40, 16)]))
        self.assertTrue(c.update(1.3, [target(50, 16)]))
        self.assertEqual(c.last_event['ended_at_s'], 1.3)
        self.assertEqual(c.last_event['trigger'], 'radar_motion_onset')
        self.assertFalse(c.last_event['demo_mode'])

    def test_next_movement_needs_quiet_but_no_fixed_quarter_second(self):
        c = self.calibrated()
        c.update(1.2, [target(40, 16)])
        self.assertTrue(c.update(1.3, [target(50, 16)]))
        # Aynı hareket sürerken ikinci olay üretme.
        self.assertFalse(c.update(1.31, [target(90, 16)]))
        c.update(1.32, [target(90, 0)])
        self.assertFalse(c.ready)
        c.update(1.43, [target(90, 0)])
        self.assertTrue(c.ready)
        self.assertFalse(c.update(1.44, [target(130, 16)]))
        self.assertTrue(c.update(1.45, [target(140, 16)]))
        self.assertEqual(c.count, 2)

    def test_static_noise_small_motion_and_duplicate_times_do_not_send(self):
        c = self.calibrated()
        self.assertFalse(c.update(1.2, [target(40, 16)]))
        self.assertFalse(c.update(1.2, [target(50, 16)]))
        self.assertEqual(c.count, 0)
        c = self.calibrated()
        for t in (1.2, 1.3, 1.4):
            self.assertFalse(c.update(t, [target(20, 16)]))
        self.assertEqual(c.count, 0)

    def test_missing_multiple_changed_slot_and_stale_targets_cancel(self):
        for now, targets in ((1.2, []), (1.2, [target(40, 16), target(60, 16, 2)]),
                             (1.2, [target(40, 16, 2)]), (2.0, [target(40, 16)])):
            with self.subTest(now=now, targets=targets):
                c = self.calibrated()
                self.assertFalse(c.update(now, targets))
                self.assertEqual(c.count, 0)
                self.assertFalse(c.ready)

    def test_cli_is_opt_in_and_requires_game_forwarding(self):
        with patch('radar.window.main', return_value=0) as launch:
            main(['--counter-window', '--game-events', '--instant-game'])
            self.assertTrue(launch.call_args.kwargs['instant_game'])
            main(['--counter-window', '--game-events'])
            self.assertNotIn('instant_game', launch.call_args.kwargs)
        for args in (['--instant-game'], ['--counter-window', '--instant-game'],
                     ['--counter-window', '--game-events', '--instant-game', '--demo-game']):
            with self.subTest(args=args), contextlib.redirect_stderr(io.StringIO()):
                with self.assertRaises(SystemExit):
                    main(args)

    def test_recording_identifies_onset_and_zero_cooldown(self):
        with tempfile.TemporaryDirectory() as folder:
            r = TrialRecorder(Path(folder), 'normal-jump', CounterSettings.for_game(2500), 'COM5', 256000, None)
            r.finish('stopped', 0, 0, 0)
            s = json.loads(r.summary_path.read_text())
            self.assertTrue(s['settings']['trigger_onset'])
            self.assertEqual(s['settings']['cooldown_seconds'], 0)
            self.assertIn('onset', s['count_semantics'])
