using System;
using System.Collections.Generic;
using UnityEngine;

namespace Skifia.Prototypes
{
    // Unarmed site patrols and deer. Poses are articulated, paths consume the
    // absolute simulation tick so distant actors need no background objects.
    public sealed class Patrols
    {
        const int Guards = 20, Total = 23;
        readonly IslandLandscape land;
        readonly Actor[] actors = new Actor[Total];

        sealed class Actor
        {
            public string Id;
            public Vector2 Origin, Delta;
            public float Yaw;
            public double Length;
            public Transform Body, Head;
            public readonly Transform[] Upper = new Transform[4], Lower = new Transform[4];
        }

        public Patrols(Transform parent, IslandLandscape land, Vector4[] paths)
        {
            if (paths.Length != Total) throw new ArgumentException("Expected 20 patrols and 3 deer");
            this.land = land;
            var palette = new Texture2D(16, 1, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            string[] colors = { "#434939", "#59614e", "#343d36", "#242a2b", "#a18c65", "#516675", "#181c21", "#b95f39", "#9a5730", "#bb8452", "#edd2a2", "#70513c", "#fffdf3", "#ffffff", "#ffffff", "#ffffff" };
            for (int i = 0; i < colors.Length; ++i)
            {
                ColorUtility.TryParseHtmlString(colors[i], out var color);
                palette.SetPixel(i, 0, color);
            }
            palette.Apply(false, true);
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { enableInstancing = true };
            material.SetTexture("_BaseMap", palette);
            material.SetFloat("_Smoothness", .22f);

            Transform Part(Transform anchor, string label, Mesh mesh, float x, float y, float forward)
            {
                var obj = new GameObject(label);
                obj.transform.SetParent(anchor, false);
                obj.transform.localPosition = new Vector3(x, y, forward);
                obj.AddComponent<MeshFilter>().sharedMesh = mesh;
                obj.AddComponent<MeshRenderer>().sharedMaterial = material;
                return obj.transform;
            }

            Mesh[] parts = { Bake(GuardVest), Bake(GuardHead), Bake(Thigh), Bake(Boot), Bake(Sleeve), Bake(Glove), Bake(StagBody), Bake(StagHead), Bake(Haunch), Bake(Hoof) };
            for (int i = 0; i < Total; ++i)
            {
                bool deer = i >= Guards;
                var a = actors[i] = new Actor();
                var p = paths[i];
                a.Id = deer ? $"wildlife_{i - Guards + 1:00}" : $"guard_{i + 1:00}";
                a.Origin = new Vector2(p.x, p.y);
                a.Delta = new Vector2(p.z - p.x, p.w - p.y);
                a.Length = Math.Sqrt(Vector2.Dot(a.Delta, a.Delta));
                if (!(a.Length > 0)) throw new ArgumentException("Invalid patrol");
                a.Yaw = Mathf.Atan2(a.Delta.x, -a.Delta.y) * Mathf.Rad2Deg;
                a.Body = Part(parent, a.Id, parts[deer ? 6 : 0], 0, 0, 0);
                a.Head = Part(a.Body, "Head", parts[deer ? 7 : 1], 0, deer ? 1.50f : 1.52f, deer ? .62f : .025f);
                for (int leg = 0; leg < 4; ++leg)
                {
                    bool arm = !deer && leg >= 2;
                    int id = deer ? 8 : arm ? 4 : 2;
                    float side = (leg % 2 == 0 ? -1f : 1f) * (deer ? .122f : arm ? .242f : .106f);
                    float fwd = deer ? (leg < 2 ? -.37f : .35f) : 0;
                    a.Upper[leg] = Part(a.Body, "Upper", parts[id], side, arm ? 1.425f : .89f, fwd);
                    a.Lower[leg] = Part(a.Upper[leg], "Lower", parts[id+1], 0, arm ? -.293f : -.425f, 0);
                }
                a.Body.gameObject.SetActive(false);
            }
        }

        public void Step(int tick)
        {
            int local = tick % SharedReplay.LapTicks;
            for (int i = 0; i < Total; ++i)
            {
                bool deer = i >= Guards;
                bool show = deer ? local >= 7200 && local < 18000 : local >= 18000 && local < 28800;
                Actor a = actors[i];
                if (a.Body.gameObject.activeSelf != show) a.Body.gameObject.SetActive(show);
                if (!show) continue;

                double metres = tick / 60.0 * (deer ? 1.5 : 1);
                double d = metres % (2 * a.Length);
                Vector2 p = a.Origin + a.Delta * (float)(1 - Math.Abs(d / a.Length - 1));
                // Face the next leg smoothly while reversing exactly at the endpoint.
                float turn = Mathf.SmoothStep(0, 1, (float)(.5 + (d - a.Length) / .32))
                           + Mathf.SmoothStep(0, 1, (float)(.5 - d / .32))
                           - Mathf.SmoothStep(0, 1, (float)(.5 + (d - 2*a.Length) / .32));
                float phase = (float)(metres % (deer ? 1.64 : 1.32) / (deer ? 1.64 : 1.32) * 2 * Math.PI + i*2.39);
                float y = land.HeightAt(p.x, -p.y) - .008f - .021f * (1 - Mathf.Cos(2 * phase));
                a.Body.SetPositionAndRotation(new Vector3(p.x, y, -p.y), Quaternion.Euler(0, a.Yaw + 180 * turn, 0));
                a.Head.localRotation = Quaternion.Euler((deer ? 7 : 2) * Mathf.Sin(phase),
                    14 * Mathf.Sin(tick / 86f + i), 0);
                for (int leg = 0; leg < 4; ++leg)
                {
                    bool arm = !deer && leg >= 2;
                    float t = phase + (leg % 2) * Mathf.PI + (leg < 2 ? 0 : deer ? 1.85f : Mathf.PI);
                    float bend = Mathf.Max(0, Mathf.Cos(t)) * (deer ? 38 : 32);
                    if (deer && leg < 2) bend = -bend;
                    float swing = Mathf.Sin(t) * (deer ? 24 : 19);
                    a.Upper[leg].localRotation = Quaternion.Euler(arm ? 8 - swing : -swing - .5f*bend, 0, 0);
                    a.Lower[leg].localRotation = Quaternion.Euler(arm ? -25 - .3f*swing : bend, 0, 0);
                }
            }
        }

        public Dictionary<string, float[]> ActivePositions()
        {
            var positions = new Dictionary<string, float[]>();
            foreach (Actor actor in actors)
                if (actor.Body.gameObject.activeSelf)
                {
                    var p = actor.Body.position;
                    positions.Add(actor.Id, new[] { p.x, -p.z });
                }
            return positions;
        }

        // Combine local ellipsoids into one static surface per joint. Each row
        // specifies centre, radii, pitch in degrees and a palette index.
        static Mesh Bake(float[,] rows)
        {
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var uv = new List<Vector2>();
            var faces = new List<int>();
            for (int i = 0; i < rows.GetLength(0); ++i)
            {
                int first = vertices.Count;
                var centre = new Vector3(rows[i,0], rows[i,1], rows[i,2]);
                var r = new Vector3(rows[i,3], rows[i,4], rows[i,5]);
                var rotation = Quaternion.Euler(-rows[i,6], 0, 0);
                for (int j = 0; j <= 5; ++j)
                {
                    float pitch = (j * .2f - .5f) * Mathf.PI;
                    for (int k = 0; k < (j == 0 || j == 5 ? 1 : 8); ++k)
                    {
                        float u = k * Mathf.PI / 4;
                        var v = new Vector3(Mathf.Cos(u)*Mathf.Cos(pitch), Mathf.Sin(pitch), Mathf.Sin(u)*Mathf.Cos(pitch));
                        vertices.Add(centre + rotation * Vector3.Scale(v, r));
                        normals.Add(rotation * new Vector3(v.x/r.x, v.y/r.y, v.z/r.z).normalized);
                        uv.Add(new Vector2((rows[i,7] + .5f)/16f, .5f));
                    }
                }
                for (int k = 0; k < 8; ++k)
                {
                    int a = first + 1 + k, b = first + 1 + (k+1)%8;
                    faces.AddRange(new[] { first, a, b, a+24, first+33, b+24 });
                    for (int j = 0; j < 3; ++j, a += 8, b += 8)
                        faces.AddRange(new[] { a, a+8, b, b, a+8, b+8 });
                }
            }
            var mesh = new Mesh();
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(faces, 0);
            mesh.UploadMeshData(true);
            return mesh;
        }

        // GuardVest in metres, facing local +Z.
        static readonly float[,] GuardVest = {
            { 0, 1, 0, 0.19f, 0.155f, 0.14f, 0, 0 },
            { 0, 1.28f, 0.02f, 0.224f, 0.334f, 0.147f, 3, 1 },
            { 0, 1.31f, 0.073f, 0.205f, 0.234f, 0.125f, 5, 2 },
            { 0, 1.05f, 0.025f, 0.213f, 0.064f, 0.166f, 0, 3 },
            { 0, 1.06f, 0.186f, 0.053f, 0.036f, 0.011f, 0, 4 },
            { 0, 1.315f, -0.151f, 0.18f, 0.24f, 0.109f, 3, 2 },
            { 0, 1.49f, -0.189f, 0.164f, 0.066f, 0.09f, 0, 3 },
            { 0.145f, 1.568f, -0.17f, 0.009f, 0.168f, 0.009f, 0, 3 },
            { -0.136f, 1.212f, 0.165f, 0.05f, 0.098f, 0.044f, 4, 0 },
            { 0, 1.212f, 0.19f, 0.058f, 0.098f, 0.044f, 4, 0 },
            { 0.136f, 1.212f, 0.165f, 0.05f, 0.098f, 0.044f, 4, 0 },
            { 0, 1.492f, 0.027f, 0.089f, 0.132f, 0.09f, 0, 3 },
        };

        // GuardHead in metres, facing local +Z.
        static readonly float[,] GuardHead = {
            { 0, 0.117f, 0.011f, 0.111f, 0.146f, 0.122f, 0, 3 },
            { 0, 0.138f, 0.095f, 0.116f, 0.047f, 0.065f, -6, 5 },
            { 0, 0.219f, 0.005f, 0.134f, 0.098f, 0.146f, -7, 1 },
            { 0, 0.189f, 0.107f, 0.124f, 0.019f, 0.083f, -6, 0 },
            { -0.126f, 0.111f, 0, 0.03f, 0.069f, 0.052f, 2, 2 },
            { 0.126f, 0.111f, 0, 0.03f, 0.069f, 0.052f, 2, 2 },
        };

        // Thigh in metres, facing local +Z.
        static readonly float[,] Thigh = {
            { 0, -0.208f, 0, 0.102f, 0.279f, 0.119f, 0, 1 },
            { 0, -0.28f, 0.011f, 0.103f, 0.104f, 0.14f, 0, 0 },
            { 0, -0.412f, 0.05f, 0.087f, 0.095f, 0.08f, 0, 2 },
        };

        // Boot in metres, facing local +Z.
        static readonly float[,] Boot = {
            { 0, -0.175f, 0, 0.083f, 0.232f, 0.094f, 0, 1 },
            { 0, -0.318f, 0, 0.078f, 0.121f, 0.09f, 0, 3 },
            { 0, -0.399f, 0.052f, 0.082f, 0.064f, 0.159f, 0, 3 },
            { 0, -0.432f, 0.055f, 0.086f, 0.036f, 0.161f, 0, 6 },
        };

        // Sleeve in metres, facing local +Z.
        static readonly float[,] Sleeve = {
            { 0, -0.13f, 0, 0.087f, 0.192f, 0.09f, 0, 1 },
            { 0, -0.04f, 0, 0.099f, 0.088f, 0.106f, 0, 0 },
            { 0, -0.14f, 0.01f, 0.088f, 0.034f, 0.091f, 0, 7 },
        };

        // Glove in metres, facing local +Z.
        static readonly float[,] Glove = {
            { 0, -0.12f, 0, 0.072f, 0.173f, 0.074f, 0, 1 },
            { 0, -0.246f, 0, 0.062f, 0.053f, 0.062f, 0, 0 },
            { 0, -0.325f, 0.008f, 0.055f, 0.081f, 0.068f, 0, 3 },
        };

        // StagBody in metres, facing local +Z.
        static readonly float[,] StagBody = {
            { 0, 0.945f, 0, 0.223f, 0.272f, 0.619f, 1, 8 },
            { 0, 0.865f, 0, 0.185f, 0.176f, 0.53f, -4, 9 },
            { 0, 0.986f, -0.37f, 0.216f, 0.26f, 0.266f, 0, 8 },
            { 0, 1.06f, -0.601f, 0.057f, 0.135f, 0.06f, -33, 10 },
            { 0, 1.249f, 0.488f, 0.136f, 0.383f, 0.157f, -31, 8 },
            { 0, 1.245f, 0.577f, 0.093f, 0.297f, 0.097f, -32, 10 },
        };

        // StagHead in metres, facing local +Z.
        static readonly float[,] StagHead = {
            { 0, 0.04f, 0.045f, 0.116f, 0.135f, 0.181f, -14, 8 },
            { 0, -0.004f, 0.182f, 0.083f, 0.077f, 0.153f, -19, 9 },
            { 0, -0.048f, 0.304f, 0.063f, 0.053f, 0.048f, -16, 6 },
            { -0.103f, 0.139f, -0.033f, 0.044f, 0.119f, 0.052f, 29, 8 },
            { 0.103f, 0.139f, -0.033f, 0.044f, 0.119f, 0.052f, 29, 8 },
            { -0.103f, 0.07f, 0.097f, 0.018f, 0.02f, 0.024f, 0, 6 },
            { 0.103f, 0.07f, 0.097f, 0.018f, 0.02f, 0.024f, 0, 6 },
            { -0.074f, 0.257f, -0.05f, 0.02f, 0.159f, 0.021f, 20, 11 },
            { -0.074f, 0.417f, -0.034f, 0.014f, 0.085f, 0.014f, -53, 11 },
            { -0.074f, 0.308f, 0.031f, 0.015f, 0.1f, 0.016f, -37, 11 },
            { -0.074f, 0.485f, 0.017f, 0.011f, 0.065f, 0.013f, 6, 11 },
            { 0.074f, 0.257f, -0.05f, 0.02f, 0.159f, 0.021f, 20, 11 },
            { 0.074f, 0.417f, -0.034f, 0.014f, 0.085f, 0.014f, -53, 11 },
            { 0.074f, 0.308f, 0.031f, 0.015f, 0.1f, 0.016f, -37, 11 },
            { 0.074f, 0.485f, 0.017f, 0.011f, 0.065f, 0.013f, 6, 11 },
        };

        // Haunch in metres, facing local +Z.
        static readonly float[,] Haunch = {
            { 0, -0.024f, 0, 0.095f, 0.237f, 0.147f, -14, 8 },
            { 0, -0.252f, 0.004f, 0.062f, 0.227f, 0.079f, 0, 9 },
        };

        // Hoof in metres, facing local +Z.
        static readonly float[,] Hoof = {
            { 0, -0.196f, 0, 0.037f, 0.231f, 0.045f, 0, 9 },
            { 0, -0.403f, 0.014f, 0.047f, 0.062f, 0.073f, 0, 6 },
        };
    }
}
