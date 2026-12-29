using System;
using System.Buffers.Binary;
using System.IO;
using System.Linq;
using Skifia.Prototypes;
using static Skifia.Prototypes.InventoryState;

internal static class WorkshopProbe
{
    const int Minute = 60 * 60;
    static readonly RecoveryPoint Land = new(120, 3, -220), Nearby = new(121, 3, -220);

    static void Check(bool condition, string reason)
    {
        if (!condition) throw new InvalidOperationException("Workshop: " + reason);
    }

    static InventoryState Restart(InventoryState s, string path)
    {
        s.Save(path);
        return LoadTrial(path);
    }

    static void Expect(InventoryState s, int energy, int blanks, int fittings, int collected, int ticks)
    {
        var w = s.Workshop;
        Check(w.Started && w.Energy == energy && w.Blanks == blanks && w.Fittings == fittings &&
            w.Collected == collected && w.ProgressTicks == ticks && w.Running == (fittings < 2 && energy >= 4),
            $"expected {energy} energy, {blanks} blanks, {fittings} stored, {collected} taken and {ticks} ticks");
    }

    // Deliver each tick separately near the bench, or one elapsed interval
    // per visit while distant. Round-trip the same partial batch in both.
    static void Production(string path, bool distant)
    {
        var s = new InventoryState();
        bool Elapse(int ticks)
        {
            if (distant) return s.AdvanceWorkshop(ticks);
            bool produced = false;
            for (int i = 0; i < ticks; i++) produced |= s.AdvanceWorkshop(1);
            return produced;
        }
        Check(!s.Workshop.Started && !s.Workshop.Running && !s.AdvanceWorkshop(Minute) &&
            !s.CollectFitting() && s.StartWorkshop() && !s.StartWorkshop(), "manual start only once");
        Expect(s, 12, 10, 0, 0, 0);
        Check(!Elapse(Minute - 1) && !s.CollectFitting(), "no early fitting");
        Expect(s, 12, 10, 0, 0, Minute - 1);
        Check(Elapse(1 + Minute / 2) && !s.AdvanceWorkshop(0) && !s.AdvanceWorkshop(-1),
            "first result and pause at 90 seconds");
        Expect(s, 8, 8, 1, 0, Minute / 2);
        s = Restart(s, path);
        Expect(s, 8, 8, 1, 0, Minute / 2);
        var copy = s.Copy();
        Check(copy.CollectFitting() && copy.AdvanceWorkshop(Minute / 2), "independent checkpoint");
        Expect(copy, 4, 6, 1, 1, 0);
        Expect(s, 8, 8, 1, 0, Minute / 2);
        Check(Elapse(3 * Minute + Minute / 2), "second result before crate blocks");
        s = Restart(s, path);
        Expect(s, 4, 6, 2, 0, 0);
        Check(!s.AdvanceWorkshop(int.MaxValue) && !s.StartWorkshop() && s.CollectFitting(),
            "no blocked-time credit or supply reset");
        Check(!Elapse(Minute - 1), "new batch requires a full minute");
        Expect(s, 4, 6, 1, 1, Minute - 1);
        s = Restart(s, path);
        Check(Elapse(1), "third fitting on final tick");
        s = Restart(s, path);
        Expect(s, 0, 4, 2, 1, 0);
        Check(s.Item(Main) == ItemId.Fitting && s.Count(Main) == 1 && s.CollectFitting() &&
            s.CollectFitting() && !s.CollectFitting() && !s.AdvanceWorkshop(int.MaxValue),
            "no double pickup or production without energy");
        s.Sort();
        s = Restart(s, path);
        Expect(s, 0, 4, 0, 3, 0);
        Check(s.Item(Main) == ItemId.Fitting && s.Count(Main) == 3 && s.Move(Main, Gear, 1) == 0 &&
            s.Quick(Main, false) == 3 && s.Item(Belt + 2) == ItemId.Fitting, "sort and belt, never wear");
        Check(s.Quick(Chest, true) == 5 && s.Quick(Belt + 2, true) == 3, "store in the beach chest");
        s = Restart(s, path);
        Check(s.Item(Chest) == ItemId.Fitting && s.Count(Chest) == 3 && !s.CollectFitting(),
            "chest transfer and workshop counts survive together");
    }

    static void Capacity(string path)
    {
        var s = new InventoryState();
        Check(s.StartWorkshop() && !s.AdvanceWorkshop(1) && s.AdvanceWorkshop(int.MaxValue),
            "long interval stops at a full crate without overflowing");
        for (int i = Main; i < Gear; i++)
            if (i != Belt && i != Belt + 1)
                Check(s.Move(i < 18 ? Ground : Ground + 1, i, 1) == 1, "fill carried slots");
        Check(!s.CollectFitting(), "no space for a fitting");
        s = Restart(s, path);
        Expect(s, 4, 6, 2, 0, 0);
        Check(s.Move(Chest + 7, Bag - 1, 1) == 1 && s.CollectFitting() &&
            s.Item(Bag) == ItemId.Fitting && s.Count(Bag) == 1, "use an equipped pack");
        Expect(Restart(s, path), 4, 6, 1, 1, 0);
    }

