using System;
using System.Buffers.Binary;
using System.IO;
using System.Linq;
using Skifia.Prototypes;
using static Skifia.Prototypes.InventoryState;

internal static class RecoveryProbe
{
    const int Minute = 60 * 60;
    static readonly RecoveryPoint Surface = new(100, 0, -200);
    static readonly RecoveryPoint Bottom = new(100, -5, -200);
    static readonly RecoveryPoint Land = new(120, 3, -220);
    static readonly RecoveryPoint Nearby = new(121, 3, -220);

    static void Check(bool condition, string context)
    {
        if (!condition) throw new InvalidOperationException("Recovery: " + context);
    }

    static InventoryState Restart(InventoryState s, string path)
    {
        s.Save(path);
        return LoadTrial(path);
    }

    // These cases have no construction or home storage. Count every unit on the
    // player, beach, ground and in both drops, including newly issued kits.
    static void Balance(InventoryState s, int respawns, int expiredTorches = 0)
    {
        var expected = InventoryProbe.Totals(new InventoryState());
        expected[(int)ItemId.StoneTool] += respawns;
        expected[(int)ItemId.Torch] += respawns - expiredTorches;
        var actual = InventoryProbe.Totals(s);
        foreach (var death in s.Deaths)
        {
            int units = 0;
            for (int i = 1; i < actual.Length; i++)
            {
                int count = death.Count((ItemId)i);
                actual[i] += count;
                units += count;
            }
            Check(units == death.PackCount, "backpack unit count");
            actual[(int)death.Held] += death.HeldCount;
        }
        Check(expected.SequenceEqual(actual), "lost or duplicated units");
    }

    static void Harbour(string path)
    {
        var s = new InventoryState { Selected = 1, Roll = Land, Bed = Nearby };
        for (int i = 0; i < Bag - Gear; i++)
            Check(s.Move(Chest + 1 + i, Gear + i, 1) == 1, "wear gear " + i);
        Check(s.Move(Ground, Bag, 7) == 7 && s.Move(Ground + 1, Main, 3) == 3 &&
            s.Move(Ground + 2, Belt + 2, 4) == 4, "equipment, main and belt setup");
        Check(!s.Respawn() && s.Die(Surface, Bottom, true, true) && s.Dead, "drown once");
        Check(!s.Die(Surface, Bottom, true, true) && s.Move(Ground, Main, 1) == 0, "no action while dead");
        s = Restart(s, path);
        Check(s.Dead && Land.Equals(s.Roll) && Nearby.Equals(s.Bed), "resume respawn choice");
        Check(Enumerable.Range(Main, Chest).All(i => s.Count(i) == 0), "empty carried slots");
        var first = s.Deaths.Single();
        int id = first.Id;
        Check(first.Water && first.Pack.Equals(Surface) && first.Loose.Equals(Bottom) &&
            first.RemainingTicks == 30 * Minute, "two water positions and initial deadline");
        Check(first.Held == ItemId.Torch && first.HeldCount == 1 && first.Count(ItemId.Torch) == 0 &&
            first.PackCount == 22 && first.Count(ItemId.StoneTool) == 1 && first.Count(ItemId.Pack) == 1 &&
            first.Count(ItemId.Wood) == 7 && first.Count(ItemId.Stone) == 3 && first.Count(ItemId.Cloth) == 4,
            "only the torch sinks");
        Balance(s, 0);
        Check(s.Recover(id, true) == 0 && s.Recover(id, false) == 0, "cannot recover before respawn");
        Check(s.Respawn() && !s.Dead && !s.Respawn() && s.Item(Belt) == ItemId.StoneTool &&
            s.Item(Belt + 1) == ItemId.Torch, "one new kit per life");
        Balance(s, 1);
        Check(!s.AdvanceRecovery(12 * Minute) && s.Recover(id, false) == 22 &&
            s.Recover(id, false) == 0, "collect floating backpack once after 12 minutes");
        s = Restart(s, path);
        var torch = s.Deaths.Single();
        Check(s.Item(Bag) == ItemId.Wood && s.Count(Bag) == 7, "floating pack retained its wood stack");
        for (int i = 0; i < Bag - Gear; i++)
            Check(s.Item(Gear + i) == (ItemId)((int)ItemId.Cap + i), "recovered equipment " + i);
        Check(torch.Id == id && torch.PackCount == 0 && torch.Held == ItemId.Torch &&
            torch.Loose.Equals(Bottom) && torch.RemainingTicks == 18 * Minute, "18 minutes after restart");
        Balance(s, 1);
        var copy = s.Copy();
        Check(copy.Recover(id, true) == 1 && copy.Deaths.Count == 0, "copy can finish recovery");
        Check(!s.AdvanceRecovery(0) && !s.AdvanceRecovery(-1) &&
            s.Deaths.Single().RemainingTicks == 18 * Minute, "no active ticks and isolated copy");
        Check(!s.AdvanceRecovery(5 * Minute) && s.Die(Land, Nearby, false, false) && s.Respawn(), "second life");
        s = Restart(s, path);
        var second = s.Deaths.Single(d => d.Id != id);
        Check(s.Deaths.Single(d => d.Id == id).RemainingTicks == 13 * Minute &&
            second.RemainingTicks == 30 * Minute && !second.Water && second.Pack.Equals(Land) &&
            second.Held == ItemId.Empty && second.HeldCount == 0 && second.PackCount == 24,
            "13 and 30 minutes with independent markers");
        Balance(s, 2);
        Check(!s.AdvanceRecovery(13 * Minute - 1) && s.Deaths.Count == 2 &&
            s.AdvanceRecovery(1) && s.Recover(id, true) == 0, "expire original torch at exact tick");
        s = Restart(s, path);
        var last = s.Deaths.Single();
        Check(last.Id == second.Id && last.RemainingTicks == 17 * Minute &&
            s.Recover(last.Id, false) == 24 && s.Deaths.Count == 0, "17 minutes on second backpack only");
        Balance(Restart(s, path), 2, expiredTorches: 1);
    }

