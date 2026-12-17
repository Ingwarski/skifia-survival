"""Build the shared 0.0 island fixture. Only --write replaces the listed fixture files."""
import argparse
from array import array
from collections import Counter
import hashlib
import json
import math
from pathlib import Path
import random
import sys

if __package__:
    from .terrain_assets import build_register
    from .terrain_scatter import scatter
else:
    from terrain_assets import build_register
    from terrain_scatter import scatter

FOLDER = Path(__file__).resolve().parents[1] / "tests/fixtures/engine-evaluation"
SEED = 1701
N = 513
EXTENT = 1500
STEP = EXTENT / (N - 1)
CLASSES = ("ocean", "beach", "meadow", "pine_forest", "rock", "snow", "dry_scrub", "shallow_water")

# Metres east and south from the NW corner. All paths are proposed centre lines.
SITES = {"spawn": (786, 1280), "ridge": (650, 874), "harbour": (942, 1136),
         "jetty": (960, 1264), "home": (853, 1235)}
DRIVE = [(480, 960, 1264), (488, 1012, 1252), (494, 1045, 1223),
         (502, 1080, 1158), (509, 1114, 1142), (516, 1142, 1163),
         (523, 1137, 1200), (531, 1095, 1245), (538, 1037, 1268),
         (544, 995, 1274), (550, 960, 1264)]
COURSE = [
    (0, 786, 1280, "spawn"), (22, 746, 1299, "wade"),
    (39, 734, 1317, "swim"), (62, 700, 1318, "swim"),
    (80, 690, 1290, "shore"), (100, 669, 1250, "look_back"),
    (120, 650, 1203, "forest_path"), (144, 570, 1130, "pines"),
    (169, 542, 1016, "foothills"), (191, 570, 928, "rocks"),
    (214, 650, 874, "ridge"), (235, 738, 912, "descent"),
    (260, 780, 1013, "wildlife"), (281, 812, 1090, "approach"),
    (300, 875, 1136, "gate"), (333, 934, 1136, "yard"),
    (367, 985, 1104, "storage"), (402, 985, 1104, "transfer"),
    (440, 993, 1177, "quay"), (474, 960, 1264, "board"),
    *((t, x, z, "drive" if t < 550 else "park") for t, x, z in DRIVE),
    (562, 915, 1250, "house_path"), (575, 861, 1236, "door"),
    (577, 853, 1235, "home"), (580, 861, 1236, "exit"),
    (600, 786, 1280, "spawn"),
]


def blend(t):
    return 0.0 if t <= 0 else 1.0 if t >= 1 else t * t * (3 - 2 * t)


def mix(a, b, w):
    return a + (b - a) * w


