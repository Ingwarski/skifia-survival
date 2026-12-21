"""The separate Unity inspection poses must still frame their seed-1701 subjects."""
import json
import math
import re
import struct
import unittest

from tools.build_terrain import FOLDER, N, STEP
from tools.stage_unity import SOURCE


class DetailViewTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        source = (SOURCE / "IslandViews.cs").read_text(encoding="utf-8")
        rows = re.findall(r'new Pose\("([a-z]+-[a-z]+)", ([-0-9 ,.f]+)\)', source)
        cls.poses = {name: tuple(map(float, values.replace("f", "").split(",")))
                     for name, values in rows}
        cls.heights = (FOLDER / "heights.r16").read_bytes()
        cls.biomes = (FOLDER / "biomes.r8").read_bytes()

    def sample(self, subject, metres=0, offset=0):
        """Project horizontally and interpolate the same NE–SW triangles as HeightAt."""
        x, z, yaw, *_ = self.poses[subject]
        angle = math.radians(yaw + offset)
        x = (x + metres * math.sin(angle)) / STEP
        z = (z - metres * math.cos(angle)) / STEP
        i = int(z) * N + int(x)
        u, v = x % 1, z % 1
        nw, ne = struct.unpack_from("<HH", self.heights, 2*i)
        sw, se = struct.unpack_from("<HH", self.heights, 2*(i+N))
        h = (nw*(1-u-v) + ne*u + sw*v if u+v <= 1 else
             se*(u+v-1) + ne*(1-v) + sw*(1-u))
        return h / 256 - 32, self.biomes[round(z)*N + round(x)]

    def test_same_shore_at_two_times(self):
        early, late = self.poses["foam-early"], self.poses["foam-late"]
        self.assertEqual(early[:-1], late[:-1])
        self.assertGreater(late[-1] - early[-1], 1)
        self.assertLess(self.sample("foam-early", 5, -35)[0], -0.3)
        self.assertGreater(self.sample("foam-early", 5, 35)[0], 0)

    def test_close_pine_branches(self):
        x, z, yaw, pitch, *_ = self.poses["pine-crown"]
        self.assertGreater(pitch, 10)
        trees = json.loads((FOLDER / "placements_and_paths.json").read_bytes())["scatter"]["pine"]
        bearings = [math.degrees(math.atan2(a-x, z-b)) - yaw for a, b, *_ in trees
                    if 4 < math.hypot(a-x, b-z) < 12]
        self.assertTrue(any(abs(angle) < 8 for angle in bearings))
        self.assertTrue(any(15 < angle < 35 for angle in bearings))

    def test_mountain_relief(self):
        self.assertEqual(self.sample("slope-face")[1], 4)
        self.assertGreater(self.sample("slope-face", 20, -20)[0]
                           - self.sample("slope-face", 20, 20)[0], 9)
        self.assertGreater(self.sample("ridge-edge")[0] - self.sample("ridge-edge", 20)[0], 12)
        self.assertEqual(self.sample("snow-seam", 3)[1], 5)
        self.assertGreater(self.sample("snow-seam", 12)[0] - self.sample("snow-seam", 5)[0], 10)
