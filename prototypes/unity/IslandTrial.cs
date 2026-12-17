using UnityEngine;

namespace Skifia.Prototypes
{
    public sealed class IslandTrial : MonoBehaviour
    {
        readonly TrialControls controls = new TrialControls();
        readonly IslandDisplay hud = new IslandDisplay();
        IslandWorld world;
        IslandCoast coast;
        Vector3 spawn;
        bool discardDelta;
        public Camera View => world.Walker.Camera;
        public bool Detailed => hud.Detailed;
        int Biome => world.Land.ClassAt(world.Walker.Position.x, world.Walker.Position.z);

        void Awake()
        {
            QualitySettings.vSyncCount = 0; // Desktop vSync otherwise overrides targetFrameRate.
            Application.runInBackground = false;
            Application.targetFrameRate = 30;
            Time.fixedDeltaTime = Movement.Dt;
            Time.maximumDeltaTime = 0.1f;
            world = new IslandWorld(transform);
            spawn = world.Walker.Position;
            coast = new IslandCoast(transform, View);
            hud.Quit = () => Application.Quit();
            hud.Resume = () => Pause(false);
            Pause(!Application.isFocused && !Application.isBatchMode);
        }

        void Capture()
        {
            if (Application.isBatchMode) return;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            discardDelta = true;
        }

        void Pause(bool value)
        {
            controls.Pause(value);
            bool stopped = controls.Paused;
            Time.timeScale = stopped ? 0f : 1f;
            Application.targetFrameRate = stopped ? 10 : 30;
            coast.Pause(stopped);
            if (!stopped) Capture();
            else
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
        }

        void OnApplicationFocus(bool focused)
        {
            if (!focused && coast != null && !Application.isBatchMode) Pause(true);
        }

        static bool Held(KeyCode key) => Input.GetKey(key);
        static bool Down(KeyCode key) => Input.GetKeyDown(key);
        static int Axis(KeyCode positive, KeyCode negative) =>
            (Held(positive) ? 1 : 0) - (Held(negative) ? 1 : 0);

        void Update()
        {
            controls.SetToggles(hud.ToggleCrouch, hud.ToggleSprint);
            if (Down(KeyCode.F1)) hud.Diagnostics = !hud.Diagnostics;
            if (Down(KeyCode.F2)) hud.Ukrainian = !hud.Ukrainian;
            if (Down(KeyCode.H)) hud.Hidden = !hud.Hidden;
            if (Down(KeyCode.Escape)) Pause(!controls.Paused);
            if (!controls.Paused) ReadInput();

            // Instanced draws must be submitted on every rendered frame, even in the menu.
            float seconds = controls.Tick / (float)SharedReplay.TickHz;
            world.Grove.UpdateFocus(world.Walker.Position, seconds);
            coast.UpdateView(seconds);
        }

        void ReadInput()
        {
            var walker = world.Walker;
            bool manual = Down(KeyCode.W) || Down(KeyCode.S) || Down(KeyCode.A) ||
                          Down(KeyCode.D) || Down(KeyCode.Space);
            controls.Press(Down(KeyCode.T), (walker.Position - spawn).sqrMagnitude < .15f * .15f, manual,
                Down(KeyCode.LeftControl) || Down(KeyCode.RightControl) || Down(KeyCode.C),
                Down(KeyCode.LeftShift) || Down(KeyCode.RightShift), walker.Swimming);
            if (Cursor.lockState != CursorLockMode.Locked)
            {
                if (Input.GetMouseButtonDown(0)) Capture();
                return;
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
            if (controls.Paused) return;
            bool ctrl = Held(KeyCode.LeftControl) || Held(KeyCode.RightControl);
            var move = new Vector2(Axis(KeyCode.D, KeyCode.A), Axis(KeyCode.W, KeyCode.S));
            SharedReplay.Frame? guide = controls.Guided ? world.Replay.Sample(controls.GuideTick) : null;
            world.Walker.Step(move, Held(KeyCode.Space), controls.Crouch(ctrl || Held(KeyCode.C)),
                controls.Sprint(Held(KeyCode.LeftShift) || Held(KeyCode.RightShift)), guide, !controls.FreeLook, ctrl);
            controls.Advance(world.Walker.Swimming);
            coast.Listen(world.Walker, Biome);
            if (controls.Tick == 30 && world.Walker.Grounded)
                Debug.Log($"UNITY_A_READY seed=1701 tiles={world.Land.TileCount} trees={world.Grove.PineCount} rocks={world.Grove.BoulderCount} driver={SystemInfo.graphicsDeviceType}");
            if (Application.isBatchMode && controls.Tick == 60)
                Application.Quit(world.Walker.Grounded ? 0 : 1);
            if (controls.Ended) Pause(true);
        }

        void OnGUI() => hud.Draw(world.Walker, Biome, controls.Tick, world.Grove.ActiveCells,
            controls.Guided, controls.AtStart, controls.Paused, controls.Ended);
    }
}