    static void Backpack(string path)
    {
        // Five cloth in a non-default slot, more cloth on the body and in
        // hand, two wood stacks at opposite ends and empty slots in between.
        var kit = new InventoryState { Selected = 2 };
        Check(kit.Move(Chest + 7, Bag - 1, 1) == 1 && kit.Move(Chest + 6, Bag - 2, 1) == 1 &&
            kit.Move(Chest + 11, Bag + 5, 5) == 5 && kit.Move(Ground + 2, Main, 2) == 2 &&
            kit.Move(Ground + 2, Belt + 2, 1) == 1 && kit.Move(Ground, Bag, 4) == 4 &&
            kit.Move(Ground, Chest - 1, 1) == 1, "pack layout setup");
        foreach (bool water in new[] { false, true })
        {
            var s = kit.Copy();
            Check(s.Die(water ? Surface : Land, water ? Bottom : Nearby, water, true), "death with pack");
            s = Restart(s.Copy(), path);
            var d = s.Deaths.Single();
            Check(d.Count(ItemId.Cloth) == 7 && d.Held == ItemId.Cloth && d.HeldCount == 1 &&
                d.PackCount == 16 && s.Respawn(), "one accounting entry per unit");
            var branch = s.Copy();
            Check(branch.Recover(d.Id, water) == (water ? 1 : 16), "first pickup");
            Check(s.Deaths.Single().PackCount == 16 && !s.HasPack, "original snapshot isolated");
            branch = Restart(branch, path);
            Check(branch.Recover(d.Id, !water) == (water ? 16 : 1) && branch.Deaths.Count == 0,
                "second pickup after restart");
            branch = Restart(branch, path);
            for (int i = Bag - 2; i < Chest; i++)
                Check(branch.Item(i) == kit.Item(i) && branch.Count(i) == kit.Count(i),
                    "boots, equipped pack and original backpack slot " + i);
            Balance(branch, 1);
        }

        // A layout in the middle of a list must not consume the next record.
        var pending = kit.Copy();
        Check(pending.Die(Land, Nearby, false, true) && pending.Respawn() &&
            pending.Die(Surface, Bottom, true, true), "two pending sites");
        pending = Restart(pending, path);
        Check(pending.Deaths.Count == 2 && pending.Deaths[1].Water && pending.Respawn() &&
            pending.Recover(1, false) == 16 && pending.Count(Bag + 5) == 5, "independent layouts and deadlines");
        Balance(pending, 2);
    }

