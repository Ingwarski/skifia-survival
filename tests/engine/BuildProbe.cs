using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Skifia.Prototypes;
using static Skifia.Prototypes.InventoryState;

// Pure simulation and snapshot checks. The exported player separately tests the scene.
internal static class BuildProbe
{
    static void Check(bool condition, string context)
    {
        if (!condition) throw new InvalidOperationException("Construction: " + context);
    }

    static void Expect(BuildError actual, BuildError wanted, string context) =>
        Check(actual == wanted, $"{context} expected {wanted}, got {actual}");

    static void Add(BuildPlan plan, Part kind, int x, int z, int turn = 0) =>
        Expect(plan.Place(new Piece(kind, x, z, turn)), BuildError.None, $"place {kind} at {x},{z}");

    static void Supports()
    {
        var p = new BuildPlan();
        Expect(p.Place(new Piece(Part.Foundation, -3, 0)), BuildError.Outside, "plot boundary");
        Expect(p.Place(new Piece(Part.Foundation, 0, 0, 0, Grade.HQM)), BuildError.WrongTarget, "free upgrade");
        Add(p, Part.Foundation, -2, 0);
        Add(p, Part.Pillar, 1, -1);
        Expect(p.Place(new Piece(Part.Balcony, 1, -1)), BuildError.Unsupported, "no wrapping across rows");
        Add(p, Part.Pillar, -1, 0);
        Add(p, Part.Balcony, -1, 0);
        Add(p, Part.Pillar, 0, 0);
        Add(p, Part.Balcony, 0, 0);
        int near = p.Stability(3), far = p.Stability(5);
        Check(near < 100 && far > 0 && far < near, "support falls with distance");
        Expect(p.Remove(0), BuildError.Dependent, "only anchor");
        Check(p.Stability(3) == near && p.Stability(5) == far, "rejected removal preserves scores");
        var alternate = p.Copy();
        Add(alternate, Part.Foundation, 1, 0);
        Check(alternate.Stability(5) == near, "shorter support path");
        Expect(alternate.Remove(0), BuildError.None, "spare anchor");
        Check(alternate.Stability(2) == far && alternate.Stability(4) == near, "rerouted after removal");
        Check(p.Pieces[0].X == -2 && p.Stability(5) == far, "independent copies");
        Expect(alternate.Remove(5), BuildError.Dependent, "cannot sever last path");

        Add(p, Part.Pillar, -1, 1);
        Add(p, Part.Balcony, -1, 1);
        Add(p, Part.Pillar, 0, 1);
        Add(p, Part.Balcony, 0, 1);
        Expect(p.Remove(0), BuildError.Dependent, "closed balcony loop cannot support itself");
    }

    static void Edges()
    {
        var offsets = new[] { (0, 1), (1, 0), (0, -1), (-1, 0) };
        for (int turn = 0; turn < 4; turn++)
        {
            var (x, z) = offsets[turn];
            var p = new BuildPlan();
            Add(p, Part.Foundation, 0, 0);
            Add(p, Part.Foundation, x, z);
            Add(p, Part.Rail, 0, 0, turn);
            Expect(p.Place(new Piece(Part.Door, x, z, (turn + 2) % 4)), BuildError.Occupied, "reverse edge");
            Expect(p.Remove(2), BuildError.None, "free stair edge");
            Add(p, Part.Wall, x, z, (turn + 1) % 4);
            Expect(p.Place(new Piece(Part.Floor, x, z)), BuildError.Unsupported, "only one wall");
            Add(p, Part.Door, x, z, (turn + 3) % 4);
            Add(p, Part.Roof, x, z);
            Expect(p.Place(new Piece(Part.Floor, x, z)), BuildError.Occupied, "roof and floor overlap");
            Expect(p.Place(new Piece(Part.Stairs, 0, 0, turn)), BuildError.Unsupported, "roof is not a landing");
            Expect(p.Remove(4), BuildError.None, "remove roof");
            Add(p, Part.Floor, x, z);
            Add(p, Part.Stairs, 0, 0, turn);
            Expect(p.Remove(2), BuildError.Dependent, "floor needs its second wall");
            Expect(p.Remove(4), BuildError.Dependent, "stairs need their landing");
            Expect(p.Place(new Piece(Part.Chest, 0, 0)), BuildError.Occupied, "chest on stairs");
            Expect(p.Place(new Piece(Part.Wall, 0, 0, (turn + 2) % 4)), BuildError.Obstructed, "blocked foot");
            Expect(p.Place(new Piece(Part.Rail, x, z, (turn + 2) % 4)), BuildError.Obstructed, "blocked landing");
            Check(p.Pieces.Count == 6 && p.Stability(5) > 0, "stair survives rejected edits");
        }
    }

