from copy import deepcopy
import json
import math
from pathlib import Path
import unittest

from tools.trial_world import actor_targets, validate_world


FIXTURES = Path(__file__).resolve().parent / "fixtures/engine-evaluation"


def load(name):
    return json.loads((FIXTURES / (name + ".json")).read_bytes())


class TrialWorldTests(unittest.TestCase):
    def setUp(self):
        self.world = load("initial_world")
        self.placements = load("placements_and_paths")
        self.simulation = load("simulation_and_weather")
        validate_world(self.world, self.placements, self.simulation)

    def test_supplies_last_the_entire_trial_without_refills(self):
        player, storage, machine = (self.world[key] for key in ("player", "storage", "workshop"))
        production = self.simulation["production"]
        for laps, expected in [(6, (6, 3, 120, 60, 60)), (9, (9, 0, 0, 0, 90))]:
            ticks = laps * self.world["clock"]["lap_s"] // production["tick_s"]
            taken = laps * storage["transfer_per_lap"]
            result = (player["scrap"] + taken, storage["scrap"] - taken,
                      machine["energy"] - ticks * production["energy_per_tick"],
                      machine["blanks"] - ticks * production["blanks_per_tick"],
                      machine["fittings"] + ticks * production["fittings_per_tick"])
            self.assertEqual(result, expected)
            self.assertLessEqual(result[0], player["scrap_capacity"])
            self.assertLessEqual(result[-1], machine["output_capacity"])

    def test_patrols_start_at_assigned_positions_and_reverse(self):
        def targets(tick):
            return actor_targets(self.world, self.placements, tick)

        start = targets(0)
        self.assertEqual(len(start), 23)
        self.assertEqual(start["guard_20"], [976, 1184])
        self.assertEqual(start["wildlife_03"], [784, 1014])
        self.assertEqual([targets(tick)["guard_01"][0] for tick in (0, 60, 120, 180, 240)],
                         [888, 889, 890, 889, 888])
        trail = start["wildlife_01"]
        self.assertAlmostEqual(math.dist(trail, targets(60)["wildlife_01"]), 1.5)
        # At 20 s the animal has travelled 30 m, passing the far end once.
        self.assertAlmostEqual(math.dist(trail, targets(1200)["wildlife_01"]),
                               2 * math.dist(trail, [582, 1136]) - 30)
        self.assertNotEqual(targets(36000)["wildlife_01"], trail)
        for invalid in (-1, 0.5, True):
            with self.assertRaises(ValueError):
                targets(invalid)

    def test_changed_rules_and_rebound_dependencies_fail(self):
        for source, path, changed in [
            ("world", ("seed",), 1702),
            ("world", ("persistent_writes",), True),
            ("world", ("clock", "reset_between_laps"), True),
            ("world", ("clock", "step_hz"), 30),
            ("world", ("player", "position_m"), [1280, 786]),
            ("world", ("player", "camera", "pitch_deg"), 6),
            ("world", ("player", "scrap"), False),
            ("world", ("storage", "transfer_per_lap"), 2),
            ("world", ("vehicle", "occupied"), True),
            ("world", ("door", "open"), 0),
            ("world", ("workshop", "fittings"), 1),
            ("world", ("patrols", "guards", "ids", 0), "guard_02"),
            ("placements", ("actors", "guard", 3), [888, 1088]),
            ("placements", ("actors", "wildlife_paths", 0), []),
            ("placements", ("actors", "machine"), None),
            ("placements", ("route", 0, "east_m"), 785),
            ("simulation", ("segments",), []),
            ("simulation", ("production", "initial_energy"), 359),
        ]:
            with self.subTest(source=source, path=path):
                inputs = dict(world=self.world, placements=self.placements, simulation=self.simulation)
                inputs[source] = node = deepcopy(inputs[source])
                for key in path[:-1]:
                    node = node[key]
                node[path[-1]] = changed
                with self.assertRaises(ValueError):
                    validate_world(**inputs)