    static void FullBackpack(string path)
    {
        var s = new InventoryState { Selected = 1 };
        Check(s.Move(Chest + 7, Bag - 1, 1) == 1, "wear empty backpack");
        for (int i = Bag; i < Chest; i++) Check(s.Move(Ground, i, 1) == 1, "one wood per slot");
        var tight = s.Copy();
        Check(tight.Move(Ground, Main, 1) == 1 && tight.Move(Chest, Main + 1, 5) == 5 &&
            tight.Die(Land, Nearby, false, true) && tight.Respawn(), "two types compete for last slot");
        for (int i = Main; i < Gear - 2; i++)
            if (i != Belt && i != Belt + 1)
                Check(tight.Move(i < 12 ? Ground + 1 : i < 22 ? Chest + 10 : Ground + 2, i, 1) == 1,
                    "leave room for tool and scrap");
        Check(tight.Recover(1, false) == 20 && tight.Count(Bag) == 2 &&
            tight.Deaths.Single().PackCount == 0, "merge wood to leave the final slot for scrap");
        Balance(Restart(tight, path), 1);
        Check(s.Die(Land, Nearby, false, true) && s.Respawn(), "death with full backpack");
        for (int i = Main; i < Gear; i++)
            if (i != Belt && i != Belt + 1)
                Check(s.Move(i < 12 ? Ground + 1 : i < 22 ? Chest + 10 : Ground + 2, i, 1) == 1,
                    "fill main and belt " + i);
        Check(!s.AdvanceRecovery(121) && s.Recover(1, false) == 13 && s.Recover(1, false) == 0,
            "wear pack and recover only contents when body is full");
        s = Restart(s, path);
        var d = s.Deaths.Single();
        Check(d.RemainingTicks == RecoveryTicks - 121 && d.PackCount == 1 && d.HeldCount == 1 &&
            d.Count(ItemId.StoneTool) == 1, "overflow remains on original deadline");
        for (int i = Bag; i < Chest; i++)
            Check(s.Item(i) == ItemId.Wood && s.Count(i) == 1, "split stack in full backpack " + i);
        Check(s.Move(0, 1, 1) == 1 && s.Move(2, 1, 1) == 1 &&
            s.Recover(1, false) == 1 && s.Recover(1, true) == 1 && s.Deaths.Count == 0, "finish partial pickup");
        Balance(Restart(s, path), 1);
    }

