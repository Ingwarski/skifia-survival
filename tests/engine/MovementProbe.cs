// Exercises the controller's fixed-step rules. Actual contacts need a Unity scene.
using System;
using System.Numerics;
using Skifia.Prototypes;

internal static class MovementProbe
{
    private static void Check(bool ok, string label)
    {
        if (!ok) throw new InvalidOperationException(label);
    }

    private static void Near(float actual, float expected, string label) =>
        Check(Math.Abs(actual - expected) < 0.0001f, $"{label} expected {expected}, got {actual}");

    private static void Pace()
    {
        var m = new Movement();
        void Tick(bool crouch, bool sprint) =>
            m.Advance(0f, 0f, true, false, Vector2.One, false, crouch, sprint, false);
        void Measure(bool crouch, bool sprint, float metres)
        {
            for (int i = 0; i < 18; i++) Tick(crouch, sprint);
            Vector2 distance = Vector2.Zero;
            for (int i = 0; i < 60; i++)
            {
                Tick(crouch, sprint);
                distance += m.Travel(750f, -750f, 1500f);
            }
            Near(distance.Length(), metres, "One second diagonal travel");
            Check(m.Sprinting == (sprint && !crouch), "Crouch must override sprint");
        }
        Tick(false, false);
        Near(m.Stride.Length(), 0.4f, "Acceleration per ground tick");
        Measure(false, false, 3.5f);
        Measure(false, true, 6.4f);
        Measure(true, true, 1.8f);
        Measure(false, false, 3.5f);
        Near(m.Travel(1500f - 0.32f, -0.32f, 1500f).Length(), 0f, "Northeast boundary");
        m.Aim(180f, 0f);
        // Reversing from +3.5 to -6.4 takes 25 ground ticks at 0.4 m/s per tick.
        // Check the transient separately before measuring steady-state distance.
        for (int i = 0; i < 24; i++) Tick(false, true);
        Near(m.Stride.Length(), 6.1f, "Reversal before terminal pace");
        Tick(false, true);
        Near(m.Stride.Length(), 6.4f, "Reversal at terminal pace");
        Measure(false, true, 6.4f);
        Near(m.Travel(0.32f, 0.32f - 1500f, 1500f).Length(), 0f, "Southwest boundary");
    }

    private static void StanceAndJump()
    {
        var m = new Movement();
        void Tick(bool crouch, bool overhead, bool jump) =>
            m.Advance(0f, 0f, true, overhead, Vector2.Zero, jump, crouch, false, false);
        for (int i = 1; i <= 9; i++)
        {
            Tick(true, false, false);
            Near(m.Height, 1.80f - i * (4f / 60f), "Smooth stance");
            Near(m.EyeHeight, m.Height - 0.18f, "Eye tracks stance");
        }
        for (int i = 0; i < 30; i++)
        {
            Tick(false, true, true);
            Check(m.Crouched, "Ceiling blocks standing");
            Near(m.Vertical, 0f, "Ceiling blocks jumping");
            Near(m.Height, 1.20f, "Low capsule");
            Near(m.EyeHeight, 1.02f, "Low view");
        }
        for (int i = 0; i < 9; i++) Tick(false, false, true);
        Check(!m.Crouched, "Automatic stand after clearing ceiling");
        Near(m.Height, 1.8f, "Standing capsule");
        Near(m.EyeHeight, 1.62f, "Standing view");
        Near(m.Vertical, 0f, "Held jump must not repeat");
        Tick(false, false, false);
        Tick(false, false, true);
        Near(m.Vertical, 6.1f, "Jump");
        m.Advance(0f, 0.1f, false, false, Vector2.UnitY, true, false, false, false);
        Near(m.Vertical, 6.1f - 19.6f / 60f, "Gravity");
        Near(m.Stride.Length(), 0.10f, "Air control");
        m.ResolveContacts(false, true);
        Near(m.Vertical, 0f, "Head contact");
        for (int i = 0; i < 120; i++)
            m.Advance(-100f, 0f, false, false, Vector2.Zero, false, false, false, false);
        Near(m.Vertical, -35f, "Fall speed limit");
        m.ResolveContacts(true, false);
        Near(m.Vertical, 0f, "Landing");
    }

    private static void Swim()
    {
        var m = new Movement();
        void Tick(float depth, float feet, bool dive = false, bool rise = false) =>
            m.Advance(-depth, feet, false, false, Vector2.UnitY, rise, true, true, dive);
        Tick(2f, -1f);
        Check(!m.Swimming, "Feet above water entry threshold");
        Tick(1.47f, -1.3f);
        Check(!m.Swimming, "Wading");
        Tick(1.48f, -1.3f);
        Check(m.Swimming, "Entered water");
        for (int i = 0; i < 60; i++) Tick(1.40f, -1.30f);
        Check(m.Swimming && !m.Crouched && !m.Sprinting, "Surf hysteresis and swim posture");
        Near(m.Stride.Length(), 2.1f, "Swim pace");
        Near(m.Vertical, 0f, "Crouch input alone must not dive");
        for (int i = 0; i < 20; i++) Tick(5f, -2f, true);
        Near(m.Vertical, -1.7f, "Dive");
        for (int i = 0; i < 20; i++) Tick(5f, -2f);
        Near(m.Vertical, 0.95f, "Float");
        for (int i = 0; i < 20; i++) Tick(5f, -2f, false, true);
        Near(m.Vertical, 2.5f, "Surface");
        Tick(1.32f, -1.3f);
        Check(!m.Swimming, "Beach exit");
    }

