using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace Skifia.Prototypes
{
    // App-local F1/F2 and physical WASD. Keep the Unity paths in the same
    // binary so the first movement key can be isolated from the first F1.
    internal sealed class DiagnosticKeys
    {
        [DllImport("SkifiaDiagnostics")]
        static extern void SkifiaDiagnosticsFocus(int active);
        [DllImport("SkifiaDiagnostics")]
        static extern void SkifiaDiagnosticsPoll(out double f1, out double f2);
        [DllImport("SkifiaDiagnostics")]
        static extern void SkifiaMovementEnable(int active);
        [DllImport("SkifiaDiagnostics")]
        static extern uint SkifiaMovementRead(int takePress);

        internal readonly struct Edges
        {
            internal readonly bool f1, f2, alternate;
            internal readonly double f1Age, f2Age;
            internal bool Toggle => f1 || alternate;
            internal bool Any => Toggle || f2;

            internal Edges(bool unityF1, bool unityF2, bool letter, double first, double second)
            {
                f1Age = first;
                f2Age = second;
                f1 = first >= 0 || unityF1;
                f2 = second >= 0 || unityF2;
                alternate = letter && !f1;
            }
        }

        bool native, player, focused = true, localWalk, walkEnabled;

        internal void Start(bool forceUnity, bool unityMovement)
        {
            player = true;
            focused = Application.isFocused;
            native = !forceUnity && Application.platform == RuntimePlatform.OSXPlayer;
            if (native)
            {
                try
                {
                    // Resolve both entry points before play. No synthetic keys.
                    SkifiaDiagnosticsPoll(out _, out _);
                    SkifiaMovementEnable(0);
                    SkifiaMovementRead(0);
                    Focus(focused);
                }
                catch (Exception ex) when (ex is DllNotFoundException || ex is EntryPointNotFoundException ||
                                           ex is BadImageFormatException)
                {
                    native = false;
                    Debug.LogWarning("B3 local keys unavailable. Using Unity input.");
                }
            }
            localWalk = native && !unityMovement;
            Debug.Log(native ? "UNITY_B3_KEYS request=appkit" : "UNITY_B3_KEYS request=unity");
            Debug.Log(localWalk ? "UNITY_B4_KEYS request=appkit" : "UNITY_B4_KEYS request=unity");
        }

        internal void Focus(bool active)
        {
            focused = active;
            if (!active) walkEnabled = false;
            if (native) SkifiaDiagnosticsFocus(active ? 1 : 0);
        }

        internal void AllowWalk(bool play)
        {
            bool enable = localWalk && focused && play;
            if (enable == walkEnabled) return;
            SkifiaMovementEnable(enable ? 1 : 0);
            walkEnabled = enable;
        }

        // A short tap can end between physics ticks. It still ends a guided
        // route in Update, without inventing an extra tick of displacement.
        internal bool WalkPressed() =>
            (walkEnabled && SkifiaMovementRead(1) != 0) ||
            Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.S) ||
            Input.GetKeyDown(KeyCode.A) || Input.GetKeyDown(KeyCode.D);

        internal Vector2 WalkDirection(out bool fromAppKit)
        {
            uint mask = walkEnabled ? SkifiaMovementRead(0) : 0;
            fromAppKit = mask != 0;
            // Unity remains the fallback when the local monitor passes an
            // event through or is unavailable. Never sum two copies of a key.
            if (Input.GetKey(KeyCode.W)) mask |= 1;
            if (Input.GetKey(KeyCode.S)) mask |= 2;
            if (Input.GetKey(KeyCode.A)) mask |= 4;
            if (Input.GetKey(KeyCode.D)) mask |= 8;
            return Direction(mask);
        }

        static Vector2 Direction(uint mask) => new Vector2(
            ((mask & 8) != 0 ? 1 : 0) - ((mask & 4) != 0 ? 1 : 0),
            ((mask & 1) != 0 ? 1 : 0) - ((mask & 2) != 0 ? 1 : 0));

        static bool Modified() =>
            Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift) ||
            Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt) ||
            Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl) ||
            Input.GetKey(KeyCode.LeftCommand) || Input.GetKey(KeyCode.RightCommand);

        internal Edges Read(bool interactive)
        {
            if (player && !focused) return new Edges(false, false, false, -1, -1);
            double first = -1, second = -1;
            if (native) SkifiaDiagnosticsPoll(out first, out second);
            bool f1 = Input.GetKeyDown(KeyCode.F1), f2 = Input.GetKeyDown(KeyCode.F2);
            bool letter = interactive && Input.GetKeyDown(KeyCode.I);
            // AppKit filtered modifiers at key-down. Only filter the Unity
            // edges here, since the modifier state may have changed by polling.
            if (player && (f1 || f2 || letter) && Modified()) f1 = f2 = letter = false;
            return new Edges(f1, f2, letter, first, second);
        }

        // Executed by both isolated GitHub Mac player processes. Require a
        // working bundle, even though batch mode never requests a monitor.
        internal static void CheckPlayer()
        {
            SkifiaDiagnosticsFocus(0);
            SkifiaMovementEnable(1);
            if (SkifiaMovementRead(0) != 0 || SkifiaMovementRead(1) != 0 ||
                Direction(1) != Vector2.up || Direction(2) != Vector2.down ||
                Direction(4) != Vector2.left || Direction(8) != Vector2.right ||
                Direction(15) != Vector2.zero || Direction(9) != Vector2.one)
                throw new InvalidOperationException("B4 movement routing");
            var walk = Movement.PrimeWalk();
            if (walk.X <= 0 || walk.Y >= 0 || Mathf.Abs(walk.Length() - Movement.Walk * Movement.Dt) > .00001f)
                throw new InvalidOperationException("B4 first step preparation");
            Debug.Log("UNITY_B4_MOVEMENT_OK axes=4 diagonal=1 opposed=1 inactive=1 warm=1");
            SkifiaDiagnosticsPoll(out double first, out double second);
            var idle = new Edges(false, false, false, first, second);
            var both = new Edges(true, false, true, 1, 2);
            var alternate = new Edges(false, false, true, -1, -1);
            var unity = new Edges(true, true, false, -1, -1);
            if (idle.Any || !both.f1 || !both.f2 || both.alternate || !alternate.Toggle ||
                alternate.f1 || alternate.f2 || !unity.f1 || !unity.f2)
                throw new InvalidOperationException("B3 diagnostics routing");
            InteractionFrames.CheckDiagnostics(both, alternate, unity);
            Debug.Log("UNITY_B3_DIAGNOSTICS_OK bundle=1 idle=1 merged=1 alternate=1 deferred=1");
        }
    }
}
