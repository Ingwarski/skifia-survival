using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Skifia.Prototypes
{
    // Adapted from the project's Godot grove. Transform the source south axis
    // once, including the model geometry, so positive yaw remains clockwise.
    public sealed class IslandGrove
    {
        const float Side = 64f, Near = 76f, Detail = 130f, Range = 840f, Margin = 16f;
        static readonly Color Bark = new Color(.135f, .076f, .041f, .25f);
        static readonly Color Branch = new Color(.103f, .063f, .031f, .40f);
        static readonly Color Needles = new Color(.068f, .131f, .061f);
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
        readonly Mesh detailed, middle, distant, rock, distantRock, hull;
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
            detailed = Pine(3);
            middle = Pine(2);
            distant = Pine(1);
            rock = ScannedRock.Load(Stone);
            distantRock = Boulder(false);
            hull = Boulder(true);
            Place(root, land, pine, true);
            Place(root, land, boulder, false);
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;
            material = new Material(Resources.Load<Shader>("Grove")) { enableInstancing = true };
            ScannedRock.Bind(material);
            material.SetTexture("_StoneTex", IslandSurface.Load("stone"));
            material.SetTexture("_BarkTex", IslandSurface.Load("bark"));
            material.SetTexture("_SprigTex", Sprig());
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
                    if (d < Near + (cell.Tier == 3 ? Margin : 0f)) cell.Tier = 3;
                    else cell.Tier = d < Detail + (cell.Tier >= 2 ? Margin : 0f) ? 2 : 1;
                    active.Add(cell);
                }
            }
            if (material == null) return;
            material.SetFloat("_BreezeSeconds", seconds);
            var draw = new RenderParams(material) { receiveShadows = true };
            foreach (Cell cell in active)
            {
                bool close = cell.Tier >= 2;
                draw.shadowCastingMode = close ? ShadowCastingMode.TwoSided : ShadowCastingMode.Off;
                if (cell.Trees.Count > 0)
                    Graphics.RenderMeshInstanced(draw, cell.Tier == 3 ? detailed : close ? middle : distant, 0, cell.Trees);
                if (cell.Stones.Count > 0)
                    Graphics.RenderMeshInstanced(draw, close ? rock : distantRock, 0, cell.Stones);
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

        // Bake a single linear RGBA sprig once. The fine needles filter into the
        // wider shoots in the mip chain. The RGB multipliers are premultiplied.
        static Texture2D Sprig()
        {
            const int size = 512;
            var pixels = new Color32[size * size];
            var rng = new IslandStream(38381);

            void Stroke(Vector2 p, Vector2 end, int width, Color32 color)
            {
                Vector2 delta = end - p;
                int steps = Mathf.Max(1, Mathf.CeilToInt(Mathf.Max(Mathf.Abs(delta.x), Mathf.Abs(delta.y))));
                Vector2 step = delta / steps;
                for (int s = 0; s <= steps; s++, p += step)
                {
                    int x = Mathf.RoundToInt(p.x) - width / 2;
                    int y = Mathf.RoundToInt(p.y) - width / 2;
                    if (x < 1 || y < 1 || x + width >= size || y + width >= size) continue;
                    for (int j = 0; j < width; j++)
                        for (int i = 0; i < width; i++)
                            pixels[(y + j) * size + x + i] = color;
                }
            }

            var twig = new Color32(153, 70, 48, 255);
            Stroke(new Vector2(1, 256), new Vector2(488, 256), 6, twig);
            for (int k = 0; k < 17; k++)
            {
                float t = k / 16f;
                float hand = k % 2 == 0 ? -1 : 1;
                float spread = Mathf.Pow(1f - t, .54f) * rng.Range(.72f, 1f);
                Vector2 stem = new Vector2(8 + 373 * t + rng.Range(-6, 6), 256);
                Vector2 end = stem + new Vector2(rng.Range(68, 86) + 42 * spread,
                    hand * spread * (208 + 46 * Mathf.Sin(4.3f * t)));
                Stroke(stem, end, 4, twig);
                Vector2 axis = (end - stem).normalized;
                Vector2 side = new Vector2(axis.y, -axis.x);
                // Alternating shoots of last year's growth. Lime-coloured buds
                // catch light at the ends, shadowed blue-green needles inside.
                for (int i = 0; i < 13; i++)
                {
                    float u = .05f + .075f * i + rng.Range(-.026f, .026f);
                    Vector2 joint = Vector2.Lerp(stem, end, u);
                    float across = i % 2 == 0 ? 1f : -1f;
                    Vector2 shoot = axis * (rng.Range(16, 36) * (.64f + spread * .52f))
                        + side * (across * rng.Range(10, 28) * (1f - .64f * u));
                    Stroke(joint, joint + shoot, 3, twig);
                    Vector2 dir = shoot.normalized;
                    Vector2 wing = new Vector2(-dir.y, dir.x);
                    float light = rng.Range(.56f, .89f) + .17f * u;
                    for (int n = 0; n < 20; n++)
                    {
                        float fraction = n / 19f;
                        Vector2 basePoint = joint + shoot * fraction;
                        float w = (n % 2 == 0 ? 1 : -1) * (1f - .53f * fraction);
                        Vector2 needle = basePoint + dir * rng.Range(7, 15) + wing * (w * rng.Range(7, 19));
                        float tint = light * rng.Range(.75f, 1.04f);
                        var color = new Color32((byte)((125 + 84 * fraction) * tint),
                            (byte)((149 + 58 * fraction) * tint), (byte)((164 - 34 * fraction) * tint), 255);
                        Stroke(basePoint, needle, n % 3 == 0 ? 1 : 2, color);
                    }
                }
            }
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true, true)
            {
                name = "Pine shoots", filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp
            };
            tex.SetPixels32(pixels);
            tex.Apply(true, true);
            return tex;
        }

        // A tapered three-sided branch under the needles. Only used up close.
        static void Limb(PlantMesh mesh, Vector3 start, Vector3 end, float radius)
        {
            Vector3 axis = (end - start).normalized;
            Vector3 side = Vector3.Cross(Vector3.up, axis).normalized;
            Vector3 up = Vector3.Cross(axis, side);
            int first = mesh.Count;
            for (int i = 0; i < 6; i++)
            {
                float angle = (i % 3) * (2f * Mathf.PI / 3f);
                Vector3 offset = side * Mathf.Cos(angle) + up * Mathf.Sin(angle);
                mesh.Point(i < 3 ? start + offset * radius : end + offset * (.23f * radius), Branch);
            }
            Join(mesh, first, first + 3, 3);
        }

        // Curved strips dip under their own weight and curl toward the light.
        // Every second layer reverses the asymmetric needle pattern.
        static void Spray(PlantMesh mesh, Vector3 start, Vector3 bend, Vector3 tip,
                          Vector3 span, Color paint, bool curved)
        {
            int steps = curved ? 2 : 1;
            for (int i = 0; i <= steps; i++)
            {
                float t = (float)i / steps;
                Vector3 p = i == 0 ? start : i == steps ? tip : bend;
                Vector3 width = span * (i == 0 ? .57f : i == steps ? .61f : 1f);
                Color tint = Shade(paint, .57f + t * .68f);
                int a = mesh.Point(p - width, tint, new Vector2(t, 0));
                mesh.Point(p + width, tint, new Vector2(t, 1));
                if (i == 0) continue;
                mesh.Face(a - 2, a - 1, a);
                mesh.Face(a, a - 1, a + 1);
            }
        }

        static Mesh Pine(int tier)
        {
            var mesh = new PlantMesh();
            int sides = tier == 3 ? 12 : tier == 2 ? 7 : 5;
            int last = -1;
            var sections = new[] { new Vector2(-.7f, .46f), new Vector2(.04f, .34f),
                new Vector2(.57f, .245f), new Vector2(2.7f, .21f), new Vector2(6.75f, .16f),
                new Vector2(10.9f, .079f), new Vector2(13.1f, .018f) };
            foreach (Vector2 section in sections)
            {
                int ring = mesh.Count;
                for (int i = 0; i < sides; i++)
                {
                    float fluting = section.x < .5f ? .22f : .052f;
                    float radius = section.y * (1f + fluting * Mathf.Sin(i * 17f));
                    mesh.Point(PlantMesh.Ray(2f * Mathf.PI * i / sides) * radius + Vector3.up * section.x, Bark);
                }
                if (last >= 0) Join(mesh, last, ring, sides);
                last = ring;
            }

            if (tier == 3)
                for (int i = 0; i < 6; i++)
                {
                    Vector3 root = Vector3.up * (1.44f + i * .224f);
                    Limb(mesh, root, root + PlantMesh.Ray(2.4f * i) * (.56f + .24f * Mathf.Sin(i * 5f))
                         - Vector3.up * .14f, .052f);
                }

            // All tiers share the same primary shoots. Keep the whorl RNG
            // independent of the extra side growth on the nearest trees.
            var rng = new IslandStream(1701);
            var shoots = new IslandStream(1702);
            for (int i = 0; i < 84; i++)
            {
                float u = i / 83f;
                float angle = 2.39996f * i + rng.Range(-.44f, .44f);
                Vector3 ray = PlantMesh.Ray(angle);
                Vector3 side = Vector3.Cross(Vector3.up, ray);
                float height = 2.71f + 9.95f * u + .16f * Mathf.Sin(i * 1.08f) + rng.Range(-.14f, .14f);
                Vector3 stem = Vector3.up * height;
                float skirt = Mathf.SmoothStep(0f, 1f, u / .21f);
                float reach = (.19f + (1.86f + 1.51f * skirt) * Mathf.Pow(1f - u, .81f)) * rng.Range(.72f, 1.16f);
                float rise = -.69f + 1.48f * u + rng.Range(-.31f, .29f);
                Vector3 tip = stem + ray * reach + Vector3.up * rise;
                float width = reach * rng.Range(.34f, .53f) + .09f;
                Vector3 bend = Vector3.Lerp(stem, tip, .54f) - Vector3.up * (.23f * width)
                    + side * rng.Range(-.14f, .14f) * width;
                Color paint = Shade(Needles, rng.Range(.77f, 1.13f) + .28f * u);
                float sign = i % 2 == 0 ? 1f : -1f;
                Vector3 along = (tip - stem).normalized;
                Vector3 up = Vector3.Cross(along, side);
                Vector3 fan = (side * sign + up * rng.Range(-.53f, .53f)) * width;
                if (tier == 1)
                {
                    Spray(mesh, stem, bend, tip, fan + up * (.46f * width), paint, false);
                    continue;
                }
                Vector3 start = Vector3.Lerp(stem, bend, .23f);
                Spray(mesh, start, bend, tip, fan, paint, true);
                Vector3 down = (side * (.24f * sign) - up * .53f) * width;
                Spray(mesh, stem, bend, Vector3.Lerp(bend, tip, .94f), down, Shade(paint, .87f), true);
                if (tier != 3) continue;
                Limb(mesh, stem, bend, .013f + .02f * reach);
                for (int k = 0; k < 2; k++)
                {
                    Vector3 root = Vector3.Lerp(start, bend, shoots.Range(.48f, .96f));
                    Vector3 end = root + (tip - bend) * shoots.Range(.51f, .87f)
                        + side * ((k == 0 ? -1f : 1f) * width * shoots.Range(.65f, 1.08f))
                        + Vector3.up * width * shoots.Range(-.72f, .04f);
                    Vector3 across = Vector3.Cross(Vector3.up, end - root).normalized;
                    Spray(mesh, root, root, end, (across + up * .32f) * width * .38f,
                          Shade(paint, shoots.Range(.80f, 1.18f)), false);
                }
            }
            return mesh.Bake("Pine, tier " + tier, 1.6f);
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
