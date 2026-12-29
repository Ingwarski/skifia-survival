using UnityEngine;
using Lighting = Skifia.Prototypes.IslandCoast.Lighting;

namespace Skifia.Prototypes
{
    public sealed class IslandTrial : MonoBehaviour
    {
        readonly TrialControls controls = new TrialControls();
        readonly IslandDisplay hud = new IslandDisplay();
        readonly DiagnosticKeys diagnostics = new DiagnosticKeys();
        InventorySession inventory;
        RouteLog trial;
        FieldRun outing;
        int pendingLaps;
        TrialControls.Mode launchMode;
        bool standalone;
        int syncChecks;
        IslandViews review;
        int Clock => outing?.State.tick ?? controls.Tick;
        IslandWorld world;
        IslandCoast coast;
        Lighting preview;
        int previewLabelUntil;
        Vector3 spawn;
        bool discardDelta;
        public Camera View => world.Walker.Camera;
        public bool Detailed => hud.Detailed;
        int Biome => world.Land.ClassAt(world.Walker.Position.x, world.Walker.Position.z);

        void Awake()
        {
            // All controls use explicit rectangles, including drag targets and the pause slider.
            useGUILayout = false;
            SetPacing(30, 0);
            Application.runInBackground = false;
            Time.fixedDeltaTime = Movement.Dt;
            Time.maximumDeltaTime = 0.1f;
            world = new IslandWorld(transform);
            spawn = world.Walker.Position;
            coast = new IslandCoast(transform, View);
            hud.Quit = () => Application.Quit();
            hud.Resume = () => Pause(false);
            standalone = !Application.isBatchMode && !Application.isEditor;
            var mode = TrialControls.Launch(System.Environment.GetCommandLineArgs(), standalone);
            launchMode = mode;
            if (mode == TrialControls.Mode.Invalid)
            {
                Application.Quit(1);
                return;
            }
            if (mode == TrialControls.Mode.Views || mode == TrialControls.Mode.DetailViews)
            {
                review = new IslandViews(world, coast, mode == TrialControls.Mode.DetailViews);
                Cursor.visible = false;
                StartCoroutine(review.Record());
                return;
            }
            if (standalone && mode == TrialControls.Mode.Free)
            {
                string file = System.IO.Path.Combine(Application.persistentDataPath, "InventoryTrial", "seed-1701.v3");
                inventory = new InventorySession(transform, world, file) { OnClose = Capture };
                if (inventory.Recovery != null) inventory.Recovery.OnRespawn = controls.ResetStance;
                hud.PrepareBuildDisplay();
                hud.PrepareInventoryDisplay(inventory.Items);
            }
            Pause(!Application.isFocused && !Application.isBatchMode);
            pendingLaps = TrialControls.Laps(mode);
        }

        // Only interactive free play creates an inventory here. Start runs
        // once, before the first approach, including on an empty beach.
        void Start()
        {
            if (inventory == null) return;
            var args = System.Environment.GetCommandLineArgs();
            diagnostics.Start(System.Array.IndexOf(args, TrialControls.UnityKeys) >= 0,
                System.Array.IndexOf(args, TrialControls.UnityMovement) >= 0);
            diagnostics.AllowWalk(!controls.Paused && CanWalk());
            Movement.PrimeWalk();
            inventory.Frames.Prime();
            inventory.Build.Site.WarmDraws(View);
            Debug.Log($"UNITY_B_WARM submitted=3 frame={Time.frameCount}");
        }

        // Desktop vSync takes priority over targetFrameRate. Always set the
        // pair so a pause or a timed measurement cannot inherit free-play sync.
        static void SetPacing(int fps, int interval)
        {
            Application.targetFrameRate = fps;
            QualitySettings.vSyncCount = interval;
        }

        void UpdatePlayPacing()
        {
            bool play = standalone && launchMode == TrialControls.Mode.Free;
            double hz = play && !controls.Paused && !hud.LimitTo30
                ? Screen.currentResolution.refreshRateRatio.value : 0;
            var pacing = TrialControls.PlayPacing(launchMode, standalone, controls.Paused, hud.LimitTo30, hz);
            if (Application.targetFrameRate == pacing.fps && QualitySettings.vSyncCount == pacing.interval) return;
            SetPacing(pacing.fps, pacing.interval);
            if (play)
                Debug.Log($"SKIFIA_PLAY fps={Application.targetFrameRate} vsync={QualitySettings.vSyncCount} tick={controls.Tick}");
        }

