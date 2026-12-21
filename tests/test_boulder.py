"""Offline checks for the shared, instanced near-boulder mesh and its licence."""
from collections import Counter
import json
import math
from pathlib import Path
import shutil
import struct
from tempfile import TemporaryDirectory
import unittest

from tools.stage_boulder import FILES, SOURCE, stage_boulder


class BoulderTests(unittest.TestCase):
    def test_compact_closed_surface(self):
        source = json.loads((SOURCE / "manifest.json").read_bytes())
        mesh = source["files"]["Boulder.bytes"]
        data = (SOURCE / "Boulder.bytes").read_bytes()
        magic, count, triangles = struct.unpack_from("<4sHH", data)
        self.assertEqual((magic, count, triangles), (b"SKR1", mesh["vertices"], mesh["triangles"]))
        self.assertLessEqual(triangles, 4800)
        self.assertEqual(len(data), 8 + 32 * count + 6 * triangles)
        self.assertEqual(48 * count + 6 * triangles,
                         source["estimates"]["mesh_bytes_with_float_colors_and_16bit_indices"])
        end = 8 + 32 * count
        vertices = list(struct.iter_unpack("<8f", data[8:end]))
        for row in vertices:
            self.assertTrue(all(map(math.isfinite, row)))
            self.assertAlmostEqual(math.hypot(*row[3:6]), 1, places=5)
            self.assertTrue(all(0 <= t <= 1 for t in row[6:8]))
        for axis in range(3):
            coord = [r[axis] for r in vertices]
            self.assertAlmostEqual(min(coord), source["dimensions_m"]["min"][axis], places=3)
            self.assertAlmostEqual(max(coord), source["dimensions_m"]["max"][axis], places=3)

        # Adjacent triangles use opposite edge directions, including at split UVs.
        edges = Counter()
        volume = 0.0
        for face in struct.iter_unpack("<3H", data[end:]):
            self.assertLess(max(face), count)
            a, b, c = (vertices[index][:3] for index in face)
            self.assertEqual(len({a, b, c}), 3)
            edges.update(((a, b), (b, c), (c, a)))
            volume += sum(a[j] * (b[(j + 1) % 3] * c[(j + 2) % 3] -
                                  c[(j + 1) % 3] * b[(j + 2) % 3]) for j in range(3)) / 6
        self.assertEqual(len(edges), triangles * 3)
        self.assertTrue(all(edges[b, a] == 1 for a, b in edges))
        self.assertGreater(volume, 0)

    def test_maps_and_credits(self):
        with TemporaryDirectory() as scratch:
            dest = Path(scratch) / "Scans"
            credits = stage_boulder(dest)
            self.assertIn("CC0 1.0", credits)
            self.assertIn("Rico Cilliers", credits)
            self.assertIn("https://polyhaven.com/a/boulder_01", credits)
            self.assertEqual(sorted(p.name for p in dest.iterdir()), list(FILES))
            self.assertLess(sum((dest / f).stat().st_size for f in FILES), 1_200_000)

    def test_changed_scan_rejected_before_copy(self):
        with TemporaryDirectory() as scratch:
            dest = Path(scratch) / "Scans"
            src = shutil.copytree(SOURCE, Path(scratch) / "input")
            with (src / "BoulderAlbedo.jpg").open("r+b") as stream:
                stream.write(b"X")
            with self.assertRaisesRegex(ValueError, "BoulderAlbedo"):
                stage_boulder(dest, src)
            self.assertFalse(dest.exists())
