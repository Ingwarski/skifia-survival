import json
from pathlib import Path
import unittest

from tools.trial_settings import validate_settings


FIXTURES = Path(__file__).parent / "fixtures" / "engine-evaluation"


class MatchedSettingsTests(unittest.TestCase):
    def setUp(self):
        self.plan = json.loads((FIXTURES / "island.json").read_text(encoding="utf-8"))
        self.settings = json.loads((FIXTURES / "matched_settings.json").read_text(encoding="utf-8"))

    def test_one_profile_for_both_candidates(self):
        validate_settings(self.settings, self.plan)
        self.assertEqual(self.settings["candidates"], self.plan["candidates"])
        self.assertEqual(self.settings["rendering"], self.plan["rendering"])
        self.assertEqual(self.settings["simulation"]["physics_hz"], 60)
        self.assertEqual(self.settings["camera"]["vertical_fov_deg"], 65)
        self.assertEqual(self.settings["status"], "proposed")

    def test_drift_in_shared_controls(self):
        for section, key, value in (
            ("presentation", "scene_msaa_samples", 4),
            ("presentation", "vsync_interval", True),
            ("simulation", "physics_hz", 30),
            ("simulation", "movement", "teleport"),
            ("camera", "vertical_fov_deg", 90),
            ("postprocessing", "motion_blur", True),
            ("workload", "biome_filter", "linear"),
            ("workload", "shadow_cascades", 1),
            ("workload", "storm_rain", 1),
            ("rendering", "dynamic_resolution", True),
        ):
            with self.subTest(section=section, key=key):
                altered = {**self.settings, section: {**self.settings[section], key: value}}
                with self.assertRaisesRegex(ValueError, key):
                    validate_settings(altered, self.plan)

    def test_plan_drift_or_coordinated_fallback(self):
        self.plan["bindings"]["seed"] += 1
        with self.assertRaisesRegex(ValueError, "seed"):
            validate_settings(self.settings, self.plan)
        self.plan["bindings"]["seed"] -= 1
        self.plan["rendering"]["driver"] = "fallback"
        with self.assertRaisesRegex(ValueError, "driver"):
            validate_settings(self.settings, self.plan)
        self.settings["rendering"]["driver"] = "fallback"
        with self.assertRaisesRegex(ValueError, "driver"):
            validate_settings(self.settings, self.plan)

    def test_no_engine_overrides_or_observed_values(self):
        for extra in ({"quality": "low"}, {"actual_renderer": "Forward+"}):
            with self.subTest(extra=extra):
                candidates = [{**self.settings["candidates"][0], **extra},
                              self.settings["candidates"][1]]
                with self.assertRaisesRegex(ValueError, "candidates"):
                    validate_settings({**self.settings, "candidates": candidates}, self.plan)

    def test_missing_evidence_requirements(self):
        self.settings["native_evidence_required_per_candidate"].pop()
        with self.assertRaisesRegex(ValueError, "native_evidence"):
            validate_settings(self.settings, self.plan)
