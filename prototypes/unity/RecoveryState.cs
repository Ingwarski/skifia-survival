using System;
using System.Collections.Generic;
using System.IO;

namespace Skifia.Prototypes
{
    // Unity metres. East is X and south is -Z on the seed 1701 terrain.
    public readonly struct RecoveryPoint
    {
        public readonly float X, Y, Z;

        public RecoveryPoint(float x, float y, float z)
        {
            X = x;
            Y = y;
            Z = z;
        }

        // Inclusive comparisons also reject NaN and infinity. The scene checks
        // ground, water depth, obstructions and reachability before placement.
        internal bool Valid => X >= 0 && X <= 1500 && Z >= -1500 && Z <= 0 && Y >= -32 && Y <= 224;

        internal void Write(BinaryWriter writer)
        {
            writer.Write(X);
            writer.Write(Y);
            writer.Write(Z);
        }

        internal static RecoveryPoint Read(BinaryReader reader) =>
            new RecoveryPoint(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
    }

    // One clock per inventory, advanced only by the active simulation. A record
    // keeps an immutable deadline, so ordinary ticks allocate no new objects.
    internal sealed class RecoveryClock
    {
        internal long Ticks;
    }

    public sealed class DeathRecord
    {
        readonly RecoveryClock clock;
        readonly long deadline;
        readonly int[] units;
        internal readonly int Worn;
        public readonly int Id, HeldCount, PackCount;
        public readonly bool Water;
        public readonly RecoveryPoint Pack, Loose;
        public readonly ItemId Held;
        public int RemainingTicks => (int)Math.Max(0L, deadline - clock.Ticks);
        public int Count(ItemId id) => id > ItemId.Empty && id <= ItemId.Pack ? units[(int)id] : 0;

        internal DeathRecord(RecoveryClock clock, int id, int ticks, bool water,
            RecoveryPoint pack, RecoveryPoint loose, ItemId held, int heldCount, int worn, int[] contents)
        {
            this.clock = clock;
            deadline = clock.Ticks + ticks;
            Id = id;
            Water = water;
            Pack = pack;
            Loose = loose;
            Held = held;
            HeldCount = heldCount;
            Worn = worn;
            units = (int[])contents.Clone();
            foreach (int count in units) PackCount += count;
        }

        internal DeathRecord Copy(RecoveryClock target) =>
            new DeathRecord(target, Id, RemainingTicks, Water, Pack, Loose, Held, HeldCount, Worn, units);

        internal int[] Contents() => (int[])units.Clone();
    }

    public sealed partial class InventoryState
    {
        public const int RecoveryTicks = 30 * 60 * 60;
        const int Kinds = (int)ItemId.Pack, MaxDeaths = 4096;
        readonly RecoveryClock clock = new RecoveryClock();
        readonly List<DeathRecord> deaths = new List<DeathRecord>();
        readonly int[] expired = new int[Kinds + 1];
        int deathSequence;

        public IReadOnlyList<DeathRecord> Deaths { get; }
        public bool Dead { get; private set; }
        public RecoveryPoint? Roll { get; set; }
        public RecoveryPoint? Bed { get; set; }

        void CopyRecovery(InventoryState target)
        {
            target.Roll = Roll;
            target.Bed = Bed;
            target.Dead = Dead;
            target.deathSequence = deathSequence;
            expired.CopyTo(target.expired, 0);
            foreach (var death in deaths) target.deaths.Add(death.Copy(target.clock));
        }

        public bool Die(RecoveryPoint pack, RecoveryPoint loose, bool water, bool holding)
        {
            if (Dead || !pack.Valid || !loose.Valid || deathSequence >= int.MaxValue - 1) return false;
            int hand = holding ? Belt + Selected : -1;
            (ItemId id, int count) held = hand < 0 ? default : slots[hand];
            var units = new int[Kinds + 1];
            int worn = 0;
            for (int i = Main; i < Chest; i++)
            {
                if (i == hand || slots[i].count == 0) continue;
                units[(int)slots[i].id] += slots[i].count;
                if (i >= Gear && i < Bag) worn |= 1 << (i - Gear);
            }

            var death = new DeathRecord(clock, deathSequence + 1, RecoveryTicks, water,
                pack, loose, held.id, held.count, worn, units);
            if (death.PackCount + death.HeldCount > 0)
            {
                if (deaths.Count >= MaxDeaths) return false;
                deaths.Add(death);
            }
            Array.Clear(slots, Main, Chest - Main);
            HomeActive = false;
            deathSequence++;
            Dead = true;
            return true;
        }

        public bool Respawn()
        {
            if (!Dead) return false;
            slots[Belt] = (ItemId.StoneTool, 1);
            slots[Belt + 1] = (ItemId.Torch, 1);
            Selected = 0;
            Dead = false;
            return true;
        }

        public int Recover(int id, bool loose)
        {
            if (Dead) return 0;
            int index = deaths.FindIndex(d => d.Id == id);
            if (index < 0) return 0;
            var death = deaths[index];
            var units = death.Contents();
            int worn = death.Worn, held = death.HeldCount;
            if (loose)
            {
                held = Stow(slots, death.Held, held);
            }
            else
            {
                // Fit worn gear first. Re-equipping the pack opens its slots
                // even when the main inventory and belt have no space left.
                for (int i = Gear; i < Bag; i++)
                {
                    int bit = 1 << (i - Gear);
                    if ((worn & bit) == 0 || slots[i].count != 0) continue;
                    var item = Wearable(i - Gear);
                    slots[i] = (item, 1);
                    units[(int)item]--;
                    worn &= ~bit;
                }
                for (int i = 1; i <= Kinds; i++)
                    units[i] = Stow(slots, (ItemId)i, units[i]);
            }

            var left = new DeathRecord(clock, id, death.RemainingTicks, death.Water, death.Pack, death.Loose,
                held == 0 ? ItemId.Empty : death.Held, held, worn, units);
            int moved = death.PackCount + death.HeldCount - left.PackCount - left.HeldCount;
            if (left.PackCount + left.HeldCount == 0) deaths.RemoveAt(index);
            else if (moved > 0) deaths[index] = left;
            return moved;
        }

        public bool AdvanceRecovery(int ticks)
        {
            if (ticks <= 0 || deaths.Count == 0) return false;
            clock.Ticks += ticks;
            // Same duration for each death, so only a prefix can have expired.
            int removed = 0;
            while (removed < deaths.Count && deaths[removed].RemainingTicks == 0)
            {
                var death = deaths[removed++];
                for (int i = 1; i <= Kinds; i++) expired[i] += death.Count((ItemId)i);
                expired[(int)death.Held] += death.HeldCount;
            }
            if (removed == 0) return false;
            deaths.RemoveRange(0, removed);
            return true;
        }

        void ValidateRecovery(long[] delta)
        {
            if (deathSequence < (Dead ? 1 : 0) || deathSequence == int.MaxValue ||
                (Roll.HasValue && !Roll.Value.Valid) || (Bed.HasValue && !Bed.Value.Valid))
                throw new InvalidDataException("Invalid recovery state");

            // Each completed respawn adds a distinct starter pair. Unclaimed
            // goods that have timed out remain in the conservation ledger.
            int respawns = deathSequence - (Dead ? 1 : 0);
            delta[(int)ItemId.StoneTool] -= respawns;
            delta[(int)ItemId.Torch] -= respawns;
            for (int i = 1; i <= Kinds; i++)
            {
                if (expired[i] < 0 || (deathSequence == deaths.Count && expired[i] != 0))
                    throw new InvalidDataException("Invalid expired inventory");
                delta[i] += expired[i];
            }

            int lastId = 0, lastTime = 0;
            foreach (var d in deaths)
            {
                if (d.Id <= lastId || d.Id > deathSequence || d.RemainingTicks <= 0 ||
                    d.RemainingTicks < lastTime || d.RemainingTicks > RecoveryTicks ||
                    !d.Pack.Valid || !d.Loose.Valid || d.PackCount + d.HeldCount == 0)
                    throw new InvalidDataException("Invalid death or recovery deadline");
                lastId = d.Id;
                lastTime = d.RemainingTicks;
                if (d.Held < ItemId.Empty || d.Held > ItemId.Pack || d.HeldCount > Limit(d.Held) ||
                    (d.HeldCount == 0) != (d.Held == ItemId.Empty) || d.Worn >= 1 << (Bag - Gear))
                    throw new InvalidDataException("Invalid held or worn item");
                delta[(int)d.Held] += d.HeldCount;
                int required = d.HeldCount == 0 ? 0 : 1;
                for (int i = 1; i <= Kinds; i++)
                {
                    int count = d.Count((ItemId)i);
                    delta[i] += count;
                    int slot = i - (int)ItemId.Cap;
                    if (slot >= 0 && (d.Worn & (1 << slot)) != 0)
                    {
                        if (count == 0) throw new InvalidDataException("Missing worn item");
                        count--;
                    }
                    int limit = Limit((ItemId)i);
                    required += (count + limit - 1) / limit;
                }
                bool bag = (d.Worn & (1 << (PackSlot - Gear))) != 0;
                if (required > Gear + (bag ? Chest - Bag : 0))
                    throw new InvalidDataException("Recovery contents exceed carrying capacity");
            }
        }

        // SKIB v3 after the plan: death sequence, flags, optional points,
        // expired totals by ItemId, record count, then fixed-size records.
        const int RecordBytes = 36 + Kinds;
        const int MaxRecoveryBytes = 4 + 1 + 24 + 4 * Kinds + 4 + MaxDeaths * RecordBytes;

        void WriteRecovery(BinaryWriter writer)
        {
            writer.Write(deathSequence);
            writer.Write((byte)((Dead ? 1 : 0) | (Roll.HasValue ? 2 : 0) | (Bed.HasValue ? 4 : 0)));
            Roll?.Write(writer);
            Bed?.Write(writer);
            for (int i = 1; i <= Kinds; i++) writer.Write(expired[i]);
            writer.Write(deaths.Count);
            foreach (var d in deaths)
            {
                writer.Write(d.Id);
                writer.Write(d.RemainingTicks);
                writer.Write((byte)(d.Water ? 1 : 0));
                d.Pack.Write(writer);
                d.Loose.Write(writer);
                writer.Write((byte)d.Held);
                writer.Write((byte)d.HeldCount);
                writer.Write((byte)d.Worn);
                for (int i = 1; i <= Kinds; i++) writer.Write((byte)d.Count((ItemId)i));
            }
        }

        void ReadRecovery(BinaryReader reader)
        {
            try
            {
                deathSequence = reader.ReadInt32();
                int flags = reader.ReadByte();
                if (flags > 7) throw new InvalidDataException("Invalid recovery flags");
                Dead = (flags & 1) != 0;
                if ((flags & 2) != 0) Roll = RecoveryPoint.Read(reader);
                if ((flags & 4) != 0) Bed = RecoveryPoint.Read(reader);
                for (int i = 1; i <= Kinds; i++) expired[i] = reader.ReadInt32();
                int count = reader.ReadInt32();
                if (count < 0 || count > MaxDeaths || count > deathSequence ||
                    reader.BaseStream.Length - reader.BaseStream.Position != count * RecordBytes)
                    throw new InvalidDataException("Invalid number of deaths");
                var units = new int[Kinds + 1];
                for (int n = 0; n < count; n++)
                {
                    int id = reader.ReadInt32(), ticks = reader.ReadInt32(), water = reader.ReadByte();
                    if (water > 1) throw new InvalidDataException("Invalid death location flag");
                    var pack = RecoveryPoint.Read(reader);
                    var loose = RecoveryPoint.Read(reader);
                    var held = (ItemId)reader.ReadByte();
                    int amount = reader.ReadByte(), worn = reader.ReadByte();
                    for (int i = 1; i <= Kinds; i++) units[i] = reader.ReadByte();
                    deaths.Add(new DeathRecord(clock, id, ticks, water != 0, pack, loose, held, amount, worn, units));
                }
            }
            catch (EndOfStreamException ex)
            {
                throw new InvalidDataException("Truncated recovery data", ex);
            }
        }
    }
}
