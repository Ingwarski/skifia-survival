using UnityEngine;

namespace Skifia.Prototypes
{
    // Resources shares the rock photo between the outcrops and scattered stones.
    static class IslandSurface
    {
        public static Texture2D Load(string name)
        {
            var map = Resources.Load<Texture2D>("Surfaces/" + name);
            if (!map || map.width != 1024 || map.height != 1024 || map.mipmapCount < 2)
                throw new System.InvalidOperationException("Missing or incomplete island surface " + name);
            map.wrapMode = TextureWrapMode.Repeat;
            map.filterMode = FilterMode.Trilinear;
            map.anisoLevel = 1;
            return map;
        }
    }
}
