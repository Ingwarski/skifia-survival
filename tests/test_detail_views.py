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

    def test_sky_pairs_frame_sun_and_water_reflection(self):
        camera = json.loads((FOLDER / "initial_world.json").read_bytes())["player"]["camera"]
        focal = 900 / math.tan(math.radians(camera["vertical_fov_deg"]) / 2)
        coast = (SOURCE / "IslandCoast.cs").read_text(encoding="utf-8")
        direction = re.search(r"\bSun\s*=\s*new Vector3\(([^)]+)\)", coast)
        sx, sy, sz = map(float, direction[1].replace("f", "").split(","))

        def project(pose, height):
            # Inverse of Euler(-pitch, yaw, 0). Use the 2880 × 1800 reference frame.
            yaw, pitch = map(math.radians, pose[2:4])
            right = sx * math.cos(yaw) - sz * math.sin(yaw)
            forward = sx * math.sin(yaw) + sz * math.cos(yaw)
            up = height * math.cos(pitch) - forward * math.sin(pitch)
            depth = height * math.sin(pitch) + forward * math.cos(pitch)
            self.assertGreater(depth, 0)
            return 1440 + focal * right / depth, 900 - focal * up / depth

        ridge, water = self.poses["sky-ridge"], self.poses["sky-water"]
        self.assertEqual(ridge[:3], (665.8, 912.9, 253))
        self.assertEqual(ridge[4:], (0, 0, 116))
        self.assertEqual(water[4:], (0, 0, 116))
        self.assertEqual(self.poses["sky-noon"], ridge[:4] + (1, 0, 116))
        self.assertEqual(self.poses["sky-dusk"], water[:4] + (0, 1, 116))
        # HUD heading is rounded to a whole degree.
        self.assertLess(math.dist(project(ridge, sy), (854, 1124)), 5)

        ground = self.sample("sky-water")[0]
        self.assertGreater(ground, 0)
        # Where a mirror-flat sea would reflect the sun, the seabed must be submerged.
        distance = (ground + 1.62) * math.hypot(sx, sz) / sy
        bearing = math.degrees(math.atan2(sx, sz)) % 360
        self.assertLess(self.sample("sky-water", distance, bearing - water[2])[0], -0.3)
        horizon = project(water, 0)[1]
        sun_x, sun_y = project(water, sy)
        glint_x, glint_y = project(water, -sy)
        self.assertTrue(180 < sun_y < horizon < glint_y < 1620)
        self.assertTrue(all(288 < x < 2592 for x in (sun_x, glint_x)))

    def test_moonrise_and_moonset_over_open_water(self):
        coast = (SOURCE / "IslandCoast.cs").read_text(encoding="utf-8")
        angles = dict(re.findall(r"(MoonElevation|RiseHeading|SetHeading) = ([0-9.]+)f", coast))
        elevation = float(angles["MoonElevation"])
        self.assertEqual(elevation, 7)
        shore = self.poses["sky-water"]
        for name, heading, sign in [("moon-rise", "RiseHeading", 1), ("moon-set", "SetHeading", -1)]:
            with self.subTest(pose=name):
                pose = self.poses[name]
                self.assertEqual(pose, shore[:2] + (float(angles[heading]), 4, 0, 0, shore[6], sign))
                self.assertTrue(90 < pose[2] < 180 if sign > 0 else 180 < pose[2] < 270)
                # On a level sea, the reflection falls along the same bearing.
                # Check both the footprint of the glint and the view out to sea.
                eye = self.sample(name)[0] + 1.62
                glint = eye / math.tan(math.radians(elevation))
                for offset in (-3, 0, 3):
                    for distance in (0.8 * glint, glint, 1.2 * glint, 30, 60, 120):
                        self.assertLess(self.sample(name, distance, offset)[0], -0.3)

    def test_close_pine_branches(self):
        x, z, yaw, pitch, *_ = self.poses["pine-crown"]
        self.assertGreater(pitch, 10)
        trees = json.loads((FOLDER / "placements_and_paths.json").read_bytes())["scatter"]["pine"]
        bearings = [math.degrees(math.atan2(a-x, z-b)) - yaw for a, b, *_ in trees
                    if 4 < math.hypot(a-x, b-z) < 12]
        self.assertTrue(any(abs(angle) < 8 for angle in bearings))
        self.assertTrue(any(15 < angle < 35 for angle in bearings))

    def test_basin_and_pine_profile(self):
        self.assertEqual(self.poses["ridge-basin"][:4], (662.2, 909.3, 58, -14.5))
        self.assertAlmostEqual(self.sample("ridge-basin")[0], 104.7, delta=0.1)
        x, z, yaw, pitch, *_ = self.poses["pine-profile"]
        self.assertGreater(pitch, 0)
        trees = json.loads((FOLDER / "placements_and_paths.json").read_bytes())["scatter"]["pine"]
        bearings = [(math.degrees(math.atan2(a-x, z-b)) - yaw + 180) % 360 - 180
                    for a, b, *_ in trees if 15 < math.hypot(a-x, b-z) < 42]
        self.assertTrue(any(abs(angle) < 20 for angle in bearings))

    def test_mountain_relief(self):
        self.assertEqual(self.sample("slope-face")[1], 4)
        self.assertGreater(self.sample("slope-face", 20, -20)[0]
                           - self.sample("slope-face", 20, 20)[0], 9)
        self.assertGreater(self.sample("ridge-edge")[0] - self.sample("ridge-edge", 20)[0], 12)
        self.assertEqual(self.sample("snow-seam", 3)[1], 5)
        self.assertGreater(self.sample("snow-seam", 12)[0] - self.sample("snow-seam", 5)[0], 10)
