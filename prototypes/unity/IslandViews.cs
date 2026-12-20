using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace Skifia.Prototypes
{
    // Native inspection only. No camera cuts or readbacks during the timed runs.
    // Keep in sync with island_views.gd. World Z runs north in this player.
    public sealed class IslandViews
    {
        static readonly (string name, float east, float south, float yaw, float pitch, float day, float dusk)[] Views =
        {
            ("beach", 786, 1280, 244.59f, -6, 0, 0),
            ("surf", 782, 1294, 217, -18, 0, 1),
            ("forest", 570, 1130, 335, 3, 1, 0),
            ("boulder", 920, 927, 66, -8, 0, 0),
            ("meadow", 746, 1215, 320, -5, 0, 0),
            ("ridge", 650, 874, 107, -12, 1, 0),
        };
        readonly IslandWorld world;
        readonly IslandCoast coast;
        readonly Transform eye;

        public IslandViews(IslandWorld world, IslandCoast coast)
        {
            this.world = world;
            this.coast = coast;
            eye = world.Walker.Camera.transform;
        }

        public void Draw()
        {
            // Unity instanced draws are valid for just one rendered frame.
            world.Grove.UpdateFocus(eye.position, 5f);
            coast.UpdateView(5f);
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
                string directory = Path.Combine(Application.persistentDataPath, $"views-{pid}-{epoch}");
                if (Directory.Exists(directory)) yield break;
                Directory.CreateDirectory(directory);
                frame = new Texture2D(width, height, TextureFormat.RGB24, false);
                foreach (var pose in Views)
                {
                    float y = world.Land.HeightAt(pose.east, -pose.south) + 1.62f;
                    eye.SetPositionAndRotation(new Vector3(pose.east, y, -pose.south),
                        Quaternion.Euler(-pose.pitch, pose.yaw, 0f));
                    coast.Weather(pose.day, pose.dusk, 0f);
                    for (int i = 0; i < 12; ++i) yield return end;
                    if (!Save(Path.Combine(directory, pose.name + ".jpg"), frame)) yield break;
                }
                Debug.Log($"SKIFIA_VIEWS_COMPLETE views-{pid}-{epoch} pixels={width}x{height} count={Views.Length}");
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
