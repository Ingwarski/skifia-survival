using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Skifia.Prototypes
{
    // The moving square is strictly decorative. A 12 m edge enters at least
    // 24 m away, outside the shader's fade. Reuse its lists on the next edge.
    internal sealed class IslandCover
    {
        const int Side = 12, Samples = 432;
        enum Kind { Grass, Fern, Bloom, Pebbles, Wrack, Count }

        sealed class Batch
        {
            public readonly List<Matrix4x4> Poses = new List<Matrix4x4>();
            public readonly List<Vector4> Colors = new List<Vector4>();
            public readonly MaterialPropertyBlock Block = new MaterialPropertyBlock();
        }

        sealed class Cell
        {
            public readonly Batch[] Batches = new Batch[(int)Kind.Count];
            public Cell()
            {
                for (int i = 0; i < Batches.Length; i++) Batches[i] = new Batch();
            }
        }

        readonly IslandLandscape land;
        readonly Material material;
        readonly Mesh[] meshes = new Mesh[(int)Kind.Count];
        readonly Dictionary<Vector2Int, Cell> cells = new Dictionary<Vector2Int, Cell>();
        readonly Stack<Cell> free = new Stack<Cell>();
        readonly List<Vector2Int> expired = new List<Vector2Int>();
        readonly Queue<Vector2Int> pending = new Queue<Vector2Int>();
        Vector2Int centre = new Vector2Int(-1000, -1000);

        public IslandCover(IslandLandscape land)
        {
            this.land = land;
            material = new Material(Resources.Load<Shader>("Cover")) { enableInstancing = true };
            for (int i = 0; i < meshes.Length; i++) meshes[i] = Model((Kind)i);
        }

        public void UpdateFocus(Vector3 position, float seconds)
        {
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

            material.SetFloat("_BreezeSeconds", seconds);
            var draw = new RenderParams(material) { receiveShadows = true, shadowCastingMode = ShadowCastingMode.Off };
            foreach (Cell cell in cells.Values)
                for (int i = 0; i < meshes.Length; i++)
                {
                    Batch batch = cell.Batches[i];
                    if (batch.Poses.Count == 0) continue;
                    draw.matProps = batch.Block;
                    Graphics.RenderMeshInstanced(draw, meshes[i], 0, batch.Poses);
                }
        }

        void Populate(Vector2Int id)
        {
            Cell cell = free.Count > 0 ? free.Pop() : new Cell();
            cells.Add(id, cell);
            foreach (Batch batch in cell.Batches)
            {
                batch.Poses.Clear();
                batch.Colors.Clear();
                batch.Block.Clear();
            }
            if (id.x < 0 || id.y < 0 || id.x * Side >= SharedTerrain.ExtentM || id.y * Side >= SharedTerrain.ExtentM)
                return;

            var rng = new IslandStream(1701 + id.x * 1543 + id.y * 7919);
            for (int i = 0; i < Samples; i++)
            {
                float x = (id.x + rng.Unit()) * Side;
                float south = (id.y + rng.Unit()) * Side;
                int biome = land.ClassAt(x, -south);
                if (biome != 1 && biome != 2 && biome != 3 && biome != 6) continue;
                float h = land.HeightAt(x, -south);
                if (h < -.12f) continue;
                float patch = .5f + .22f * Mathf.Sin(x * .88f + Mathf.Sin(south * .68f))
                    + .19f * Mathf.Sin(1.51f * south - x * .32f) + .09f * Mathf.Cos(x * 3.7f + south * 3.1f);
                float roll = rng.Unit();
                float scale = rng.Range(.58f, 1.36f) * (.53f + patch);
                Kind kind = Kind.Grass;
                var tint = new Color(.185f, .245f, .058f);
                if (biome == 1)
                {
                    if (h > 1.5f && patch > .62f && roll < .49f) tint = new Color(.63f, .455f, .184f);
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
                    if (roll > patch * 1.36f) continue;
                    if (biome == 6) tint = new Color(.34f, .243f, .088f);
                    else if (biome == 3)
                    {
                        tint = new Color(.128f, .19f, .045f);
                        if (roll < .107f * patch) kind = Kind.Fern;
                    }
                    else if (roll < .038f * patch) kind = Kind.Bloom;
                }
                Batch batch = cell.Batches[(int)kind];
                if (kind == Kind.Grass || kind == Kind.Bloom)
                {
                    // Reuse the scatter roll for dry tips near the patch edges.
                    float straw = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.34f, .92f, .68f * (1f - patch) + roll * .54f));
                    tint.r *= Mathf.Lerp(.77f, 1.43f, straw);
                    tint.g *= Mathf.Lerp(.96f, .86f, straw);
                    tint.b *= Mathf.Lerp(1.08f, .72f, straw);
                }
                Quaternion spin = Quaternion.AngleAxis(-360f * rng.Unit(), Vector3.up);
                batch.Poses.Add(Matrix4x4.TRS(new Vector3(x, h, -south), spin, Vector3.one * scale));
                batch.Colors.Add(tint * rng.Range(.62f, 1.22f));
            }
            foreach (Batch batch in cell.Batches)
                if (batch.Colors.Count != 0) batch.Block.SetVectorArray("_CoverTint", batch.Colors);
        }

        static void Blade(PlantMesh mesh, Vector3 root, Vector3 side, Vector3 tip, float light, float tag)
        {
            var dark = new Color(.19f, .25f, .23f, tag);
            int a = mesh.Point(root - side, dark);
            int b = mesh.Point(root + side, dark);
            int c = mesh.Point(tip, new Color(light, light, light * .86f, tag));
            mesh.Face(a, b, c);
        }

        static void Grass(PlantMesh mesh)
        {
            for (int i = 0; i < 15; i++)
            {
                float angle = i * 2.39996f;
                Vector3 ray = PlantMesh.Ray(angle);
                Vector3 side = Vector3.Cross(Vector3.up, ray) * (.009f + .0035f * Mathf.Cos(i * 1.9f));
                float fan = .5f + .5f * Mathf.Sin(i * 4.32f);
                // Three loose fans per instance, reflected in local Z as in the tree mesh.
                Vector3 anchor = i >= 10 ? new Vector3(-.18f, 0, -.12f) :
                    i >= 5 ? new Vector3(.21f, 0, .052f) : Vector3.zero;
                Vector3 root = anchor + ray * (.021f + .105f * fan) - Vector3.up * .061f;
                float length = .38f - .17f * fan + .072f * Mathf.Sin(i * 3.5f);
                Vector3 bend = ray * (.07f + .16f * fan) + new Vector3(.042f, 0, -.017f);
                Vector3 mid = root + Vector3.up * (length * (.59f + .42f * fan)) + bend * .29f;
                mid += side * (Mathf.Sin(angle * 1.45f) * 1.28f);
                Vector3 tip = root + Vector3.up * length + bend;
                int a = mesh.Point(root - side, new Color(.24f, .24f, .209f, .34f));
                mesh.Point(root + side, new Color(.31f, .31f, .27f, .66f));
                mesh.Point(mid - side * .72f, new Color(.64f, .64f, .557f, .34f));
                mesh.Point(mid + side * .72f, new Color(.88f, .88f, .766f, .66f));
                mesh.Point(tip, new Color(1f, 1f, .87f, .5f));
                mesh.Face(a, a + 1, a + 2);
                mesh.Face(a + 2, a + 1, a + 3);
                mesh.Face(a + 2, a + 3, a + 4);
            }
        }

        static Mesh Model(Kind kind)
        {
            var mesh = new PlantMesh();
            if (kind == Kind.Pebbles)
            {
                for (int k = 0; k < 3; k++)
                {
                    var p = new Vector3(.079f * k, -.034f, -.063f * (k % 2));
                    float r = .079f - k * .02f;
                    for (int i = 0; i < 6; i++)
                    {
                        var s = new Vector3(r, 0, r * .84f);
                        Vector3 a = Vector3.Scale(s, PlantMesh.Ray(i * Mathf.PI / 3));
                        Vector3 b = Vector3.Scale(s, PlantMesh.Ray((i + 1) * Mathf.PI / 3));
                        Blade(mesh, p + (a + b) * .5f, (a - b) * .5f, p + Vector3.up * r, .92f, 0);
                    }
                }
            }
            else if (kind == Kind.Wrack)
            {
                for (int i = 0; i < 7; i++)
                {
                    var twig = new Vector3(.13f + i * .023f, 0, -Mathf.Sin(i * 2.4f) * .093f);
                    Blade(mesh, -twig * .42f, new Vector3(0, .015f, -.018f), twig, .85f, 0);
                }
            }
            else if (kind == Kind.Fern)
            {
                for (int i = 0; i < 7; i++)
                {
                    Vector3 ray = PlantMesh.Ray(i * 2.4f);
                    Vector3 side = Vector3.Cross(Vector3.up, ray);
                    Vector3 root = ray * (.065f * Mathf.Sin(4.32f * i)) - Vector3.up * .052f;
                    Vector3 bend = ray * .42f + Vector3.up * (.225f + .089f * Mathf.Cos(i * 3.5f));
                    Blade(mesh, root, side * .012f, root + bend, .98f, .5f);
                    for (int j = 0; j < 4; j++)
                    {
                        Vector3 p = root + bend * (j * .17f + .22f);
                        Vector3 wing = side * (.15f - .023f * j);
                        Vector3 lift = Vector3.up * (.07f - .028f * j);
                        Blade(mesh, p, bend * .075f, p + wing + bend * .26f + lift, .87f, .5f);
                        Blade(mesh, p, bend * .075f, p - wing + bend * .18f + lift, .87f, .5f);
                    }
                }
            }
            else
            {
                Grass(mesh);
                if (kind == Kind.Bloom)
                    for (int j = 0; j < 3; j++)
                    {
                        var head = new Vector3(.09f * (j - 1), .325f + .088f * Mathf.Sin(j * 4.2f), -j * .031f);
                        Blade(mesh, Vector3.down * .03f, new Vector3(.006f, 0, -.003f), head, .84f, .5f);
                        for (int i = 0; i < 6; i++)
                        {
                            Vector3 petal = (PlantMesh.Ray(i * Mathf.PI / 3) + Vector3.up * .51f) * .031f;
                            Blade(mesh, head + petal, Vector3.Cross(Vector3.up, petal) * .42f, head, .95f, 1f);
                        }
                    }
            }
            return mesh.Bake(kind.ToString(), .25f);
        }
    }
}
