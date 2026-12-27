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
        static readonly Color Needles = new Color(.046f, .111f, .063f);
        static readonly Color Stone = new Color(.195f, .178f, .161f, 0f);

        sealed class Cell
        {
            public Vector2 Centre;
            public readonly List<Matrix4x4> Trees = new List<Matrix4x4>();
            public readonly List<Matrix4x4> Stones = new List<Matrix4x4>();
            public int Tier;
            public readonly List<Matrix4x4> Close = new List<Matrix4x4>();
            public readonly List<Matrix4x4> Ordinary = new List<Matrix4x4>();
            public Bounds DistantBounds;
            bool[] close;

            public void Prepare()
            {
                if (Trees.Count == 0) return;
                close = new bool[Trees.Count];
                Close.Capacity = Ordinary.Capacity = Trees.Count;
            }

            public int TierAt(Vector2 here, int prior)
            {
                float d = (here - Centre).magnitude;
                if (d >= Range + (prior > 0 ? Margin : 0f)) return 0;
                if (d < Near + (prior == 3 ? Margin : 0f)) return 3;
                return d < Detail + (prior >= 2 ? Margin : 0f) ? 2 : 1;
            }

            // Off-screen casters can still shadow the part of the island in view.
            public bool Visible(int tier, Plane[] planes) =>
                tier >= 2 || GeometryUtility.TestPlanesAABB(planes, DistantBounds);

            // Reserve woody forks for individual nearby trees. A 64 m cell
            // straddling the camera could otherwise promote a whole hillside.
            public void SelectPines(Vector2 eye)
            {
                Close.Clear();
                Ordinary.Clear();
                if (Tier != 3 || Trees.Count == 0) return;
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
        readonly Plane[] planes = new Plane[6];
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
            active.Capacity = cells.Count;
            foreach (Cell cell in cells.Values) cell.Prepare();
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;
            material = new Material(Resources.Load<Shader>("Grove")) { enableInstancing = true };
            ScannedRock.Bind(material);
            material.SetTexture("_StoneTex", IslandSurface.Load("stone"));
            material.SetTexture("_BarkTex", IslandSurface.Load("bark"));
            material.SetTexture("_SprigTex", Sprig());
            cover = new IslandCover(land);
        }

        // A cylinder around the mesh encloses every yaw. Grove.shader can
        // stretch the crown by .12 + .041 * dot(model.xz, seed - .5),
        // shift its leader and bend it another .18 m in world space.
        static Vector3 DistantExtent(Bounds bounds, bool tree)
        {
            Vector3 lo = bounds.min, hi = bounds.max;
            float r = new Vector2(Mathf.Max(-lo.x, hi.x), Mathf.Max(-lo.z, hi.z)).magnitude;
            float h = Mathf.Max(-lo.y, hi.y);
            // abs(dot) <= sqrt(.5) * r. Stone warp is <= .12 local metres.
            float width = tree ? r * (1.12f + .030f * r) + .45f : r + .13f;
            float height = tree ? h + .11f * r + .58f : h + .10f;
            return new Vector3(width, height, width);
        }

        void Place(Transform root, IslandLandscape land, Vector4[] rows, bool tree)
        {
            Vector3 extent = DistantExtent((tree ? distant : distantRock).bounds, tree);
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
                var bounds = new Bounds(position, 2f * (extent * scale.x + Vector3.one * .20f));
                if (cell.Trees.Count + cell.Stones.Count == 0) cell.DistantBounds = bounds;
                else cell.DistantBounds.Encapsulate(bounds);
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

        public void UpdateFocus(Vector3 position, float seconds, Camera camera)
        {
            Vector2 here = new Vector2(position.x, position.z);
            if ((here - focus).sqrMagnitude >= 16f)
            {
                focus = here;
                active.Clear();
                foreach (Cell cell in cells.Values)
                {
                    cell.Tier = cell.TierAt(here, cell.Tier);
                    if (cell.Tier == 0) continue;
                    cell.SelectPines(here);
                    active.Add(cell);
                }
            }
            if (material == null) return;
            // A turn in place changes the frustum even between LOD updates.
            GeometryUtility.CalculateFrustumPlanes(camera, planes);
            material.SetFloat("_BreezeSeconds", seconds);
            var draw = new RenderParams(material) { receiveShadows = true };
            foreach (Cell cell in active)
            {
                if (!cell.Visible(cell.Tier, planes)) continue;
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
            cover.UpdateFocus(camera, seconds);
        }

#if UNITY_EDITOR
        // Run without a graphics device. Use the seed's real transforms and
        // private tier history so the probe cannot change gameplay hysteresis.
        public void ProbeVisibility(Camera player)
        {
            // Independently bound each generated vertex at shader extremes.
            // Both seed components are in [0,1] and |gust| <= 1.29.
            Vector3 Envelope(Mesh mesh, bool pine)
            {
                float width = 0, height = 0;
                foreach (Vector3 p in mesh.vertices)
                {
                    float r = new Vector2(p.x, p.z).magnitude;
                    float dot = .5f * (Mathf.Abs(p.x) + Mathf.Abs(p.z));
                    width = Mathf.Max(width, pine ? r * (1.12f + .041f * dot) + .31f * Mathf.Sqrt(2f) : r + .12f);
                    height = Mathf.Max(height, Mathf.Abs(p.y) + (pine ? .05f * r + .082f * dot + .57f : .095f));
                }
                return new Vector3(width, height, width);
            }

            Vector3 tree = Envelope(distant, true), stone = Envelope(distantRock, false);
            var tiers = new Dictionary<Cell, int>();
            var previous = new HashSet<Cell>();
            var view = new GameObject("Grove probe").AddComponent<Camera>();
            view.enabled = false;
            int views = 0, drawn = 0, skipped = 0, turns = 0, middleCasters = 0, nearCasters = 0;
            void Inspect(Vector3 eye, float yaw, bool turn = false)
            {
                view.transform.SetPositionAndRotation(eye, Quaternion.Euler(0, yaw, 0));
                var frustum = GeometryUtility.CalculateFrustumPlanes(view);
                var here = new Vector2(eye.x, eye.z);
                var current = new HashSet<Cell>();
                foreach (Cell cell in cells.Values)
                {
                    tiers.TryGetValue(cell, out int prior);
                    int tier = tiers[cell] = turn ? prior : cell.TierAt(here, prior);
                    if (tier == 0) continue;
                    bool show = cell.Visible(tier, frustum);
                    if (show) { current.Add(cell); drawn++; }
                    else skipped++;
                    if (tier >= 2)
                    {
                        if (!show) throw new System.InvalidOperationException("Culled a grove shadow caster");
                        if (!GeometryUtility.TestPlanesAABB(frustum, cell.DistantBounds))
                        {
                            if (tier == 2) middleCasters++;
                            else nearCasters++;
                        }
                        continue;
                    }
                    void Check(Matrix4x4 pose, Vector3 extent, float gust)
                    {
                        Vector3 radius = extent * pose.m11 + Vector3.one * gust;
                        var box = new Bounds(pose.GetColumn(3), 2f * radius);
                        if (!cell.DistantBounds.Contains(box.min) || !cell.DistantBounds.Contains(box.max) ||
                            (!show && GeometryUtility.TestPlanesAABB(frustum, box)))
                            throw new System.InvalidOperationException("Lost a distant grove silhouette");
                    }
                    foreach (var pose in cell.Trees) Check(pose, tree, (.086f + .052f) * 1.29f);
                    foreach (var pose in cell.Stones) Check(pose, stone, 0f);
                }
                if (turn && current.SetEquals(previous))
                    throw new System.InvalidOperationException("Stale grove frustum on turn");
                if (turn) turns++;
                previous = current;
                views++;
            }

            try
            {
                view.fieldOfView = player.fieldOfView;
                view.nearClipPlane = player.nearClipPlane;
                view.farClipPlane = player.farClipPlane;
                view.aspect = 1.6f;
                Vector3 beach = player.transform.position;
                Inspect(beach, 270);
                Inspect(beach, 90, true);
                // Cross the 640 m cell edge by more than the 4 m focus step.
                Inspect(new Vector3(637, 20, -1188), 0);
                Inspect(new Vector3(643, 20, -1188), 0);
                Inspect(new Vector3(643, 20, -1188), 180, true);
                if (skipped == 0 || middleCasters == 0 || nearCasters == 0)
                    throw new System.InvalidOperationException("Missing grove visibility coverage");
                Debug.Log($"GROVE_VISIBILITY_OK views={views} turns={turns} kept={drawn} skipped={skipped} " +
                    $"offscreen_middle={middleCasters} offscreen_near={nearCasters}");
            }
            finally { Object.DestroyImmediate(view.gameObject); }
        }
#endif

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

            // The tip stays narrow. Short new growth points out along a twig,
            // while older needles splay toward its sides, in staggered pairs.
            var twig = new Color32(108, 69, 44, 255);
            Stroke(new Vector2(1, 256), new Vector2(477, 256), 6, twig);
            for (int k = 0; k < 18; k++)
            {
                float t = k / 17f;
                float hand = k % 2 == 0 ? -1 : 1;
                float spread = Mathf.Pow(1f - t, .61f) * rng.Range(.77f, 1.10f);
                Vector2 stem = new Vector2(22 + 355 * t + rng.Range(-6, 6), 256);
                Vector2 end = stem + new Vector2(78 + rng.Range(41, 81) * spread,
                    hand * spread * (163 + 70 * Mathf.Sin(4.4f * t)));
                Stroke(stem, end, 3, twig);
                Vector2 axis = (end - stem).normalized;
                Vector2 side = new Vector2(axis.y, -axis.x);
                // Buds branch out at unequal distances along each year's growth.
                for (int i = 0; i < 10; i++)
                {
                    float u = .085f + .098f * i + rng.Range(-.041f, .041f);
                    Vector2 joint = Vector2.Lerp(stem, end, u);
                    float across = i % 2 == 0 ? 1f : -1f;
                    Vector2 shoot = axis * (rng.Range(19, 40) * (.70f + spread * .4f))
                        + side * (across * rng.Range(15, 35) * (1f - .62f * u));
                    Stroke(joint, joint + shoot, 2, twig);
                    Vector2 dir = shoot.normalized;
                    Vector2 wing = new Vector2(-dir.y, dir.x);
                    float light = rng.Range(.46f, .87f) + .13f * u + .1f * t;
                    for (int n = 0; n < 28; n++)
                    {
                        float fraction = n / 27f;
                        Vector2 basePoint = joint + shoot * fraction;
                        float w = (n % 2 == 0 ? 1 : -1) * (1f - .74f * fraction);
                        Vector2 needle = basePoint + dir * rng.Range(14, 30) + wing * (w * rng.Range(8, 22));
                        float tint = light * rng.Range(.77f, 1.06f);
                        var color = new Color32((byte)((108 + 90 * fraction) * tint),
                            (byte)((147 + 64 * fraction) * tint), (byte)((179 - 42 * fraction) * tint), 255);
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
            Vector3 side = Mathf.Abs(axis.y) > .999f
                ? Vector3.right : Vector3.Cross(Vector3.up, axis).normalized;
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

            // Each year's whorl starts close to the trunk. Stagger the gaps
            // between years. The heavy lower limbs bend under the weight of
            // the sprays and the young upper whorls angle toward the leader.
            var rng = new IslandStream(1701);
            var forks = new IslandStream(1702);
            var whorls = new (float height, float reach, int limbs)[]
            {
                (3.53f, 2.69f, 6), (4.48f, 2.94f, 5), (5.42f, 2.63f, 5),
                (6.37f, 2.45f, 6), (7.06f, 2.19f, 5), (8.13f, 2.06f, 4),
                (8.92f, 1.95f, 6), (9.71f, 1.58f, 5), (10.52f, 1.28f, 5),
                (11.20f, .99f, 5), (11.88f, .74f, 4), (12.49f, .48f, 4)
            };
            float phase = .17f;
            foreach (var whorl in whorls)
            {
                float u = (whorl.height - 3.53f) / 8.96f;
                float spacing = 2f * Mathf.PI / whorl.limbs;
                phase += rng.Range(.36f, .76f) * spacing;
                for (int i = 0; i < whorl.limbs; ++i)
                {
                    float angle = phase + spacing * (i + rng.Range(-.158f, .158f));
                    Vector3 ray = PlantMesh.Ray(angle);
                    Vector3 side = Vector3.Cross(Vector3.up, ray);
                    float height = whorl.height + rng.Range(-.12f, .12f);
                    Vector3 stem = Vector3.up * height;
                    float reach = whorl.reach * rng.Range(.84f, 1.13f);
                    float rise = Mathf.Lerp(-1.05f, .30f, u) + rng.Range(-.23f, .23f);
                    Vector3 tip = stem + ray * reach + Vector3.up * rise;
                    float width = .052f + reach * rng.Range(.31f, .41f);
                    Vector3 bend = Vector3.Lerp(stem, tip, .51f) - Vector3.up * (.21f * width)
                        + side * rng.Range(-.23f, .23f) * width;
                    Color paint = Shade(Needles, rng.Range(.69f, 1.08f) + .33f * u);
                    float roll = rng.Range(-.31f, .31f);
                    if (tier == 1)
                    {
                        // Catch both the upper surface and the hanging fringe
                        // when a distant whorl is seen against the skyline.
                        Shoot(mesh, stem, tip, width, roll, paint, false);
                        Shoot(mesh, stem, tip - Vector3.up * (.32f * width),
                            width * .65f, roll + 1.36f, Shade(paint, .73f), false);
                        continue;
                    }
                    Bough(mesh, tier, stem, bend, tip, side, width, roll, paint,
                        whorl.height < 10f ? 6 : 4, ref forks);
                }
            }

            // Shorter growth between the main whorls keeps the inner spine
            // connected in silhouette while leaving room between long branches.
            var inner = new IslandStream(7819);
            for (int i = 0; i < 27; ++i)
            {
                float t = i / 26f;
                Vector3 ray = PlantMesh.Ray(2.4f * i + inner.Range(-.42f, .42f));
                Vector3 stem = Vector3.up * (4.15f + 8.18f * t + inner.Range(-.08f, .08f));
                float reach = (.36f + 1.16f * (1f - t)) * inner.Range(.67f, 1.12f);
                float rise = -.57f + 1.1f * t + inner.Range(-.2f, .2f);
                Vector3 tip = stem + ray * reach + Vector3.up * rise;
                float width = .11f + reach * .24f;
                Color paint = Shade(Needles, .73f + .29f * t);
                Shoot(mesh, stem, tip, width, .85f + inner.Range(-.32f, .32f), paint, tier > 1);
                if (tier > 1)
                    Shoot(mesh, stem, tip - Vector3.up * (.37f * width), width * .81f, -.51f, paint, true);
            }

            // Three upright sprays wrap one narrow central shoot. The trunk
            // stays visible between whorls but does not stick out at the apex.
            for (int i = 0; i < 3; ++i)
                Shoot(mesh, Vector3.up * 12.07f, Vector3.up * 13.68f, .235f,
                    i * Mathf.PI / 3f, Shade(Needles, 1.23f), tier > 1);
            return mesh.Bake("Pine, tier " + tier, 1.6f);
        }

        static void Bough(PlantMesh mesh, int tier, Vector3 stem, Vector3 bend, Vector3 tip,
            Vector3 side, float width, float roll, Color paint, int count, ref IslandStream forks)
        {
            float r = .007f + .043f * width;
            Vector3 end = Vector3.Lerp(bend, tip, .58f);
            int baseRing = Joint(mesh, stem, bend - stem, r);
            int elbowRing = Joint(mesh, bend, tip - stem, r * .64f);
            int endRing = Joint(mesh, end, tip - bend, r * .19f);
            Join(mesh, baseRing, elbowRing, 3);
            Join(mesh, elbowRing, endRing, 3);
            bool close = tier == 3;
            Shoot(mesh, Vector3.Lerp(bend, end, .1f), tip, width * .42f, roll, paint, true);
            if (close)
                Shoot(mesh, end, tip + Vector3.up * (.13f * width),
                    width * .24f, roll + 1.27f, paint, true);

            // Pairs of lateral twigs sweep forward from the woody elbow.
            // Their pendant sprays hang below the main branch, with thinner
            // sprays coming off the top edge into the light.
            for (int k = 0; k < count; k++)
            {
                float hand = k % 2 == 0 ? 1f : -1f;
                float t = .15f + .60f * k / count + forks.Range(-.04f, .04f);
                Vector3 joint = t < .51f ? Vector3.Lerp(stem, bend, t / .51f)
                    : Vector3.Lerp(bend, tip, (t - .51f) / .49f);
                float size = width * (1.16f - .65f * t);
                Vector3 advance = (tip - bend) * forks.Range(.42f, .63f);
                Vector3 across = side * (hand * size * forks.Range(.68f, 1.06f));
                Vector3 bud = joint + advance + across - Vector3.up * (size * forks.Range(.18f, .81f));
                float twist = roll - hand * forks.Range(.14f, .66f);
                Color tint = Shade(paint, forks.Range(.82f, 1.16f));
                if (!close)
                {
                    Shoot(mesh, joint, bud, size * .52f, twist, tint, true);
                    continue;
                }
                Vector3 fork = Vector3.Lerp(joint, bud, .51f) - Vector3.up * (.085f * size);
                int collar = Joint(mesh, joint, fork - joint, r * (.5f - .29f * t));
                int split = Joint(mesh, fork, fork - joint, r * .086f);
                Join(mesh, collar, split, 3);
                Shoot(mesh, Vector3.Lerp(joint, fork, .28f), bud, size * .36f, twist, tint, true);
                Vector3 second = fork + advance * .88f - across * .08f
                    + Vector3.up * (size * (.31f - .13f * (k % 3)));
                Shoot(mesh, Vector3.Lerp(joint, fork, .54f), second, size * .29f,
                    twist + hand * 1.25f, Shade(tint, 1.06f), true);
            }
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
