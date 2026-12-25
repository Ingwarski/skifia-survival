using System.Collections.Generic;
using UnityEngine;

namespace Skifia.Prototypes
{
    // An open patch of the seed-1701 beach west of the supplies. No alterations
    // to the shared heightfield, foliage, spawn, or benchmark scenes.
    internal sealed class BuildSite : System.IDisposable
    {
        internal const float Step = 3f, Deck = 2.28f, Reach = 7f;
        internal static readonly Vector3 Centre = new Vector3(775.5f, Deck, -1284f);
        internal static Vector3 Origin(int x, int z) => new Vector3(777f + Step * x, Deck, -1284f + Step * z);
        static Quaternion Rotation(int turn) => Quaternion.Euler(0f, 90f * turn, 0f);

        readonly Transform root;
        readonly IslandLandscape land;
        readonly BuildArt art = new BuildArt();
        readonly List<GameObject> solids = new List<GameObject>();
        readonly Dictionary<Transform, int> indices = new Dictionary<Transform, int>();
        GameObject ghost, grid;
        Part ghostKind;
        Mesh gridMesh;
        Material gridMaterial;
        internal bool Loaded { get; private set; }
        internal int Count => solids.Count;

        internal BuildSite(Transform parent, IslandLandscape land)
        {
            root = new GameObject("Beach workshop").transform;
            root.SetParent(parent, false);
            this.land = land;
        }

        // A few centimetres of tolerance for the visible planking. All four
        // corners must let the piles reach solid ground below the platform.
        internal bool Seated(int x, int z)
        {
            Vector3 p = Origin(x, z);
            for (int i = -1; i <= 1; i++)
            for (int j = -1; j <= 1; j++)
            {
                float depth = Deck - land.HeightAt(p.x + i * 1.5f, p.z + j * 1.5f);
                if (depth < .18f || depth > 1.63f) return false;
            }
            return true;
        }

        // The plot is clear of spawn, props and all seeded tree and rock colliders.
        // Test the standing volume as well as the plan's cell and edge rules.
        internal static bool BlocksPlayer(Piece p, Vector3 feet, float height)
        {
            Vector3 q = Quaternion.Inverse(Rotation(p.Turn)) * (feet - Origin(p.X, p.Z));
            float x = Mathf.Abs(q.x), z = Mathf.Abs(q.z);
            const float pad = Movement.Radius + .04f;
            if (x > 1.5f + pad || z > 1.5f + pad) return false;
            float head = q.y + height;
            switch (p.Kind)
            {
                case Part.Pillar:
                case Part.Foundation:
                case Part.Balcony: return q.y < .01f;
                case Part.Wall:
                case Part.Rail:
                case Part.Door: return q.z > 1.30f - pad && q.y < (p.Kind == Part.Rail ? 1.06f : 2.8f);
                case Part.Stairs: return x < .85f + pad && q.y < 2.8f;
                case Part.Floor: return head > 2.6f && q.y < 2.8f;
                case Part.Roof: return head > 2.6f && q.y < 3.55f;
                case Part.Chest: return x < .60f + pad && z < .4f + pad && q.y < .74f;
                default: return true;
            }
        }

        internal void Stream(bool active, float distance, BuildPlan plan)
        {
            if (!active || distance > 80f)
            {
                if (!Loaded) return;
                Loaded = false;
                Hide();
                ClearSolids();
                Physics.SyncTransforms();
            }
            else if (!Loaded && distance <= 70f)
            {
                Loaded = true;
                for (int i = 0; i < plan.Pieces.Count; i++) Add(plan.Pieces[i]);
                Physics.SyncTransforms();
            }
        }

        void Add(Piece p)
        {
            var obj = art.Create(root, p, false);
            obj.transform.SetPositionAndRotation(Origin(p.X, p.Z), Rotation(p.Turn));
            indices.Add(obj.transform, solids.Count);
            solids.Add(obj);
        }

        static void Retire(GameObject obj)
        {
            // Destroy is deferred. Disable before another ray can hit old collision.
            obj.SetActive(false);
            Object.Destroy(obj);
        }

        void ClearSolids()
        {
            foreach (var obj in solids) Retire(obj);
            indices.Clear();
            solids.Clear();
        }

