using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Skifia.Prototypes
{
    // Decorative cover. The nearest root on a new edge is 24 m away.
    public sealed partial class IslandCover
    {
        const int Side = 12, Samples = 432;
        const float NearRange = 12f, FarRange = 23f, RootRadius = 2.1f;
        // Allow for float rounding between the CPU and the vertex shader.
        const float NearLimit = NearRange + .01f, FarLimit = FarRange + .01f;
        enum Kind { Grass, Fern, Bloom, Pebbles, Wrack, Count }

        sealed class Batch
        {
            public readonly List<Matrix4x4> Poses;
            public readonly List<Vector4> Colors;

            public Batch(int capacity)
            {
                Poses = new List<Matrix4x4>(capacity);
                Colors = new List<Vector4>(capacity);
            }
        }

        // The receiver consumes only the first count entries, before the arrays are reused.
        delegate void Submit(Mesh model, Matrix4x4[] poses, Vector4[] colors, int count);

        sealed class Visible
        {
            public readonly Mesh Model;
            readonly Matrix4x4[] poses = new Matrix4x4[Samples];
            readonly Vector4[] colors = new Vector4[Samples];
            int count;

            public Visible(Mesh model) { Model = model; }

            public void Add(Matrix4x4 pose, Vector4 color, Submit submit)
            {
                poses[count] = pose;
                colors[count++] = color;
                if (count == Samples) Flush(submit);
            }

            public void Flush(Submit submit)
            {
                if (count == 0) return;
                submit(Model, poses, colors, count);
                count = 0;
            }
        }

        sealed class Cell
        {
            public readonly Batch[] Batches = new Batch[(int)Kind.Count];
            public Bounds Envelope;
            public bool Empty;
            public Cell()
            {
                // A sparse beach cell can be reused in a dense meadow. Avoid
                // growing and copying both grass lists as the player walks.
                for (int i = 0; i < Batches.Length; i++)
                    Batches[i] = new Batch(i == (int)Kind.Grass ? Samples : 0);
            }
        }

        readonly IslandLandscape land;
        readonly Material material;
        static readonly int CoverTint = Shader.PropertyToID("_CoverTint");
        readonly MaterialPropertyBlock block;
        readonly Submit render;
        readonly Plane[] planes = new Plane[6];
        readonly Visible[] visible = new Visible[(int)Kind.Count];
        readonly Visible sward;
        readonly Dictionary<Vector2Int, Cell> cells = new Dictionary<Vector2Int, Cell>();
        readonly Stack<Cell> free = new Stack<Cell>();
        readonly List<Vector2Int> expired = new List<Vector2Int>();
        readonly Queue<Vector2Int> pending = new Queue<Vector2Int>();
        Vector2Int centre = new Vector2Int(-1000, -1000);

        public IslandCover(IslandLandscape land)
        {
            this.land = land;
            for (int i = 0; i < visible.Length; i++) visible[i] = new Visible(Model((Kind)i));
            sward = new Visible(Model(Kind.Grass, true));
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;
            material = new Material(Resources.Load<Shader>("Cover")) { enableInstancing = true };
            material.SetVector("_CoverRanges", new Vector4(NearRange, FarRange, 0, 0));
            block = new MaterialPropertyBlock();
            render = Draw;
        }

        void Draw(Mesh model, Matrix4x4[] poses, Vector4[] colors, int count)
        {
            // Always upload the same array length. A shorter first write would
            // truncate colours when a larger batch later reused this block.
            block.SetVectorArray(CoverTint, colors);
            var draw = new RenderParams(material)
            {
                receiveShadows = true, shadowCastingMode = ShadowCastingMode.Off, matProps = block
            };
            Graphics.RenderMeshInstanced(draw, model, 0, poses, count);
        }

        public void UpdateFocus(Camera camera, float seconds)
        {
            material.SetFloat("_BreezeSeconds", seconds);
            Collect(camera, render);
        }

        void Collect(Camera camera, Submit submit)
        {
            Vector3 position = camera.transform.position;
            var here = new Vector2Int(Mathf.FloorToInt(position.x / Side), Mathf.FloorToInt(-position.z / Side));
            bool jump = (here - centre).sqrMagnitude > 2;
            if (here != centre)
            {
                centre = here;
                expired.Clear();
                foreach (Vector2Int id in cells.Keys)
                    if (Mathf.Abs(id.x - here.x) > 2 || Mathf.Abs(id.y - here.y) > 2) expired.Add(id);
                foreach (Vector2Int id in expired)
                {
                    free.Push(cells[id]);
                    cells.Remove(id);
                }
                pending.Clear();
                for (int y = -2; y <= 2; y++)
                    for (int x = -2; x <= 2; x++)
                    {
                        Vector2Int id = here + new Vector2Int(x, y);
                        if (!cells.ContainsKey(id)) pending.Enqueue(id);
                    }
            }
            while (pending.Count > 0)
            {
                Populate(pending.Dequeue());
                if (!jump) break;
            }

            // The camera can turn in place without crossing a cell edge. Only
            // non-shadow-casting plants can be rejected using the eye frustum.
            GeometryUtility.CalculateFrustumPlanes(camera, planes);
            foreach (var pair in cells)
            {
                float dx = Mathf.Max(0, Mathf.Abs(position.x - (pair.Key.x + .5f) * Side) - Side * .5f);
                float dz = Mathf.Max(0, Mathf.Abs(position.z + (pair.Key.y + .5f) * Side) - Side * .5f);
                float d2 = dx * dx + dz * dz;
                if (d2 >= FarLimit * FarLimit) continue;
                // This broad test only skips entire cells outside the current
                // view. All survivors keep the same per-root test and order.
                if (pair.Value.Empty || !GeometryUtility.TestPlanesAABB(planes, pair.Value.Envelope)) continue;
                for (int i = 0; i < visible.Length; i++)
                {
                    Batch batch = pair.Value.Batches[i];
                    for (int j = 0; j < batch.Poses.Count; j++)
                    {
                        Matrix4x4 pose = batch.Poses[j];
                        float x = position.x - pose.m03, z = position.z - pose.m23;
                        float r2 = x * x + z * z;
                        if (r2 >= FarLimit * FarLimit || Outside(pose.m03, pose.m13, pose.m23)) continue;
                        // The first 24 blades are identical. Short blades have
                        // completely collapsed beyond the inner fade radius.
                        var target = i == (int)Kind.Grass && r2 < NearLimit * NearLimit ? sward : visible[i];
                        target.Add(pose, batch.Colors[j], submit);
                    }
                }
            }
            sward.Flush(submit);
            foreach (Visible batch in visible) batch.Flush(submit);
        }

        bool Outside(float x, float y, float z)
        {
            // Root-centred sphere encloses the largest tilted clump, scale,
            // blade stretch and world-space gust. Checked on the generated meshes.
            var root = new Vector3(x, y, z);
            for (int i = 0; i < planes.Length; i++)
                if (planes[i].GetDistanceToPoint(root) < -RootRadius) return true;
            return false;
        }

        void Populate(Vector2Int id)
        {
            Cell cell = free.Count > 0 ? free.Pop() : new Cell();
            cell.Empty = true;
            cells.Add(id, cell);
            foreach (Batch batch in cell.Batches)
            {
                batch.Poses.Clear();
                batch.Colors.Clear();
            }
            if (id.x < 0 || id.y < 0 || id.x * Side >= SharedTerrain.ExtentM || id.y * Side >= SharedTerrain.ExtentM)
                return;

            var rng = new IslandStream(1701 + id.x * 1543 + id.y * 7919);
            float bottom = float.PositiveInfinity, top = float.NegativeInfinity;
            for (int i = 0; i < Samples; i++)
            {
                // Three independently jittered candidates per square metre limit
                // accidental bald spots. Large gaps follow the growth field below.
                float x = id.x * Side + i % Side + rng.Unit();
                float south = id.y * Side + i / Side % Side + rng.Unit();
                int biome = land.ClassAt(x, -south);
                if (biome != 1 && biome != 2 && biome != 3 && biome != 6) continue;
                float h = land.HeightAt(x, -south);
                if (h < -.12f) continue;
                float pocket = Mathf.Sin(.51f * x - .33f * south + 1.27f * Mathf.Sin(.61f * south + .17f * x));
                float patch = .5f + .22f * pocket + .18f * Mathf.Sin(1.51f * south - x * .32f + pocket)
                    + .10f * Mathf.Cos(x * 3.7f + south * 3.1f);
                float roll = rng.Unit();
                float scale = rng.Range(.76f, 1.24f) * (.66f + .67f * patch);
                Kind kind = Kind.Grass;
                var tint = new Color(.171f, .258f, .061f);
                if (biome == 1)
                {
                    if (h > 1.5f && patch > .62f && roll < .49f)
                    {
                        scale *= .76f;
                        tint = new Color(.504f, .395f, .163f);
                    }
                    else if (h > .12f && h < .67f && roll < .23f * patch)
                    {
                        kind = Kind.Wrack;
                        tint = new Color(.133f, .091f, .039f);
                    }
                    else if (roll < .135f * patch)
                    {
                        kind = Kind.Pebbles;
                        tint = new Color(.28f, .246f, .21f);
                    }
                    else continue;
                }
                else
                {
                    float fertility = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.07f, .53f, patch));
                    if (roll > .12f + .88f * fertility) continue;
                    if (biome == 6)
                    {
                        tint = new Color(.33f, .246f, .095f);
                        scale *= .82f;
                    }
                    else if (biome == 3)
                    {
                        tint = new Color(.12f, .18f, .045f);
                        if (roll < .19f * patch) kind = Kind.Fern;
                        else scale *= .83f;
                    }
                    else if (roll < .052f * patch) kind = Kind.Bloom;
                    else if (pocket > .62f && roll < .072f) kind = Kind.Fern;
                    if (kind == Kind.Fern) tint = new Color(.105f, .236f, .057f);
                }
                Batch batch = cell.Batches[(int)kind];
                if (kind == Kind.Grass || kind == Kind.Bloom)
                {
                    // Dry edges and greener hollow centres follow the same patch.
                    float straw = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.34f, .88f, 1f - patch + .18f * roll));
                    tint.r *= Mathf.Lerp(.78f, 1.57f, straw);
                    tint.g *= Mathf.Lerp(.97f, .88f, straw);
                    tint.b *= Mathf.Lerp(1.05f, .81f, straw);
                }
                // Tip the whole root spread onto its local ground plane. HeightAt
                // samples the same triangles as the collider, including tile seams.
                const float step = .35f;
                Vector3 normal = new Vector3(land.HeightAt(x - step, -south) - land.HeightAt(x + step, -south),
                    step * 2f, land.HeightAt(x, -south - step) - land.HeightAt(x, -south + step));
                if (normal.sqrMagnitude > .75f) continue;
                Quaternion spin = Quaternion.FromToRotation(Vector3.up, normal) * Quaternion.AngleAxis(-360f * rng.Unit(), Vector3.up);
                batch.Poses.Add(Matrix4x4.TRS(new Vector3(x, h, -south), spin, Vector3.one * scale));
                tint *= rng.Range(.72f, 1.18f);
                tint.a = rng.Unit();
                batch.Colors.Add(tint);
                bottom = Mathf.Min(bottom, h);
                top = Mathf.Max(top, h);
            }
            if (bottom > top) return;
            cell.Empty = false;
            cell.Envelope.SetMinMax(new Vector3(id.x * Side, bottom, -(id.y + 1) * Side),
                                    new Vector3((id.x + 1) * Side, top, -id.y * Side));
            // Bounds.Expand adds to the diameter. Include a rounding margin at tile seams.
            cell.Envelope.Expand(2f * (RootRadius + .01f));
        }

        static void Blade(PlantMesh mesh, Vector3 root, Vector3 side, Vector3 tip, float light, float tag)
        {
            var dark = new Color(.19f, .25f, .23f, tag);
            int a = mesh.Point(root - side, dark);
            int b = mesh.Point(root + side, dark);
            int c = mesh.Point(tip, new Color(light, light, light * .86f, tag));
            mesh.Face(a, b, c);
        }

        static void Grass(PlantMesh mesh, bool near)
        {
            // Both meshes start with identical tall blades. The near mesh also
            // carries short, spreading leaves whose UV.x selects the earlier fade.
            var rng = new IslandStream(1701);
            for (int i = 0; i < (near ? 48 : 24); i++)
            {
                bool under = i >= 24;
                int clump = i % 6;
                Vector3 anchor = PlantMesh.Ray(clump * 2.4f) * (.074f * clump);
                Vector3 ray = PlantMesh.Ray(2.39996f * i + rng.Range(-.4f, .4f));
                float splay = rng.Unit();
                float reach = (under ? .20f : .38f) * rng.Range(.78f, 1.23f);
                Vector3 root = anchor + ray * (.016f + .082f * splay) - Vector3.up * .048f;
                Vector3 side = Vector3.Cross(Vector3.up, ray) * rng.Range(.005f, .012f);
                Vector3 bend = ray * (reach * (.13f + .48f * splay)) + new Vector3(.033f, 0, -.012f);
                Vector3 mid = root + Vector3.up * (reach * .65f) + bend * .26f;
                Vector3 tip = root + Vector3.up * (reach * (1f - .52f * splay * splay)) + bend;
                Vector3 twist = side * .68f + ray * rng.Range(-.005f, .005f);
                float v = rng.Range(.69f, 1.15f);
                float gold = rng.Unit() > .86f ? 1.52f : 1f;
                Vector2 layer = under ? Vector2.right : Vector2.zero;
                int a = mesh.Point(root - side, new Color(.135f, .18f, .16f, .34f), layer);
                mesh.Point(root + side, new Color(.19f, .24f, .22f, .66f), layer);
                mesh.Point(mid - twist, new Color(.58f * v, .71f * v, .62f * v, .34f), layer);
                mesh.Point(mid + twist, new Color(.87f * v, .92f * v, .78f * v, .66f), layer);
                mesh.Point(tip, new Color(1.19f * v * gold, 1.09f * v, .78f * v, .5f), layer);
                mesh.Face(a, a + 1, a + 2);
                mesh.Face(a + 2, a + 1, a + 3);
                mesh.Face(a + 2, a + 3, a + 4);
            }
        }

        static void Fern(PlantMesh mesh)
        {
            for (int i = 0; i < 7; i++)
            {
                Vector3 ray = PlantMesh.Ray(i * 2.4f);
                Vector3 side = Vector3.Cross(Vector3.up, ray);
                float reach = .34f + .146f * Mathf.Cos(3.5f * i);
                Vector3 root = ray * .045f - Vector3.up * .048f;
                int last = -1;
                for (int j = 0; j <= 6; j++)
                {
                    float t = j / 6f;
                    Vector3 p = root + ray * (reach * t * (.55f + .45f * t))
                        + Vector3.up * (t * (.88f - (.51f + .42f * reach) * t));
                    Vector3 edge = side * (.0075f - .005f * t);
                    var stem = new Color(.29f + t, .37f + .65f * t, .21f + .63f * t, .5f);
                    int a = mesh.Point(p - edge, stem);
                    mesh.Point(p + edge, stem);
                    if (last >= 0)
                    {
                        mesh.Face(last, last + 1, a);
                        mesh.Face(a, last + 1, a + 1);
                    }
                    last = a;
                    if (j == 0 || j == 6) continue;
                    // Pairs of leaflets follow the curved spine, drooping at the rim.
                    float size = Mathf.Sin(t * Mathf.PI) * (.17f - .07f * t);
                    Vector3 vein = ray * .025f + Vector3.up * (.043f - .072f * t);
                    Vector3 lift = ray * (.042f + size * .22f) + Vector3.up * (.07f - .119f * t);
                    for (int k = -1; k <= 1; k += 2)
                    {
                        Vector3 tip = p + lift + side * (size * k) + vein * (.34f * k);
                        Vector3 mid = (p + tip) * .5f + Vector3.up * .02f;
                        int b = mesh.Point(p, new Color(.26f, .39f, .26f, .5f));
                        mesh.Point(mid - vein, new Color(.47f, .71f, .56f, .34f));
                        mesh.Point(mid + vein, new Color(.78f, .89f, .77f, .66f));
                        mesh.Point(tip, new Color(1.19f, 1.07f, .81f, .5f));
                        mesh.Face(b, b + 1, b + 2);
                        mesh.Face(b + 2, b + 1, b + 3);
                    }
                }
            }
        }

        static void Flowers(PlantMesh mesh)
        {
            for (int j = 0; j < 3; j++)
            {
                Vector3 ray = PlantMesh.Ray(j * 2.4f);
                Vector3 side = Vector3.Cross(Vector3.up, ray);
                Vector3 root = ray * (.036f * j) - Vector3.up * .037f;
                Vector3 head = root + ray * (.094f + .025f * j) + Vector3.up * (.49f + .072f * Mathf.Sin(j * 4.2f));
                Blade(mesh, root, side * .006f, head, 1f, .5f);
                Blade(mesh, root, ray * .006f, head, 1f, .5f);
                var centre = new Color(.99f, .45f, .032f, .84f);
                var petal = new Color(.93f, .89f, .78f, 1f);
                Vector3 up = (Vector3.up + ray * .52f).normalized;
                Vector3 axis = Vector3.Cross(side, up);
                float r = .034f - .004f * j;
                int disc = mesh.Point(head + up * .005f, centre);
                for (int i = 0; i < 8; i++)
                {
                    float angle = i * Mathf.PI / 4;
                    Vector3 dir = axis * Mathf.Cos(angle) + side * Mathf.Sin(angle);
                    Vector3 rim = head + dir * r + up * (.009f + .004f * Mathf.Sin(i * 2.1f));
                    Vector3 edge = Vector3.Cross(up, dir) * (r * .24f);
                    int a = mesh.Point(head + dir * (r * .36f), petal);
                    mesh.Point(rim - edge, petal);
                    mesh.Point(rim + edge, petal);
                    mesh.Face(a, a + 1, a + 2);
                    // Small conical disc bridges the bases of the eight petals.
                    float next = angle + Mathf.PI / 4;
                    mesh.Point(head + dir * (r * .36f), centre);
                    mesh.Point(head + (axis * Mathf.Cos(next) + side * Mathf.Sin(next)) * (r * .36f), centre);
                    mesh.Face(disc, a + 3, a + 4);
                }
            }
        }

        static Mesh Model(Kind kind, bool near = false)
        {
            var mesh = new PlantMesh();
            if (kind == Kind.Pebbles)
            {
                for (int k = 0; k < 3; k++)
                {
                    var p = new Vector3(.099f * k, -.014f, -.113f * (k % 2));
                    float r = .079f - k * .02f;
                    int crown = mesh.Point(p + new Vector3(.13f, .75f, -.07f) * r, new Color(1f, .94f, .9f, 0));
                    for (int i = 0; i < 6; i++)
                    {
                        Vector3 ray = PlantMesh.Ray(i * Mathf.PI / 3);
                        ray.z *= .75f;
                        ray *= r * (1f + .12f * Mathf.Cos(k + i * 2.4f));
                        mesh.Point(p + ray, new Color(.26f, .24f, .22f, 0));
                        mesh.Point(p + ray * .79f + Vector3.up * (.47f * r), new Color(.83f, .82f, .78f, 0));
                    }
                    for (int i = 0; i < 6; i++)
                    {
                        int a = crown + 1 + i * 2, b = crown + 1 + (i + 1) % 6 * 2;
                        mesh.Face(a, b, a + 1);
                        mesh.Face(b, b + 1, a + 1);
                        mesh.Face(a + 1, b + 1, crown);
                    }
                }
            }
            else if (kind == Kind.Wrack)
            {
                for (int i = 0; i < 3; i++)
                {
                    int last = -1;
                    for (int j = 0; j < 4; j++)
                    {
                        float wave = Mathf.Sin(i * 1.76f + j * 2.3f);
                        var p = new Vector3(.083f * j - .037f * i, .008f + .005f * wave, i * .042f + wave * .028f);
                        var side = new Vector3(.002f, .007f * wave, .016f - .003f * j);
                        int a = mesh.Point(p - side, new Color(.74f, .78f, .66f, 0));
                        mesh.Point(p + side, new Color(.96f, .97f, .87f, 0));
                        if (last >= 0)
                        {
                            mesh.Face(last, last + 1, a);
                            mesh.Face(a, last + 1, a + 1);
                        }
                        last = a;
                    }
                }
            }
            else if (kind == Kind.Fern)
                Fern(mesh);
            else
            {
                Grass(mesh, near);
                if (kind == Kind.Bloom) Flowers(mesh);
            }
            return mesh.Bake(near ? "Short and tall grass" : kind.ToString(), .31f);
        }
    }
}
