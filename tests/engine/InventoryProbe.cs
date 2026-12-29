using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Skifia.Prototypes;
using static Skifia.Prototypes.InventoryState;

internal static class InventoryProbe
{
    static void Check(bool condition, string context)
    {
        if (!condition) throw new InvalidOperationException(context);
    }

    static void Same(InventoryState a, InventoryState b, string context)
    {
        Check(a.Selected == b.Selected, context + " selection");
        for (int i = 0; i < End; i++)
            Check(a.Item(i) == b.Item(i) && a.Count(i) == b.Count(i) && a.Available(i) == b.Available(i),
                context + " slot " + i);
    }

    static void Wheel(string path)
    {
        var s = new InventoryState();
        for (int start = 0; start < 6; start++)
        {
            s.Selected = start;
            foreach (float step in new[] { .01f, 1f, 3f, 10f, 40f })
            {
                Check(s.BeltTarget(step) == (start == 0 ? 5 : start - 1), "previous slot");
                Check(s.BeltTarget(-step) == (start == 5 ? 0 : start + 1), "next slot");
                for (int key = 0; key < 6; key++)
                    Check(s.BeltTarget(step, key) == key && s.BeltTarget(-step, key) == key, "key wins");
            }
            foreach (float idle in new[] { 0f, float.NaN, float.NegativeInfinity, float.PositiveInfinity })
                Check(s.BeltTarget(idle) == start, "no vertical input");
            Check(s.Selected == start, "resolving input has no side effects");
        }
        // Replay the line and pixel deltas from the M1 test as distinct frames.
        s.Selected = 1;
        int[] expected = { 0, 5, 0, 1 };
        int i = 0;
        foreach (int delta in new[] { 3, 40, -40, -3 })
        {
            s.Selected = s.BeltTarget(delta);
            s.Save(path);
            s = Load(path);
            Check(s.Selected == expected[i++], "persist each wheel selection");
        }
        Same(s, new InventoryState { Selected = 1 }, "wheel leaves all 64 slots intact");
        Console.WriteLine("CSHARP_BELT_OK");
    }

    static void Transfers()
    {
        var s = new InventoryState();
        Check(s.Item(Belt) == ItemId.StoneTool && s.Item(Belt + 1) == ItemId.Torch &&
            s.Selected == 0 && !s.HasPack && !s.Available(Bag), "initial loadout");
        Check(s.Move(Chest, Bag, 2) == 0 && s.Move(Chest, Gear, 1) == 0 &&
            s.Move(Chest, Ground, 5) == 0 && s.Move(Ground, Chest, 18) == 0, "invalid targets and swaps");
        Check(s.Quick(Ground, false) == 18 && s.Quick(Ground, false) == 0, "single pickup");
        Check(s.Move(Chest + 9, 0, 9) == 2 && s.Count(0) == 20 && s.Count(Chest + 9) == 7,
            "partial drag onto matching stack");
        Check(s.Move(0, Belt, 10) == 0 && s.Move(0, Belt, 20) == 20 &&
            s.Item(0) == ItemId.StoneTool && s.Count(Belt) == 20, "only whole stacks swap");
        Check(s.Quick(Chest + 9, true) == 7 && s.Count(Belt) == 20 && s.Count(1) == 7,
            "pickup skips belt");
        Check(s.Split(Belt, 4) == 4 && s.Count(2) == 4 && s.Count(Belt) == 16, "split belt into empty main");
        Check(s.Split(2, 4) == 0 && s.Split(2, 0) == 0 && s.Split(Chest, 2) == 2 &&
            s.Count(Chest + 9) == 2 && s.Count(Chest) == 3, "split limits and chest isolation");
        Check(s.Quick(1, false) == 7 && s.Count(Belt) == 20 && s.Count(Belt + 2) == 3,
            "fill belt stack then use free slot");
        Check(s.Quick(Belt + 2, false) == 3 && s.Count(2) == 7 && s.Count(1) == 0,
            "prioritise matching stack over empty main slot");
        Check(s.Quick(2, true) == 0 && s.Count(2) == 7, "full chest refuses transfer");
        Check(s.Quick(Chest + 11, true) == 5 && s.Quick(2, true) == 7 &&
            s.Item(Chest + 11) == ItemId.Wood && s.Item(Chest + 9) == ItemId.Scrap, "carried to chest");
    }