    static void BackpackFormat(string path)
    {
        var s = new InventoryState { Selected = 1 };
        Check(s.Move(Chest + 7, Bag - 1, 1) == 1 && s.Move(Chest + 11, Bag, 5) == 5 &&
            s.Die(Land, Nearby, false, true), "record for layout checks");
        s.Save(path);
        byte[] good = File.ReadAllBytes(path);
        const int record = 161 + 4 + 1 + 13 * 4 + 4, worn = record + 35, layout = record + 49;
        Check(good[4] == 3 && good[worn] == 0xc0 && good.Length == layout + 24 + 32, "extended v3 record");

        // The previous v3 format knew the totals but not which slots were in
        // the equipped pack. Preserve it in the backup and recover exactly once.
        byte[] legacy = good[..(layout + 32)];
        legacy[worn] = 0x40;
        BuildProbe.Seal(legacy);
        File.WriteAllBytes(path, legacy);
        var old = LoadTrial(path);
        Check(old.Dead && old.Respawn() && old.Recover(1, false) == 7 && old.HasPack &&
            old.Recover(1, true) == 1 && old.Deaths.Count == 0, "aggregate-only v3 fallback");
        Balance(Restart(old, path), 1);
        Check(File.ReadAllBytes(path + ".bak").SequenceEqual(legacy), "legacy backup intact");

        void Reject(string label, Action<byte[]> edit)
        {
            var invalid = (byte[])good.Clone();
            edit(invalid);
            BuildProbe.Seal(invalid);
            File.WriteAllBytes(path, invalid);
            InventoryProbe.MustReject(() => LoadTrial(path), label);
        }
        Reject("layout without equipped pack", b => b[worn] = 0x80);
        Reject("trailing layout without flag", b => b[worn] = 0x40);
        Reject("nested pack", b => { b[layout] = (byte)ItemId.Pack; b[layout + 1] = 1; });
        Reject("invalid layout item", b => b[layout] = 255);
        Reject("nonempty layout slot with no units", b => b[layout + 1] = 0);
        Reject("empty layout slot with units", b => b[layout + 3] = 1);
        Reject("split slots exceed totals", b => { b[layout + 2] = (byte)ItemId.Cloth; b[layout + 3] = 1; });
        Reject("overfull slot", b => b[layout + 1] = 11);
        Reject("too many units outside backpack", b =>
        {
            // Keep total units balanced by accounting for 30 previous
            // respawns, each supplying a tool and a now-expired torch.
            b[161] = 31;
            b[166 + 4] = 30;
            b[record + 36] = 31;
        });
        File.WriteAllBytes(path, good);
        Check(s.Respawn() && s.Die(Surface, Bottom, true, true), "second death without pack");
        s.Save(path);
        good = File.ReadAllBytes(path);
        Reject("two records claim one layout", b => b[worn + 49 + 24] |= 0x80);
    }

    static void Hands(string path)
    {
        foreach (bool holding in new[] { false, true })
        {
            var s = new InventoryState { Selected = holding ? 5 : 1 };
            Check(s.Die(Land, Nearby, false, holding), "empty or lowered hand");
            var d = s.Deaths.Single();
            Check(d.Held == ItemId.Empty && d.HeldCount == 0 && d.PackCount == 2 && s.Respawn() &&
                s.Recover(d.Id, true) == 0 && s.Recover(d.Id, false) == 2 && s.Deaths.Count == 0,
                "no loose item from empty slot or inactive torch");
            Balance(s, 1);
        }
        var land = new InventoryState { Selected = 2 };
        Check(!land.Die(new RecoveryPoint(float.NaN, 3, -220), Nearby, false, true) &&
            !land.Dead && land.Deaths.Count == 0, "reject invalid drop position without losing the kit");
        Balance(land, 0);
        Check(land.Move(Chest, Belt + 2, 5) == 5 && land.Die(Land, Nearby, false, true) && land.Respawn(),
            "land death holding a stack");
        var drop = land.Deaths.Single();
        Check(!drop.Water && drop.Pack.Equals(Land) && drop.Loose.Equals(Nearby) &&
            drop.Held == ItemId.Scrap && drop.HeldCount == 5 && drop.Count(ItemId.Scrap) == 0 &&
            land.Recover(drop.Id, true) == 5 && land.Recover(drop.Id, true) == 0, "loose stack first");
        land = Restart(land, path);
        Check(land.Deaths.Single().PackCount == 2 && land.Recover(drop.Id, false) == 2 &&
            land.Deaths.Count == 0, "pack remains until claimed");
        Balance(land, 1);
    }

