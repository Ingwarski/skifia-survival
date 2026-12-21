using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Skifia.Prototypes
{
    // Adapted from the project's Godot grove. Transform the source south axis
    // once, including the model geometry, so positive yaw remains clockwise.
    public sealed class IslandGrove
    {
        // 80 m covers the cell half-diagonal (45.26 m) plus the 32 m fine radius.
        const float Side = 64f, Near = 80f, Detail = 130f, Range = 840f, Margin = 16f;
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
            public readonly List<Matrix4x4> Close = new List<Matrix4x4>();
            public readonly List<Matrix4x4> Ordinary = new List<Matrix4x4>();
            bool[] close;

            // Reserve woody forks for individual nearby trees. A 64 m cell
            // straddling the camera could otherwise promote a whole hillside.
            public void SelectPines(Vector2 eye)
            {
                Close.Clear();
                Ordinary.Clear();
                if (Tier != 3 || Trees.Count == 0) return;
                if (close == null) close = new bool[Trees.Count];
                for (int i = 0; i < Trees.Count; i++)
                {
                    Matrix4x4 m = Trees[i];
                    float radius = close[i] ? 42f : 32f;
                    close[i] = (new Vector2(m.m03, m.m23) - eye).sqrMagnitude < radius * radius;
                    (close[i] ? Close : Ordinary).Add(m);
                }
            }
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
                    cell.SelectPines(here);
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
                if (cell.Close.Count > 0)
                    Graphics.RenderMeshInstanced(draw, detailed, 0, cell.Close);
                var pines = cell.Tier == 3 ? cell.Ordinary : cell.Trees;
                if (pines.Count > 0)
                    Graphics.RenderMeshInstanced(draw, close ? middle : distant, 0, pines);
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

            // Open spaces between the lateral shoots are intentional. A solid
            // frond turns into a broad opaque blade within two mip levels.
            var twig = new Color32(140, 78, 54, 255);
            Stroke(new Vector2(1, 256), new Vector2(458, 256), 6, twig);
            for (int k = 0; k < 12; k++)
            {
                float t = k / 11f;
                float hand = k % 2 == 0 ? -1 : 1;
                float spread = k == 11 ? 0f : Mathf.Pow(1f - t, .57f) * rng.Range(.69f, 1f);
                Vector2 stem = new Vector2(23 + 346 * t + rng.Range(-8, 8), 256);
                Vector2 end = stem + new Vector2(rng.Range(65, 91) + 31 * spread,
                    hand * spread * (191 + 39 * Mathf.Sin(4.3f * t)));
                Stroke(stem, end, 3, twig);
                Vector2 axis = (end - stem).normalized;
                Vector2 side = new Vector2(axis.y, -axis.x);
                // Buds branch out at unequal distances along each year's growth.
                for (int i = 0; i < 8; i++)
                {
                    float u = .12f + .12f * i + rng.Range(-.046f, .046f);
                    Vector2 joint = Vector2.Lerp(stem, end, u);
                    float across = i % 2 == 0 ? 1f : -1f;
                    Vector2 shoot = axis * (rng.Range(17, 33) * (.68f + spread * .42f))
                        + side * (across * rng.Range(12, 30) * (1f - .64f * u));
                    Stroke(joint, joint + shoot, 2, twig);
                    Vector2 dir = shoot.normalized;
                    Vector2 wing = new Vector2(-dir.y, dir.x);
                    float light = rng.Range(.56f, .91f) + .16f * u;
                    for (int n = 0; n < 28; n++)
                    {
                        float fraction = n / 27f;
                        Vector2 basePoint = joint + shoot * fraction;
                        float w = (n % 2 == 0 ? 1 : -1) * (1f - .57f * fraction);
                        Vector2 needle = basePoint + dir * rng.Range(9, 21) + wing * (w * rng.Range(8, 21));
                        float tint = light * rng.Range(.77f, 1.08f);
                        var color = new Color32((byte)((118 + 78 * fraction) * tint),
                            (byte)((148 + 60 * fraction) * tint), (byte)((166 - 36 * fraction) * tint), 255);
                        Stroke(basePoint, needle, n % 3 == 0 ? 1 : 2, color);
                    }
                }
            }
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true, true)
            {
                name = "Pine shoots", filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp, anisoLevel = 2
            };
            tex.SetPixels32(pixels);
            tex.Apply(true, true);
            return tex;
        }

        // A tapered cross section follows the centreline around the elbow.
        static int Joint(PlantMesh mesh, Vector3 p, Vector3 axis, float radius)
        {
            Vector3 across = Vector3.Cross(Vector3.up, axis).normalized;
            Vector3 top = Vector3.Cross(axis.normalized, across);
            int first = mesh.Count;
            for (int i = 0; i < 3; i++)
            {
                float angle = i * (2f * Mathf.PI / 3f);
                Vector3 offset = across * Mathf.Cos(angle) + top * Mathf.Sin(angle);
                mesh.Point(p + offset * radius, Branch);
            }
            return first;
        }

        // The twig passes along the raised central rib. Both sides droop
        // under their weight, twist independently and catch different light.
        static void Shoot(PlantMesh mesh, Vector3 start, Vector3 tip, float spread,
                          float roll, Color paint, bool folded)
        {
            Vector3 axis = (tip - start).normalized;
            Vector3 side = Vector3.Cross(Vector3.up, axis).normalized;
            Vector3 sky = Vector3.Cross(axis, side);
            Vector3 span = (side * Mathf.Cos(roll) + sky * Mathf.Sin(roll)) * spread;
            Vector3 down = Vector3.Cross(span, axis);
            int a = mesh.Count;
            int stride = folded ? 3 : 2;
            for (int i = 0; i < 2; i++)
            {
                Vector3 p = i == 0 ? start : tip;
                Vector3 sag = down * (i == 0 ? .24f : .54f);
                Color tint = Shade(paint, i == 0 ? .55f : 1.29f);
                mesh.Point(p - span + sag, tint, new Vector2(i, 0));
                if (folded) mesh.Point(p, tint, new Vector2(i, .5f));
                mesh.Point(p + span + sag * .64f, tint, new Vector2(i, 1));
            }
            for (int j = a; j < a + stride - 1; j++)
            {
                mesh.Face(j, j + stride, j + 1);
                mesh.Face(j + 1, j + stride, j + stride + 1);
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

            // Primary boughs, elbows and terminal buds are deterministic across
            // all three tiers. A second stream only controls the smaller forks.
            var rng = new IslandStream(1701);
            var forks = new IslandStream(1702);
            for (int i = 0; i < 54; i++)
            {
                float u = i / 53f;
                float angle = 2.39996f * i + rng.Range(-.47f, .47f);
                Vector3 ray = PlantMesh.Ray(angle);
                Vector3 side = Vector3.Cross(Vector3.up, ray);
                float height = 2.94f + 9.87f * u + .22f * Mathf.Sin(i * 1.08f) + rng.Range(-.16f, .16f);
                Vector3 stem = Vector3.up * height;
                float skirt = Mathf.SmoothStep(0f, 1f, u / .19f);
                float reach = (.16f + (1.87f + 1.57f * skirt) * Mathf.Pow(1f - u, .81f)) * rng.Range(.71f, 1.16f);
                float rise = -.54f + 1.22f * u + rng.Range(-.37f, .38f);
                Vector3 tip = stem + ray * reach + Vector3.up * rise;
                float width = .125f + reach * rng.Range(.26f, .37f);
                Vector3 bend = Vector3.Lerp(stem, tip, .48f) - Vector3.up * (.34f * width)
                    + side * rng.Range(-.24f, .24f) * width;
                Color paint = Shade(Needles, rng.Range(.73f, 1.16f) + .29f * u);
                float roll = rng.Range(-.48f, .48f);
                if (tier == 1)
                {
                    // Only distant crowns collapse to a pair of crossed silhouettes.
                    Shoot(mesh, stem, tip, width * 1.03f, roll, paint, false);
                    Shoot(mesh, stem, Vector3.Lerp(bend, tip, .92f), width * .68f,
                        roll + 1.31f, Shade(paint, .86f), false);
                    continue;
                }

                // Expose bark in the open space between the trunk and foliage.
                float r = .008f + .017f * reach;
                Vector3 end = Vector3.Lerp(bend, tip, .59f);
                int baseRing = Joint(mesh, stem, bend - stem, r);
                int elbowRing = Joint(mesh, bend, tip - stem, r * .64f);
                int endRing = Joint(mesh, end, tip - bend, r * .19f);
                Join(mesh, baseRing, elbowRing, 3);
                Join(mesh, elbowRing, endRing, 3);
                bool close = tier == 3;
                Shoot(mesh, Vector3.Lerp(bend, end, .30f), tip, width * .44f, roll, paint, true);
                if (close)
                    Shoot(mesh, end, tip - ray * (.09f * width) + Vector3.up * (.16f * width),
                        width * .32f, roll + 1.3f, paint, true);

                // Three alternating pairs of upturned, sideways and pendant
                // forks. Each near fork carries two distinct curls of needles.
                for (int k = 0; k < 6; k++)
                {
                    float hand = (k % 2 == 0) ? 1 : -1;
                    float t = .15f + .102f * k + forks.Range(-.04f, .04f);
                    Vector3 joint = t < .48f ? Vector3.Lerp(stem, bend, t / .48f)
                        : Vector3.Lerp(bend, tip, (t - .48f) / .52f);
                    float size = width * (1.1f - .5f * t);
                    Vector3 advance = (tip - bend) * forks.Range(.34f, .59f);
                    Vector3 across = side * (hand * size * forks.Range(.65f, 1.18f));
                    Vector3 bud = joint + advance + across + Vector3.up * (size * forks.Range(-.61f, .30f));
                    float twist = roll + forks.Range(-.84f, .84f);
                    Color tint = Shade(paint, forks.Range(.77f, 1.14f));
                    if (!close)
                    {
                        // Compensate for the secondary tuft omitted at this distance.
                        Shoot(mesh, joint, bud, size * .62f, twist, tint, true);
                        continue;
                    }
                    Vector3 fork = Vector3.Lerp(joint, bud, .57f) - Vector3.up * (.11f * size);
                    int collar = Joint(mesh, joint, fork - joint, r * (.5f - .29f * t));
                    int split = Joint(mesh, fork, fork - joint, r * .086f);
                    Join(mesh, collar, split, 3);
                    Shoot(mesh, Vector3.Lerp(joint, fork, .44f), bud, size * .43f, twist, tint, true);
                    Vector3 second = Vector3.Lerp(joint, fork, .8f) + advance * .86f
                        - across * .11f + Vector3.up * (size * (.29f - .19f * (k % 3)));
                    Shoot(mesh, Vector3.Lerp(joint, fork, .58f), second, size * .39f,
                        twist + hand * 1.16f, Shade(tint, .9f), true);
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