def noise(period, salt):
    """Seeded smooth value noise sampled on the grid, row by row."""
    rng = random.Random(SEED + salt)
    size = (N - 1) // period + 2
    knots = [[rng.random() * 2 - 1 for _ in range(size)] for _ in range(size)]
    coords = [(i // period, blend(i % period / period)) for i in range(N)]
    for j, weight in coords:
        row = [mix(a, b, weight) for a, b in zip(knots[j], knots[j + 1])]
        yield [mix(row[i], row[i + 1], fraction) for i, fraction in coords]


def hill(x, z, a, b, rx, rz):
    return max(0.0, 1 - ((x - a) / rx) ** 2 - ((z - b) / rz) ** 2) ** 2


def pad(x, z, a, b, half_width, half_length, margin):
    return blend(1 - max(abs(x - a) - half_width, abs(z - b) - half_length) / margin)


# The packed trail has a gentle longitudinal grade. Keep the neighbouring rock rough.
PROFILE = (9, 16, 37, 69, 94, 72, 37, 16, 5.25)
TRAIL = [(x, z, h) for (_, x, z, _), h in zip(COURSE[6:15], PROFILE)]


def trail_height(x, z, ground):
    total = weight = 0
    for (a, b, h), (c, d, k) in zip(TRAIL, TRAIL[1:]):
        dx, dz = c - a, d - b
        t = min(1, max(0, ((x - a) * dx + (z - b) * dz) / (dx * dx + dz * dz)))
        dist = math.hypot(x - a - t * dx, z - b - t * dz)
        w = blend((37 - dist) / 30) / (25 + dist * dist)
        total += mix(h, k, t) * w
        weight += w
    return mix(ground, total / weight, blend(weight * 390)) if weight else ground


def road_distance(x, z):
    nearest = float("inf")
    for (_, a, b), (_, c, d) in zip(DRIVE, DRIVE[1:]):
        dx, dz = c - a, d - b
        t = min(1, max(0, ((x - a) * dx + (z - b) * dz) / (dx * dx + dz * dz)))
        nearest = min(nearest, (x - a - t * dx) ** 2 + (z - b - t * dz) ** 2)
    return math.sqrt(nearest)


def surface(x, z, broad, mid, detail, fine, biome):
    # Domain-warped coastline with a lee bay, western headland and a southern landing.
    u, v = x + 56 * broad + 25 * detail, z + 39 * mid + 12 * fine
    distance = 598 - math.hypot((u - 748) * 0.97, (v - 732) * 1.06)
    distance += 41 * mid + 15 * detail + 5 * fine
    distance -= 150 * hill(x, z, 195, 715, 285, 223)
    distance -= 142 * hill(x, z, 1147, 273, 209, 249)
    distance += 100 * hill(x, z, 341, 1110, 226, 253)
    distance -= 94 * hill(x, z, 600, 119, 168, 220)
    # Fade out coastline roughness inland so a cove cannot carve a vertical slot
    # in a mountain on the opposite side of a noise cell.
    inland = 598 - math.hypot((x - 748) * 0.97, (z - 732) * 1.06)
    distance = mix(distance, inland + 18 * broad, blend((inland - 105) / 112))
    south = pad(x, z, 898, 1320, 262, 74, 102)
    distance = mix(distance, 1296 - z + 8 * mid + 3 * detail - 0.00032 * (x - 805) ** 2, south)

    # Two connected massifs with a lower, traversable saddle on the test route.
    spine_x = x + 41 * broad + 8 * detail
    spine_z = z + 29 * mid + 6 * detail
    ridge = (129 * hill(spine_x, spine_z, 528, 482, 328, 274)
             + 101 * hill(spine_x, spine_z, 802, 572, 289, 212)
             + 88 * hill(x + 10 * mid, z + 5 * detail, 646, 855, 270, 270)
             + 48 * hill(spine_x, spine_z, 1070, 780, 283, 236))
    relief = 22 + 15 * broad + 10 * mid + 2.8 * detail + 0.85 * fine
    relief += ridge * (1 + 0.046 * detail + 0.010 * fine + 0.085 * (1 - abs(mid)))
    h = mix(distance * 0.103, max(6, relief), blend((distance - 40) / 230))
    if h < 0:
        h = max(-31.5, h * (1 + 0.05 * detail))
    if z > 980 and x > 740:
        h = mix(h, 5.25, pad(x, z, 942, 1136, 76, 67, 62))
        h = mix(h, 4.25, pad(x, z, 853, 1235, 21, 17, 46))
        # Keep the road navigable and let its verge blend into the surrounding ground.
        if 920 < x < 1185 and 1100 < z < 1315:
            h = mix(h, 2.6 + (1264 - z) * 0.021, blend((27 - road_distance(x, z)) / 20))
    if 505 < x < 912 and 837 < z < 1240:
        h = trail_height(x, z, h)
    # The approach and house verges must not change the level usable yard.
    if 870 <= x <= 1014 and 1070 <= z <= 1202:
        h = mix(h, 5.25, pad(x, z, 942, 1136, 60, 53, 12))
    code = round((h + 32) * 256)
    h = code / 256 - 32
    if h <= 0:
        kind = 7 if h > -4 else 0
    elif h < 3.2 + 0.35 * detail:
        kind = 1
    elif h >= 83 + 8 * mid + 5 * fine:
        kind = 5
    elif h > 58 + 10 * detail + 8 * biome or (mid + fine * 0.4 > 0.96 and h > 16):
        kind = 4
    elif x + 76 * mid + 32 * detail > 1020 and z < 966 + 92 * biome + 46 * detail:
        kind = 6
    elif (biome + 0.42 * mid + 0.25 * detail > 0.07 or
          hill(x, z, 615, 1120, 198, 168) > 0.14) and h > 6:
        kind = 3
    else:
        kind = 2
    return code, kind


def generate():
    heights, biomes = array("H"), bytearray()
    fields = [noise(p, n) for n, p in enumerate((85, 33, 12, 4, 48))]
    for row, rows in enumerate(zip(*fields)):
        for col, samples in enumerate(zip(*rows)):
            code, kind = surface(col * STEP, row * STEP, *samples)
            heights.append(code)
            biomes.append(kind)
    return heights, biomes


def grid_description(heights, biomes, register):
    count = Counter(biomes)
    probes = [(0, 0), (512, 512), (268, 437), (222, 298), (326, 388),
              (224, 398), (408, 267), (195, 317), (242, 451), (425, 412)]
    return {
        "version": 1, "seed": SEED, "status": "proposed",
        "coordinates": {"origin": "northwest", "columns": "east", "rows": "south",
                        "extent_m": [EXTENT, EXTENT], "vertices": [N, N], "step_m": STEP,
                        "godot_xyz": ["east", "height", "south"],
                        "unity_xyz": ["east", "height", "-south"]},
        "elevation": {"format": "uint16_le", "sea_code": 8192, "units_per_m": 256,
                      "min_m": min(heights) / 256 - 32, "max_m": max(heights) / 256 - 32},
        "files": {row["file"]: row["sha256"] for row in register["assets"]},
        "classes": [{"id": i, "name": name, "vertices": count[i]} for i, name in enumerate(CLASSES)],
        "probes": [{"column": x, "row": z, "code": heights[z * N + x],
                    "metres": heights[z * N + x] / 256 - 32, "biome": biomes[z * N + x]}
                   for x, z in probes],
    }


def layout(heights, biomes):
    route = [dict(t_s=t, label=label, east_m=x, south_m=z) for t, x, z, label in COURSE]
    sites = [dict(id=key, east_m=x, south_m=z) for key, (x, z) in SITES.items()]
    return {
        "version": 1, "seed": SEED, "status": "proposed",
        "coordinates": "Metres east and south from NW. Project onto the shared surface.",
        "sites": sites, "route": route,
        "actors": {
            "guard": [[x, z] for z in (1088, 1118, 1154, 1184) for x in (888, 910, 932, 954, 976)],
            "wildlife_paths": [[[602, 1154], [582, 1136]], [[549, 1030], [557, 1062]],
                               [[784, 1014], [795, 1041]]],
            "vehicle": list(SITES["jetty"]), "machine": [851, 1232],
        },
        "scatter_columns": ["east_m", "south_m", "yaw_deg_clockwise_from_north", "scale_pct"],
        "scatter": scatter(heights, biomes, route, sites),
    }


def encode(obj):
    """Keep transform rows compact so a single placement change has a one-line diff."""
    if "scatter" not in obj:
        return (json.dumps(obj, ensure_ascii=False, indent=2) + "\n").encode("utf-8")
    header = {k: v for k, v in obj.items() if k != "scatter"}
    groups = []
    for kind, rows in obj["scatter"].items():
        body = ",\n".join("      " + json.dumps(row) for row in rows)
        groups.append(f'    "{kind}": [\n{body}\n    ]')
    text = json.dumps(header, indent=2)[:-2] + ',\n  "scatter": {\n'
    return (text + ",\n".join(groups) + "\n  }\n}\n").encode("utf-8")


def write_or_verify(path, data, write):
    if path.is_symlink():
        raise ValueError(f"Refusing redirected fixture {path.name}")
    if write:
        path.write_bytes(data)
    elif path.read_bytes() != data:
        raise ValueError(f"Regenerated {path.name} differs from the checked-in fixture")


def build(write=False):
    heights, biomes = generate()
    packed = heights[:]
    if sys.byteorder != "little":
        packed.byteswap()
    write_or_verify(FOLDER / "heights.r16", packed.tobytes(), write)
    write_or_verify(FOLDER / "biomes.r8", biomes, write)
    register = build_register(FOLDER)
    data = {"asset_register": register,
            "terrain_and_biomes": grid_description(heights, biomes, register),
            "placements_and_paths": layout(heights, biomes)}
    plan_file = FOLDER / "island.json"
    source = plan_file.read_text(encoding="utf-8")
    plan = json.loads(source)
    if plan["bindings"]["seed"] != SEED:
        raise ValueError("Unexpected island seed")
    for name, obj in data.items():
        raw = encode(obj)
        write_or_verify(FOLDER / (name + ".json"), raw, write)
        key = name + "_sha256"
        field = json.dumps(key) + ": "
        old = field + json.dumps(plan["bindings"][key])
        if source.count(old) != 1:
            raise ValueError(f"Expected exactly one binding for {key}")
        source = source.replace(old, field + json.dumps(hashlib.sha256(raw).hexdigest()))
    write_or_verify(plan_file, source.encode("utf-8"), write)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--write", action="store_true", help="regenerate the versioned terrain data")
    args = parser.parse_args()
    build(args.write)
    print("Wrote terrain and bindings." if args.write else "Terrain and placements reproduced byte for byte.")