        void Capture()
        {
            PlayCursor.Live?.Set(true, inventory?.Frames);
            discardDelta = true;
        }

        void Measure(int rate)
        {
            if (!controls.CanMeasure || hud.Detailed || (world.Walker.Position - spawn).sqrMagnitude >= .15f * .15f)
                return;
            var logbook = new RouteLog();
            if (!logbook.Begin(rate)) return;
            ResetLighting();
            inventory?.SetActive(false);
            trial = logbook;
            SetPacing(rate, 0);
            controls.Press(true, true, false, false, false, false);
            hud.Diagnostics = true;
            trial.Sample(0, world.Walker, "run");
        }

        void StopMeasurement(string status)
        {
            trial.Sample(controls.GuideTick, world.Walker, status);
            trial = null;
            controls.Pause(true);
            SetPacing(10, 0);
            Application.Quit();
        }

        // On desktop the display sets the pace when vSync is enabled.
        // Check at tick zero and once per simulation second without logging per frame.
        bool CheckSync(int tick)
        {
            var rate = Screen.currentResolution.refreshRateRatio;
            int interval = TrialControls.SyncInterval(launchMode, rate.value);
            if (interval != 1 || QualitySettings.vSyncCount != interval)
            {
                Debug.LogError($"SKIFIA_SYNC_INVALID tick={tick} refresh={rate.numerator}/{rate.denominator} vsync={QualitySettings.vSyncCount}");
                return false;
            }
            syncChecks++;
            if (tick == 0 || tick == TrialControls.Laps(launchMode) * SharedReplay.LapTicks)
                Debug.Log($"SKIFIA_SYNC tick={tick} refresh={rate.numerator}/{rate.denominator} vsync={interval} checks={syncChecks}");
            return true;
        }

        void EndOuting(bool success)
        {
            controls.Pause(true);
            outing?.Dispose();
            SetPacing(10, 0);
            Application.Quit(success ? 0 : 1);
        }

        void StartOuting(TrialControls.Mode mode)
        {
            if (!controls.CanMeasure || !hud.Detailed || (world.Walker.Position - spawn).sqrMagnitude >= .15f * .15f) return;
            ResetLighting();
            inventory?.SetActive(false);
            int laps = TrialControls.Laps(mode);
            bool sync = TrialControls.RequiresSync(mode);
            SetPacing(TrialControls.FrameCap(mode), sync ? 1 : 0);
            if (sync && !CheckSync(0))
            {
                EndOuting(false);
                return;
            }
            Debug.Log($"SKIFIA_HIGH laps={laps} fps={Application.targetFrameRate} vsync={QualitySettings.vSyncCount} driver={SystemInfo.graphicsDeviceType}");
            hud.Diagnostics = true;
            try { outing = new FieldRun(transform, world, coast, laps, true); }
            catch (System.Exception error)
            {
                Debug.LogException(error);
                EndOuting(false);
            }
        }

        void Pause(bool value)
        {
            if (value && pendingLaps > 0)
            {
                pendingLaps = 0;
                Application.Quit(1);
                return;
            }
            if (value && outing != null)
            {
                EndOuting(outing.Ended && outing.Failed == null);
                return;
            }
            if (value && trial != null)
            {
                StopMeasurement("interrupted");
                return;
            }
            if (value)
            {
                diagnostics.AllowWalk(false);
                inventory?.Recovery?.Suspend();
                inventory?.Close(false);
            }
            controls.Pause(value);
            bool stopped = controls.Paused;
            Time.timeScale = stopped ? 0f : 1f;
            UpdatePlayPacing();
            coast.Pause(stopped);
            if (!stopped) Capture();
            else
            {
                PlayCursor.Live?.Set(false, inventory?.Frames);
                inventory?.Frames.Flush();
            }
        }

        void OnApplicationFocus(bool focused)
        {
            diagnostics.Focus(focused);
            if (review != null)
            {
                if (!focused) Application.Quit(1);
                return;
            }
            if (focused && pendingLaps > 0 && controls.Paused) Pause(false);
            if (!focused && coast != null && !Application.isBatchMode) Pause(true);
        }

        static bool Held(KeyCode key) => Input.GetKey(key);
        static bool Down(KeyCode key) => Input.GetKeyDown(key);

