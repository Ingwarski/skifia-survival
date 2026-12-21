"""Check the continuous alpine surface, including transitions and the measured route."""
import json
import math
import struct
import unittest
from pathlib import Path

from tools import unity_alpine as alpine
from tools.check_island import PLAN

N = 33
STEP = alpine.PITCH / 4
EDGE = (0, 0, 255)


class AlpineTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        heights = PLAN.with_name("heights.r16").read_bytes()
        cls.layout = json.loads(PLAN.with_name("placements_and_paths.json").read_bytes())
        cls.probes = json.loads(PLAN.with_name("terrain_and_biomes.json").read_bytes())["probes"]
        cls.grid = struct.unpack("<263169H", heights)
        cls.blob = alpine.bake(heights, alpine.constraints(cls.layout, cls.probes))
        cls.patches = {}
        for i in range(6, len(cls.blob), 2 + N*N*4):
            xy = tuple(cls.blob[i:i+2])
            if xy in cls.patches:
                raise ValueError("duplicate block")
            cls.patches[xy] = cls.blob[i+2:i+2+N*N*4]

    def sample(self, x, y):
        data = self.patches.get((x//32, y//32))
        return EDGE if data is None else struct.unpack_from("<hBB", data, 4*(x%32 + N*(y%32)))

    def test_terrain_budget_and_extent(self):
        expected = {(x,y) for y in range(64) for x in range(64)
                    if max(self.grid[(y*8+j)*513 + x*8+i] for j in range(9)
                           for i in range(9)) >= 78*256}
        self.assertEqual(set(self.patches), expected)
        self.assertEqual(len(expected), 746)
        self.assertLess(len(self.blob), 3_500_000)
        register = Path(__file__).resolve().parents[1] / "prototypes/unity/assets.json"
        ground = json.loads(register.read_bytes())["assets"][0]["estimates"]
        self.assertEqual(ground["relief_bytes"], len(self.blob))
        self.assertEqual(ground["refined_blocks"], len(expected))
        # A transition cell has a four-triangle fan and three more triangles
        # for each edge it shares with a fine cell. Count corner fans once.
        fine = {(8*x+i, 8*y+j) for x,y in expected for i in range(8) for j in range(8)}
        neighbours = [(a,b) for x,y in fine for a,b in ((x-1,y),(x+1,y),(x,y-1),(x,y+1))
                      if (a,b) not in fine and 0 <= a < 512 and 0 <= b < 512]
        extra = 30 * len(fine) + 2 * len(set(neighbours)) + 3 * len(neighbours)
        self.assertEqual(ground["triangles"], 512**2 * 2 + extra)

    def test_identical_borders_and_undisplaced_outer_edges(self):
        for (x,y), raw in self.patches.items():
            for i in range(N):
                for dx,dy in ((i,0),(i,32),(0,i),(32,i)):
                    point = struct.unpack_from("<hBB",raw,4*(dy*N+dx))
                    self.assertEqual(point, self.sample(32*x+dx,32*y+dy))
                    if ((dx == 0 and (x-1,y) not in self.patches)
                        or (dy == 0 and (x,y-1) not in self.patches)):
                        self.assertEqual(point, EDGE)

    def test_route_unchanged(self):
        for p in self.probes:
            self.assertEqual(self.sample(4*p["column"],4*p["row"])[0], 0)
        path = [(p["east_m"], p["south_m"]) for p in self.layout["route"]]
        for (x,z),(u,v) in zip(path,path[1:]):
            steps = max(1, math.ceil(math.hypot(u-x,v-z)/STEP))
            for j in range(steps+1):
                a, b = round((x+(u-x)*j/steps)/STEP), round((z+(v-z)*j/steps)/STEP)
                # At least one complete coarse contact cell around the path centre.
                for dx,dy in ((0,0),(-4,0),(4,0),(0,4),(0,-4)):
                    self.assertEqual(self.sample(a+dx,b+dy)[0], 0)

    def test_ridge_basin_has_continuous_relief_and_partial_snow(self):
        rock = bank = edge = shade = 0
        # Uphill face and snow bed in the inspection camera's line of sight.
        for y in range(round(837/STEP),round(909/STEP)):
            for x in range(round(662/STEP),round(744/STEP)):
                delta, snow, sky = self.sample(x,y)
                rock += abs(delta) > 1024
                bank += snow > 220
                edge += 15 < snow < 225
                shade += sky < 195
                self.assertGreaterEqual(sky, 90)
        self.assertGreater(rock, 2800)
        self.assertGreater(bank, 700)
        self.assertGreater(edge, 700)
        self.assertGreater(shade, 200)

    def test_bad_inputs_stop_before_build(self):
        with self.assertRaises(ValueError):
            alpine.bake(b"", ())
