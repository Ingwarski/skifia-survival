using System;
using System.IO;
using UnityEngine;

namespace Skifia.Prototypes
{
    // The two headless Mac launches share only disposable files. Advance
    // actual free-play ticks rather than waiting for a wall-clock minute.
    internal static class WorkshopCheck
    {
        const int Minute = 60 * SharedReplay.TickHz;

        static void Check(bool ok, string message)
        {
            if (!ok) throw new InvalidOperationException("Workshop probe: " + message);
        }

        internal static void Run(Transform parent, IslandWorld world, string folder, bool restart)
        {
            Trial(parent, world, Path.Combine(folder, "press-near.v3"), false, restart);
            Trial(parent, world, Path.Combine(folder, "press-away.v3"), true, restart);
            Debug.Log(restart
                ? "UNITY_B4_RESTART_OK crate=2 collected=1 blanks=4 energy=0 near=away failure=retry"
                : "UNITY_B4_PRESS_OK aim=1 start=1 pause=90 unloaded=1");
        }

        static void Trial(Transform parent, IslandWorld world, string path, bool away, bool restart)
        {
            var session = new InventorySession(parent, world, path);
            var press = session.Workshop;
            var clock = session.Recovery;
            var walker = world.Walker;
            var view = walker.Camera;
            Check(press != null && clock != null, "open save");
            WorkshopState Line() => session.Items.Workshop;

            void Approach()
            {
                walker.Respawn(press.Site.Approach, 135, -14);
                for (int i = 0; i < 15; i++)
                    walker.Step(Vector2.zero, false, false, false, null, false);
                press.Stream(true);
                Physics.SyncTransforms();
                view.transform.rotation = Quaternion.LookRotation(press.Site.FocusPoint - view.transform.position);
                Check(walker.Grounded && press.Site.Loaded && press.Site.Focus(view), "standing reach");
            }

            void Leave()
            {
                if (!away) return;
                var far = press.Site.Centre + Vector3.forward * 110f;
                far.y = world.Land.HeightAt(far.x, far.z) + .05f;
                walker.Respawn(far, 0, 0);
                press.Stream(true);
                Check(!press.Site.Loaded && !press.Aiming, "unload clears visuals and aim");
            }

            void Tap()
            {
                press.BeginFrame();
                Check(press.Aim(view, true, true, false), "press down");
                press.BeginFrame();
                Check(press.Aim(view, false, false, true), "press up");
            }

            try
            {
                Approach();
                if (!restart)
                {
                    clock.Advance(Minute);
                    Check(!Line().Started && Line().Fittings == 0, "no work before start");
                    press.Aim(view, true, true, false);
                    var rotation = view.transform.rotation;
                    view.transform.rotation = Quaternion.LookRotation(Vector3.up, Vector3.right);
                    Check(!press.Aim(view, false, false, true) && !Line().Started, "look-away cancels");
                    view.transform.rotation = rotation;
                    Tap();
                    Check(Line().Running && InventoryState.LoadTrial(path).Workshop.Started, "durable start");
                    Leave();
                    clock.Advance(Minute * 3 / 2);
                    clock.Suspend();
                    var saved = InventoryState.LoadTrial(path).Workshop;
                    Check(saved.Fittings == 1 && saved.Energy == 8 && saved.Blanks == 8 &&
                        saved.ProgressTicks == Minute / 2, "pause in second batch");
                    return;
                }

                Check(Line().ProgressTicks == Minute / 2 && Line().Fittings == 1 && Line().Running,
                    "no time during restart");
                Leave();
                clock.Advance(Minute * 7 / 2);
                var full = InventoryState.LoadTrial(path).Workshop;
                Check(full.Fittings == 2 && full.Energy == 4 && full.Blanks == 6 &&
                    full.ProgressTicks == 0 && !full.Running, "blocked at five minutes");
                Approach();

                // A failed collection must change neither the crate nor the bag.
                var original = File.ReadAllBytes(path);
                try
                {
                    File.WriteAllBytes(path, new byte[] { 0 });
                    Tap();
                    Check(Line().Collected == 0 && Line().Fittings == 2 && session.Items.Count(0) == 0 &&
                        session.Notice == InventorySession.Result.SaveFailed, "failed transfer");
                }
                finally { File.WriteAllBytes(path, original); }
                Tap();
                Check(Line().Fittings == 1 && Line().ProgressTicks == 0 && Line().Running &&
                    session.Items.Item(0) == ItemId.Fitting && session.Items.Count(0) == 1, "one fitting taken");
                Leave();
                clock.Advance(Minute - 1);
                Check(Line().Fittings == 1 && Line().Energy == 4, "no blocked-time credit");
                clock.Advance(1);
                var final = InventoryState.LoadTrial(path);
                Check(final.Workshop.Fittings == 2 && final.Workshop.Collected == 1 &&
                    final.Workshop.Blanks == 4 && final.Workshop.Energy == 0 && !final.Workshop.Running &&
                    final.Item(0) == ItemId.Fitting && final.Count(0) == 1, "final balance");
            }
            finally
            {
                // The outer player probe expects a grounded walker on exit.
                if (away) Approach();
                session.SetActive(false);
                clock.Dispose();
                press.Dispose();
                session.Build.Dispose();
            }
        }
    }
}
