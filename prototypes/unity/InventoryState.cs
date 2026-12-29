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
        Cap = 7, Mask = 8, Jacket = 9, Gloves = 10, Trousers = 11, Boots = 12, Pack = 13,
        Fitting = 14
    }

    public sealed partial class InventoryState
    {
        public const int Main = 0, Belt = 24, Gear = 30, Bag = 37, Chest = 49, Ground = 61, End = 64;
        // The first 64 slots keep their original indices, including the beach
        // chest. Only the visible chest is remapped while the home chest is open.
        const int PackSlot = Bag - 1, AllSlots = End + Ground - Chest;
        readonly (ItemId id, int count)[] slots = new (ItemId, int)[AllSlots];
        public BuildPlan Plan { get; private set; }
        public bool HomeActive { get; private set; }
        int selected;

        InventoryState(BuildPlan plan, WorkshopState workshop = null)
        {
            Plan = plan;
            Workshop = workshop ?? new WorkshopState();
            Deaths = deaths.AsReadOnly();
        }

        public InventoryState() : this(new BuildPlan())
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
            var copy = new InventoryState(Plan.Copy(), Workshop.Copy()) { Selected = Selected, HomeActive = HomeActive };
            slots.CopyTo(copy.slots, 0);
            CopyRecovery(copy);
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

        bool HasHomeChest()
        {
            for (int i = 0; i < Plan.Pieces.Count; i++)
                if (Plan.Pieces[i].Kind == Part.Chest) return true;
            return false;
        }

        public void UseHome(bool home)
        {
            if (home && !HasHomeChest()) throw new InvalidOperationException("Home chest is missing");
            HomeActive = home;
        }

        int Physical(int slot) => HomeActive && slot >= Chest && slot < Ground ? End + slot - Chest : slot;
        public bool Available(int slot) => slot >= Main && slot < End && (slot < Bag || slot >= Chest || HasPack);
        public ItemId Item(int slot) => Available(slot) ? slots[Physical(slot)].id : ItemId.Empty;
        public int Count(int slot) => Available(slot) ? slots[Physical(slot)].count : 0;

        public static int Limit(ItemId id)
        {
            switch (id)
            {
                case ItemId.Wood:
                case ItemId.Stone: return 20;
                case ItemId.Cloth:
                case ItemId.Fitting:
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
            if (Dead || !Available(from) || !Available(to) || from == to || count <= 0) return 0;
            int a = Physical(from), b = Physical(to);
            var source = slots[a];
            var target = slots[b];
            if (source.count == 0 || !Fits(to, source.id) || !CanRemove(from, to)) return 0;
            if (target.count != 0 && target.id != source.id)
            {
                if (count < source.count || !Fits(from, target.id) || !CanRemove(to, from)) return 0;
                slots[a] = target;
                slots[b] = source;
                return source.count;
            }

            int moved = Math.Min(Math.Min(count, source.count), Limit(source.id) - target.count);
            slots[b] = (source.id, target.count + moved);
            slots[a] = moved == source.count ? default : (source.id, source.count - moved);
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
            else if (id >= ItemId.Cap && id <= ItemId.Pack)
                return Move(slot, Gear + (int)id - (int)ItemId.Cap, 1);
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
            var totals = new int[Kinds + 1];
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

        // Prototype prices per added tier. Twigs and wood both use carried wood.
        // The beach and home chests never pay construction costs automatically.
        public static int Cost(Part kind, Grade tier)
        {
            if (kind > Part.Chest || tier > Grade.HQM) throw new ArgumentOutOfRangeException();
            return tier == Grade.Wood || tier == Grade.Stone ? 2 : 1;
        }

        bool Carried(int i) => i < Gear || (i >= Bag && i < Chest && HasPack);

        public int Stock(Grade tier)
        {
            if (tier > Grade.HQM) throw new ArgumentOutOfRangeException(nameof(tier));
            if (tier >= Grade.Sheet)
            {
                // Only the trial kit supplies metal. Derive the balance from
                // installed upgrades so a rollback cannot duplicate a charge.
                int left = tier == Grade.Sheet ? 12 : 6;
                for (int i = 0; i < Plan.Pieces.Count; i++)
                {
                    var p = Plan.Pieces[i];
                    if (p.Tier >= tier) left -= Cost(p.Kind, tier);
                }
                return left;
            }
            var id = tier == Grade.Stone ? ItemId.Stone : ItemId.Wood;
            int sum = 0;
            for (int i = Main; i < Chest; i++)
                if (Carried(i) && slots[i].id == id) sum += slots[i].count;
            return sum;
        }

        // Installation is the final step. Validate the candidate's support and
        // price before changing any of the player's stacks.
        BuildError Install(BuildPlan candidate, Piece piece)
        {
            int owed = Cost(piece.Kind, piece.Tier);
            if (Stock(piece.Tier) < owed) return BuildError.Shortage;
            if (piece.Tier < Grade.Sheet)
            {
                var id = piece.Tier == Grade.Stone ? ItemId.Stone : ItemId.Wood;
                for (int i = Main; i < Chest && owed > 0; i++)
                {
                    if (!Carried(i) || slots[i].id != id) continue;
                    int used = Math.Min(owed, slots[i].count);
                    slots[i].count -= used;
                    if (slots[i].count == 0) slots[i] = default;
                    owed -= used;
                }
            }
            Plan = candidate;
            return BuildError.None;
        }

        public BuildError Place(Piece piece)
        {
            if (Dead) return BuildError.WrongTarget;
            var next = Plan.Copy();
            var error = next.Place(piece);
            return error == BuildError.None ? Install(next, piece) : error;
        }

        public BuildError Upgrade(int index)
        {
            if (Dead) return BuildError.WrongTarget;
            var next = Plan.Copy();
            var error = next.Upgrade(index);
            return error == BuildError.None ? Install(next, next.Pieces[index]) : error;
        }

        public BuildError Toggle(int index) => Dead ? BuildError.WrongTarget : Plan.Toggle(index);

        // Each upgrade retains its previous investment. All metal is credited
        // implicitly when the piece is removed from the plan.
        static (int wood, int stone) Materials(Piece piece)
        {
            int wood = Cost(piece.Kind, Grade.Twig);
            if (piece.Tier >= Grade.Wood) wood += Cost(piece.Kind, Grade.Wood);
            return (wood, piece.Tier >= Grade.Stone ? Cost(piece.Kind, Grade.Stone) : 0);
        }

        // Construction refunds and recovery use the same carried destinations.
        // Merge before taking empty slots and return the amount that did not fit.
        int Stow((ItemId id, int count)[] target, ItemId id, int amount, int start = Main, int end = Chest)
        {
            for (int pass = 0; pass < 2 && amount > 0; pass++)
                for (int i = start; i < end && amount > 0; i++)
                {
                    if (!Carried(i) || target[i].id != (pass == 0 ? id : ItemId.Empty)) continue;
                    int n = Math.Min(amount, Limit(id) - target[i].count);
                    target[i] = (id, target[i].count + n);
                    amount -= n;
                }
            return amount;
        }

        public BuildError Remove(int index)
        {
            if (Dead) return BuildError.WrongTarget;
            var next = Plan.Copy();
            var error = next.Remove(index);
            if (error != BuildError.None) return error;
            var piece = Plan.Pieces[index];
            if (piece.Kind == Part.Chest)
                for (int i = End; i < AllSlots; i++)
                    if (slots[i].count > 0) return BuildError.Loaded;

            var investment = Materials(piece);
            var returned = new (ItemId id, int count)[AllSlots];
            slots.CopyTo(returned, 0);
            if (Stow(returned, ItemId.Wood, investment.wood) != 0 ||
                Stow(returned, ItemId.Stone, investment.stone) != 0)
                return BuildError.NoRoom;
            returned.CopyTo(slots, 0);
            if (piece.Kind == Part.Chest) HomeActive = false;
            Plan = next;
            return BuildError.None;
        }

        // Reject even a checksummed snapshot with missing, duplicated or misplaced
        // items. Supplies invested in the building still count toward the total.
        void Validate()
        {
            var initial = new InventoryState();
            var delta = new long[Kinds + 1];
            bool home = HasHomeChest();
            for (int i = 0; i < AllSlots; i++)
            {
                var (id, count) = slots[i];
                if (id < ItemId.Empty || (int)id > Kinds || count < 0 || count > Limit(id) ||
                    (count == 0) != (id == ItemId.Empty))
                    throw new InvalidDataException($"Invalid stack at slot {i}");
                bool fits = i >= End ? home : i < Ground ? Available(i) && Fits(i, id) :
                    id == initial.Item(i) && count <= initial.Count(i);
                if (count != 0 && (!fits || (Dead && i < Chest)))
                    throw new InvalidDataException($"Misplaced item at slot {i}");
                delta[(int)id] += count;
                delta[(int)initial.slots[i].id] -= initial.slots[i].count;
            }
            if (Stock(Grade.Sheet) < 0 || Stock(Grade.HQM) < 0)
                throw new InvalidDataException("Metal kit exhausted");
            foreach (var piece in Plan.Pieces)
            {
                var material = Materials(piece);
                delta[(int)ItemId.Wood] += material.wood;
                delta[(int)ItemId.Stone] += material.stone;
            }
            ValidateRecovery(delta);
            Workshop.Validate();
            // Collected fittings can be carried, stored, dropped or expired.
            // The workshop's unclaimed output has never entered these ledgers.
            delta[(int)ItemId.Fitting] -= Workshop.Collected;
            foreach (long difference in delta)
                if (difference != 0) throw new InvalidDataException("Inventory totals changed");
        }

        // SKIB, schema byte, little-endian seed, selected belt index, then (id, count) per slot.
        // Schema 2 appends the 12 home slots and the structural plan before the digest.
        // Schema 3 appends recovery data after the plan. Existing offsets stay stable.
        // Schema 4 extends the recovery counts and appends workshop state.
        // Keep the existing trial path, even after starting the workshop.
        const int Seed = 1701, LegacyPayload = 8 + 2 * End, PlanOffset = 8 + 2 * AllSlots, Digest = 32;
        const int MaxPayload = PlanOffset + BuildPlan.MaxBytes + MaxRecoveryBytes + WorkshopState.Bytes;
        static readonly byte[] Header = { (byte)'S', (byte)'K', (byte)'I', (byte)'B', 2, Seed & 255, Seed >> 8 };

        static bool IsVersion(string path, int version) =>
            string.Equals(Path.GetExtension(path), ".v" + version, StringComparison.OrdinalIgnoreCase);

        // Import B2 / B1 in memory on first use. A damaged current save must never
        // silently restart the trial or restore an old set of building supplies.
        public static InventoryState LoadTrial(string path)
        {
            if (IsVersion(path, 3))
            {
                try { return ReadSnapshot(path, 3, 4); }
                catch (FileNotFoundException) { path = Path.ChangeExtension(path, ".v2"); }
                catch (DirectoryNotFoundException) { return new InventoryState(); }
            }
            try { return ReadSnapshot(path, 2); }
            catch (FileNotFoundException) { }
            catch (DirectoryNotFoundException) { return new InventoryState(); }
            return Load(Path.ChangeExtension(path, ".v1"), 1);
        }

        public static InventoryState Load(string path) => Load(path, 0);

        static InventoryState Load(string path, int expectedVersion)
        {
            try { return ReadSnapshot(path, expectedVersion); }
            catch (FileNotFoundException) { return new InventoryState(); }
            catch (DirectoryNotFoundException) { return new InventoryState(); }
        }

        static InventoryState ReadSnapshot(string path, int expectedVersion, int alternateVersion = 0)
        {
            byte[] bytes;
            using (var input = new BinaryReader(File.OpenRead(path)))
            {
                long size = input.BaseStream.Length;
                if (size > MaxPayload + Digest)
                    throw new InvalidDataException("Oversized inventory snapshot");
                bytes = input.ReadBytes((int)size);
                if (bytes.Length != size || input.BaseStream.Position != input.BaseStream.Length)
                    throw new InvalidDataException("Inventory snapshot changed while loading");
            }
            int payload = bytes.Length - Digest;
            if (payload < LegacyPayload || payload > MaxPayload) throw new InvalidDataException("Wrong snapshot size");
            int version = bytes[4];
            if (version < 1 || version > 4 ||
                (expectedVersion != 0 && version != expectedVersion && version != alternateVersion))
                throw new InvalidDataException("Unsupported snapshot version");
            if (version == 1 ? payload != LegacyPayload : payload <= PlanOffset)
                throw new InvalidDataException("Wrong snapshot size for version");
            for (int i = 0; i < Header.Length; i++)
                if (i != 4 && bytes[i] != Header[i]) throw new InvalidDataException("Wrong inventory format or seed");
            using var sha = SHA256.Create();
            var hash = sha.ComputeHash(bytes, 0, payload);
            for (int i = 0; i < Digest; i++)
                if (bytes[payload + i] != hash[i]) throw new InvalidDataException("Inventory checksum mismatch");
            if (bytes[7] >= Gear - Belt) throw new InvalidDataException("Invalid belt selection");
            InventoryState state;
            if (version >= 2)
            {
                using var plan = new MemoryStream(bytes, PlanOffset, payload - PlanOffset, false);
                using var reader = new BinaryReader(plan);
                state = new InventoryState(BuildPlan.Read(reader));
                if (version >= 3) state.ReadRecovery(reader, version);
                if (plan.Position != plan.Length) throw new InvalidDataException("Trailing snapshot data");
            }
            else state = new InventoryState();
            state.Selected = bytes[7];
            int count = version == 1 ? End : AllSlots;
            for (int i = 0; i < count; i++) state.slots[i] = ((ItemId)bytes[8 + 2 * i], bytes[9 + 2 * i]);
            state.Validate();
            return state;
        }

        public void Save(string path)
        {
            Validate();
            path = Path.GetFullPath(path);
            bool recovery = Workshop.Started || IsVersion(path, 3) || deathSequence > 0 || Roll.HasValue || Bed.HasValue;
            if (IsVersion(path, 1) || (IsVersion(path, 2) && (recovery ||
                string.Equals(Path.GetFileName(path), "seed-1701.v2", StringComparison.OrdinalIgnoreCase))))
                throw new InvalidDataException("Legacy trial saves are read only");
            int version = Workshop.Started ? 4 : recovery ? 3 : 2;
            Directory.CreateDirectory(Path.GetDirectoryName(path) ?? throw new ArgumentException("Expected a save file"));
            bool replacing = File.Exists(path);
            // The only cross-schema replacement is activation on a valid B3
            // snapshot. File.Replace retains the untouched earlier file as .bak.
            if (replacing) ReadSnapshot(path, version, version == 4 ? 3 : 0);
            using var payload = new MemoryStream();
            using (var writer = new BinaryWriter(payload, System.Text.Encoding.UTF8, true))
            {
                writer.Write(Header);
                writer.Write((byte)Selected);
                foreach (var slot in slots)
                {
                    writer.Write((byte)slot.id);
                    writer.Write((byte)slot.count);
                }
                Plan.Write(writer);
                if (recovery) WriteRecovery(writer, version);
                if (Workshop.Started) Workshop.Write(writer);
            }
            byte[] bytes = payload.ToArray();
            bytes[4] = (byte)version;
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
                ReadSnapshot(temporary, version);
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
