"""Synthetic Metal windows and B2 actions. No game or player data required."""
from datetime import datetime, timezone
import json
from pathlib import Path
import tempfile
import unittest

from tools.check_b2_frames import check


SHA = "a" * 40


def utc(t):
    return datetime.fromtimestamp(t, timezone.utc).isoformat(timespec="milliseconds")


def window(t, peak=16.67, *, wait=25.2, gpu=8.1, skipped=None, late=None):
    stats = {
        "Start Date": utc(t), "End Date": utc(t + 1), "Total Duration (sec)": 1,
        "Frame-On-Glass Interval Stats": {
            "Count": 60 if peak < 33 else 58, "Total (ms)": 1000, "Max (ms)": peak},
        "Presented Frame Stats": {"On-GPU Walltime Stats": {"Max (ms)": gpu},
                                  "Next Drawable Wait Walltime Stats": {"Max (ms)": wait}},
    }
    if skipped is not None:
        stats["Skipped Frame Stats"] = {"Frame Count": skipped}
    if late is not None:
        stats["On-Glass Present Lateness Stats"] = {"Max (ms)": late}
    return {"PID": 12, "Layers": [{"Performance Stats": stats}]}


class B2FrameTests(unittest.TestCase):
    def setUp(self):
        tmp = tempfile.TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        self.prefix = Path(tmp.name) / "b1"
        self.write(".appstart", {"pid": 12, "revision": SHA, "utc": utc(0)})
        self.write(".finish", {"pid": 12, "utc": utc(9)})
        self.prefix.with_name("inputs.json").write_text(
            json.dumps({"agents": [{"engine": "unity", "revision": SHA}]}), encoding="utf-8")
        self.rows = [window(i, peak) for i, peak in enumerate([100, 50, 33, 16.67, 49.5, 16.67, 16.67, 100])]
        self.write(".metal", *self.rows)
        self.actions((.5, "done label:beach"), (1.3, "start shot:bar"), (1.7, "shot bar"),
                     (2.5, "done shot:bar"), (4.6, "start e"), (5, "done label:measure"),
                     (7, "done label:endmeasure"), (7.5, "done label:exit"))

    def write(self, suffix, *records):
        self.prefix.with_suffix(suffix).write_text(
            "\n".join(json.dumps(r, indent=2) for r in records), encoding="utf-8")

    def actions(self, *entries):
        self.write(".actions", *[dict(utc=utc(t), epoch=t, event=name) for t, name in entries])

    def chest_log(self):
        lines = []
        for i, (t, panel, gui) in enumerate(((5.1, "none", .39), (5.15, "open", 16.25),
                                             (5.4, "close", 1), (5.7, "open", 1.3),
                                             (6, "close", 1), (6.2, "open", 1.1),
                                             (6.6, "close", 1), (7.2, "open", 9))):
            frame = 10 + 2 * i
            if panel == "open":
                lines.append(f"UNITY_B_AIM frame={frame} crouched=False piece=Chest distance=2.15 home=True door=")
            stamp = utc(t).replace("+00:00", "1230Z")
            lines.append(f"UNITY_B_FRAME frame={frame} utc={stamp} update_ms=26.67 input_ms=2.38 "
                         f"gui_ms={gui} cursor_ms=1.39 save_ms=0.00 gc=0 panel={panel}")
        lines.append("UNITY_B_FRAMES updates=450 over25=8 worst_ms=26.67 recorded=8 dropped=0")
        return "\n".join(lines)

    def test_first_chest_separates_unity_cost_from_display_window(self):
        self.write(".metal", *self.rows[:5], window(5, 33.33), *self.rows[6:])
        self.prefix.with_suffix(".player.log").write_text(self.chest_log(), encoding="utf-8")
        self.assertNotIn("first_chest", check(self.prefix))
        result = check(self.prefix, first_chest=True)["first_chest"]
        self.assertNotIn("cursor", result)
        self.assertEqual(result["first_open"]["frame"], 12)
        self.assertEqual(result["first_open"]["gui_ms"], 16.25)
        self.assertEqual(result["previous_recorded_update"]["frame"], 10)
        self.assertEqual(result["metal_window"]["max_ms"], 33.33)
        self.assertEqual(result["later_opens"], 2)
        self.assertAlmostEqual(result["later_gui_median_ms"], 1.2)

    def test_cursor_writes_are_attributed_to_updates_inside_the_first_span(self):
        log = self.chest_log().replace(
            "gc=0 panel=", "gc=0 lock_ms=0.26 visible_ms=0 lock_writes=1 visible_writes=0 panel=")
        log = log.replace("update_ms=26.67", "update_ms=33.33", 2)
        log = log.replace("lock_ms=0.26", "lock_ms=0", 1).replace("lock_writes=1", "lock_writes=0", 1)
        path = self.prefix.with_suffix(".player.log")
        path.write_text(log, encoding="utf-8")
        result = check(self.prefix, first_chest=True)["first_chest"]
        self.assertEqual(result["first_open"]["lock_ms"], .26)
        self.assertEqual(result["cursor"], dict(panel_lock_writes=6, panel_visible_writes=0,
                                               panel_lock_max_ms=.26, panel_visible_max_ms=0,
                                               slow_updates=2, slow_updates_with_writes=1))
        for field in ("visible_ms=-1", "visible_ms=nan", "visible_ms=1", ""):
            with self.subTest(field=field):
                path.write_text(log.replace("visible_ms=0", field, 1), encoding="utf-8")
                with self.assertRaises(ValueError):
                    check(self.prefix, first_chest=True)

    def test_first_chest_rejects_invalid_diagnostics(self):
        log = self.chest_log()
        for old, new in (("AIM frame=12", "AIM frame=13"), ("piece=Chest", "piece=Door"),
                         ("crouched=False", "crouched=True"), ("home=True", "home=False"),
                         ("panel=close", "panel=none"), ("gui_ms=16.25", "gui_ms=nan"),
                         ("recorded=8", "recorded=9"), ("dropped=0", "dropped=1"),
                         ("05.1001230Z", "invalid"), ("05.1", "04.1")):
            with self.subTest(change=old):
                self.prefix.with_suffix(".player.log").write_text(log.replace(old, new), encoding="utf-8")
                with self.assertRaises((ValueError, KeyError)):
                    check(self.prefix, first_chest=True)

    def test_captures_helpers_and_boundaries(self):
        result = check(self.prefix, SHA, require_measure=True)
        self.assertEqual((result["revision"], result["pid"]), (SHA, 12))
        self.assertEqual(result["all"]["windows"], 6)
        self.assertEqual(result["all"]["fps"], 59)
        self.assertEqual(result["all"]["longest_ms"], 50)
        self.assertEqual(result["all"]["including_edges_ms"], 100)
        self.assertEqual(result["all"]["windows_ge_32_5_ms"], 3)
        self.assertEqual(result["all"]["windows_ge_49_5_ms"], 2)
        self.assertEqual(result["capture"]["windows"], 1)
        self.assertEqual(result["without_capture"]["windows"], 5)
        self.assertEqual(result["inferred_helper_start"]["windows"], 1)
        self.assertEqual(result["neither"]["longest_ms"], 33)
        first, second = result["gaps"]
        self.assertTrue(first["capture"])
        for group in (first, result["all"]):
            self.assertIsNone(group["skipped_frames"])
            self.assertIsNone(group["on_glass_lateness_max_ms"])
        self.assertEqual(second["events"], ["start e"])
        self.assertEqual((second["gpu_max_ms"], second["drawable_wait_max_ms"]), (8.1, 25.2))
        span, = result["measurements"]
        self.assertEqual((span["windows"], span["fps"]), (2, 60))

    def test_skips_and_lateness_use_complete_windows_only(self):
        self.actions((.5, "done label:measure"), (4.5, "done label:endmeasure"))
        self.write(".metal", window(0, 100, skipped=9, late=80),
                   window(1, 50, skipped=2, late=16.67), window(2, 33, skipped=1, late=5),
                   window(3, skipped=0, late=0), window(4, 100, skipped=8, late=70))
        result = check(self.prefix)
        gap, = result["gaps"]
        self.assertEqual((gap["skipped_frames"], gap["on_glass_lateness_max_ms"]), (2, 16.67))
        span, = result["measurements"]
        self.assertEqual((span["skipped_frames"], span["on_glass_lateness_max_ms"]), (3, 16.67))
        self.assertIsNone(result["capture"]["skipped_frames"])
        self.assertIsNone(result["capture"]["on_glass_lateness_max_ms"])

    def test_partial_presentation_metrics_are_independently_unavailable(self):
        self.actions((0, "done label:measure"), (2, "done label:endmeasure"))
        for partial, expected in ((window(1, late=0), (None, 0)), (window(1, skipped=0), (0, None))):
            with self.subTest(expected=expected):
                self.write(".metal", window(0, skipped=0, late=0), partial)
                span, = check(self.prefix)["measurements"]
                self.assertEqual((span["skipped_frames"], span["on_glass_lateness_max_ms"]), expected)

    def test_invalid_presentation_metrics(self):
        for values in (dict(skipped=-1), dict(skipped=1.5), dict(skipped=True),
                       dict(late=-.1), dict(late=float("nan"))):
            with self.subTest(values=values):
                self.write(".metal", self.rows[0], window(1, **values), *self.rows[2:])
                with self.assertRaises(ValueError):
                    check(self.prefix)

    def test_drawable_wait_overlap_counts_only_complete_windows(self):
        self.actions((.5, "done label:measure"), (5.5, "done label:endmeasure"))
        self.write(".metal", window(0, 50, wait=45, gpu=30),
                   window(1, 32.5, wait=1000 / 60), window(2, 33.33, wait=16.666, gpu=12),
                   window(3, 16.67, wait=19), window(4, 32.49, wait=17),
                   window(5, 50, wait=44, gpu=25))
        span, = check(self.prefix)["measurements"]
        self.assertEqual(span["windows"], 4)
        self.assertEqual(span["windows_ge_32_5_ms"], 2)
        self.assertEqual(span["windows_wait_ge_60hz_refresh"], 3)
        self.assertEqual(span["slow_windows_wait_ge_60hz_refresh"], 1)
        self.assertEqual(span["ordinary_windows_wait_ge_60hz_refresh"], 2)
        self.assertEqual((span["drawable_wait_max_ms"], span["gpu_max_ms"]), (19, 12))

    def test_empty_capture_has_no_waits_or_maxima(self):
        self.actions((.5, "done label:measure"), (5.5, "done label:endmeasure"))
        empty = check(self.prefix)["capture"]
        self.assertEqual(empty["windows_wait_ge_60hz_refresh"], 0)
        self.assertEqual(empty["slow_windows_wait_ge_60hz_refresh"], 0)
        self.assertEqual(empty["ordinary_windows_wait_ge_60hz_refresh"], 0)
        self.assertIsNone(empty["drawable_wait_max_ms"])
        self.assertIsNone(empty["gpu_max_ms"])

    def test_clean_spans_keep_inferred_starts_and_edge_peaks(self):
        self.actions((.2, "done label:measure"), (3, "done label:endmeasure"),
                     (3.1, "done label:measure"), (6, "enter crouch"), (7, "done label:endmeasure"))
        first, second = check(self.prefix)["measurements"]
        self.assertEqual(first["including_edges_ms"], 100)
        self.assertEqual(second["windows"], 3)
        self.assertEqual(second["inferred_helper_windows"], 1)

    def test_manifest_and_pid_binding(self):
        with self.assertRaises(ValueError):
            check(self.prefix, "b" * 40)
        self.prefix.with_name("inputs.json").unlink()
        self.assertEqual(check(self.prefix, SHA)["revision"], SHA)
        with self.assertRaises(ValueError):
            check(self.prefix)
        self.write(".finish", dict(pid=91, utc=utc(9)))
        with self.assertRaises(ValueError):
            check(self.prefix, SHA)

    def test_missing_duplicate_and_inconsistent_metal_data(self):
        for bad in (dict(window(1), PID=24), window(0), window(2), window(1, float("nan")), window(1, -5)):
            self.write(".metal", self.rows[0], bad, *self.rows[2:])
            with self.assertRaises(ValueError):
                check(self.prefix)
        self.write(".metal", *self.rows[:-1])
        with self.assertRaises(ValueError):
            check(self.prefix)

    def test_bad_measurements_and_ambiguous_captures(self):
        for entries in ([], [(1, "done label:measure")], [(1, "done label:endmeasure")],
                        [(2, "done label:measure"), (1, "done label:endmeasure")],
                        [(1, "done label:measure"), (1.5, "done label:endmeasure")],
                        [(1, "start shot:open"), (2, "shot closed")],
                        [(1, "done label:measure"), (2, "done label:measure"), (6, "done label:endmeasure")],
                        [(1, "start shot:test"), (2, "done label:measure"),
                         (2.1, "shot test"), (4, "done label:endmeasure")]):
            self.actions((.5, "done label:beach"), *entries, (7.5, "done label:exit"))
            with self.assertRaises(ValueError):
                check(self.prefix, require_measure=True)


