using System;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;
using static Skifia.Prototypes.InventoryState;

namespace Skifia.Prototypes
{
    // Never display exception text. It can contain the local account and save path.
    // Build both outcomes once, since a failed checkpoint can stay on screen.
    internal sealed class SaveProblem
    {
        internal static readonly SaveProblem Access = new SaveProblem("Перевірте права на запис.", "Check write access.");
        internal static readonly SaveProblem Full = new SaveProblem("Звільніть місце на диску.", "Free up disk space.");
        internal static readonly SaveProblem Invalid = new SaveProblem("Дані не пройшли перевірку.", "Save data failed validation.");
        internal static readonly SaveProblem Other = new SaveProblem("Перевірте доступ до диска.", "Check the disk and permissions.");
        internal static readonly SaveProblem[] All = { Access, Full, Invalid, Other };
        readonly string retryUk, retryEn, cancelledUk, cancelledEn;

        SaveProblem(string uk, string en)
        {
            retryUk = "Не вдалося зберегти. " + uk + " Повторимо спробу.";
            retryEn = "Save failed. " + en + " Autosave will retry.";
            cancelledUk = "Не вдалося зберегти. " + uk + " Зміну скасовано.";
            cancelledEn = "Save failed. " + en + " Change cancelled.";
        }

        internal string Retrying(bool ukrainian) => ukrainian ? retryUk : retryEn;
        internal string Cancelled(bool ukrainian) => ukrainian ? cancelledUk : cancelledEn;

        internal static SaveProblem From(Exception ex)
        {
            if (ex is UnauthorizedAccessException || ex is System.Security.SecurityException) return Access;
            if (ex is InvalidDataException) return Invalid;
            // Only use unambiguous HRESULTs. A bare IOException on Mono does
            // not tell us whether the disk is full, locked or unavailable.
            if (ex is IOException)
            {
                switch (unchecked((uint)ex.HResult))
                {
                    case 0x80070005: return Access; // ERROR_ACCESS_DENIED
                    case 0x80070027:                // ERROR_HANDLE_DISK_FULL
                    case 0x80070070: return Full;   // ERROR_DISK_FULL
                }
            }
            return Other;
        }
    }

    // Consult the live device at handoff. The OS can release the lock on focus loss.
    internal abstract class PlayCursor
    {
        sealed class Device : PlayCursor
        {
            protected override CursorLockMode State { get => Cursor.lockState; set => Cursor.lockState = value; }
            protected override bool Visible { get => Cursor.visible; set => Cursor.visible = value; }
        }

        static readonly PlayCursor native = new Device();
        internal static PlayCursor Live => Application.isBatchMode ? null : native;
        protected abstract CursorLockMode State { get; set; }
        protected abstract bool Visible { get; set; }

        internal void Set(bool capture, InteractionFrames frames = null)
        {
            double start = frames?.Stamp() ?? 0;
            var target = capture ? CursorLockMode.Locked : CursorLockMode.None;
            if (State != target)
            {
                double write = frames?.Stamp() ?? 0;
                State = target;
                frames?.EndLock(write);
            }
            // Locked already hides the pointer. Check visibility only after unlocking.
            if (!capture && !Visible)
            {
                double write = frames?.Stamp() ?? 0;
                Visible = true;
                frames?.EndVisibility(write);
            }
            frames?.EndCursor(start);
        }
    }