        // Only the modified piece needs new geometry. Removing a piece can
        // change list indices, but does not move its neighbours.
        internal void Changed(BuildPlan plan, int index)
        {
            if (index == solids.Count) Add(plan.Pieces[index]);
            else
            {
                var old = solids[index];
                indices.Remove(old.transform);
                Retire(old);
                if (solids.Count > plan.Pieces.Count)
                {
                    solids.RemoveAt(index);
                    for (int i = index; i < solids.Count; i++) indices[solids[i].transform] = i;
                }
                else
                {
                    Piece p = plan.Pieces[index];
                    var obj = art.Create(root, p, false);
                    obj.transform.SetPositionAndRotation(Origin(p.X, p.Z), Rotation(p.Turn));
                    solids[index] = obj;
                    indices.Add(obj.transform, index);
                }
            }
            Physics.SyncTransforms();
        }

        internal int Pick(Ray ray, out RaycastHit hit)
        {
            if (!Physics.Raycast(ray, out hit, Reach, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                return -1;
            for (var t = hit.collider.transform; t && t != root; t = t.parent)
                if (indices.TryGetValue(t, out int index)) return index;
            return -1;
        }

        internal Piece Snap(Part part, int turn, Vector3 point)
        {
            Vector3 d = (point - Origin(0, 0)) / Step;
            return new Piece(part, Mathf.RoundToInt(d.x), Mathf.RoundToInt(d.z), turn);
        }

        internal void Preview(Piece piece, bool valid)
        {
            if (!ghost || ghostKind != piece.Kind)
            {
                if (ghost) Retire(ghost);
                ghostKind = piece.Kind;
                ghost = art.Create(root, piece, true);
            }
            ghost.transform.SetPositionAndRotation(Origin(piece.X, piece.Z), Rotation(piece.Turn));
            art.Tint(valid);
            if (!ghost.activeSelf) ghost.SetActive(true);
        }

        internal void HideGhost()
        {
            if (ghost && ghost.activeSelf) ghost.SetActive(false);
        }

        internal void Hide()
        {
            HideGhost();
            if (grid && grid.activeSelf) grid.SetActive(false);
        }

        // One non-colliding survey mesh, visible only while using the tools.
        internal void ShowGrid()
        {
            if (grid)
            {
                if (!grid.activeSelf) grid.SetActive(true);
                return;
            }
            grid = new GameObject("Deck datum");
            grid.transform.SetParent(root, false);
            var vertices = new List<Vector3>();
            var faces = new List<int>();
            void Dash(float x, float z, float dx, float dz)
            {
                int n = vertices.Count;
                Vector3 p = new Vector3(x, Deck + .018f, z);
                Vector3 v = new Vector3(dx, 0f, dz);
                Vector3 normal = Vector3.Cross(Vector3.up, v.normalized) * .016f;
                vertices.Add(p - normal);
                vertices.Add(p + v - normal);
                vertices.Add(p + v + normal);
                vertices.Add(p + normal);
                faces.Add(n); faces.Add(n + 1); faces.Add(n + 2);
                faces.Add(n); faces.Add(n + 2); faces.Add(n + 3);
            }
            Vector3 corner = Centre - new Vector3(6f, 0f, 4.5f);
            for (int i = 0; i <= 4; i++)
            for (int j = 0; j <= 3; j++)
            for (int k = 0; k < 6; k++)
            {
                float x = corner.x + Step * i, z = corner.z + Step * j;
                if (i < 4) Dash(x + k * .5f, z, .30f, 0f);
                if (j < 3) Dash(x, z + k * .5f, 0f, .30f);
            }
            gridMesh = new Mesh { name = "Three metre bays" };
            gridMesh.SetVertices(vertices);
            gridMesh.SetTriangles(faces, 0);
            gridMesh.RecalculateNormals();
            gridMesh.UploadMeshData(true);
            gridMaterial = new Material(Resources.Load<Material>("FieldLit"));
            gridMaterial.SetColor("_BaseColor", new Color(1f, .60f, .22f));
            grid.AddComponent<MeshFilter>().sharedMesh = gridMesh;
            var renderer = grid.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = gridMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        public void Dispose()
        {
            if (root) Retire(root.gameObject);
            if (gridMesh) Object.Destroy(gridMesh);
            if (gridMaterial) Object.Destroy(gridMaterial);
            art.Dispose();
        }
    }
}
