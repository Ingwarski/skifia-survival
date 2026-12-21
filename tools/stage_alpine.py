"""Verify and stage Unity's two matched sets of Poly Haven material maps."""
import hashlib
import json
from pathlib import Path

SOURCE = Path(__file__).resolve().parents[1] / "prototypes/alpine"
MATERIALS = ("cliff", "snow")
CHANNELS = ("diff", "nor_gl", "arm")


def stage_alpine(destination, source=SOURCE):
    manifest = json.loads((source / "manifest.json").read_bytes())
    maps = manifest["materials"]
    if (sorted(maps) != list(MATERIALS) or manifest["license"] != "CC0-1.0"
            or manifest["license_url"] != "https://polyhaven.com/license"):
        raise ValueError("Unexpected alpine material or license")
    credits = ["Cliff and snow materials from Poly Haven, CC0 1.0.", manifest["license_url"]]
    verified = {}
    for name in MATERIALS:
        item = maps[name]
        names = [f"{name}_{channel}.jpg" for channel in CHANNELS]
        if set(item["files"]) != set(names):
            raise ValueError(f"Incomplete alpine texture set for {name}")
        for filename in names:
            entry = item["files"][filename]
            image = source / filename
            if image.is_symlink() or not image.is_file():
                raise ValueError(f"Missing alpine texture {filename}")
            data = image.read_bytes()
            if len(data) != entry["bytes"] or hashlib.sha256(data).hexdigest() != entry["sha256"]:
                raise ValueError(f"Changed alpine texture {filename}")
            verified[filename] = data
        credits.append(f"{item['title']} by {', '.join(item['creators'])} · {item['source']}")
    if sum(map(len, verified.values())) != manifest["source_bytes"]:
        raise ValueError("Incorrect alpine texture byte count")
    destination.mkdir(parents=True, exist_ok=True)
    for filename, data in verified.items():
        (destination / filename).write_bytes(data)
    return "\n".join(credits) + "\n"