    private static void ViewAndGuide()
    {
        var m = new Movement();
        m.Aim(244.59f, -6f);
        m.Look(1250f, -1300f);
        Near(m.YawDeg, 9.59f, "Wrap heading");
        Near(m.PitchDeg, -89f, "Pitch limit");
        m.Aim(90f, 0f);
        for (int i = 0; i < 10; i++)
            m.Advance(0f, 0f, true, false, Vector2.UnitY, false, false, false, false);
        Near(m.Stride.X, 3.5f, "Facing east");
        Near(m.Stride.Y, 0f, "Facing east");
        var guided = new Vector2(-1.7f, 2.1f);
        for (int i = 0; i < 20; i++)
            m.Advance(0f, 0f, true, false, Vector2.One, true, true, true, true, guided);
        Near((m.Stride - guided).Length(), 0f, "Replay keeps its recorded world velocity");
        Check(!m.Crouched && !m.Sprinting && m.Vertical == 0f, "Manual modifiers during guide");
    }

    private static void Controls()
    {
        var input = new TrialControls();
        Check(input.CanMeasure && TrialControls.ValidRate(30) && TrialControls.ValidRate(40)
            && TrialControls.ValidRate(45) && TrialControls.ValidRate(60)
            && !TrialControls.ValidRate(0) && !TrialControls.ValidRate(120), "Bounded replay rates");
        Check(input.Crouch(true) && !input.Sprint(false), "Default hold");
        input.SetToggles(true, true);
        input.Press(false, true, false, true, true, false);
        Check(input.Crouch(false) && input.Sprint(false), "Tap both controls");
        input.Advance(true);
        Check(!input.Crouch(true) && !input.Sprint(true), "Water clears toggles");
        input.Press(true, true, false, false, false, false);
        Check(!input.Guided && !input.CanMeasure, "Crouch cancels start");
        input = new TrialControls();
        input.Press(true, true, false, false, false, false);
        input.Pause(true);
        input.Advance(false);
        input.MouseMoved();
        Check(input.GuideTick == 0 && input.Tick == 0 && !input.FreeLook, "Pause freezes route and look");
        input.Pause(false);
        input.MouseMoved();
        Check(input.FreeLook && input.Guided, "Mouse can look during guidance");
        for (int i = 0; i < 18000; i++) input.Advance(false);
        Check(!input.Guided && input.GuideTick == 18000 && !input.AtStart, "Guide hands back control");
        for (int i = 18000; i < 54001; i++) input.Advance(false);
        input.Pause(false);
        Check(input.Ended && input.Paused && input.Tick == 54000, "Cannot resume a finished trial");
        input = new TrialControls();
        input.Press(true, true, false, false, false, false);
        input.Press(false, true, false, true, false, false);
        Check(!input.Guided && !input.AtStart, "Crouching interrupts the route");
    }

    private static void GameplayPacing()
    {
        var controls = new TrialControls();
        var mode = TrialControls.Launch(Array.Empty<string>(), true);
        (int fps, int interval) Current(double hz, bool limitTo30 = false) =>
            TrialControls.PlayPacing(mode, true, controls.Paused, limitTo30, hz);

        foreach (double hz in new[] { 59.9, 59.94, 60.0, 60.1 })
        {
            Check(Current(hz) == (60, 1), $"Default play at {hz} Hz");
            Check(Current(hz, true) == (30, 0), "Comfort cap must clear sync");
        }
        foreach (double hz in new[] { 0, 50, 59.899, 60.101, 75, 120, 144, double.NaN, double.PositiveInfinity })
            Check(Current(hz) == (60, 0), $"Safe cap at {hz} Hz");

        controls.Press(true, true, false, false, false, false);
        Check(controls.Guided && Current(60) == (60, 1), "T uses free-play pacing");
        controls.Pause(true);
        Check(Current(60) == (10, 0) && Current(60, true) == (10, 0), "Pause overrides both caps");
        controls.Pause(false);
        Check(Current(120) == (60, 0) && Current(60) == (60, 1), "Recheck display after resume");
        for (int i = 0; i < TrialControls.End; i++) controls.Advance(false);
        controls.Pause(false);
        Check(Current(60) == (10, 0), "End stays paused");

        Check(TrialControls.PlayPacing(mode, false, false, false, 60) == (30, 0), "Headless or Editor");
        foreach (TrialControls.Mode other in Enum.GetValues(typeof(TrialControls.Mode)))
            if (other != TrialControls.Mode.Free)
                Check(TrialControls.PlayPacing(other, true, false, false, 60) == (30, 0),
                    $"No free-play sync during capture or before a timed launch: {other}");
    }

