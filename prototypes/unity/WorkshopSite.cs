using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Skifia.Prototypes
{
    // A portable hydraulic press on timber skids. All dimensions in metres.
    // Local -Z faces the operator, looking southeast from the starting beach.
    internal sealed class WorkshopSite : System.IDisposable
    {
        const float Reach = 4.5f;
        readonly Transform root;
        readonly RaycastHit[] hits = new RaycastHit[16];
        readonly Mesh[] meshes = new Mesh[5];
        readonly Texture2D atlas;
        readonly Material finish, lens;
        readonly Transform ram, blanks, first, second;
        int lastProgress = -1, lastEnergy = -1, lastCount = -1, lastSignal = -1;

        internal Vector3 Centre { get; }
        internal Vector3 Approach { get; }
        internal Vector3 FocusPoint => Centre + Vector3.up * 1.1f;
        internal bool Loaded => root && root.gameObject.activeInHierarchy;

        // Earlier saves may already have a bed or a timed drop here. Test
        // the projected footprint before creating any solid, once per session.
        static bool Occupied(InventoryState items, float x)
        {
            bool Near(RecoveryPoint p, bool bedding)
            {
                float dx = p.X - x, dz = p.Z + 1284;
                float w = bedding ? .52f : .4f, d = bedding ? 1.04f : .4f;
                return Mathf.Abs(dx) < 1.30f + w && Mathf.Abs(dz) < 1.30f + d &&
                    Mathf.Abs(dx + dz) < 1.92f + w + d && Mathf.Abs(dx - dz) < .65f + w + d;
            }
            if (items.Roll is RecoveryPoint bag && Near(bag, true) ||
                items.Bed is RecoveryPoint bed && Near(bed, true)) return true;
            foreach (var death in items.Deaths)
                if (death.PackCount > 0 && Near(death.Pack, false) ||
                    death.HeldCount > 0 && Near(death.Loose, false)) return true;
            return false;
        }

        internal WorkshopSite(Transform parent, IslandWorld world, InventoryState items)
        {
            float x = 790;
            while (x <= 838 && Occupied(items, x)) x += 6;
            if (x > 838)
            {
                // Preserve every recovery target even in a saturated test save.
                Centre = new Vector3(790, world.Land.HeightAt(790, -1284), -1284);
                Debug.LogWarning("All beach press sites occupied. Clear a site and reload.");
                return;
            }
            Centre = new Vector3(x, world.Land.HeightAt(x, -1284), -1284);
            Quaternion yaw = Quaternion.Euler(0, 135, 0);
            var feet = Centre + yaw * Vector3.back * 2.65f;
            feet.y = world.Land.HeightAt(feet.x, feet.z) + .05f;
            Approach = feet;
            root = new GameObject("Beach press").transform;
            root.gameObject.SetActive(false);
            root.SetParent(parent, false);
            root.SetPositionAndRotation(Centre, yaw);
            void Solid(float offset, float width, float top)
            {
                var box = root.gameObject.AddComponent<BoxCollider>();
                box.center = new Vector3(offset, (top - .25f) * .5f, 0);
                box.size = new Vector3(width, top + .25f, .90f);
            }
            Solid(-.89f, .90f, 1.34f);
            Solid(0, .88f, 2.06f);
            Solid(.89f, .90f, 1.15f);

            var g = new Geometry();
            Frame(g);
            meshes[0] = g.Finish("Bench, battery and press");
            g.Cylinder(0, .24f, 0, .061f, .43f, Paint.Silver, 16, vertical: true);
            g.Box(0, .065f, 0, .38f, .10f, .32f, Paint.Yellow, cut: .018f);
            g.Box(0, .013f, 0, .32f, .026f, .28f, Paint.Dark);
            meshes[1] = g.Finish("Moving die");
            for (int n = 0; n < 10; n++)
                g.Box(0, n * .031f + .014f, 0, .245f, .028f, .29f, Paint.Silver, cut: .005f);
            meshes[2] = g.Finish("Blank magazine");
            g.Cylinder(0, 0, 0, .078f, .14f, Paint.White, 12, vertical: true);
            meshes[3] = g.Finish("Signal lens");
            // Hollow flanged coupler, matching the loose item and inventory art.
            g.Cylinder(0, 0, 0, .085f, .164f, Paint.Brass, 16, bore: .055f);
            g.Cylinder(0, 0, 0, .091f, .052f, Paint.Silver, 16, bore: .083f);
            for (int s = -1; s <= 1; s += 2)
                g.Cylinder(0, 0, s * .0995f, .11f, .035f, Paint.Brass, 16, bore: .055f);
            meshes[4] = g.Finish("Flanged fitting");

            atlas = Atlas();
            finish = new Material(Resources.Load<Material>("FieldLit")) { name = "Salt-worn enamel" };
            finish.SetTexture("_BaseMap", atlas);
            finish.SetFloat("_Metallic", .25f);
            finish.SetFloat("_Smoothness", .38f);
            lens = new Material(finish) { name = "Press indicator" };
            Transform Part(int id, Vector3 p, Material surface)
            {
                var piece = new GameObject(meshes[id].name);
                piece.transform.SetParent(root, false);
                piece.transform.localPosition = p;
                piece.AddComponent<MeshFilter>().sharedMesh = meshes[id];
                piece.AddComponent<MeshRenderer>().sharedMaterial = surface;
                return piece.transform;
            }
            Part(0, Vector3.zero, finish);
            ram = Part(1, Vector3.zero, finish);
            blanks = Part(2, Vector3.zero, finish);
            Part(3, new Vector3(.32f, 2.019f, 0), lens);
            first = Part(4, new Vector3(.718f, 1.054f, -.09f), finish);
            second = Part(4, new Vector3(1.033f, 1.054f, -.09f), finish);
        }

        // Pool the small assembly between visits. No live renderer, collider,
        // ticking component or animation remains in the unloaded region.
        internal void Stream(bool active, Vector3 feet, WorkshopState state)
        {
            if (!root) return;
            float range = root.gameObject.activeSelf ? 80 : 70;
            bool near = active && (feet - Centre).sqrMagnitude <= range * range;
            if (root.gameObject.activeSelf != near)
            {
                root.gameObject.SetActive(near);
                Physics.SyncTransforms();
            }
            if (!near) return;
            if (state.ProgressTicks != lastProgress)
            {
                lastProgress = state.ProgressTicks;
                float phase = 2 * Mathf.PI * lastProgress / WorkshopState.BatchTicks;
                ram.localPosition = Vector3.up * (1.29f + .15f * Mathf.Cos(phase));
            }
            if (state.Energy != lastEnergy)
            {
                lastEnergy = state.Energy;
                blanks.localPosition = new Vector3(-.638f, 1.015f - .031f * (10 - state.Blanks), 0);
            }
            if (state.Fittings != lastCount)
            {
                lastCount = state.Fittings;
                first.gameObject.SetActive(lastCount > 0);
                second.gameObject.SetActive(lastCount > 1);
            }
            int signal = !state.Started ? 0 : state.Running ? 1 : state.Energy == 0 ? 2 : 3;
            if (signal == lastSignal) return;
            lastSignal = signal;
            lens.SetColor("_BaseColor", signal == 0 ? new Color(.25f, .32f, .37f) :
                signal == 1 ? new Color(.08f, 2f, .56f) :
                signal == 2 ? new Color(2f, .06f, .025f) : new Color(2f, .83f, .02f));
        }

        internal bool Focus(Camera view)
        {
            if (!Loaded || (view.transform.position - Centre).sqrMagnitude > 49f) return false;
            var eye = view.transform;
            int n = Physics.RaycastNonAlloc(eye.position, eye.forward, hits, Reach,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (n == hits.Length) return false;
            float distance = float.PositiveInfinity;
            bool focused = false;
            for (int i = 0; i < n; i++)
            {
                if (hits[i].collider is CharacterController || hits[i].distance >= distance) continue;
                distance = hits[i].distance;
                focused = hits[i].collider.transform == root;
            }
            return focused;
        }

        static void Release(Object item)
        {
            if (!item) return;
            if (Application.isPlaying) Object.Destroy(item);
            else Object.DestroyImmediate(item);
        }

        public void Dispose()
        {
            if (root)
            {
                root.gameObject.SetActive(false);
                Release(root.gameObject);
            }
            foreach (var mesh in meshes) Release(mesh);
            Release(finish);
            Release(lens);
            Release(atlas);
        }

        static void Frame(Geometry g)
        {
            // Timber skids set into the beach, enamel rails and a steel table.
            g.Box(0, .82f, 0, 2.68f, .12f, .90f, Paint.Teal, cut: .016f);
            g.Box(0, .89f, 0, 2.66f, .02f, .88f, Paint.Silver);
            for (int s = -1; s <= 1; s += 2)
            {
                g.Box(s * 1.16f, .04f, 0, .25f, .58f, .83f, Paint.Wood);
                g.Box(0, .34f, s * .31f, 2.46f, .11f, .09f, Paint.Teal);
                g.Box(s * 1.16f, .26f, 0, .27f, .08f, .85f, Paint.Dark);
                for (int j = -1; j <= 1; j += 2)
                    g.Box(s * 1.16f, .54f, j * .31f, .135f, .49f, .13f, Paint.Teal);
                g.Box(s * .34f, 1.37f, 0, .133f, .95f, .37f, Paint.Yellow, cut: .02f);
                g.Box(s * .34f, 1.35f, -.192f, .045f, .72f, .022f, Paint.Silver);
                g.Box(s * .34f, .96f, 0, .18f, .12f, .53f, Paint.Dark);
                for (int j = 0; j < 3; j++)
                    g.Cylinder(s * .34f, 1.05f + j * .31f, -.211f, .025f, .034f, Paint.Dark, 6);
            }
            g.Box(0, .98f, 0, .52f, .15f, .42f, Paint.Teal);
            g.Cylinder(0, 1.095f, 0, .136f, .08f, Paint.Silver, 16, vertical: true);
            g.Box(0, 1.78f, 0, .88f, .27f, .53f, Paint.Yellow, cut: .045f);
            g.Cylinder(0, 1.775f, 0, .17f, .60f, Paint.Teal, 16, vertical: true);
            g.Cylinder(0, 1.497f, 0, .129f, .04f, Paint.Dark, 16, vertical: true);
            for (int s = -1; s <= 1; s += 2)
            {
                g.Cylinder(.32f, 2.019f + s * .083f, 0, .084f, .027f, Paint.Dark, 12, vertical: true);
                for (int j = 0; j < 3; j++)
                    g.Box(s * (.212f + j * .074f), 1.78f, -.269f, .035f, .157f, .01f, Paint.Dark, roll: -32);
            }
            g.Cylinder(.32f, 1.926f, 0, .044f, .06f, Paint.Dark, 12, vertical: true);
            g.Cylinder(0, 1.78f, -.28f, .115f, .04f, Paint.Dark, 20);
            g.Cylinder(0, 1.78f, -.30f, .097f, .012f, Paint.White, 20);
            for (int j = -3; j <= 3; j++)
            {
                float a = j * 35f * Mathf.Deg2Rad;
                g.Box(-.078f * Mathf.Sin(a), 1.78f + .078f * Mathf.Cos(a), -.307f,
                    .006f, .019f, .004f, Paint.Dark, roll: j * 35);
            }
            g.Box(.017f, 1.8f, -.311f, .009f, .071f, .006f, Paint.Red, roll: -40);

            // Battery terminals, raised polarity marks and a feed magazine.
            g.Box(-1.076f, 1.062f, 0, .415f, .324f, .46f, Paint.Dark, cut: .021f);
            g.Box(-1.076f, 1.061f, -.232f, .36f, .15f, .014f, Paint.White);
            g.Box(-1.076f, 1.228f, 0, .432f, .042f, .48f, Paint.Teal);
            for (int s = -1; s <= 1; s += 2)
            {
                float x = -1.076f + s * .12f;
                Paint terminal = s == 1 ? Paint.Red : Paint.Dark;
                g.Cylinder(x, 1.275f, 0, .044f, .07f, terminal, 10, vertical: true);
                g.Cylinder(x, 1.32f, 0, .024f, .023f, Paint.Brass, 8, vertical: true);
                g.Box(x, 1.061f, -.242f, .072f, .014f, .01f, terminal);
                g.Box(-.638f + s * .154f, 1.19f, .096f, .035f, .36f, .10f, Paint.Teal);
            }
            g.Box(-.956f, 1.061f, -.242f, .014f, .072f, .01f, Paint.Red);
            g.Box(-.638f, .952f, 0, .356f, .124f, .38f, Paint.Dark);
            g.Box(-.638f, .69f, 0, .32f, .18f, .35f, Paint.Teal);

            // Shallow slatted output tray. The front lip leaves both bores visible.
            g.Box(.875f, .922f, 0, .77f, .044f, .52f, Paint.Wood);
            g.Box(.875f, .978f, -.253f, .77f, .073f, .037f, Paint.Wood);
            g.Box(.875f, 1.027f, .242f, .77f, .193f, .04f, Paint.Wood);
            for (int s = -1; s <= 1; s += 2)
            {
                g.Box(.875f + s * .362f, 1.017f, 0, .045f, .157f, .46f, Paint.Wood);
                g.Box(.875f + s * .339f, .969f, -.259f, .052f, .098f, .031f, Paint.Dark);
            }
        }

        enum Paint { Dark, Teal, Yellow, Wood, Red, Silver, Brass, White }

        static Texture2D Atlas()
        {
            int[] palette = { 0x293337, 0x377879, 0xf4ad28, 0xae7744, 0xc33722, 0xbac2bf, 0xda9b46, 0xfef9d9 };
            var pixels = new Color32[256 * 128];
            for (int y = 0; y < 128; y++)
            for (int x = 0; x < 256; x++)
            {
                int tile = y / 64 * 4 + x / 64;
                int rgb = palette[tile];
                Color color = new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
                float clouds = Mathf.PerlinNoise(x * .076f, y * .108f);
                float scratch = Mathf.PerlinNoise(x * .06f, y * .91f + clouds);
                float variation = .71f + clouds * .34f + scratch * .22f;
                if (tile == (int)Paint.Wood) variation += .32f * (scratch - .5f);
                else if (tile < (int)Paint.White)
                    color = Color.Lerp(color, new Color(.52f, .22f, .11f), 4 * (clouds + scratch * .26f - .79f));
                pixels[y * 256 + x] = new Color(color.r * variation, color.g * variation, color.b * variation);
            }
            var atlas = new Texture2D(256, 128, TextureFormat.RGBA32, true)
                { name = "Press finishes", wrapMode = TextureWrapMode.Clamp, anisoLevel = 2 };
            atlas.SetPixels32(pixels);
            atlas.Apply(true, true);
            return atlas;
        }

        // Sweep a solid or hollow profile along local Z. Separate face vertices
        // retain sharp metal edges and leave a gutter around each finish.
        sealed class Geometry
        {
            readonly List<Vector3> points = new List<Vector3>();
            readonly List<Vector2> uv = new List<Vector2>();
            readonly List<int> indices = new List<int>();
            Vector2 origin;

            void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d = default, bool cap = false)
            {
                int i = points.Count;
                points.Add(a); uv.Add(origin);
                points.Add(b); uv.Add(origin + new Vector2(.17f, 0));
                points.Add(c); uv.Add(origin + new Vector2(.17f, .34f));
                indices.Add(i); indices.Add(i + 1); indices.Add(i + 2);
                if (cap) return;
                points.Add(d); uv.Add(origin + new Vector2(0, .34f));
                indices.Add(i); indices.Add(i + 2); indices.Add(i + 3);
            }

            public void Box(float x, float y, float z, float w, float h, float d, Paint paint,
                float cut = 0, float roll = 0)
            {
                w *= .5f;
                h *= .5f;
                var loop = cut == 0 ? new[] { new Vector3(w,h), new Vector3(-w,h), new Vector3(-w,-h), new Vector3(w,-h) }
                    : new[] { new Vector3(w,h-cut), new Vector3(w-cut,h), new Vector3(cut-w,h), new Vector3(-w,h-cut),
                              new Vector3(-w,cut-h), new Vector3(cut-w,-h), new Vector3(w-cut,-h), new Vector3(w,cut-h) };
                Sweep(new Vector3(x, y, z), Quaternion.Euler(0, 0, roll), loop, d, paint, 0);
            }

            public void Cylinder(float x, float y, float z, float r, float d, Paint paint, int sides,
                bool vertical = false, float bore = 0)
            {
                var loop = new Vector3[sides];
                for (int i = 0; i < sides; i++)
                {
                    float a = i * 2 * Mathf.PI / sides;
                    loop[i] = new Vector3(r * Mathf.Cos(a), r * Mathf.Sin(a));
                }
                Sweep(new Vector3(x, y, z), Quaternion.Euler(vertical ? -90 : 0, 0, 0), loop, d, paint, bore / r);
            }

            void Sweep(Vector3 centre, Quaternion q, Vector3[] loop, float depth, Paint paint, float hole)
            {
                origin = new Vector2(((int)paint % 4 + .16f) * .25f, ((int)paint / 4 + .16f) * .5f);
                var dz = q * Vector3.forward * (.5f * depth);
                var front = centre - dz;
                var back = centre + dz;
                for (int i = 0; i < loop.Length; i++)
                {
                    var a = q * loop[i];
                    var b = q * loop[(i + 1) % loop.Length];
                    Face(front + a, front + b, back + b, back + a);
                    if (hole > 0)
                    {
                        var u = a * hole;
                        var v = b * hole;
                        Face(front + u, back + u, back + v, front + v);
                        Face(front + a, front + u, front + v, front + b);
                        Face(back + a, back + b, back + v, back + u);
                    }
                    else if (i != 0 && i < loop.Length - 1)
                    {
                        var corner = q * loop[0];
                        Face(front + corner, front + b, front + a, cap: true);
                        Face(back + corner, back + a, back + b, cap: true);
                    }
                }
            }

            public Mesh Finish(string name)
            {
                var mesh = new Mesh { name = name };
                mesh.SetVertices(points);
                mesh.SetUVs(0, uv);
                mesh.SetTriangles(indices, 0);
                mesh.RecalculateNormals();
                mesh.UploadMeshData(true);
                points.Clear();
                indices.Clear();
                uv.Clear();
                return mesh;
            }
        }
    }
}
