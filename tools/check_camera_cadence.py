"""Measure Unity game-camera renders. Metal presentation and replay checks are separate."""
import argparse
import json
import math
from pathlib import Path
import re
import sys

if __package__:
    from .check_island import unique_object
    from .trial_replay import HZ, LAP, TOLERANCES
else:
    from check_island import unique_object
    from trial_replay import HZ, LAP, TOLERANCES

LAP_SECONDS = LAP // HZ
CHUNK = 120
MARKER = re.compile(r"SKIFIA_CAMERA second=([0-9]+) cumulative=([0-9]+(?:,[0-9]+)*)")


def checkpoint_times(trace):
    times = []
    previous_tick = previous_time = -1
    for line in trace:
        row = json.loads(line, object_pairs_hook=unique_object)
        if not isinstance(row, dict):
            raise ValueError("Expected a checkpoint object")
        tick, elapsed = row.get("tick"), row.get("elapsed_s")
        if type(tick) is not int or not previous_tick < tick <= 9 * LAP:
            raise ValueError("Invalid or unordered checkpoint tick")
        if (type(elapsed) not in (int, float) or not math.isfinite(elapsed)
                or elapsed < 0 or elapsed <= previous_time
                or abs(elapsed - tick / HZ) > TOLERANCES["elapsed_s"]):
            raise ValueError(f"Invalid checkpoint clock at tick {tick}")
        previous_tick, previous_time = tick, elapsed
        if tick % HZ == 0:  # Action checkpoints between seconds have no camera sample.
            if tick != len(times) * HZ:
                raise ValueError(f"Missing checkpoint at second {len(times)}")
            times.append(elapsed)
    if previous_tick not in (LAP, 6 * LAP, 9 * LAP):
        raise ValueError("Expected a complete 10, 60 or 90 minute outing")
    return times


def check(log, trace):
    times = checkpoint_times(trace)
    counts = []
    for line in log:
        if "SKIFIA_CAMERA" not in line:
            continue
        match = MARKER.fullmatch(line.strip())
        if not match or int(match[1]) != len(counts) or len(counts) == len(times):
            raise ValueError(f"Invalid camera marker at sample {len(counts)}")
        block = list(map(int, match[2].split(",")))
        if len(block) != min(CHUNK, len(times) - len(counts)):
            raise ValueError(f"Invalid camera chunk length at sample {len(counts)}")
        counts.extend(block)
    if len(counts) != len(times) or counts[-1] > 2**31 - 1:
        raise ValueError("Missing or invalid camera counts")
    if any(a >= b for a, b in zip(counts, counts[1:])):
        raise ValueError("Camera counts must advance each second")

    def rate(start, end):
        return (counts[end] - counts[start]) / (times[end] - times[start])

    def summary(start, end):
        low, i = min((rate(i, i + 10), i) for i in range(start, end - 9))
        return dict(camera_hz=rate(start, end), low10_hz=low,
                    low10_start_s=times[i], low10_span_s=times[i + 10] - times[i])

    seconds = len(times) - 1
    laps = [dict(lap=i // LAP_SECONDS + 1, **summary(i, i + LAP_SECONDS))
            for i in range(0, seconds, LAP_SECONDS)]
    return dict(seconds=seconds, renders=counts[-1] - counts[0], laps=laps, **summary(0, seconds))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--log", type=Path, required=True)
    parser.add_argument("--trace", type=Path, required=True)
    args = parser.parse_args()
    try:
        with args.log.open(encoding="utf-8-sig") as log, args.trace.open(encoding="utf-8-sig") as trace:
            print(json.dumps(check(log, trace), allow_nan=False))
        return 0
    except (OSError, ValueError, OverflowError) as error:
        print(f"Invalid camera cadence. {error}", file=sys.stderr)
        return 1


if __name__ == "__main__":
    raise SystemExit(main())
