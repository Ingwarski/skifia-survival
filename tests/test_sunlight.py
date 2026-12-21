"""Run the shared sky and reflection math without launching Unity."""
from pathlib import Path
import shutil
import subprocess
from tempfile import TemporaryDirectory
import unittest


class SunlightTests(unittest.TestCase):
    @unittest.skipUnless(shutil.which("clang++"), "The shader probe uses Clang vector types")
    def test_radiance_and_horizon(self):
        source = Path(__file__).parent / "engine" / "SunlightProbe.cpp"
        with TemporaryDirectory() as work:
            probe = Path(work) / "sunlight"
            subprocess.run(["clang++", "-std=c++17", source, "-o", probe], check=True)
            subprocess.run([probe], check=True)
