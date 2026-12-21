using System;
using UnityEngine;

namespace Skifia.Prototypes
{
    // Both the Editor probe and the player construct the same island at identity.
    public sealed class IslandWorld
    {
        [Serializable] sealed class View
        {
            public float yaw_deg = 0, pitch_deg = 0, vertical_fov_deg = 0;
        }
        [Serializable] sealed class Player
        {
            public float[] position_m = null;
            public View camera = null;
        }
        [Serializable] sealed class World
        {
            public int seed = 0;
            public Player player = null;
        }
        [Serializable] sealed class Scatter
        {
            public int seed = 0;
            public Vector4[] pine = null, boulder = null;
        }

        public readonly IslandLandscape Land;
        public readonly IslandGrove Grove;
        public readonly IslandWalker Walker;
        public readonly SharedReplay Replay;

        static TextAsset Asset(string name)
        {
            var file = Resources.Load<TextAsset>("Island/" + name);
            if (!file) throw new InvalidOperationException("Missing island input " + name);
            return file;
        }

        public IslandWorld(Transform root)
        {
            var world = JsonUtility.FromJson<World>(Asset("world").text);
            var layout = JsonUtility.FromJson<Scatter>(Asset("scatter").text);
            if (world.seed != 1701 || layout.seed != world.seed || layout.pine.Length != 1800 ||
                layout.boulder.Length != 240 || world.player.camera.vertical_fov_deg != SharedReplay.VerticalFovDeg)
                throw new ArgumentException("Unexpected island configuration");
            var field = SharedTerrain.Decode(Asset("heights").bytes, Asset("biomes").bytes);
            Replay = SharedReplay.Decode(Asset("replay").text);
            Land = new IslandLandscape(root, field, layout.pine, layout.boulder);
            Grove = new IslandGrove(root, Land, layout.pine, layout.boulder);
            float[] p = world.player.position_m;
            View view = world.player.camera;
            Walker = new IslandWalker(root, Land, new Vector3(p[0], 0, -p[1]), view.yaw_deg, view.pitch_deg);
            Physics.SyncTransforms();
        }
    }
}
