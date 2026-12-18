"""Check the measured five-minute landscape leg only. Metal supplies FPS separately."""
import argparse
import csv
import json
import math
from pathlib import Path

if __package__:
    from .check_replay import Trial, load_plan, read_bindings
else:
    from check_replay import Trial, load_plan, read_bindings

FIELDS = "epoch_ms,elapsed_ms,tick,cap,vsync,east,south,height,yaw,pitch,swim,status".split(",")
RATES = (30, 40, 45, 60)


def check(rows, rate, trial):
    if rate not in RATES or len(rows) != 301:
        raise ValueError("Expected one complete five-minute leg and a supported rate")
    epoch = int(rows[0]["epoch_ms"])
    peaks = dict(horizontal_m=0., yaw_deg=0., pitch_deg=0., elapsed_s=0.)
    previous = -1
    for second, row in enumerate(rows):
        tick = second * 60
        if list(row) != FIELDS or None in row.values() or int(row["epoch_ms"]) != epoch or epoch <= 0:
            raise ValueError("Invalid trace or clock")
        if int(row["tick"]) != tick or row["status"] != ("complete" if second == 300 else "run"):
            raise ValueError(f"Interrupted or out of order at {second}s")
        if int(row["cap"]) != rate or int(row["vsync"]) != 0:
            raise ValueError(f"Display settings differ at {second}s")
        goal = trial.reference(tick)
        if row["swim"] != str(int(goal["locomotion"] == "swim")):
            raise ValueError(f"Incorrect swimming state at {second}s")
        elapsed, east, south, height, yaw, pitch = (float(row[k]) for k in
            ("elapsed_ms", "east", "south", "height", "yaw", "pitch"))
        if (not all(map(math.isfinite, [elapsed, east, south, height, yaw, pitch])) or
                elapsed < 0 or elapsed <= previous or not -6 < height < 220 or not 0 <= yaw <= 360):
            raise ValueError(f"Invalid sample at {second}s")
        previous = elapsed
        errors = dict(horizontal_m=math.hypot(east - goal["east_m"], south - goal["south_m"]),
                      yaw_deg=abs((yaw - goal["yaw_deg"] + 180) % 360 - 180),
                      pitch_deg=abs(pitch - goal["pitch_deg"]), elapsed_s=abs(elapsed / 1000 - second))
        limits = trial.limits
        radius = limits["horizontal_m"][goal["mode"]] if second else limits["precision_m"]
        for name, error in errors.items():
            if error > (radius if name == "horizontal_m" else limits[name]):
                raise ValueError(f"{name} error {error:.4f} at {second}s")
            peaks[name] = max(peaks[name], error)
    return dict(epoch_ms=epoch, rate=rate, checkpoints=len(rows), peak_errors=peaks)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("csv", type=Path)
    parser.add_argument("rate", type=int, choices=RATES)
    args = parser.parse_args()
    with args.csv.open(encoding="utf-8-sig", newline="") as source:
        print(json.dumps(check(list(csv.DictReader(source)), args.rate, Trial(read_bindings(load_plan()["bindings"])))))
