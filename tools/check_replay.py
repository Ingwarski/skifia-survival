"""Reproduce benchmark inputs or stream checkpoint rows through the proposed limits."""
import argparse
from contextlib import ExitStack
import hashlib
import json
from math import dist, isfinite
from pathlib import Path
import sys

if __package__:
    from .check_island import PLAN, TRIALS, expected_after, load_plan, read_bindings, unique_object
    from .trial_replay import HZ, LAP, Lap, TOLERANCES, author
    from .trial_world import actor_targets, validate_world
    from .trial_settings import validate_settings
else:
    from check_island import PLAN, TRIALS, expected_after, load_plan, read_bindings, unique_object
    from trial_replay import HZ, LAP, Lap, TOLERANCES, author
    from trial_world import actor_targets, validate_world
    from trial_settings import validate_settings


def write_replay():
    """Refresh these four bindings only. Never have a normal check bless its own inputs."""
    manifest = PLAN.read_text(encoding="utf-8")
    plan = json.loads(manifest, object_pairs_hook=unique_object)

    def read(name):
        return json.loads(PLAN.with_name(name+".json").read_bytes(), object_pairs_hook=unique_object)

    placements = read("placements_and_paths")
    validate_world(read("initial_world"), placements, read("simulation_and_weather"))
    validate_settings(read("matched_settings"), plan)
    outputs = {"input_and_camera_replay": author(placements["route"]),
               "checkpoint_tolerances": TOLERANCES}
    for name in (*outputs, "initial_world", "matched_settings"):
        path = PLAN.with_name(name+".json")
        if path.is_symlink():
            raise ValueError(f"Expected regular file for {name}")
        if name in outputs:
            path.write_text(json.dumps(outputs[name], indent=2)+"\n", encoding="utf-8")
        key = name+"_sha256"
        original = json.dumps(key)+": "+json.dumps(plan["bindings"][key])
        new = json.dumps(key)+": "+json.dumps(hashlib.sha256(path.read_bytes()).hexdigest())
        if manifest.count(original) != 1:
            raise ValueError(f"Cannot locate binding {key}")
        manifest = manifest.replace(original, new)
    PLAN.write_text(manifest, encoding="utf-8")


