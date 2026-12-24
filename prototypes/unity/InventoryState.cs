using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;

namespace Skifia.Prototypes
{
    // Stable identifiers in the seed 1701 inventory snapshot.
    public enum ItemId
    {
        Empty = 0, StoneTool = 1, Torch = 2, Wood = 3, Stone = 4, Cloth = 5, Scrap = 6,
        Cap = 7, Mask = 8, Jacket = 9, Gloves = 10, Trousers = 11, Boots = 12, Pack = 13
    }

    public sealed class InventoryState
    {
        public const int Main = 0, Belt = 24, Gear = 30, Bag = 37, Chest = 49, Ground = 61, End = 64;
        const int PackSlot = Bag - 1;
        readonly (ItemId id, int count)[] slots = new (ItemId, int)[End];
        int selected;

        public InventoryState()
        {
            slots[Belt] = (ItemId.StoneTool, 1);
            slots[Belt + 1] = (ItemId.Torch, 1);
            slots[Chest] = (ItemId.Scrap, 5);
            for (int i = 0; i < Bag - Gear; i++) slots[Chest + 1 + i] = (Wearable(i), 1);
            slots[Chest + 8] = (ItemId.Scrap, 8);
            slots[Chest + 9] = (ItemId.Wood, 9);
            slots[Chest + 10] = (ItemId.Stone, 10);
            slots[Chest + 11] = (ItemId.Cloth, 5);
            slots[Ground] = (ItemId.Wood, 18);
            slots[Ground + 1] = (ItemId.Stone, 12);
            slots[Ground + 2] = (ItemId.Cloth, 6);
        }

        public InventoryState Copy()
        {
            var copy = new InventoryState { Selected = Selected };
            slots.CopyTo(copy.slots, 0);
            return copy;
        }

        public int Selected
        {
            get => selected;
            set
            {
                if (value < 0 || value >= Gear - Belt) throw new ArgumentOutOfRangeException(nameof(value));
                selected = value;
            }
        }

        public bool HasPack => slots[PackSlot].id == ItemId.Pack;

        // Unity supplies one aggregate delta per Update. Its units depend on the
        // device. A number key in that frame always takes precedence.
        public int BeltTarget(float vertical, int shortcut = -1)
        {
            const int size = Gear - Belt;
            if (shortcut >= 0 && shortcut < size) return shortcut;
            if (vertical == 0 || float.IsNaN(vertical) || float.IsInfinity(vertical)) return Selected;
            return (Selected + (vertical > 0 ? size - 1 : 1)) % size;
        }

        public bool Available(int slot) => slot >= Main && slot < End && (slot < Bag || slot >= Chest || HasPack);
        public ItemId Item(int slot) => Available(slot) ? slots[slot].id : ItemId.Empty;
        public int Count(int slot) => Available(slot) ? slots[slot].count : 0;

        public static int Limit(ItemId id)
        {
            switch (id)
            {
                case ItemId.Wood:
                case ItemId.Stone: return 20;
                case ItemId.Cloth:
                case ItemId.Scrap: return 10;
                default: return id > ItemId.Empty && id <= ItemId.Pack ? 1 : 0;
            }
        }

        static ItemId Wearable(int index) => (ItemId)((int)ItemId.Cap + index);
        static bool Fits(int slot, ItemId id) => slot < Ground &&
            (slot < Gear || slot >= Bag || id == Wearable(slot - Gear));

        bool CanRemove(int from, int to)
        {
            if (from != PackSlot) return true;
            if (to >= Bag && to < Chest) return false; // No backpack inside itself.
            for (int i = Bag; i < Chest; i++)
                if (slots[i].count != 0) return false;
            return true;
        }

        public int Move(int from, int to, int count)
        {
            if (!Available(from) || !Available(to) || from == to || count <= 0) return 0;
            var source = slots[from];
            var target = slots[to];
            if (source.count == 0 || !Fits(to, source.id) || !CanRemove(from, to)) return 0;
            if (target.count != 0 && target.id != source.id)
            {
                if (count < source.count || !Fits(from, target.id) || !CanRemove(to, from)) return 0;
                slots[from] = target;
                slots[to] = source;
                return source.count;
            }

            int moved = Math.Min(Math.Min(count, source.count), Limit(source.id) - target.count);
            slots[to] = (source.id, target.count + moved);
            slots[from] = moved == source.count ? default : (source.id, source.count - moved);
            return moved;
        }

        // A carried destination spans the main inventory and the equipped bag, skipping the belt and gear.
        IEnumerable<int> Destinations(int section, bool includeBag = false)
        {
            int end = section == Main ? Belt : section == Belt ? Gear : section == Bag ? Chest : Ground;
            for (int i = section; i < end; i++) yield return i;
            if (includeBag && HasPack)
                for (int i = Bag; i < Chest; i++) yield return i;
        }

        public int Quick(int slot, bool chestOpen)
        {
            ItemId id = Item(slot);
            if (id == ItemId.Empty) return 0;
            int destination;
            if (slot >= Chest) destination = Main;
            else if (chestOpen) destination = Chest;
            else if (slot >= Belt && slot < Bag) destination = Main;
            else if (id >= ItemId.Cap) return Move(slot, Gear + (int)id - (int)ItemId.Cap, 1);
            else destination = Belt;

            int moved = 0;
            // Fill matching stacks in both sections before consuming an empty slot.
            for (int pass = 0; pass < 2; pass++)
                foreach (int to in Destinations(destination, destination == Main))
                {
                    if (Item(to) != (pass == 0 ? id : ItemId.Empty)) continue;
                    moved += Move(slot, to, Count(slot));
                    if (Count(slot) == 0) return moved;
                }
            return moved;
        }

