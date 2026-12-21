using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Skifia.Prototypes
{
    // Separate static rock meshes keep the shared height samples and tile seams intact.
    internal sealed class IslandCrags
    {
        readonly HashSet<MeshCollider> solids = new HashSet<MeshCollider>();
        public int Count => solids.Count;
        public bool Contains(MeshCollider collider) => solids.Contains(collider);

        static byte[] Bytes(string key)
        {
            var asset = Resources.Load<TextAsset>("Island/" + key);
            if (!asset) throw new InvalidDataException("Missing alpine resource " + key);
            byte[] data = asset.bytes;
            Resources.UnloadAsset(asset);
            return data;
        }

        static Texture2D Snow()
        {
            const int size = 512;
            byte[] data = Bytes("snow");
            if (data.Length != size * size * 4) throw new InvalidDataException("Invalid snow relief");
            var map = new Texture2D(size, size, TextureFormat.RGBA32, true, true)
            {
                name = "Firn normals, crystals and banks", wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Trilinear, anisoLevel = 4
            };
            map.SetPixelData(data, 0);
            map.Apply(true, true);
            return map;
        }

        public IslandCrags(Transform root, Material ground, IslandLandscape land)
        {
            ground.SetTexture("_SnowTex", Snow());
            using var stream = new MemoryStream(Bytes("crags"), false);
            using var reader = new BinaryReader(stream);
            if (reader.ReadUInt32() != 0x31475243) throw new InvalidDataException("Expected CRG1");
            int chunks = reader.ReadUInt16();
            if (chunks < 1 || chunks > 144) throw new InvalidDataException("Bad crag count");
            var points = new Vector3[48];
            var face = new int[24];
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var layers = new List<Color32>();
            var uv = new List<Vector2>();
            var triangles = new List<int>();
            int patches = 0;
            for (int tile = 0; tile < chunks; ++tile)
            {
                vertices.Clear();
                normals.Clear();
                layers.Clear();
                uv.Clear();
                triangles.Clear();
                int blocks = reader.ReadUInt16();
                if (blocks < 1 || blocks > 500) throw new InvalidDataException("Bad rock group");
                for (int body = 0; body < blocks; ++body)
                {
                    int count = reader.ReadByte(), faces = reader.ReadByte();
                    if (count < 4 || count > points.Length || faces < 4 || faces > 24)
                        throw new InvalidDataException("Invalid fracture hull");
                    Vector3 centre = Vector3.zero;
                    for (int i = 0; i < count; ++i)
                    {
                        points[i] = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
                        centre += points[i];
                    }
                    centre /= count;
                    for (int plane = 0; plane < faces; ++plane)
                    {
                        int n = reader.ReadByte();
                        if (n < 3 || n > face.Length) throw new InvalidDataException("Invalid fracture plane");
                        for (int i = 0; i < n; ++i)
                        {
                            face[i] = reader.ReadByte();
                            if (face[i] >= count) throw new InvalidDataException("Invalid crag index");
                        }
                        int start = vertices.Count;
                        Vector3 area = Vector3.zero, first = points[face[0]];
                        for (int i = 2; i < n; ++i)
                        {
                            triangles.Add(start);
                            triangles.Add(start + i - 1);
                            triangles.Add(start + i);
                            area += Vector3.Cross(points[face[i-1]] - first, points[face[i]] - first);
                        }
                        if (!(Vector3.Dot(area, first - centre) > 0))
                            throw new InvalidDataException("Inverted crag face");
                        var normal = area.normalized;
                        for (int i = 0; i < n; ++i)
                        {
                            Vector3 p = points[face[i]];
                            vertices.Add(p);
                            // A small radial component softens the chipped faces without
                            // smoothing across joints. The signed UV tags stone in Ground.
                            normals.Add((normal + .21f * (p - centre).normalized).normalized);
                            layers.Add(new Color32(0, 0, 255, 0));
                            float lift = Mathf.Clamp01((p.y - land.HeightAt(p.x, p.z)) / 1.25f);
                            uv.Add(new Vector2(0, -1.45f + .45f * lift));
                        }
                    }
                }
                if (vertices.Count >= 65535) throw new InvalidDataException("Oversized crag mesh");
                var mesh = new Mesh { name = "Bedrock_" + tile };
                mesh.SetVertices(vertices);
                mesh.SetNormals(normals);
                mesh.SetColors(layers);
                mesh.SetUVs(0, uv);
                mesh.SetTriangles(triangles, 0);
                var go = new GameObject(mesh.name);
                go.transform.SetParent(root, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = ground;
                var collider = go.AddComponent<MeshCollider>();
                collider.sharedMesh = mesh;
                solids.Add(collider);
                patches += triangles.Count / 3;
            }
            if (stream.Position != stream.Length) throw new InvalidDataException("Trailing crag data");
            Debug.Log($"SKIFIA_ALPINE tiles={Count} triangles={patches} snow=512");
        }
    }
}
