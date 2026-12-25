using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Skifia.Prototypes
{
    // One reusable mesh per design, including both states of the sliding door.
    // The session owns the instances. This cache owns the meshes, paints and atlas.
    public sealed class BuildArt : IDisposable
    {
        readonly Dictionary<(Part, Grade, bool), Model> models = new Dictionary<(Part, Grade, bool), Model>();
        Texture2D atlas;
        Material matte, steel, ghost;

        public GameObject Create(Transform parent, Piece p, bool preview)
        {
            var key = (p.Kind, p.Tier, p.Open);
            if (!models.TryGetValue(key, out Model model))
            {
                model = new Model(p);
                models.Add(key, model);
            }
            var root = Child(parent, p.Kind.ToString());
            var skin = Child(root.transform, "Finish");
            skin.AddComponent<MeshFilter>().sharedMesh = model.Mesh;
            var renderer = skin.AddComponent<MeshRenderer>();
            if (preview)
            {
                renderer.sharedMaterial = Ghost;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }
            else
            {
                renderer.sharedMaterial = Solid(p.Tier);
                foreach (var box in model.Boxes)
                {
                    var shape = Child(root.transform, "Contact");
                    shape.transform.localPosition = box.center;
                    shape.transform.localRotation = box.rotation;
                    shape.AddComponent<BoxCollider>().size = box.size;
                }
            }
            return root;
        }

        internal Material Solid(Grade grade)
        {
            if (atlas == null)
            {
                atlas = MakeAtlas();
                matte = Finish(false);
                steel = Finish(true);
            }
            return grade >= Grade.Sheet ? steel : matte;
        }

        static GameObject Child(Transform parent, string name)
        {
            var obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            return obj;
        }

        Material Finish(bool metal)
        {
            var paint = new Material(Resources.Load<Material>("FieldLit")) { enableInstancing = true };
            paint.SetTexture("_BaseMap", atlas);
            paint.SetFloat("_Smoothness", metal ? .43f : .22f);
            paint.SetFloat("_Metallic", metal ? .54f : 0f);
            return paint;
        }

        internal Material Ghost
        {
            get
            {
                if (ghost == null) ghost = new Material(Resources.Load<Material>("BuildGhost"));
                return ghost;
            }
        }

        public void Tint(bool valid) => Ghost.SetColor("_BaseColor", valid
            ? new Color(.32f, 1f, .79f, .34f) : new Color(1f, .31f, .13f, .39f));

        static void Release(Object resource)
        {
            if (resource == null) return;
            if (Application.isPlaying) Object.Destroy(resource);
            else Object.DestroyImmediate(resource);
        }

        public void Dispose()
        {
            foreach (var model in models.Values) Release(model.Mesh);
            models.Clear();
            Release(ghost);
            Release(steel);
            Release(matte);
            Release(atlas);
            ghost = steel = matte = null;
            atlas = null;
        }

        enum FinishId { Willow, Oak, Granite, Zinc, Armour, Iron, Cord, Ochre }

        // Rows run along the grain. Inset the UVs so the small mip levels have
        // a gutter. Cache a single 1.33 MiB texture, discarding the CPU copy.
        static Texture2D MakeAtlas()
        {
            Color32[] palette = {
                new Color32(157, 116, 77, 255), new Color32(180, 128, 84, 255),
                new Color32(144, 139, 131, 255), new Color32(135, 145, 144, 255),
                new Color32(72, 91, 94, 255), new Color32(62, 61, 54, 255),
                new Color32(213, 176, 117, 255), new Color32(205, 116, 49, 255)
            };
            const int size = 512, band = 64;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                int row = y / band;
                var finish = (FinishId)row;
                float veil = Mathf.PerlinNoise(x * .033f, y * .084f);
                float grain = Mathf.PerlinNoise(x * .48f, y * .51f) - .5f;
                float shade = .81f + veil * .29f + grain * .25f;
                Color color = palette[row];
                if (finish == FinishId.Willow || finish == FinishId.Oak)
                {
                    float fibre = y + 6f * veil + .9f * Mathf.Sin(x * .027f);
                    float lines = Mathf.PerlinNoise(x * .013f, fibre * .6f);
                    shade += .46f * (lines - .5f) - .15f * Mathf.Pow(Mathf.Abs(Mathf.Sin(fibre)), 12);
                    if (finish == FinishId.Willow) shade += .42f * grain;
                }
                else if (finish == FinishId.Granite)
                    shade += .58f * grain - .16f * Mathf.Max(0f, Mathf.Sin(x * .044f + y * .21f + 5 * veil));
                else if (finish == FinishId.Cord)
                    shade += .14f * Mathf.Sin((x + y) * .64f);
                else
                {
                    float scratch = Mathf.PerlinNoise(x * .018f, y * .92f);
                    shade += (scratch - .5f) * .19f;
                    float rust = Mathf.SmoothStep(0, 1, (veil + .27f * grain - .60f) * 4);
                    color = Color.Lerp(color, new Color(.52f, .26f, .14f), rust * (finish == FinishId.Zinc ? .85f : .23f));
                }
                pixels[y * size + x] = new Color(color.r * shade, color.g * shade, color.b * shade);
            }
            var map = new Texture2D(size, size, TextureFormat.RGBA32, true)
                { name = "Coastal construction", wrapMode = TextureWrapMode.Clamp, anisoLevel = 4 };
            map.SetPixels32(pixels);
            map.Apply(true, true);
            return map;
        }

        sealed class Model
        {
            public readonly Mesh Mesh;
            public readonly List<(Vector3 center, Vector3 size, Quaternion rotation)> Boxes =
                new List<(Vector3, Vector3, Quaternion)>();
            readonly FinishId face, trim;
            readonly Grade tier;
            readonly List<Vector3> points = new List<Vector3>();
            readonly List<Vector2> uv = new List<Vector2>();
            readonly List<int> triangles = new List<int>();
            int seed;

            public Model(Piece p)
            {
                tier = p.Tier;
                face = (FinishId)tier;
                trim = tier switch
                {
                    Grade.Twig => FinishId.Cord,
                    Grade.HQM => FinishId.Ochre,
                    _ => FinishId.Iron
                };
                switch (p.Kind)
                {
                    case Part.Foundation: Piles(); Deck(0); break;
                    case Part.Pillar: Piles(); break;
                    case Part.Balcony: Deck(0); break;
                    case Part.Floor: Deck(2.8f); break;
                    case Part.Rail: Rail(); break;
                    case Part.Wall: Wall(false, false); break;
                    case Part.Door: Wall(true, p.Open); break;
                    case Part.Roof: Roof(); break;
                    case Part.Stairs: Stairs(); break;
                    case Part.Chest: Chest(); break;
                    default: throw new ArgumentOutOfRangeException(nameof(p));
                }
                Mesh = new Mesh { name = $"{p.Kind} · {tier}" };
                Mesh.SetVertices(points);
                Mesh.SetUVs(0, uv);
                Mesh.SetTriangles(triangles, 0);
                Mesh.RecalculateNormals();
                Mesh.UploadMeshData(true);
                // Models live for the duration of a session, not just this placement.
                points = null;
                triangles = null;
                uv = null;
            }

            void Box(Vector3 center, Vector3 size) => Boxes.Add((center, size, Quaternion.identity));

            void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d, FinishId tone, bool cap = false)
            {
                int i = points.Count;
                float u = .023f + (seed % 7) * .02f;
                float v = ((int)tone + .11f + (seed % 5) * .035f) / 8;
                float end = u + (cap ? .14f : .81f);
                points.Add(a); uv.Add(new Vector2(u, v));
                points.Add(b); uv.Add(new Vector2(u, v + .075f));
                points.Add(c); uv.Add(new Vector2(end, v + .075f));
                triangles.Add(i); triangles.Add(i + 1); triangles.Add(i + 2);
                if (cap) return;
                points.Add(d); uv.Add(new Vector2(end, v));
                triangles.Add(i); triangles.Add(i + 2); triangles.Add(i + 3);
            }

            // Closed eight-sided sections. Round peeled poles taper slightly,
            // sawn timber, masonry and metal have narrow bevels to catch the sun.
            void Beam(Vector3 middle, float length, float height, float depth, Quaternion turn, FinishId tone)
            {
                seed++;
                bool round = (tone == FinishId.Willow || tone == FinishId.Cord) &&
                    Mathf.Max(height, depth) < 2.2f * Mathf.Min(height, depth);
                float h = height * .5f, d = depth * .5f;
                float cut = Mathf.Min(.016f, .28f * Mathf.Min(h, d));
                float taper = round ? .87f + .02f * (seed % 5) : 1f;
                Vector3 axis = turn * Vector3.right * (.5f * length);
                Vector3 Cross(int i)
                {
                    if (round)
                    {
                        float angle = i * (Mathf.PI / 4f);
                        float radius = 1 + .028f * Mathf.Cos(seed * .5f + 5 * angle);
                        return turn * new Vector3(0, h * Mathf.Cos(angle) * radius, d * Mathf.Sin(angle) * radius);
                    }
                    float y = i == 0 || i == 7 ? h : i == 1 || i == 6 ? h - cut
                        : i == 3 || i == 4 ? -h : -h + cut;
                    float z = i < 4 ? d : -d;
                    if (i == 0 || i == 3 || i == 4 || i == 7) z -= Mathf.Sign(z) * cut;
                    return turn * new Vector3(0, y, z);
                }
                Vector3 a = Cross(0);
                for (int i = 1; i <= 8; ++i)
                {
                    Vector3 b = Cross(i % 8);
                    Vector3 left = middle - axis, right = middle + axis;
                    Face(left + a, left + b, right + b * taper, right + a * taper, tone);
                    Face(left, left + b, left + a, default, tone, true);
                    Face(right, right + a * taper, right + b * taper, default, tone, true);
                    a = b;
                }
            }

            void Board(float x, float y, float z, float w, float h, float d, FinishId tone) =>
                Beam(new Vector3(x, y, z), w, h, d, Quaternion.identity, tone);

            void Brace(Vector3 a, Vector3 b, float width, float depth, FinishId tone) =>
                Beam((a + b) * .5f, (b - a).magnitude, width, depth, Quaternion.FromToRotation(Vector3.right, b - a), tone);

            void Post(float x, float z, float bottom, float top, float width, float depth) =>
                Brace(new Vector3(x, bottom, z), new Vector3(x, top, z), width, depth, face);

            void Deck(float top)
            {
                int n = tier switch { Grade.Twig => 24, Grade.Wood => 14, Grade.Stone => 8, _ => 5 };
                float pitch = 3f / n;
                for (int i = 0; i < n; ++i)
                {
                    float z = (i + .5f) * pitch - 1.5f;
                    if (tier == Grade.Stone)
                    {
                        int slabs = 3 + i % 2;
                        for (int k = 0; k < slabs; ++k)
                            Board((k + .5f) * 3 / slabs - 1.5f, top - .084f, z, 3f / slabs - .009f, .168f, pitch - .006f, face);
                    }
                    else Board(0, top - .065f, z, 2.996f, .13f, pitch - .003f, face);
                }
                for (int s = -1; s <= 1; s += 2)
                {
                    Board(0, top - .136f, s * 1.441f, 2.998f, .064f, .114f, face);
                    Brace(new Vector3(s * 1.39f, top - .138f, -1.499f),
                        new Vector3(s * 1.39f, top - .138f, 1.499f), .064f, .117f, face);
                    if (tier == Grade.Twig || tier >= Grade.Sheet)
                        Brace(new Vector3(s * 1.26f, top - .013f, -1.49f),
                            new Vector3(s * 1.26f, top - .013f, 1.49f), .033f, .05f, trim);
                }
                Box(new Vector3(0, top - .085f, 0), new Vector3(3, .17f, 3));
            }

            void Piles()
            {
                for (int s = -1; s <= 1; s += 2)
                {
                    float z = s * 1.22f;
                    for (int side = -1; side <= 1; side += 2)
                    {
                        float x = side * 1.22f;
                        Post(x, z, -1.65f, -.17f, .22f, .22f);
                        Box(new Vector3(x, -.91f, z), new Vector3(.22f, 1.48f, .22f));
                        for (int i = 0; i < 3; i++)
                            Board(x, -.39f - i * .04f, z, .243f, .036f, .24f, trim);
                    }
                    Board(0, -.27f, z, 2.89f, .20f, .21f, face);
                    Box(new Vector3(0, -.27f, z), new Vector3(2.89f, .2f, .21f));
                    Brace(new Vector3(-1.23f * s, -1.27f, z), new Vector3(1.23f * s, -.3f, z), .14f, .16f, face);
                    Brace(new Vector3(z, -.27f, -1.21f), new Vector3(z, -.27f, 1.21f), .20f, .2f, face);
                    Box(new Vector3(z, -.27f, 0), new Vector3(.2f, .2f, 2.42f));
                }
            }

            void Rail()
            {
                for (int i = 0; i < 7; ++i)
                {
                    float x = (i - 3) * .47f;
                    Post(x, 1.41f, 0, 1f, .093f, .095f);
                    if (tier == Grade.Twig)
                        for (int j = 0; j < 3; j++)
                            Board(x, .81f + j * .034f, 1.365f, .117f, .031f, .06f, trim);
                }
                Board(0, .961f, 1.41f, 2.995f, .113f, .15f, face);
                Board(0, .27f, 1.37f, 2.99f, .101f, .085f, face);
                Board(0, .58f, 1.37f, 2.99f, .094f, .085f, tier == Grade.Twig ? trim : face);
                Box(new Vector3(0, .51f, 1.41f), new Vector3(3, 1.02f, .18f));
            }

            void Wall(bool door, bool open)
            {
                const float jamb = .66f;
                if (door)
                {
                    for (int s = -1; s <= 1; s += 2)
                    {
                        Infill(1.08f * s, .81f, 0, 2.77f);
                        Post(jamb * s, 1.41f, 0, 2.8f, .12f, .17f);
                        Box(new Vector3(1.05f * s, 1.09f, 1.41f), new Vector3(.9f, 2.18f, .18f));
                        float x = s * (open ? 1.001f : .301f);
                        for (int i = 0; i < 5; i++)
                            Board(x, .232f + .422f * i, 1.368f, .594f, .418f, .065f, face);
                        for (int j = 0; j < 3; j++)
                            Board(x, .12f + .94f * j, 1.336f, .6f, .09f, .03f, trim);
                        Board(x - s * .222f, 1.02f, 1.334f, .054f, .35f, .027f, FinishId.Ochre);
                    }
                    Infill(0, 1.2f, 2.18f, .61f);
                    Board(0, 2.24f, 1.41f, 1.51f, .12f, .17f, face);
                    Box(new Vector3(0, 2.49f, 1.41f), new Vector3(3, .62f, .18f));
                    if (!open) Box(new Vector3(0, 1.09f, 1.368f), new Vector3(1.2f, 2.18f, .08f));
                }
                else
                {
                    Infill(0, 2.99f, 0, 2.8f);
                    if (tier != Grade.Stone)
                        Brace(new Vector3(-1.36f, .1f, 1.36f), new Vector3(1.36f, 2.69f, 1.36f), .106f, .056f, face);
                    Box(new Vector3(0, 1.4f, 1.41f), new Vector3(3, 2.8f, .18f));
                }
                for (int s = -1; s <= 1; s += 2)
                {
                    Post(1.408f * s, 1.41f, 0, 2.8f, .166f, .168f);
                    if (door) Board(1.05f * s, .07f, 1.41f, .888f, .14f, .167f, face);
                }
                Board(0, 2.728f, 1.41f, 2.988f, .14f, .167f, face);
                if (!door) Board(0, .07f, 1.41f, 2.988f, .14f, .167f, face);
            }

            void Infill(float x, float w, float bottom, float h)
            {
                if (tier == Grade.Twig)
                {
                    int poles = Mathf.CeilToInt(w / .111f);
                    for (int i = 0; i < poles; i++)
                        Post(x - w / 2 + (i + .5f) * w / poles, 1.44f, bottom,
                            bottom + h - .035f * (1 + i % 3), w / poles * .98f, .096f);
                    for (int i = 1; i <= 2; i++)
                    for (int wrap = -1; wrap <= 1; wrap++)
                        Board(x, bottom + h * i / 3 + wrap * .031f, 1.401f, w, .03f, .034f, trim);
                    return;
                }
                // Recess the mortar behind the irregular joints. Without a
                // backing strip the sun would shine right through the masonry.
                if (tier == Grade.Stone) Board(x, bottom + h * .5f, 1.44f, w, h, .06f, FinishId.Iron);
                int rows = Mathf.CeilToInt(h / .282f);
                for (int i = 0; i < rows; ++i)
                {
                    float y = bottom + h * (i + .5f) / rows;
                    int blocks = tier == Grade.Stone ? Mathf.CeilToInt(w / .84f) + i % 2 : 1;
                    float start = x - w * .5f;
                    for (int b = 0; b < blocks; b++)
                    {
                        float end = x - w * .5f + w * (b + 1) / blocks;
                        if (b + 1 < blocks) end += w / blocks * .18f * Mathf.Sin(2.8f * i + 4.87f * b);
                        Board((start + end) * .5f, y, 1.44f, end - start - .004f,
                            h / rows - .004f, .106f + .008f * Mathf.Sin(i + b), face);
                        start = end;
                    }
                }
                if (tier >= Grade.Sheet)
                {
                    int ribs = Mathf.CeilToInt(w / (tier == Grade.Sheet ? .18f : .65f));
                    for (int i = 0; i < ribs; i++)
                        Brace(new Vector3(x - w / 2 + w * (i + .5f) / ribs, bottom, 1.371f),
                            new Vector3(x - w / 2 + w * (i + .5f) / ribs, bottom + h, 1.371f),
                            tier == Grade.Sheet ? .043f : .094f, .05f, tier == Grade.Sheet ? face : trim);
                }
            }

            void Stairs()
            {
                const float rise = 2.8f, run = 3;
                for (int i = 0; i < 16; ++i)
                {
                    float y = rise * (i + .5f) / 16;
                    float z = run * (i + .5f) / 16 - 1.5f;
                    Board(0, y - .003f, z, 1.64f, .092f, run / 16 - .002f, face);
                    Board(0, y + .032f, z - .067f, 1.639f, .03f, .048f, trim);
                }
                for (int s = -1; s <= 1; s += 2)
                    Brace(new Vector3(.694f * s, .047f, -1.4f), new Vector3(.694f * s, 2.62f, 1.4f), .126f, .153f, face);
                // A single walkable slope prevents catching the capsule on each tread.
                float length = Mathf.Sqrt(run * run + rise * rise);
                Quaternion slope = Quaternion.Euler(-Mathf.Atan2(rise, run) * Mathf.Rad2Deg, 0, 0);
                Vector3 center = new Vector3(0, rise * .5f, 0) - slope * Vector3.up * .065f;
                Boxes.Add((center, new Vector3(1.64f, .13f, length - .012f), slope));
            }

            void Roof()
            {
                for (int s = -1; s <= 1; s += 2)
                {
                    Quaternion pitch = Quaternion.Euler(0, 0, -s * 20f);
                    Vector3 center = new Vector3(s * .737f, 3.13f, 0);
                    for (int j = 0; j < 11; ++j)
                    {
                        float z = 2.988f * ((j + .5f) / 11 - .5f);
                        Beam(center + Vector3.forward * z, 1.558f, .129f, .268f, pitch, face);
                    }
                    Boxes.Add((center, new Vector3(1.558f, .132f, 2.99f), pitch));
                    for (int side = -1; side <= 1; side += 2)
                        Beam(center + Vector3.forward * (side * 1.44f), 1.55f, .17f, .105f, pitch, face);
                }
                Brace(new Vector3(0, 3.445f, -1.497f), new Vector3(0, 3.445f, 1.497f), .098f, .137f, trim);
            }

            void Chest()
            {
                for (int i = 0; i < 5; ++i)
                    Board(0, .064f + i * .129f, 0, 1.076f, .127f, .68f, face);
                for (int s = -1; s <= 1; s += 2)
                {
                    Board(0, .631f, s * .334f, 1.12f, .084f, .052f, FinishId.Iron);
                    for (int side = -1; side <= 1; side += 2)
                        Board(s * .408f, .33f, side * .34f, .067f, .628f, .034f, trim);
                    Board(s * .408f, .644f, 0, .067f, .069f, .71f, trim);
                }
                Board(0, .496f, -.338f, .151f, .18f, .043f, FinishId.Iron);
                Board(0, .457f, -.35f, .072f, .095f, .021f, FinishId.Ochre);
                Box(new Vector3(0, .34f, 0), new Vector3(1.12f, .68f, .72f));
            }
        }
    }
}
