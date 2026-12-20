"""Stage the same four verified sRGB source maps in either disposable player."""
from pathlib import Path
import hashlib
import json

SOURCE = Path(__file__).resolve().parents[1] / "prototypes/surfaces"
NAMES = ("bark", "meadow", "sand", "stone")


def stage_surfaces(destination, source=SOURCE):
    manifest = json.loads((source / "manifest.json").read_bytes())
    maps = manifest["textures"]
    if sorted(maps) != list(NAMES) or manifest["license"] != "CC0-1.0":
        raise ValueError("Unexpected material register")
    credits = ["Photographic diffuse maps from Poly Haven, CC0 1.0.", manifest["license_url"]]
    destination.mkdir(parents=True, exist_ok=True)
    for name in NAMES:
        item = maps[name]
        image = source / (name + ".jpg")
        if image.is_symlink() or not image.is_file():
            raise ValueError(f"Expected a local texture for {name}")
        data = image.read_bytes()
        if len(data) != item["bytes"] or hashlib.sha256(data).hexdigest() != item["sha256"]:
            raise ValueError(f"Changed surface texture {name}")
        (destination / image.name).write_bytes(data)
        credits.append(f"{item['title']} by {', '.join(item['creators'])} · {item['source']}")
    return "\n".join(credits) + "\n"