    // One free-play session. The beach, UI and next launch all see the same
    // snapshot. Never remove a prop before its pickup has reached disk.
    public sealed class InventorySession
    {
        public enum Result { None, Moved, Split, Sorted, Blocked, PackFull, SaveFailed, LoadFailed }
        public InventoryState Items { get; private set; }
        public BuildSession Build { get; }
        internal RecoverySession Recovery { get; }
        internal WorkshopSession Workshop { get; }
        internal readonly InteractionFrames Frames = new InteractionFrames();
        internal PlayCursor Pointer = PlayCursor.Live;
        public bool Open { get; private set; }
        public bool ChestOpen { get; private set; }
        public int Target { get; private set; } = -1;
        public int Highlight { get; private set; } = -1;
        public int Amount { get; set; }
        public int Moved { get; private set; }
        public int Remaining { get; private set; }
        public ItemId LastItem { get; private set; }
        public Result Notice => locked || Time.unscaledTime < expires ? result : Result.None;
        internal SaveProblem LastSaveProblem { get; private set; } = SaveProblem.Other;
        public bool Inspecting => pressed >= 0 && Time.unscaledTime - since >= .36f;
        public int WheelFrames { get; private set; }
        public int WheelSaved { get; private set; }
        public int WheelEvents { get; private set; }
        int wheelLogLines;
        public Action OnClose;
        readonly BeachSupplies supplies;
        readonly string file;
        readonly bool locked;
        int pressed = -1;
        bool active = true;
        float since, expires;
        Result result;

        public InventorySession(Transform parent, IslandWorld world, string file)
        {
            this.file = file;
            try { Items = LoadTrial(file); }
            catch (Exception ex) when (StorageError(ex))
            {
                Debug.LogWarning("Inventory load failed: " + ex.GetType().Name);
                Items = new InventoryState();
                locked = true;
                result = Result.LoadFailed;
            }
            supplies = new BeachSupplies(parent, world);
            supplies.Refresh(Items, false);
            Build = new BuildSession(this, parent, world);
            if (!locked && Path.GetExtension(file) == ".v3")
            {
                Recovery = new RecoverySession(this, parent, world);
                Workshop = new WorkshopSession(this, parent, world);
            }
        }

        static bool StorageError(Exception ex) => ex is IOException || ex is InvalidDataException ||
            ex is UnauthorizedAccessException || ex is NotSupportedException || ex is System.Security.SecurityException;

        public void SetActive(bool value)
        {
            if (active == value) return;
            if (!value)
            {
                Recovery?.Suspend();
                Close(false);
            }
            supplies.SetActive(value);
            Build.Stream(value);
            Workshop?.Stream(value);
            active = value;
        }

        public void Close(bool capture = true)
        {
            Workshop?.ClearInput();
            pressed = Target = Highlight = -1;
            if (!Open) { Build.Cancel(); return; }
            // Show already stowed the tool. A home chest or backpack did not
            // move the beach lid and closing a panel never changes supplies.
            bool beach = ChestOpen && !Items.HomeActive;
            Open = ChestOpen = false;
            Items.UseHome(false);
            if (beach) supplies.SetLid(false);
            if (capture) OnClose?.Invoke();
            Frames.Panel(false);
        }

        internal void OpenHome()
        {
            Items.UseHome(true);
            Show(true);
        }

        void Show(bool chest)
        {
            Workshop?.ClearInput();
            Recovery?.ClearInput();
            Build.Cancel();
            Open = true;
            ChestOpen = chest;
            pressed = Target = -1;
            Highlight = -1;
            expires = 0;
            if (chest && !Items.HomeActive) supplies.SetLid(true);
            Pointer?.Set(false, Frames);
            Frames.Panel(true);
        }

        public void HighlightSlot(int slot)
        {
            Highlight = Items.Count(slot) > 0 ? slot : -1;
            Amount = Math.Max(1, Items.Count(slot) / 2);
        }

        void Notify(Result value)
        {
            result = value;
            expires = Time.unscaledTime + 2.8f;
        }

        internal bool Publish(InventoryState next)
        {
            if (TryPublish(next, out var problem)) return true;
            return CancelChange(problem);
        }

        // Automatic checkpoints have their own persistent warning. Only a
        // rejected player action should show the short cancellation message.
        internal bool TryPublish(InventoryState next, out SaveProblem problem)
        {
            problem = null;
            if (locked || Recovery?.Spawning == true) return false;
            double saveStart = Frames.Stamp();
            try { next.Save(file); }
            catch (Exception ex) when (StorageError(ex))
            {
                problem = SaveFailed(ex);
                return false;
            }
            finally { Frames.EndSave(saveStart); }
            Commit(next);
            return true;
        }

