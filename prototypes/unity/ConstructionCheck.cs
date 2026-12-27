using System;
using UnityEngine;
using static Skifia.Prototypes.InventoryState;

namespace Skifia.Prototypes
{
    // The hosted Mac launches the packaged player twice with one throwaway
    // save. Exercise the same edits and colliders as free play, without input.
    internal static class ConstructionCheck
    {
        static void Check(bool ok, string step)
        {
            if (!ok) throw new InvalidOperationException("Construction check failed at " + step);
        }

        // At spawn a ray from behind and above the player crosses the real
        // controller before the sand. An eye ray alone can start inside it.
        static void CheckWalker(BuildSession tool)
        {
            var body = tool.Walker.Body;
            var direction = new Vector3(0, -1, 1).normalized;
            var ray = new Ray(body.bounds.center - direction, direction);
            Check(Physics.Raycast(ray, out var first, BuildSite.Reach, Physics.AllLayers,
                QueryTriggerInteraction.Ignore) && first.collider == body, "walker blocks control ray");
            Check(tool.Site.Pick(ray, out var ground) == -1 && ground.collider is MeshCollider &&
                ground.distance > first.distance, "pick sand beyond walker");
        }

        // Replay the two beach positions without moving the live controller.
        static Vector3 Eye(BuildSession tool, Vector3 feet, bool low)
        {
            var eye = feet + tool.Walker.Camera.transform.localPosition;
            if (low) eye.y -= Movement.Standing - Movement.Low;
            return eye;
        }

        static Ray ToChest(BuildSession tool, bool low)
        {
            var eye = Eye(tool, new Vector3(774f, 1.8f, -1281.2f), low);
            return new Ray(eye, BuildSite.Origin(-1, 0) + Vector3.up * .34f - eye);
        }

        static void CheckReach(InventorySession session)
        {
            var tool = session.Build;
            // Measure to the front surface, through the open doorway.
            Vector3 face = BuildSite.Origin(-1, 0) + new Vector3(0, .34f, .36f);
            Ray At(float distance) => new Ray(face + Vector3.forward * distance, Vector3.back);
            Check(!tool.Aim(At(3.23f), false) && tool.OnChest, "inside use range");
            tool.ClearAim();
            Check(!tool.OnChest && !tool.Target.HasValue, "no stale prompt after capture loss");
            Check(!tool.Aim(At(3.27f), true) && !tool.Target.HasValue && !session.Open, "outside use range");
            Check(tool.Site.Pick(At(6.98f), out _) == 7 &&
                tool.Site.Pick(At(7.02f), out var miss) == -1 && !miss.collider, "tool range");
            var wall = new Ray(BuildSite.Origin(-1, 0) + new Vector3(-3f, .34f, 0), Vector3.right);
            Check(tool.Site.Pick(wall, out _) == 4 && !tool.Aim(wall, true) && !session.Open,
                "solid wall blocks chest");
        }

        // Run the same handoff code in the packaged player without moving a host cursor.
        sealed class FakeCursor : PlayCursor
        {
            internal CursorLockMode Mode;
            internal bool Shown = true;
            internal int Locks, VisibilityChanges;

            protected override CursorLockMode State
            {
                get => Mode;
                set { Mode = value; Locks++; }
            }

            protected override bool Visible
            {
                get
                {
                    Check(Mode == CursorLockMode.None, "check visibility after unlock");
                    return Shown;
                }
                set { Shown = value; VisibilityChanges++; }
            }
        }

        static void CheckCursor()
        {
            var pointer = new FakeCursor();
            pointer.Set(true);
            pointer.Set(true);
            Check(pointer.Mode == CursorLockMode.Locked && pointer.Locks == 1 &&
                pointer.VisibilityChanges == 0, "capture once without hiding");
            pointer.Mode = CursorLockMode.None; // external unlock while unfocused
            pointer.Set(true);
            Check(pointer.Mode == CursorLockMode.Locked && pointer.Locks == 2, "recapture after focus loss");
            pointer.Shown = false;
            pointer.Set(false);
            pointer.Set(false);
            Check(pointer.Mode == CursorLockMode.None && pointer.Locks == 3 && pointer.Shown &&
                pointer.VisibilityChanges == 1, "unlock and restore visibility once");
            pointer.Shown = false;
            pointer.Set(false);
            Check(pointer.Locks == 3 && pointer.Shown && pointer.VisibilityChanges == 2,
                "restore hidden pointer without resetting lock");
        }

