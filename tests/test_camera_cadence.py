"""Synthetic camera counters and replay clocks, independent of GPU measurements."""
import json
import unittest

from tools.check_camera_cadence import check


def marker(second, counts):
    return f"SKIFIA_CAMERA second={second} cumulative=" + ",".join(map(str, counts))


def outing(seconds=600):
    counts = [3 + 60 * i for i in range(seconds + 1)]
    log = [marker(i, counts[i:i + 120]) for i in range(0, len(counts), 120)]
    trace = [json.dumps(dict(tick=i * 60, elapsed_s=i)) for i in range(seconds + 1)]
    return log, trace


class CameraCadenceTests(unittest.TestCase):
    def test_complete_runs_and_initial_count(self):
        for seconds in (600, 3600, 5400):
            log, trace = outing(seconds)
            log.insert(1, "Unrelated Unity log line")
            trace.insert(370, '{"tick":22141,"elapsed_s":369.016}')
            result = check(log, trace)
            self.assertEqual(result["seconds"], seconds)
            self.assertEqual(result["renders"], seconds * 60)
            self.assertEqual(result["camera_hz"], 60)
            self.assertEqual(len(result["laps"]), seconds // 600)
            for i, lap in enumerate(result["laps"], 1):
                self.assertEqual((lap["lap"], lap["camera_hz"], lap["low10_hz"]), (i, 60, 60))

    def test_last_window_uses_actual_elapsed_time(self):
        log, trace = outing()
        trace[-1] = '{"tick":36000,"elapsed_s":600.1}'
        log[-1] = marker(600, [35973])
        result = check(log, trace)
        self.assertAlmostEqual(result["camera_hz"], 35970 / 600.1)
        self.assertAlmostEqual(result["low10_hz"], 570 / 10.1)
        self.assertEqual(result["low10_start_s"], 590)
        self.assertAlmostEqual(result["laps"][0]["low10_span_s"], 10.1)

    def test_invalid_chunks(self):
        log, trace = outing()
        for bad in ([], log[:-1], log[1:], log + log[-1:], log[:2] + log[1:],
                    [log[1], log[0]] + log[2:], [log[0] + ","] + log[1:],
                    [marker(0, range(119))] + log[1:], [marker(0, range(121))] + log[1:],
                    log[:-1] + [marker(600, [35943])], log[:-1] + [marker(600, [1])],
                    log[:-1] + [marker(600, [2**31])], log[:-1] + [marker(600, [1.5])]):
            with self.assertRaises(ValueError):
                check(bad, trace)

    def test_invalid_checkpoints(self):
        log, trace = outing()
        for bad in ([], trace[1:], trace[:-1], trace[:15] + trace[16:], trace + trace[-1:],
                    trace[:5] + trace[4:], trace[:500] + ["{}"] + trace[501:]):
            with self.assertRaises(ValueError):
                check(log, bad)
        for value in ("NaN", "Infinity", "null", "true", '"600"', "599", "601", "600.251"):
            with self.assertRaises(ValueError):
                check(log, trace[:-1] + ['{"tick":36000,"elapsed_s":' + value + '}'])
        with self.assertRaises(ValueError):
            check(*outing(1200))
        with self.assertRaises(ValueError):
            check(log, outing(3600)[1])
