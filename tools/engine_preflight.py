"""Screen startup storage and thermal state once, before a manual engine test review."""
import argparse
import json
import plistlib
import shutil
import subprocess
from xml.parsers.expat import ExpatError


DATA = "/System/Volumes/Data"
THERMAL = {b"0": "nominal", b"1": "fair", b"2": "serious", b"3": "critical"}


def startup_free():
    """Use the lower reading. Both views can describe the same pool of space."""
    try:
        volume = shutil.disk_usage(DATA).free
        raw = subprocess.check_output(
            ["/usr/sbin/diskutil", "info", "-plist", DATA],
            stderr=subprocess.DEVNULL, timeout=5)
        container = plistlib.loads(raw)["APFSContainerFree"]
    except (OSError, subprocess.SubprocessError, plistlib.InvalidFileException,
            ExpatError, KeyError, TypeError, ValueError):
        return None
    if any(type(value) is not int or value < 0 for value in (volume, container)):
        return None
    return min(volume, container)


def thermal_state():
    try:
        raw = subprocess.check_output(
            ["/usr/bin/osascript", "-l", "JavaScript", "-e",
             'ObjC.import("Foundation"); $.NSProcessInfo.processInfo.thermalState'],
            stderr=subprocess.DEVNULL, timeout=5)
    except (OSError, subprocess.SubprocessError):
        return None
    return THERMAL.get(raw.strip())


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__, allow_abbrev=False)
    parser.add_argument("--peak-bytes", type=int, metavar="N",
                        help="peak additional bytes on the startup disk including overlapping copies and uncertainty")
    peak = parser.parse_args(argv).peak_bytes
    if peak is not None and peak <= 0:
        parser.error("--peak-bytes requires a positive integer")

    free = startup_free()
    thermal = thermal_state()
    # The installation limit applies to the game payload alone (size_budget.py).
    shortfall = None if peak is None or free is None else max(0, peak - free)
    ready = shortfall == 0 and thermal == "nominal"
    print(json.dumps({
        "status": "READY_FOR_REVIEW" if ready else "HOLD",
        "thermal_state": thermal,
        "free_bytes": free,
        "peak_bytes": peak,
        "required_bytes": peak,
        "shortfall_bytes": shortfall,
    }))
    return 0 if ready else 1


if __name__ == "__main__":
    raise SystemExit(main())
