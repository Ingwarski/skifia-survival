using System.Collections.Generic;
using UnityEngine;

namespace Skifia.Prototypes
{
    // Free-play props only. Geometry and colour atlas are generated once, in metres.
    public sealed class BeachSupplies
    {
        const float Reach = 3.25f;
        static readonly int[] Slots = {
            InventoryState.Chest, InventoryState.Ground, InventoryState.Ground + 1, InventoryState.Ground + 2
        };
        readonly Transform[] props = new Transform[Slots.Length];
        readonly BoxCollider[] targets = new BoxCollider[Slots.Length];
        readonly RaycastHit[] hits = new RaycastHit[12];
        readonly Transform root, lid;
        bool lidOpen;

        public BeachSupplies(Transform parent, IslandWorld world)
        {
            root = Child(parent, "Beach supplies");
            var material = new Material(Resources.Load<Material>("FieldLit")) { name = "Beach salvage" };
            material.SetTexture("_BaseMap", Atlas());
            material.SetFloat("_Smoothness", .24f);
            var mesh = new Geometry();
            // Use the prepared spawn even when restoring a player elsewhere.
            Quaternion heading = Quaternion.Euler(0, 244.59f, 0);
            Transform Place(int i, string name, float side, float forward, float yaw)
            {
                var t = props[i] = Child(root, name);
                var p = new Vector3(786, 0, -1280) + heading * new Vector3(side, 0, forward);
                float Height(float dx, float dz) => world.Land.HeightAt(p.x + dx, p.z + dz);
                // Approximate the local tangent plane over each footprint. Bury the
                // low edge slightly so that a terrain triangle seam leaves no gap.
                var up = new Vector3(Height(-.3f, 0) - Height(.3f, 0), .6f, Height(0, -.3f) - Height(0, .3f));
                p.y = Height(0, 0) - .015f;
                t.position = p;
                t.rotation = Quaternion.FromToRotation(Vector3.up, up.normalized) * heading * Quaternion.Euler(0, yaw, 0);
                mesh.Attach(t, material);
                return t;
            }

            // Give each prop a physical hit region independent of graphics
            // mesh uploads. Only the chest is solid to the walker.
            void Region(int i, float height, float width, float depth)
            {
                var zone = targets[i] = props[i].gameObject.AddComponent<BoxCollider>();
                zone.isTrigger = i != 0;
                zone.center = Vector3.up * (height * .5f);
                zone.size = new Vector3(width, height, depth);
            }

            BuildChest(mesh);
            var box = Place(0, "Timber chest", -.35f, 2.50f, -9);
            Region(0, .56f, 1.08f, .64f);
            BuildLid(mesh);
            lid = Child(box, "Hinged lid");
            lid.localPosition = new Vector3(0, .45f, .32f);
            mesh.Attach(lid, material);

            BuildWood(mesh);
            Place(1, "Bound driftwood", -1.32f, 1.73f, 24);
            Region(1, .36f, .82f, .46f);
            mesh.Round(new Vector3(0, .116f, 0), .44f, .17f, .20f, Tint.Shale, 9, .28f, .19f);
            mesh.Round(new Vector3(.18f, .045f, -.12f), .17f, .076f, .09f, Tint.Shale, 7, .31f, .15f);
            Place(2, "Broken shale", .50f, 1.86f, -19);
            Region(2, .29f, .64f, .53f);
            BuildCloth(mesh);
            Place(3, "Sailcloth roll", 1.51f, 1.94f, -32);
            Region(3, .36f, .61f, .46f);
            Physics.SyncTransforms();
        }

        static Transform Child(Transform parent, string name)
        {
            var child = new GameObject(name).transform;
            child.SetParent(parent, false);
            return child;
        }

        public void SetActive(bool active) => root.gameObject.SetActive(active);

