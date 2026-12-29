using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace Skifia.Prototypes
{
    // The local monitor can consume F1/F2 before the player's normal key
    // dispatch. Keep the legacy path available on the same binary for A/B runs.
    internal sealed class DiagnosticKeys
    {
        [DllImport("SkifiaDiagnostics")]
        static extern void SkifiaDiagnosticsFocus(int active);
        [DllImport("SkifiaDiagnostics")]
        static extern void SkifiaDiagnosticsPoll(out double f1, out double f2);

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

        bool native, player, focused = true;

        internal void Start(bool forceUnity)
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
                    Focus(focused);
                }
                catch (Exception ex) when (ex is DllNotFoundException || ex is EntryPointNotFoundException ||
                                           ex is BadImageFormatException)
                {
                    native = false;
                    Debug.LogWarning("B3 local keys unavailable. Using Unity input.");
                }
            }
            Debug.Log(native ? "UNITY_B3_KEYS request=appkit" : "UNITY_B3_KEYS request=unity");
        }

        internal void Focus(bool active)
        {
            focused = active;
            if (native) SkifiaDiagnosticsFocus(active ? 1 : 0);
        }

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
