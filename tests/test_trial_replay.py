from copy import deepcopy
import hashlib
from io import StringIO
import json
from math import atan2, degrees, dist, hypot
from pathlib import Path
import unittest
from unittest.mock import patch

from tools.check_island import PLAN, load_plan, read_bindings, validate
from tools.check_replay import Trial
from tools.trial_replay import LAP, HZ


class ReplayTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.plan = load_plan()
        cls.trial = Trial(read_bindings(cls.plan["bindings"]))
        cls.lap = cls.trial.lap

    def test_every_tick_reaches_all_waypoints_without_repositioning(self):
        waypoints = {r["t_s"]*HZ: (r["east_m"], r["south_m"]) for r in self.trial.placements["route"]}
        self.assertEqual(len(waypoints), 36)
        east, south = waypoints[0]
        actions = {}
        prior = self.lap.sample(0)
        for tick in range(LAP):
            frame = self.lap.sample(tick)
            self.assertLess(abs((frame["yaw_deg"]-prior["yaw_deg"]+180)%360-180), 2)
            self.assertLess(abs(frame["pitch_deg"]-prior["pitch_deg"]), 1)
            prior = frame
            if frame["action"]:
                actions[tick] = frame["action"]
            if tick in waypoints:
                self.assertLess(dist([east, south], waypoints[tick]), 1e-5)
            if tick % HZ == 0:
                self.assertLess(dist([east, south], self.lap.position(tick)), 1e-5)
            speed = hypot(frame["east_mps"], frame["south_mps"])
            if frame["mode"] == "idle":
                self.assertEqual(speed, 0)
            self.assertLess(speed, 12 if frame["mode"] == "drive" else 6)
            east += frame["east_mps"]/HZ
            south += frame["south_mps"]/HZ
        self.assertLess(dist((east,south), waypoints[0]), 1e-5)
        self.assertEqual(actions, self.lap.events)
        self.assertEqual(len(actions), 9)

    def test_parking_orientation_supports_the_next_lap(self):
        for t in (550*HZ-1, LAP+480*HZ):
            frame = self.lap.sample(t)
            heading = degrees(atan2(frame["east_mps"], -frame["south_mps"]))
            self.assertAlmostEqual(heading, self.trial.world["vehicle"]["yaw_deg"], delta=2)
        for t in range(548*HZ, 550*HZ):
            self.assertLess(dist(self.lap.position(t), [960, 1264]), 8)

    def test_seam_clock_and_camera(self):
        self.assertEqual(self.lap.sample(0), self.lap.sample(LAP))
        self.assertEqual(self.lap.sample(169*HZ)["yaw_deg"], 2)
        for t, mode in [(0, "walk"), (28,"swim"), (71,"walk"), (120,"run"),
                        (300,"walk"), (367,"idle"), (480,"drive"), (550,"run")]:
            self.assertEqual(self.lap.sample(t*HZ)["mode"], mode)
        for tick in (-1, 1.5, True):
            with self.assertRaises(ValueError):
                self.lap.sample(tick)
        for i in (1, 5, 8):
            end = self.trial.reference(i*LAP)
            self.assertEqual(end["player_scrap"], i)
            self.assertEqual(end["storage_scrap"], 9-i)
            self.assertEqual(end["actions_done"], 9*i)
            self.assertEqual(end["fittings"], 10*i)
            self.assertEqual(end["weather"], "clear_dawn")
            self.assertFalse(end["door_open"] or end["vehicle_occupied"] or end["storage_open"])

    def test_state_changes_after_each_edge_and_only_once(self):
        for tick, field, before, after in [
            (22140, "storage_open", False, True), (23160, "player_scrap", 0, 1),
            (24000, "storage_open", True, False), (28500, "vehicle_occupied", False, True),
            (33000, "vehicle_occupied", True, False), (34482, "door_open", False, True),
            (34521, "door_open", True, False), (34770, "door_open", False, True),
            (34818, "door_open", True, False)
        ]:
            self.assertEqual(self.trial.reference(tick)[field], before)
            self.assertEqual(self.trial.reference(tick+1)[field], after)
            self.assertEqual(self.trial.reference(tick+2)[field], after)
            self.assertTrue(self.lap.sample(tick+LAP)["action"])
            self.assertEqual(self.lap.sample(tick+LAP+1)["action"], "")
            if field == "door_open":
                self.assertLess(dist(self.lap.position(tick), [861, 1236]), 1.6)

    def test_command_is_distinct_from_observed_travel(self):
        for tick, requested, observed in [
            (28*HZ, "swim", "foot"), (39*HZ, "swim", "swim"), (71*HZ, "walk", "swim"),
            (475*HZ, "idle", "foot"), (475*HZ+1, "idle", "vehicle"),
            (550*HZ, "run", "vehicle"), (550*HZ+1, "run", "foot")
        ]:
            row = self.trial.reference(tick)
            self.assertEqual((row["mode"], row["locomotion"]), (requested, observed))

    def test_exact_counts_and_reject_coercion(self):
        for second, count in [(119,0), (120,3), (299,3), (300,20), (479,20), (480,0)]:
            self.assertEqual(len(self.trial.reference(second*HZ)["actors"]), count)
        for tick, changed in [
            (0, {"tick": False}), (0, {"elapsed_s": -.01}), (0, {"elapsed_s": float("nan")}),
            (39*HZ, {"locomotion": "foot"}), (300*HZ, {"actors": {}}), (0, {"east_m": float("inf")}),
            (3600, {"fittings": 0}), (LAP, {"storage_scrap": 9}),
            (34483, {"door_open": False}), (34521, {"door_open": 1}),
            (22141, {"actions_done": 0}), (LAP, {"vehicle_m": [958,1264]}),
            (0, {"unexpected": 0}), (0, {"pitch_deg": "-6"}), (0, {"mode": "drive"})
        ]:
            target = self.trial.reference(tick)
            with self.subTest(changed=changed), self.assertRaises(ValueError):
                self.trial.compare({**target, **changed}, target)

    def test_limits_and_wrap_are_inclusive(self):
        for sec, radius in [(0,.5), (15,1.5), (40,2), (130,2), (369,.5), (480,.5),
                            (490,3), (550,.5), (575,.5), (590,2)]:
            target = self.trial.reference(sec*HZ)
            sample = dict(target, east_m=target["east_m"]+.6*radius, south_m=target["south_m"]+.8*radius)
            self.trial.compare(sample, target)
            with self.assertRaisesRegex(ValueError, "player"):
                self.trial.compare(dict(sample, south_m=sample["south_m"]+.001), target)
        target = dict(self.trial.reference(0), yaw_deg=359)
        for key, edge in [("yaw_deg",1), ("pitch_deg",-4), ("vertical_fov_deg",65.2), ("elapsed_s",.25)]:
            self.trial.compare(dict(target, **{key: edge}), target)
            with self.assertRaisesRegex(ValueError, key):
                self.trial.compare(dict(target, **{key: edge+.001}), target)
        target = self.trial.reference(300*HZ)
        actual = deepcopy(target)
        actual["actors"]["guard_01"][0] += 1.01
        with self.assertRaisesRegex(ValueError, "guard_01"):
            self.trial.compare(actual, target)

    def test_stream_and_pair_must_agree(self):
        ticks = list(self.trial.ticks(1))
        self.assertEqual((len(ticks), ticks[0], ticks[-1]), (614, 0, LAP))
        self.assertEqual(ticks, sorted(set(ticks)))
        for t in self.lap.events:
            self.assertTrue({t, t+1}.issubset(ticks))
        rows = [json.dumps(self.trial.reference(t))+'\n' for t in ticks]
        sample = ''.join(rows)
        total, _ = self.trial.check(1, [StringIO(sample), StringIO(sample)])
        self.assertEqual(total, 614)
        for bad in [rows[1], rows[0]*2, rows[0]+'{', 'x'*16385, sample+rows[0],
                    rows[0].replace('{"tick":', '{"tick":0,"tick":')]:
            with self.assertRaises(ValueError):
                self.trial.check(1, [StringIO(bad)])
        start = self.trial.reference(0)
        pair = [StringIO(json.dumps(dict(start, east_m=x))+'\n') for x in (785.6, 786.4)]
        with self.assertRaisesRegex(ValueError, "Trace 2, row 1, tick 0. player"):
            self.trial.check(1, pair)
        i = ticks.index(22141)
        earlier = json.dumps(dict(self.trial.reference(22141), elapsed_s=369))
        with self.assertRaisesRegex(ValueError, "Elapsed time"):
            self.trial.check(1, [StringIO(''.join(rows[:i])+earlier)])

    def test_trials_and_continuous_production(self):
        for n, count in [(6, 3679), (9, 5518)]:
            size, end = self.trial.check(n)
            self.assertEqual(size, count)
            self.assertEqual((end["fittings"], end["player_scrap"], end["actions_done"]), (10*n,n,9*n))
            self.assertEqual((end["energy"], end["blanks"]), (360-40*n, 180-20*n))

    def test_rebinding_cannot_change_the_workload(self):
        original = Path.read_bytes
        for name, path in [("checkpoint_tolerances", ("yaw_deg",)),
                           ("input_and_camera_replay", ("motion",1,"east_mps")),
                           ("initial_world", ("player","position_m",1)),
                           ("matched_settings", ("camera","vertical_fov_deg"))]:
            fixture = PLAN.with_name(name+".json")
            data = obj = json.loads(fixture.read_bytes())
            for key in path[:-1]:
                obj = obj[key]
            obj[path[-1]] += 1
            changed = json.dumps(data).encode()
            plan = deepcopy(self.plan)
            with patch.object(Path, "read_bytes", lambda p: changed if p==fixture else original(p)):
                with self.assertRaisesRegex(ValueError, "SHA-256 mismatch"):
                    validate(plan)
                plan["bindings"][name+"_sha256"] = hashlib.sha256(changed).hexdigest()
                with self.assertRaisesRegex(ValueError, name):
                    validate(plan)
                plan["bindings"][name+"_sha256"] = None
                with self.assertRaisesRegex(ValueError, name):
                    validate(plan)


if __name__ == "__main__":
    unittest.main()
