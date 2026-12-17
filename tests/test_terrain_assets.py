import json
from pathlib import Path
from tempfile import TemporaryDirectory
import unittest

from tools.terrain_assets import build_register, validate_register


class TerrainAssetTests(unittest.TestCase):
    def setUp(self):
        temp = TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.folder = Path(temp.name)
        self.heights = self.folder / "heights.r16"
        self.biomes = self.folder / "biomes.r8"
        self.heights.write_bytes(b"\x00\x20" * 513**2)
        self.biomes.write_bytes(b"\x07" * 513**2)

    def test_costs_rights_and_unfilled_requirements(self):
        register = build_register(self.folder)
        validate_register(self.folder, json.loads(json.dumps(register)))
        self.assertEqual(register["source"]["license"], "CC-BY-4.0")
        self.assertEqual(register["grid"]["spacing_m"] * 512, 1500)
        self.assertEqual(register["source"]["applies_to"], ["heights", "biomes"])
        assets = register["assets"]
        self.assertEqual([a["source_bytes"] for a in assets], [526338, 263169])
        self.assertEqual([a["decoded_bytes"] for a in assets], [1052676, 263169])
        self.assertEqual(sum(a["gpu_base_level_bytes"] for a in assets), 789507)
        self.assertTrue(all(a["measured_runtime_bytes"] is None for a in assets))
        for item in register["requirements"].values():
            self.assertEqual(item["status"], "missing")
            self.assertNotIn("license", item)

    def test_reject_missing_malformed_or_redirected_rasters(self):
        real = self.heights.rename(self.folder / "source.r16")
        self.heights.symlink_to(real)
        with self.assertRaisesRegex(ValueError, "heights.r16"):
            build_register(self.folder)
        self.heights.unlink()
        self.heights.write_bytes(b"\x00")
        with self.assertRaisesRegex(ValueError, "heights.r16"):
            build_register(self.folder)
        self.heights.unlink()
        with self.assertRaisesRegex(ValueError, "heights.r16"):
            build_register(self.folder)

    def test_reject_bad_biome_and_changed_pixels(self):
        register = build_register(self.folder)
        with self.biomes.open("r+b") as stream:
            stream.write(b"\x02")
        with self.assertRaisesRegex(ValueError, "register"):
            validate_register(self.folder, register)
        with self.biomes.open("r+b") as stream:
            stream.write(b"\x08")
        with self.assertRaisesRegex(ValueError, "biome ID"):
            build_register(self.folder)

    def test_reject_metadata_drift_even_for_unchanged_files(self):
        for path, wrong in [
            (("source", "license"), "unknown"),
            (("source", "redistribution"), ""),
            (("grid", "vertices"), [512, 512]),
            (("assets", 0, "file"), "../heights.r16"),
            (("assets", 1, "measured_runtime_bytes"), 0),
            (("requirements", "guard", "status"), "ready"),
        ]:
            with self.subTest(path=path):
                register = target = build_register(self.folder)
                for key in path[:-1]:
                    target = target[key]
                target[path[-1]] = wrong
                with self.assertRaises(ValueError):
                    validate_register(self.folder, register)
