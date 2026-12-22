using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using static System.FormattableString;

namespace Skifia.Prototypes
{
    public sealed class FieldRun : IDisposable
    {
        public readonly Outing State = new Outing();
        public readonly FieldSites Sites;
        readonly IslandWorld world;
        readonly IslandCoast coast;
        readonly StreamWriter stream;
        readonly int[] renderCounts;
        int renders;
        bool disposed;
        readonly int stopTick;
        readonly double start;
        float heading = 77, speed;
        bool afterAction;
        public string Failed { get; private set; }
        public bool Ended => Failed != null || State.tick >= stopTick;

        public FieldRun(Transform parent, IslandWorld island, IslandCoast environment, int laps, bool logging)
        {
            if ((laps != 1 && laps != 6 && laps != 9) || !Outing.Verify())
                throw new InvalidOperationException("Interaction or storage check failed");
            stopTick = laps * SharedReplay.LapTicks;
            world = island;
            coast = environment;
            Sites = new FieldSites(parent, island.Land);
            Sites.UpdateState(State, island.Walker.Position, heading, coast);
            if (logging)
            {
                long epoch = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                int pid = System.Diagnostics.Process.GetCurrentProcess().Id;
                string path = Path.Combine(Application.persistentDataPath, $"outing-{pid}-{epoch}.jsonl");
                stream = new StreamWriter(File.Open(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read));
                renderCounts = new int[stopTick / SharedReplay.TickHz + 1];
                RenderPipelineManager.endCameraRendering += CountRender;
            }
            start = Time.realtimeSinceStartupAsDouble;
        }

        // Metal measures presentations separately. Count only the player's URP camera here.
        void CountRender(ScriptableRenderContext context, Camera camera)
        {
            if (camera == world.Walker.Camera) renders++;
        }

        void Checkpoint(SharedReplay.Frame frame)
        {
            int t = State.tick, phase = t % 36000;
            var player = world.Walker;
            var at = player.Position;
            var actors = Sites.Patrols.ActivePositions();
            int expected = phase < 7200 ? 0 : phase < 18000 ? 3 : phase < 28800 ? 20 : 0;
            if (actors.Count != expected) Failed = "patrol count";
            if (stream == null) return;
            double elapsed = Time.realtimeSinceStartupAsDouble - start;
            if (t % SharedReplay.TickHz == 0) renderCounts[t / SharedReplay.TickHz] = renders;
            string weather = phase < 7200 ? "clear_dawn" : phase < 18000 ? "clear_daylight" :
                phase < 28800 ? "dusk_before_storm" : "storm_clearing_to_dawn";
            string movement = State.vehicle_occupied ? "vehicle" : player.Swimming ? "swim" : "foot";
            string Flag(bool v) => v ? "true" : "false";
            // Only fixed keys, validated mode names and generated patrol IDs enter the trace.
            string paths = string.Join(",", actors.Select(a => Invariant($"\"{a.Key}\":[{a.Value[0]:R},{a.Value[1]:R}]")));
            stream.Write(Invariant($"{{\"tick\":{t},\"elapsed_s\":{elapsed:R},\"mode\":\"{frame.Mode}\",\"weather\":\"{weather}\","));
            stream.Write(Invariant($"\"locomotion\":\"{movement}\",\"east_m\":{at.x:R},\"south_m\":{-at.z:R},\"yaw_deg\":{player.YawDeg:R},\"pitch_deg\":{player.PitchDeg:R},\"vertical_fov_deg\":{player.Camera.fieldOfView:R},"));
            stream.Write(Invariant($"\"actions_done\":{State.actions_done},\"player_scrap\":{State.player_scrap},\"storage_scrap\":{State.storage_scrap},\"storage_open\":{Flag(State.storage_open)},"));
            stream.Write(Invariant($"\"vehicle_occupied\":{Flag(State.vehicle_occupied)},\"vehicle_m\":[{State.car_east:R},{State.car_south:R}],\"door_open\":{Flag(State.door_open)},"));
            stream.WriteLine(Invariant($"\"actors\":{{{paths}}},\"energy\":{State.energy},\"blanks\":{State.blanks},\"fittings\":{State.fittings}}}"));
            stream.Flush();
        }

        public void Step()
        {
            var player = world.Walker;
            var frame = world.Replay.Sample(State.tick);
            var at = player.Position;
            if (State.tick % 60 == 0 || afterAction || frame.Action != "") Checkpoint(frame);
            afterAction = frame.Action != "";
            if (!State.Interact(frame.Action, at.x, -at.z))
            {
                Failed = $"Cannot {frame.Action} at {at}";
                return;
            }
            if (State.vehicle_occupied)
            {
                Vector3 wish = frame.WishVelocity;
                speed = Mathf.MoveTowards(speed, wish.magnitude, Movement.Dt * 13f);
                if (wish.magnitude > .001f)
                    heading = Mathf.MoveTowardsAngle(heading, Mathf.Atan2(wish.x, wish.z) * Mathf.Rad2Deg,
                        Movement.Dt * 2.6f * Mathf.Rad2Deg);
                var forward = Quaternion.Euler(0, heading, 0) * Vector3.forward;
                frame = new SharedReplay.Frame(forward * speed, frame.YawDeg, frame.PitchDeg, frame.Mode, frame.Action);
            }
            player.Step(Vector2.zero, false, false, false, frame, true);
            if (State.vehicle_occupied)
            {
                State.car_east = player.Position.x;
                State.car_south = -player.Position.z;
            }
            State.Advance();
            Sites.UpdateState(State, player.Position, heading, coast);
            if (State.tick == stopTick) Checkpoint(world.Replay.Sample(State.tick));
        }

        public void Dispose()
        {
            if (stream == null || disposed) return;
            disposed = true;
            RenderPipelineManager.endCameraRendering -= CountRender;
            stream.Dispose();
            if (Failed != null || State.tick != stopTick) return;

            // Flush bounded lines after the final checkpoint, including the endpoint sample.
            const int chunk = 120;
            for (int i = 0; i < renderCounts.Length; i += chunk)
            {
                string counts = string.Join(",", renderCounts.Skip(i).Take(chunk));
                Debug.Log($"SKIFIA_CAMERA second={i} cumulative={counts}");
            }
        }
    }
}
