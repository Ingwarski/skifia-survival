namespace Skifia.Prototypes
{
    // Button edges arrive once per display frame. Held state is sampled by
    // every physics step. Keep camera takeover independent of route motion.
    public sealed class TrialControls
    {
        // Standalone benchmark arguments are mutually exclusive. Headless
        // package checks and the Editor must never start an attended replay.
        public enum Mode { Free, Views, DetailViews, Smoke, Hour, HourVSync, Thermal, ThermalVSync, Invalid }
        public const string UnityKeys = "--skifia-unity-keys";
        public const string UnityMovement = "--skifia-unity-movement";

        public static Mode Launch(string[] args, bool player)
        {
            Mode selected = Mode.Free;
            if (!player) return selected;
            bool unityKeys = false;
            foreach (string arg in args)
            {
                if (!arg.StartsWith("--skifia-", System.StringComparison.Ordinal)) continue;
                if (selected != Mode.Free || unityKeys) return Mode.Invalid;
                if (arg == UnityKeys || arg == UnityMovement)
                {
                    unityKeys = true;
                    continue;
                }
                selected = arg switch
                {
                    "--skifia-views" => Mode.Views,
                    "--skifia-detail-views" => Mode.DetailViews,
                    "--skifia-smoke" => Mode.Smoke,
                    "--skifia-hour" => Mode.Hour,
                    "--skifia-hour-vsync" => Mode.HourVSync,
                    "--skifia-thermal" => Mode.Thermal,
                    "--skifia-thermal-vsync" => Mode.ThermalVSync,
                    _ => Mode.Invalid
                };
            }
            return selected;
        }

        public static int Laps(Mode mode) => mode switch
        {
            Mode.Smoke => 1, Mode.Hour => 6, Mode.HourVSync => 6,
            Mode.Thermal => 9, Mode.ThermalVSync => 9, _ => 0
        };

        static bool Is60Hz(double hz) => hz >= 59.9 && hz <= 60.1;

        // Ordinary play can fall back to the software cap when the display
        // changes. The controlled vSync trial must reject that same change.
        public static (int fps, int interval) PlayPacing(Mode mode, bool standalone,
            bool paused, bool limitTo30, double hz)
        {
            if (paused) return (10, 0);
            if (!standalone || mode != Mode.Free || limitTo30) return (30, 0);
            return (60, Is60Hz(hz) ? 1 : 0);
        }

        public static bool RequiresSync(Mode mode) => mode == Mode.HourVSync || mode == Mode.ThermalVSync;

        public static int SyncInterval(Mode mode, double hz)
        {
            if (!RequiresSync(mode)) return 0;
            return Is60Hz(hz) ? 1 : -1;
        }

        public static int FrameCap(Mode mode) => mode switch
        {
            Mode.Smoke => 30, Mode.Hour => 60, Mode.HourVSync => 60,
            Mode.Thermal => 30, Mode.ThermalVSync => 60,
            _ => throw new System.ArgumentOutOfRangeException(nameof(mode))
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

        public void ResetStance()
        {
            low = fast = false;
            AtStart = false;
        }

        public void Advance(bool swimming)
        {
            if (Paused) return;
            if (swimming) low = fast = false;
            if (Guided && ++GuideTick == GuideEnd) Guided = false;
            if (++Tick == End) Paused = true;
        }
    }
}
