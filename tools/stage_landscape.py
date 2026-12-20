"""Assemble an isolated Godot project from the verified public workload."""
import argparse
import hashlib
import json
from pathlib import Path
import shutil

if __package__:
    from .check_island import PLAN, load_plan, read_bindings
    from .check_replay import Trial
    from .field_data import prepare
    from .stage_surfaces import stage_surfaces
else:
    from check_island import PLAN, load_plan, read_bindings
    from check_replay import Trial
    from field_data import prepare
    from stage_surfaces import stage_surfaces

ROOT = Path(__file__).resolve().parents[1]
DATA = ("heights.r16", "biomes.r8", "placements_and_paths.json", "initial_world.json",
        "input_and_camera_replay.json")
NOTICES = {
    "LICENSE.txt": "b0435e3b3e4e55238f05f4b306f30524a1b2e20147810d436eaa554fa6855c80",
    "COPYRIGHT.txt": "6acd88cfabbcdca0e435cb90b2f90145e06bdd84231b63a420a9ee3585f1a07a",
}


def stage(dest, licenses, probes=False):
    plan = load_plan()
    data = read_bindings(plan["bindings"])
    trial = Trial(data)
    if dest.exists() or dest.is_symlink():
        raise ValueError("Use a new staging directory")
    for name, expected in NOTICES.items():
        if hashlib.sha256((licenses / name).read_bytes()).hexdigest() != expected:
            raise ValueError(f"Incorrect Godot notice {name}")
    fixture = dest / "fixture"
    fixture.mkdir(parents=True)
    for file in (ROOT / "prototypes/godot").iterdir():
        if file.suffix in (".gd", ".tscn", ".gdshader", ".svg", ".godot") or file.name == "export_presets.cfg":
            if not file.is_file() or file.is_symlink():
                raise ValueError("Unexpected project input")
            shutil.copyfile(file, dest / file.name)
    (fixture / "sites.json").write_text(json.dumps(prepare(data), separators=(",", ":")), encoding="utf-8")
    for name in DATA:
        shutil.copyfile(PLAN.with_name(name), fixture / name)
    for name in NOTICES:
        shutil.copyfile(licenses / name, fixture / ("godot_" + name))
    surfaces = stage_surfaces(dest)
    credit = ("Скіфія · Prototype A · Ingwarski\nhttps://github.com/Ingwarski/skifia-survival\n"
              "Original terrain, procedural forms, textures and audio. CC BY 4.0\n"
              "https://creativecommons.org/licenses/by/4.0/\nTitle and trident reserved.\n\n")
    (fixture / "credits.txt").write_text(credit + surfaces + (ROOT / "LICENSE").read_text(encoding="utf-8"),
                                         encoding="utf-8")
    if probes:
        shutil.copyfile(ROOT / "tests/engine/landscape_probe.gd", dest / "landscape_probe.gd")
        expected = [trial.reference(i*60) for i in range(301)]
        (dest / "route.json").write_text(json.dumps(expected), encoding="utf-8")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("destination", type=Path)
    parser.add_argument("licenses", type=Path)
    parser.add_argument("--probes", action="store_true")
    args = parser.parse_args()
    stage(args.destination, args.licenses, args.probes)
