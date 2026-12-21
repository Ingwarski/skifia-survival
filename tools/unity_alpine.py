"""Stage a compact, continuous mountain surface from the checked island grid."""
from functools import lru_cache
from pathlib import Path
import struct
import subprocess
import tempfile

SOURCE = Path(__file__).with_name("alpine.cpp")
PITCH = 1500 / 512


def constraints(layout, probes):
    """Pin the surveyed anchors and the original walking corridor."""
    path = [(p["east_m"], p["south_m"]) for p in layout["route"]]
    segments = [*zip(path, path[1:]), *layout["actors"]["wildlife_paths"]]
    for p in probes:
        xy = (p["column"] * PITCH, p["row"] * PITCH)
        segments.append((xy, xy))
    return tuple((a, b, x, y) for (a, b), (x, y) in segments)


@lru_cache(maxsize=1)
def bake(heights, segments):
    """One short single-threaded bake per fixture. The Mac player reads only the result."""
    if len(heights) != 513 * 513 * 2 or not segments:
        raise ValueError("Missing source terrain or protected route")
    with tempfile.TemporaryDirectory(prefix="skifia-relief-") as tmp:
        exe = Path(tmp) / "alpine"
        subprocess.run(["c++", "-std=c++17", "-O2", "-ffp-contract=off",
                        str(SOURCE), "-o", str(exe)], check=True, timeout=90)
        lines = "".join(f"{a} {b} {x} {y}\n" for a, b, x, y in segments)
        result = subprocess.run([str(exe)], input=heights + lines.encode("ascii"),
                                stdout=subprocess.PIPE, check=True, timeout=90).stdout
    magic, count = struct.unpack_from("<4sH", result)
    if magic != b"ALP1" or not 1 <= count <= 4096 or len(result) != 6 + count*(2 + 33*33*4):
        raise ValueError("Incomplete mountain data")
    return result