    static void Rejected(InventoryState s, Func<BuildError> edit, BuildError error, string context)
    {
        var parts = s.Plan.Pieces.ToArray();
        var scores = Enumerable.Range(0, parts.Length).Select(s.Plan.Stability).ToArray();
        var before = s.Copy();
        Expect(edit(), error, context);
        Check(parts.SequenceEqual(s.Plan.Pieces) &&
            scores.SequenceEqual(Enumerable.Range(0, parts.Length).Select(s.Plan.Stability)), context + " structure");
        Check(before.Selected == s.Selected && before.HomeActive == s.HomeActive, context + " focus");
        for (int i = 0; i < End; i++)
            Check(before.Item(i) == s.Item(i) && before.Count(i) == s.Count(i), context + " slot " + i);
        foreach (Grade tier in Enum.GetValues(typeof(Grade)))
            Check(s.Stock(tier) == before.Stock(tier), context + " stock " + tier);
    }

    static void Home(string path)
    {
        var s = new InventoryState { Selected = 1 };
        var foundation = new Piece(Part.Foundation, -1, 0);
        var balcony = new Piece(Part.Balcony, 0, 0);
        Rejected(s, () => s.Place(foundation), BuildError.Shortage, "ground and beach chest do not pay");
        Check(s.Quick(Ground, false) == 18 && s.Quick(Ground + 1, false) == 12, "carry wood and stone");
        Expect(s.Place(foundation), BuildError.None, "foundation");
        Rejected(s, () => s.Place(balcony), BuildError.Unsupported, "unsupported balcony costs nothing");
        Expect(s.Place(new Piece(Part.Pillar, 0, 0)), BuildError.None, "pile");
        Expect(s.Place(balcony), BuildError.None, "supported balcony");
        Expect(s.Place(new Piece(Part.Rail, 0, 0, 1)), BuildError.None, "railing");
        Expect(s.Place(new Piece(Part.Door, -1, 0, 1)), BuildError.None, "door");
        Expect(s.Place(new Piece(Part.Chest, -1, 0)), BuildError.None, "storage");
        Expect(s.Toggle(4), BuildError.None, "open door");
        foreach (Grade tier in new[] { Grade.Wood, Grade.Stone, Grade.Sheet, Grade.HQM })
        {
            Expect(s.Upgrade(2), BuildError.None, "upgrade balcony");
            Check(s.Plan.Pieces[2].Tier == tier, "tier progression");
        }
        Check(s.Stock(Grade.Wood) == 10 && s.Stock(Grade.Stone) == 10 &&
            s.Stock(Grade.Sheet) == 11 && s.Stock(Grade.HQM) == 5, "all tiers charged once");
        Rejected(s, () => s.Upgrade(2), BuildError.MaxGrade, "already armoured");
        Rejected(s, () => s.Remove(1), BuildError.Dependent, "load-bearing pillar");
        s.UseHome(true);
        Check(s.Count(Chest) == 0 && s.Move(1, Chest, 4) == 4, "store four stone at home");
        s.Save(path);
        var r = Load(path);
        Check(!r.HomeActive && r.Selected == 1 && r.Item(Chest) == ItemId.Scrap && r.Count(Chest) == 5,
            "beach chest remains independent");
        Check(r.Plan.Pieces.SequenceEqual(s.Plan.Pieces) && r.Plan.Pieces[4].Open &&
            r.Plan.Stability(2) == s.Plan.Stability(2) && r.Stock(Grade.HQM) == 5, "restore plan and door");
        // The plan is a graph. The deck must still resolve when the supporting
        // foundation and pillar follow it in the file.
        byte[] reversed = File.ReadAllBytes(path);
        for (int i = 0; i < 3; i++)
            for (int j = 0; j < 6; j++)
            {
                int a = 161 + i * 6 + j, b = 161 + (5 - i) * 6 + j;
                (reversed[a], reversed[b]) = (reversed[b], reversed[a]);
            }
        Seal(reversed);
        File.WriteAllBytes(path + ".reverse", reversed);
        var rebuilt = Load(path + ".reverse");
        Check(rebuilt.Plan.Pieces.SequenceEqual(r.Plan.Pieces.Reverse()) &&
            rebuilt.Plan.Stability(3) == r.Plan.Stability(2), "load independent of placement order");
        Rejected(r, () => r.Remove(5), BuildError.Loaded, "closed loaded chest");
        r.UseHome(true);
        Check(r.Item(Chest) == ItemId.Stone && r.Count(Chest) == 4 && r.Stock(Grade.Stone) == 6,
            "home chest restored and excluded from carried stock");
        Check(r.Quick(Chest, true) == 4 && r.Quick(Chest, true) == 0, "recover contents once");
        r.UseHome(false);
        for (int i = 5; i >= 0; i--) Expect(r.Remove(i), BuildError.None, "dismantle " + i);
        Check(r.Plan.Pieces.Count == 0 && r.Stock(Grade.Twig) == 18 && r.Stock(Grade.Stone) == 12 &&
            r.Stock(Grade.Sheet) == 12 && r.Stock(Grade.HQM) == 6, "refund exactly once");
        r.Save(path);
        Check(Load(path).Plan.Pieces.Count == 0 && Load(path + ".bak").Plan.Pieces.Count == 6,
            "backup covers structure and storage");
    }

