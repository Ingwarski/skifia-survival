using System.IO;
using UnityEngine;

namespace Skifia.Prototypes
{
    // The scan belongs to the draw list only. Physics uses IslandGrove's resident hull.
    internal static class ScannedRock
    {
        public static void Bind(Material material)
        {
            Texture2D map = Resources.Load<Texture2D>("Scans/BoulderAlbedo");
            if (!map || map.width != 1024 || map.height != 1024 || map.mipmapCount < 2)
                throw new InvalidDataException("Incomplete boulder albedo");
            map.wrapMode = TextureWrapMode.Clamp;
            map.filterMode = FilterMode.Trilinear;
            map.anisoLevel = 2;
            material.SetTexture("_BoulderAlbedo", map);
        }

        static Vector3 ReadVector(BinaryReader reader) =>
            new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());

        public static Mesh Load(Color stone)
        {
            TextAsset asset = Resources.Load<TextAsset>("Scans/Boulder");
            if (!asset) throw new InvalidDataException("Missing boulder geometry");
            using var stream = new MemoryStream(asset.bytes, false);
            using var reader = new BinaryReader(stream);
            if (reader.ReadUInt32() != 0x31524B53) throw new InvalidDataException("Expected SKR1");
            int count = reader.ReadUInt16(), triangles = reader.ReadUInt16();
            if (count < 3 || triangles < 1 || stream.Length != 8 + count * 32 + triangles * 6)
                throw new InvalidDataException("Invalid boulder mesh size");
            var positions = new Vector3[count];
            var normals = new Vector3[count];
            var uv = new Vector2[count];
            var colors = new Color[count];
            var indices = new int[triangles * 3];
            stone.a = .0625f; // Grove shader tag for rock with the scan's original UVs.
            for (int i = 0; i < count; ++i)
            {
                positions[i] = ReadVector(reader);
                normals[i] = ReadVector(reader);
                uv[i] = new Vector2(reader.ReadSingle(), reader.ReadSingle());
                colors[i] = stone;
            }
            for (int i = 0; i < indices.Length; ++i)
            {
                indices[i] = reader.ReadUInt16();
                if (indices[i] >= count) throw new InvalidDataException("Invalid boulder index");
            }
            return new Mesh
            {
                name = "Boulder 01",
                vertices = positions,
                normals = normals,
                uv = uv,
                colors = colors,
                triangles = indices
            };
        }
    }
}