        // A single interaction can consume Update without opening a panel.
        // Only an actual modal state should discard the held direction.
        bool CanWalk() => inventory != null && !inventory.Items.Dead && !inventory.Open &&
            !inventory.Build.Radial && inventory.Recovery?.MapOpen != true;

        void Update()
        {
            if (review != null)
            {
                if (Down(KeyCode.Escape)) Application.Quit(1);
                else review.Draw();
                return;
            }
            controls.SetToggles(hud.ToggleCrouch, hud.ToggleSprint);
            bool free = pendingLaps == 0 && !controls.Paused && trial == null && outing == null;
            bool interactive = free && !controls.Guided && inventory != null;
            var frames = inventory?.Frames;
            var keys = diagnostics.Read(interactive);
            if (keys.Toggle) hud.Diagnostics = !hud.Diagnostics;
            if (keys.f2) hud.Ukrainian = !hud.Ukrainian;
            if (Down(KeyCode.H)) hud.Hidden = !hud.Hidden;
            bool respawn = interactive && inventory.Items.Dead &&
                (inventory.Recovery.Spawning || Down(KeyCode.Alpha1) || Down(KeyCode.Alpha2) || Down(KeyCode.Alpha3));
            frames?.PlayUpdate(interactive, hud.Diagnostics, respawn, keys);
            bool browsing = interactive && inventory.InputFrame(View, hud.Diagnostics);
            diagnostics.AllowWalk(free && CanWalk());
            frames?.EndInput();
            if (!browsing && Down(KeyCode.Escape)) Pause(!controls.Paused);
            else if (!browsing && free)
            {
                int rate = !Held(KeyCode.LeftAlt) ? 0 :
                           Down(KeyCode.Alpha3) ? 30 : Down(KeyCode.Alpha4) ? 40 :
                           Down(KeyCode.Alpha5) ? 45 : Down(KeyCode.Alpha6) ? 60 : 0;
                if (rate > 0) Measure(rate);
                else if (Down(KeyCode.Alpha7)) StartOuting(TrialControls.Mode.Smoke);
                else if (Down(KeyCode.Alpha8)) StartOuting(TrialControls.Mode.Hour);
                else if (Down(KeyCode.Alpha9)) StartOuting(TrialControls.Mode.Thermal);
                else ReadInput();
            }

            inventory?.SetActive(!controls.Guided && trial == null && outing == null);

            // Instanced draws must be submitted on every rendered frame, even in the menu.
            outing?.Sites.Draw();
            float seconds = Clock / (float)SharedReplay.TickHz;
            double groveStart = frames?.Stamp() ?? 0;
            world.Grove.UpdateFocus(world.Walker.Position, seconds, View);
            frames?.EndGrove(groveStart);
            if (!controls.Guided && trial == null && outing == null)
                inventory?.Recovery?.Draw(seconds);
            coast.UpdateView(seconds);
        }

        void ResetLighting()
        {
            preview = Lighting.Dawn;
            previewLabelUntil = 0;
            coast.Preview(preview);
        }

        void ReadInput()
        {
            var walker = world.Walker;
            bool manual = diagnostics.WalkPressed() || Down(KeyCode.Space);
            bool guide = Down(KeyCode.T);
            controls.Press(guide, (walker.Position - spawn).sqrMagnitude < .15f * .15f, manual,
                Down(KeyCode.LeftControl) || Down(KeyCode.RightControl) || Down(KeyCode.C),
                Down(KeyCode.LeftShift) || Down(KeyCode.RightShift), walker.Swimming);
            if (guide && controls.Guided) ResetLighting();
            if (Cursor.lockState != CursorLockMode.Locked)
            {
                if (Input.GetMouseButtonDown(0)) Capture();
                return;
            }
            if (!controls.Guided && Down(KeyCode.L))
            {
                preview = preview == Lighting.Moonset ? Lighting.Dawn : preview + 1;
                coast.Preview(preview);
                previewLabelUntil = controls.Tick + 3 * SharedReplay.TickHz;
            }
            var motion = new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y"));
            if (!discardDelta && motion.sqrMagnitude > 0f && !float.IsInfinity(motion.sqrMagnitude))
            {
                controls.MouseMoved();
                walker.Look(motion * hud.Sensitivity);
            }
            discardDelta = false;
        }

