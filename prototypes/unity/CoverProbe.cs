#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Skifia.Prototypes
{
    // Exercise the real seed, mesh generator and draw buffers on the hosted Mac.
    // This partial class and the counting receiver are absent from the player.
    public sealed partial class IslandCover
    {
        public static void Probe(IslandLandscape land)
        {
            var cover = new IslandCover(land);
            var camera = new GameObject("Cover probe").AddComponent<Camera>();
            camera.enabled = false;
            camera.aspect = 1.6f;
            camera.fieldOfView = SharedReplay.VerticalFovDeg;
            camera.nearClipPlane = .05f;
            camera.farClipPlane = SharedTerrain.ExtentM;

            // Fully extended cover after the largest uniform scale, local
            // stretch and wind displacement in Cover.shader. Tilt preserves length.
            var models = new Mesh[(int)Kind.Count + 1];
            for (int i = 0; i < models.Length; i++)
            {
                Mesh mesh = models[i] = i == (int)Kind.Count ? cover.sward.Model : cover.visible[i].Model;
                foreach (Vector3 v in mesh.vertices)
                    if (1.65f * 1.16f * v.magnitude + .312f * 1.16f * 1.06f * Mathf.Abs(v.y) >= 2.1f)
                        throw new InvalidOperationException("Plant can escape the wind margin");
            }
            var tall = models[0].vertices;
            var both = models[(int)Kind.Count].vertices;
            if (tall.Length != 120 || both.Length != 240)
                throw new InvalidOperationException("Grass layer size");
            for (int i = 0; i < tall.Length; ++i)
                if (tall[i] != both[i]) throw new InvalidOperationException("Grass tier mismatch");

            var submitted = new Dictionary<Vector3, (Matrix4x4 pose, Vector4 tint, string model)>();
            int vertices = 0, before = 0, after = 0, full = 0;
            void Capture(Mesh mesh, Matrix4x4[] poses, Vector4[] colors, int count)
            {
                if (count < 1 || count > 432) throw new InvalidOperationException("Invalid cover draw size");
                if (count == 432) full++;
                vertices += count * mesh.vertexCount;
                for (int j = 0; j < count; j++)
                    submitted.Add(poses[j].GetColumn(3), (poses[j], colors[j], mesh.name));
            }

            void Inspect(float east, float south, float yaw, float pitch, bool expectPlants)
            {
                var eye = new Vector3(east, land.HeightAt(east, -south) + 1.62f, -south);
                camera.transform.SetPositionAndRotation(eye, Quaternion.Euler(-pitch, yaw, 0));
                submitted.Clear();
                vertices = 0;
                cover.Collect(camera, Capture);
                var planes = GeometryUtility.CalculateFrustumPlanes(camera);
                foreach (var pair in cover.cells)
                {
                    // Count the old cell-wide submissions separately from the
                    // independent per-root visibility and colour checks.
                    var origin = new Vector2(pair.Key.x * Side, pair.Key.y * Side);
                    var closest = new Vector2(Mathf.Clamp(east, origin.x, origin.x + Side),
                                              Mathf.Clamp(south, origin.y, origin.y + Side));
                    float cell = Vector2.Distance(closest, new Vector2(east, south));
                    for (int i = 0; i < (int)Kind.Count; i++)
                    {
                        Batch batch = pair.Value.Batches[i];
                        if (cell < 23f)
                            before += batch.Poses.Count * models[i == 0 && cell < 12f ? (int)Kind.Count : i].vertexCount;
                        for (int j = 0; j < batch.Poses.Count; ++j)
                        {
                            Matrix4x4 pose = batch.Poses[j];
                            Vector3 root = pose.GetColumn(3);
                            float d = Vector2.Distance(new Vector2(root.x, root.z), new Vector2(eye.x, eye.z));
                            if (!submitted.TryGetValue(root, out var item))
                            {
                                if (d < 23f && GeometryUtility.TestPlanesAABB(planes, new Bounds(root, Vector3.one * 2.4f)))
                                    throw new InvalidOperationException("Dropped visible cover");
                                continue;
                            }
                            submitted.Remove(root);
                            bool near = item.model == models[(int)Kind.Count].name;
                            if (item.pose != pose || item.tint != batch.Colors[j] || d > 23.011f ||
                                (near ? i != 0 || d > 12.011f : item.model != models[i].name || (i == 0 && d < 12f)))
                                throw new InvalidOperationException("Cover transform, tint or layer changed");
                        }
                    }
                }
                if (submitted.Count > 0 || (vertices > 0) != expectPlants)
                    throw new InvalidOperationException($"Invalid cover set at {east}, {south}");
                after += vertices;
            }

            Inspect(662, 1231, 338, -4, true);
            Inspect(634, 1188, 312, 4, true);
            Inspect(634, 1188, 132, 4, true);
            // The forest interval continues through a bare stretch on the ridge.
            Inspect(593.9f, 911f, 56, 11, false);
            Inspect(570, 1130, 335, 3, true);
            Inspect(746, 1215, 320, -5, true);
            Inspect(786, 1280, 244.59f, -6, true);
            if (full == 0 || 2 * after >= before)
                throw new InvalidOperationException($"Cover submission regression {before} -> {after}");
            Debug.Log($"COVER_PROBE_OK poses=7 old_vertices={before} new_vertices={after} full_batches={full}");
            foreach (Mesh model in models) UnityEngine.Object.DestroyImmediate(model);
            UnityEngine.Object.DestroyImmediate(camera.gameObject);
        }
    }
}
#endif
