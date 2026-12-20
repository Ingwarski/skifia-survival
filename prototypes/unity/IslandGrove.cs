using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Skifia.Prototypes
{
    // Adapted from the project's Godot grove. Transform the source south axis
    // once, including the model geometry, so positive yaw remains clockwise.
    public sealed class IslandGrove
    {
        const float Side = 64f, Detail = 130f, Range = 840f, Margin = 16f;
        static readonly Color Bark = new Color(.135f, .076f, .041f, .25f);
        static readonly Color Needles = new Color(.054f, .108f, .051f);
        static readonly Color Stone = new Color(.195f, .178f, .161f, 0f);

        sealed class Cell
        {
            public Vector2 Centre;
            public readonly List<Matrix4x4> Trees = new List<Matrix4x4>();
            public readonly List<Matrix4x4> Stones = new List<Matrix4x4>();
            public int Tier;
        }

        readonly Dictionary<Vector2Int, Cell> cells = new Dictionary<Vector2Int, Cell>();
        readonly List<Cell> active = new List<Cell>();
        readonly Mesh detailed, distant, rock, hull;
        readonly IslandCover cover;
        readonly Material material;
        Vector2 focus = new Vector2(-5000, -5000);

        public int PineCount { get; }
        public int BoulderCount { get; }
        public int ActiveCells => active.Count;

        public IslandGrove(Transform root, IslandLandscape land, Vector4[] pine, Vector4[] boulder)
        {
            PineCount = pine.Length;
            BoulderCount = boulder.Length;
            detailed = Pine(true);
            distant = Pine(false);
            rock = Boulder(false);
            hull = Boulder(true);
            Place(root, land, pine, true);
            Place(root, land, boulder, false);
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;
            material = new Material(Resources.Load<Shader>("Grove")) { enableInstancing = true };
            material.SetTexture("_StoneTex", IslandSurface.Load("stone"));
            material.SetTexture("_BarkTex", IslandSurface.Load("bark"));
            cover = new IslandCover(land);
        }

        void Place(Transform root, IslandLandscape land, Vector4[] rows, bool tree)
        {
            foreach (Vector4 row in rows)
            {
                var key = new Vector2Int(Mathf.FloorToInt(row.x / Side), Mathf.FloorToInt(row.y / Side));
                if (!cells.TryGetValue(key, out Cell cell))
                {
                    cell = new Cell { Centre = new Vector2(key.x + .5f, -key.y - .5f) * Side };
                    cells.Add(key, cell);
                }
                var position = new Vector3(row.x, land.HeightAt(row.x, -row.y), -row.y);
                Quaternion rotation = Quaternion.AngleAxis(row.z, Vector3.up);
                Vector3 scale = Vector3.one * (.01f * row.w);
                (tree ? cell.Trees : cell.Stones).Add(Matrix4x4.TRS(position, rotation, scale));

                // Colliders stay resident even when a cell drops out of the draw list.
                var body = new GameObject(tree ? "Pine" : "Boulder");
                body.transform.SetParent(root, false);
                body.transform.SetPositionAndRotation(position, rotation);
                body.transform.localScale = scale;
                if (tree)
                {
                    var trunk = body.AddComponent<CapsuleCollider>();
                    trunk.radius = .22f;
                    trunk.height = 9.2f;
                    trunk.center = Vector3.up * 3.9f;
                }
                else
                {
                    var stone = body.AddComponent<MeshCollider>();
                    stone.convex = true;
                    stone.sharedMesh = hull;
                }
            }
        }

        public void UpdateFocus(Vector3 position, float seconds)
        {
            Vector2 here = new Vector2(position.x, position.z);
            if ((here - focus).sqrMagnitude >= 16f)
            {
                focus = here;
                active.Clear();
                foreach (Cell cell in cells.Values)
                {
                    float d = (here - cell.Centre).magnitude;
                    if (d >= Range + (cell.Tier > 0 ? Margin : 0f))
                    {
                        cell.Tier = 0;
                        continue;
                    }
                    cell.Tier = d < Detail + (cell.Tier == 2 ? Margin : 0f) ? 2 : 1;
                    active.Add(cell);
                }
            }
            if (material == null) return;
            material.SetFloat("_BreezeSeconds", seconds);
            var draw = new RenderParams(material) { receiveShadows = true };
            foreach (Cell cell in active)
            {
                bool close = cell.Tier == 2;
                draw.shadowCastingMode = close ? ShadowCastingMode.TwoSided : ShadowCastingMode.Off;
                if (cell.Trees.Count > 0)
                    Graphics.RenderMeshInstanced(draw, close ? detailed : distant, 0, cell.Trees);
                if (cell.Stones.Count > 0)
                    Graphics.RenderMeshInstanced(draw, rock, 0, cell.Stones);
            }
            cover.UpdateFocus(position, seconds);
        }

        static Color Shade(Color paint, float value) =>
            new Color(paint.r * value, paint.g * value, paint.b * value, paint.a);

        // Polygon rings run from east toward north. The winding is shared
        // across levels so RecalculateNormals smooths the trunk and rock.
        static void Join(PlantMesh mesh, int lower, int upper, int count)
        {
            for (int i = 0; i < count; i++)
            {
                int j = (i + 1) % count;
                mesh.Face(lower + i, lower + j, upper + j);
                mesh.Face(lower + i, upper + j, upper + i);
            }
        }

        static void Spray(PlantMesh mesh, Vector3 stem, Vector3 tip, Vector3 span, Color paint)
        {
            Vector3 lift = Vector3.up * span.magnitude;
            int a = mesh.Point(stem, Shade(paint, .51f));
            int b = mesh.Point(Vector3.Lerp(stem, tip, .46f) - lift * .34f, paint, new Vector2(.46f, 0));
            int c = mesh.Point(tip, Shade(paint, 1.32f), Vector2.right);
            int left = mesh.Point(Vector3.Lerp(stem, tip, .37f) + span - lift * .59f, paint, new Vector2(.37f, 1));
            int right = mesh.Point(Vector3.Lerp(stem, tip, .59f) - span * .86f - lift * .87f, paint, new Vector2(.59f, -1));
            mesh.Face(a, b, left);
            mesh.Face(a, right, b);
            mesh.Face(c, left, b);
            mesh.Face(c, b, right);
        }

        static Mesh Pine(bool close)
        {
            var mesh = new PlantMesh();
            int sides = close ? 10 : 5;
            int last = -1;
            var sections = new[] { new Vector2(-.7f, .42f), new Vector2(.55f, .24f),
                new Vector2(5.5f, .18f), new Vector2(13.1f, .028f) };
            foreach (Vector2 section in sections)
            {
                int ring = mesh.Count;
                for (int i = 0; i < sides; i++)
                {
                    float radius = section.y * (1f + .06f * Mathf.Sin(i * 17f));
                    mesh.Point(PlantMesh.Ray(2f * Mathf.PI * i / sides) * radius + Vector3.up * section.x, Bark);
                }
                if (last >= 0) Join(mesh, last, ring, sides);
                last = ring;
            }

            // Keep primary boughs in the same positions when the LOD changes.
            var rng = new IslandStream(1701);
            var shoots = new IslandStream(1702);
            for (int i = 0; i <= 64; i++)
            {
                float u = i / 64f;
                float angle = 2.39996f * i + rng.Range(-.39f, .39f);
                Vector3 ray = PlantMesh.Ray(angle);
                Vector3 side = Vector3.Cross(Vector3.up, ray);
                float whorl = Mathf.Sin(i * 1.12f + .46f * Mathf.Sin(i * .27f));
                float height = 2.86f + 9.62f * u + .115f * whorl + rng.Range(-.13f, .13f);
                Vector3 stem = Vector3.up * height;
                // Short old limbs below, a broad middle crown and a fine leader.
                float crown = Mathf.SmoothStep(0f, 1f, u / .28f);
                float reach = (.21f + (1.86f + .92f * crown) * Mathf.Pow(1f - u, .82f)) * rng.Range(.63f, 1.18f);
                reach *= .93f + .11f * Mathf.Sin(3f * angle + .67f * height);
                Vector3 tip = stem + ray * reach + Vector3.up * (-.58f + 1.52f * u + rng.Range(-.42f, .33f));
                float width = reach * rng.Range(.28f, .44f);
                Color paint = Shade(Needles, rng.Range(.77f, 1.13f) + .31f * u);
                Vector3 span = side * width * (close ? .41f : 1.05f);
                Spray(mesh, stem, tip, span, paint);
                if (!close) continue;
                Vector3 rib = Vector3.Lerp(stem, tip, .46f) - Vector3.up * (.34f * span.magnitude);
                for (int k = 0; k < 6; k++)
                {
                    float t = .12f + .13f * k + shoots.Range(-.05f, .05f);
                    Vector3 start = t < .46f ? Vector3.Lerp(stem, rib, t / .46f)
                        : Vector3.Lerp(rib, tip, (t - .46f) / .54f);
                    Vector3 fan = k % 2 == 0 ? side : -side;
                    Vector3 end = start + fan * width * (1.52f - t) * shoots.Range(.79f, 1.25f)
                        + (tip - stem) * Mathf.Min(1.02f - t, shoots.Range(.17f, .42f))
                        + Vector3.up * width * (shoots.Range(-1.04f, -.07f) + .96f * t);
                    Vector3 across = Vector3.Cross(Vector3.up, end - start).normalized;
                    Spray(mesh, start, end, across * width * (.41f - t * .19f), Shade(paint, .95f + .45f * t));
                }
            }
            return mesh.Bake(close ? "Pine, near" : "Pine, distant", 1.3f);
        }

        static Mesh Boulder(bool collision)
        {
            var mesh = new PlantMesh();
            var profile = new[] { new Vector2(-.94f, .87f), new Vector2(-.48f, 1.29f),
                new Vector2(.04f, 1.49f), new Vector2(.49f, 1.44f), new Vector2(.88f, 1.24f),
                new Vector2(1.21f, .94f), new Vector2(1.4f, .51f) };
            int bottom = mesh.Point(new Vector3(.07f, -1.12f, 0), Stone);
            int top = mesh.Point(new Vector3(-.32f, 1.48f, -.1f), Stone);
            int last = -1, count = collision ? 8 : 16;
            for (int level = 0; level < profile.Length; level += collision ? 2 : 1)
            {
                float h = profile[level].x, r = profile[level].y;
                int ring = mesh.Count;
                for (int i = 0; i < count; i++)
                {
                    float t = 2f * Mathf.PI * i / count + .12f * h;
                    float d = r * (1f + .082f * Mathf.Cos(3f * t + .9f * h) + .04f * Mathf.Sin(5f * t - 1.2f * h));
                    float y = h + r * (.098f * Mathf.Sin(t + .1f) + .053f * Mathf.Cos(3f * t + .67f * h));
                    mesh.Point(new Vector3(d * Mathf.Cos(t) - .21f * h, y, -.76f * d * Mathf.Sin(t) - .065f * h), Stone);
                }
                if (last >= 0) Join(mesh, last, ring, count);
                else for (int i = 0; i < count; i++) mesh.Face(bottom, ring + (i + 1) % count, ring + i);
                last = ring;
            }
            for (int i = 0; i < count; i++) mesh.Face(top, last + i, last + (i + 1) % count);
            return mesh.Bake(collision ? "Boulder, hull" : "Boulder");
        }
    }

    internal sealed class PlantMesh
    {
        readonly List<Vector3> points = new List<Vector3>();
        readonly List<Vector2> uv = new List<Vector2>();
        readonly List<Color> colors = new List<Color>();
        readonly List<int> faces = new List<int>();
        public int Count => points.Count;
        public static Vector3 Ray(float angle) => new Vector3(Mathf.Cos(angle), 0, -Mathf.Sin(angle));

        public int Point(Vector3 position, Color color, Vector2 texcoord = default)
        {
            points.Add(position);
            colors.Add(color);
            uv.Add(texcoord);
            return points.Count - 1;
        }

        public void Face(int a, int b, int c)
        {
            faces.Add(a);
            faces.Add(b);
            faces.Add(c);
        }

        public Mesh Bake(string name, float margin = 0f)
        {
            var mesh = new Mesh { name = name };
            mesh.SetVertices(points);
            mesh.SetColors(colors);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(faces, 0);
            mesh.RecalculateNormals();
            Bounds bounds = mesh.bounds;
            bounds.Expand(2f * margin);
            mesh.bounds = bounds;
            return mesh;
        }
    }

    // PCG XSH-RR with Godot's default stream and floating-point sampling.
    // Each plant or cover cell is reproducible without consuming Unity's RNG.
    internal struct IslandStream
    {
        const ulong Increment = (1442695040888963407UL << 1) | 1UL;
        ulong state;

        public IslandStream(int seed)
        {
            state = Increment + (ulong)seed;
            Next();
        }

        uint Next()
        {
            ulong previous = state;
            state = unchecked(previous * 6364136223846793005UL + Increment);
            uint bits = unchecked((uint)((previous ^ (previous >> 18)) >> 27));
            int shift = (int)(previous >> 59);
            return (bits >> shift) | (bits << ((32 - shift) & 31));
        }

        public float Unit()
        {
            uint exponent = Next();
            if (exponent == 0) return 0;
            float scale = 1f / 4294967296f;
            while (exponent < 0x80000000u)
            {
                exponent <<= 1;
                scale *= .5f;
            }
            return (Next() | 0x80000001u) * scale;
        }

        public float Range(float min, float max) => min + Unit() * (max - min);
    }
}
