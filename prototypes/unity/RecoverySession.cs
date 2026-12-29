using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace Skifia.Prototypes
{
    // B3 shares the construction/inventory transaction. All contents and their
    // deadlines cross the same file boundary as the player's new possessions.
    internal sealed class RecoverySession : IDisposable
    {
        // Allow the return trip to the 31.5 m seabed plus time to aim and collect.
        const int Hz = SharedReplay.TickHz, BreathTicks = 40 * Hz, AutoSave = 300 * Hz;
        readonly InventorySession owner;
        readonly RecoveryArt art;
        internal readonly RecoveryWorld Terrain;
        internal readonly IslandWorld World;
        internal Action OnRespawn;
        InventoryState Items => owner.Items;
        int air = BreathTicks, unsaved, retry;
        float started, noticeUntil;
        bool holding;
        string uk, en;
        readonly Queue<(string uk, string en)> expiries = new Queue<(string, string)>();
        int expiryTicks;
        Task<(InventoryState state, double writeMs)> respawnWrite;
        Vector3 destination;
        int spawnChoice, spawnTicks;
        double requestedAt;
        bool checkpointDue;
        internal bool Spawning => respawnWrite != null;

        internal bool MapOpen { get; private set; }
        internal bool Aiming { get; private set; }
        internal int TargetId { get; private set; }
        internal bool Loose { get; private set; }
        internal float DeathHold => holding ? Mathf.Clamp01((Time.time - started) / 1.5f) : 0;
        internal float Air => (float)air / BreathTicks;
        internal bool Underwater => !Items.Dead && World.Walker.Camera.transform.position.y < 0f;

        internal RecoverySession(InventorySession owner, Transform parent, IslandWorld world)
        {
            this.owner = owner;
            World = world;
            Terrain = new RecoveryWorld(world);
            art = new RecoveryArt(parent, world);
        }

        internal string Message(bool ukrainian)
        {
            if (owner.Notice == InventorySession.Result.SaveFailed)
                return owner.LastSaveProblem.Cancelled(ukrainian);
            if (SavePending) return pendingProblem.Retrying(ukrainian);
            if (Spawning && Time.realtimeSinceStartupAsDouble - requestedAt > .25)
                return ukrainian ? "Зберігаємо стан гри…" : "Saving respawn…";
            if (Time.time < noticeUntil) return ukrainian ? uk : en;
            if (expiries.Count == 0) return null;
            var site = expiries.Peek();
            return ukrainian ? site.uk : site.en;
        }

        internal bool Notice(string ukrainian, string english)
        {
            uk = ukrainian;
            en = english;
            noticeUntil = Time.time + 2.5f;
            return false;
        }

        SaveProblem pendingProblem;
        internal bool SavePending => pendingProblem != null;

        internal void Saved()
        {
            unsaved = retry = 0;
            pendingProblem = null;
        }

        void Checkpoint()
        {
            if (Spawning)
            {
                checkpointDue = true;
                return;
            }
            if (owner.TryPublish(Items, out var problem)) return;
            // The live clock already changed. Keep the checkpoint cause separate
            // from any rejected inventory operation while awaiting the retry.
            pendingProblem = problem ?? SaveProblem.Other;
            noticeUntil = 0; // SavePending owns the warning until a successful retry.
            retry = 5 * Hz;
        }

        internal void ClearInput()
        {
            holding = Aiming = false;
            TargetId = -1;
        }

        internal void Suspend()
        {
            // Drain the only writer before saving the current clock or quitting.
            if (Spawning) FinishRespawn(true);
            ClearInput();
            MapOpen = false;
            if (unsaved != 0 || SavePending) Checkpoint();
        }

        internal void Draw(float seconds) => art.Draw(Items, World.Walker.Camera.transform.position, seconds);

        // The trial owns the active 60 Hz clock. The counter never advances
        // from a wall-clock timestamp or while a different benchmark runs.
        internal void Advance(int ticks)
        {
            if (ticks <= 0) return;
            if (Spawning) spawnTicks += ticks;
            // A single dirty clock covers both systems, even if expiry and
            // the last batch occur on the same tick. No scene object is needed.
            if (Items.Workshop.Running || Items.Deaths.Count > 0)
                unsaved += ticks;
            bool completed = Items.AdvanceWorkshop(ticks);
            // Give each site its own four active seconds, even when several
            // deadlines coincide. Don't spend them behind a warning or action.
            if (expiries.Count > 0 && !SavePending && Time.time >= noticeUntil && !holding && !Spawning &&
                owner.Notice != InventorySession.Result.SaveFailed &&
                !owner.Build.Radial && (!owner.Open || owner.Notice == InventorySession.Result.None) &&
                (expiryTicks += ticks) >= 4 * Hz)
            {
                expiries.Dequeue();
                expiryTicks = 0;
            }
            if (Items.Deaths.Count > 0)
            {
                // Snapshot the same ordered prefix that AdvanceRecovery removes.
                // Only the still-unclaimed drops belong in the notification.
                var sites = Items.Deaths;
                for (int i = 0; i < sites.Count && sites[i].RemainingTicks <= ticks; i++)
                    expiries.Enqueue((IslandDisplay.ExpiryLabel(sites[i], true), IslandDisplay.ExpiryLabel(sites[i], false)));
                if (Items.AdvanceRecovery(ticks))
                {
                    Aiming = false;
                    Checkpoint();
                    return;
                }
            }
            retry = Math.Max(0, retry - ticks);
            if (completed || (retry == 0 && (SavePending || unsaved >= AutoSave))) Checkpoint();
        }

        internal void Step()
        {
            Advance(1);
            if (!Underwater) air = BreathTicks;
            else if (--air == 0 && !Die()) air = 2 * Hz;
        }

        internal bool Die()
        {
            ClearInput();
            if (Items.Dead) return false;
            if (!Terrain.Drops(out var pack, out var loose, out bool water, Items))
                return Notice("Немає безпечного місця для речей", "No reachable place for the drops");
            var next = Items.Copy();
            if (!next.Die(pack, loose, water, !owner.Build.Enabled))
                return Notice("Заберіть речі з попередніх місць", "Recover older drops first");
            if (!owner.Publish(next)) return false;
            owner.Close(false);
            MapOpen = false;
            air = BreathTicks;
            noticeUntil = 0;
            return true;
        }

        internal bool SetRest(bool bed)
        {
            if (Items.Dead) return false;
            if (!Terrain.TryRest(out var anchor, Items))
                return Notice("Знайдіть вільне місце на сухій землі", "Find clear, dry ground");
            var next = Items.Copy();
            if (bed) next.Bed = anchor;
            else next.Roll = anchor;
            if (!owner.Publish(next)) return false;
            Notice(bed ? "Ліжко встановлено" : "Спальник розкладено", bed ? "Bed placed" : "Sleeping bag set");
            return true;
        }

        internal bool RequestRespawn(int choice)
        {
            if (!Items.Dead || Spawning || choice < 1 || choice > 3) return false;
            RecoveryPoint? rest = choice == 3 ? Items.Bed : choice == 2 ? Items.Roll : null;
            if (choice != 1 && !rest.HasValue)
                return Notice("Місце недоступне. Виберіть інше.", "Spawn unavailable. Choose another.");
            owner.Workshop.PrepareSpawn(rest);
            if (!Terrain.Spawn(rest, out var feet, Items))
            {
                owner.Workshop.Stream(true);
                return Notice("Місце недоступне. Виберіть інше.", "Spawn unavailable. Choose another.");
            }
            destination = feet;
            spawnChoice = choice;
            requestedAt = Time.realtimeSinceStartupAsDouble;
            spawnTicks = 0;
            respawnWrite = owner.WriteRespawn();
            owner.Frames.Respawn(choice, "requested", 0);
            return true;
        }

        // Poll during play. Only suspension/exit and the headless probe wait.
        // Until the atomic replace succeeds, the original dead state remains
        // authoritative. Its timers and notices keep running during the write.
        internal bool FinishRespawn(bool suspend = false)
        {
            if (!Spawning || (!suspend && !respawnWrite.IsCompleted)) return false;
            bool saved = owner.CommitRespawn(respawnWrite, spawnTicks, out double writeMs);
            respawnWrite = null;
            if (saved && (Items.Deaths.Count > 0 || Items.Workshop.Started)) unsaved = spawnTicks;
            if (checkpointDue)
            {
                checkpointDue = false;
                Checkpoint();
            }
            owner.Frames.Respawn(spawnChoice, saved ? "committed" : "failed",
                (Time.realtimeSinceStartupAsDouble - requestedAt) * 1000, writeMs);
            if (!saved) return false;
            World.Walker.Respawn(destination, 245f, -6f);
            owner.Build.Stream(true);
            owner.Workshop.Stream(true);
            OnRespawn?.Invoke();
            if (!suspend) owner.OnClose?.Invoke();
            noticeUntil = 0;
            return true;
        }

        internal bool Target(Camera view, bool take)
        {
            Aiming = Terrain.Aim(view, Items, out int id, out bool loose);
            TargetId = id;
            Loose = loose;
            if (!Aiming || !take) return false;
            var next = Items.Copy();
            int moved = next.Recover(id, loose);
            if (moved == 0)
                return Notice("Немає місця. Речі залишилися тут.", "No room. Items remain here.");
            if (!owner.Publish(next)) return false;
            Aiming = false;
            int left = 0;
            for (int i = 0; i < next.Deaths.Count; i++)
            {
                var record = next.Deaths[i];
                if (record.Id == id) left = loose ? record.HeldCount : record.PackCount;
            }
            if (left > 0) Notice($"Забрано {moved} · Залишилося {left}", $"Recovered {moved} · {left} left here");
            else Notice($"Забрано {moved}", $"Recovered {moved}");
            return true;
        }

        internal bool ModalInput()
        {
            if (Items.Dead)
            {
                if (Input.GetKeyDown(KeyCode.Escape)) return false; // normal pause
                if (Spawning) FinishRespawn();
                else if (Input.GetKeyDown(KeyCode.Alpha1)) RequestRespawn(1);
                else if (Input.GetKeyDown(KeyCode.Alpha2)) RequestRespawn(2);
                else if (Input.GetKeyDown(KeyCode.Alpha3)) RequestRespawn(3);
            }
            else if (Input.GetKeyDown(KeyCode.G) || Input.GetKeyDown(KeyCode.Escape))
            {
                MapOpen = false;
                owner.OnClose?.Invoke();
            }
            return true;
        }

        internal bool InputFrame(Camera view)
        {
            if (Input.GetKeyDown(KeyCode.G))
            {
                ClearInput();
                owner.Close(false);
                MapOpen = true;
                return true;
            }
            if (owner.Build.Enabled || Input.GetKeyDown(KeyCode.B) || Input.GetKeyDown(KeyCode.V))
            {
                ClearInput();
                return false;
            }
            if (Input.GetKeyDown(KeyCode.J))
            {
                ClearInput();
                SetRest(Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift));
                return true;
            }
            if (!Input.GetKey(KeyCode.K)) holding = false;
            else if (Input.GetKeyDown(KeyCode.K))
            {
                holding = true;
                started = Time.time;
            }
            if (DeathHold >= 1f)
            {
                Die();
                return true;
            }
            bool take = Input.GetKeyDown(KeyCode.E);
            bool collected = Target(view, take);
            return collected || (take && Aiming);
        }

        public void Dispose()
        {
            Suspend();
            art.Dispose();
        }
    }
}
