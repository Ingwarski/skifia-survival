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

ID = "com.ingwarski.skifia.unitytrial"
NAME = "Skifia-Unity-A.app"


def binary(app):
    info = plistlib.loads((app / "Contents/Info.plist").read_bytes())
    name = info.get("CFBundleExecutable", "")
    if (info.get("CFBundleIdentifier") != ID or info.get("CFBundlePackageType") != "APPL"
            or not name or Path(name).name != name):
        raise ValueError("Incorrect Unity trial identity")
    return app / "Contents/MacOS" / name


def inspect(app, *, sign_if_unsigned=False):
    if app.name != NAME or not app.is_dir() or not within_limit(installed_size([app])):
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
    return dict(bundle_id=ID, architecture=arch, signature="adhoc", installed_bytes=size,
                executable_sha256=digest(player), data_sha256=digest(data / "globalgamemanagers"))


def main():
    scratch = Path(os.environ["RUNNER_TEMP"])
    folder = scratch / "build"
    app = folder / NAME
    archive = folder / "Skifia-Prototype-A.zip"
    report = package(app, archive, inspector=inspect)
    with tempfile.TemporaryDirectory(dir=scratch) as test:
        root = Path(test)
        subprocess.run(["/usr/bin/ditto", "-x", "-k", archive, root], check=True)
        log = root / "smoke.log"
        subprocess.run([binary(root / NAME), "-batchmode", "-nographics", "-logFile", log],
                       timeout=90, check=True)
        trace = log.read_text(encoding="utf-8", errors="replace")
        if ("UNITY_A_READY seed=1701 tiles=64 trees=1800 rocks=240" not in trace or
                any(flag in trace for flag in ("Exception:", "Shader error", "Failed to load"))):
            raise ValueError("Headless Unity startup failed")
    print("UNITY_MAC_SMOKE_OK", json.dumps(report, sort_keys=True))


if __name__ == "__main__":
    main()
