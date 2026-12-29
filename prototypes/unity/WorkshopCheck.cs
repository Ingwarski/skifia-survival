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
            if (restart)
            {
                CheckSaveProblems();
                Debug.Log("UNITY_B4_SAVE_OK causes=4 languages=2 retry=300 cancelled=1");
            }
            Debug.Log(restart
                ? "UNITY_B4_RESTART_OK crate=2 collected=1 blanks=4 energy=0 near=away failure=retry"
                : "UNITY_B4_PRESS_OK aim=1 start=1 pause=90 unloaded=1");
        }

        static void CheckSaveProblems()
        {
            const string secret = "/private/probe/example.v3";
            var denied = SaveProblem.From(new UnauthorizedAccessException(secret));
            Check(denied == SaveProblem.Access && SaveProblem.From(new System.Security.SecurityException()) == denied &&
                SaveProblem.From(new IOException(secret, unchecked((int)0x80070005))) == denied, "access classification");
            Check(SaveProblem.From(new IOException(secret, unchecked((int)0x80070070))) == SaveProblem.Full &&
                SaveProblem.From(new IOException(secret, unchecked((int)0x80070027))) == SaveProblem.Full &&
                SaveProblem.From(new IOException(secret)) == SaveProblem.Other &&
                SaveProblem.From(new InvalidDataException(secret)) == SaveProblem.Invalid, "storage classification");
            Check(denied.Retrying(false).Contains("write access") && denied.Cancelled(true).Contains("права на запис") &&
                !denied.Retrying(false).Contains("disk space") && !denied.Retrying(true).Contains("місце"),
                "permission guidance");
            foreach (var problem in SaveProblem.All)
                foreach (bool uk in new[] { false, true })
                {
                    string retry = problem.Retrying(uk), cancelled = problem.Cancelled(uk);
                    Check(retry.Contains(uk ? "Повторимо спробу" : "Autosave will retry") &&
                        cancelled.Contains(uk ? "Зміну скасовано" : "Change cancelled") &&
                        !retry.Contains(secret) && !cancelled.Contains(secret), "localized save outcomes");
                }
        }

        // Reproduce a stopped, full press with no death timer to drive a save.
        // Damage only the disposable destination, then restore it before retry.
        static void CheckCheckpoint(InventorySession session, string path)
        {
            var clock = session.Recovery;
            var line = session.Items.Workshop;
            var original = File.ReadAllBytes(path);
            clock.Advance(3);
            Check(line.ProgressTicks == 1803, "second batch in progress");
            try
            {
                File.WriteAllBytes(path, new byte[] { 0 });
                clock.Advance(1797);
                Check(clock.SavePending && line.Fittings == 2 && !line.Running && line.ProgressTicks == 0 &&
                    line.Energy == 4 && line.Blanks == 6 && new FileInfo(path).Length == 1 &&
                    clock.Message(false) == SaveProblem.Invalid.Retrying(false) &&
                    clock.Message(true) == SaveProblem.Invalid.Retrying(true), "full crate awaiting save");
                clock.Advance(300);
                Check(clock.SavePending && new FileInfo(path).Length == 1 &&
                    clock.Message(false) == SaveProblem.Invalid.Retrying(false), "retry still blocked");
                var change = session.Items.Copy();
                Check(change.CollectFitting() && !session.Publish(change) && clock.SavePending &&
                    clock.Message(false) == SaveProblem.Invalid.Cancelled(false) && line.Fittings == 2 &&
                    session.Items.Count(0) == 0, "reject collection separately from queued checkpoint");
            }
            finally { File.WriteAllBytes(path, original); }
            clock.Advance(299);
            Check(clock.SavePending && InventoryState.LoadTrial(path).Workshop.Fittings == 1, "no early retry");
            clock.Advance(1);
            var restored = InventoryState.LoadTrial(path).Workshop;
            Check(!clock.SavePending && clock.Message(false) == null && clock.Message(true) == null &&
                restored.Fittings == 2 && restored.Collected == 0 && restored.ProgressTicks == 0 &&
                restored.Blanks == 6 && restored.Energy == 4 && !restored.Running &&
                InventoryState.Load(path + ".bak").Workshop.ProgressTicks == Minute / 2, "retry persisted once");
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
                if (away)
                {
                    CheckCheckpoint(session, path);
                    clock.Advance(Minute * 3 - 600); // still five active minutes in total
                }
                else clock.Advance(Minute * 7 / 2);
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
                    Check(!clock.SavePending && clock.Message(false) == SaveProblem.Invalid.Cancelled(false) &&
                        clock.Message(true) == SaveProblem.Invalid.Cancelled(true), "transfer cancelled without retry");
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
