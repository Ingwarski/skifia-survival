using System;
using System.IO;
using UnityEngine;
using static Skifia.Prototypes.InventoryState;

namespace Skifia.Prototypes
{
    // One free-play session. The beach, UI and next launch all see the same
    // snapshot. Never remove a prop before its pickup has reached disk.
    public sealed class InventorySession
    {
        public enum Result { None, Moved, Split, Sorted, Blocked, PackFull, SaveFailed, LoadFailed }
        public InventoryState Items { get; private set; }
        public bool Open { get; private set; }
        public bool ChestOpen { get; private set; }
        public int Target { get; private set; } = -1;
        public int Highlight { get; private set; } = -1;
        public int Amount { get; set; }
        public int Moved { get; private set; }
        public int Remaining { get; private set; }
        public ItemId LastItem { get; private set; }
        public Result Notice => locked || Time.unscaledTime < expires ? result : Result.None;
        public bool Inspecting => pressed >= 0 && Time.unscaledTime - since >= .36f;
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
            try { Items = Load(file); }
            catch (Exception ex) when (StorageError(ex))
            {
                Debug.LogWarning("Inventory load failed: " + ex.GetType().Name);
                Items = new InventoryState();
                locked = true;
                result = Result.LoadFailed;
            }
            supplies = new BeachSupplies(parent, world);
            supplies.Refresh(Items, false);
        }

        static bool StorageError(Exception ex) => ex is IOException || ex is InvalidDataException ||
            ex is UnauthorizedAccessException || ex is NotSupportedException || ex is System.Security.SecurityException;

        public void SetActive(bool value)
        {
            if (active == value) return;
            if (!value) Close(false);
            supplies.SetActive(value);
            active = value;
        }

        public void Close(bool capture = true)
        {
            pressed = Target = Highlight = -1;
            if (!Open) return;
            Open = ChestOpen = false;
            supplies.Refresh(Items, false);
            if (capture) OnClose?.Invoke();
        }

        void Show(bool chest)
        {
            Open = true;
            ChestOpen = chest;
            pressed = Target = -1;
            Highlight = -1;
            expires = 0;
            supplies.Refresh(Items, chest);
            if (Application.isBatchMode) return;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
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

        bool Publish(InventoryState next)
        {
            if (locked) return false;
            try { next.Save(file); }
            catch (Exception ex) when (StorageError(ex))
            {
                Debug.LogWarning("Inventory save failed: " + ex.GetType().Name);
                Notify(Result.SaveFailed);
                return false;
            }
            Items = next;
            supplies.Refresh(Items, ChestOpen);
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

        void Select(int index)
        {
            if (Items.Selected == index) return;
            var next = Items.Copy();
            next.Selected = index;
            Publish(next);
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
        public bool InputFrame(Camera view)
        {
            if (Open)
            {
                if (Input.GetKeyDown(KeyCode.Tab) || Input.GetKeyDown(KeyCode.Escape) ||
                    (ChestOpen && Input.GetKeyDown(KeyCode.E))) Close();
                return true;
            }
            if (Cursor.lockState != CursorLockMode.Locked) { pressed = Target = -1; return false; }
            if (Input.GetKeyDown(KeyCode.Tab)) { Show(false); return true; }
            Aim(view, Input.GetKeyDown(KeyCode.E), Input.GetKeyUp(KeyCode.E));
            if (Open) return true;
            float wheel = Input.mouseScrollDelta.y;
            int index = (Items.Selected + (wheel > 0 ? 5 : wheel < 0 ? 1 : 0)) % 6;
            if (!Input.GetKey(KeyCode.LeftAlt))
                for (int i = 0; i < 6; i++)
                    if (Input.GetKeyDown((KeyCode)((int)KeyCode.Alpha1 + i))) index = i;
            Select(index);
            return false;
        }

        // Exercise real camera targeting, collider occlusion, one-way pickup,
        // chest interaction and persisted transfers in the exported player.
        public static void Probe(Transform parent, IslandWorld world)
        {
            string sandbox = Environment.GetEnvironmentVariable("SKIFIA_BATCH_TRIAL");
            bool relaunch = !string.IsNullOrEmpty(sandbox);
            string folder = relaunch ? sandbox : Path.Combine(Path.GetTempPath(), "skifia-b-" + Guid.NewGuid().ToString("N"));
            if (relaunch && File.Exists(Path.Combine(folder, "inventory-probe.bin")))
            {
                var resumed = Load(Path.Combine(folder, "inventory-probe.bin"));
                var beach = new InventorySession(parent, world, Path.Combine(folder, "session.v1"));
                if (!resumed.HasPack || resumed.Count(Chest - 1) != 10 || resumed.Count(Chest) != 3 ||
                    resumed.Selected != 5 || beach.locked || beach.Items.Count(Bag) != 5 ||
                    beach.Items.Selected != 1 || beach.Items.Count(Ground) != 0)
                    throw new InvalidDataException("Player restart lost inventory");
                Debug.Log("UNITY_INVENTORY_RESTART_OK scrap=10 chest=3");
                return;
            }
            if (relaunch && Directory.Exists(folder)) throw new IOException("Expected a fresh test directory");
            Directory.CreateDirectory(folder);
            try
            {
                if (!SelfTest(folder)) throw new InvalidDataException("Partial transfer failed");
                string path = Path.Combine(folder, "session.v1");
                var session = new InventorySession(parent, world, path);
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
                session.Close();
                session.Select(1);
                var loaded = Load(path);
                if (!loaded.HasPack || loaded.Count(Bag) != 5 || loaded.Selected != 1 ||
                    loaded.Count(Main) != 18 || loaded.Count(Main + 1) != 12 || loaded.Count(Main + 2) != 6)
                    throw new InvalidDataException("Inventory reload failed");
                Debug.Log("UNITY_INVENTORY_OK targets=4 partial=2 remainder=3 restored=1");
            }
            finally { if (!relaunch) Directory.Delete(folder, true); }
        }
    }
}
