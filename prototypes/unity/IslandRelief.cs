using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace Skifia.Prototypes
{
    // ALP1 stores quarter-cell offsets on top of the shared NE–SW triangles.
    // A block covers eight source cells. The sparse height arrays remain available
    // for movement and prop placement after the staging buffers have been released.
    internal sealed class IslandRelief
    {
        const int Side = SharedTerrain.Side;
        const int Factor = 4, Block = 8, Blocks = (Side - 1) / Block;
        const int Span = Block * Factor, Row = Span + 1, Samples = Row * Row;
        const float Step = SharedTerrain.StepM / Factor;
        readonly float[] baseGrid = new float[Side * Side];
        readonly float[][] patches = new float[Blocks * Blocks][];
        public int BlockCount { get; }

        public IslandRelief(SharedTerrain field, out Builder builder)
        {
            for (int y = 0; y < Side; ++y)
            for (int x = 0; x < Side; ++x)
                baseGrid[y * Side + x] = field.Vertex(x, y).y;

            var asset = Resources.Load<TextAsset>("Island/relief");
            if (!asset) throw new InvalidDataException("Missing alpine terrain");
            var bytes = asset.bytes;
            Resources.UnloadAsset(asset);
            const int entry = 2 + Samples * 4;
            if (bytes.Length < 6 || bytes[0] != 'A' || bytes[1] != 'L' || bytes[2] != 'P' || bytes[3] != '1')
                throw new InvalidDataException("Expected ALP1");
            BlockCount = bytes[4] | bytes[5] << 8;
            if (BlockCount < 1 || BlockCount > patches.Length || bytes.Length != 6 + entry * BlockCount)
                throw new InvalidDataException("Incomplete alpine terrain");
            var paint = new ushort[patches.Length][];
            int pos = 6;
            for (int b = 0; b < BlockCount; ++b)
            {
                int col = bytes[pos++], row = bytes[pos++], block = row * Blocks + col;
                if (col >= Blocks || row >= Blocks || patches[block] != null)
                    throw new InvalidDataException("Invalid alpine block");
                var patch = patches[block] = new float[Samples];
                var cover = paint[block] = new ushort[Samples];
                for (int i = 0; i < Samples; ++i, pos += 4)
                {
                    int x = col * Span + i % Row, y = row * Span + i / Row;
                    short delta = unchecked((short)(bytes[pos] | bytes[pos + 1] << 8));
                    patch[i] = Base(x, y) + delta / 1024f;
                    cover[i] = (ushort)(bytes[pos + 2] | bytes[pos + 3] << 8);
                }
            }
            builder = new Builder(this, paint);
        }

        // Interpolate one triangle, never the bilinear surface between the four corners.
        static float Triangle(float[] data, int pitch, int x, int y, float u, float v)
        {
            int i = y * pitch + x;
            float ne = data[i + 1], sw = data[i + pitch];
            return u + v <= 1
                ? data[i] * (1 - u - v) + ne * u + sw * v
                : data[i + pitch + 1] * (u + v - 1) + ne * (1 - v) + sw * (1 - u);
        }

        float Base(int x, int y)
        {
            int col = Math.Min(x / Factor, Side - 2), row = Math.Min(y / Factor, Side - 2);
            return Triangle(baseGrid, Side, col, row, x * .25f - col, y * .25f - row);
        }

        public float HeightAt(float x, float z)
        {
            float u = Mathf.Clamp(x / Step, 0, (Side - 1) * Factor);
            float v = Mathf.Clamp(-z / Step, 0, (Side - 1) * Factor);
            int col = Math.Min((int)u, (Side - 1) * Factor - 1);
            int row = Math.Min((int)v, (Side - 1) * Factor - 1);
            var patch = patches[(row / Span) * Blocks + col / Span];
            if (patch != null)
                return Triangle(patch, Row, col % Span, row % Span, u - col, v - row);
            col /= Factor;
            row /= Factor;
            return Triangle(baseGrid, Side, col, row, u * .25f - col, v * .25f - row);
        }

        // Every exposed block edge has zero displacement, no snow and full sky
        // visibility. Either side therefore agrees at a refined/coarse boundary.
        int Lookup(int x, int y, out int index)
        {
            int bx = Math.Min(x / Span, Blocks - 1), by = Math.Min(y / Span, Blocks - 1);
            index = (y - by * Span) * Row + x - bx * Span;
            return by * Blocks + bx;
        }

        float Sample(int x, int y)
        {
            var patch = patches[Lookup(x, y, out int i)];
            return patch == null ? Base(x, y) : patch[i];
        }

        bool Fine(int x, int y) => (uint)x < Side - 1 && (uint)y < Side - 1 &&
            patches[(y / Block) * Blocks + x / Block] != null;

        // Tile-local cache indexed on the finest possible grid. Only required
        // vertices are materialised, sharing every vertex within a tile.
        public sealed class Builder
        {
            const int Cells = 64, Width = Cells * Factor + 1, Stride = Cells + 1;
            readonly IslandRelief relief;
            readonly ushort[][] paint;
            readonly int[] slots = new int[Width * Width];
            readonly List<Vector3> positions = new List<Vector3>(Width * Width);
            readonly List<Vector3> normals = new List<Vector3>(Width * Width);
            readonly List<Color32> layers = new List<Color32>(Width * Width);
            readonly List<Vector2> extras = new List<Vector2>(Width * Width);
            readonly List<Vector2> alpine = new List<Vector2>(Width * Width);
            readonly List<int> indices = new List<int>(6 * (Width - 1) * (Width - 1));
            public readonly Vector3[] BaseNormals = new Vector3[Stride * Stride];
            public readonly Color[] BaseLayers = new Color[Stride * Stride];
            public readonly Vector2[] BaseExtras = new Vector2[Stride * Stride];
            int left, top;

            public Builder(IslandRelief relief, ushort[][] paint)
            {
                this.relief = relief;
                this.paint = paint;
            }

            int Point(int x, int y)
            {
                int slot = y * Width + x;
                if (slots[slot] != 0) return slots[slot] - 1;
                int east = left * Factor + x, south = top * Factor + y;
                int block = relief.Lookup(east, south, out int sample);
                float h = relief.Sample(east, south);
                positions.Add(new Vector3(east * Step, h, -south * Step));
                ushort packed = paint[block] == null ? (ushort)0xff00 : paint[block][sample];
                alpine.Add(new Vector2((packed & 255) / 255f, (packed >> 8) / 255f));

                // Interpolate the same biome mask as the original parent triangle.
                int col = Math.Min(x / Factor, Cells - 1), row = Math.Min(y / Factor, Cells - 1);
                float u = x * .25f - col, v = y * .25f - row;
                int a = row * Stride + col, b = a + 1, c = a + Stride;
                if (u + v > 1)
                {
                    a += Stride + 1;
                    float previous = u;
                    u = 1 - v;
                    v = 1 - previous;
                }
                float w = 1 - u - v;
                layers.Add(BaseLayers[a] * w + BaseLayers[b] * u + BaseLayers[c] * v);
                extras.Add(BaseExtras[a] * w + BaseExtras[b] * u + BaseExtras[c] * v);
                Vector3 normal = BaseNormals[a] * w + BaseNormals[b] * u + BaseNormals[c] * v;
                if (h > 38f)
                {
                    // Use neighbours across tile boundaries. South in the file is -Z.
                    float dx = relief.Sample(east - 1, south) - relief.Sample(east + 1, south);
                    float dz = relief.Sample(east, south + 1) - relief.Sample(east, south - 1);
                    var gradient = new Vector3(dx, 2 * Step, dz).normalized;
                    normal = Vector3.Lerp(normal, gradient, Mathf.SmoothStep(0, 1, (h - 38f) / 12f));
                }
                normals.Add(normal.normalized);
                slots[slot] = positions.Count;
                return positions.Count - 1;
            }

            void Quad(int x, int y, int step)
            {
                int a = Point(x, y), b = Point(x + step, y);
                int c = Point(x, y + step), d = Point(x + step, y + step);
                indices.Add(a); indices.Add(b); indices.Add(c);
                indices.Add(b); indices.Add(d); indices.Add(c);
            }

            void Edge(int centre, int x, int y, int dx, int dy, bool split)
            {
                int stride = split ? 1 : Factor;
                int last = Point(x, y);
                for (int k = stride; k <= Factor; k += stride)
                {
                    int next = Point(x + dx * k, y + dy * k);
                    indices.Add(centre); indices.Add(last); indices.Add(next);
                    last = next;
                }
            }

            void Cell(int col, int row)
            {
                int x = (col - left) * Factor, y = (row - top) * Factor;
                if (relief.Fine(col, row))
                {
                    for (int j = 0; j < Factor; ++j)
                    for (int i = 0; i < Factor; ++i)
                        Quad(x + i, y + j, 1);
                    return;
                }
                bool north = relief.Fine(col, row - 1), south = relief.Fine(col, row + 1);
                bool west = relief.Fine(col - 1, row), east = relief.Fine(col + 1, row);
                if (!(north || south || west || east))
                {
                    Quad(x, y, Factor);
                    return;
                }

                // Subdivide only the edges against fine neighbours. The centre is
                // on the old NE–SW diagonal, so every fan triangle stays coplanar
                // with its original half-cell and keeps the same height queries.
                Point(x, y); // Retain the northwest vertex as the first tile sample.
                int centre = Point(x + Factor / 2, y + Factor / 2);
                Edge(centre, x, y, 1, 0, north);
                Edge(centre, x + Factor, y, 0, 1, east);
                Edge(centre, x + Factor, y + Factor, -1, 0, south);
                Edge(centre, x, y + Factor, 0, -1, west);
            }

            public Mesh Build(int col, int row)
            {
                left = col;
                top = row;
                positions.Clear();
                normals.Clear();
                layers.Clear();
                extras.Clear();
                alpine.Clear();
                indices.Clear();
                Array.Clear(slots, 0, slots.Length);
                // Keep neighbouring vertices together in the colour, depth
                // and shadow passes. A full fine row spans 257 vertices.
                // Visit one 8 x 8 source block at a time without changing
                // the diagonal, seam fans, vertex sharing or collider mesh.
                for (int by = top; by < top + Cells; by += Block)
                for (int bx = left; bx < left + Cells; bx += Block)
                for (int y = by; y < by + Block; ++y)
                for (int x = bx; x < bx + Block; ++x)
                    Cell(x, y);

                var mesh = new Mesh
                {
                    name = $"Ground_{col}_{row}",
                    indexFormat = positions.Count < 65535 ? IndexFormat.UInt16 : IndexFormat.UInt32
                };
                mesh.SetVertices(positions);
                mesh.SetNormals(normals);
                mesh.SetColors(layers);
                mesh.SetUVs(0, extras);
                mesh.SetUVs(1, alpine);
                mesh.SetTriangles(indices, 0);
                return mesh;
            }
        }
    }
}
