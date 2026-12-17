// Synthetic C# sampler check. Neither Unity serialization nor native play runs here.
using System;
using System.Globalization;
using System.IO;
using System.Text.Json;
using Skifia.Prototypes;

namespace UnityEngine
{
    public readonly struct Vector3
    {
        public readonly float x, y, z;
        public Vector3(float x, float y, float z) => (this.x, this.y, this.z) = (x, y, z);
    }

    // The trial uses shared triangle meshes. Never run the optional native
    // TerrainData conversion with stand-ins.
    public sealed class TerrainData
    {
        public int heightmapResolution;
        public Vector3 size;
        public void SetHeights(int x, int z, float[,] data) => throw new NotSupportedException();
    }

    internal static class JsonUtility
    {
        public static T FromJson<T>(string json) =>
            JsonSerializer.Deserialize<T>(json, new JsonSerializerOptions { IncludeFields = true })!;
    }
}

internal static class ReplayProbe
{
    static void CheckTerrain()
    {
        byte[] heights = File.ReadAllBytes("heights.r16"), biomes = File.ReadAllBytes("biomes.r8");
        var terrain = SharedTerrain.Decode(heights, biomes);
        for (int i = 0; i < 513 * 513; i++)
        {
            int x = i % 513, south = i / 513;
            var v = terrain.Vertex(x, south);
            int code = heights[2 * i] + 256 * heights[2 * i + 1];
            if (v.x != x * 2.9296875f || v.z != -south * 2.9296875f ||
                Math.Abs(v.y - (code - 8192) / 256f) > 0.0001f || terrain.BiomeId(x, south) != biomes[i])
                throw new InvalidDataException($"Grid mismatch at {x},{south}");
        }
        Console.WriteLine("CSHARP_TERRAIN_OK");
    }

    static void Main()
    {
        CheckTerrain();
        var replay = SharedReplay.Decode(File.ReadAllText("input_and_camera_replay.json"));
        int tick = 0;
        foreach (string row in File.ReadLines("reference.tsv"))
        {
            string[] cols = row.Split('\t');
            if (tick > 36000 || cols.Length != 10 || cols[0] != tick.ToString(CultureInfo.InvariantCulture))
                throw new InvalidDataException($"Invalid reference row at tick {tick}");
            var frame = replay.Sample(tick);
            if (frame.Mode != cols[1] || (frame.Action == "" ? "-" : frame.Action) != cols[2])
                throw new InvalidDataException($"Mode or action mismatch at tick {tick}");

            void Check(int column, double actual)
            {
                double expected = double.Parse(cols[column], NumberStyles.Float, CultureInfo.InvariantCulture);
                double error = actual - expected;
                if (column == 5) error = Math.IEEERemainder(error, 360);
                if (!double.IsFinite(error) || Math.Abs(error) > 0.00001)
                    throw new InvalidDataException($"Tick {tick}, column {column}: {actual} vs {expected}");
            }

            if (frame.WishVelocity.y != 0 || frame.YawDeg < 0 || frame.YawDeg >= 360 ||
                Math.Abs(frame.PitchDeg) > 90)
                throw new InvalidDataException($"Invalid motion or angle at tick {tick}");
            Check(3, frame.WishVelocity.x);
            Check(4, -frame.WishVelocity.z);
            Check(5, frame.YawDeg);
            Check(6, frame.PitchDeg);
            Check(7, frame.ViewDirection.x);
            Check(8, frame.ViewDirection.y);
            Check(9, -frame.ViewDirection.z);
            ++tick;
        }
        if (tick != 36001) throw new InvalidDataException($"Expected 36001 rows, got {tick}");
        Console.WriteLine("CSHARP_REPLAY_OK");
    }
}