        // Exercise repeated read-only panel transitions on the actual saved chest,
        // both before and after process restart. This is a state check, not an FPS test.
        static void CheckChestCycles(InventorySession session)
        {
            var before = session.Items;
            var frames = session.Frames;
            var originalPointer = session.Pointer;
            var originalClose = session.OnClose;
            var pointer = new FakeCursor();
            int captures = 0;
            session.Pointer = pointer;
            session.OnClose = () => { captures++; pointer.Set(true, frames); };
            try
            {
                for (int i = 0; i < 24; i++)
                {
                    bool capture = i % 2 == 0;
                    pointer.Set(true); // resume before the next approach, outside the timed handoff
                    frames.Begin(true);
                    Check(session.Build.Aim(ToChest(session.Build, (i & 1) == 1), true, true) &&
                        session.Open && session.ChestOpen && before.HomeActive &&
                        before.Count(Chest) == 6, "open loaded chest");
                    Check(pointer.Mode == CursorLockMode.None && pointer.Shown, "chest pointer available");
                    frames.EndInput();
                    frames.Begin(true);
                    session.Close(capture);
                    session.Close(); // a second close must never capture
                    frames.EndInput();
                    Check(captures == i / 2 + 1 &&
                        pointer.Mode == (capture ? CursorLockMode.Locked : CursorLockMode.None),
                        "capture on normal close only");
                    Check(session.Items == before && !before.HomeActive && !session.Open &&
                        !session.ChestOpen && before.Count(Chest) == 0, "close without publishing");
                }
                frames.Begin(false);
                frames.Flush();
            }
            finally
            {
                session.OnClose = originalClose;
                session.Pointer = originalPointer;
            }
            Debug.Log($"UNITY_B_CURSOR_OK captures={captures}");
            Debug.Log("UNITY_B_CYCLES_OK pairs=24 cloth=6");
        }

        // Exercise the approach with the real controller and the solids from
        // this launch. The batch player exits after the check. Never save a pose.
        static void CheckApproach(InventorySession session)
        {
            var tool = session.Build;
            var walker = tool.Walker;
            var items = session.Items;
            var spawn = walker.Position;
            void Face(float yaw) =>
                walker.Look(new Vector2(Mathf.DeltaAngle(walker.YawDeg, yaw), -walker.PitchDeg) * 10f);
            void Travel(Vector2 axis, int ticks)
            {
                // The gap between input commands allows the walker to decelerate.
                for (int i = 0; i < ticks + 12; ++i)
                {
                    walker.Step(i < ticks ? axis : Vector2.zero, false, false, false, null, false);
                    tool.Stream(true);
                    Check(tool.Near && !walker.Swimming, "beach plot stayed loaded");
                }
            }
            Face(270);
            Travel(Vector2.up, 180);
            var end = walker.Position;
            Check(spawn.x > 780f && end.x < 780f && Mathf.Abs(spawn.x - end.x - 10.5f) < .3f &&
                Mathf.Abs(spawn.z - end.z) < .15f, "west walk across cover seam");
            Face(204);
            Travel(Vector2.right, 11);
            Travel(Vector2.up, 28);
            Face(180);
            var eye = walker.Camera.transform.position;
            var target = BuildSite.Origin(-1, 0) + Vector3.up * .34f;
            Check(walker.Grounded && !walker.Crouched && session.Items == items && !session.Open &&
                !tool.Aim(new Ray(eye, target - eye), false) && tool.OnChest, "standing approach to doorway");
            Debug.Log("UNITY_B_WALK_OK west=180 right=11 forward=28 target=Chest");
        }

