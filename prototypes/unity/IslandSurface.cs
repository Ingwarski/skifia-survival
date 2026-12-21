using UnityEngine;

namespace Skifia.Prototypes
{
    // All terrain tiles share the same immutable texture set.
    static class IslandSurface
    {
        public static Texture2D Load(string name)
            => Map("Surfaces/" + name);

        public static void BindAlpine(Material ground)
        {
            foreach (var pair in new[] { ("cliff", "_Cliff"), ("snow", "_Snow") })
            {
                string path = "Alpine/" + pair.Item1;
                ground.SetTexture(pair.Item2 + "Albedo", Map(path + "_diff"));
                ground.SetTexture(pair.Item2 + "Normal", Map(path + "_nor_gl"));
                ground.SetTexture(pair.Item2 + "Arm", Map(path + "_arm"));
            }
        }

        static Texture2D Map(string name)
        {
            var map = Resources.Load<Texture2D>(name);
            if (!map || map.width != 1024 || map.height != 1024 || map.mipmapCount < 2)
                throw new System.InvalidOperationException("Missing or incomplete island surface " + name);
            map.wrapMode = TextureWrapMode.Repeat;
            map.filterMode = FilterMode.Trilinear;
            map.anisoLevel = 4;
            return map;
        }
    }
}
