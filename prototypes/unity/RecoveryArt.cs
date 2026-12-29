using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Skifia.Prototypes
{
    // A single immutable mesh per design. Draw submits only the current frame,
    // so taking an item, changing saves or expiring a marker leaves no prop.
    internal sealed class RecoveryArt : System.IDisposable
    {
        enum Model { Pack, Hatchet, Torch, Wood, Shale, Linen, Scrap, Garment, Roll, Bed, Fitting }
        enum Tint { Ochre, Canvas, Leather, Webbing, Brass, Nickel, Flax, Orange,
                    Indigo, Sea, Moss, Sage, Oak, Split, Slate, Rust }

        readonly Transform parent;
        readonly IslandLandscape land;
        readonly Mesh[] models = new Mesh[(int)Model.Fitting + 1];
        readonly Texture2D atlas;
        readonly Material cloth;
        readonly RenderParams draw;

        internal RecoveryArt(Transform parent, IslandWorld world = null)
        {
            this.parent = parent;
            land = world?.Land;
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;
            atlas = Atlas();
            cloth = new Material(Resources.Load<Material>("FieldLit")) { name = "Salvage and bedding" };
            cloth.SetTexture("_BaseMap", atlas);
            cloth.SetFloat("_Smoothness", .22f);
            draw = new RenderParams(cloth) { receiveShadows = true, shadowCastingMode = ShadowCastingMode.On };
            var g = new Geometry();
            for (int i = 0; i < models.Length; i++)
            {
                var model = (Model)i;
                switch (model)
                {
                    case Model.Pack: Rucksack(g); break;
                    case Model.Roll: SleepingBag(g); break;
                    case Model.Bed: Cot(g); break;
                    case Model.Fitting: g.Fitting(); break;
                    default: Loose(g, model); break;
                }
                models[i] = g.Finish(model.ToString());
            }
        }

        internal void Draw(InventoryState items, Vector3 eye, float seconds)
        {
            if (!cloth || !parent || !parent.gameObject.activeInHierarchy || items == null) return;
            if (items.Roll is RecoveryPoint roll) Place(Model.Roll, roll, eye);
            if (items.Bed is RecoveryPoint bed) Place(Model.Bed, bed, eye);
            var deaths = items.Deaths;
            for (int i = 0; i < deaths.Count; i++)
            {
                var death = deaths[i];
                if (death.RemainingTicks <= 0) continue;
                float yaw = death.Id % 24 * 137.5f;
                if (death.PackCount > 0)
                    Place(Model.Pack, death.Pack, eye, yaw, death.Water, seconds);
                if (death.HeldCount > 0 && death.Held != ItemId.Empty)
                    Place(Design(death.Held), death.Loose, eye, yaw + 63f);
            }
        }

        static Model Design(ItemId item)
        {
            switch (item)
            {
                case ItemId.StoneTool: return Model.Hatchet;
                case ItemId.Torch: return Model.Torch;
                case ItemId.Wood: return Model.Wood;
                case ItemId.Stone: return Model.Shale;
                case ItemId.Cloth: return Model.Linen;
                case ItemId.Scrap: return Model.Scrap;
                case ItemId.Fitting: return Model.Fitting;
                default: return Model.Garment;
            }
        }

        void Place(Model model, RecoveryPoint point, Vector3 eye, float yaw = 0, bool floating = false, float seconds = 0)
        {
            var p = new Vector3(point.X, point.Y, point.Z);
            float range = model == Model.Pack || model == Model.Roll || model == Model.Bed ? 48 : 24;
            if ((p - eye).sqrMagnitude > range * range) return;
            Quaternion q = Quaternion.Euler(0, yaw, 0);
            if (floating)
            {
                // Only the visual moves. Keep the base in the water, even at
                // the crest. Simulation time holds this pose during pauses.
                float phase = 2.1f * seconds + p.x * .4f + p.z * .25f;
                p.y += .032f * Mathf.Sin(phase) - .055f;
                q *= Quaternion.Euler(3 * Mathf.Cos(phase), 0, 4 * Mathf.Sin(phase * .8f));
            }
            else if (land != null)
            {
                // RecoveryWorld places solid-ground targets on the terrain.
                float dx = land.HeightAt(p.x - .3f, p.z) - land.HeightAt(p.x + .3f, p.z);
                float dz = land.HeightAt(p.x, p.z - .3f) - land.HeightAt(p.x, p.z + .3f);
                q = Quaternion.FromToRotation(Vector3.up, new Vector3(dx, .6f, dz).normalized) * q;
            }
            Graphics.RenderMesh(draw, models[(int)model], 0, Matrix4x4.TRS(p, q, Vector3.one));
        }

        static void Release(Object resource)
        {
            if (!resource) return;
            if (Application.isPlaying) Object.Destroy(resource);
            else Object.DestroyImmediate(resource);
        }

        public void Dispose()
        {
            foreach (var mesh in models) Release(mesh);
            Release(cloth);
            Release(atlas);
        }

        // Sixteen padded 64 px swatches. Vary warp and weft, the grain of
        // split timber and the uneven scale on exposed metal independently.
        static Texture2D Atlas()
        {
            int[] colours = {
                0xc9894a, 0xe4ad66, 0x805232, 0x383b36, 0xd9a452, 0xb4c1ba, 0xe6d6b4, 0xe77534,
                0x304e60, 0x507d87, 0x526046, 0x879365, 0x935734, 0xc48e56, 0x808e90, 0xb35633
            };
            const int size = 256;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                int slot = y / 64 * 4 + x / 64;
                int rgb = colours[slot];
                float broad = Mathf.PerlinNoise(x * .11f, y * .08f);
                float fleck = Mathf.PerlinNoise(x * .55f, y * .52f) - .5f;
                float value = .85f + .3f * broad + .19f * fleck;
                var tint = (Tint)slot;
                if (tint == Tint.Oak || tint == Tint.Split)
                    value += .46f * (Mathf.PerlinNoise(x * .052f, y * .61f + broad * 2) - .5f);
                else if (tint == Tint.Rust || tint == Tint.Slate || tint == Tint.Nickel)
                    value += fleck * .42f;
                else
                    value += ((x + y) & 1) == 0 ? .055f : -.055f;
                pixels[y * size + x] = new Color((rgb >> 16) * value / 255f,
                    ((rgb >> 8) & 255) * value / 255f, (rgb & 255) * value / 255f);
            }
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, true)
                { name = "Waxed canvas, cord and worn metal", wrapMode = TextureWrapMode.Clamp };
            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            return texture;
        }

        static void Rucksack(Geometry g)
        {
            // Match the ochre flap, paired buckles and raised grip of the belt icon.
            g.Pad(0, .234f, 0, .38f, .456f, .27f, Tint.Ochre);
            g.Pad(0, .046f, 0, .39f, .092f, .28f, Tint.Leather);
            g.Pad(0, .403f, -.008f, .402f, .178f, .31f, Tint.Canvas);
            g.Pad(0, .176f, -.15f, .263f, .185f, .108f, Tint.Leather);
            g.Pad(0, .237f, -.164f, .274f, .073f, .098f, Tint.Ochre);
            g.Bar(0, .207f, -.215f, .068f, .032f, .01f, Tint.Brass);
            g.Pad(0, .549f, 0, .156f, .03f, .035f, Tint.Leather);
            for (int s = -1; s <= 1; s += 2)
            {
                float x = s * .112f;
                g.Bar(s * .063f, .512f, 0, .024f, .074f, .031f, Tint.Webbing);
                g.Pad(s * .202f, .165f, 0, .112f, .222f, .196f, Tint.Ochre);
                g.Pad(s * .206f, .25f, 0, .116f, .062f, .206f, Tint.Canvas);
                g.Bar(s * .259f, .182f, 0, .01f, .085f, .039f, Tint.Webbing);
                g.Bar(s * .265f, .201f, 0, .009f, .024f, .05f, Tint.Brass);
                g.Bar(x, .494f, -.008f, .041f, .013f, .249f, Tint.Webbing);
                g.Bar(x, .401f, -.162f, .041f, .13f, .018f, Tint.Webbing);
                g.Bar(x, .467f, -.14f, .041f, .023f, .06f, Tint.Webbing, 0, -42);
                g.Bar(x, .366f, -.175f, .059f, .046f, .014f, Tint.Nickel);
                g.Bar(x, .366f, -.183f, .038f, .02f, .006f, Tint.Webbing);
                g.Pad(x, .252f, .136f, .065f, .4f, .067f, Tint.Webbing);
                g.Bar(x, .31f, .169f, .067f, .034f, .008f, Tint.Orange);
            }
            // High-contrast twin bars identify the salvage bag from above.
            g.Bar(0, .496f, -.075f, .151f, .012f, .046f, Tint.Orange);
            g.Bar(0, .496f, -.023f, .151f, .012f, .018f, Tint.Flax);
        }

        static void Loose(Geometry g, Model model)
        {
            switch (model)
            {
                case Model.Hatchet:
                    g.Pad(-.02f, .049f, 0, .445f, .058f, .045f, Tint.Split, true, 0, 6);
                    g.Pad(.138f, .069f, -.023f, .218f, .098f, .111f, Tint.Slate, false, 90);
                    g.Pad(.138f, .069f, -.134f, .082f, .084f, .115f, Tint.Nickel, yaw: 90, blade: true);
                    for (int i = -1; i <= 1; i++)
                        g.Pad(.136f + i * .02f, .07f, 0, .019f, .12f, .162f, Tint.Flax, true, i * 9);
                    break;
                case Model.Torch:
                    // An extinguished, tarred head with pale overlapping turns.
                    g.Pad(-.054f, .058f, 0, .53f, .063f, .069f, Tint.Oak, true, 0, 6);
                    g.Pad(.218f, .086f, 0, .19f, .16f, .157f, Tint.Webbing, true);
                    for (int i = 0; i < 5; i++)
                        g.Pad(.104f + i * .032f, .081f, 0, .039f, .116f + i * .016f, .116f + i * .016f,
                            i == 3 ? Tint.Orange : Tint.Flax, true, -8);
                    break;
                case Model.Wood:
                    g.Pad(.008f, .056f, .056f, .48f, .111f, .11f, Tint.Split, true);
                    g.Pad(-.028f, .056f, -.056f, .46f, .114f, .111f, Tint.Oak, true);
                    g.Pad(.035f, .142f, 0, .42f, .102f, .102f, Tint.Split, true);
                    for (int s = -1; s <= 1; s += 2)
                        g.Pad(s * .119f, .094f, 0, .031f, .217f, .246f, Tint.Flax, true);
                    break;
                case Model.Shale:
                    g.Pad(-.054f, .067f, .023f, .252f, .154f, .223f, Tint.Slate, false, -28);
                    g.Pad(.104f, .054f, -.036f, .197f, .132f, .16f, Tint.Nickel, false, 32);
                    g.Pad(.027f, .121f, .002f, .15f, .095f, .173f, Tint.Slate, false, 7);
                    break;
                case Model.Scrap:
                    g.Bar(0, .031f, 0, .318f, .05f, .187f, Tint.Rust, -12);
                    g.Bar(.02f, .071f, .024f, .305f, .041f, .063f, Tint.Nickel, 36);
                    g.Bar(0, .1f, 0, .328f, .035f, .082f, Tint.Slate, -19);
                    g.Pad(.041f, .109f, 0, .044f, .112f, .15f, Tint.Rust, true, -19);
                    break;
                default:
                    bool linen = model == Model.Linen;
                    g.Pad(0, .038f, 0, .362f, .076f, .258f, linen ? Tint.Indigo : Tint.Moss);
                    g.Pad(.013f, .093f, .002f, .345f, .059f, .249f, linen ? Tint.Flax : Tint.Sage);
                    g.Pad(0, .15f, -.01f, .38f, .114f, .196f, linen ? Tint.Flax : Tint.Moss, true);
                    for (int s = -1; s <= 1; s += 2)
                        g.Pad(s * .114f, .106f, 0, .036f, .215f, .268f, linen ? Tint.Indigo : Tint.Leather);
                    break;
            }
        }

        static void SleepingBag(Geometry g)
        {
            g.Pad(0, .037f, 0, .768f, .08f, 1.94f, Tint.Moss);
            g.Pad(0, .082f, .705f, .638f, .11f, .423f, Tint.Flax);
            // Overlapping quilted baffles narrow towards the feet.
            for (int i = 0; i < 7; i++)
            {
                float w = .631f + i * .03f;
                float z = -.846f + i * .212f;
                g.Pad(0, .097f, z, w, .137f, .232f, i == 0 ? Tint.Moss : Tint.Sage);
                g.Pad(w * .406f, .164f, z, .023f, .014f, .216f, Tint.Webbing);
            }
            g.Pad(0, .137f, .5f, .813f, .116f, .155f, Tint.Moss);
            g.Bar(.334f, .201f, .486f, .037f, .018f, .117f, Tint.Orange);
        }

        static void Cot(Geometry g)
        {
            for (int s = -1; s <= 1; s += 2)
            {
                g.Bar(s * .426f, .264f, 0, 1.91f, .134f, .065f, Tint.Oak, 90);
                g.Bar(0, .264f, s * .936f, .836f, .132f, .061f, Tint.Split);
                for (int e = -1; e <= 1; e += 2)
                {
                    float height = e < 0 ? .371f : .649f;
                    g.Bar(s * .415f, height * .5f, e * .92f, .096f, height, .096f, Tint.Oak);
                    g.Bar(s * .415f, .273f, e * .92f, .102f, .054f, .102f, Tint.Webbing);
                }
            }
            g.Bar(0, .54f, .92f, .805f, .143f, .063f, Tint.Split);
            g.Pad(0, .336f, 0, .853f, .158f, 1.824f, Tint.Flax);
            g.Pad(-.022f, .45f, .658f, .636f, .144f, .345f, Tint.Canvas, false, -5);
            g.Pad(0, .417f, -.217f, .897f, .123f, 1.427f, Tint.Indigo);
            g.Pad(0, .461f, .343f, .916f, .091f, .197f, Tint.Sea);
            for (int s = -1; s <= 1; s += 2)
                g.Bar(0, .48f, -.584f + s * .057f, .787f, .009f, .04f, Tint.Flax);
        }

        // Sweep a clockwise profile seen from the left end along local X.
        // Split the normals at each fold. Only the cap fans share vertices.
        sealed class Geometry
        {
            readonly List<Vector3> vertices = new List<Vector3>();
            readonly List<Vector2> uv = new List<Vector2>();
            readonly List<int> triangles = new List<int>();
            readonly Vector3[] left = new Vector3[12], right = new Vector3[12];
            readonly Vector3[] start = new Vector3[8], end = new Vector3[8];
            Vector2 origin;

            public Mesh Finish(string name)
            {
                var mesh = new Mesh { name = name };
                mesh.SetVertices(vertices);
                mesh.SetUVs(0, uv);
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateNormals();
                mesh.UploadMeshData(true);
                vertices.Clear();
                triangles.Clear();
                uv.Clear();
                return mesh;
            }

            public void Bar(float x, float y, float z, float w, float h, float d, Tint tint, float yaw = 0, float roll = 0)
            {
                Sweep(new Vector3(x, y, z), new Vector3(w, h, d) * .5f, tint,
                    Quaternion.Euler(roll, yaw, 0), 4, false);
            }

            public void Pad(float x, float y, float z, float w, float h, float d, Tint tint,
                bool round = false, float yaw = 0, float tilt = 0, bool blade = false)
            {
                Sweep(new Vector3(x, y, z), new Vector3(w, h, d) * .5f, tint,
                    Quaternion.Euler(0, yaw, tilt), 8, round, blade);
            }

            static Vector2 Swatch(Tint tint) =>
                new Vector2((int)tint % 4, (int)tint / 4) * .25f + Vector2.one * .025f;

            // Sweep the two brass flanges and the nickel band, then return
            // through the bore so both ends are open from every viewpoint.
            public void Fitting()
            {
                const int sides = 12;
                void Ring(Vector3[] points, float x, float radius)
                {
                    for (int i = 0; i < sides; i++)
                    {
                        float angle = i * 2 * Mathf.PI / sides;
                        points[i] = new Vector3(x, .11f + radius * Mathf.Cos(angle), radius * Mathf.Sin(angle));
                    }
                }
                void Band(float x, float radius, Tint tint)
                {
                    origin = Swatch(tint);
                    Ring(right, x, radius);
                    for (int i = 0; i < sides; i++) Quad(left, right, i, (i + 1) % sides);
                    right.CopyTo(left, 0);
                }
                Ring(left, -.117f, .055f);
                Band(-.117f, .100f, Tint.Brass);
                Band(-.107f, .110f, Tint.Brass);
                Band(-.086f, .110f, Tint.Brass);
                Band(-.081f, .085f, Tint.Brass);
                Band(-.026f, .085f, Tint.Brass);
                Band(-.021f, .094f, Tint.Nickel);
                Band( .021f, .094f, Tint.Nickel);
                Band( .026f, .085f, Tint.Nickel);
                Band( .081f, .085f, Tint.Brass);
                Band( .086f, .110f, Tint.Brass);
                Band( .107f, .110f, Tint.Brass);
                Band( .117f, .100f, Tint.Brass);
                Band( .117f, .055f, Tint.Brass);
                Band(-.117f, .055f, Tint.Slate);
            }

            void Sweep(Vector3 centre, Vector3 radius, Tint tint, Quaternion rotation, int sides, bool round,
                bool blade = false)
            {
                origin = Swatch(tint);
                Vector3 axis = rotation * Vector3.right * radius.x;
                for (int i = 0; i < sides; i++)
                {
                    float angle = (i + .5f) * 2 * Mathf.PI / sides;
                    float y = Mathf.Cos(angle), z = Mathf.Sin(angle);
                    if (!round)
                    {
                        // Rectangular fabric panels with chamfered edges.
                        y = Mathf.Sign(y) * (Mathf.Abs(y) > .5f ? 1 : .62f);
                        z = Mathf.Sign(z) * (Mathf.Abs(z) > .5f ? 1 : .62f);
                    }
                    Vector3 offset = rotation * new Vector3(0, y * radius.y, z * radius.z);
                    left[i] = centre + offset - axis * .86f;
                    float inset = sides == 4 ? 1 : .77f;
                    start[i] = centre + offset * inset - axis;
                    // The flaked blade fans out to a narrow cutting edge.
                    if (blade)
                        offset = rotation * new Vector3(0, y * radius.y * .18f, z * radius.z * 1.45f);
                    right[i] = centre + offset + axis * .86f;
                    end[i] = centre + offset * inset + axis;
                }
                for (int i = 0; i < sides; i++)
                {
                    int j = (i + 1) % sides;
                    if (sides == 4) Quad(start, end, i, j);
                    else
                    {
                        Quad(start, left, i, j);
                        Quad(left, right, i, j);
                        Quad(right, end, i, j);
                    }
                }
                Cap(start, sides, true);
                Cap(end, sides, false);
            }

            void Quad(Vector3[] a, Vector3[] b, int i, int j)
            {
                int v = vertices.Count;
                vertices.Add(a[i]); uv.Add(origin);
                vertices.Add(a[j]); uv.Add(origin + new Vector2(0, .2f));
                vertices.Add(b[j]); uv.Add(origin + new Vector2(.2f, .2f));
                vertices.Add(b[i]); uv.Add(origin + new Vector2(.2f, 0));
                triangles.Add(v); triangles.Add(v + 1); triangles.Add(v + 2);
                triangles.Add(v); triangles.Add(v + 2); triangles.Add(v + 3);
            }

            void Cap(Vector3[] ring, int sides, bool reverse)
            {
                int v = vertices.Count;
                for (int i = 0; i < sides; i++)
                {
                    float angle = 2 * Mathf.PI * i / sides;
                    vertices.Add(ring[i]);
                    uv.Add(origin + new Vector2(1 + Mathf.Cos(angle), 1 + Mathf.Sin(angle)) * .1f);
                    if (i < 2) continue;
                    triangles.Add(v);
                    triangles.Add(v + i - (reverse ? 0 : 1));
                    triangles.Add(v + i - (reverse ? 1 : 0));
                }
            }
        }
    }
}