        static SaveProblem SaveFailed(Exception ex)
        {
            Debug.LogWarning("Inventory save failed: " + ex.GetType().Name);
            return SaveProblem.From(ex);
        }

        bool CancelChange(SaveProblem problem)
        {
            if (problem == null) return false; // locked or a respawn already owns the writer
            LastSaveProblem = problem;
            Notify(Result.SaveFailed);
            return false;
        }

        void Commit(InventoryState next)
        {
            Items = next;
            if (result == Result.SaveFailed) expires = 0;
            Recovery?.Saved();
            supplies.Refresh(Items, ChestOpen && !Items.HomeActive);
        }

        // The worker owns a detached snapshot. Only the main thread touches the
        // live clock, the player, scene objects or Unity's diagnostic APIs.
        internal Task<(InventoryState state, double writeMs)> WriteRespawn()
        {
            var next = Items.Copy();
            if (locked || !next.Respawn()) throw new InvalidOperationException("Invalid respawn");
            string path = file;
            return Task.Run(() =>
            {
                var timer = System.Diagnostics.Stopwatch.StartNew();
                next.Save(path);
                return (next, timer.Elapsed.TotalMilliseconds);
            });
        }

        internal bool CommitRespawn(Task<(InventoryState state, double writeMs)> write, int elapsed, out double writeMs)
        {
            InventoryState next;
            writeMs = 0;
            try { (next, writeMs) = write.GetAwaiter().GetResult(); }
            catch (Exception ex) when (StorageError(ex)) { return CancelChange(SaveFailed(ex)); }
            next.AdvanceRecovery(elapsed);
            next.AdvanceWorkshop(elapsed);
            Commit(next);
            return true;
        }

        public void SortCarried()
        {
            var next = Items.Copy();
            next.Sort();
            if (!Publish(next)) return;
            HighlightSlot(-1);
            Notify(Result.Sorted);
        }

        public void Transfer(int source, int destination = -1, int split = 0)
        {
            if (locked || Items.Count(source) == 0) return;
            bool Visible(int slot) => slot < Chest || (ChestOpen && slot < Ground);
            if (source >= Ground ? Open || source != Target : !Open || !Visible(source)) return;
            if (destination >= 0 && !Visible(destination)) return;
            var next = Items.Copy();
            var id = Items.Item(source);
            int n = split > 0 ? next.Split(source, split) :
                destination >= 0 ? next.Move(source, destination, Items.Count(source)) : next.Quick(source, ChestOpen);
            if (n == 0)
            {
                Notify(source == Bag - 1 && HasContents() ? Result.PackFull : Result.Blocked);
                return;
            }
            if (!Publish(next)) return;
            LastItem = id;
            Moved = n;
            Remaining = Items.Item(source) == id ? Items.Count(source) : 0;
            HighlightSlot(Remaining > 0 ? source : destination);
            Notify(split > 0 ? Result.Split : Result.Moved);
        }

        bool HasContents()
        {
            for (int i = Bag; i < Chest; i++) if (Items.Count(i) > 0) return true;
            return false;
        }

        // IMGUI is an independent witness. Applying both deltas would turn
        // some physical wheel steps into two belt changes.
        public void ObserveScroll(float delta)
        {
            if (delta == 0) return;
            WheelEvents++;
            if (wheelLogLines++ < 128)
                Debug.Log($"UNITY_B_WHEEL gui frame={Time.frameCount} dy={delta} open={Open} cursor={Cursor.lockState}");
        }

        void ReadBelt(float vertical, int shortcut, bool diagnose)
        {
            if (Open || !active) return;
            int before = Items.Selected;
            int index = Items.BeltTarget(vertical, shortcut);
            if (before != index)
            {
                var next = Items.Copy();
                next.Selected = index;
                Publish(next);
            }
            if (!diagnose || vertical == 0) return;
            WheelFrames++;
            if (shortcut < 0 && before != Items.Selected) WheelSaved++;
            if (wheelLogLines++ < 128)
                Debug.Log($"UNITY_B_WHEEL update frame={Time.frameCount} dy={vertical} key={shortcut + 1} " +
                    $"from={before + 1} target={index + 1} saved={Items.Selected + 1}");
        }

