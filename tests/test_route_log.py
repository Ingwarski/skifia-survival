import unittest

from tools.check_route_log import FIELDS, RATES, Trial, check, load_plan, read_bindings


class RouteLogTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.trial = Trial(read_bindings(load_plan()["bindings"]))
        cls.samples = []
        for second in range(301):
            goal = cls.trial.reference(second * 60)
            values = (7777, second * 1000, second * 60, 40, 0, goal["east_m"], goal["south_m"],
                      2, goal["yaw_deg"], goal["pitch_deg"], int(goal["locomotion"] == "swim"),
                      "run" if second < 300 else "complete")
            cls.samples.append(dict(zip(FIELDS, map(str, values))))

    def test_all_caps(self):
        for rate in RATES:
            rows = [dict(row, cap=str(rate)) for row in self.samples]
            self.assertEqual(check(rows, rate, self.trial)["checkpoints"], 301)

    def test_reject_interference_and_incomplete_routes(self):
        for name, value in [("epoch_ms", "88"), ("elapsed_ms", "40251"), ("status", "interrupted"),
                            ("vsync", "1"), ("cap", "60"), ("tick", "0"), ("yaw", "nan"),
                            ("swim", "0"), ("south", "-1317"), ("east", "0"), ("pitch", "-90")]:
            rows = self.samples.copy()
            rows[40] = dict(rows[40], **{name: value})
            with self.subTest(field=name), self.assertRaises(ValueError):
                check(rows, 40, self.trial)
        with self.assertRaises(ValueError):
            check(self.samples[:-1], 40, self.trial)
