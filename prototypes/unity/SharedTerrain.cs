using System;
using UnityEngine;

namespace Skifia.Prototypes
{
    // Seed 1701. Source columns run east and rows south from the northwest corner.
    public sealed class SharedTerrain
    {
        public const int Side = 513;
        public const float ExtentM = 1500f;
        public const float StepM = ExtentM / (Side - 1);
        public static readonly Vector3 Origin = new Vector3(0f, -32f, -ExtentM);
        public static readonly Vector3 Size = new Vector3(ExtentM, 65535f / 256f, ExtentM);

        // Unity terrain arrays start in the southwest. Keep both grids in lockstep.
        public float[,] Heights { get; } = new float[Side, Side];
        public byte[,] Biomes { get; } = new byte[Side, Side];

        private SharedTerrain() { }

        public static SharedTerrain Decode(byte[] heightBytes, byte[] biomeBytes)
        {
            if (heightBytes?.Length != Side * Side * 2 || biomeBytes?.Length != Side * Side)
                throw new ArgumentException("Expected a 513-square R16 height grid and R8 biome grid.");

            var field = new SharedTerrain();
            for (int row = 0; row < Side; row++)
            {
                int z = Side - 1 - row;
                for (int x = 0; x < Side; x++)
                {
                    int i = row * Side + x;
                    int code = heightBytes[2 * i] | (heightBytes[2 * i + 1] << 8);
                    byte kind = biomeBytes[i];
                    bool water = kind == 0 || kind == 7;
                    if (kind > 7 || water != (code <= 8192))
                        throw new ArgumentException($"Invalid biome or waterline at sample {i}.");
                    field.Heights[z, x] = code / 65535f;
                    field.Biomes[z, x] = kind;
                }
            }
            return field;
        }

        // Both helpers take source indices. South is negative world Z.
        public Vector3 Vertex(int column, int row)
        {
            float height = Origin.y + Heights[Side - 1 - row, column] * Size.y;
            return new Vector3(column * StepM, height, -row * StepM);
        }

        public byte BiomeId(int column, int row) => Biomes[Side - 1 - row, column];

        // Use this data for both Terrain and TerrainCollider at Origin with unit scale.
        public TerrainData CreateTerrainData()
        {
            var data = new TerrainData { heightmapResolution = Side, size = Size };
            data.SetHeights(0, 0, Heights);
            return data;
        }
    }
}
