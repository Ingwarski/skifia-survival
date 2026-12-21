"""Stage the packed hemisphere used by both the sky and ocean shaders."""
import hashlib
import json
from pathlib import Path
import re
import struct

SOURCE = Path(__file__).resolve().parents[1] / "prototypes/sky"
TEXTURE = "SkyLight.png"


def stage_sky(destination, source=SOURCE):
    register = source / "manifest.json"
    image = source / TEXTURE
    if source.is_symlink() or any(p.is_symlink() or not p.is_file() for p in (register, image)):
        raise ValueError("Missing or linked sky input")
    sky = json.loads(register.read_bytes())
    creators = sky.get("creators")
    if (sky.get("file") != TEXTURE or sky.get("license") != "CC0-1.0"
            or sky.get("license_url") != "https://polyhaven.com/license"
            or not re.fullmatch(r"https://polyhaven\.com/a/[a-z0-9_]+", str(sky.get("source")))
            or not isinstance(creators, list) or not creators
            or not all(isinstance(s, str) and s.strip() for s in [sky.get("title"), *creators])):
        raise ValueError("Unexpected sky file or incomplete Poly Haven credits")

    data = image.read_bytes()
    if len(data) != sky.get("bytes") or hashlib.sha256(data).hexdigest() != sky.get("sha256"):
        raise ValueError(f"Changed sky texture {TEXTURE}")
    # Check the actual IHDR as well as the dimensions recorded in the register.
    if (data[:16] != b"\x89PNG\r\n\x1a\n\x00\x00\x00\rIHDR"
            or data[16:24] != struct.pack(">II", 4096, 4096)
            or (sky.get("width"), sky.get("height")) != (4096, 4096)
            or not data.endswith(b"\x00\x00\x00\x00IEND\xaeB\x60\x82")):
        raise ValueError(f"Expected a complete 4096 square PNG for {TEXTURE}")

    destination.mkdir(parents=True, exist_ok=True)
    with (destination / TEXTURE).open("xb") as output:
        output.write(data)
    return (f"Sky adapted from {sky['title']} by {', '.join(creators)} · {sky['source']}\n"
            f"Poly Haven, CC0 1.0 · {sky['license_url']}\n")
