from contextlib import redirect_stderr, redirect_stdout
from io import StringIO
import json
import plistlib
import subprocess
import unittest
from unittest.mock import patch

from tools import engine_preflight as probe


class EnginePreflightTests(unittest.TestCase):
    def snapshot(self, args=(), *, volume=12_000_000_000, container=12_000_000_000,
                 thermal=b"0\n", raw_disk=None):
        if raw_disk is None:
            raw_disk = plistlib.dumps({"APFSContainerFree": container})
        output = StringIO()
        with patch.object(probe.shutil, "disk_usage") as disk, \
                patch.object(probe.subprocess, "check_output", side_effect=[raw_disk, thermal]), \
                redirect_stdout(output):
            disk.return_value.free = volume
            code = probe.main(args)
        report = json.loads(output.getvalue())
        self.assertEqual(report["status"], {0: "READY_FOR_REVIEW", 1: "HOLD"}[code])
        return code, report

    def test_snapshot_without_estimate_holds(self):
        code, report = self.snapshot()
        self.assertEqual(code, 1)
        self.assertEqual(report["thermal_state"], "nominal")
        self.assertEqual(report["free_bytes"], 12_000_000_000)
        for key in ("peak_bytes", "required_bytes", "shortfall_bytes"):
            self.assertIsNone(report[key])

    def test_exact_fit_and_one_byte_short_for_either_reading(self):
        args = ["--peak-bytes", "2000000000"]
        code, report = self.snapshot(args, volume=2_000_000_000, container=2_000_000_000)
        self.assertEqual(code, 0)
        self.assertEqual(report["required_bytes"], 2_000_000_000)
        self.assertEqual(report["shortfall_bytes"], 0)
        for reading in ("volume", "container"):
            with self.subTest(reading=reading):
                code, report = self.snapshot(args, **{reading: 1_999_999_999})
                self.assertEqual(code, 1)
                self.assertEqual(report["shortfall_bytes"], 1)

    def test_installation_limit_is_never_added_to_working_space(self):
        code, report = self.snapshot(["--peak-bytes", "300000000"],
                                     volume=7_900_000_000, container=7_900_000_000)
        self.assertEqual(code, 0)
        self.assertEqual(report["required_bytes"], report["peak_bytes"])
        self.assertNotIn("reserve_bytes", report)

    def test_bad_disk_reading_holds(self):
        for value in (b"invalid", plistlib.dumps({}), plistlib.dumps({"APFSContainerFree": True}),
                      FileNotFoundError(), subprocess.TimeoutExpired("diskutil", 5)):
            with self.subTest(value=value):
                code, report = self.snapshot(["--peak-bytes", "1"], raw_disk=value)
                self.assertEqual(code, 1)
                self.assertIsNone(report["free_bytes"])
                self.assertIsNone(report["shortfall_bytes"])

    def test_thermal_warning_or_unknown_state_holds(self):
        for reading, expected in ((b"1", "fair"), (b"2", "serious"), (b"3", "critical"),
                                  (b"4", None), (b"", None), (OSError(), None)):
            with self.subTest(reading=reading):
                code, report = self.snapshot(["--peak-bytes", "1"], thermal=reading)
                self.assertEqual(code, 1)
                self.assertEqual(report["thermal_state"], expected)
                self.assertEqual(report["shortfall_bytes"], 0)

    def test_invalid_peak_is_a_usage_error_before_probing(self):
        for value in ("0", "-1", "1.2", "5GB"):
            with self.subTest(value=value), redirect_stderr(StringIO()), \
                    patch.object(probe, "startup_free") as disk, self.assertRaises(SystemExit) as error:
                probe.main(["--peak-bytes", value])
            self.assertEqual(error.exception.code, 2)
            disk.assert_not_called()
