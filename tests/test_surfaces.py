"""Keep both visual trials tied to one small, redistributable set of maps."""
import json
from pathlib import Path
import shutil
from tempfile import TemporaryDirectory
import unittest

from tools import stage_surfaces


class SurfaceTests(unittest.TestCase):
    def test_maps_and_credits(self):
        src = stage_surfaces.SOURCE
        register = json.loads((src / 'manifest.json').read_bytes())
        self.assertEqual(len(register['textures']), 4)
        self.assertEqual(sum(row['bytes'] for row in register['textures'].values()), register['source_bytes'])
        self.assertLess(register['source_bytes'], 4_000_000)
        with TemporaryDirectory() as temp:
            dest = Path(temp)
            credits = stage_surfaces.stage_surfaces(dest)
            for name, item in register['textures'].items():
                filename = name + '.jpg'
                self.assertEqual((dest / filename).read_bytes(), (src / filename).read_bytes())
                self.assertIn(item['source'], credits)
                self.assertTrue(all(author in credits for author in item['creators']))

    def test_replaced_map_rejected(self):
        with TemporaryDirectory() as temp:
            src = shutil.copytree(stage_surfaces.SOURCE, Path(temp) / 'maps')
            (src / 'stone.jpg').write_bytes(b'invalid')
            with self.assertRaisesRegex(ValueError, 'stone'):
                stage_surfaces.stage_surfaces(Path(temp) / 'player', src)

    def test_surface_registers_match(self):
        for engine in ('godot', 'unity'):
            folder = stage_surfaces.SOURCE.parent / engine
            register = json.loads((folder / 'assets.json').read_bytes())
            self.assertEqual((folder / register['surface_register']).resolve(),
                             stage_surfaces.SOURCE / 'manifest.json')

    def test_matching_camera_and_light(self):
        import re
        base = stage_surfaces.SOURCE.parent
        godot = (base / 'godot/island_views.gd').read_text(encoding='utf-8')
        unity = (base / 'unity/IslandViews.cs').read_text(encoding='utf-8')

        def views(source):
            return [(name, tuple(map(float, coords.replace('f', '').split(','))))
                    for name, coords in re.findall(r'["]([a-z]+)["], ([-0-9 ,.f]+)[)\]]', source)]

        self.assertEqual([name for name, _ in views(godot)],
                         ['beach', 'surf', 'forest', 'boulder', 'meadow', 'ridge'])
        self.assertEqual(views(godot), views(unity))
        for _, params in views(godot):
            self.assertEqual(len(params), 6)
