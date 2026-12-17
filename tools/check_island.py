"""Validate the proposed island workload and expand its half-open scene intervals."""
import argparse
import hashlib
import json
from pathlib import Path
import re
import sys

if __package__:
    from .terrain_assets import validate_register
    from .trial_replay import validate_replay
    from .trial_settings import validate_settings
    from .trial_world import validate_world
else:
    from terrain_assets import validate_register
    from trial_replay import validate_replay
    from trial_settings import validate_settings
    from trial_world import validate_world


PLAN = Path(__file__).resolve().parents[1] / "tests/fixtures/engine-evaluation/island.json"
# Protocol edition 1, sections 01 and 06. The previous end fixes the next start.
SCENES = (
    ("ordinary", 120, 60, 50, "clear_dawn beach_walk swim animated_ocean forest_path"),
    ("dense", 300, 60, 45, "run pines rocks snowy_ridge streaming moving_wildlife"),
    ("industrial", 480, 50, 40, "harbour_dusk yard_crossing inventory_transfer board_at_jetty"),
    ("exceptional", 600, 45, 30, "storm drive_circuit park_at_jetty production door return_to_beach"),
)
TRIALS = {"sustained": 6, "thermal": 9}
ARTIFACTS = ("terrain_and_biomes", "asset_register", "placements_and_paths", "initial_world",
             "input_and_camera_replay", "simulation_and_weather", "checkpoint_tolerances",
             "matched_settings")
BUILDS = ("godot_build", "unity_build")
WEATHER = ("clear_dawn", "clear_daylight", "dusk_before_storm", "storm_clearing_to_dawn")
SAFETY = {
    "nominal_before_start_s": 300,
    "memory_pressure_at_start": "green",
    "sample_interval_s": 1,
    "max_disk_check_interval_s": 30,
    "stop_thermal_states": ["serious", "critical"],
    "stop_on_red_memory_pressure": True,
    "stop_on_yellow_memory_pressure_s": 30,
    "stop_on_missing_signals": True,
    "stop_on_insufficient_space": True,
}


def check(record, label, **expected):
    if not isinstance(record, dict):
        raise ValueError(f"{label} must be an object")
    for key, value in expected.items():
        actual = record.get(key)
        if type(actual) is not type(value) or actual != value:
            raise ValueError(f"{label}.{key} must be {value!r}")


def unique_object(pairs):
    result = dict(pairs)
    if len(pairs) != len(result):
        raise ValueError("Duplicate JSON field")
    return result


def read_bindings(bindings):
    """Resolve fixed JSON filenames. Only record provenance for external builds."""
    check(bindings, "bindings", seed=1701)
    names = ARTIFACTS + BUILDS
    if set(bindings) != {"seed", *(name + "_sha256" for name in names)}:
        raise ValueError("Declare each binding once, with null for unresolved inputs")
    resolved = {}
    for name in names:
        digest = bindings[name + "_sha256"]
        if digest is None:
            continue
        if not isinstance(digest, str) or not re.fullmatch("[0-9a-f]{64}", digest):
            raise ValueError(f"Malformed SHA-256 for {name}")
        if name in BUILDS:
            continue
        path = PLAN.with_name(name + ".json")
        if path.is_symlink() or not path.is_file():
            raise ValueError(f"Expected a local fixture file {path.name}")
        data = path.read_bytes()
        if hashlib.sha256(data).hexdigest() != digest:
            raise ValueError(f"SHA-256 mismatch for {path.name}")
        resolved[name] = json.loads(data, object_pairs_hook=unique_object)
    for name in ARTIFACTS:
        if not isinstance(resolved.get(name), dict):
            raise ValueError(f"Missing shared fixture {name}")
    register = resolved["asset_register"]
    validate_register(PLAN.parent, register)
    check(resolved["terrain_and_biomes"], "terrain", seed=bindings["seed"],
          files={a["file"]: a["sha256"] for a in register["assets"]})
    check(resolved["placements_and_paths"], "placements", seed=bindings["seed"], status="proposed")
    return resolved