    static void Overflow(string path)
    {
        var s = new InventoryState { Selected = 1 };
        Check(s.Move(Chest, Main, 5) == 5 && s.Die(Land, Nearby, false, true) && s.Respawn(),
            "pack has five scrap and one tool, torch loose");
        int id = s.Deaths.Single().Id;
        Check(s.Move(Chest + 8, Main, 8) == 8, "space for two scrap");
        for (int slot = 1; slot < Gear; slot++)
            if (slot != Belt && slot != Belt + 1)
                Check(s.Move(slot <= 18 ? Ground : Ground + 1, slot, 1) == 1, "fill carried slot " + slot);
        Check(!s.AdvanceRecovery(91) && s.Recover(id, true) == 0 && s.Recover(id, false) == 2 &&
            s.Recover(id, false) == 0, "full inventory refuses loose torch and accepts only two scrap");
        s = Restart(s, path);
        var d = s.Deaths.Single();
        Check(d.Id == id && d.RemainingTicks == 30 * Minute - 91 && d.Pack.Equals(Land) &&
            d.Count(ItemId.Scrap) == 3 && d.PackCount == 4 && d.HeldCount == 1 && s.Count(Main) == 10,
            "partial recovery survives restart at original deadline");
        Balance(s, 1);
        var expired = s.Copy();
        Check(expired.AdvanceRecovery(d.RemainingTicks) && expired.Deaths.Count == 0 &&
            Restart(expired, path).Count(Main) == 10, "expiry removes only unclaimed units");
        s.Sort();
        Check(s.Recover(id, false) == 4 && s.Recover(id, true) == 1 &&
            s.Recover(id, false) == 0 && s.Deaths.Count == 0, "finish both drops after making space");
        Balance(Restart(s, path), 1);
    }

    // Encode B2 independently of the current writer. Two wood paid for a
    // foundation and chest, and four stone moved from the beach into that chest.
    static byte[] V2(byte[] legacy)
    {
        var data = new byte[161 + 2 * 6 + 32];
        Array.Copy(legacy, data, 8 + End * 2);
        data[4] = 2;
        data[9] = 16;
        data[9 + 2 * (Ground + 1)] = 8;
        data[8 + 2 * End] = (byte)ItemId.Stone;
        data[9 + 2 * End] = 4;
        data[160] = 2;
        data[161] = (byte)Part.Foundation;
        data[167] = (byte)Part.Chest;
        BuildProbe.Seal(data);
        return data;
    }