        public int Split(int slot, int count)
        {
            if (slot >= Ground || count <= 0 || count >= Count(slot)) return 0;
            bool belt = slot >= Belt && slot < Gear;
            int section = slot >= Chest ? Chest : slot >= Bag ? Bag : Main;
            foreach (int to in Destinations(section, belt))
                if (Count(to) == 0) return Move(slot, to, count);
            return 0;
        }

        public void Sort()
        {
            var totals = new int[(int)ItemId.Pack + 1];
            foreach (int i in Destinations(Main, true)) totals[(int)slots[i].id] += slots[i].count;
            int id = 1;
            foreach (int i in Destinations(Main, true))
            {
                while (id < totals.Length && totals[id] == 0) id++;
                if (id == totals.Length) { slots[i] = default; continue; }
                int count = Math.Min(totals[id], Limit((ItemId)id));
                slots[i] = ((ItemId)id, count);
                totals[id] -= count;
            }
        }

        // The only operation in this prototype is redistribution, including one-way pickups.
        // Reject even a checksummed snapshot with missing, duplicated or misplaced items.
        void Validate()
        {
            var initial = new InventoryState();
            var delta = new int[(int)ItemId.Pack + 1];
            for (int i = 0; i < End; i++)
            {
                var (id, count) = slots[i];
                if (id < ItemId.Empty || id > ItemId.Pack || count < 0 || count > Limit(id) ||
                    (count == 0) != (id == ItemId.Empty))
                    throw new InvalidDataException($"Invalid stack at slot {i}");
                if (count != 0 && (!Available(i) || (i < Ground ? !Fits(i, id) :
                    id != initial.Item(i) || count > initial.Count(i))))
                    throw new InvalidDataException($"Misplaced item at slot {i}");
                delta[(int)id] += count;
                delta[(int)initial.Item(i)] -= initial.Count(i);
            }
            foreach (int difference in delta)
                if (difference != 0) throw new InvalidDataException("Inventory totals changed");
        }

        // SKIB, schema byte, little-endian seed, selected belt index, then (id, count) per slot.
        const int Seed = 1701, Payload = 8 + 2 * End, Digest = 32;
        static readonly byte[] Header = { (byte)'S', (byte)'K', (byte)'I', (byte)'B', 1, Seed & 255, Seed >> 8 };

        public static InventoryState Load(string path)
        {
            byte[] bytes;
            try
            {
                using var file = File.OpenRead(path);
                using var reader = new BinaryReader(file);
                bytes = reader.ReadBytes(Payload + Digest + 1);
            }
            catch (FileNotFoundException) { return new InventoryState(); }
            catch (DirectoryNotFoundException) { return new InventoryState(); }

            if (bytes.Length != Payload + Digest) throw new InvalidDataException("Wrong snapshot size");
            for (int i = 0; i < Header.Length; i++)
                if (bytes[i] != Header[i]) throw new InvalidDataException("Wrong inventory format, version or seed");
            using var sha = SHA256.Create();
            var hash = sha.ComputeHash(bytes, 0, Payload);
            for (int i = 0; i < Digest; i++)
                if (bytes[Payload + i] != hash[i]) throw new InvalidDataException("Inventory checksum mismatch");
            if (bytes[7] >= Gear - Belt) throw new InvalidDataException("Invalid belt selection");
            var state = new InventoryState { Selected = bytes[7] };
            for (int i = 0; i < End; i++) state.slots[i] = ((ItemId)bytes[8 + 2 * i], bytes[9 + 2 * i]);
            state.Validate();
            return state;
        }

        public void Save(string path)
        {
            Validate();
            path = Path.GetFullPath(path);
            Directory.CreateDirectory(Path.GetDirectoryName(path) ?? throw new ArgumentException("Expected a save file"));
            bool replacing = File.Exists(path);
            if (replacing) Load(path); // Never rotate a corrupt or newer save over the recovery copy.
            var bytes = new byte[Payload];
            Header.CopyTo(bytes, 0);
            bytes[7] = (byte)Selected;
            for (int i = 0; i < End; i++)
            {
                bytes[8 + 2 * i] = (byte)slots[i].id;
                bytes[9 + 2 * i] = (byte)slots[i].count;
            }
            using var sha = SHA256.Create();
            var hash = sha.ComputeHash(bytes);
            string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                using (var file = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    file.Write(bytes, 0, bytes.Length);
                    file.Write(hash, 0, hash.Length);
                    file.Flush(true);
                }
                if (replacing) File.Replace(temporary, path, path + ".bak");
                else File.Move(temporary, path);
            }
            finally { File.Delete(temporary); }
        }

        // Hosted player smoke check. The caller owns the disposable directory.
        public static bool SelfTest(string folder)
        {
            string path = Path.Combine(folder, "inventory-probe.bin");
            var state = new InventoryState { Selected = 5 };
            if (state.Move(Chest + 7, PackSlot, 1) != 1 || state.Move(Chest + 8, Chest - 1, 8) != 8)
                return false;
            int pickup = Ground;
            foreach (int i in state.Destinations(Main, true))
            {
                if (i == Chest - 1) continue;
                if (state.Count(pickup) == 0) pickup++;
                if (state.Move(pickup, i, 1) != 1) return false;
            }
            state.Save(path);
            if (state.Quick(Chest, true) != 2 || state.Quick(Chest, true) != 0) return false;
            state.Save(path);
            var restored = Load(path);
            var prior = Load(path + ".bak");
            return restored.Selected == 5 && restored.HasPack && restored.Count(Chest - 1) == 10 &&
                restored.Count(Chest) == 3 && prior.Count(Chest - 1) == 8 && prior.Count(Chest) == 5;
        }
    }
}