        public void Refresh(InventoryState items, bool chestOpen)
        {
            for (int i = 1; i < Slots.Length; i++)
            {
                var obj = props[i].gameObject;
                bool present = items.Count(Slots[i]) > 0;
                if (obj.activeSelf != present) obj.SetActive(present);
            }
            SetLid(chestOpen);
        }

        internal void SetLid(bool chestOpen)
        {
            if (chestOpen == lidOpen) return;
            lidOpen = chestOpen;
            lid.localRotation = Quaternion.Euler(chestOpen ? 105 : 0, 0, 0);
        }

        public Vector3 Target(int slot)
        {
            int i = System.Array.IndexOf(Slots, slot);
            if (i < 0) throw new System.ArgumentOutOfRangeException(nameof(slot));
            return props[i].TransformPoint(targets[i].center);
        }

        public int Focus(Camera view)
        {
            if (!root.gameObject.activeInHierarchy) return -1;
            var eye = view.transform;
            if ((eye.position - props[0].position).sqrMagnitude > 36f) return -1;
            // Use one ray for both picking and occlusion. A second line to
            // the centre of a low bundle can hit the sloping shore behind its
            // visible face. RaycastNonAlloc returns hits in arbitrary order.
            int count = Physics.RaycastNonAlloc(eye.position, eye.forward, hits, Reach,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
            if (count == hits.Length) return -1;
            float distance = Reach;
            int result = -1;
            for (int i = 0; i < count; i++)
            {
                var hit = hits[i];
                if (hit.distance >= distance || hit.collider is CharacterController) continue;
                int slot = System.Array.IndexOf<Collider>(targets, hit.collider);
                if (slot < 0 && hit.collider.isTrigger) continue;
                distance = hit.distance;
                result = slot < 0 ? -1 : Slots[slot];
            }
            return result;
        }

        enum Tint { Oak, Cedar, Iron, Brass, Rope, Shale, Canvas, Indigo }

        static Texture2D Atlas()
        {
            Color32[] swatches = {
                new Color32(157, 102, 61, 255), new Color32(190, 140, 87, 255),
                new Color32(57, 67, 69, 255), new Color32(204, 150, 72, 255),
                new Color32(221, 193, 141, 255), new Color32(116, 131, 147, 255),
                new Color32(232, 219, 189, 255), new Color32(50, 102, 133, 255)
            };
            const int width = 256, band = 64;
            var map = new Texture2D(width, band * swatches.Length, TextureFormat.RGBA32, true)
                { name = "Beach grain and weave", wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[map.width * map.height];
            for (int y = 0; y < map.height; y++)
            for (int x = 0; x < width; x++)
            {
                int row = y / band;
                float grain = Mathf.PerlinNoise(x * .41f, y * .53f) - .5f;
                float broad = Mathf.PerlinNoise(x * .036f, y * .065f);
                float value = .89f + .23f * broad + .24f * grain;
                if (row < 2)
                {
                    float fibre = y + 3 * broad + 1.2f * Mathf.Sin(x * .04f);
                    value += .34f * (Mathf.PerlinNoise(x * .018f, fibre * .55f) - .5f);
                }
                else if (row == (int)Tint.Shale) value += .48f * grain + .35f * (broad - .5f);
                else if (row >= (int)Tint.Canvas) value += ((x + y) & 1) == 0 ? .055f : -.055f;
                Color c = swatches[row];
                pixels[y * width + x] = new Color(c.r * value, c.g * value, c.b * value);
            }
            map.SetPixels32(pixels);
            map.Apply(true, true);
            return map;
        }

        static void BuildChest(Geometry g)
        {
            g.Board(0, .035f, 0, 1.06f, .07f, .62f, Tint.Oak);
            for (int row = 0; row < 3; row++)
            {
                float y = .095f + .14f * row;
                var wood = row == 1 ? Tint.Cedar : Tint.Oak;
                for (int s = -1; s <= 1; s += 2)
                {
                    g.Board(0, y, s * .29f, 1.08f, .139f, .06f, wood);
                    g.Board(s * .506f, y, 0, .52f, .139f, .065f, wood, 90);
                }
            }
            for (int s = -1; s <= 1; s += 2)
            {
                for (int f = -1; f <= 1; f += 2)
                {
                    g.Board(s * .387f, .235f, f * .32f, .071f, .423f, .022f, Tint.Iron);
                    for (int r = 0; r < 3; r++)
                        g.Round(new Vector3(s * .387f, .095f + r * .14f, f * .332f),
                            .014f, .013f, .013f, Tint.Brass, 8, .8f, 0, 90);
                }
                g.Round(new Vector3(s * .387f, .45f, .326f), .12f, .025f, .025f, Tint.Iron);
                // Side lifting handles with two brackets and a hand grip.
                for (int f = -1; f <= 1; f += 2)
                    g.Board(s * .564f, .245f, f * .085f, .069f, .036f, .028f, Tint.Iron);
                g.Round(new Vector3(s * .598f, .245f, 0), .204f, .02f, .02f, Tint.Iron, 10, .88f, 0, 90);
            }
            g.Board(0, .368f, -.324f, .14f, .143f, .025f, Tint.Iron);
            g.Round(new Vector3(0, .345f, -.345f), .035f, .024f, .024f, Tint.Brass, 12, .8f, 0, 90);
        }

        static void BuildLid(Geometry g)
        {
            for (int i = 0; i < 5; i++)
                g.Board(0, .048f, -.064f - i * .128f, 1.09f, .096f, .127f, i % 2 == 0 ? Tint.Cedar : Tint.Oak);
            for (int s = -1; s <= 1; s += 2)
            {
                g.Board(s * .387f, .099f, -.32f, .658f, .023f, .072f, Tint.Iron, 90);
                g.Board(s * .387f, .048f, -.64f, .071f, .096f, .022f, Tint.Iron);
            }
            g.Board(0, .041f, -.638f, .142f, .082f, .025f, Tint.Brass);
            g.Board(0, -.021f, -.66f, .065f, .158f, .024f, Tint.Brass);
        }

        static void BuildWood(Geometry g)
        {
            g.Round(new Vector3(.017f, .074f, -.074f), .68f, .074f, .075f, Tint.Cedar, 10, .73f, .09f);
            g.Round(new Vector3(-.04f, .078f, .074f), .59f, .079f, .076f, Tint.Oak, 9, .75f, .09f);
            g.Round(new Vector3(.026f, .202f, 0), .63f, .078f, .074f, Tint.Cedar, 9, .67f, .1f);
            for (int s = -1; s <= 1; s += 2)
            for (int i = -1; i <= 1; i++)
                g.Round(new Vector3(s * .181f + .016f * i, .122f, 0), .016f, .171f, .17f,
                    Tint.Rope, 16, .97f, 0, 0, true);
        }

        static void BuildCloth(Geometry g)
        {
            g.Board(0, .042f, 0, .46f, .084f, .31f, Tint.Indigo);
            g.Board(.006f, .101f, -.014f, .45f, .055f, .30f, Tint.Canvas);
            var mid = new Vector3(0, .192f, .018f);
            g.Round(mid, .46f, .096f, .129f, Tint.Canvas, 18);
            // Alternating layers of the exposed ends suggest rolled fabric.
            for (int i = 1; i <= 4; i++)
                g.Round(mid, .46f + .004f * i, .093f - i * .017f, .122f - i * .022f,
                    i % 2 == 0 ? Tint.Canvas : Tint.Indigo, 18, .98f);
            for (int s = -1; s <= 1; s += 2)
                g.Round(mid + Vector3.right * (s * .143f), .042f, .101f, .134f, Tint.Indigo, 18, .97f);
        }

        // One mesh per independently moving or disappearing part. Each contour
        // runs from +Y towards +Z about the long axis. Split edges retain flat facets.
        sealed class Geometry
        {
            readonly List<Vector3> points = new List<Vector3>();
            readonly List<int> triangles = new List<int>();
            readonly List<Vector2> uv = new List<Vector2>();

            public void Attach(Transform t, Material material)
            {
                var mesh = new Mesh { name = t.name };
                mesh.SetVertices(points);
                mesh.SetUVs(0, uv);
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateNormals();
                mesh.UploadMeshData(true);
                t.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
                t.gameObject.AddComponent<MeshRenderer>().sharedMaterial = material;
                points.Clear();
                uv.Clear();
                triangles.Clear();
            }

            void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Tint tint, bool cap = false)
            {
                int index = points.Count;
                float v = ((int)tint + .09f) / 8;
                points.Add(a); uv.Add(new Vector2(.02f, v));
                points.Add(b); uv.Add(new Vector2(.02f, v + .102f));
                points.Add(c); uv.Add(new Vector2(.98f, v + .102f));
                triangles.Add(index); triangles.Add(index + 1); triangles.Add(index + 2);
                if (cap) return;
                points.Add(d); uv.Add(new Vector2(.98f, v));
                triangles.Add(index); triangles.Add(index + 2); triangles.Add(index + 3);
            }

            public void Board(float x, float y, float z, float length, float height, float depth, Tint tint, float yaw = 0)
            {
                float h = height * .5f, d = depth * .5f, r = Mathf.Min(.009f, Mathf.Min(h, d) * .37f);
                var section = new[] {
                    new Vector2(h, d-r), new Vector2(h-r, d), new Vector2(r-h, d), new Vector2(-h, d-r),
                    new Vector2(-h, r-d), new Vector2(r-h, -d), new Vector2(h-r, -d), new Vector2(h, r-d)
                };
                Extrude(new Vector3(x, y, z), length, section, tint, .93f, yaw, false);
            }

            public void Round(Vector3 center, float length, float h, float d, Tint tint, int sides = 12,
                float end = .89f, float rough = 0, float yaw = 0, bool hollow = false)
            {
                var section = new Vector2[sides];
                for (int i = 0; i < sides; ++i)
                {
                    float a = 2 * Mathf.PI * i / sides;
                    float radius = 1 + rough * Mathf.Sin(i * 5.3f + length);
                    section[i] = new Vector2(h * Mathf.Cos(a), d * Mathf.Sin(a)) * radius;
                }
                Extrude(center, length, section, tint, end, yaw, hollow);
            }

            void Extrude(Vector3 center, float length, Vector2[] section, Tint tint, float end, float yaw, bool hollow)
            {
                Quaternion q = Quaternion.Euler(0, yaw, 0);
                Vector3 Point(float x, Vector2 yz) => center + q * new Vector3(x, yz.x, yz.y);
                float half = length * .5f;
                float shoulder = tint == Tint.Shale ? half * .48f : half - Mathf.Min(.012f, half * .32f);
                for (int i = 0; i < section.Length; ++i)
                {
                    Vector2 a = section[i], b = section[(i + 1) % section.Length];
                    var l = Point(-shoulder, a);
                    var m = Point(-shoulder, b);
                    var n = Point(shoulder, b);
                    var r = Point(shoulder, a);
                    Vector2 offset = tint == Tint.Shale ? new Vector2(.03f, -.016f) : Vector2.zero;
                    var la = Point(-half, a * end + offset);
                    var lb = Point(-half, b * end + offset);
                    var ra = Point(half, a * end - offset);
                    var rb = Point(half, b * end - offset);
                    Face(la, lb, m, l, tint);
                    Face(l, m, n, r, tint);
                    Face(r, n, rb, ra, tint);
                    if (hollow) continue;
                    Face(Point(-half, offset), lb, la, default, tint, true);
                    Face(Point(half, -offset), ra, rb, default, tint, true);
                }
            }
        }
    }
}