    static void Equipment()
    {
        var s = new InventoryState();
        for (int i = 0; i < 7; i++)
        {
            Check(s.Quick(Chest + 1 + i, true) == 1 && s.Quick(0, false) == 1 &&
                s.Item(Gear + i) == (ItemId)((int)ItemId.Cap + i), "equip matching garment " + i);
            Check(s.Move(Gear + i, Gear + (i + 1) % 7, 1) == 0, "wrong gear slot");
        }
        const int pack = Bag - 1;
        Check(s.HasPack && s.Available(Chest - 1) && s.Move(pack, Bag, 1) == 0, "pack self-reference");
        Check(s.Move(Ground, Bag, 8) == 8 && s.Split(Bag, 3) == 3 && s.Count(Bag + 1) == 3, "split within bag");
        var before = s.Copy();
        Check(s.Quick(pack, false) == 0 && s.Quick(pack, true) == 0 &&
            s.Move(pack, Belt, 1) == 0 && s.Move(Belt, pack, 1) == 0, "protect occupied pack");
        Same(s, before, "refused pack operation");
        Check(s.Quick(Ground, false) == 10 && s.Count(Bag) == 15 && s.Count(0) == 0,
            "merge in bag before empty main");
        Check(s.Move(Ground + 1, 17, 5) == 5 && s.Move(Chest, 4, 3) == 3, "sort setup");
        before = s.Copy();
        s.Sort();
        Check(s.Item(0) == ItemId.Wood && s.Count(0) == 18 && s.Item(1) == ItemId.Stone &&
            s.Item(2) == ItemId.Scrap && s.Count(17) == 0 && s.Count(Bag) == 0, "merge and order");
        for (int i = Belt; i < End; i++)
            if (i < Bag || i >= Chest)
                Check(before.Item(i) == s.Item(i) && before.Count(i) == s.Count(i), "sort isolation " + i);
        before = s.Copy();
        s.Sort();
        Same(s, before, "sort idempotence");
        Check(s.Quick(pack, true) == 1 && !s.HasPack && !s.Available(Bag), "return empty pack to chest");
        Check(s.Quick(Gear, false) == 1 && s.Item(3) == ItemId.Cap, "unequip into main");
    }

    static void FullMain(string path)
    {
        var s = new InventoryState();
        Check(s.Quick(Ground, false) == 18 && s.Quick(Ground + 2, false) == 6 &&
            s.Quick(Chest + 8, true) == 8, "beach setup");
        for (int i = 0; i < 17; i++) Check(s.Split(0, 1) == 1, "split wood");
        for (int i = 0; i < 4; i++) Check(s.Split(1, 1) == 1, "split cloth");
        Check(s.Split(1, 1) == 0 && s.Quick(Chest, true) == 2 && s.Quick(Chest, true) == 0,
            "two free units and no belt overflow");
        s.Selected = 1;
        s.Save(path);
        var restored = Load(path);
        Same(s, restored, "full main restart");
        Check(restored.Count(2) == 10 && restored.Count(Chest) == 3 && restored.Count(Belt + 2) == 0,
            "scrap after restart");
    }

    internal static int[] Totals(InventoryState state)
    {
        var totals = new int[(int)ItemId.Fitting + 1];
        for (int i = 0; i < End; i++)
        {
            ItemId id = state.Item(i);
            int count = state.Count(i);
            Check(count >= 0 && count <= Limit(id) && (count == 0) == (id == ItemId.Empty), "stack bounds");
            totals[(int)id] += count;
        }
        return totals;
    }