    static void Recovery(string path)
    {
        var s = new InventoryState { Selected = 2 };
        Check(s.StartWorkshop() && s.AdvanceWorkshop(2 * Minute) && s.CollectFitting() && s.CollectFitting() &&
            s.Move(Chest + 7, Bag - 1, 1) == 1 && s.Move(Main, Bag + 6, 1) == 1 &&
            s.Move(Main, Belt + 2, 1) == 1 && s.Die(Land, Nearby, false, true), "one fitting in pack and one in hand");
        Check(s.AdvanceWorkshop(Minute) && !s.CollectFitting(), "production continues during respawn choice");
        s = Restart(s, path);
        var drop = s.Deaths.Single();
        Check(s.Dead && drop.Held == ItemId.Fitting && drop.HeldCount == 1 && drop.Count(ItemId.Fitting) == 1,
            "account for both fitting drops");
        Expect(s, 0, 4, 1, 2, 0);
        var expired = s.Copy();
        Check(expired.AdvanceRecovery(RecoveryTicks) && expired.Respawn(), "expire both drops");
        expired = Restart(expired, path);
        Check(expired.Deaths.Count == 0 && expired.CollectFitting() && !expired.CollectFitting() &&
            InventoryProbe.Totals(expired)[(int)ItemId.Fitting] == 1, "expired goods stay lost");
        Expect(Restart(expired, path), 0, 4, 0, 3, 0);
        Check(s.Respawn() && s.Recover(drop.Id, false) == 4 && s.Item(Bag + 6) == ItemId.Fitting &&
            s.Recover(drop.Id, true) == 1 && s.CollectFitting(), "recover original layout and loose item");
        s = Restart(s, path);
        Check(s.Deaths.Count == 0 && InventoryProbe.Totals(s)[(int)ItemId.Fitting] == 3, "three fittings conserved");
    }

    static void Migration(string path)
    {
        var old = new InventoryState { Selected = 1, Roll = Land };
        Check(old.Die(Land, Nearby, false, true) && !old.StartWorkshop() && old.Respawn() &&
            !old.AdvanceRecovery(123), "existing B3 recovery site");
        old.Save(path);
        byte[] before = File.ReadAllBytes(path);
        var s = LoadTrial(path);
        Check(before[4] == 3 && !s.Workshop.Started && s.StartWorkshop() &&
            s.AdvanceWorkshop(Minute + 73) && s.CollectFitting(), "start in a B3 world");
        s = Restart(s, path);
        byte[] good = File.ReadAllBytes(path);
        Check(good[4] == 4 && s.Deaths.Single().RemainingTicks == RecoveryTicks - 123 &&
            s.Deaths.Single().Held == ItemId.Torch && Land.Equals(s.Roll), "preserve B3 timers and spawn");
        Expect(s, 8, 8, 0, 1, 73);
        Check(File.ReadAllBytes(path + ".bak").SequenceEqual(before) && !Load(path + ".bak").Workshop.Started,
            "readable pre-upgrade backup");
        InventoryProbe.MustReject(() => old.Save(path), "stale B3 overwrite");
        InventoryProbe.MustReject(() => s.Save(Path.ChangeExtension(path, ".v2")), "workshop in B2 path");
        Check(File.ReadAllBytes(path).SequenceEqual(good), "failed save preserves workshop checkpoint");

        void Reject(string label, Action<byte[]> edit)
        {
            byte[] invalid = (byte[])good.Clone();
            edit(invalid);
            BuildProbe.Seal(invalid);
            File.WriteAllBytes(path, invalid);
            InventoryProbe.MustReject(() => LoadTrial(path), label);
            InventoryProbe.MustReject(() => s.Save(path), "overwrite after " + label);
            Check(File.ReadAllBytes(path).SequenceEqual(invalid) && File.ReadAllBytes(path + ".bak").SequenceEqual(before),
                "failed write leaves primary and backup intact");
        }
        // A four-byte production trailer precedes the digest. Match all
        // collected fittings to the first slot to isolate the invalid field.
        static void SetBatch(byte[] b, byte completed, byte collected, ushort ticks)
        {
            b[^36] = completed;
            b[^35] = collected;
            BinaryPrimitives.WriteUInt16LittleEndian(b.AsSpan(b.Length - 34), ticks);
            b[8] = (byte)(collected == 0 ? ItemId.Empty : ItemId.Fitting);
            b[9] = collected;
        }
        Reject("energy overspent", b => SetBatch(b, 4, 2, 0));
        Reject("collected more than produced", b => SetBatch(b, 0, 1, 0));
        Reject("excess output", b => SetBatch(b, 3, 0, 0));
        Reject("progress in full crate", b => SetBatch(b, 2, 0, 73));
        Reject("progress without power", b => SetBatch(b, 3, 2, 73));
        Reject("invalid progress", b => SetBatch(b, 1, 1, Minute));
        Reject("duplicate fitting", b => b[9 + Main * 2]++);
        Reject("lost fitting", b => b[^35] = 0);
    }

    public static void Run(string folder)
    {
        Check(WorkshopState.BatchTicks == Minute && Limit(ItemId.Fitting) == 10, "fixed trial values");
        Production(Path.Combine(folder, "near.v3"), false);
        Production(Path.Combine(folder, "distant.v3"), true);
        Capacity(Path.Combine(folder, "capacity.v3"));
        Recovery(Path.Combine(folder, "fittings.v3"));
        Migration(Path.Combine(folder, "workshop.v3"));
        Console.WriteLine("CSHARP_WORKSHOP_OK");
    }
}
