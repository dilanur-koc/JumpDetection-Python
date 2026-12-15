"""Başlatıcının kopya uygulama açmaması ve bağımsız hata yolları."""

from pathlib import Path
import tempfile
import unittest
from unittest.mock import Mock, patch

from tools import project_launcher as launcher


class ProjectLauncherTests(unittest.TestCase):
    def setUp(self):
        self.notify = Mock()
        self.starter = launcher.ProjectStarter(self.notify)
        self.temp = tempfile.TemporaryDirectory()
        self.addCleanup(self.temp.cleanup)
        self.starter.logs = Path(self.temp.name)

    def test_existing_apps_and_healthy_api_are_not_started_twice(self):
        with patch.object(launcher, "existing_roles", return_value={"API", "Unity", "Radar"}), \
                patch.object(launcher, "api_health", return_value=True), \
                patch.object(launcher, "start_background") as start:
            self.starter.run()
        start.assert_not_called()
        self.assertEqual({call.args[0] for call in self.notify.call_args_list}, {"API", "Unity", "Radar"})
        self.assertTrue(all(call.args[2] is True for call in self.notify.call_args_list))

    def test_api_failure_does_not_prevent_other_apps(self):
        with patch.object(launcher, "existing_roles", return_value=set()), \
                patch.object(self.starter, "open_api", side_effect=RuntimeError("SQL offline")), \
                patch.object(self.starter, "open_unity") as unity, \
                patch.object(self.starter, "open_radar") as radar:
            self.starter.run()
        unity.assert_called_once()
        radar.assert_called_once()
        self.notify.assert_called_with("API", "SQL offline", False)

    def test_failed_process_inventory_does_not_risk_duplicates(self):
        with patch.object(launcher, "existing_roles", side_effect=RuntimeError("inventory failed")), \
                patch.object(launcher, "start_background") as start:
            self.starter.run()
        start.assert_not_called()
        self.notify.assert_called_once_with("Launcher", "inventory failed", False)

    def test_unplugged_radar_opens_window_without_starting_capture(self):
        with patch.object(launcher, "python_environment", return_value=(Path("pythonw.exe"), [])), \
                patch.object(launcher, "start_background") as start:
            self.starter.open_radar(set())
        args = start.call_args.args[0]
        self.assertIn("--instant-game", args)
        self.assertEqual(args[args.index("--port") + 1], "COM5")
        self.assertNotIn("--standing-check", args)
        self.assertFalse(self.notify.call_args.args[2])

    def test_actual_adapter_port_is_used_and_ambiguous_ports_do_not_open_reader(self):
        with patch.object(launcher, "python_environment", return_value=(Path("pythonw.exe"), ["COM7"])), \
                patch.object(launcher, "start_background") as start:
            self.starter.open_radar(set())
        args = start.call_args.args[0]
        self.assertEqual(args[args.index("--port") + 1], "COM7")
        with patch.object(launcher, "python_environment", return_value=(Path("pythonw.exe"), ["COM5", "COM7"])), \
                patch.object(launcher, "start_background") as start:
            with self.assertRaisesRegex(RuntimeError, "Multiple"):
                self.starter.open_radar(set())
        start.assert_not_called()


if __name__ == "__main__":
    unittest.main()
