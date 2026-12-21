"""Bake original fractured bedrock and periodic snow from seed 1701 for Unity A.

All dimensions in metres. Locations use east/south, face vertices use east/up/north.
The baked player assets contain no replay coordinates or alternate height field.
"""
from collections import defaultdict
from functools import lru_cache
import math
import random
import struct

STEP = 1500 / 512
SNOW = 512


@lru_cache(maxsize=1)
def snow():
    """Pack a toroidal granular surface, its normals and broad wind-packed relief."""
    size = SNOW
    mask = size - 1
    rng = random.Random(1701)
    count = size * size
    fine = [rng.uniform(-.75, .75) for _ in range(count)]
    drift = [0.] * count
    # Overlap soft irregular mounds at different scales. No rescaling at the
    # borders. The centre, its slopes and every footprint wrap independently.
    for layer, radius, amplitude in ((fine, 2, 1.), (fine, 5, .65), (fine, 11, .43),
                                      (drift, 13, .48), (drift, 32, .72), (drift, 65, 1.)):
        for _ in range(round(count / radius**2)):
            cx, cy = rng.randrange(size), rng.randrange(size)
            angle = rng.uniform(-math.pi, math.pi) if layer is fine else rng.uniform(-.95, .6)
            stretch = rng.uniform(1., 1.6 if layer is fine else 2.1)
            c, s = math.cos(angle) / radius, math.sin(angle) / radius
            amount = rng.uniform(-amplitude, amplitude)
            for dy in range(-radius, radius + 1):
                row = ((cy + dy) & mask) * size
                for dx in range(-radius, radius + 1):
                    u, v = c * dx + s * dy, (c * dy - s * dx) * stretch
                    w = 1. - u * u - v * v
                    if w > 0:
                        layer[row + ((cx + dx) & mask)] += amount * w * w
    packed = bytearray(count * 4)
    for channel in range(4):
        if channel < 2:
            step = 1 if channel == 0 else size
            wrap = mask * step
            layer = [fine[(i & ~wrap) | ((i - step) & wrap)] -
                     fine[(i & ~wrap) | ((i + step) & wrap)] for i in range(count)]
        else:
            layer = fine if channel == 2 else drift
        mean = sum(layer) / count
        scale = (41 if channel < 2 else 43) / math.sqrt(sum((x - mean)**2 for x in layer) / count)
        packed[channel::4] = bytes(max(0, min(255, round(127.5 + (x - mean) * scale))) for x in layer)
    return bytes(packed)


def height(grid, x, south):
    u, v = x / STEP, south / STEP
    index = int(v) * 513 + int(u)
    u, v = u % 1, v % 1
    a, b, c, d = (grid[index + k] for k in (0, 1, 513, 514))
    if u + v > 1:
        a, b, c, u, v = d, c, b, 1 - u, 1 - v
    return (a - 8192 + u * (b - a) + v * (c - a)) / 256


def clip(faces, plane):
    """Clip a convex solid. Rejoin the shared intersections in outward order."""
    a, b, c, limit = plane
    rim = {}
    kept = []
    for face in faces:
        poly = []
        p = face[-1]
        prev = a*p[0] + b*p[1] + c*p[2] - limit
        for q in face:
            dist = a*q[0] + b*q[1] + c*q[2] - limit
            if (prev > 0) != (dist > 0):
                key = (p, q) if p < q else (q, p)
                if key not in rim:
                    t = prev / (prev - dist)
                    rim[key] = tuple(v + (w - v)*t for v, w in zip(p, q))
                poly.append(rim[key])
            if dist <= 0:
                poly.append(q)
            p, prev = q, dist
        if len(poly) >= 3:
            kept.append(poly)
    if rim:
        # Normals for these cuts always have a horizontal component.
        x, y, z = (sum(values) / len(rim) for values in zip(*rim.values()))
        def angle(p):
            u, v, w = p[0]-x, p[1]-y, p[2]-z
            return math.atan2(((a*a+c*c)*v - b*(a*u+c*w)) / math.sqrt(a*a+b*b+c*c), c*u - a*w)
        kept.append(sorted(rim.values(), key=angle))
    return kept


def block(rng, tilt):
    base = [(-1,-1,-1), (1,-1,-1), (1,-1,1), (-1,-1,1)]
    cap = [(x, 1, z) for x, _, z in base]
    faces = [base, cap[::-1]] + [[base[i-1], cap[i-1], cap[i], base[i]] for i in range(4)]
    # Break corners, split the upper shoulders, then plane off the crown.
    for i in range(4):
        a = (i + rng.uniform(.28, .72)) * math.pi / 2
        faces = clip(faces, (math.cos(a), rng.uniform(.04,.31), math.sin(a), rng.uniform(.76,1.18)))
    for i in range(3):
        a = i * math.tau / 3 + rng.uniform(-.55,.55)
        faces = clip(faces, (math.cos(a), rng.uniform(.6,1.2), math.sin(a), rng.uniform(.78,1.38)))
    # The underside can be exposed on the downhill side of an overhang.
    for i in range(4):
        a = (i + .10) * math.pi / 2
        faces = clip(faces, (math.cos(a), -1.04, math.sin(a), 1.36))
    return clip(faces, (tilt, 1, rng.uniform(-.24,.35), rng.uniform(.57,.95)))


