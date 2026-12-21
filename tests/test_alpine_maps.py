"""Keep both Unity alpine materials complete, byte-identical and credited."""
import json
from pathlib import Path
import shutil
from tempfile import TemporaryDirectory
import unittest

from tools import stage_alpine


class AlpineMapTests(unittest.TestCase):
    def test_offline_materials(self):
        src = stage_alpine.SOURCE
        register = json.loads((src / "manifest.json").read_bytes())
        with TemporaryDirectory() as work:
            dest = Path(work) / "Resources/Alpine"
            credits = stage_alpine.stage_alpine(dest)
            self.assertIn("https://polyhaven.com/license", credits)
            expected = {f"{kind}_{suffix}.jpg" for kind in ("snow", "cliff")
                        for suffix in ("diff", "nor_gl", "arm")}
            self.assertEqual({p.name for p in dest.iterdir()}, expected)
            self.assertEqual(sum(p.stat().st_size for p in dest.iterdir()), register["source_bytes"])
            self.assertLess(register["source_bytes"], 9_000_000)
            self.assertEqual(register["rgba8_bytes_including_mips"],
                             len(expected) * 4 * sum((1024 >> i)**2 for i in range(11)))
            for item in register["materials"].values():
                self.assertGreater(item["width_m"], 0)
                for credit in [item["title"], item["source"], *item["creators"]]:
                    self.assertIn(credit, credits)
                for name in item["files"]:
                    self.assertEqual((src / name).read_bytes(), (dest / name).read_bytes())

    def test_changed_normal_rejected_before_output(self):
        with TemporaryDirectory() as work:
            root = Path(work)
            source = shutil.copytree(stage_alpine.SOURCE, root / "source")
            normal = source / "snow_nor_gl.jpg"
            # Equal length replacement must still fail the integrity check.
            data = bytearray(normal.read_bytes())
            data[len(data) // 2] ^= 1
            normal.write_bytes(data)
            with self.assertRaisesRegex(ValueError, "snow_nor_gl"):
                stage_alpine.stage_alpine(root / "player", source)
            self.assertFalse((root / "player").exists())
