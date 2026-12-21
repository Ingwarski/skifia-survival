using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Skifia.Prototypes
{
    // Run on a disposable Editor scene. Compare the route after moving through physics.
    public static class IslandProbe
    {
        private const int Hz = SharedReplay.TickHz, Seconds = 300;

        [Serializable]
        private sealed class Vertex
        {
            public int column = -1, row = -1, biome = -1;
            public float metres = float.NaN;
        }

        [Serializable]
        private sealed class Sample
        {
            public int tick = -1;
            public string mode = "", locomotion = "";
            public float east_m = float.NaN, south_m = float.NaN;
            public float yaw_deg = float.NaN, pitch_deg = float.NaN, vertical_fov_deg = float.NaN;
        }

        [Serializable]
        private sealed class Reference
        {
            public Vertex[] probes = null;
            public Sample[] samples = null;
        }

        private static void Require(bool condition, string reason)
        {
            if (!condition) throw new InvalidOperationException("ISLAND_PROBE_FAILED " + reason);
        }

        public static void Run(IslandLandscape land, IslandGrove grove, IslandWalker walker, SharedReplay replay)
        {
            string path = Path.Combine(Application.dataPath, "Editor", "route.json");
            var reference = JsonUtility.FromJson<Reference>(File.ReadAllText(path));
            Require(reference?.samples?.Length == Seconds + 1 && reference.probes?.Length == 10,
                "Missing route or terrain references");
            Require(land.TileCount == 64 && grove.PineCount == 1800 && grove.BoulderCount == 240,
                "Unexpected geometry counts");
            Physics.SyncTransforms();
            Terrain(land, reference.probes);
            Idle(walker, 30);
            Require(walker.Grounded && !walker.Swimming, "No foot contact at spawn");
            Guide(walker, grove, replay, reference.samples);
            Manual(walker);
            Clearance(walker);
            Look(walker);
            Water(land, walker);
            Debug.Log("ISLAND_PROBE_OK seed=1701");
        }

        private static void Terrain(IslandLandscape land, Vertex[] probes)
        {
            // Check both copies of every border, including the shared corners of four tiles.
            byte[] heights = Resources.Load<TextAsset>("Island/heights").bytes;
            byte[] biomes = Resources.Load<TextAsset>("Island/biomes").bytes;
            var tiles = new HashSet<Vector2Int>();
            int cragTiles = 0;
            foreach (var collider in UnityEngine.Object.FindObjectsByType<MeshCollider>(FindObjectsSortMode.None))
            {
                if (collider.convex) continue;
                var mesh = collider.sharedMesh;
                if (land.IsCrag(collider))
                {
                    Require(mesh && mesh == collider.GetComponent<MeshFilter>()?.sharedMesh &&
                        mesh.vertexCount > 0 && mesh.GetIndexCount(0) > 0 &&
                        collider.GetComponent<MeshRenderer>().sharedMaterial.GetTexture("_SnowTex").width == 512,
                        "Bedrock needs matching visible and solid faces and the snow map");
                    cragTiles++;
                    continue;
                }
                Require(mesh && mesh == collider.GetComponent<MeshFilter>()?.sharedMesh &&
                    mesh.vertexCount == 65 * 65 && mesh.GetIndexCount(0) == 64 * 64 * 6,
                    "Tile geometry differs between rendering and physics");
                var vertices = mesh.vertices;
                Vector3 first = collider.transform.TransformPoint(vertices[0]);
                int left = Mathf.RoundToInt(first.x / SharedTerrain.StepM);
                int top = Mathf.RoundToInt(-first.z / SharedTerrain.StepM);
                Require(left >= 0 && left < 512 && top >= 0 && top < 512 && left % 64 == 0 &&
                    top % 64 == 0 && tiles.Add(new Vector2Int(left, top)), $"Unexpected tile at {first}");
                for (int i = 0; i < vertices.Length; i++)
                {
                    int col = left + i % 65, row = top + i / 65, offset = row * 513 + col;
                    int code = heights[2 * offset] | heights[2 * offset + 1] << 8;
                    var expected = new Vector3(col * SharedTerrain.StepM, (code - 8192) / 256f, -row * SharedTerrain.StepM);
                    Vector3 actual = collider.transform.TransformPoint(vertices[i]);
                    if (!(Vector3.Distance(actual, expected) < .0001f) || land.ClassAt(actual.x, actual.z) != biomes[offset])
                        throw new InvalidOperationException($"Terrain mismatch at {col},{row} point={actual} expected={expected}");
                }
            }
            Require(tiles.Count == 64, "Missing terrain colliders");
            Require(cragTiles == land.CragTiles && cragTiles > 0, "Missing bedrock colliders");
            const float east = 617.605f, north = -672.423f;
            Require(Physics.Raycast(new Vector3(east, 220, north), Vector3.down, out var crown, 270) &&
                    crown.collider is MeshCollider shelf && land.IsCrag(shelf) &&
                    crown.point.y > land.HeightAt(east, north) + .4f, "Ridge projection lost solid contact");
            foreach (var probe in probes)
            {
                float x = probe.column * SharedTerrain.StepM, z = -probe.row * SharedTerrain.StepM;
                Require(land.ClassAt(x, z) == probe.biome && Mathf.Abs(land.HeightAt(x, z) - probe.metres) < .0001f,
                    $"Terrain sample mismatch at {probe.column},{probe.row}");
                // Direct the ray just inside the map for the two outer corners.
                Ground(land, Mathf.Clamp(x, .01f, 1499.99f), Mathf.Clamp(z, -1499.99f, -.01f));
            }
            Ground(land, 749.99f, -1293);
            Ground(land, 750, -1293);
            Ground(land, 750.01f, -1293);
            Ground(land, 602, -1125);
            Prop(land, 888, -369, 8);
            Prop(land, 1058, -725, .5f);
            Debug.Log("TERRAIN_CHECK tiles=64 vertices=270400 probes=10 seams pine boulder");
        }

        private static void Ground(IslandLandscape land, float x, float z)
        {
            foreach (var hit in Physics.RaycastAll(new Vector3(x, 220, z), Vector3.down, 270))
                if (hit.collider is MeshCollider tile && !tile.convex &&
                    Mathf.Abs(hit.point.y - land.HeightAt(x, z)) < .05f) return;
            throw new InvalidOperationException($"Missing ground contact at {x},{z}");
        }

        private static void Prop(IslandLandscape land, float x, float z, float minimum)
        {
            Require(Physics.Raycast(new Vector3(x, 220, z), Vector3.down, out var hit, 270) &&
                hit.point.y - land.HeightAt(x, z) > minimum, $"Missing obstacle at {x},{z}");
        }

        private static void Guide(IslandWalker player, IslandGrove grove, SharedReplay replay, Sample[] route)
        {
            float peak = 0, high = 0;
            int wet = 0, misses = 0, least = int.MaxValue, most = 0;
            for (int tick = 0; tick <= Seconds * Hz; tick++)
            {
                if (tick > 0)
                {
                    player.Step(Vector2.zero, false, false, false, replay.Sample(tick - 1), true);
                    if (player.Swimming) wet++;
                }
                Vector3 p = player.Position;
                if (!(p.y >= -6f && p.sqrMagnitude < 5_000_000f))
                    throw new InvalidOperationException($"Lost player at tick {tick} position={p}");
                high = Mathf.Max(high, p.y);
                if (tick % Hz != 0) continue;
                Sample sample = route[tick / Hz];
                Require(sample.tick == tick, $"Wrong checkpoint order at {tick}");
                float error = new Vector2(p.x - sample.east_m, p.z + sample.south_m).magnitude;
                float limit = tick == 0 ? .5f : sample.mode == "walk" ? 1.5f : 2f;
                string state = player.Swimming ? "swim" : "foot";
                peak = Mathf.Max(peak, error);
                if (!(error <= limit) || sample.locomotion != state)
                {
                    misses++;
                    if (misses <= 4 || tick % (30 * Hz) == 0)
                        Debug.Log($"ROUTE tick={tick} error_m={error:F4} state={state} expected={sample.locomotion} at={p}");
                }
                Require(Mathf.Abs(Mathf.DeltaAngle(player.YawDeg, sample.yaw_deg)) <= 2f &&
                    Mathf.Abs(player.PitchDeg - sample.pitch_deg) <= 2f &&
                    Mathf.Abs(player.Camera.fieldOfView - sample.vertical_fov_deg) <= .2f &&
                    Vector3.Angle(player.Camera.transform.forward, replay.Sample(Math.Max(0, tick - 1)).ViewDirection) < .1f,
                    $"Unexpected camera at {tick}");
                grove.UpdateFocus(p, tick / (float)Hz);
                least = Math.Min(least, grove.ActiveCells);
                most = Math.Max(most, grove.ActiveCells);
            }
            Debug.Log($"LANDSCAPE_METRICS checkpoints={route.Length} misses={misses} peak_error_m={peak:F4} " +
                $"high_m={high:F2} swim_ticks={wet} cells={least}..{most}");
            Require(misses == 0, "Movement exceeded shared limits");
            Require(high >= 93f && wet > 2300 && !player.Swimming, "Incomplete sea to ridge traversal");
            Require(least > 0 && most > least, "Visible forest cells did not change");
        }

        private static void Idle(IslandWalker player, int ticks, bool crouch = false, bool dive = false)
        {
            for (int t = 0; t < ticks; t++)
                player.Step(Vector2.zero, false, crouch, false, null, false, dive);
        }

        private static float MetresInOneSecond(IslandWalker player, bool crouch, bool sprint)
        {
            Vector3 start = default;
            for (int t = -18; t < Hz; t++)
            {
                if (t == 0) start = player.Position;
                player.Step(Vector2.up, false, crouch, sprint, null, false);
            }
            Vector3 delta = player.Position - start;
            return new Vector2(delta.x, delta.z).magnitude;
        }

        private static void Manual(IslandWalker player)
        {
            float walked = MetresInOneSecond(player, false, false);
            float ran = MetresInOneSecond(player, false, true);
            float low = MetresInOneSecond(player, true, true);
            Require(player.Crouched && !player.Sprinting, "Crouch did not override sprint");
            Idle(player, 18);
            float start = player.Position.y, lift = 0;
            for (int t = 0; t < 75; t++)
            {
                player.Step(Vector2.zero, true, false, false, null, false);
                lift = Mathf.Max(lift, player.Position.y - start);
            }
            Debug.Log($"CONTROL_CHECK walk_m={walked:F3} run_m={ran:F3} crouch_m={low:F3} jump_m={lift:F3}");
            Require(Mathf.Abs(walked - 3.5f) < .05f && Mathf.Abs(ran - 6.4f) < .05f &&
                Mathf.Abs(low - 1.8f) < .05f, "Unexpected movement speeds");
            Require(lift > .65f && player.Grounded, "Jump or landing failed");
        }

        private static void Stance(IslandWalker player, float height, float eye)
        {
            var body = player.Camera.GetComponentInParent<CharacterController>();
            Require(body && body.enabled && Mathf.Abs(body.height - height) < .01f &&
                Mathf.Abs(body.center.y - height * .5f) < .01f &&
                Mathf.Abs(player.Camera.transform.position.y - player.Position.y - eye) < .01f,
                $"Capsule or view mismatch at height {height}");
        }

        private static void Clearance(IslandWalker player)
        {
            Stance(player, 1.80f, 1.62f);
            Vector3 feet = player.Position;
            Idle(player, 3, crouch: true);
            Stance(player, 1.60f, 1.42f);
            Idle(player, 12, crouch: true);
            Stance(player, 1.20f, 1.02f);
            var ceiling = new GameObject("Probe ceiling");
            try
            {
                ceiling.transform.position = feet + Vector3.up * 1.50f;
                ceiling.AddComponent<BoxCollider>().size = new Vector3(3, .20f, 3);
                Physics.SyncTransforms();
                for (int t = 0; t < 30; t++)
                {
                    player.Step(Vector2.zero, t == 15, false, false, null, false);
                    Require(player.Crouched && Vector3.Distance(player.Position, feet) < .03f,
                        "Stood or jumped beneath low ceiling");
                    Stance(player, 1.20f, 1.02f);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(ceiling);
                Physics.SyncTransforms();
            }
            Idle(player, 18);
            Require(!player.Crouched && player.Grounded && Vector3.Distance(player.Position, feet) < .03f,
                "Failed to stand in place when clear");
            Stance(player, 1.80f, 1.62f);
            Debug.Log("CLEARANCE_CHECK gradual crouch blocked_stand blocked_jump auto_stand");
        }

        private static void Look(IslandWalker player)
        {
            float yaw = player.YawDeg;
            player.Look(new Vector2(3725, 1800));
            Require(Mathf.Abs(Mathf.DeltaAngle(player.YawDeg, yaw + 12.5f)) < .01f &&
                Mathf.Abs(player.PitchDeg - 89f) < .01f && player.Camera.transform.forward.y > .99f,
                "Relative look or camera clamp failed");
        }

        private static void Water(IslandLandscape land, IslandWalker player)
        {
            var root = new GameObject("Swimmer probe");
            var camera = player.Camera.gameObject;
            bool active = camera.activeSelf;
            try
            {
                camera.SetActive(false);
                var start = new Vector3(708.984375f, 0, -1321.2890625f);
                var swimmer = new IslandWalker(root.transform, land, start, 0, 0);
                Physics.SyncTransforms();
                Require(Mathf.Abs(swimmer.Position.y + 3.1375f) < .01f, "Swimmer spawn on seabed");
                Idle(swimmer, 150);
                float surface = swimmer.Camera.transform.position.y;
                Require(swimmer.Swimming && surface > 0, "Swimmer did not float");
                Idle(swimmer, 30, crouch: true, dive: true);
                float deep = swimmer.Camera.transform.position.y;
                Require(swimmer.Swimming && !swimmer.Crouched && deep < 0, "Control must dive while swimming");
                Stance(swimmer, 1.80f, 1.62f);
                Idle(swimmer, 120);
                Require(swimmer.Swimming && swimmer.Camera.transform.position.y > 0, "Did not resurface");
                float swam = MetresInOneSecond(swimmer, false, true);
                Require(swimmer.Swimming && Mathf.Abs(swam - 2.1f) < .05f, "Unexpected swim speed");
                Debug.Log($"WATER_CHECK eye_m={surface:F3} submerged_m={deep:F3} resurfaced swim_m={swam:F3}");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
                camera.SetActive(active);
            }
        }
    }
}
