using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace Skifia.Prototypes
{
    // Native inspection only. No camera cuts or readbacks during the timed runs.
    // Keep Views in sync with island_views.gd. World Z runs north in this player.
    public sealed class IslandViews
    {
        readonly struct Pose
        {
            public readonly string name;
            public readonly float east, south, yaw, pitch, day, dusk, seconds;
            public readonly int moon;

            public Pose(string name, float east, float south, float yaw, float pitch,
                float day, float dusk, float seconds = 5f, int moon = 0)
            {
                this.name = name;
                this.east = east;
                this.south = south;
                this.yaw = yaw;
                this.pitch = pitch;
                this.day = day;
                this.dusk = dusk;
                this.seconds = seconds;
                this.moon = moon;
            }
        }

        static readonly Pose[] Views =
        {
            new Pose("beach", 786, 1280, 244.59f, -6, 0, 0),
            new Pose("surf", 782, 1294, 217, -18, 0, 1),
            new Pose("forest", 570, 1130, 335, 3, 1, 0),
            new Pose("boulder", 920, 927, 66, -8, 0, 0),
            new Pose("meadow", 746, 1215, 320, -5, 0, 0),
            new Pose("ridge", 650, 874, 107, -12, 1, 0),
        };

        // Unity-only close inspection at seed 1701. Compare moving foam from the
        // same place, look up between two trunks, then inspect the ridge and its foot.
        static readonly Pose[] Details =
        {
            new Pose("foam-early", 780, 1298, 256, -30, 0, 0, 5f),
            new Pose("foam-late", 780, 1298, 256, -30, 0, 0, 6.75f),
            new Pose("pine-crown", 671, 1105, 103, 20, 1, 0, 5f),
            new Pose("slope-face", 730, 898, 54, -7, 1, 0, 5f),
            new Pose("ridge-edge", 657, 909, 28, -18, 1, 0, 5f),
            new Pose("ridge-basin", 662.2f, 909.3f, 58, -14.5f, 1, 0, 5f),
            new Pose("pine-profile", 570, 1130, 335, 9, 1, 0, 5f),
            new Pose("snow-seam", 647, 860, 28, -20, 1, 0, 5f),
            // Match the ridge HUD at 01:56. Pitch inferred from the sun's screen
            // position. Hold camera and wind time fixed in each lighting pair.
            new Pose("sky-ridge", 665.8f, 912.9f, 253, 23.1f, 0, 0, 116f),
            new Pose("sky-water", 779, 1296, 243, 7, 0, 0, 116f),
            new Pose("sky-noon", 665.8f, 912.9f, 253, 23.1f, 1, 0, 116f),
            new Pose("sky-dusk", 779, 1296, 243, 7, 0, 1, 116f),
            new Pose("moon-rise", 779, 1296, 130, 4, 0, 0, 116f, 1),
            new Pose("moon-set", 779, 1296, 230, 4, 0, 0, 116f, -1),
        };
        readonly IslandWorld world;
        readonly IslandCoast coast;
        readonly Transform eye;
        readonly bool detail;
        float seconds = 5f;

        public IslandViews(IslandWorld world, IslandCoast coast, bool detail)
        {
            this.world = world;
            this.coast = coast;
            this.detail = detail;
            eye = world.Walker.Camera.transform;
        }

        public void Draw()
        {
            // Unity instanced draws are valid for just one rendered frame.
            world.Grove.UpdateFocus(eye.position, seconds, world.Walker.Camera);
            coast.UpdateView(seconds);
        }

        static bool Save(string path, Texture2D frame)
        {
            if (!Application.isFocused || Screen.width != frame.width || Screen.height != frame.height)
                return false;
            var previous = RenderTexture.active;
            try
            {
                RenderTexture.active = null;
                frame.ReadPixels(new Rect(0, 0, frame.width, frame.height), 0, 0, false);
                byte[] bytes = frame.EncodeToJPG(96);
                if (bytes == null || bytes.Length == 0 || bytes.Length > 8 * 1024 * 1024)
                    return false;
                using (var output = File.Open(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    output.Write(bytes, 0, bytes.Length);
                return true;
            }
            finally { RenderTexture.active = previous; }
        }

        public IEnumerator Record()
        {
            var end = new WaitForEndOfFrame();
            for (int i = 0; i < 60; ++i) yield return end;
            int width = Screen.width, height = Screen.height;
            Texture2D frame = null;
            int exit = 1;
            try
            {
                if (width < 720 || height < 450 || width > 4096 || height > 2560) yield break;
                long epoch = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                int pid = System.Diagnostics.Process.GetCurrentProcess().Id;
                var poses = detail ? Details : Views;
                string prefix = detail ? "detail-views" : "views";
                string folder = $"{prefix}-{pid}-{epoch}";
                string directory = Path.Combine(Application.persistentDataPath, folder);
                if (Directory.Exists(directory)) yield break;
                Directory.CreateDirectory(directory);
                frame = new Texture2D(width, height, TextureFormat.RGB24, false);
                foreach (var pose in poses)
                {
                    seconds = pose.seconds;
                    float y = world.Land.HeightAt(pose.east, -pose.south) + 1.62f;
                    eye.SetPositionAndRotation(new Vector3(pose.east, y, -pose.south),
                        Quaternion.Euler(-pose.pitch, pose.yaw, 0f));
                    coast.Weather(pose.day, pose.dusk, 0f, pose.moon);
                    for (int i = 0; i < 12; ++i) yield return end;
                    if (!Save(Path.Combine(directory, pose.name + ".jpg"), frame)) yield break;
                }
                string marker = detail ? "SKIFIA_DETAIL_VIEWS_COMPLETE" : "SKIFIA_VIEWS_COMPLETE";
                Debug.Log($"{marker} {folder} pixels={width}x{height} count={poses.Length}");
                exit = 0;
            }
            finally
            {
                if (frame) UnityEngine.Object.Destroy(frame);
                Application.Quit(exit);
            }
        }
    }
}