        void Aim(Camera view, bool down, bool up)
        {
            Target = supplies.Focus(view);
            if (Target != pressed) pressed = -1;
            if (down) { pressed = Target; since = Time.unscaledTime; }
            if (!up) return;
            if (pressed >= 0 && !Inspecting)
            {
                if (pressed == Chest) Show(true);
                else Transfer(pressed);
            }
            pressed = -1;
        }

        // Return true on both opening and closing frames, so an input edge
        // cannot also affect the camera, start a timed run or open Pause.
        public bool InputFrame(Camera view, bool diagnose)
        {
            Workshop?.Stream(true);
            Workshop?.BeginFrame();
            if (Recovery != null && (Items.Dead || Recovery.MapOpen))
                return Recovery.ModalInput();
            if (Open)
            {
                if (Input.GetKeyDown(KeyCode.Tab) || Input.GetKeyDown(KeyCode.Escape) ||
                    (ChestOpen && Input.GetKeyDown(KeyCode.E))) Close();
                return true;
            }
            if (Build.Radial) return Build.InputFrame(view, diagnose);
            if (Cursor.lockState != CursorLockMode.Locked)
            {
                Recovery?.ClearInput();
                pressed = Target = -1;
                Build.ClearAim();
                return false;
            }
            if (Input.GetKeyDown(KeyCode.Tab))
            {
                Show(false);
                return true;
            }
            Build.Stream(true);
            if (Recovery != null)
            {
                bool consumed = Recovery.InputFrame(view);
                if (consumed || Recovery.Aiming)
                {
                    pressed = Target = -1;
                    Build.ClearAim();
                    if (consumed) return true;
                }
            }
            if (Build.InputFrame(view, diagnose)) { pressed = Target = -1; return true; }
            if (Build.Enabled || Build.OnDoor || Build.OnChest || Recovery?.Aiming == true) pressed = Target = -1;
            else if (Workshop != null && Workshop.Aim(view, Input.GetKeyDown(KeyCode.E),
                     Input.GetKey(KeyCode.E), Input.GetKeyUp(KeyCode.E))) pressed = Target = -1;
            else Aim(view, Input.GetKeyDown(KeyCode.E), Input.GetKeyUp(KeyCode.E));
            if (Open) return true;
            int shortcut = -1;
            if (!Input.GetKey(KeyCode.LeftAlt))
                for (int i = 0; i < Gear - Belt; i++)
                    if (Input.GetKeyDown((KeyCode)((int)KeyCode.Alpha1 + i))) shortcut = i;
            ReadBelt(Input.mouseScrollDelta.y, shortcut, diagnose);
            return false;
        }