    static void Migration(string folder)
    {
        Directory.CreateDirectory(folder);
        string path = Path.Combine(folder, "seed-1701.v3");
        string v1 = Path.ChangeExtension(path, ".v1"), v2 = Path.ChangeExtension(path, ".v2");
        byte[] legacy = BuildProbe.Legacy(), prior = V2(legacy);
        File.WriteAllBytes(v1, legacy);
        File.WriteAllBytes(v2, prior[..^1]);
        InventoryProbe.MustReject(() => LoadTrial(path), "bad v2 with valid v1");
        var duplicated = (byte[])prior.Clone();
        duplicated[9 + 2 * End]++;
        BuildProbe.Seal(duplicated);
        File.WriteAllBytes(v2, duplicated);
        InventoryProbe.MustReject(() => LoadTrial(path), "duplicated home storage during v2 import");
        File.WriteAllBytes(v2, prior);
        var s = LoadTrial(path);
        Check(!File.Exists(path) && s.Selected == 1 && !s.Dead && s.Deaths.Count == 0 &&
            !s.Roll.HasValue && !s.Bed.HasValue && s.Plan.Pieces.Count == 2 && s.Count(Main) == 16,
            "v2 imported in memory before v1");
        InventoryProbe.MustReject(() => s.Save(v2), "overwrite original v2");
        InventoryProbe.MustReject(() => s.Save(v1), "overwrite original v1");
        s.UseHome(true);
        var empty = s.Copy();
        Check(empty.Quick(Main, true) == 16 && empty.Quick(Belt, true) == 1 &&
            empty.Quick(Belt + 1, true) == 1 && empty.Die(Land, Nearby, false, false) &&
            empty.Dead && empty.Deaths.Count == 0 && empty.Respawn(), "no marker for an empty inventory");
        Check(s.Count(Chest) == 4 && s.Die(Surface, Bottom, true, true), "die with home chest open");
        s = Restart(s, path);
        Check(s.Dead && s.Count(Chest) == 5 && s.Item(Chest) == ItemId.Scrap &&
            s.Deaths.Single().PackCount == 17 && s.Respawn(), "beach storage stays outside backpack");
        s.UseHome(true);
        Check(s.Item(Chest) == ItemId.Stone && s.Count(Chest) == 4 && s.Plan.Pieces.Count == 2,
            "home and stored supplies survived migration, death and restart");
        s.UseHome(false);
        s.Save(path);
        byte[] good = File.ReadAllBytes(path), backup = File.ReadAllBytes(path + ".bak");
        Check(good[4] == 3 && Load(path + ".bak").Dead, "previous respawn choice in backup");
        var invalidSpawn = s.Copy();
        invalidSpawn.Roll = new RecoveryPoint(120, 3, 1);
        InventoryProbe.MustReject(() => invalidSpawn.Save(path), "sleeping bag beyond island");
        Check(File.ReadAllBytes(path).SequenceEqual(good), "invalid respawn point left the snapshot intact");

        // Re-seal each malformed death so that the reader must check its meaning.
        // The two-piece plan is followed by sequence, flags, no spawn points,
        // thirteen expiry counters and one record count.
        const int flags = 161 + 2 * 6 + 4, record = flags + 1 + 13 * 4 + 4;
        void Reject(string label, Action<byte[]> edit)
        {
            var invalid = (byte[])good.Clone();
            edit(invalid);
            BuildProbe.Seal(invalid);
            File.WriteAllBytes(path, invalid);
            InventoryProbe.MustReject(() => LoadTrial(path), label + " with legacy files present");
            InventoryProbe.MustReject(() => s.Save(path), "overwrite after " + label);
            Check(File.ReadAllBytes(path).SequenceEqual(invalid) && File.ReadAllBytes(path + ".bak").SequenceEqual(backup),
                "corrupt save and backup preserved");
        }
        Reject("unknown recovery flag", b => b[flags] = 8);
        Reject("oversized marker count", b => BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(record - 4), int.MaxValue));
        Reject("expired marker", b => BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(record + 4), 0));
        Reject("extended timer", b => BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(record + 4), 30 * Minute + 1));
        Reject("unknown water flag", b => b[record + 8] = 2);
        Reject("invalid location", b => BinaryPrimitives.WriteSingleLittleEndian(b.AsSpan(record + 9), float.NaN));
        Reject("missing held torch", b => b[record + 34] = 0);
        Reject("worn cap missing from backpack", b => b[record + 35] = 1);
        Reject("duplicated pack wood", b => b[record + 36 + (int)ItemId.Wood - 1]++);
        Check(File.ReadAllBytes(v1).SequenceEqual(legacy) && File.ReadAllBytes(v2).SequenceEqual(prior),
            "original B1 and B2 files untouched");
    }

    public static void Run(string folder)
    {
        Harbour(Path.Combine(folder, "harbour.v3"));
        Backpack(Path.Combine(folder, "pack.v3"));
        FullBackpack(Path.Combine(folder, "full-pack.v3"));
        BackpackFormat(Path.Combine(folder, "pack-format.v3"));
        Hands(Path.Combine(folder, "hands.v3"));
        Overflow(Path.Combine(folder, "overflow.v3"));
        Migration(Path.Combine(folder, "migration"));
        Console.WriteLine("CSHARP_RECOVERY_OK");
    }
}