def barriers(layout):
    """Spatial buckets around movement segments, fixed views and existing props."""
    avoid = defaultdict(list)
    def mark(x, z, r):
        avoid[int(x//16), int(z//16)].append((x,z,r))
    route = [(p['east_m'],p['south_m']) for p in layout['route']]
    for (x,z),(u,v) in [*zip(route,route[1:]), *layout['actors']['wildlife_paths']]:
        n = max(1, math.ceil(math.hypot(x-u,z-v)/2))
        for j in range(n+1):
            mark(x+(u-x)*j/n, z+(v-z)*j/n, 5.)
    for kind in ('pine','boulder'):
        for x, z, _, scale in layout['scatter'][kind]:
            mark(x,z,scale*.022)
    for x,z in [(730,898), (657,909), (647,860), (920,927)]:
        mark(x,z,4.)
    def clear(x,z,r):
        for i in range(int((x-r-5)//16), int((x+r+5)//16)+1):
            for j in range(int((z-r-5)//16), int((z+r+5)//16)+1):
                for u,v,d in avoid.get((i,j), ()):
                    if (x-u)**2 + (z-v)**2 < (r+d)**2:
                        return False
        return True
    return clear


def crags(heights, layout):
    grid = struct.unpack('<263169H', heights)
    rng = random.Random(layout['seed'])
    clear = barriers(layout)
    chunks = defaultdict(list)
    centres = []
    # Prefer steep shoulders and convex summits. One family shares a strike
    # and dip, with offset, partly buried slabs and small fragments below.
    for _ in range(1450):
        x, z = rng.uniform(340,1200), rng.uniform(270,1040)
        h = height(grid,x,z)
        if h < 48:
            continue
        west,east,north,south = [height(grid,x+u,z+v) for u,v in ((-6,0),(6,0),(0,-6),(0,6))]
        dx, dz = (west-east)/12, (north-south)/12
        grade = math.hypot(dx,dz)
        crown = h - (west+east+north+south)*.25
        if grade < .46 and crown < .48:
            continue
        if rng.random() > .31 + .53*grade + .27*crown:
            continue
        scale = rng.uniform(2., 5.3) * (1.23 if crown > .55 or grade > 1 else 1.)
        if any((x-u)**2+(z-v)**2 < (scale+d+2)**2 for u,v,d in centres):
            continue
        centres.append((x,z,scale))
        strike = math.atan2(dx,dz) + rng.uniform(-.46,.46)
        tilt = rng.uniform(-.42,.42)
        for j in range(rng.randint(4,9)):
            along = scale * rng.uniform(-2.,2.) if j else 0.
            down = scale * rng.uniform(-.75,1.55) if j else 0.
            cx = x + along*math.cos(strike) + down*math.sin(strike)
            cz = z - along*math.sin(strike) + down*math.cos(strike)
            k = scale * (1. if not j else rng.uniform(.25,.89) if j<4 else rng.uniform(.09,.41))
            u,v,w = k*rng.uniform(.81,1.42), k*rng.uniform(.72,1.76), k*rng.uniform(.44,.93)
            angle = strike + rng.uniform(-.38,.38)
            c,s = math.cos(angle),math.sin(angle)
            # A shear leaves the base embedded while offsetting the exposed lip.
            lean = rng.uniform(-.28,.2)
            if not clear(cx,cz,math.hypot(u,w+abs(lean)*v)):
                continue
            cy = height(grid,cx,cz)
            def place(p):
                a,b,d = u*p[0], v*p[1], w*p[2]+lean*v*p[1]
                return cx+c*a-s*d, cy+b, -cz+s*a+c*d
            faces = [[place(p) for p in face] for face in block(rng, tilt)]
            # Reject an entire solid if two fracture planes nearly coincide.
            # Discarding just a sliver would leave a hole in the collision shell.
            if any(math.dist(p, f[i-1]) < .005 for f in faces for i,p in enumerate(f)):
                continue
            chunks[int(cx//125), int(cz//125)].append(faces)
    return chunks


def pack(chunks):
    # Store each vertex once per solid. The player splits normals at fractures.
    data = bytearray(struct.pack('<4sH', b'CRG1',len(chunks)))
    for bodies in chunks.values():
        data.extend(struct.pack('<H', len(bodies)))
        for faces in bodies:
            points = dict.fromkeys(p for face in faces for p in face)
            data.extend((len(points),len(faces)))
            for index, p in enumerate(points):
                points[p] = index
                data.extend(struct.pack('<fff', *p))
            for face in faces:
                data.append(len(face))
                data.extend(points[p] for p in face)
    return bytes(data)
