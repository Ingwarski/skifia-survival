"""Match the staged Unity project to the Godot inputs without launching an editor."""
import json
from pathlib import Path
import plistlib
import re
import subprocess
import sys
from tempfile import TemporaryDirectory
import unittest
from unittest.mock import patch

from tools import package_unity, stage_unity

SOURCE = stage_unity.SOURCE
FIXTURE = stage_unity.PLAN.parent


class UnityTrialTests(unittest.TestCase):
    @unittest.skipUnless(sys.platform == "darwin", "AppKit runner")
    def test_mac_diagnostics_edges(self):
        with TemporaryDirectory() as scratch:
            probe = Path(scratch) / "keys"
            subprocess.run(["xcrun", "clang", "-fobjc-arc", "-fblocks", "-framework", "AppKit",
                            Path(__file__).parent / "engine/MacDiagnosticsTest.m", "-o", probe], check=True)
            subprocess.run([probe], check=True, timeout=10)

    def test_staged_island(self):
        with TemporaryDirectory() as scratch:
            project = Path(scratch) / "UnityTrial"
            stage_unity.stage(project)
            if sys.platform == "darwin":
                bundle = project / "Assets/Plugins/SkifiaDiagnostics.bundle"
                subprocess.run(["codesign", "--verify", "--strict", bundle], check=True)
                subprocess.run(["lipo", bundle / "Contents/MacOS/SkifiaDiagnostics",
                                "-verify_arch", "arm64"], check=True)
            with self.assertRaisesRegex(ValueError, "new staging"):
                stage_unity.stage(project)
            data = project / "Assets/Resources/Island"
            for name, target in (("heights.r16", "heights.bytes"), ("biomes.r8", "biomes.bytes"),
                                 ("initial_world.json", "world.json"),
                                 ("input_and_camera_replay.json", "replay.json")):
                self.assertEqual((data / target).read_bytes(), (FIXTURE / name).read_bytes())
            staged = json.loads((data / "scatter.json").read_bytes())
            shared = json.loads((FIXTURE / "placements_and_paths.json").read_bytes())
            self.assertEqual(staged["seed"], 1701)
            for kind in ("pine", "boulder"):
                rows = [[v[key] for key in "xyzw"] for v in staged[kind]]
                self.assertEqual(rows, shared["scatter"][kind])
            self.assertEqual([p.relative_to(project).as_posix() for p in project.rglob("route.json")],
                             ["Assets/Editor/route.json"])
            route = json.loads((project / "Assets/Editor/route.json").read_bytes())
            self.assertEqual(route["probes"], json.loads((FIXTURE / "terrain_and_biomes.json").read_bytes())["probes"])
            self.assertEqual([p["tick"] for p in route["samples"]], list(range(0, 18001, 60)))
            for script in ("IslandTrial", "IslandWorld", "IslandWalker", "IslandRendering", "CoverProbe",
                           "BuildSession", "BuildSite", "BuildPlan", "BuildArt", "BuildDisplay", "ConstructionCheck",
                           "InteractionFrames", "InventoryDisplay", "InventoryArt",
                           "RecoveryState", "RecoverySession", "RecoveryCheck", "RecoveryDisplay",
                           "RecoveryWorld", "RecoveryArt",
                           "WorkshopState", "WorkshopSession", "WorkshopSite", "WorkshopDisplay", "WorkshopCheck",
                           "Editor/IslandProbe", "Editor/BuildPrototype"):
                self.assertTrue((project / f"Assets/{script}.cs").is_file())
            shaders = {p.stem for p in data.parent.glob("*.shader")}
            self.assertEqual(shaders, {"Grove", "Ground", "Sky", "Cover", "Ocean"})
            scan = json.loads((SOURCE.parent / "scans/manifest.json").read_bytes())
            for name in scan["files"]:
                self.assertEqual((data.parent / "Scans" / name).read_bytes(),
                                 (SOURCE.parent / "scans" / name).read_bytes())
            credits = (project / "Assets/StreamingAssets/Credits.txt").read_text(encoding="utf-8")
            sky = json.loads((SOURCE.parent / "sky/manifest.json").read_bytes())
            for item in (sky["title"], sky["source"], sky["license_url"], *sky["creators"]):
                self.assertIn(item, credits)
            self.assertEqual((data.parent / "Sunlight.hlsl").read_bytes(),
                             (SOURCE / "Resources/Sunlight.hlsl").read_bytes())
            self.assertEqual((data.parent / "SkyLight.png").read_bytes(),
                             (SOURCE.parent / "sky/SkyLight.png").read_bytes())
            alpine = json.loads((SOURCE.parent / "alpine/manifest.json").read_bytes())
            for material in alpine["materials"].values():
                for name in material["files"]:
                    self.assertEqual((data.parent / "Alpine" / name).read_bytes(),
                                     (SOURCE.parent / "alpine" / name).read_bytes())
                for item in [material["title"], material["source"], *material["creators"]]:
                    self.assertIn(item, credits)
            self.assertEqual((data / "relief.bytes").stat().st_size, 3251074)
            for name in ("snow.bytes", "crags.bytes"):
                self.assertFalse((data / name).exists())
            for item in ("title", "source", "author", "license_url"):
                self.assertIn(scan[item], credits)
            self.assertFalse(any(p.suffix in (".ulf", ".alf", ".pem", ".key") for p in project.rglob("*")))
            self.assertFalse((project / "Library").exists())
            for name in stage_unity.CONFIG:
                self.assertEqual((project / name).read_bytes(), (SOURCE / name).read_bytes())
            settings = json.loads((project / "Packages/manifest.json").read_bytes())
            self.assertEqual(settings["dependencies"]["com.unity.render-pipelines.universal"], "17.3.0")

    def test_unity_6_builtin_modules(self):
        # The HUD uses IMGUI. UnityEngine.TextRenderingModule is an assembly,
        # not a separately installable package in the pinned Unity Editor.
        dependencies = json.loads((SOURCE / "Packages/manifest.json").read_bytes())["dependencies"]
        modules = {name.removeprefix("com.unity.modules."): version
                   for name, version in dependencies.items() if name.startswith("com.unity.modules.")}
        expected = ("audio", "imageconversion", "imgui", "jsonserialize", "physics", "terrain", "ui")
        self.assertEqual(modules, dict.fromkeys(expected, "1.0.0"))

    def test_godot_control_parity(self):
        godot = (SOURCE.parent / "godot/walker.gd").read_text(encoding="utf-8")
        unity = (SOURCE / "Movement.cs").read_text(encoding="utf-8")
        for old, new in (("WALK_SPEED", "Walk"), ("RUN_SPEED", "Run"), ("CROUCH_SPEED", "Creep"),
                         ("SWIM_SPEED", "Swim"), ("CROUCH_HEIGHT", "Low"), ("HEIGHT", "Standing"),
                         ("LOOK_DEGREES_PER_PIXEL", "DegreesPerPixel"), ("RADIUS", "Radius")):
            with self.subTest(control=old):
                source = re.search(rf"^const {old} := ([0-9.]+)", godot, re.M)
                target = re.search(rf"\b{new} = ([0-9.]+)f", unity)
                self.assertEqual(float(source[1]), float(target[1]))

    def test_register(self):
        source = json.loads((SOURCE / "assets.json").read_bytes())
        prior = json.loads((SOURCE.parent / "godot/assets.json").read_bytes())
        self.assertEqual((source["stage"], source["seed"]), ("A", 1701))
        assets = {a["id"]: a for a in source["assets"]}
        self.assertEqual(len(assets), len(source["assets"]))
        self.assertEqual(set(assets), {a["id"] for a in prior["assets"]})
        for old in prior["assets"]:
            asset = assets[old["id"]]
            self.assertEqual(asset["license"], old["license"])
            self.assertIsNone(asset["measured_runtime_bytes"])
            for field in ("author", "provenance", "files", "redistribution", "dimensions",
                          "materials", "collision", "lod", "estimates"):
                self.assertTrue(asset[field])
            self.assertTrue(all((SOURCE / path).is_file() for path in asset["files"]))
        self.assertEqual(assets["ground_materials"]["estimates"]["base_triangles"], 512 * 512 * 2)
        self.assertEqual(assets["undergrowth"]["estimates"]["draw_buffer_bytes"], 6 * 432 * (64 + 16))
        self.assertEqual(sum(assets[k]["estimates"]["pcm_bytes"] for k in ("ambience", "footsteps")), 509952)
        scan = json.loads((SOURCE / source["scan_register"]).read_bytes())["files"]
        rock = assets["boulder"]["estimates"]
        self.assertEqual(rock["triangles_per_near_instance"], scan["Boulder.bytes"]["triangles"])
        self.assertEqual(rock["scan_input_bytes"], sum(f["bytes"] for f in scan.values()))
        self.assertEqual(assets["ocean"]["estimates"]["bathymetry_bytes"],
                         (FIXTURE / 'heights.r16').stat().st_size)

    def test_unity_inventory_has_separate_app_identity(self):
        with TemporaryDirectory() as work:
            for product, identity in (("A", "com.ingwarski.skifia.unitytrial"),
                                      ("B", "com.ingwarski.skifia.inventorytrial")):
                app = Path(work) / f"Skifia-Unity-{product}.app"
                (app / "Contents").mkdir(parents=True)
                for actual in package_unity.IDENTITIES.values():
                    (app / "Contents/Info.plist").write_bytes(plistlib.dumps({
                        "CFBundleIdentifier": actual, "CFBundleExecutable": "Player", "CFBundlePackageType": "APPL"}))
                    if actual == identity:
                        self.assertEqual(package_unity.binary(app), app / "Contents/MacOS/Player")
                    else:
                        with self.assertRaisesRegex(ValueError, "identity"):
                            package_unity.binary(app)
            self.assertEqual(package_unity.NAME, "Skifia-Unity-B.app")

    def test_batch_cursor_capture_only_on_normal_close(self):
        block = [f"UNITY_B_FRAME save_ms=0.00 lock_writes={lock} visible_writes=0 panel={panel}"
                 for lock, panel in ((1, "open"), (1, "close"), (1, "open"), (0, "close"))]
        frames = block * 12
        self.assertTrue(package_unity.valid_chest_cycles(frames))
        self.assertFalse(package_unity.valid_chest_cycles(frames[:-1]))
        for old, new in (("lock_writes=0", "lock_writes=1"), ("visible_writes=0", "visible_writes=1"),
                         ("save_ms=0.00", "save_ms=0.33"), ("panel=close", "panel=open")):
            with self.subTest(old=old):
                self.assertFalse(package_unity.valid_chest_cycles(frames[:-1] + [frames[-1].replace(old, new)]))

    def test_mac_identity_and_host_boundary(self):
        with TemporaryDirectory() as work, patch.dict("os.environ", {}, clear=True):
            base = Path(work)
            app = base / package_unity.NAME
            with self.assertRaisesRegex(ValueError, "GitHub macOS"):
                package_unity.package(app, base / "export.zip", inspector=package_unity.inspect)
            (app / "Contents").mkdir(parents=True)
            for identity, exe in (("io.github.ingwarski.skifia.prototypea", "Player"),
                                  (package_unity.ID, "../Player")):
                (app / "Contents/Info.plist").write_bytes(plistlib.dumps({
                    "CFBundleIdentifier": identity, "CFBundleExecutable": exe, "CFBundlePackageType": "APPL"}))
                with self.assertRaisesRegex(ValueError, "identity"):
                    package_unity.binary(app)
