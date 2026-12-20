import importlib.util
import unittest
import json
import shutil
import tempfile
from unittest.mock import patch
from pathlib import Path

PROJECT = Path(__file__).resolve().parents[1]
spec = importlib.util.spec_from_file_location("round_online", PROJECT / "RoundPreviewServer" / "round-online.py")
module = importlib.util.module_from_spec(spec)
spec.loader.exec_module(module)


class NativeLaunchTests(unittest.TestCase):
    def fixture(self, directory):
        base = Path(directory)
        root = base / "RoundPreviewServer"
        source = base / "RoundMap"
        for folder in [root / "carbon" / "plugins", root / "carbon" / "data",
                       root / "carbon" / "configs", source / "WarzoneV2", source / "WarzoneV3"]:
            folder.mkdir(parents=True, exist_ok=True)
        (root / "carbon" / "plugins" / "LastCircleAccess.cs").write_text("test access plugin")
        (root / "carbon" / "plugins" / "LastCircleArena.cs").write_text("existing arena")
        (root / "carbon" / "configs" / "LastCircle.json").write_text(json.dumps({
            "InitialRadiusFraction": 0.08, "DayEndRadiusFractions": [0.25, 0.5, 0.75, 1],
            "NightMovement": "Hold"
        }))
        shutil.copy2(PROJECT / "RoundMap" / "LastCircleArena.cs", source / "LastCircleArena.cs")
        shutil.copy2(PROJECT / "RoundMap" / "WarzoneV2" / "LastCircleWarzoneV2.json",
                     source / "WarzoneV2" / "LastCircleWarzoneV2.json")
        shutil.copy2(PROJECT / "RoundMap" / "WarzoneV3" / "LastCircleWarzoneV3.json",
                     source / "WarzoneV3" / "LastCircleWarzoneV3.json")
        shutil.copy2(PROJECT / "RoundMap" / "LastCircleNativeTown.json",
                     root / "carbon" / "data" / "LastCircleNativeTown.json")
        return root

    def test_warzone_launch_preserves_days_and_sets_fixed_opening_and_capacity(self):
        with tempfile.TemporaryDirectory(prefix="warzone-launch-") as directory:
            root = self.fixture(directory)
            with patch.object(module, "ROOT", root), patch.object(module.socket, "socket") as guard, \
                 patch("builtins.input", side_effect=[
                     "https://example.org/lastcircle-warzone-v2.map", "76561198000000001"
                 ]), patch.object(module.subprocess, "run") as run:
                run.return_value.returncode = 0
                module.launch(warzone=True)
            command = run.call_args.args[0]
            self.assertEqual(command[command.index("+server.maxplayers") + 1], "75")
            self.assertNotIn("-insecure", command)
            guard.return_value.__enter__.return_value.bind.assert_called_once_with(("0.0.0.0", 28035))
            config = json.loads((root / "carbon" / "configs" / "LastCircle.json").read_text())
            self.assertAlmostEqual(config["InitialRadiusFraction"] * 6000 * 0.72, 200)
            self.assertEqual(config["DayEndRadiusFractions"], [0.25, 0.5, 0.75, 1])
            self.assertEqual(config["NightMovement"], "Hold")
            self.assertTrue((root / "carbon" / "configs" / "LastCircle.before-warzone-v2.json").is_file())
            self.assertIn('"lastcircle-warzone-v2.map"', (root / "carbon" / "plugins" / "LastCircleArena.cs").read_text())

    def test_running_server_prevents_settings_and_plugin_changes(self):
        with tempfile.TemporaryDirectory(prefix="warzone-guard-") as directory:
            root = self.fixture(directory)
            config = root / "carbon" / "configs" / "LastCircle.json"
            before = config.read_text()
            with patch.object(module, "ROOT", root), patch.object(module.socket, "socket") as guard:
                guard.return_value.__enter__.return_value.bind.side_effect = OSError("server port in use")
                with self.assertRaises(RuntimeError):
                    module.prepare_warzone()
            self.assertEqual(config.read_text(), before)
            self.assertEqual((root / "carbon" / "plugins" / "LastCircleArena.cs").read_text(), "existing arena")

    def test_new_map_without_warzone_launcher_is_rejected(self):
        with patch("builtins.input", return_value="https://example.org/lastcircle-warzone-v2.map"), \
             patch.object(module.subprocess, "run") as run:
            with self.assertRaises(ValueError):
                module.launch()
        run.assert_not_called()

    def test_native_launch_selects_matching_layout_without_disabling_security(self):
        with tempfile.TemporaryDirectory(prefix="town-launch-") as directory:
            root = self.fixture(directory)
            with patch.object(module, "ROOT", root), patch("builtins.input", side_effect=[
                "https://example.org/lastcircle-town-v1.map", "76561198000000001"
            ]), patch.object(module.subprocess, "run") as run:
                run.return_value.returncode = 0
                module.launch(town=True)
            command = run.call_args.args[0]
            self.assertEqual(run.call_args.kwargs["env"]["LAST_CIRCLE_ARENA_LAYOUT"], "native-town")
            self.assertNotIn("-insecure", command)
            self.assertEqual(command[command.index("+server.levelurl") + 1], "https://example.org/lastcircle-town-v1.map")

    def test_wrong_native_map_is_rejected_before_starting_a_process(self):
        with patch("builtins.input", return_value="https://example.org/lastcircle-preview.map"), \
             patch.object(module.subprocess, "run") as run:
            with self.assertRaises(ValueError):
                module.launch(town=True)
        run.assert_not_called()

    def test_normal_launch_clears_inherited_native_layout(self):
        with patch.dict(module.os.environ, {"LAST_CIRCLE_ARENA_LAYOUT": "native-town"}), \
             patch("builtins.input", side_effect=[
                 "https://example.org/lastcircle-preview.map", "76561198000000001"
             ]), patch.object(module.subprocess, "run") as run:
            run.return_value.returncode = 0
            module.launch()
        self.assertNotIn("LAST_CIRCLE_ARENA_LAYOUT", run.call_args.kwargs["env"])

    def test_v3_installs_matching_floor_data_and_preserves_capacity_and_days(self):
        with tempfile.TemporaryDirectory(prefix="warzone-v3-") as directory:
            root = self.fixture(directory)
            with patch.object(module, "ROOT", root), patch.object(module.socket, "socket"), \
                 patch("builtins.input", side_effect=["https://example.org/lastcircle-warzone-v3.map", "76561198000000001"]), \
                 patch.object(module.subprocess, "run") as run:
                run.return_value.returncode = 0
                module.launch(warzone_v3=True)
            command = run.call_args.args[0]
            self.assertEqual(command[command.index("+server.maxplayers") + 1], "75")
            self.assertNotIn("-insecure", command)
            data = json.loads((root / "carbon" / "data" / "LastCircleWarzoneV3.json").read_text())
            self.assertTrue(any(p["y"] > 1 for p in data["Crates"]))
            config = json.loads((root / "carbon" / "configs" / "LastCircle.json").read_text())
            self.assertEqual(config["NightMovement"], "Hold")
            self.assertAlmostEqual(config["InitialRadiusFraction"] * 4320, 200)

    def test_v3_rejects_missing_surface_rotation_before_changing_files(self):
        with tempfile.TemporaryDirectory(prefix="warzone-v3-invalid-") as directory:
            root = self.fixture(directory)
            path = root.parent / "RoundMap" / "WarzoneV3" / "LastCircleWarzoneV3.json"
            data = json.loads(path.read_text())
            del data["CrateRotations"]
            path.write_text(json.dumps(data))
            with patch.object(module, "ROOT", root), patch.object(module.socket, "socket") as guard:
                with self.assertRaises(ValueError):
                    module.prepare_warzone(3)
            guard.assert_not_called()
            self.assertEqual((root / "carbon" / "plugins" / "LastCircleArena.cs").read_text(), "existing arena")


if __name__ == "__main__":
    unittest.main()
