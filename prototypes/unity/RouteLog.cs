using System;
using System.IO;
using UnityEngine;

namespace Skifia.Prototypes
{
    // One attempt per process. Both engines report positive south in metres.
    public sealed class RouteLog
    {
        StreamWriter output;
        long epoch;
        double start;

        public bool Begin(int rate)
        {
            if (output != null || !TrialControls.ValidRate(rate)) return false;
            epoch = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            int pid = System.Diagnostics.Process.GetCurrentProcess().Id;
            string path = Path.Combine(Application.persistentDataPath, $"island-{pid}-{epoch}.csv");
            try
            {
                output = new StreamWriter(File.Open(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read));
                output.WriteLine("epoch_ms,elapsed_ms,tick,cap,vsync,east,south,height,yaw,pitch,swim,status");
                start = Time.realtimeSinceStartupAsDouble;
                return true;
            }
            catch (IOException)
            {
                output?.Dispose();
                return false;
            }
        }

        public void Sample(int tick, IslandWalker player, string status)
        {
            Vector3 p = player.Position;
            double ms = (Time.realtimeSinceStartupAsDouble - start) * 1000;
            int swimming = player.Swimming ? 1 : 0;
            output.WriteLine(FormattableString.Invariant(
                $"{epoch},{ms:F3},{tick},{Application.targetFrameRate},{QualitySettings.vSyncCount},{p.x:F4},{-p.z:F4},{p.y:F4},{player.YawDeg:F3},{player.PitchDeg:F3},{swimming},{status}"));
            output.Flush();
            if (status != "run") output.Dispose();
        }
    }
}
