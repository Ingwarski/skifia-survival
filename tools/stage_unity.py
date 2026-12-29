"""Produce a disposable Unity project from approved, verified island inputs."""
import argparse
import json
from pathlib import Path
import plistlib
import shutil
import subprocess
import sys

if __package__:
    from .check_island import PLAN, load_plan, read_bindings
    from .check_replay import Trial
    from .field_data import prepare
    from .stage_surfaces import stage_surfaces
    from .stage_boulder import stage_boulder
    from .stage_alpine import stage_alpine
    from .stage_sky import stage_sky
    from .unity_alpine import bake, constraints
else:
    from check_island import PLAN, load_plan, read_bindings
    from check_replay import Trial
    from field_data import prepare
    from stage_surfaces import stage_surfaces
    from stage_boulder import stage_boulder
    from stage_alpine import stage_alpine
    from stage_sky import stage_sky
    from unity_alpine import bake, constraints


ROOT = Path(__file__).resolve().parents[1]
SOURCE = ROOT / "prototypes/unity"
CONFIG = ("Packages/manifest.json", "ProjectSettings/ProjectVersion.txt",
          "ProjectSettings/InputManager.asset")


def copy(source, destination):
    if not source.is_file() or source.is_symlink():
        raise ValueError(f"Unexpected project input {source.name}")
    destination.parent.mkdir(parents=True, exist_ok=True)
    shutil.copyfile(source, destination)


def stage_mac_keys(assets):
    """Build only the Apple Silicon player plug-in, outside the checkout."""
    name = "SkifiaDiagnostics"
    bundle = assets / "Plugins" / (name + ".bundle")
    binary = bundle / "Contents/MacOS" / name
    binary.parent.mkdir(parents=True)
    (bundle / "Contents/Info.plist").write_bytes(plistlib.dumps({
        "CFBundleExecutable": name, "CFBundleName": name, "CFBundlePackageType": "BNDL",
        "CFBundleIdentifier": "com.ingwarski.skifia.diagnostics", "CFBundleVersion": "1",
        "CFBundleShortVersionString": "1.0", "CFBundleInfoDictionaryVersion": "6.0",
    }))
    subprocess.run(["xcrun", "clang", "-arch", "arm64", "-mmacosx-version-min=11.0",
                    "-O2", "-fobjc-arc", "-fblocks", "-bundle", "-framework", "AppKit",
                    SOURCE / "Mac" / (name + ".m"), "-o", binary], check=True)
    subprocess.run(["codesign", "--force", "--sign", "-", "--timestamp=none", bundle], check=True)


def stage(destination):
    # load_plan validates content hashes, terrain, routes, ranges and provenance.
    data = read_bindings(load_plan()["bindings"])
    trial = Trial(data)
    if destination.exists() or destination.is_symlink():
        raise ValueError("Use a new staging directory")
    destination.mkdir(parents=True)
    assets = destination / "Assets"
    if sys.platform == "darwin":
        stage_mac_keys(assets)
    for name in CONFIG:
        copy(SOURCE / name, destination / name)
    if not (SOURCE / "Resources/Sunlight.hlsl").is_file():
        raise ValueError("Missing shared sky and ocean shader include")
    for pattern in ("*.cs", "Editor/*.cs", "Resources/*.shader", "Resources/*.hlsl"):
        for source in sorted(SOURCE.glob(pattern)):
            copy(source, assets / source.relative_to(SOURCE))
    fixture = assets / "Resources/Island"
    for name, output in (("heights.r16", "heights.bytes"), ("biomes.r8", "biomes.bytes"),
                         ("input_and_camera_replay.json", "replay.json"),
                         ("initial_world.json", "world.json")):
        copy(PLAN.with_name(name), fixture / output)
    (fixture / "sites.json").write_text(json.dumps(prepare(data), separators=(",", ":")), encoding="utf-8")
    # JsonUtility cannot decode arrays of arrays. Preserve every row and column
    # in order as a Vector4. Conversion to negative Z happens in IslandGrove.
    layout = data["placements_and_paths"]
    protected = constraints(layout, data["terrain_and_biomes"]["probes"])
    (fixture / "relief.bytes").write_bytes(bake((fixture / "heights.bytes").read_bytes(), protected))
    scatter = {"seed": layout["seed"]}
    for kind in ("pine", "boulder"):
        scatter[kind] = [dict(zip("xyzw", row)) for row in layout["scatter"][kind]]
    (fixture / "scatter.json").write_text(json.dumps(scatter, separators=(",", ":")), encoding="utf-8")
    # Expected positions are for the Editor probe only. Never ship a second path
    # for the player that could bypass character motion or collision.
    editor = assets / "Editor"
    editor.mkdir(exist_ok=True)
    route = {"probes": data["terrain_and_biomes"]["probes"],
             "samples": [trial.reference(i * 60) for i in range(301)]}
    (editor / "route.json").write_text(json.dumps(route), encoding="utf-8")
    surfaces = stage_surfaces(assets / "Resources/Surfaces")
    scans = stage_boulder(assets / "Resources/Scans")
    alpine = stage_alpine(assets / "Resources/Alpine")
    sky = stage_sky(assets / "Resources")
    notices = destination / "Assets/StreamingAssets"
    copy(ROOT / "LICENSE", notices / "LICENSE.txt")
    (notices / "Credits.txt").write_text(
        "Скіфія · Prototype A · Ingwarski\nhttps://github.com/Ingwarski/skifia-survival\n"
        "Terrain, procedural forms, textures and sound adapted for Unity. CC BY 4.0\n"
        "https://creativecommons.org/licenses/by/4.0/\nTitle and trident reserved.\n\n"
        + surfaces + "\n" + scans + "\n" + alpine + "\n" + sky,
        encoding="utf-8")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("destination", type=Path)
    stage(parser.parse_args().destination)
