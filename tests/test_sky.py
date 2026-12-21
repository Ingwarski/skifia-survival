"""Reject altered sky assets before copying them into a Unity player."""
import hashlib
import json
import math
from pathlib import Path
from tempfile import TemporaryDirectory
import unittest
import zlib

from tools import stage_sky


class SkyStagingTests(unittest.TestCase):
    def test_invalid_input_never_reaches_resources(self):
        with TemporaryDirectory() as work:
            root = Path(work)
            dest = root / "Resources"
            manifest = root / "manifest.json"
            image = root / stage_sky.TEXTURE
            original = stage_sky.SOURCE / stage_sky.TEXTURE
            record = json.loads((stage_sky.SOURCE / "manifest.json").read_bytes())

            def reject(error, **changes):
                manifest.write_text(json.dumps({**record, **changes}), encoding="utf-8")
                with self.assertRaisesRegex(ValueError, error):
                    stage_sky.stage_sky(dest, root)
                self.assertFalse(dest.exists())

            reject("Missing")
            image.symlink_to(original)
            reject("linked")
            image.unlink()
            # Mutate the width without changing the byte count. A new digest
            # alone must not allow the wrong dimensions into the player.
            raw = bytearray(original.read_bytes())
            raw[19] ^= 1
            image.write_bytes(raw)
            reject("Changed sky texture")
            reject("4096", sha256=hashlib.sha256(raw).hexdigest())
            reject("credits", creators=[])
            reject("credits", license="unknown")
            reject("file", file="../SkyLight.png")

    def test_solar_opening_and_texture_budget(self):
        # The importer writes one RGB8 IDAT with a Sub filter on every row.
        # Sample the actual pixels behind the disc and immediately to either side.
        raw = (stage_sky.SOURCE / "SkyLight.png").read_bytes()
        self.assertEqual(raw[37:41], b"IDAT")
        pixels = zlib.decompress(raw[41:41 + int.from_bytes(raw[33:37], "big")])
        side = 4096
        stride = 1 + 3 * side
        self.assertEqual(len(pixels), side * stride)

        def light(bearing, elevation):
            radius = 2040 * math.sqrt(1 - math.sin(math.radians(elevation)))
            x = int(side / 2 + radius * math.sin(math.radians(bearing)))
            y = int(side / 2 - radius * math.cos(math.radians(bearing)))
            start = y * stride
            self.assertEqual(pixels[start], 1)
            row = pixels[start + 1:start + 1 + 3 * (x + 1)]
            return [4 * ((sum(row[c::3]) % 256) / 255) ** 4 for c in range(3)]

        red, green, blue = light(230, 13)
        self.assertGreater(red, 3.0)
        self.assertGreater(green, blue)
        for bearing in (228, 232):
            self.assertLess(light(bearing, 13)[0], red * 0.3)
        self.assertGreater(light(33, 60)[2], light(33, 60)[0])

        assets = json.loads((stage_sky.SOURCE.parent / "unity/assets.json").read_bytes())
        cost = next(a["estimates"] for a in assets["assets"] if a["id"] == "sky")
        self.assertEqual(cost["packed_png_bytes"], len(raw))
        # BC7 uses 16 bytes per 4x4 block, including the two smallest mips.
        mip_bytes = sum(16 * max(1, (side >> level) // 4)**2 for level in range(13))
        self.assertEqual(cost["radiance_bytes_with_mips"], mip_bytes)