class Trial:
    def __init__(self, inputs):
        self.world = inputs["initial_world"]
        self.placements = inputs["placements_and_paths"]
        self.simulation = inputs["simulation_and_weather"]
        self.limits = inputs["checkpoint_tolerances"]
        self.lap = Lap(inputs["input_and_camera_replay"], self.world["player"]["position_m"])
        for waypoint in self.placements["route"]:
            xy = self.lap.position(waypoint["t_s"]*HZ)
            if dist(xy, (waypoint["east_m"], waypoint["south_m"])) > 0.00001:
                raise ValueError(f"Control path misses {waypoint['label']}")

    def ticks(self, laps):
        stops = set(range(0, LAP, self.limits["interval_ticks"]))
        for tick in self.lap.events:
            stops.update((tick, tick+1))
        for i in range(laps):
            for tick in sorted(stops):
                yield i*LAP + tick
        yield laps*LAP

    def reference(self, tick):
        """Sample after all work up to this boundary, before this tick's input edges."""
        count, local = divmod(tick, LAP)
        frame = self.lap.sample(tick)
        east, south = self.lap.position(local)
        segment = next(s for s in self.simulation["segments"] if local < s["end_s"]*HZ)
        actors = {}
        for group in ("guards", "wildlife"):
            section = self.world["patrols"][group]
            if section["full_activity"] == segment["scene"]:
                positions = actor_targets(self.world, self.placements, tick)
                actors = {k: positions[k] for k in section["ids"]}
        done = [a for t,a in self.lap.events.items() if t < local]
        scrap = count + ("take_scrap" in done)
        occupied = "board" in done and "park_exit" not in done
        return dict(tick=tick, elapsed_s=tick/HZ, mode=frame["mode"], weather=segment["weather"],
                    locomotion="vehicle" if occupied else ("swim" if 28*HZ < local <= 71*HZ else "foot"),
                    east_m=east, south_m=south, yaw_deg=frame["yaw_deg"], pitch_deg=frame["pitch_deg"],
                    vertical_fov_deg=self.world["player"]["camera"]["vertical_fov_deg"],
                    actions_done=count*len(self.lap.events)+len(done), player_scrap=scrap,
                    storage_scrap=self.world["storage"]["scrap"]-scrap,
                    storage_open="open_storage" in done and "close_storage" not in done,
                    vehicle_occupied=occupied,
                    vehicle_m=[east, south] if occupied else self.world["vehicle"]["position_m"],
                    door_open=any("open_"+k in done and "close_"+k not in done for k in ("in", "out")),
                    actors=actors, **expected_after(self.simulation["production"], tick//HZ))

    def compare(self, actual, target):
        if not isinstance(actual, dict) or actual.keys() != target.keys():
            raise ValueError("Missing or unexpected checkpoint fields")
        for k in self.limits["exact"]:
            if type(actual[k]) is not type(target[k]) or actual[k] != target[k]:
                raise ValueError(f"{k} expected {target[k]!r}, got {actual[k]!r}")

        def number(v):
            if type(v) not in (float, int) or not isfinite(v):
                raise ValueError("Expected finite numeric measurement")
            return v

        def within(name, error, bound):
            if error > bound + 1e-10:
                raise ValueError(f"{name} error {error:.6g} exceeds {bound}")

        def point(name, xy, origin, radius):
            if not isinstance(xy, list) or len(xy) != 2:
                raise ValueError(f"Invalid {name} coordinates")
            within(name, dist([number(x) for x in xy], origin), radius)

        for k in ("elapsed_s", "yaw_deg", "pitch_deg", "vertical_fov_deg"):
            delta = number(actual[k]) - target[k]
            if k == "elapsed_s" and actual[k] < 0:
                raise ValueError("Negative elapsed_s")
            if k == "yaw_deg":
                if not 0 <= actual[k] < 360:
                    raise ValueError("Expected normalized yaw_deg")
                delta = (delta+180) % 360-180
            within(k, abs(delta), self.limits[k])
        local = target["tick"] % LAP / HZ
        radius = self.limits["horizontal_m"][target["mode"]]
        if any(a <= local <= b for a,b in self.limits["precision_windows_s_inclusive"]):
            radius = self.limits["precision_m"]
        point("player", [actual["east_m"], actual["south_m"]], [target["east_m"], target["south_m"]], radius)
        vehicle_radius = radius if target["vehicle_occupied"] else self.limits["precision_m"]
        point("vehicle", actual["vehicle_m"], target["vehicle_m"], vehicle_radius)
        actors = actual["actors"]
        if not isinstance(actors, dict) or actors.keys() != target["actors"].keys():
            raise ValueError("Active patrol IDs differ")
        for name, expected in target["actors"].items():
            point(name, actors[name], expected, self.limits["active_actor_horizontal_m"])

    def check(self, laps, traces=()):
        previous = [-1] * len(traces)
        for index, tick in enumerate(self.ticks(laps), 1):
            target = self.reference(tick)
            first = None
            for i, source in enumerate(traces):
                try:
                    line = source.readline(16385)
                    if not line or len(line) > 16384:
                        raise ValueError("Missing or oversized checkpoint")
                    actual = json.loads(line, object_pairs_hook=unique_object)
                    self.compare(actual, target)
                    if actual["elapsed_s"] <= previous[i]:
                        raise ValueError("Elapsed time must advance")
                    previous[i] = actual["elapsed_s"]
                    if first is not None:
                        self.compare(actual, first)
                    first = actual
                except (ValueError, OverflowError) as e:
                    raise ValueError(f"Trace {i+1}, row {index}, tick {tick}. {e}") from e
        if any(source.read(1) for source in traces):
            raise ValueError("Trailing data after final checkpoint")
        return index, target


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--trial", choices=TRIALS, default="sustained")
    mode = parser.add_mutually_exclusive_group()
    mode.add_argument("--write", action="store_true", help="regenerate the replay and its bindings")
    mode.add_argument("--at-tick", type=int, help="show one expected boundary, not a measurement")
    mode.add_argument("--trace", type=Path, action="append", help="one JSONL file per candidate, up to two")
    args = parser.parse_args(argv)
    try:
        if args.write:
            write_replay()
        trial = Trial(read_bindings(load_plan()["bindings"]))
        laps = TRIALS[args.trial]
        if args.at_tick is not None:
            if not 0 <= args.at_tick <= laps*LAP:
                raise ValueError("Tick outside trial")
            print(json.dumps(trial.reference(args.at_tick)))
            return 0
        files = args.trace or []
        if len(files) > 2 or (len(files) == 2 and files[0].samefile(files[1])):
            raise ValueError("Supply one or two distinct trace paths")
        with ExitStack() as stack:
            traces = [stack.enter_context(f.open(encoding="utf-8")) for f in files]
            total, final = trial.check(laps, traces)
        print(f"{args.trial}: {total} checkpoints, {len(files)} traces. "
              f"Expected {final['fittings']} fittings and {final['player_scrap']} scrap.")
        print("Workload check only. Native play, safety and performance require separate evidence.")
        return 0
    except (ValueError, OSError) as error:
        print(f"Invalid replay. {error}", file=sys.stderr)
        return 1


if __name__ == "__main__":
    raise SystemExit(main())