class MovementRouteTests(unittest.TestCase):
    def route(self):
        from tools.b2_walk import run
        now = 1.5

        def wait(seconds):
            nonlocal now
            now += seconds

        return run(walk=lambda key, seconds: wait(seconds + .42),
                   look=lambda dx, dy: wait(.65), wait=wait, clock=lambda: now)

    def test_single_driver_and_capture_free_route(self):
        from tools.b2_walk import validate
        rows = self.route()
        validate(rows)
        self.assertEqual(sum(v["event"] == "start walk:w:3" for v in rows), 4)
        self.assertEqual(sum(v["event"] == "start walk:s:3" for v in rows), 3)
        for field, value in (("driver_pid", -1), ("event", "start shot:aim"), ("epoch", 4.6)):
            edited = [dict(row) for row in rows]
            edited[2][field] = value
            with self.subTest(field=field), self.assertRaises(ValueError):
                validate(edited)
        with self.assertRaises(ValueError):
            validate(rows[:-1])

    def test_interrupted_control_does_not_finish_route(self):
        from tools.b2_walk import run

        def abort(*args):
            raise RuntimeError("lost focus")

        with self.assertRaisesRegex(RuntimeError, "lost focus"):
            run(walk=abort, look=abort, wait=lambda seconds: None)

    def test_windows_aligned_with_phases_and_driver(self):
        with tempfile.TemporaryDirectory() as scratch:
            prefix = Path(scratch) / "walk"

            def save(suffix, data):
                prefix.with_suffix(suffix).write_text("\n".join(map(json.dumps, data)), encoding="utf-8")

            rows = self.route()
            save(".appstart", [dict(pid=12, revision=SHA, utc=utc(0))])
            save(".actions", rows)
            save(".metal", [window(i, 33.33 if i == 18 else 16.67, skipped=int(i == 18), late=0)
                            for i in range(65)])
            result = check(prefix, SHA, movement=True)
            phases = result["measurements"]
            self.assertEqual([p["phase"] for p in phases], ["stationary", "straight", "doorway"])
            self.assertEqual([p["skipped_frames"] for p in phases], [0, 1, 0])
            self.assertEqual(phases[1]["slow_windows"][0]["start"], 18)
            rows[5]["driver_pid"] += 1
            save(".actions", rows)
            with self.assertRaisesRegex(ValueError, "one recorded driver"):
                check(prefix, SHA, movement=True)