        internal static void Run(InventorySession session, bool restart)
        {
            var tool = session.Build;
            var site = tool.Site;
            Check(site.Loaded && site.Prepared, "prepared at spawn");
            int solids = site.Count;
            site.Prepare();
            Check(site.Prepared && site.Count == solids, "prepare without placement");
            site.Prepare();
            Check(site.Prepared && site.Count == solids, "repeat preparation");
            Debug.Log("UNITY_BUILD_READY");
            CheckWalker(tool);
            var deck = new Ray(BuildSite.Origin(0, 0) + Vector3.up * 1.5f, Vector3.down);
            var door = new Ray(BuildSite.Origin(-1, 0) + new Vector3(0, 1.3f, 2.1f), Vector3.back);
            var chest = new Ray(BuildSite.Origin(-1, 0) + Vector3.up * 1.65f, Vector3.down);
            void Place(Part kind, int x, int z, int turn = 0)
            {
                var piece = new Piece(kind, x, z, turn);
                site.Preview(piece, true);
                var error = tool.Place(piece);
                Check(error == BuildError.None, $"place {kind} ({error})");
            }
            if (!restart)
            {
                Check(site.Count == 0, "empty plot");
                for (int x = -2; x <= 1; x++)
                for (int z = -1; z <= 1; z++)
                    Check(site.Seated(x, z), $"pile depth {x},{z}");
                for (int i = 0; i < 10; i++)
                {
                    float angle = i * 36f * Mathf.Deg2Rad;
                    Check(BuildSession.Sector(new Vector2(Mathf.Sin(angle), Mathf.Cos(angle)) * 100f, 1f) == i,
                        "picker direction " + i);
                }
                site.ShowGrid();
                var feet = new Vector3(775.8f, 1.9f, -1280f);
                foreach (bool low in new[] { false, true })
                {
                    var ray = new Ray(Eye(tool, feet, low), Quaternion.Euler(22f, 202f, 0f) * Vector3.forward);
                    Check(site.Pick(ray, out var sand) == -1 && sand.collider is MeshCollider, "plot sand");
                    var snap = site.Snap(Part.Foundation, 0, sand.point);
                    Check(snap.X == -1 && snap.Z == 0 &&
                        !BuildSite.BlocksPlayer(snap, feet, low ? Movement.Low : Movement.Standing),
                        "clear foundation bay");
                }
                Place(Part.Foundation, 1, -1);
                Place(Part.Foundation, 1, 0);
                Place(Part.Wall, 1, 0, 1);
                Place(Part.Wall, 1, 0);
                Place(Part.Floor, 1, 0);
                Place(Part.Stairs, 1, -1);
                var steps = new Ray(BuildSite.Origin(1, -1) + Vector3.up * 3f, Vector3.down);
                Check(site.Pick(steps, out _) == 5, "stair ramp");
                for (int i = 5; i >= 0; i--) Check(tool.Change(i, true) == BuildError.None, "refund");
                Check(site.Count == 0 && session.Items.Stock(Grade.Twig) == 18, "clean plot");

                Place(Part.Foundation, -1, 0);
                var invalid = new Piece(Part.Balcony, 0, 0);
                site.Preview(invalid, false);
                Physics.SyncTransforms();
                var before = session.Items;
                Check(site.Pick(deck, out var ground) == -1 && ground.collider &&
                    site.Snap(Part.Balcony, 0, ground.point).X == 0 && ground.point.y < BuildSite.Deck,
                    "non-blocking preview and terrain snap");
                Check(tool.Place(invalid) == BuildError.Unsupported && session.Items == before &&
                    site.Count == 1 && before.Stock(Grade.Twig) == 17, "unsupported balcony");
                Place(Part.Pillar, 0, 0);
                Place(Part.Balcony, 0, 0);
                Place(Part.Rail, 0, 0, 1);
                Check(tool.Change(0, true) == BuildError.Dependent && site.Count == 4, "support removal");
                for (int i = 0; i < 4; i++) Check(tool.Change(3, false) == BuildError.None, "upgrade");
                Place(Part.Wall, -1, 0, 3);
                Place(Part.Door, -1, 0);
                Place(Part.Roof, -1, 0);
                Place(Part.Chest, -1, 0);
                Check(site.Pick(door, out _) == 5, "closed door");
                foreach (bool low in new[] { false, true })
                    Check(!tool.Aim(ToChest(tool, low), false) && tool.OnDoor, "door hides chest");
                tool.Aim(ToChest(tool, false), true);
                Check(session.Items.Plan.Pieces[5].Open && !session.Open, "standing door use");
                Check(tool.Aim(ToChest(tool, false), true) && session.Items.HomeActive, "standing chest use");
                session.Transfer(Main + 2);
                session.Close(false);
                Check(tool.Change(7, true) == BuildError.Loaded, "loaded chest");
                site.Stream(true, 81f, session.Items.Plan);
                Check(site.Count == 0 && site.Pick(deck, out _) == -1, "unload");
                site.Stream(true, 65f, session.Items.Plan);
            }
            var items = session.Items;
            var plan = items.Plan;
            Check(site.Count == 8 && plan.Pieces.Count == 8 && plan.Stability(2) == 94 &&
                plan.Pieces[3].Tier == Grade.HQM && plan.Pieces[5].Open, "restored structure");
            Check(site.Pick(door, out _) != 5 && site.Pick(deck, out _) == 2 &&
                site.Pick(chest, out _) == 7, "restored collision");
            Check(items.Stock(Grade.Wood) == 8 && items.Stock(Grade.Stone) == 10 &&
                items.Stock(Grade.Sheet) == 11 && items.Stock(Grade.HQM) == 5, "materials");
            Check(items.Count(Chest) == 0 && items.Count(Bag) == 5, "beach chest and backpack");
            CheckReach(session);
            foreach (bool low in new[] { false, true })
            {
                var eye = Eye(tool, new Vector3(777f, 1.8f, -1281.2f), low);
                Check(site.Pick(new Ray(eye, BuildSite.Origin(0, 0) - eye), out _) == 2, "balcony aim");
                var use = ToChest(tool, low);
                Check(!tool.Aim(use, false) && tool.OnChest, "home chest prompt");
                Check(tool.Aim(use, true) && session.ChestOpen && items.HomeActive &&
                    items.Item(Chest) == ItemId.Cloth && items.Count(Chest) == 6, "home chest use");
                session.Close(false);
            }
            Check(!items.HomeActive && items.Count(Chest) == 0, "independent storage");
            CheckCursor();
            CheckChestCycles(session);
            CheckApproach(session);
            Debug.Log("UNITY_BUILD_AIM_OK self=ignored stances=2 occlusion=solid reach=checked");
            Debug.Log(restart ? "UNITY_BUILD_RESTART_OK pieces=8 door=open cloth=6" :
                "UNITY_BUILD_OK parts=10 balcony=94 rail=HQM stream=1");
        }
    }
}
