from contextlib import redirect_stdout
import hashlib
from io import StringIO
import json
from pathlib import Path
import re
import unittest
from unittest.mock import patch

from tools.check_island import PLAN, expected_after, load_plan, main, schedule, validate
from tools.engine_preflight import RESERVE


class IslandPlanTests(unittest.TestCase):
    def test_schedule_matches_protocol_and_preflight(self):
        plan = load_plan()
        self.assertEqual(plan["safety"]["startup_reserve_bytes"], RESERVE)
        path = Path(__file__).resolve().parents[1] / "docs/testing/ENGINE_EVALUATION_PROTOCOL.md"
        text = path.read_text(encoding="utf-8")
        route = re.findall(r"^\| (\d+)–(\d+) \| (\w+) \|", text, re.M)
        budgets = re.findall(r"^\| [^|]+ \| (\d+) \| (\d+) \|$", text, re.M)
        self.assertEqual(route, [(str(s["start_s"]), str(s["end_s"]), s["id"].title())
                                 for s in plan["scenes"]])
        self.assertEqual(budgets, [(str(s["target_fps"]), str(s["minimum_fps"]))
                                   for s in plan["scenes"]])

    def test_intervals_cover_each_trial_without_gaps_or_overlaps(self):
        plan = load_plan()
        for trial, laps in [("sustained", 6), ("thermal", 9)]:
            rows = schedule(plan, trial)
            self.assertEqual(rows, schedule(plan, trial))
            self.assertEqual(len(rows), 4 * laps)
            self.assertEqual(rows[0]["start_s"], 0)
            self.assertEqual(rows[-1]["end_s"], 600 * laps)
            self.assertEqual([row["end_s"] for row in rows[:-1]], [row["start_s"] for row in rows[1:]])
            for i, row in enumerate(rows):
                self.assertEqual(row["lap"], i // 4 + 1)
                self.assertEqual(row["end_s"] - row["start_s"], [120, 180, 180, 120][i % 4])

    def test_weather_loops_while_production_accumulates(self):
        plan = load_plan()
        regular = schedule(plan, "sustained")
        thermal = schedule(plan, "thermal")
        self.assertEqual(thermal[:24], regular)
        self.assertEqual([row["weather"] for row in thermal],
                         ["clear_dawn", "clear_daylight", "dusk_before_storm", "storm_clearing_to_dawn"] * 9)
        self.assertEqual(regular[-1]["expected_after"], {"energy": 120, "blanks": 60, "fittings": 60})
        self.assertEqual(thermal[-1]["expected_after"], {"energy": 0, "blanks": 0, "fittings": 90})
        production = validate(plan)["production"]
        self.assertEqual(expected_after(production, 59)["fittings"], 0)
        self.assertEqual(expected_after(production, 60)["fittings"], 1)
        self.assertEqual(expected_after(production, 5460), thermal[-1]["expected_after"])

    def test_fixture_tampering_and_inconsistent_rebinding(self):
        plan = load_plan()
        fixture = json.loads(PLAN.with_name("simulation_and_weather.json").read_bytes())
        fixture["segments"][0]["end_s"] += 1
        changed = json.dumps(fixture).encode()
        original = Path.read_bytes

        def read_fixture(path):
            return changed if path.name == "simulation_and_weather.json" else original(path)

        with patch.object(Path, "read_bytes", read_fixture):
            with self.assertRaisesRegex(ValueError, "SHA-256 mismatch"):
                validate(plan)
            plan["bindings"]["simulation_and_weather_sha256"] = hashlib.sha256(changed).hexdigest()
            with self.assertRaisesRegex(ValueError, "weather.end_s"):
                validate(plan)

    def test_hashes_for_builds_are_provenance_only(self):
        plan = load_plan()
        bindings = plan["bindings"]
        bindings["godot_build_sha256"] = hashlib.sha256(b"synthetic test").hexdigest()
        validate(plan)
        self.assertEqual(plan["status"], "proposed")
        bindings["asset_register_sha256"] = bindings["godot_build_sha256"]
        with self.assertRaisesRegex(ValueError, "asset_register.json"):
            validate(plan)

    def test_reject_changed_comparison_or_unsafe_plan(self):
        for path, value in [
            (("candidates", 0, "renderer"), "Mobile"),
            (("host", "build"), "editor"),
            (("rendering", "dynamic_resolution"), True),
            (("safety", "nominal_before_start_s"), 0),
            (("safety", "stop_thermal_states"), ["critical"]),
            (("safety", "sample_interval_s"), True),
            (("island", "reset_between_laps"), True),
            (("trials", "thermal", "laps"), 6),
            (("scenes", 1, "start_s"), 119),
            (("scenes", 2, "end_s"), 479),
            (("scenes", 2, "active_site_npcs"), 19),
            (("scenes", 3, "minimum_fps"), 29),
            (("scenes", 3, "work"), ["storm"]),
            (("status",), "ready"),
            (("bindings",), {}),
            (("bindings", "seed"), None),
            (("bindings", "terrain_and_biomes_sha256"), None),
            (("bindings", "asset_register_sha256"), None),
            (("bindings", "placements_and_paths_sha256"), None),
            (("bindings", "simulation_and_weather_sha256"), None),
            (("bindings", "unity_build_sha256"), "unknown"),
        ]:
            with self.subTest(path=path):
                plan = record = load_plan()
                for key in path[:-1]:
                    record = record[key]
                record[path[-1]] = value
                with self.assertRaises(ValueError):
                    validate(plan)

    def test_cli_separates_planning_from_native_evidence(self):
        with redirect_stdout(StringIO()) as summary:
            self.assertEqual(main([]), 0)
        self.assertIn("Native trials remain blocked", summary.getvalue())
        missing = sum(v is None for v in load_plan()["bindings"].values())
        self.assertIn(f"{missing} unresolved bindings", summary.getvalue())
        with redirect_stdout(StringIO()) as output:
            self.assertEqual(main(["--schedule", "sustained"]), 0)
        report = json.loads(output.getvalue())
        self.assertEqual(report["status"], "proposed")
        self.assertEqual(report["intervals"], schedule(load_plan(), "sustained"))


if __name__ == "__main__":
    unittest.main()
