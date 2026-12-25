using System;
using System.Collections.Generic;
using System.IO;

namespace Skifia.Prototypes
{
    // Part and Grade are stored as bytes. Keep their order stable.
    public enum Part : byte { Foundation, Pillar, Balcony, Wall, Door, Rail, Stairs, Floor, Roof, Chest }
    public enum Grade : byte { Twig, Wood, Stone, Sheet, HQM }
    public enum BuildError
    {
        None, Outside, Occupied, Unsupported, Limit, Dependent, MaxGrade, WrongTarget,
        Shortage, Loaded, Obstructed, TooFar, SaveFailed, NoRoom
    }

    public readonly struct Piece
    {
        public readonly Part Kind;
        public readonly int X, Z, Turn;
        public readonly Grade Tier;
        public readonly bool Open;

        public Piece(Part kind, int x, int z, int turn = 0, Grade tier = Grade.Twig, bool open = false)
        {
            Kind = kind;
            X = x;
            Z = z;
            Turn = turn;
            Tier = tier;
            Open = open;
        }
    }

    // The beach plot is a 4 x 3 grid of three-metre bays. Cell and edge ownership
    // determine all connections, so unloaded structures need no physics simulation.
    public sealed class BuildPlan
    {
        public const int Limit = 64;
        public const int MaxBytes = 1 + 6 * Limit;
        const int MinX = -2, MinZ = -1, Width = 4, Depth = 3, Cells = Width * Depth;
        readonly List<Piece> parts;
        readonly int[] strength = new int[Cells];
        public IReadOnlyList<Piece> Pieces { get; }

        public BuildPlan() : this(8) { }

        BuildPlan(int capacity)
        {
            parts = new List<Piece>(capacity);
            Pieces = parts.AsReadOnly();
        }

        public BuildPlan Copy()
        {
            var copy = new BuildPlan(Math.Min(Limit, parts.Count + 1));
            copy.parts.AddRange(parts);
            strength.CopyTo(copy.strength, 0);
            return copy;
        }

        public static bool InBounds(int x, int z) =>
            x >= MinX && x < MinX + Width && z >= MinZ && z < MinZ + Depth;

        static int CellOf(Piece p) => (p.Z - MinZ) * Width + p.X - MinX;

        // Clockwise from north (+Z). Never wrap an east/west edge to the next row.
        static int Neighbour(int cell, int turn) => turn switch
        {
            0 when cell < Cells - Width => cell + Width,
            1 when cell % Width != Width - 1 => cell + 1,
            2 when cell >= Width => cell - Width,
            3 when cell % Width != 0 => cell - 1,
            _ => -1
        };

        public BuildError Place(Piece piece)
        {
            if (parts.Count >= Limit) return BuildError.Limit;
            if (piece.Tier != Grade.Twig || piece.Open) return BuildError.WrongTarget;
            parts.Add(piece);
            BuildError error = Evaluate();
            if (error != BuildError.None) parts.RemoveAt(parts.Count - 1);
            return error;
        }

        public BuildError Remove(int index)
        {
            if (index < 0 || index >= parts.Count) return BuildError.WrongTarget;
            Piece piece = parts[index];
            parts.RemoveAt(index);
            if (Evaluate() == BuildError.None) return BuildError.None;
            parts.Insert(index, piece);
            return BuildError.Dependent;
        }

        public BuildError Upgrade(int index)
        {
            if (index < 0 || index >= parts.Count) return BuildError.WrongTarget;
            Piece p = parts[index];
            if (p.Tier == Grade.HQM) return BuildError.MaxGrade;
            parts[index] = new Piece(p.Kind, p.X, p.Z, p.Turn, p.Tier + 1, p.Open);
            return BuildError.None;
        }

        public BuildError Toggle(int index)
        {
            if (index < 0 || index >= parts.Count || parts[index].Kind != Part.Door)
                return BuildError.WrongTarget;
            Piece p = parts[index];
            parts[index] = new Piece(p.Kind, p.X, p.Z, p.Turn, p.Tier, !p.Open);
            return BuildError.None;
        }

        // Percentages describe the load path. Grade and door swing leave
        // that path unchanged. The weakest landing limits a stair flight.
        public int Stability(int index)
        {
            if (index < 0 || index >= parts.Count) return 0;
            Piece p = parts[index];
            int cell = CellOf(p);
            int deck = strength[cell];
            return p.Kind switch
            {
                Part.Foundation or Part.Pillar => 100,
                Part.Wall or Part.Door or Part.Rail => deck - 8,
                Part.Floor or Part.Roof => deck - 16,
                Part.Stairs => Math.Min(deck, strength[Neighbour(cell, p.Turn)] - 16),
                _ => deck
            };
        }

        struct Bay
        {
            public bool Foundation, Pillar, Balcony, Stairs, Chest, Floor, Roof;
            public int Frames, Edges, Strength;
        }