    static void Shortage()
    {
        var s = new InventoryState();
        Check(s.Move(Ground, Belt + 2, 1) == 1, "carry one wood on belt");
        Expect(s.Place(new Piece(Part.Foundation, 0, 0)), BuildError.None, "spend belt wood");
        Rejected(s, () => s.Upgrade(0), BuildError.Shortage, "missing wood");
        // Fill every carried slot with other materials, then free a single slot.
        for (int i = 0; i < 28; i++)
        {
            int from = i < 12 ? Ground + 1 : i < 18 ? Ground + 2 : Chest + 10;
            Check(s.Move(from, i < Belt ? i : i + 2, 1) == 1, "fill for refund");
        }
        Rejected(s, () => s.Remove(0), BuildError.NoRoom, "no refund space");
        Check(s.Move(0, 1, 1) == 1, "free one slot");
        Expect(s.Remove(0), BuildError.None, "room for refund");
        Check(s.Stock(Grade.Twig) == 1, "refund reaches inventory");
    }

    static void MetalKit()
    {
        var s = new InventoryState();
        Check(s.Quick(Ground, false) == 18 && s.Quick(Chest + 9, true) == 9 &&
            s.Quick(Ground + 1, false) == 12 && s.Quick(Chest + 10, true) == 10, "collect building supplies");
        for (int i = 0; i < 7; i++)
        {
            Expect(s.Place(new Piece(Part.Foundation, i % 4 - 2, i / 4 - 1)), BuildError.None, "foundation");
            for (int tier = 1; tier <= 3; tier++)
                Expect(s.Upgrade(i), BuildError.None, "install through sheet metal");
            if (i < 6) Expect(s.Upgrade(i), BuildError.None, "use finite HQM");
        }
        Check(s.Stock(Grade.HQM) == 0 && s.Stock(Grade.Sheet) == 5, "kit balance");
        Rejected(s, () => s.Upgrade(6), BuildError.Shortage, "seventh HQM");
        Expect(s.Remove(0), BuildError.None, "recover HQM");
        Expect(s.Upgrade(5), BuildError.None, "reuse HQM");
        Check(s.Stock(Grade.HQM) == 0 && s.Stock(Grade.Sheet) == 6, "refunded kit counted once");
    }

    // An independent B1 fixture with the torch selected and wood already picked up.
    internal static byte[] Legacy()
    {
        var data = new byte[168];
        new byte[] { 83, 75, 73, 66, 1, 165, 6, 1, 3, 18 }.CopyTo(data, 0);
        new byte[] { 1, 1, 2, 1 }.CopyTo(data, 56);
        new byte[] { 6, 5, 7, 1, 8, 1, 9, 1, 10, 1, 11, 1, 12, 1, 13, 1,
            6, 8, 3, 9, 4, 10, 5, 5, 0, 0, 4, 12, 5, 6 }.CopyTo(data, 106);
        Seal(data);
        return data;
    }

    internal static void Seal(byte[] data)
    {
        using var hash = SHA256.Create();
        hash.ComputeHash(data, 0, data.Length - 32).CopyTo(data, data.Length - 32);
    }

    static void Migration(string folder)
    {
        string path = Path.Combine(folder, "seed-1701.v3");
        string old = Path.ChangeExtension(path, ".v1");
        byte[] legacy = Legacy();
        File.WriteAllBytes(old, legacy);
        var s = LoadTrial(path);
        Check(!File.Exists(path) && s.Count(Main) == 18 && s.Count(Ground) == 0 &&
            s.Selected == 1 && s.Plan.Pieces.Count == 0, "import legacy in memory");
        Expect(s.Place(new Piece(Part.Foundation, 0, 0)), BuildError.None, "first migrated edit");
        s.Save(path);
        Check(LoadTrial(path).Count(Main) == 17 && File.ReadAllBytes(old).SequenceEqual(legacy), "v3 takes priority");
        byte[] good = File.ReadAllBytes(path);
        Check(good[4] == 3 && good[160] == 1, "new format and piece count");
        void Reject(int offset, byte value, string label)
        {
            byte[] invalid = (byte[])good.Clone();
            invalid[offset] = value;
            Seal(invalid);
            File.WriteAllBytes(path, invalid);
            try { LoadTrial(path); }
            catch (InvalidDataException) { return; }
            throw new InvalidOperationException("Accepted invalid v3 or fell back to v1: " + label);
        }
        Reject(161, (byte)Part.Balcony, "deck without support");
        Reject(162, 2, "outside plot");
        Reject(164, 4, "bad rotation");
        Reject(165, (byte)Grade.Wood, "unpaid upgrade");
        Reject(166, 1, "open foundation");
        Reject(160, 0, "extra data after plan");
        Check(File.ReadAllBytes(old).SequenceEqual(legacy), "original v1 preserved on v3 failure");
    }

    public static void Run(string folder)
    {
        Supports();
        Edges();
        Home(Path.Combine(folder, "home.bin"));
        Shortage();
        MetalKit();
        Migration(folder);
        Console.WriteLine("CSHARP_CONSTRUCTION_OK");
    }
}
