using System;
using System.Collections.Generic;
using UnityEngine;

namespace Skifia.Prototypes
{
    public sealed class FieldSites
    {
        [Serializable] class Anchor { public string group; public float x, z; }
        [Serializable] sealed class Part : Anchor { public float y, w, h, d; public string color; public bool solid; }
        [Serializable] sealed class Layout { public Anchor[] anchors; public Part[] parts; public Vector4[] paths; }
        readonly Dictionary<string, Transform> groups = new Dictionary<string, Transform>();
        readonly Dictionary<string, Vector3> origin = new Dictionary<string, Vector3>();
        readonly IslandLandscape land;
        readonly BoxCollider gate;
        public readonly Patrols Patrols;
        readonly Matrix4x4[] drops = new Matrix4x4[480];
        readonly Mesh box;
        readonly Material rain;
        readonly RenderParams rainParams;
        int rainCount;

        public FieldSites(Transform parent, IslandLandscape surface)
        {
            land = surface;
            var layout = JsonUtility.FromJson<Layout>(Resources.Load<TextAsset>("Island/sites").text);
            Patrols = new Patrols(parent, surface, layout.paths);
            Patrols.Step(0);
            var paints = new Dictionary<string, Material>();
            foreach (var anchor in layout.anchors)
            {
                Transform t = new GameObject(anchor.group).transform;
                t.SetParent(parent, false);
                origin[anchor.group] = t.position = new Vector3(anchor.x, land.HeightAt(anchor.x, -anchor.z), -anchor.z);
                groups.Add(anchor.group, t);
            }
            // Procedural mesh avoids depending on a stripped CreatePrimitive component.
            box = UnitBox();
            foreach (var part in layout.parts)
            {
                var obj = new GameObject(part.group);
                obj.transform.SetParent(groups[part.group], false);
                obj.transform.localPosition = new Vector3(part.x, part.y, -part.z);
                obj.transform.localScale = new Vector3(part.w, part.h, part.d);
                if (part.solid)
                {
                    var collider = obj.AddComponent<BoxCollider>();
                    if (part.group == "door") gate = collider;
                }
                if (!paints.TryGetValue(part.color, out var paint))
                {
                    if (!ColorUtility.TryParseHtmlString("#" + part.color, out var tint)) throw new ArgumentException();
                    paints.Add(part.color, paint = Paint(tint));
                }
                obj.AddComponent<MeshFilter>().sharedMesh = box;
                obj.AddComponent<MeshRenderer>().sharedMaterial = paint;
            }
            rain = Paint(new Color(.48f, .60f, .69f));
            rainParams = new RenderParams(rain) { shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off };
            Physics.SyncTransforms();
        }

        static Material Paint(Color color)
        {
            var m = new Material(Resources.Load<Material>("FieldLit")) { enableInstancing = true };
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", .32f);
            return m;
        }

        static Mesh UnitBox()
        {
            var vertices = new List<Vector3>();
            var indices = new List<int>();
            foreach (var n in new[] {Vector3.up, Vector3.down, Vector3.left, Vector3.right, Vector3.back, Vector3.forward})
            {
                var a = n.y == 0 ? Vector3.up : Vector3.right;
                var b = Vector3.Cross(n, a);
                int v = vertices.Count;
                vertices.AddRange(new[] { (n-a-b)*.5f, (n+a-b)*.5f, (n+a+b)*.5f, (n-a+b)*.5f });
                indices.AddRange(new[] { v, v+1, v+2, v, v+2, v+3 });
            }
            var result = new Mesh { vertices = vertices.ToArray(), triangles = indices.ToArray() };
            result.RecalculateNormals();
            return result;
        }

        public void UpdateState(Outing state, Vector3 at, float heading, IslandCoast coast)
        {
            Patrols.Step(state.tick);
            if (gate.enabled == state.door_open)
            {
                gate.enabled = !state.door_open;
                groups["door"].position = origin["door"] + Vector3.up * (state.door_open ? 2.7f : 0);
            }
            groups["lid"].position = origin["lid"] + Vector3.up * (state.storage_open ? .7f : 0f);
            groups["car"].SetPositionAndRotation(new Vector3(state.car_east,
                land.HeightAt(state.car_east, -state.car_south), -state.car_south), Quaternion.Euler(0, heading, 0));
            float s = state.tick % 36000 / 60f;
            float Ease(float a, float b) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, s));
            float day = Ease(112, 137) * (1 - Ease(274, 300));
            float dusk = Ease(274, 300) * (1 - Ease(557, 600));
            float storm = Ease(478, 493) * (1 - Ease(554, 592));
            if (coast != null) coast.Weather(day, dusk, storm);
            rainCount = storm > .05f ? Mathf.RoundToInt(480 * storm) : 0;
            for (int i = 0; i < rainCount; ++i)
            {
                var drop = new Vector3(Mathf.Repeat(i * 5.23f + s * 2, 14) - 7,
                    Mathf.Repeat(i * 1.13f - s * 13, 8) - 1, 7 - Mathf.Repeat(i * 2.61f, 14));
                drops[i] = Matrix4x4.TRS(at + drop, Quaternion.Euler(0, 0, 8.6f), new Vector3(.009f, .24f, .009f));
            }
        }

        public void Draw()
        {
            if (rainCount > 0) Graphics.RenderMeshInstanced(rainParams, box, 0, drops, rainCount);
        }
    }
}