        // Rebuild after a topology change or load. Validate all occupancy first,
        // independently of save order. Only publish scores on complete success.
        BuildError Evaluate()
        {
            Span<Bay> bays = stackalloc Bay[Cells];
            bays.Clear();
            bool hasChest = false;
            foreach (Piece p in parts)
            {
                if (!InBounds(p.X, p.Z)) return BuildError.Outside;
                if (p.Turn < 0 || p.Turn > 3 || p.Tier > Grade.HQM || (p.Open && p.Kind != Part.Door))
                    return BuildError.WrongTarget;
                int cell = CellOf(p);
                ref Bay bay = ref bays[cell];
                switch (p.Kind)
                {
                    case Part.Foundation:
                        if (bay.Foundation || bay.Pillar || bay.Balcony) return BuildError.Occupied;
                        bay.Foundation = true;
                        break;
                    case Part.Pillar:
                        if (bay.Foundation || bay.Pillar) return BuildError.Occupied;
                        bay.Pillar = true;
                        break;
                    case Part.Balcony:
                        if (bay.Foundation || bay.Balcony) return BuildError.Occupied;
                        bay.Balcony = true;
                        break;
                    case Part.Wall:
                    case Part.Door:
                    case Part.Rail:
                        int edge = 1 << p.Turn;
                        if ((bay.Edges & edge) != 0) return BuildError.Occupied;
                        bay.Edges |= edge;
                        int other = Neighbour(cell, p.Turn);
                        if (other >= 0) bays[other].Edges |= 1 << (p.Turn ^ 2);
                        // Only the owning cell receives support from this frame.
                        if (p.Kind != Part.Rail) bay.Frames++;
                        break;
                    case Part.Stairs:
                        if (bay.Stairs || bay.Chest || bay.Floor || bay.Roof) return BuildError.Occupied;
                        bay.Stairs = true;
                        break;
                    case Part.Floor:
                    case Part.Roof:
                        if (bay.Floor || bay.Roof || bay.Stairs) return BuildError.Occupied;
                        bay.Floor = p.Kind == Part.Floor;
                        bay.Roof = p.Kind == Part.Roof;
                        break;
                    case Part.Chest:
                        if (hasChest || bay.Stairs) return BuildError.Occupied;
                        hasChest = bay.Chest = true;
                        break;
                    default:
                        return BuildError.WrongTarget;
                }
            }

            // Multi-source breadth-first search. A loop of balconies cannot
            // support itself. Every link needs a pile and a path to a foundation.
            Span<int> queue = stackalloc int[Cells];
            int count = 0;
            for (int i = 0; i < Cells; i++)
            {
                if (!bays[i].Foundation) continue;
                bays[i].Strength = 100;
                queue[count++] = i;
            }
            for (int cursor = 0; cursor < count; cursor++)
            {
                int cell = queue[cursor];
                for (int side = 0; side < 4; side++)
                {
                    int next = Neighbour(cell, side);
                    if (next < 0 || !bays[next].Balcony || !bays[next].Pillar || bays[next].Strength != 0)
                        continue;
                    bays[next].Strength = bays[cell].Strength - 6;
                    queue[count++] = next;
                }
            }
            foreach (Piece p in parts)
            {
                int cell = CellOf(p);
                ref Bay bay = ref bays[cell];
                if (p.Kind != Part.Pillar && bay.Strength == 0) return BuildError.Unsupported;
                if ((bay.Roof || bay.Floor) && bay.Frames < 2) return BuildError.Unsupported;
                if (p.Kind != Part.Stairs) continue;
                int landing = Neighbour(cell, p.Turn);
                if (landing < 0) return BuildError.Outside;
                if ((bay.Edges & ((1 << p.Turn) | (1 << (p.Turn ^ 2)))) != 0)
                    return BuildError.Obstructed;
                if (!bays[landing].Floor) return BuildError.Unsupported;
            }
            for (int i = 0; i < Cells; i++) strength[i] = bays[i].Strength;
            return BuildError.None;
        }

        // Version and checksum belong to the enclosing inventory snapshot.
        // One count byte followed by six bytes per piece, in placement order.
        public void Write(BinaryWriter writer)
        {
            writer.Write((byte)parts.Count);
            foreach (Piece p in parts)
            {
                writer.Write((byte)p.Kind);
                writer.Write((sbyte)p.X);
                writer.Write((sbyte)p.Z);
                writer.Write((byte)p.Turn);
                writer.Write((byte)p.Tier);
                writer.Write((byte)(p.Open ? 1 : 0));
            }
        }

        public static BuildPlan Read(BinaryReader reader)
        {
            try
            {
                int count = reader.ReadByte();
                if (count > Limit) throw new InvalidDataException("Too many building pieces");
                var plan = new BuildPlan(count);
                for (int i = 0; i < count; i++)
                {
                    var kind = (Part)reader.ReadByte();
                    int x = reader.ReadSByte(), z = reader.ReadSByte(), turn = reader.ReadByte();
                    var tier = (Grade)reader.ReadByte();
                    int open = reader.ReadByte();
                    if (open > 1) throw new InvalidDataException("Invalid door flag");
                    plan.parts.Add(new Piece(kind, x, z, turn, tier, open == 1));
                }
                BuildError error = plan.Evaluate();
                if (error != BuildError.None) throw new InvalidDataException("Invalid building plan: " + error);
                return plan;
            }
            catch (EndOfStreamException e)
            {
                throw new InvalidDataException("Truncated building plan", e);
            }
        }
    }
}
