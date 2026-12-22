namespace Skifia.Prototypes
{
    // Button edges arrive once per display frame. Held state is sampled by
    // every physics step. Keep camera takeover independent of route motion.
    public sealed class TrialControls
    {
        // Standalone benchmark arguments are mutually exclusive. Headless
        // package checks and the Editor must never start an attended replay.
        public enum Mode { Free, Views, DetailViews, Smoke, Hour, HourVSync, Thermal, Invalid }

        public static Mode Launch(string[] args, bool player)
        {
            Mode selected = Mode.Free;
            if (!player) return selected;
            foreach (string arg in args)
            {
                if (!arg.StartsWith("--skifia-", System.StringComparison.Ordinal)) continue;
                if (selected != Mode.Free) return Mode.Invalid;
                selected = arg switch
                {
                    "--skifia-views" => Mode.Views,
                    "--skifia-detail-views" => Mode.DetailViews,
                    "--skifia-smoke" => Mode.Smoke,
                    "--skifia-hour" => Mode.Hour,
                    "--skifia-hour-vsync" => Mode.HourVSync,
                    "--skifia-thermal" => Mode.Thermal,
                    _ => Mode.Invalid
                };
            }
            return selected;
        }

        public static int Laps(Mode mode) => mode switch
        {
            Mode.Smoke => 1, Mode.Hour => 6, Mode.HourVSync => 6, Mode.Thermal => 9, _ => 0
        };

        // One refresh per frame on the M1 panel. Reject unknown rates and
        // other display modes instead of silently changing the workload.
        public static int SyncInterval(Mode mode, double hz)
        {
            if (mode != Mode.HourVSync) return 0;
            return hz >= 59.9 && hz <= 60.1 ? 1 : -1;
        }

        public static int FrameCap(int laps) => laps switch
        {
            1 => 30, 6 => 60, 9 => 30,
            _ => throw new System.ArgumentOutOfRangeException(nameof(laps))
        };

        public const int End = 15 * 60 * 60, GuideEnd = 300 * 60;
        public static bool ValidRate(int rate) => rate == 30 || rate == 40 || rate == 45 || rate == 60;
        public bool CanMeasure => !Paused && AtStart && Tick < End - GuideEnd;
        public int Tick { get; private set; }
        public int GuideTick { get; private set; }
        public bool Guided { get; private set; }
        public bool FreeLook { get; private set; }
        public bool AtStart { get; private set; } = true;
        public bool Paused { get; private set; }
        public bool Ended => Tick >= End;
        bool toggleLow, toggleFast, low, fast;

        public void Pause(bool value)
        {
            Paused = value || Ended;
        }

        public void SetToggles(bool crouch, bool sprint)
        {
            if (toggleLow != crouch) low = false;
            if (toggleFast != sprint) fast = false;
            toggleLow = crouch;
            toggleFast = sprint;
        }

        public void Press(bool guide, bool nearSpawn, bool manual, bool crouch, bool sprint, bool swimming)
        {
            if (Paused) return;
            if (guide)
            {
                Guided = !Guided && AtStart && nearSpawn;
                if (Guided) AtStart = false;
            }
            if (manual || crouch) Guided = AtStart = false;
            if (Guided || swimming) low = fast = false;
            else
            {
                if (toggleLow && crouch) low = !low;
                if (toggleFast && sprint) fast = !fast;
            }
        }

        public void MouseMoved()
        {
            if (Guided && !Paused) FreeLook = true;
        }

        public bool Crouch(bool held) => toggleLow ? low : held;
        public bool Sprint(bool held) => toggleFast ? fast : held;

        public void Advance(bool swimming)
        {
            if (Paused) return;
            if (swimming) low = fast = false;
            if (Guided && ++GuideTick == GuideEnd) Guided = false;
            if (++Tick == End) Paused = true;
        }
    }
}