    static void Conservation(string path)
    {
        var s = new InventoryState();
        var initial = Totals(s);
        var random = new Random(1701);
        int moved = 0;
        for (int step = 0; step < 5000; step++)
        {
            var before = s.Copy();
            int from = random.Next(-1, End + 1), to = random.Next(-1, End + 1);
            int count = random.Next(-1, 22);
            int result;
            switch (random.Next(6))
            {
                case 0: result = s.Move(from, to, count); break;
                case 1: result = s.Move(from, to, s.Count(from)); break;
                case 2: result = s.Quick(from, true); break;
                case 3: result = s.Quick(from, false); break;
                case 4: result = s.Split(from, count); break;
                default: s.Sort(); result = -1; break;
            }
            if (result == 0) Same(s, before, "refusal at step " + step);
            if (result > 0) moved++;
            Check(initial.SequenceEqual(Totals(s)), "conservation at step " + step);
            for (int i = Ground; i < End; i++) Check(s.Count(i) <= before.Count(i), "ground refill");
            if (step % 250 != 0) continue;
            s.Selected = random.Next(6);
            s.Save(path);
            var restored = Load(path);
            Same(s, restored, "round trip " + step);
            s = restored;
        }
        Check(moved > 100, "random sequence did not exercise enough transfers");
    }

    internal static void MustReject(Action action, string label)
    {
        try { action(); }
        catch (InvalidDataException) { return; }
        throw new InvalidOperationException("Accepted " + label);
    }

    static void Persistence(string path)
    {
        var s = Load(path);
        Same(s, new InventoryState(), "missing file");
        s.Save(path);
        var copy = s.Copy();
        copy.Selected = 4;
        copy.Quick(Ground, false);
        Same(s, new InventoryState(), "copy isolation");
        copy.Save(path);
        Same(copy, Load(path), "changed state");
        Same(s, Load(path + ".bak"), "recovery copy");
        byte[] valid = File.ReadAllBytes(path);
        byte[] prior = File.ReadAllBytes(path + ".bak");

        void Reject(byte[] bytes, string label)
        {
            File.WriteAllBytes(path, bytes);
            MustReject(() => Load(path), label);
            MustReject(() => s.Save(path), "overwrite after " + label);
            Check(File.ReadAllBytes(path).SequenceEqual(bytes) &&
                File.ReadAllBytes(path + ".bak").SequenceEqual(prior), "damaged original or backup");
        }
        void InvalidField(string label, Action<byte[]> modify)
        {
            // Recompute the digest to exercise semantic validation independently of corruption checks.
            var bytes = (byte[])valid.Clone();
            modify(bytes);
            using var sha = SHA256.Create();
            int size = bytes.Length - 32;
            sha.ComputeHash(bytes, 0, size).CopyTo(bytes, size);
            Reject(bytes, label);
        }
        Reject(valid.Take(valid.Length - 1).ToArray(), "truncation");
        Reject(valid.Concat(new byte[] { 1 }).ToArray(), "trailing data");
        var corrupt = (byte[])valid.Clone();
        corrupt[7] ^= 1;
        Reject(corrupt, "checksum");
        InvalidField("version", b => b[4]++);
        InvalidField("seed", b => b[5]++);
        InvalidField("selection", b => b[7] = 6);
        InvalidField("unknown item", b => b[8] = 255);
        InvalidField("zero stack", b => b[9] = 0);
        InvalidField("empty with quantity", b => b[11] = 1);
        InvalidField("overfull stack", b => b[9] = 21);
        InvalidField("lost unit", b => b[9]--);
        InvalidField("duplicated unit", b => b[9]++);
        foreach (int slot in new[] { Gear, Bag, Ground + 1 })
            InvalidField("invalid slot " + slot, b =>
            {
                int destination = 8 + 2 * slot;
                (b[8], b[destination]) = (b[destination], b[8]);
                (b[9], b[destination + 1]) = (b[destination + 1], b[9]);
            });
        Check(!Directory.EnumerateFiles(Path.GetDirectoryName(path)!, "*.tmp").Any(), "temporary file leak");
    }

    public static void Main()
    {
        string folder = Path.Combine(Path.GetTempPath(), "skifia-inventory-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            Wheel(Path.Combine(folder, "wheel.bin"));
            Transfers();
            Equipment();
            FullMain(Path.Combine(folder, "main.bin"));
            Check(SelfTest(folder), "5 scrap into 2 free spaces with restart");
            Conservation(Path.Combine(folder, "sequence.bin"));
            Persistence(Path.Combine(folder, "snapshot.bin"));
            BuildProbe.Run(folder);
            RecoveryProbe.Run(folder);
            WorkshopProbe.Run(folder);
            Console.WriteLine("CSHARP_INVENTORY_OK");
        }
        finally { Directory.Delete(folder, true); }
    }
}
