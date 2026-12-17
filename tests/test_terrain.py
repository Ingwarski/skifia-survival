"""Offline checks on the proposed route, placements and import transforms."""
from array import array
import base64
from copy import deepcopy
import json
import math
from pathlib import Path
import re
import sys
from tempfile import TemporaryDirectory
import unittest

from tools.build_terrain import FOLDER, N, STEP, grid_description
from tools.terrain_scatter import validate_scatter
from tools.terrain_inspector import write_inspector


def read(name):
    return json.loads((FOLDER / (name + ".json")).read_bytes())


class TerrainTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.heights = array("H", (FOLDER / "heights.r16").read_bytes())
        if sys.byteorder != "little":
            cls.heights.byteswap()
        cls.biomes = (FOLDER / "biomes.r8").read_bytes()
        cls.grid = read("terrain_and_biomes")
        cls.layout = read("placements_and_paths")
        cls.route = cls.layout["route"]
        cls.sites = cls.layout["sites"]

    def sample(self, x, z):
        """Bilinear height in metres, with nearest-vertex material."""
        self.assertTrue(0 <= x < 1500 and 0 <= z < 1500)
        i, j = int(x / STEP), int(z / STEP)
        u, v = x / STEP - i, z / STEP - j
        a = j * N + i
        h = self.heights
        top = h[a] * (1-u) + h[a+1] * u
        bottom = h[a+N] * (1-u) + h[a+N+1] * u
        return ((1-v)*top + v*bottom) / 256 - 32, self.biomes[round(z/STEP)*N + round(x/STEP)]

    def test_grid_coverage_and_waterline(self):
        self.assertEqual(self.grid, grid_description(self.heights, self.biomes, read("asset_register")))
        self.assertEqual(len(self.heights), 513**2)
        self.assertEqual(len(self.biomes), len(self.heights))
        self.assertEqual(set(self.biomes), set(range(8)))
        self.assertTrue(all((code <= 8192) == (kind in (0, 7))
                            for code, kind in zip(self.heights, self.biomes)))
        for i in range(N):
            for idx in (i, N * (N-1) + i, i * N, i * N + N-1):
                self.assertEqual(self.biomes[idx], 0)

    def test_reference_transforms_and_orientation(self):
        # Independent arithmetic model of input arrays, not a native engine test.
        h = (FOLDER / "heights.r16").read_bytes()
        probes = self.grid["probes"]
        self.assertEqual({p["biome"] for p in probes}, set(range(8)))
        for p in probes:
            row, col = p["row"], p["column"]
            i = row * 513 + col
            code = h[2*i] + h[2*i+1] * 256
            self.assertEqual(code, p["code"])
            self.assertEqual(self.biomes[i], p["biome"])
            self.assertEqual(code / 256 - 32, p["metres"])
            unity_row = 512 - row
            self.assertEqual(-1500 + unity_row * STEP, -row * STEP)
            self.assertAlmostEqual(-32 + code / 65535 * (65535 / 256), p["metres"])
            self.assertAlmostEqual((col - 256) * STEP + 750, col * STEP)
        self.assertEqual(self.heights[298*N + 222], 32256)
        self.assertNotEqual(self.heights[(512-298)*N + 222], 32256)
        self.assertNotEqual(self.heights[222*N + 298], 32256)

    def test_timed_route_and_grade(self):
        points = {p["t_s"]: p for p in self.route}
        self.assertEqual([points[t]["label"] for t in (0, 120, 300, 480, 600)],
                         ["spawn", "forest_path", "gate", "drive", "spawn"])
        xy = lambda p: (p["east_m"], p["south_m"])
        self.assertEqual(xy(points[0]), xy(points[600]))
        self.assertEqual(xy(points[480]), xy(points[550]))
        for t, biome in [(0, 1), (22, 7), (120, 3), (191, 4), (214, 5), (300, 2)]:
            self.assertEqual(self.sample(*xy(points[t]))[1], biome)
        for a, b in zip(self.route, self.route[1:]):
            t = a["t_s"]
            seconds = b["t_s"] - t
            self.assertGreater(seconds, 0)
            distance = math.dist(xy(a), xy(b))
            driving = 480 <= t < 550
            self.assertLessEqual(distance / seconds, 10 if driving else 5)
            steps = max(1, math.ceil(distance))
            previous = None
            for n in range(steps+1):
                x, z = [start + (end-start)*n/steps for start,end in zip(xy(a), xy(b))]
                elevation, kind = self.sample(x, z)
                if t >= 80:
                    self.assertGreater(elevation, 0, (t, x, z))
                if t == 39:
                    self.assertLess(elevation, -2)
                if previous is not None and distance:
                    grade = abs(elevation-previous)*steps/distance
                    self.assertLess(grade, 0.1 if driving else 0.5, (t, x, z))
                previous = elevation

    def test_pads_and_actors(self):
        sites = {p["id"]: (p["east_m"], p["south_m"]) for p in self.sites}
        self.assertEqual(set(sites), {"spawn", "ridge", "home", "harbour", "jetty"})
        for key, half_width, half_length in [("home", 15, 12), ("harbour", 55, 45)]:
            x,z = sites[key]
            pad = [self.sample(x+dx, z+dz)[0] for dx in range(-half_width, half_width+1, 2)
                   for dz in range(-half_length, half_length+1, 2)]
            self.assertLess(max(pad)-min(pad), 0.05)
        actors = self.layout["actors"]
        self.assertEqual(tuple(actors["vehicle"]), sites["jetty"])
        self.assertLess(math.dist(actors["machine"], sites["home"]), 6)
        self.assertEqual(len(actors["guard"]), 20)
        self.assertEqual(len(set(map(tuple, actors["guard"]))), 20)
        for pos in actors["guard"]:
            self.assertGreater(self.sample(*pos)[0], 0)
            self.assertLess(math.dist(pos, sites["harbour"]), 80)
        self.assertEqual(len(actors["wildlife_paths"]), 3)
        for (a,b),(x,z) in actors["wildlife_paths"]:
            for i in range(41):
                self.assertEqual(self.sample(a+(x-a)*i/40, b+(z-b)*i/40)[1], 3)

    def test_scatter_clearance_and_overlap(self):
        transforms = self.layout["scatter"]
        args = (self.heights, self.biomes, self.route, self.sites)
        validate_scatter(transforms, *args)
        changed = deepcopy(transforms)
        for xy in (changed["pine"][1][:2], [650, 1203], [734, 1317]):
            changed["pine"][0][:2] = xy
            with self.assertRaisesRegex(ValueError, "pine"):
                validate_scatter(changed, *args)

    def test_offline_inspector_embeds_the_real_grids(self):
        with TemporaryDirectory() as temp:
            output = Path(temp) / "chart.html"
            write_inspector(FOLDER, output)
            html = output.read_text(encoding="utf-8")
        source = json.loads(re.search(r"^const data = (.+);$", html, re.M).group(1))
        self.assertEqual(base64.b64decode(source["height"]), (FOLDER / "heights.r16").read_bytes())
        self.assertEqual(base64.b64decode(source["biome"]), self.biomes)
        self.assertEqual(source["route"], [[p["east_m"], p["south_m"]] for p in self.route])
        replay = json.loads((FOLDER / "input_and_camera_replay.json").read_bytes())
        for name in ("motion", "camera", "actions", "tick_hz", "lap_ticks", "vertical_fov_deg"):
            self.assertEqual(source["replay"][name], replay[name])
        self.assertEqual(source["replay"]["waypoints_s"], [p["t_s"] for p in self.route])
        self.assertNotIn("fetch(", html)
        self.assertNotIn("<script src=", html)
