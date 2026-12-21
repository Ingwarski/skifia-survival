"""Check the generated Unity data after quantisation to player precision."""
from collections import Counter
import io
import json
import math
from pathlib import Path
import statistics
import struct
import unittest

from tools import unity_alpine as alpine
from tools.check_island import PLAN


class AlpineTests(unittest.TestCase):
    def test_snow_channels(self):
        texture = alpine.snow()
        self.assertEqual(len(texture), 512 * 512 * 4)
        for i in range(4):
            channel = texture[i::4]
            self.assertAlmostEqual(statistics.mean(channel), 127.5, delta=1)
            self.assertTrue(38 < statistics.pstdev(channel) < 46)
        # Adjacent pixels select matching sides of a wrapped normal even
        # across tile boundaries. R/G slopes point away from crystal peaks.
        for y in (0, 33, 112, 511):
            for x in (0, 52, 318, 511):
                def read(u, v, ch):
                    return texture[4*((v % 512)*512 + (u % 512)) + ch]
                for ch, dx, dy in ((0, 1, 0), (1, 0, 1)):
                    slope = read(x-dx, y-dy, 2) - read(x+dx, y+dy, 2)
                    if abs(slope) > 2:
                        self.assertGreater((read(x, y, ch) - 127.5)*slope, 0)

    def test_bedrock(self):
        heights = PLAN.with_name('heights.r16').read_bytes()
        grid = struct.unpack('<263169H', heights)
        layout = json.loads(PLAN.with_name('placements_and_paths.json').read_bytes())
        chunks = alpine.crags(heights, layout)
        blob = alpine.pack(chunks)
        self.assertLess(len(blob), 800000)
        stream = io.BytesIO(blob)
        self.assertEqual(stream.read(4), b'CRG1')
        def count():
            return int.from_bytes(stream.read(2), 'little')
        n = count()
        self.assertEqual(n, len(chunks))
        totals = [0, 0, 0]
        nearby = set()
        path = [(p['east_m'],p['south_m']) for p in layout['route']]
        for _ in range(n):
            size = 0
            bodies = count()
            self.assertGreater(bodies, 0)
            totals[0] += bodies
            for _ in range(bodies):
                verts, faces = stream.read(2)
                points = [struct.unpack('<fff', stream.read(12)) for _ in range(verts)]
                centre = tuple(sum(c)/verts for c in zip(*points))
                # Even the bounding circle must clear the route by a player's
                # width. Sample the actual segments, independent of the bake.
                cx, _, cz = centre
                radius = max(math.hypot(x-cx,z-cz) for x,_,z in points)
                for (x,y), (u,v) in zip(path, path[1:]):
                    dx,dy = u-x, v-y
                    fraction = ((cx-x)*dx+(-cz-y)*dy) / max(dx*dx+dy*dy, 1e-9)
                    t = min(1, max(0, fraction))
                    self.assertGreater(math.hypot(x+t*dx-cx, y+t*dy+cz) - radius, 1.)
                dist = [y - alpine.height(grid, x, -z) for x,y,z in points]
                self.assertLess(min(dist), 0, 'floating outcrop')
                self.assertGreater(max(dist), 0, 'buried outcrop')
                for x,z in ((647,860), (730,898), (657,909)):
                    d = math.hypot(centre[0]-x, -centre[2]-z)
                    self.assertGreater(d, 4)
                    if d < 40 and max(dist)>1:
                        nearby.add(x)
                edges = Counter()
                for _ in range(faces):
                    length = stream.read(1)[0]
                    self.assertTrue(3 <= length <= 24)
                    ring = list(stream.read(length))
                    size += length
                    totals[2] += length - 2
                    edges.update(zip(ring, ring[1:] + ring[:1]))
                    first = points[ring[0]]
                    a,b,c = [x-y for x,y in zip(first, centre)]
                    for i in range(2,length):
                        u,v,w = [x-y for x,y in zip(points[ring[i-1]],first)]
                        r,s,t = [x-y for x,y in zip(points[ring[i]],first)]
                        self.assertGreater(a*(v*t-w*s) + b*(w*r-u*t) + c*(u*s-v*r), 0,
                                           'degenerate or inward-facing rock')
                self.assertTrue(all(val == edges[j,i] == 1 for (i,j), val in edges.items()))
                self.assertEqual(verts - len(edges)//2 + faces, 2)
            totals[1] += size
            self.assertLess(size, 65535)
        self.assertEqual(stream.read(), b'')
        self.assertEqual(nearby, {647, 730, 657})
        register = Path(__file__).resolve().parents[1] / 'prototypes/unity/assets.json'
        ground = next(r for r in json.loads(register.read_bytes())['assets'] if r['id']=='ground_materials')
        costs = ground['estimates']
        self.assertEqual([n, *totals, len(blob)], [costs['crag_'+k] for k in
                         ('chunks','blocks','vertices','triangles','bytes')])