    private static void BenchmarkModes()
    {
        const string vsync = "--skifia-hour-vsync";
        const string thermalSync = "--skifia-thermal-vsync";
        foreach (var (option, expectedMode, expectedLaps, fps) in new[]
        {
            ("--skifia-smoke", TrialControls.Mode.Smoke, 1, 30),
            ("--skifia-hour", TrialControls.Mode.Hour, 6, 60),
            (vsync, TrialControls.Mode.HourVSync, 6, 60),
            ("--skifia-thermal", TrialControls.Mode.Thermal, 9, 30),
            (thermalSync, TrialControls.Mode.ThermalVSync, 9, 60)
        })
        {
            var args = new[] { "player", "-logFile", "run.log", option };
            var selected = TrialControls.Launch(args, true);
            Check(selected == expectedMode, $"Launch {option}");
            int laps = TrialControls.Laps(selected);
            Check(laps == expectedLaps && TrialControls.FrameCap(selected) == fps, option);
            Check(TrialControls.Launch(args, false) == TrialControls.Mode.Free, "No headless route");
            Check(TrialControls.Launch(new[]{option, "--skifia-views"}, true) == TrialControls.Mode.Invalid, "No captures in replay");
            Check(TrialControls.Launch(new[]{option, "--skifia-hour"}, true) == TrialControls.Mode.Invalid, "One timed mode");
            Check(TrialControls.Launch(new[]{option, vsync}, true) == TrialControls.Mode.Invalid, $"Conflict {option} {vsync}");
            Check(TrialControls.Launch(new[]{option, thermalSync}, true) == TrialControls.Mode.Invalid, $"Conflict {option} {thermalSync}");
        }
        foreach (TrialControls.Mode mode in Enum.GetValues(typeof(TrialControls.Mode)))
        {
            bool sync = mode == TrialControls.Mode.HourVSync || mode == TrialControls.Mode.ThermalVSync;
            foreach (double hz in new[] { 59.9, 59.94, 60.0, 60.1 })
                Check(TrialControls.SyncInterval(mode, hz) == (sync ? 1 : 0), $"{mode} at {hz} Hz");
            foreach (double hz in new[] { 0.0, 50.0, 59.899, 60.101, 120.0, double.NaN, double.NegativeInfinity, double.PositiveInfinity })
                Check(TrialControls.SyncInterval(mode, hz) == (sync ? -1 : 0), $"{mode} at {hz} Hz");
        }
        Check(TrialControls.Launch(new[]{"--skifia-views"}, true) == TrialControls.Mode.Views, "Still captures");
        const string detail = "--skifia-detail-views";
        var views = TrialControls.Launch(new[]{detail}, true);
        Check(views == TrialControls.Mode.DetailViews && TrialControls.Laps(views) == 0, "Detail stills only");
        Check(TrialControls.Launch(new[]{detail}, false) == TrialControls.Mode.Free, "No background captures");
        foreach (var conflict in new[]{detail, "--skifia-views", "--skifia-hour", vsync, "--skifia-thermal", thermalSync, "--skifia-smoke"})
            Check(TrialControls.Launch(new[]{detail, conflict}, true) == TrialControls.Mode.Invalid, "Isolated detail views");
        Check(TrialControls.Launch(new[]{"--skifia-other"}, true) == TrialControls.Mode.Invalid, "Unknown option");
        Check(TrialControls.Launch(Array.Empty<string>(), true) == TrialControls.Mode.Free, "Ordinary launch");
        const string keys = "--skifia-unity-keys";
        const string walk = "--skifia-unity-movement";
        foreach (var path in new[]{keys, walk})
        {
            Check(TrialControls.Launch(new[]{path}, true) == TrialControls.Mode.Free, "Free-play input comparison");
            foreach (var conflict in new[]{keys, walk, "--skifia-views", "--skifia-hour-vsync", "--skifia-other"})
            {
                Check(TrialControls.Launch(new[]{path, conflict}, true) == TrialControls.Mode.Invalid, "No combined control");
                Check(TrialControls.Launch(new[]{conflict, path}, true) == TrialControls.Mode.Invalid, "No reversed control");
            }
        }
    }

    public static void Main()
    {
        var idle = new Movement();
        var step = Movement.PrimeWalk();
        Near(step.Length(), 3.5f / 60f, "Prepared step");
        Near(step.X + step.Y, 0f, "Prepared diagonal");
        Check(step.X > 0f && step == Movement.PrimeWalk(), "Repeatable warm-up");
        Check(idle.Stride == Vector2.Zero && idle.YawDeg == 0f, "No changes to the live walker");
        GameplayPacing();
        BenchmarkModes();
        Pace();
        StanceAndJump();
        Swim();
        ViewAndGuide();
        Controls();
        Console.WriteLine("CSHARP_MOVEMENT_OK");
    }
}
