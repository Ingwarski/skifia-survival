using System;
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

        internal string Message(bool ukrainian) => Time.time < noticeUntil ? (ukrainian ? uk : en) : null;
        bool Notice(string ukrainian, string english)
        {
            uk = ukrainian;
            en = english;
            noticeUntil = Time.time + 2.5f;
            return false;
        }

        internal bool SavePending { get; private set; }

        internal void Saved()
        {
            unsaved = retry = 0;
            SavePending = false;
        }

        void Checkpoint()
        {
            if (Save(Items)) return;
            SavePending = true;
            retry = 5 * Hz;
        }

        bool Save(InventoryState next)
        {
            if (owner.Publish(next)) return true;
            return Notice("Не вдалося зберегти. Перевірте вільне місце.", "Save failed. Check free disk space.");
        }

        internal void ClearInput()
        {
            holding = Aiming = false;
            TargetId = -1;
        }

        internal void Suspend()
        {
            ClearInput();
            MapOpen = false;
            if (unsaved != 0) Checkpoint();
        }

        internal void Draw(float seconds) => art.Draw(Items, World.Walker.Camera.transform.position, seconds);

        // The trial owns the active 60 Hz clock. The counter never advances
        // from a wall-clock timestamp or while a different benchmark runs.
        internal void Advance(int ticks)
        {
            if (ticks <= 0) return;
            if (Items.Deaths.Count > 0)
            {
                unsaved += ticks;
                if (Items.AdvanceRecovery(ticks))
                {
                    Aiming = false;
                    Notice("Час на повернення речей минув", "A recovery deadline expired");
                    Checkpoint();
                    return;
                }
            }
            retry = Math.Max(0, retry - ticks);
            if (retry == 0 && (SavePending || unsaved >= AutoSave)) Checkpoint();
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
            if (!Save(next)) return false;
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
            if (!Save(next)) return false;
            Notice(bed ? "Ліжко встановлено" : "Спальник розкладено", bed ? "Bed placed" : "Sleeping bag set");
            return true;
        }

        internal bool Respawn(int choice)
        {
            if (!Items.Dead || choice < 1 || choice > 3) return false;
            RecoveryPoint? rest = choice == 3 ? Items.Bed : choice == 2 ? Items.Roll : null;
            if ((choice != 1 && !rest.HasValue) || !Terrain.Spawn(rest, out var feet, Items))
                return Notice("Місце недоступне. Виберіть інше.", "Spawn unavailable. Choose another.");
            var next = Items.Copy();
            if (!next.Respawn() || !Save(next)) return false;
            World.Walker.Respawn(feet, 245f, -6f);
            owner.Build.Stream(true);
            OnRespawn?.Invoke();
            owner.OnClose?.Invoke();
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
            if (!Save(next)) return false;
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
                if (Input.GetKeyDown(KeyCode.Alpha1)) Respawn(1);
                else if (Input.GetKeyDown(KeyCode.Alpha2)) Respawn(2);
                else if (Input.GetKeyDown(KeyCode.Alpha3)) Respawn(3);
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
