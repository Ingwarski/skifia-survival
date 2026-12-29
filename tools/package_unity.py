"""Verify an owner-only Unity app on its ephemeral GitHub macOS runner."""
import json
import os
from pathlib import Path
import plistlib
import subprocess
import tempfile

if __package__:
    from .package_prototype import digest, package
    from .size_budget import installed_size, within_limit
else:
    from package_prototype import digest, package
    from size_budget import installed_size, within_limit

NAME = "Skifia-Unity-B.app"
ID = "com.ingwarski.skifia.inventorytrial"
IDENTITIES = {
    "Skifia-Unity-A.app": "com.ingwarski.skifia.unitytrial",
    NAME: ID,
}


def binary(app):
    info = plistlib.loads((app / "Contents/Info.plist").read_bytes())
    name = info.get("CFBundleExecutable", "")
    if (app.name not in IDENTITIES or info.get("CFBundleIdentifier") != IDENTITIES[app.name]
            or info.get("CFBundlePackageType") != "APPL" or not name or name in (".", "..")
            or Path(name).name != name):
        raise ValueError("Incorrect Unity trial identity")
    return app / "Contents/MacOS" / name


def inspect(app, *, sign_if_unsigned=False):
    if app.name not in IDENTITIES or not app.is_dir() or not within_limit(installed_size([app])):
        raise ValueError("Invalid Unity app or installation size")
    player = binary(app)
    data = app / "Contents/Resources/Data"
    if not os.access(player, os.X_OK) or not (data / "globalgamemanagers").is_file():
        raise ValueError("Incomplete Unity player")
    arch = subprocess.check_output(["/usr/bin/lipo", "-archs", player], text=True).strip()
    if arch != "arm64":
        raise ValueError(f"Expected only arm64, got {arch!r}")
    display = ["/usr/bin/codesign", "--display", "--verbose=2", app]
    details = subprocess.run(display, capture_output=True, text=True)
    if sign_if_unsigned and details.returncode and "not signed at all" in details.stderr:
        subprocess.run(["/usr/bin/codesign", "--sign", "-", "--timestamp=none", app], check=True)
        details = subprocess.run(display, capture_output=True, text=True)
    details.check_returncode()
    if "Signature=adhoc" not in details.stderr:
        raise ValueError("Expected an ad hoc signature")
    subprocess.run(["/usr/bin/codesign", "--verify", "--deep", "--strict", app], check=True)
    size = installed_size([app])
    if not within_limit(size):
        raise ValueError("Signed Unity app exceeds size limit")
    return dict(bundle_id=IDENTITIES[app.name], architecture=arch, signature="adhoc", installed_bytes=size,
                executable_sha256=digest(player), data_sha256=digest(data / "globalgamemanagers"))


def valid_chest_cycles(frames):
    # Each four-frame block includes a normal close followed by focus loss.
    # The injected device starts each opening locked and requests a visible
    # cursor whenever unlocked. Only the normal close may recapture.
    if len(frames) != 48:
        return False
    for index, line in enumerate(frames):
        expected = ("open", "close")[index % 2]
        locks = int(index % 4 != 3)
        if (not line.endswith(f" panel={expected}") or " save_ms=0.00 " not in line
                or f" lock_writes={locks} " not in line or " visible_writes=0 " not in line):
            return False
    return True


def main():
    scratch = Path(os.environ["RUNNER_TEMP"])
    folder = scratch / "build"
    app = folder / NAME
    archive = folder / "Skifia-Prototype-B.zip"
    report = package(app, archive, inspector=inspect)
    with tempfile.TemporaryDirectory(dir=scratch) as test:
        root = Path(test)
        subprocess.run(["/usr/bin/ditto", "-x", "-k", archive, root], check=True)
        env = dict(os.environ, SKIFIA_BATCH_TRIAL=str(root / "inventory-check"))
        for stage, marker in (
            ("interact", "UNITY_INVENTORY_OK targets=4 partial=2 remainder=3 restored=1"),
            ("restart", "UNITY_INVENTORY_RESTART_OK scrap=10 chest=3"),
        ):
            log = root / (stage + ".log")
            run = subprocess.run([binary(root / NAME), "-batchmode", "-nographics", "-logFile", log],
                                 timeout=90, env=env)
            trace = log.read_text(encoding="utf-8", errors="replace")
            required = [marker, "UNITY_BUILD_READY", "UNITY_B_HUD_OK icons=14 portrait=1 labels=2",
                        "UNITY_B4_HUD_OK languages=2 states=4",
                        "UNITY_B3_DIAGNOSTICS_OK bundle=1 idle=1 merged=1 alternate=1 deferred=1",
                        "UNITY_B4_MOVEMENT_OK axes=4 diagonal=1 opposed=1 inactive=1 warm=1",
                        "UNITY_B3_HOME_OK pieces=8 cloth=6 legacy=intact",
                        "UNITY_B3_BAG_OK slot=5 cloth=5 scrap=5",
                        "UNITY_B_PANEL_PLAN_OK passes=1 languages=2 chests=2",
                        "UNITY_B_CYCLES_OK pairs=24 cloth=6", "UNITY_B_FRAMES updates=48 ",
                        "UNITY_B_CURSOR_OK captures=12",
                        "UNITY_B_WALK_OK west=180 right=11 forward=28 target=Chest",
                        "UNITY_BUILD_AIM_OK self=ignored stances=2 occlusion=solid reach=checked"]
            frames = [line for line in trace.splitlines() if line.startswith("UNITY_B_FRAME ")]
            transitions_ok = valid_chest_cycles(frames)
            if stage == "interact":
                required.append("UNITY_B4_PRESS_OK aim=1 start=1 pause=90 unloaded=1")
                required.append("UNITY_B3_HUD_OK pending=1 languages=2 panel=1 hud=2 diagnostics=off")
                required.append("UNITY_B3_HARBOUR_OK drowned=1 pack=returned torch=seabed minutes=18")
                required.append("UNITY_BELT_OK wrap=2 chest=blocked shortcut=1")
                required.append("UNITY_BUILD_OK parts=10 balcony=94 rail=HQM stream=1")
            else:
                required.append("UNITY_B4_RESTART_OK crate=2 collected=1 blanks=4 energy=0 near=away failure=retry")
                required.append("UNITY_B4_SAVE_OK causes=4 languages=2 retry=300 cancelled=1")
                required.append("UNITY_B3_EXPIRY_OK water=1 land=1 partial=1 queued=2 languages=2")
                required.append("UNITY_B3_RESPAWN_OK choices=3 duplicate=blocked failure=retry suspend=drained expiry=preserved")
                required.append("UNITY_B3_RESTART_OK torch=18 land=30 prior=13 remaining=17 dive=1 respawns=3")
                required.append("UNITY_B3_DIVE_OK depth=31.5 tool=returned air=full retry=5")
                required.append("UNITY_BUILD_RESTART_OK pieces=8 door=open cloth=6")
            if (run.returncode or not transitions_ok or any(item not in trace for item in required) or
                    "UNITY_B_READY seed=1701 tiles=64 trees=1800 rocks=240" not in trace or
                    any(flag in trace for flag in ("Exception:", "Shader error", "Failed to load"))):
                for line in trace.splitlines():
                    if "Exception:" in line or line.startswith("UNITY_"):
                        print(line[:250])
                if not transitions_ok:
                    print("Unexpected chest sequence, cursor writes or saves")
                raise ValueError(f"Headless Unity interaction or recovery test failed at {stage}")
            for item in required:
                print(item)
    print("UNITY_MAC_SMOKE_OK", json.dumps(report, sort_keys=True))


if __name__ == "__main__":
    main()
