using System;
using UnityEngine;

namespace Skifia.Prototypes
{
    // The source grid runs east and south. All public queries take Unity world X and Z.
    public sealed class IslandLandscape
    {
        private const int Side = SharedTerrain.Side;
        private const float Pitch = SharedTerrain.StepM;
        private const int Cells = 64;
        private const int Stride = Cells + 1;

        // Meadow is the base. RGBA = sand, pine litter, rock, snow. UV = scrub, deep water.
        private static readonly Color[] Layers =
        {
            new Color(1,0,0,0), new Color(1,0,0,0), Color.clear, new Color(0,1,0,0),
            new Color(0,0,1,0), new Color(0,0,0,1), Color.clear, new Color(1,0,0,0)
        };
        private static readonly Vector2[] Extras =
        {
            Vector2.up, Vector2.zero, Vector2.zero, Vector2.zero,
            Vector2.zero, Vector2.zero, Vector2.right, Vector2.zero
        };

        private readonly SharedTerrain field;
        readonly IslandCrags crags;
        public int CragTiles => crags.Count;
        public bool IsCrag(MeshCollider solid) => crags.Contains(solid);
        public int TileCount { get; }

        public IslandLandscape(Transform root, SharedTerrain field, Vector4[] trees, Vector4[] stones)
        {
            this.field = field ?? throw new ArgumentNullException(nameof(field));
            var shader = Resources.Load<Shader>("Ground");
            if (!shader) throw new InvalidOperationException("Missing ground shader.");
            var material = new Material(shader) { name = "Island ground" };
            material.SetTexture("_Grain", Grain());
            material.SetTexture("_Contacts", Contacts(trees, stones));
            material.SetTexture("_MeadowTex", IslandSurface.Load("meadow"));
            material.SetTexture("_SandTex", IslandSurface.Load("sand"));
            material.SetTexture("_StoneTex", IslandSurface.Load("stone"));

            // Reuse one set of staging arrays for all 64 meshes. Filter only the lighting
            // heights. The render and collision surfaces both use the original vertices.
            var positions = new Vector3[Stride * Stride];
            var normals = new Vector3[positions.Length];
            var layers = new Color32[positions.Length];
            var extras = new Vector2[positions.Length];
            var indices = Indices();
            var shading = ShadingHeights();
            var slopes = new byte[Side * Side * 4];
            for (int row = 0; row < Side - 1; row += Cells)
            for (int col = 0; col < Side - 1; col += Cells)
            {
                int i = 0;
                for (int y = row; y <= row + Cells; y++)
                for (int x = col; x <= col + Cells; x++, i++)
                {
                    // Adjacent tiles use the same samples on both sides of their seam.
                    int west = Math.Max(x - 1, 0), east = Math.Min(x + 1, Side - 1);
                    int north = Math.Max(y - 1, 0), south = Math.Min(y + 1, Side - 1);
                    float dx = (shading[y, west] - shading[y, east]) / ((east - west) * Pitch);
                    float dz = (shading[south, x] - shading[north, x]) / ((south - north) * Pitch);
                    positions[i] = field.Vertex(x, y);
                    normals[i] = new Vector3(dx, 1, dz).normalized;
                    int offset = (y * Side + x) * 4;
                    slopes[offset] = (byte)Mathf.RoundToInt((normals[i].x + 1) * 127.5f);
                    slopes[offset + 1] = (byte)Mathf.RoundToInt((normals[i].z + 1) * 127.5f);
                    // Opposing samples cancel the slope of a planar hillside.
                    // Positive curvature marks hollows, negative marks exposed ridges.
                    float bowl = Bend(shading, x, y, 2);
                    float valley = Bend(shading, x, y, 11);
                    slopes[offset + 2] = Unit(1f - .34f * Mathf.Clamp01(1.7f * bowl + 1.2f * valley));
                    slopes[offset + 3] = Unit(.5f + .94f * bowl + .61f * valley);

                    // Feather only the material weights. ClassAt still reads the exact byte.
                    int k = field.BiomeId(x, y);
                    int w = field.BiomeId(west, y), e = field.BiomeId(east, y);
                    int n = field.BiomeId(x, north), s = field.BiomeId(x, south);
                    layers[i] = (Layers[k] * 4 + Layers[w] + Layers[e] + Layers[n] + Layers[s]) * .125f;
                    extras[i] = (Extras[k] * 4 + Extras[w] + Extras[e] + Extras[n] + Extras[s]) * .125f;
                }

                var mesh = new Mesh
                {
                    name = $"Ground_{col}_{row}", vertices = positions, normals = normals,
                    colors32 = layers, uv = extras, triangles = indices
                };
                var tile = new GameObject(mesh.name);
                tile.transform.SetParent(root, false);
                tile.AddComponent<MeshFilter>().sharedMesh = mesh;
                tile.AddComponent<MeshRenderer>().sharedMaterial = material;
                tile.AddComponent<MeshCollider>().sharedMesh = mesh;
                TileCount++;
            }

            var slopeMap = new Texture2D(Side, Side, TextureFormat.RGBA32, false, true)
            {
                name = "Hill normals XZ, exposure and shelter", wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            slopeMap.SetPixelData(slopes, 0);
            slopeMap.Apply(false, true);
            material.SetTexture("_Slopes", slopeMap);
            crags = new IslandCrags(root, material, this);
        }

        public int ClassAt(float x, float z)
        {
            int col = Mathf.Clamp(Mathf.FloorToInt(x / Pitch + .5f), 0, Side - 1);
            int row = Mathf.Clamp(Mathf.FloorToInt(-z / Pitch + .5f), 0, Side - 1);
            return field.BiomeId(col, row);
        }

        public float HeightAt(float x, float z)
        {
            // At the outer edges interpolate to the last vertex of the final cell.
            float u = Mathf.Clamp(x / Pitch, 0, Side - 1);
            float v = Mathf.Clamp(-z / Pitch, 0, Side - 1);
            int col = Math.Min((int)u, Side - 2), row = Math.Min((int)v, Side - 2);
            u -= col;
            v -= row;
            float ne = field.Vertex(col + 1, row).y, sw = field.Vertex(col, row + 1).y;
            if (u + v <= 1)
                return field.Vertex(col, row).y * (1 - u - v) + ne * u + sw * v;
            return field.Vertex(col + 1, row + 1).y * (u + v - 1) + ne * (1 - v) + sw * (1 - u);
        }

        private static int[] Indices()
        {
            // Clockwise seen from above, with Godot's NE–SW diagonal in every cell.
            var indices = new int[Cells * Cells * 6];
            int cursor = 0;
            for (int y = 0; y < Cells; y++)
            for (int x = 0; x < Cells; x++)
            {
                int i = y * Stride + x;
                indices[cursor++] = i;
                indices[cursor++] = i + 1;
                indices[cursor++] = i + Stride;
                indices[cursor++] = i + 1;
                indices[cursor++] = i + Stride + 1;
                indices[cursor++] = i + Stride;
            }
            return indices;
        }

        private float[,] ShadingHeights()
        {
            // A 3 × 3 binomial kernel softens the slope break at the foot of a cliff.
            var smooth = new float[Side, Side];
            float H(int x, int y) => field.Vertex(x, y).y;
            for (int y = 0; y < Side; y++)
            for (int x = 0; x < Side; x++)
            {
                if (x == 0 || y == 0 || x == Side - 1 || y == Side - 1)
                {
                    smooth[y, x] = H(x, y);
                    continue;
                }
                float edges = H(x - 1, y) + H(x + 1, y) + H(x, y - 1) + H(x, y + 1);
                float corners = H(x - 1, y - 1) + H(x + 1, y - 1) + H(x - 1, y + 1) + H(x + 1, y + 1);
                smooth[y, x] = (4 * H(x, y) + 2 * edges + corners) / 16;
            }
            return smooth;
        }

        private static byte Unit(float value) => (byte)Mathf.RoundToInt(Mathf.Clamp01(value) * 255f);

        private static float Bend(float[,] grid, int x, int y, int radius)
        {
            if (x < radius || y < radius || x + radius >= Side || y + radius >= Side) return 0;
            float around = grid[y, x - radius] + grid[y, x + radius]
                + grid[y - radius, x] + grid[y + radius, x];
            return (around - 4f * grid[y, x]) / (4f * radius * Pitch);
        }

        // The 1,800 trunks and 240 stones are static. Stamp their ground contact once
        // at startup, without an extra camera pass or a change to their colliders.
        private static Texture2D Contacts(Vector4[] trees, Vector4[] stones)
        {
            const int size = 2048;
            const float scale = size / SharedTerrain.ExtentM;
            var pixels = new byte[size * size];
            void Stamp(Vector4[] objects, float metres, float core)
            {
                foreach (Vector4 point in objects)
                {
                    float cx = point.x * scale - .5f, cy = point.y * scale - .5f;
                    float r = metres * scale * point.w * .01f;
                    int left = Mathf.Max(0, Mathf.CeilToInt(cx - r));
                    int top = Mathf.Max(0, Mathf.CeilToInt(cy - r));
                    int right = Mathf.Min(size - 1, Mathf.FloorToInt(cx + r));
                    int bottom = Mathf.Min(size - 1, Mathf.FloorToInt(cy + r));
                    for (int y = top; y <= bottom; y++)
                    for (int x = left; x <= right; x++)
                    {
                        float dx = x - cx, dy = y - cy;
                        float t = Mathf.Clamp01((1f - (dx * dx + dy * dy) / (r * r)) / (1f - core));
                        int index = y * size + x;
                        byte strength = Unit(t * t);
                        if (strength > pixels[index]) pixels[index] = strength;
                    }
                }
            }
            Stamp(trees, 2.15f, .03f);
            Stamp(stones, 2.1f, .32f);
            var map = new Texture2D(size, size, TextureFormat.R8, true, true)
            {
                name = "Tree and stone ground contact", wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Trilinear
            };
            map.SetPixelData(pixels, 0);
            map.Apply(true, true);
            return map;
        }

        private static Texture2D Grain()
        {
            const int size = 256;
            const int mask = size - 1;
            var noise = new byte[size * size];
            uint state = 1701;
            for (int i = 0; i < noise.Length; i++)
            {
                state ^= state << 13;
                state ^= state >> 17;
                state ^= state << 5;
                noise[i] = (byte)(state >> 24);
            }
            // Wrap every octave and both sides of the derivative at the tile edge.
            // Keep independent white noise in A for the broad material masks.
            int Index(int x, int y) => (y & mask) * size + (x & mask);
            float Level(int x, int y, int step)
            {
                int x0 = x & -step, y0 = y & -step;
                float u = (float)(x - x0) / step, v = (float)(y - y0) / step;
                u = u * u * (3f - 2f * u);
                v = v * v * (3f - 2f * v);
                float a = Mathf.LerpUnclamped(noise[Index(x0, y0)], noise[Index(x0 + step, y0)], u);
                float b = Mathf.LerpUnclamped(noise[Index(x0, y0 + step)], noise[Index(x0 + step, y0 + step)], u);
                return Mathf.LerpUnclamped(a, b, v) / 255f;
            }
            var bumps = new float[noise.Length];
            var packed = new Color32[noise.Length];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
                bumps[Index(x, y)] = .19f * Level(x, y, 1) + .27f * Level(x + 17, y + 31, 2)
                    + .32f * Level(x + 6, y + 83, 4) + .22f * Level(x + 29, y + 50, 8);
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float l = bumps[Index(x - 1, y)], r = bumps[Index(x + 1, y)];
                float t = bumps[Index(x, y - 1)], b = bumps[Index(x, y + 1)];
                int i = Index(x, y);
                float cavity = .25f * (t + b + l + r) - bumps[i];
                packed[i] = new Color32(Unit(.5f + (l - r) * 1.35f), Unit(.5f + (t - b) * 1.35f),
                    Unit(.5f + cavity * 3f), noise[i]);
            }
            var grain = new Texture2D(size, size, TextureFormat.RGBA32, true, true)
            {
                name = "Ground micro-normal, cavity and grain",
                wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear
            };
            grain.SetPixelData(packed, 0);
            grain.Apply(true, true);
            return grain;
        }
    }
}