def validate(plan):
    """Check planning inputs only. This edition cannot clear a native run."""
    check(plan, "plan", protocol_edition=1, status="proposed", lap_seconds=600,
          candidates=[{"engine": "Godot 4.8", "renderer": "Forward+"},
                      {"engine": "Unity 6", "renderer": "URP Forward"}])
    check(plan.get("host"), "host", model="MacBook Air M1", unified_memory_gb=16,
          internal_display_hz=60, input=["keyboard", "external_mouse"], build="offline_arm64_release")
    check(plan.get("rendering"), "rendering", driver="Metal", scene_px=[1600, 1000],
          output_and_ui_px=[2560, 1600], cap_fps=60, dynamic_resolution=False,
          automatic_quality=False, generated_frames=False)
    check(plan.get("safety"), "safety", **SAFETY)
    if plan["safety"].keys() != SAFETY.keys():
        raise ValueError("Unexpected safety fields in island workload")
    check(plan.get("island"), "island", size_m=[1500, 1500], industrial_sites=1,
          furnished_bases=1, vehicles=1, continuous_production=True, reset_between_laps=False)

    trials = plan.get("trials")
    if not isinstance(trials, dict) or trials.keys() != TRIALS.keys():
        raise ValueError("Expected sustained and thermal trials")
    for trial, laps in TRIALS.items():
        check(trials[trial], trial, laps=laps)

    scenes = plan.get("scenes")
    if not isinstance(scenes, list) or len(scenes) != len(SCENES):
        raise ValueError("Each lap requires four scenes")
    start = 0
    for scene, (name, end, target, minimum, tasks) in zip(scenes, SCENES):
        check(scene, name, id=name, start_s=start, end_s=end, target_fps=target,
              minimum_fps=minimum, work=tasks.split())
        if name == "industrial":
            check(scene, name, active_site_npcs=20)
        start = end

    inputs = read_bindings(plan.get("bindings"))
    simulation = inputs["simulation_and_weather"]
    check(simulation, "simulation_and_weather", status="proposed", weather_loop_s=plan["lap_seconds"])
    segments = simulation.get("segments")
    if not isinstance(segments, list) or len(segments) != len(scenes):
        raise ValueError("Each scene requires a matching weather segment")
    for segment, scene, weather in zip(segments, scenes, WEATHER):
        check(segment, "weather", scene=scene["id"], start_s=scene["start_s"],
              end_s=scene["end_s"], weather=weather)
    check(simulation.get("production"), "production", reset_between_laps=False, tick_s=60,
          energy_per_tick=4, blanks_per_tick=2, fittings_per_tick=1, initial_energy=360,
          initial_blanks=180, output_capacity=90)
    validate_world(inputs["initial_world"], inputs["placements_and_paths"], simulation)
    validate_settings(inputs["matched_settings"], plan)
    validate_replay(inputs)
    return simulation


def expected_after(production, elapsed_s):
    """Count completed batches at this boundary, starting with an empty destination."""
    ticks = min(elapsed_s // production["tick_s"],
                production["initial_energy"] // production["energy_per_tick"],
                production["initial_blanks"] // production["blanks_per_tick"],
                production["output_capacity"] // production["fittings_per_tick"])
    return {"energy": production["initial_energy"] - ticks * production["energy_per_tick"],
            "blanks": production["initial_blanks"] - ticks * production["blanks_per_tick"],
            "fittings": ticks * production["fittings_per_tick"]}


def load_plan():
    plan = json.loads(PLAN.read_text(encoding="utf-8"), object_pairs_hook=unique_object)
    validate(plan)
    return plan


def schedule(plan, trial):
    """Return one row per scene. Seconds are relative to the start of this trial."""
    simulation = validate(plan)
    if trial not in TRIALS:
        raise ValueError(f"Unknown trial {trial!r}")
    rows = []
    for index in range(plan["trials"][trial]["laps"]):
        offset = index * plan["lap_seconds"]
        for scene, segment in zip(plan["scenes"], simulation["segments"]):
            end = offset + scene["end_s"]
            rows.append({"lap": index + 1, "scene": scene["id"],
                         "start_s": offset + scene["start_s"], "end_s": end,
                         "minimum_fps": scene["minimum_fps"], "target_fps": scene["target_fps"],
                         "weather": segment["weather"],
                         "expected_after": expected_after(simulation["production"], end)})
    return rows


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--schedule", choices=TRIALS, help="print expected intervals as JSON")
    trial = parser.parse_args(argv).schedule
    try:
        plan = load_plan()
        if trial:
            rows = schedule(plan, trial)
    except (OSError, ValueError) as error:
        print(f"Invalid island plan. {error}", file=sys.stderr)
        return 1
    if trial:
        print(json.dumps({"status": plan["status"], "trial": trial, "intervals": rows}))
    else:
        missing = sum(value is None for value in plan["bindings"].values())
        print(f"Proposed workload validated. {missing} unresolved bindings.")
        print("Native trials remain blocked. No engine or benchmark ran.")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
