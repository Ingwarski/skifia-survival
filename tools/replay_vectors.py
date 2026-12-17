"""Stream control samples for disposable runner tests. No player telemetry."""
from math import cos, radians, sin

if __package__:
    from .check_island import load_plan, read_bindings
    from .check_replay import Trial
    from .trial_replay import LAP
else:
    from check_island import load_plan, read_bindings
    from check_replay import Trial
    from trial_replay import LAP


def rows(lap):
    for tick in range(LAP + 1):
        f = lap.sample(tick)
        yaw, pitch = radians(f["yaw_deg"]), radians(f["pitch_deg"])
        yield (tick, f["mode"], f["action"] or "-", f["east_mps"], f["south_mps"],
               f["yaw_deg"], f["pitch_deg"], sin(yaw)*cos(pitch), sin(pitch), -cos(yaw)*cos(pitch))


if __name__ == "__main__":
    trial = Trial(read_bindings(load_plan()["bindings"]))
    for row in rows(trial.lap):
        print(*row, sep="\t")
