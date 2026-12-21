"""Stage the compact, redistributable near-boulder scan for Unity only."""
import hashlib
import json
from pathlib import Path

SOURCE = Path(__file__).resolve().parents[1] / "prototypes/scans"
FILES = ("Boulder.bytes", "BoulderAlbedo.jpg")


def stage_boulder(destination, source=SOURCE):
    register = json.loads((source / "manifest.json").read_bytes())
    if register["license"] != "CC0-1.0" or sorted(register["files"]) != list(FILES):
        raise ValueError("Unexpected boulder register")
    staged = {}
    for name in FILES:
        path = source / name
        record = register["files"][name]
        if path.is_symlink() or not path.is_file() or path.stat().st_size != record["bytes"]:
            raise ValueError(f"Missing or invalid scan input {name}")
        data = path.read_bytes()
        if hashlib.sha256(data).hexdigest() != record["sha256"]:
            raise ValueError(f"Unexpected scan content {name}")
        staged[name] = data
    destination.mkdir(parents=True, exist_ok=True)
    for name, data in staged.items():
        (destination / name).write_bytes(data)
    return (f"{register['title']} by {register['author']} · {register['source']}\n"
            f"Poly Haven · CC0 1.0 · {register['license_url']}\n"
            "Simplified and refitted mesh with original photographic albedo.\n")