        // Exercise real camera targeting, collider occlusion, one-way pickup,
        // chest interaction and persisted transfers in the exported player.
        public static void Probe(Transform parent, IslandWorld world)
        {
            string sandbox = Environment.GetEnvironmentVariable("SKIFIA_BATCH_TRIAL");
            bool relaunch = !string.IsNullOrEmpty(sandbox);
            if (relaunch && Application.platform == RuntimePlatform.OSXPlayer) DiagnosticKeys.CheckPlayer();
            string folder = relaunch ? sandbox : Path.Combine(Path.GetTempPath(), "skifia-b-" + Guid.NewGuid().ToString("N"));
            if (relaunch && File.Exists(Path.Combine(folder, "inventory-probe.bin")))
            {
                var resumed = Load(Path.Combine(folder, "inventory-probe.bin"));
                var beach = new InventorySession(parent, world, Path.Combine(folder, "session.v2"));
                IslandDisplay.CheckInventoryDisplay(beach);
                if (!resumed.HasPack || resumed.Count(Chest - 1) != 10 || resumed.Count(Chest) != 3 ||
                    resumed.Selected != 5 || beach.locked || beach.Items.Count(Bag) != 5 ||
                    beach.Items.Selected != 1 || beach.Items.Count(Ground) != 0)
                    throw new InvalidDataException("Player restart lost inventory");
                Debug.Log("UNITY_INVENTORY_RESTART_OK scrap=10 chest=3");
                ConstructionCheck.Run(beach, true);
                RecoveryCheck.Run(parent, world, beach, folder, true);
                WorkshopCheck.Run(parent, world, folder, true);
                return;
            }
            if (relaunch && Directory.Exists(folder)) throw new IOException("Expected a fresh test directory");
            Directory.CreateDirectory(folder);
            try
            {
                if (!SelfTest(folder)) throw new InvalidDataException("Partial transfer failed");
                string path = Path.Combine(folder, "session.v2");
                var session = new InventorySession(parent, world, path);
                IslandDisplay.CheckInventoryDisplay(session);
                var view = world.Walker.Camera;
                Physics.SyncTransforms();
                view.transform.rotation = Quaternion.LookRotation(Vector3.up, Vector3.forward);
                if (session.supplies.Focus(view) != -1) throw new InvalidOperationException("Picked a prop facing away");
                foreach (int slot in new[] { Ground, Ground + 1, Ground + 2, Chest })
                {
                    var point = session.supplies.Target(slot);
                    var eye = view.transform;
                    eye.LookAt(point);
                    session.Aim(view, true, false);
                    if (session.Target != slot)
                    {
                        var first = Physics.Raycast(eye.position, eye.forward, out var hit, 6f,
                            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide) ? hit.collider.name : "none";
                        throw new InvalidOperationException($"Missed prop {slot}, got {session.Target}, eye={eye.position} target={point} first={first}");
                    }
                    session.since -= 1;
                    session.Aim(view, false, true);
                    if (session.Open || (slot != Chest && session.Items.Count(slot) == 0))
                        throw new InvalidOperationException("Inspection changed state");
                    session.Aim(view, true, true);
                    if (slot != Chest && (session.Items.Count(slot) != 0 || session.supplies.Focus(view) == slot))
                        throw new InvalidOperationException("Pickup remained on beach");
                }
                if (!session.ChestOpen) throw new InvalidOperationException("Chest did not open");
                session.Transfer(Chest + 7, Bag - 1);
                session.Transfer(Chest, Bag);
                session.Transfer(Bag - 1);
                session.ReadBelt(3, -1, true);
                if (session.WheelFrames != 0 || session.Items.Selected != 0)
                    throw new InvalidOperationException("Wheel leaked through chest");
                session.Close();
                session.ObserveScroll(-3);
                if (session.Items.Selected != 0) throw new InvalidOperationException("GUI double applied wheel");
                session.ReadBelt(3, -1, true);
                if (Load(path).Selected != 5) throw new InvalidDataException("Previous slot did not wrap");
                session.ReadBelt(-40, -1, true);
                if (Load(path).Selected != 0) throw new InvalidDataException("Next slot did not wrap");
                session.ReadBelt(1, 1, true);
                if (session.WheelEvents != 1 || session.WheelFrames != 3 || session.WheelSaved != 2)
                    throw new InvalidOperationException("Wheel counters or shortcut priority");
                Debug.Log("UNITY_BELT_OK wrap=2 chest=blocked shortcut=1");
                var loaded = Load(path);
                if (!loaded.HasPack || loaded.Count(Bag) != 5 || loaded.Selected != 1 ||
                    loaded.Count(Main) != 18 || loaded.Count(Main + 1) != 12 || loaded.Count(Main + 2) != 6)
                    throw new InvalidDataException("Inventory reload failed");
                Debug.Log("UNITY_INVENTORY_OK targets=4 partial=2 remainder=3 restored=1");
                ConstructionCheck.Run(session, false);
                RecoveryCheck.Run(parent, world, session, folder, false);
                WorkshopCheck.Run(parent, world, folder, false);
            }
            finally { if (!relaunch) Directory.Delete(folder, true); }
        }
    }
}
