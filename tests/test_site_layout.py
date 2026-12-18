"""Geometric preflight for shared test sites. Native collisions are checked separately."""
import json
import math
from collections import defaultdict
import unittest

from tools.check_replay import Trial, load_plan, read_bindings
from tools.field_data import prepare
from tools.site_layout import build


class SiteLayoutTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.data = read_bindings(load_plan()["bindings"])
        cls.parts = build(cls.data)["parts"]
        cls.trial = Trial(cls.data)
        world = cls.data["initial_world"]
        layout = cls.data["placements_and_paths"]
        locations = {s["id"]: (s["east_m"], s["south_m"]) for s in layout["sites"]}
        chest = world["storage"]["interaction_m"]
        cls.origins = dict(yard=locations["harbour"], home=locations["home"], storage=chest,
                           lid=chest, door=world["door"]["position_m"],
                           machine=world["workshop"]["position_m"], car=locations["jetty"])

    def test_reproducible_geometry_and_cost(self):
        other = build(self.data)
        self.assertEqual(other["parts"], self.parts)
        self.assertEqual(set(self.origins), {part["group"] for part in self.parts})
        self.assertLessEqual(len(self.parts), 350)
        self.assertLessEqual(sum(part["solid"] for part in self.parts), 60)
        self.assertLess(len(json.dumps(other, allow_nan=False)), 50000)
        for p in self.parts:
            self.assertRegex(p["color"], r"^[0-9A-F]{6}$")
            self.assertIs(type(p["solid"]), bool)
            self.assertGreater(min(p[k] for k in "whd"), 0)
            if p["group"] in ("lid", "car"):
                self.assertFalse(p["solid"])

    def test_engine_inputs_match_sites_and_patrol_order(self):
        scene = prepare(self.data)
        self.assertEqual(scene["seed"], 1701)
        self.assertEqual(scene["parts"], self.parts)
        self.assertEqual(len(scene["anchors"]), len(self.origins))
        self.assertEqual({a["group"]: (a["x"], a["z"]) for a in scene["anchors"]},
                         {key: tuple(value) for key, value in self.origins.items()})
        actors = self.trial.placements["actors"]
        expected = [[x, z, x+2, z] for x, z in actors["guard"]]
        expected.extend([*start, *end] for start, end in actors["wildlife_paths"])
        self.assertEqual(len(expected), 23)
        self.assertEqual([[path[key] for key in "xyzw"] for path in scene["paths"]], expected)

    def test_swept_route_and_patrols(self):
        # Expand every rectangle by a walking or driving clearance. Spatial
        # buckets keep checking all 36,000 simulation ticks inexpensive.
        occupied = defaultdict(list)
        for p in self.parts:
            if not p["solid"]:
                continue
            ox, oz = self.origins[p["group"]]
            x, z = ox+p["x"], oz+p["z"]
            w, d = p["w"]/2, p["d"]/2
            for i in range(math.floor((x-w-3)/4), math.floor((x+w+3)/4)+1):
                for j in range(math.floor((z-d-3)/4), math.floor((z+d+3)/4)+1):
                    occupied[i, j].append((x, z, w, d, p["group"]))

        def contacts(px, pz, radius):
            cell = (math.floor(px/4), math.floor(pz/4))
            for x, z, w, d, group in occupied.get(cell, ()):
                if abs(px-x) < w+radius and abs(pz-z) < d+radius:
                    yield group

        opened = False
        driving = False
        for tick in range(36000):
            action = self.trial.lap.events.get(tick)
            if action in ("open_in", "open_out", "close_in", "close_out"):
                opened = action.startswith("open")
            if action in ("board", "park_exit"):
                driving = action == "board"
            x, z = self.trial.lap.position(tick)
            for group in contacts(x, z, 2.8 if driving else .45):
                if not (opened and group == "door"):
                    self.fail(f"{group} blocks route at tick {tick}")
        self.assertIn("door", contacts(*self.origins["door"], .32))
        for x, z in self.trial.placements["actors"]["guard"]:
            for i in range(21):
                self.assertEqual(list(contacts(x + i*.1, z, .4)), [])

    def test_chest_and_opening(self):
        # Check that the scripted view actually sees the lid and the
        # workshop player fits underneath the fully raised door.
        view = self.trial.reference(370*60)
        angle, pitch = math.radians(view["yaw_deg"]), math.radians(view["pitch_deg"])
        lid = next(p for p in self.parts if p["group"] == "lid" and p["d"] > 1)
        distance = (lid["y"]-1.62)/math.tan(pitch)
        self.assertGreater(distance, 0)
        self.assertLess(abs(distance*math.sin(angle)-lid["x"]), lid["w"]/2)
        self.assertLess(abs(-distance*math.cos(angle)-lid["z"]), lid["d"]/2)
        for p in self.parts:
            if p["group"] == "door":
                self.assertGreater(p["y"]-p["h"]/2+2.7, 2)