        void FixedUpdate()
        {
            if (review != null || controls.Paused) return;
            if (pendingLaps > 0 && controls.Tick >= 120)
            {
                pendingLaps = 0;
                if (Application.isFocused && outing == null && trial == null) StartOuting(launchMode);
                if (outing == null)
                {
                    Application.Quit(1);
                    return;
                }
            }
            if (outing != null)
            {
                outing.Step();
                if (TrialControls.RequiresSync(launchMode) &&
                    outing.State.tick % SharedReplay.TickHz == 0 && !CheckSync(outing.State.tick))
                {
                    EndOuting(false);
                    return;
                }
                coast.Listen(world.Walker, Biome);
                if (outing.Ended) Pause(true);
                return;
            }
            var recovery = trial == null && !controls.Guided ? inventory?.Recovery : null;
            bool browsing = inventory != null && (inventory.Open || inventory.Build.Radial || recovery?.MapOpen == true);
            bool ctrl = !browsing && (Held(KeyCode.LeftControl) || Held(KeyCode.RightControl));
            SharedReplay.Frame? guide = controls.Guided ? world.Replay.Sample(controls.GuideTick) : null;
            if (inventory?.Items.Dead != true)
            {
                bool local = false;
                var move = browsing ? Vector2.zero : diagnostics.WalkDirection(out local);
                var frames = inventory?.Frames;
                bool first = frames != null && !frames.WalkRecorded && !guide.HasValue && move != Vector2.zero;
                double start = first ? Time.realtimeSinceStartupAsDouble : 0;
                world.Walker.Step(move, !browsing && Held(KeyCode.Space),
                    browsing ? world.Walker.Crouched : controls.Crouch(ctrl || Held(KeyCode.C)),
                    !browsing && controls.Sprint(Held(KeyCode.LeftShift) || Held(KeyCode.RightShift)), guide, !controls.FreeLook, ctrl);
                if (first) frames.FirstWalk(start, local);
                frames?.Step(world.Walker.Speed);
            }
            recovery?.Step();
            controls.Advance(world.Walker.Swimming);
            if (trial == null && launchMode == TrialControls.Mode.Free && controls.Tick % SharedReplay.TickHz == 0)
                UpdatePlayPacing();
            if (trial != null && controls.GuideTick % SharedReplay.TickHz == 0)
            {
                if (!controls.Guided)
                {
                    StopMeasurement("complete");
                    return;
                }
                trial.Sample(controls.GuideTick, world.Walker, "run");
            }
            coast.Listen(world.Walker, Biome);
            // A restored choice deliberately skips walking and cannot report
            // ground contact. Distinguish it from the grounded startup check.
            if (controls.Tick == 30 && (world.Walker.Grounded || inventory?.Items.Dead == true))
            {
                string state = inventory?.Items.Dead == true ? "pending_respawn" : "grounded";
                Debug.Log($"UNITY_B_READY seed=1701 tiles={world.Land.TileCount} trees={world.Grove.PineCount} rocks={world.Grove.BoulderCount} driver={SystemInfo.graphicsDeviceType} state={state}");
            }
            if (Application.isBatchMode && controls.Tick == 60)
            {
                try
                {
                    InventorySession.Probe(transform, world);
                    Application.Quit(world.Walker.Grounded ? 0 : 1);
                }
                catch (System.Exception error)
                {
                    Debug.LogException(error);
                    Application.Quit(1);
                }
            }
            if (controls.Ended) Pause(true);
        }

        void OnApplicationQuit() => inventory?.Recovery?.Suspend();

        void OnDestroy()
        {
            diagnostics.Focus(false);
            inventory?.Recovery?.Dispose();
            inventory?.Workshop?.Dispose();
            inventory?.Frames.Flush();
            inventory?.Build.Dispose();
            hud.DisposeBuildDisplay();
            hud.DisposeInventory();
        }

        void OnGUI()
        {
            if (review == null)
            {
                var frames = inventory?.Frames;
                double start = frames?.Stamp() ?? 0;
                hud.Draw(world.Walker, Biome, Clock, world.Grove.ActiveCells, controls.Guided,
                    controls.AtStart && outing == null, controls.Paused, controls.Ended,
                    controls.Tick < previewLabelUntil ? preview : (Lighting?)null,
                    !controls.Guided && trial == null && outing == null ? inventory : null);
                frames?.EndGui(start);
            }
        }
    }
}
