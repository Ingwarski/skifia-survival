using System;
using System.IO;
using UnityEngine;
using static Skifia.Prototypes.InventoryState;

namespace Skifia.Prototypes
{
    // Exported Mac player, two separate processes. Only the batch sandbox is
    // touched. Jump to test positions and advance fixed ticks without a wall wait.
    internal static class RecoveryCheck
    {
        const int Minute = SharedReplay.TickHz * 60;
        static void Check(bool ok, string label)
        {
            if (!ok) throw new InvalidOperationException("Recovery probe: " + label);
        }

        static Vector3 At(RecoveryPoint p) => new Vector3(p.X, p.Y, p.Z);

        internal static void Run(Transform parent, IslandWorld world, InventorySession previous,
            string folder, bool restart)
        {
            string legacy = Path.Combine(folder, "session.v2");
            string path = Path.ChangeExtension(legacy, ".v3");
            byte[] original = File.ReadAllBytes(legacy);
            previous.SetActive(false);
            var session = new InventorySession(parent, world, path);
            var recovery = session.Recovery;
            var walker = world.Walker;
            Check(recovery != null && session.Items.Plan.Pieces.Count == 8, "load B2 construction");
            var terrain = recovery.Terrain;
            Check(terrain.Harbour(out Vector3 sea), "clear water south of jetty");

            void Move(bool dive = false) =>
                walker.Step(Vector2.zero, false, false, false, null, false, dive);
            void Beach()
            {
                walker.Respawn(new Vector3(786, world.Land.HeightAt(786, -1280) + .05f, -1280), 0, -6);
                session.Build.Stream(true);
                for (int i = 0; i < 15; i++) Move();
                Check(walker.Grounded && !walker.Swimming && session.Build.Near, "dry start");
            }
            void Surface()
            {
                walker.Respawn(sea, 0, -6);
                session.Build.Stream(true);
                Move();
                Check(walker.Swimming && !recovery.Underwater && !session.Build.Near, "surface");
            }
            void Dive()
            {
                for (int i = 0; i < 100; i++) Move(true);
                Check(recovery.Underwater, "dive");
            }
            bool Aim(RecoveryPoint point, bool loose, bool take)
            {
                var view = walker.Camera;
                view.transform.rotation = Quaternion.LookRotation(
                    At(point) + Vector3.up * (loose ? .1f : .24f) - view.transform.position, Vector3.right);
                return recovery.Target(view, take);
            }

            void CheckBag()
            {
                var items = session.Items;
                Check(items.HasPack && items.Item(Bag) == ItemId.Scrap && items.Count(Bag) == 5 &&
                    items.Item(Bag + 4) == ItemId.Cloth && items.Count(Bag + 4) == 5, "original pack slots");
                Debug.Log("UNITY_B3_BAG_OK slot=5 cloth=5 scrap=5");
            }

            bool Respawn(int choice)
            {
                // Block only in the headless probe. Use the player's real
                // non-blocking poll and keep Unity calls on this thread.
                if (!recovery.RequestRespawn(choice)) return false;
                Check(session.Items.Dead && !recovery.RequestRespawn(choice) &&
                    !session.Publish(session.Items), "ignore duplicate choice and competing write");
                Check(System.Threading.SpinWait.SpinUntil(() =>
                {
                    recovery.FinishRespawn();
                    return !recovery.Spawning;
                }, 10000), "respawn checkpoint timed out");
                return !session.Items.Dead;
            }

            if (!restart)
            {
                Beach();
                Check(recovery.SetRest(false) && recovery.SetRest(true), "place roll and bed");
                var kit = session.Items.Copy();
                Check(kit.HasPack && kit.Count(Bag) == 5 && kit.Move(Chest + 1, Gear, 1) == 1, "gear");
                Check(kit.Move(Chest + 11, Bag + 4, 5) == 5, "cloth in fifth pack slot");
                kit.Selected = 1;
                Check(session.Publish(kit) && kit.Item(Belt + 1) == ItemId.Torch, "torch in hand");
                Surface();
                Dive();
                for (int i = 1; i < 40 * SharedReplay.TickHz; i++) recovery.Step();
                Check(!session.Items.Dead && recovery.Air > 0, "breath before final tick");
                recovery.Step();
                Check(session.Items.Dead && session.Items.Deaths.Count == 1 && LoadTrial(path).Dead,
                    "save on drowning");
                var drop = session.Items.Deaths[0];
                Check(drop.Water && drop.Pack.Y == 0 && drop.Loose.Y < -4f &&
                    drop.Held == ItemId.Torch && drop.HeldCount == 1 && drop.Count(ItemId.Torch) == 0 &&
                    drop.Count(ItemId.Cap) == 1 && drop.Count(ItemId.Pack) == 1 && drop.Count(ItemId.Scrap) == 5,
                    "split water drops");
                IslandDisplay.CheckRespawnText(session);
                Check(Respawn(2) && session.Items.Count(Belt + 1) == 1, "roll spawn");
                recovery.Advance(12 * Minute);
                Surface();
                Check(Aim(drop.Pack, false, true) && session.Items.HasPack && session.Items.Item(Gear) == ItemId.Cap,
                    "retrieve floating pack");
                CheckBag();
                Check(session.Items.Deaths[0].PackCount == 0 && !Aim(drop.Loose, true, true), "torch out of reach");
                recovery.Suspend();
                var saved = LoadTrial(path);
                Check(saved.Deaths[0].RemainingTicks == 18 * Minute && saved.Deaths[0].Held == ItemId.Torch,
                    "water deadline");
                Debug.Log("UNITY_B3_HARBOUR_OK drowned=1 pack=returned torch=seabed minutes=18");
            }
            else
            {
                CheckBag();
                var first = session.Items.Deaths[0];
                Check(session.Items.Deaths.Count == 1 && session.Items.Roll.HasValue && session.Items.Bed.HasValue &&
                    first.RemainingTicks == 18 * Minute && first.PackCount == 0 && first.Held == ItemId.Torch,
                    "restart without offline time");
                Surface();
                Dive();
                Aim(first.Loose, true, false);
                Check(recovery.Aiming && recovery.Loose && recovery.TargetId == first.Id &&
                    session.Items.Copy().Recover(first.Id, true) == 1, "sunken torch reachable");
                recovery.Advance(5 * Minute);
                Beach();
                var kit = session.Items.Copy();
                kit.Selected = 5;
                Check(kit.Count(Belt + 5) == 0 && session.Publish(kit) && recovery.Die(), "empty hand land death");
                var other = session.Items.Deaths[1];
                Check(session.Items.Deaths[0].RemainingTicks == 13 * Minute && !other.Water &&
                    other.HeldCount == 0 && other.RemainingTicks == 30 * Minute, "independent clocks");
                Check(Respawn(3), "bed spawn");
                // Simulate an unreadable write destination at expiry. Only the
                // disposable batch snapshot is involved. Keep a second timer live.
                byte[] beforeExpiry = File.ReadAllBytes(path);
                try
                {
                    File.WriteAllBytes(path, new byte[] { 0 });
                    recovery.Advance(13 * Minute);
                    Check(recovery.SavePending && new FileInfo(path).Length == 1 &&
                        session.Items.Deaths.Count == 1 && session.Items.Deaths[0].RemainingTicks == 17 * Minute,
                        "expiry write refused");
                    Check(recovery.Message(false)?.Contains("Save failed") == true &&
                        recovery.Message(true)?.Contains("Не вдалося зберегти") == true, "save warning takes priority");
                    Check(recovery.Message(false) == SaveProblem.Invalid.Retrying(false) &&
                        recovery.Message(true) == SaveProblem.Invalid.Retrying(true), "expiry save will retry");
                }
                finally { File.WriteAllBytes(path, beforeExpiry); }
                recovery.Advance(5 * SharedReplay.TickHz);
                var saved = LoadTrial(path);
                Check(!recovery.SavePending && saved.Deaths.Count == 1 && saved.Deaths[0].Id == other.Id &&
                    saved.Deaths[0].RemainingTicks == 17 * Minute - 5 * SharedReplay.TickHz, "retry expiry save");
                Check(session.Notice != InventorySession.Result.SaveFailed &&
                    recovery.Message(false) == $"Time’s up · #{first.Id} · Seabed · Torch ×1" &&
                    recovery.Message(true) == $"Час минув · #{first.Id} · Дно · Смолоскип ×1", "expired torch only");
                Beach();
                walker.Respawn(At(other.Pack) + Vector3.up * .05f, 0, -85);
                Move();
                Check(Aim(other.Pack, false, true) && session.Items.Deaths.Count == 0, "collect land pack");
                Check(recovery.Die() && Respawn(1), "beach respawn");
                Debug.Log("UNITY_B3_RESTART_OK torch=18 land=30 prior=13 remaining=17 dive=1 respawns=3");

                // At the lowest seabed, spend several seconds aiming before
                // pickup. Couple oxygen to every movement tick on the round trip.
                var deep = new Vector3(93.75f, -1.3f, -93.75f);
                walker.Respawn(deep, 0, -6);
                session.Build.Stream(true);
                Move();
                Check(recovery.Die(), "deep water drop");
                var bottom = session.Items.Deaths[session.Items.Deaths.Count - 1];
                Check(bottom.Water && bottom.Loose.Y < -31.4f && bottom.Held == ItemId.StoneTool &&
                    Respawn(2), "deep seabed");
                walker.Respawn(deep, 0, -6);
                session.Build.Stream(true);
                for (int i = 0; i < 22 * SharedReplay.TickHz; i++)
                {
                    Move(true);
                    recovery.Step();
                }
                Check(recovery.Underwater && Aim(bottom.Loose, true, true), "collect from deepest seabed");
                for (int i = 0; i < 14 * SharedReplay.TickHz && recovery.Underwater; i++)
                {
                    walker.Step(Vector2.zero, true, false, false, null, false);
                    recovery.Step();
                }
                Check(!session.Items.Dead && !recovery.Underwater && recovery.Air == 1f &&
                    session.Items.Deaths[session.Items.Deaths.Count - 1].HeldCount == 0, "resurface with tool");
                Debug.Log("UNITY_B3_DIVE_OK depth=31.5 tool=returned air=full retry=5");

                // One catch-up step expires two sites. Another death clears
                // the pickup prompt but must keep both notices in map ID order.
                var dry = session.Items.Deaths[0];
                Check(session.Items.Deaths.Count == 2 && !dry.Water && dry.Held == ItemId.StoneTool,
                    "unclaimed land pair");
                recovery.Advance(RecoveryTicks);
                Beach();
                Check(session.Items.Deaths.Count == 0 && recovery.Die(), "expire both sites before next death");
                Check(recovery.Message(false) == $"Time’s up · #{dry.Id} · Land · Pack ×{dry.PackCount} + Stone hatchet ×1" &&
                    recovery.Message(true) == $"Час минув · #{dry.Id} · Суходіл · Рюкзак ×{dry.PackCount} + Кам’яна сокира ×1",
                    "first queued expiry on respawn panel");
                recovery.Advance(4 * SharedReplay.TickHz);
                Check(recovery.Message(false) == $"Time’s up · #{bottom.Id} · Surface · Pack ×{bottom.PackCount}" &&
                    recovery.Message(true) == $"Час минув · #{bottom.Id} · Поверхня води · Рюкзак ×{bottom.PackCount}",
                    "second queued expiry excludes recovered tool");
                recovery.Advance(4 * SharedReplay.TickHz);
                Check(recovery.Message(false) == null && session.Items.Deaths.Count == 1,
                    "expiry notice dismissed, newer site retained");
                Debug.Log("UNITY_B3_EXPIRY_OK water=1 land=1 partial=1 queued=2 languages=2");

                // A failed asynchronous replace must not move the walker or
                // issue starter items. Repair only this disposable fixture.
                var pending = File.ReadAllBytes(path);
                Vector3 position = walker.Position;
                try
                {
                    File.WriteAllBytes(path, new byte[] { 0 });
                    Check(!Respawn(1) && session.Items.Dead && session.Items.Count(Belt) == 0 &&
                        walker.Position == position && recovery.Message(false)?.Contains("Save failed") == true &&
                        new FileInfo(path).Length == 1, "failed respawn must leave the choice open");
                    Check(!recovery.SavePending && recovery.Message(false) == SaveProblem.Invalid.Cancelled(false) &&
                        recovery.Message(true) == SaveProblem.Invalid.Cancelled(true), "respawn requires another choice");
                }
                finally { File.WriteAllBytes(path, pending); }
                int remaining = session.Items.Deaths[0].RemainingTicks;
                Check(recovery.RequestRespawn(1), "retry beach after failed write");
                recovery.Advance(7);
                recovery.Suspend();
                var resumed = LoadTrial(path);
                Check(!recovery.Spawning && !session.Items.Dead && !resumed.Dead &&
                    resumed.Deaths[0].RemainingTicks == remaining - 7 &&
                    session.Items.Deaths[0].RemainingTicks == remaining - 7 &&
                    resumed.Item(Belt) == ItemId.StoneTool && resumed.Item(Belt + 1) == ItemId.Torch,
                    "suspend drains respawn write and preserves active ticks");
                Beach();
                Check(recovery.Die() && recovery.RequestRespawn(3), "expiry during respawn");
                recovery.Advance(remaining - 7);
                recovery.Suspend();
                var expired = LoadTrial(path);
                Check(!expired.Dead && expired.Deaths.Count == 1 && session.Items.Deaths.Count == 1 &&
                    expired.Deaths[0].RemainingTicks == RecoveryTicks - remaining + 7,
                    "expiry checkpoint follows worker without restoring old site");
                Debug.Log("UNITY_B3_RESPAWN_OK choices=3 duplicate=blocked failure=retry suspend=drained expiry=preserved");
            }

            Beach();
            var home = session.Items.Copy();
            home.UseHome(true);
            Check(home.Count(Chest) == 6 && home.Item(Chest) == ItemId.Cloth &&
                home.Plan.Pieces.Count == 8 && home.Plan.Pieces[5].Open, "storage unchanged");
            Check(Convert.ToBase64String(File.ReadAllBytes(legacy)) == Convert.ToBase64String(original),
                "legacy snapshot changed");
            session.SetActive(false);
            recovery.Dispose();
            session.Workshop.Dispose();
            session.Build.Dispose();
            Debug.Log("UNITY_B3_HOME_OK pieces=8 cloth=6 legacy=intact");
        }
    }
}
