"""Inspect and package a disposable Apple Silicon export on a GitHub macOS runner."""
import argparse
import hashlib
import json
import os
from pathlib import Path
import plistlib
import subprocess
import tempfile
import unicodedata

if __package__:
    from .size_budget import installed_size, within_limit
else:
    from size_budget import installed_size, within_limit


NAME = "Скіфія"
IDENTIFIER = "io.github.ingwarski.skifia.prototypea"


def digest(path):
    sha = hashlib.sha256()
    with path.open("rb") as stream:
        for block in iter(lambda: stream.read(1024 * 1024), b""):
            sha.update(block)
    return sha.hexdigest()


def inspect(app, *, sign_if_unsigned=False):
    if unicodedata.normalize("NFC", app.name) != NAME + ".app" or not app.is_dir():
        raise ValueError(f"Expected {NAME}.app")
    # Check path containment and logical size before invoking platform tools.
    if not within_limit(installed_size([app])):
        raise ValueError("Unpacked export exceeds the installation budget")
    contents = app / "Contents"
    info = plistlib.loads((contents / "Info.plist").read_bytes())
    if (info.get("CFBundleIdentifier") != IDENTIFIER or info.get("CFBundlePackageType") != "APPL"
            or unicodedata.normalize("NFC", info.get("CFBundleExecutable", "")) != NAME):
        raise ValueError("Incorrect application identity")
    executable = contents / "MacOS" / NAME
    pack = contents / "Resources" / (NAME + ".pck")
    if not executable.is_file() or not os.access(executable, os.X_OK):
        raise ValueError("Missing or non-executable application binary")
    if not pack.is_file() or not pack.stat().st_size:
        raise ValueError("Missing or empty resource pack")
    arch = subprocess.check_output(["/usr/bin/lipo", "-archs", executable], text=True).strip()
    if arch != "arm64":
        raise ValueError(f"Expected only arm64, got {arch!r}")
    display = ["/usr/bin/codesign", "--display", "--verbose=2", app]
    details = subprocess.run(display, capture_output=True, text=True)
    if sign_if_unsigned and details.returncode and "not signed at all" in details.stderr:
        # Only sign a genuinely unsigned export. Never repair an invalid signature.
        subprocess.run(["/usr/bin/codesign", "--sign", "-", "--timestamp=none", app], check=True)
        details = subprocess.run(display, capture_output=True, text=True, check=True)
    details.check_returncode()
    if "Signature=adhoc" not in details.stderr:
        raise ValueError("Expected an ad-hoc signature for this prototype")
    subprocess.run(["/usr/bin/codesign", "--verify", "--deep", "--strict", app], check=True)
    size = installed_size([app])
    if not within_limit(size):
        raise ValueError("Signed app exceeds the installation budget")
    return dict(bundle_id=IDENTIFIER, architecture=arch, signature="adhoc", installed_bytes=size,
                executable_sha256=digest(executable), pck_sha256=digest(pack))


def package(app, archive, inspector=inspect):
    if (os.environ.get("GITHUB_ACTIONS") != "true" or os.environ.get("RUNNER_OS") != "macOS"
            or not os.environ.get("RUNNER_TEMP")):
        raise ValueError("Run this packaging step on a GitHub macOS runner")
    scratch = Path(os.environ["RUNNER_TEMP"]).resolve(strict=True)
    checksum = archive.with_suffix(".zip.sha256")
    for path in (app, archive, checksum):
        if path.is_symlink() or scratch not in path.resolve().parents:
            raise ValueError(f"Expected a runner scratch path for {path.name}")
    if archive.suffix != ".zip" or app.resolve() in archive.resolve().parents:
        raise ValueError("Choose a ZIP path outside the application")
    if archive.exists() or checksum.exists():
        raise ValueError("Refusing to overwrite an existing package or checksum")
    report = inspector(app, sign_if_unsigned=True)
    with tempfile.TemporaryDirectory(dir=scratch) as work:
        zipped = Path(work) / archive.name
        restored = Path(work) / "unpacked"
        subprocess.run(["/usr/bin/ditto", "-c", "-k", "--keepParent", app, zipped], check=True)
        subprocess.run(["/usr/bin/ditto", "-x", "-k", zipped, restored], check=True)
        if inspector(restored / app.name) != report:
            raise ValueError("Bundle changed after ZIP round trip")
        zipped.rename(archive)
    report.update(archive_bytes=archive.stat().st_size, archive_sha256=digest(archive))
    checksum.write_text(f"{report['archive_sha256']}  {archive.name}\n", encoding="utf-8")
    return report


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("app", type=Path)
    parser.add_argument("archive", type=Path)
    args = parser.parse_args()
    print(json.dumps(package(args.app, args.archive), sort_keys=True))
