using System;
using System.Collections.Generic;
using UnityEngine;

namespace Skifia.Prototypes
{
    // Load the verified seed 1701 replay once. Only input repeats at the lap boundary.
    public sealed class SharedReplay
    {
        public const int TickHz = 60;
        public const int LapTicks = 36000;
        public const int VerticalFovDeg = 65;

        [Serializable]
        private class Key
        {
            public double tick = double.NaN;
        }

        [Serializable]
        private sealed class Motion : Key
        {
            public double east_mps = double.NaN, south_mps = double.NaN;
            public string mode = "";
        }

        [Serializable]
        private sealed class CameraKey : Key
        {
            public double yaw_deg = double.NaN, pitch_deg = double.NaN;
        }

        [Serializable]
        private sealed class Edge : Key
        {
            public string action = "";
        }

        [Serializable]
        private sealed class ReplayData
        {
            public double version = 0, seed = 0, tick_hz = 0, lap_ticks = 0, vertical_fov_deg = 0;
            public string status = "";
            public Motion[] motion = null;
            public CameraKey[] camera = null;
            public Edge[] actions = null;
        }

        public readonly struct Frame
        {
            public readonly Vector3 WishVelocity, ViewDirection;
            public readonly double YawDeg, PitchDeg;
            public readonly string Mode, Action;

            internal Frame(Vector3 wish, double yaw, double pitch, string mode, string action)
            {
                WishVelocity = wish;
                YawDeg = yaw;
                PitchDeg = pitch;
                Mode = mode;
                Action = action;
                double y = yaw * Math.PI / 180, p = pitch * Math.PI / 180;
                ViewDirection = new Vector3((float)(Math.Sin(y) * Math.Cos(p)),
                    (float)Math.Sin(p), (float)(Math.Cos(y) * Math.Cos(p)));
            }
        }

        private readonly Motion[] motion;
        private readonly CameraKey[] camera;
        private readonly Dictionary<int, string> actions = new Dictionary<int, string>();

        public static SharedReplay Decode(string jsonText) =>
            new SharedReplay(JsonUtility.FromJson<ReplayData>(jsonText));

        private SharedReplay(ReplayData data)
        {
            if (data == null || data.status != "proposed" || data.version != 1 || data.seed != 1701 ||
                data.tick_hz != TickHz || data.lap_ticks != LapTicks || data.vertical_fov_deg != VerticalFovDeg)
                throw new ArgumentException("Invalid replay header.");
            ValidateTicks(data.motion);
            ValidateTicks(data.camera);
            ValidateTicks(data.actions, true);
            motion = data.motion;
            camera = data.camera;
            foreach (var key in motion)
            {
                if (!(Math.Abs(key.east_mps) <= float.MaxValue && Math.Abs(key.south_mps) <= float.MaxValue))
                    throw new ArgumentException("Invalid replay velocity.");
                if (key.mode != "walk" && key.mode != "swim" && key.mode != "run" &&
                    key.mode != "idle" && key.mode != "drive")
                    throw new ArgumentException("Invalid replay mode.");
            }
            foreach (var key in camera)
                if (!(key.yaw_deg >= 0 && key.yaw_deg < 360 && Math.Abs(key.pitch_deg) <= 90))
                    throw new ArgumentException("Invalid replay angle.");
            foreach (var edge in data.actions)
            {
                if (string.IsNullOrWhiteSpace(edge.action))
                    throw new ArgumentException("Missing replay action.");
                actions.Add((int)edge.tick, edge.action);
            }
        }

        private static void ValidateTicks(Key[] keys, bool edges = false)
        {
            if (keys == null)
                throw new ArgumentException("Missing replay track.");
            double previous = -1;
            foreach (var key in keys)
            {
                if (key == null || !(key.tick > previous && key.tick <= LapTicks &&
                    key.tick == Math.Floor(key.tick)) || (edges && key.tick == LapTicks))
                    throw new ArgumentException("Invalid replay tick.");
                previous = key.tick;
            }
            if (!edges && (previous != LapTicks || keys[0].tick != 0))
                throw new ArgumentException("Missing replay endpoint.");
        }

        private static int Interval(Key[] keys, int tick)
        {
            int left = 0, right = keys.Length - 1;
            while (right - left > 1)
            {
                int mid = (left + right) / 2;
                if (keys[mid].tick <= tick) left = mid;
                else right = mid;
            }
            return left;
        }

        private static double WrapDegrees(double angle)
        {
            double remainder = angle % 360;
            return remainder < 0 ? remainder + 360 : remainder;
        }

        // Pass the wish to normal locomotion. World +X points east and -Z points south.
        public Frame Sample(long absoluteTick)
        {
            if (absoluteTick < 0) throw new ArgumentOutOfRangeException(nameof(absoluteTick));
            int tick = (int)(absoluteTick % LapTicks);
            int i = Interval(motion, tick);
            Motion a = motion[i], b = motion[i + 1];
            double u = (tick + 0.5 - a.tick) / (b.tick - a.tick);
            double east = a.east_mps + u * (b.east_mps - a.east_mps);
            double south = a.south_mps + u * (b.south_mps - a.south_mps);

            i = Interval(camera, tick);
            CameraKey c = camera[i], d = camera[i + 1];
            u = (tick - c.tick) / (d.tick - c.tick);
            u = u * u * (3 - 2 * u);
            double arc = WrapDegrees(d.yaw_deg - c.yaw_deg + 180) - 180;
            double yaw = WrapDegrees(c.yaw_deg + u * arc);
            double pitch = c.pitch_deg + u * (d.pitch_deg - c.pitch_deg);
            actions.TryGetValue(tick, out string action);
            return new Frame(new Vector3((float)east, 0, (float)-south), yaw, pitch, a.mode, action ?? "");
        }
    }
}
