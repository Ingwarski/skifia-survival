"""Check the prototype register, packaging boundaries and staged inputs without an engine."""
import hashlib
import json
from pathlib import Path
from tempfile import TemporaryDirectory
import unittest
from unittest.mock import patch

from tools import stage_landscape
from tools.package_prototype import package

PROJECT = stage_landscape.ROOT / "prototypes" / "godot"


class PrototypeTests(unittest.TestCase):
    def test_registered_procedural_geometry_and_audio(self):
        source = json.loads((PROJECT / "assets.json").read_bytes())
        self.assertEqual((source["seed"], source["stage"]), (1701, "A"))
        placements = json.loads((PROJECT / source["placements"]).read_bytes())
        ids = {entry["id"]: entry for entry in source["assets"]}
        self.assertEqual(len(ids), len(source["assets"]))
        self.assertEqual(set(ids), {"pine", "boulder", "ground_materials", "ocean", "sky",
                                   "ambience", "footsteps", "undergrowth", "trident"})
        for name, item in ids.items():
            with self.subTest(name=name):
                self.assertEqual(item["license"], "All rights reserved" if name == "trident" else "CC-BY-4.0")
                for k in ("author", "provenance", "files", "redistribution", "dimensions",
                          "materials", "collision", "lod", "estimates"):
                    self.assertTrue(item[k])
                for filename in item["files"]:
                    self.assertTrue((PROJECT / filename).is_file())
                self.assertIsNone(item["measured_runtime_bytes"])
        for kind in ("pine", "boulder"):
            self.assertEqual(len(placements["scatter"][kind]), ids[kind]["estimates"]["instances"])
        self.assertEqual(sum(ids[k]["estimates"]["pcm_bytes"] for k in ("ambience", "footsteps")), 254976)
        self.assertEqual(ids["ground_materials"]["estimates"]["triangles"], 512 * 512 * 2)

    def test_public_inputs_only_and_no_probes_in_shipping_project(self):
        with TemporaryDirectory() as tmp:
            base = Path(tmp)
            legal = base / "terms"
            legal.mkdir()
            for name in stage_landscape.NOTICES:
                (legal / name).write_bytes(b"test")
            dest = base / "game"
            with self.assertRaisesRegex(ValueError, "Incorrect Godot notice"):
                stage_landscape.stage(dest, legal)
            self.assertFalse(dest.exists())
            notices = {name: hashlib.sha256(b"test").hexdigest() for name in stage_landscape.NOTICES}
            with patch.object(stage_landscape, "NOTICES", notices):
                stage_landscape.stage(dest, legal)
                with self.assertRaisesRegex(ValueError, "new staging directory"):
                    stage_landscape.stage(dest, legal)
                stage_landscape.stage(base / "probe", legal, probes=True)
            self.assertFalse((dest / "landscape_probe.gd").exists())
            self.assertFalse((dest / "route.json").exists())
            self.assertFalse((dest / ".godot").exists())
            self.assertTrue((dest / "main.tscn").is_file())
            self.assertTrue((dest / "project.godot").is_file())
            fixture = dest / "fixture"
            self.assertEqual({f.name for f in fixture.iterdir()}, {
                "heights.r16", "biomes.r8", "placements_and_paths.json", "initial_world.json",
                "input_and_camera_replay.json", "sites.json", "credits.txt", "godot_LICENSE.txt", "godot_COPYRIGHT.txt"})
            for file in stage_landscape.DATA:
                self.assertEqual((fixture / file).read_bytes(), stage_landscape.PLAN.with_name(file).read_bytes())
            route = json.loads((base / "probe/route.json").read_bytes())
            self.assertEqual([p["tick"] for p in route], list(range(0, 18001, 60)))
            self.assertTrue((base / "probe/landscape_probe.gd").is_file())

    def test_local_packaging_and_paths_outside_the_runner_are_rejected(self):
        with patch.dict("os.environ", {}, clear=True):
            with self.assertRaisesRegex(ValueError, "GitHub macOS"):
                package(Path("test.app"), Path("build.zip"))
        with TemporaryDirectory() as tmp, patch.dict("os.environ", {
                "GITHUB_ACTIONS": "true", "RUNNER_TEMP": tmp, "RUNNER_OS": "macOS"}):
            with self.assertRaisesRegex(ValueError, "runner scratch path"):
                package(PROJECT / "outside.app", Path(tmp) / "app.zip")
