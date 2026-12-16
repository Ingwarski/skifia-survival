from pathlib import Path
from tempfile import TemporaryDirectory
import unittest

from tools.size_budget import installed_size, within_limit


class SizeBudgetTests(unittest.TestCase):
    def setUp(self):
        scratch = TemporaryDirectory()
        self.addCleanup(scratch.cleanup)
        self.root = Path(scratch.name)
        self.app = self.root / "Скіфія.app"
        self.app.mkdir()

    def test_decimal_boundary_without_allocating_gigabytes(self):
        self.assertTrue(within_limit(10_000_000_000))
        self.assertFalse(within_limit(10_000_000_001))

    def test_reject_empty(self):
        self.assertFalse(within_limit(installed_size([self.app])))

    def test_nested_data_and_additional_required_content(self):
        content = self.app / "Contents"
        content.mkdir()
        (content / "data").write_bytes(b"abc")
        extra = self.root / "required"
        extra.write_bytes(b"12345")
        self.assertEqual(installed_size([self.app, extra]), 8)

    def test_overlapping_paths(self):
        with self.assertRaises(ValueError):
            installed_size([self.root, self.app])

    def test_missing_content(self):
        with self.assertRaises(FileNotFoundError):
            installed_size([self.app, self.root / "missing"])

    def test_external_link(self):
        (self.root / "outside").touch()
        (self.app / "alias").symlink_to("../outside")
        with self.assertRaises(ValueError):
            installed_size([self.app])

    def test_relative_link_counts_only_link_and_original(self):
        (self.app / "data").write_bytes(b"123")
        link = self.app / "alias"
        link.symlink_to("data")
        self.assertEqual(installed_size([self.app]), 3 + link.lstat().st_size)
