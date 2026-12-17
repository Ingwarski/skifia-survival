"""Seeded surface placements on the 1,500 m square evaluation island."""
from random import Random


SIDE = 513
EXTENT = 1500
SPACING = 4
CLEARANCE = {"spawn": 12, "ridge": 7, "harbour": 70, "jetty": 12, "home": 24}
# Count, minimum and maximum uniform scale in percent.
ASSETS = {"pine": (1800, 80, 120), "boulder": (240, 70, 130)}


def _reserve(heights, biomes, route, sites):
    """Return a predicate that reserves space for each accepted centre."""
    if len(heights) != SIDE * SIDE or len(biomes) != SIDE * SIDE:
        raise ValueError("Scatter needs both 513 × 513 grids")
    points = [(p["east_m"], p["south_m"]) for p in route]
    segments = []
    for (x, z), (u, v) in zip(points, points[1:]):
        dx, dz = u - x, v - z
        segments.append((x, z, dx, dz, dx * dx + dz * dz))
    pads = [(s["east_m"], s["south_m"], CLEARANCE[s["id"]] ** 2) for s in sites]
    buckets = {}

    def reserve(kind, x, z, allowed):
        if not (0 <= x < EXTENT and 0 <= z < EXTENT):
            return False
        i = z * (SIDE - 1) // EXTENT * SIDE + x * (SIDE - 1) // EXTENT
        biome = biomes[i]
        if biome not in allowed:
            return False
        corners = (i, i + 1, i + SIDE, i + SIDE + 1)
        if any(biomes[j] != biome for j in corners):
            return False
        a, b, c, d = (heights[j] for j in corners)
        # One horizontal cell spans 750 height units. Bound both gradient
        # components over the entire cell, including either mesh diagonal.
        rise_x = max(abs(b - a), abs(d - c))
        rise_z = max(abs(c - a), abs(d - b))
        limit = 450 if kind == "pine" else 750
        if min(a, b, c, d) <= 8192 or rise_x ** 2 + rise_z ** 2 > limit ** 2:
            return False
        if any((x - u) ** 2 + (z - v) ** 2 < r2 for u, v, r2 in pads):
            return False
        for u, v, dx, dz, length2 in segments:
            t = ((x - u) * dx + (z - v) * dz) / length2 if length2 else 0
            t = min(1, max(0, t))
            if (x - u - t * dx) ** 2 + (z - v - t * dz) ** 2 < 36:
                return False
        cx, cz = x // SPACING, z // SPACING
        for ix in range(cx - 1, cx + 2):
            for iz in range(cz - 1, cz + 2):
                for u, v in buckets.get((ix, iz), ()):
                    if (x - u) ** 2 + (z - v) ** 2 < SPACING ** 2:
                        return False
        buckets.setdefault((cx, cz), []).append((x, z))
        return True

    return reserve


def scatter(heights, biomes, route, sites):
    """Return integer [east m, south m, clockwise yaw from north, scale %] rows."""
    reserve = _reserve(heights, biomes, route, sites)
    draw = Random(1701).random
    result = {}
    for kind, (count, low, high) in ASSETS.items():
        rows = result[kind] = []
        for attempt in range(count * 200):
            # Prefer exposed rock for three quarters of boulders. If the rock
            # patch is too small, allow forest floor for the remainder.
            allowed = (3,)
            if kind == "boulder" and len(rows) < 3 * count // 4:
                allowed = (4,) if attempt < count * 100 else (3, 4)
            x, z = int(draw() * EXTENT), int(draw() * EXTENT)
            if reserve(kind, x, z, allowed):
                rows.append([x, z, int(draw() * 360), low + int(draw() * (high - low + 1))])
                if len(rows) == count:
                    break
        if len(rows) != count:
            raise ValueError(f"Insufficient clear ground for {count} {kind} placements")
    return result


def validate_scatter(data, heights, biomes, route, sites):
    """Check the registered rows against the terrain, paths and one another."""
    if not isinstance(data, dict) or data.keys() != ASSETS.keys():
        raise ValueError("Expected pine and boulder placements")
    reserve = _reserve(heights, biomes, route, sites)
    for kind, (count, low, high) in ASSETS.items():
        rows = data[kind]
        if not isinstance(rows, list) or len(rows) != count:
            raise ValueError(f"Expected {count} {kind} placements")
        allowed = (3,) if kind == "pine" else (3, 4)
        for index, row in enumerate(rows):
            if not isinstance(row, list) or len(row) != 4 or any(type(v) is not int for v in row):
                raise ValueError(f"Malformed {kind} row {index}")
            x, z, yaw, scale = row
            if not (0 <= yaw < 360 and low <= scale <= high and reserve(kind, x, z, allowed)):
                raise ValueError(f"Invalid {kind} placement at row {index}")
