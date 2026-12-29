using System;
using System.Globalization;
using UnityEngine;

namespace Skifia.Prototypes
{
    // F1 samples free play. Also retain respawn requests and completions so
    // the first transition can be compared with F1 disabled. An Update
    // interval and a Metal presentation interval are different measurements.
    internal sealed class InteractionFrames
    {
        struct Sample
        {
            public int frame, collections, lockWrites, visibleWrites, steps;
            public double start, interval, input, gui, cursor, save, lockTime, visibleTime, grove, travel;
            public bool opened, closed, home, aimed, low;
            public Part? kind;
            public float distance;
            public bool? door;
            public int choice;
            public string respawn;
            public double latency, workerMs;
            public DiagnosticKeys.Edges keys;
            public bool diagnosticsOn;
            public int drawFrame;
            public double previousMs, drawDelay, drawCost;
        }

        // Bound memory even if every frame is slow. Keep counting after saturation.
        readonly Sample[] samples = new Sample[128];
        Sample current;
        DateTime epoch;
        double origin, worst;
        int count, total, slow, overflow;
        int walking, walkingLate, noStep, catchUp;
        double distance, peakGrove;
        bool active;
        double previous = -1;
        int awaitingDraw = -1;
        bool walkPending, walkLocal;
        int walkFrame;
        double walkStart, beforeWalk, walkCost;
        internal bool WalkRecorded { get; private set; }

        // Capture the first manual physics step even with F1 off. Keep the
        // gap before it separate from the time spent moving the controller.
        internal void FirstWalk(double start, bool local)
        {
            walkCost = (Time.realtimeSinceStartupAsDouble - start) * 1000;
            walkFrame = Time.frameCount;
            walkStart = start - origin;
            beforeWalk = previous < 0 ? -1 : (start - previous) * 1000;
            walkLocal = local;
            walkPending = WalkRecorded = true;
        }

        internal double Stamp() => active ? Time.realtimeSinceStartupAsDouble : 0;

        // Resolve the clock and GC calls before the first key. Retain just
        // one prior Update timestamp while diagnostics are off.
        internal void Prime()
        {
            epoch = DateTime.UtcNow;
            origin = Time.realtimeSinceStartupAsDouble;
            GC.CollectionCount(0);
        }

        internal void PlayUpdate(bool interactive, bool visible, bool respawn, DiagnosticKeys.Edges keys)
        {
            double now = Time.realtimeSinceStartupAsDouble;
            Begin(interactive && (visible || keys.Any || respawn));
            if (keys.Toggle || !interactive) awaitingDraw = -1;
            if (interactive && keys.Any)
            {
                current.keys = keys;
                current.diagnosticsOn = visible;
                current.previousMs = previous < 0 ? -1 : (now - previous) * 1000;
                current.drawFrame = -1;
                if (keys.Toggle && visible && count < samples.Length) awaitingDraw = count;
            }
            previous = interactive ? now : -1;
        }

        // Only the stats repaint calls this. A key pressed on the recovery
        // screen may have been recorded many frames before the HUD is drawn.
        internal void StatsDrawn(double start)
        {
            if (awaitingDraw < 0) return;
            double end = Time.realtimeSinceStartupAsDouble;
            ref Sample key = ref (awaitingDraw == count ? ref current : ref samples[awaitingDraw]);
            key.drawFrame = Time.frameCount;
            key.drawDelay = (start - origin - key.start) * 1000;
            key.drawCost = (end - start) * 1000;
            awaitingDraw = -1;
        }

        internal void Begin(bool enabled)
        {
            if (!enabled)
            {
                // The preceding update still belongs to the measured span.
                if (active) Finish(Stamp(), GC.CollectionCount(0));
                active = false;
                return;
            }
            if (epoch == default) Prime();
            double now = Time.realtimeSinceStartupAsDouble;
            int gc = GC.CollectionCount(0);
            if (active) Finish(now, gc);
            current = new Sample { frame = Time.frameCount, start = now - origin, collections = gc };
            active = true;
        }

        void Finish(double now, int gc)
        {
            current.interval = (now - origin - current.start) * 1000;
            current.collections = gc - current.collections;
            total++;
            worst = Math.Max(worst, current.interval);
            bool late = current.interval >= 25;
            if (late) slow++;
            if (current.steps == 0) noStep++;
            if (current.steps > 1) catchUp++;
            if (current.travel > .001)
            {
                walking++;
                if (late) walkingLate++;
            }
            distance += current.travel;
            peakGrove = Math.Max(peakGrove, current.grove);
            if (!late && !current.keys.Any && current.respawn == null &&
                !current.aimed && !current.opened && !current.closed && current.save == 0 &&
                current.lockWrites == 0 && current.visibleWrites == 0) return;
            if (count < samples.Length) samples[count++] = current;
            else overflow++;
        }

        internal void EndInput()
        {
            if (active) current.input = (Stamp() - origin - current.start) * 1000;
        }

        internal void Respawn(int choice, string phase, double latency, double workerMs = 0)
        {
            if (!active) return;
            current.choice = choice;
            current.respawn = phase;
            current.latency = latency;
            current.workerMs = workerMs;
        }

        // FixedUpdate runs before the next Update. Count the actual controller
        // steps in that interval, including zero or multiple steps on a frame.
        internal void Step(float speed)
        {
            if (!active) return;
            current.steps++;
            current.travel += speed * Movement.Dt;
        }

        internal void EndGrove(double start)
        {
            if (active) current.grove = (Stamp() - start) * 1000;
        }

        internal void EndGui(double start)
        {
            if (active) current.gui += (Stamp() - start) * 1000;
        }

        internal void EndSave(double start)
        {
            if (active) current.save += (Stamp() - start) * 1000;
        }

        internal void EndLock(double start)
        {
            if (!active) return;
            current.lockTime += (Stamp() - start) * 1000;
            current.lockWrites++;
        }

        internal void EndVisibility(double start)
        {
            if (!active) return;
            current.visibleTime += (Stamp() - start) * 1000;
            current.visibleWrites++;
        }

        // Includes device reads and both setter spans. Never add them to cursor_ms.
        internal void EndCursor(double start)
        {
            if (active) current.cursor += (Stamp() - start) * 1000;
        }

        internal void Panel(bool open)
        {
            if (!active) return;
            current.opened = open;
            current.closed = !open;
        }

        internal void Aim(bool low, Part? kind, float distance, bool home, bool? door)
        {
            if (!active) return;
            current.aimed = true;
            current.low = low;
            current.kind = kind;
            current.distance = distance;
            current.home = home;
            current.door = door;
        }

        internal static void CheckDiagnostics(DiagnosticKeys.Edges both, DiagnosticKeys.Edges alternate,
            DiagnosticKeys.Edges unity)
        {
            var trace = new InteractionFrames();
            trace.PlayUpdate(true, false, false, default);
            trace.PlayUpdate(true, true, false, both);
            trace.PlayUpdate(true, true, false, default);
            if (trace.count != 1 || trace.samples[0].previousMs < 0 || trace.samples[0].drawFrame != -1)
                throw new InvalidOperationException("B3 hidden stats");
            trace.StatsDrawn(Time.realtimeSinceStartupAsDouble);
            trace.PlayUpdate(true, false, false, alternate);
            trace.PlayUpdate(true, true, false, unity);
            trace.StatsDrawn(Time.realtimeSinceStartupAsDouble);
            trace.PlayUpdate(true, false, false, alternate);
            if (trace.samples[0].drawFrame < 0 || !trace.samples[0].keys.f2 ||
                !trace.samples[trace.count - 2].keys.alternate || trace.samples[trace.count - 2].drawFrame >= 0 ||
                trace.samples[trace.count - 1].drawFrame < 0)
                throw new InvalidOperationException("B3 deferred and immediate stats");
        }

        // No string formatting, log writes or stack traces during a measured interaction.
        internal void Flush()
        {
            awaitingDraw = -1;
            previous = -1;
            if (active && current.keys.Any) Finish(Stamp(), GC.CollectionCount(0));
            active = false;
            if (walkPending)
            {
                string source = walkLocal ? "appkit" : "unity";
                string stamp = epoch.AddTicks((long)(walkStart * TimeSpan.TicksPerSecond)).ToString("O", CultureInfo.InvariantCulture);
                Debug.Log(FormattableString.Invariant($"UNITY_B4_STEP frame={walkFrame} utc={stamp} source={source} before_step_ms={beforeWalk:F2} step_ms={walkCost:F2}"));
                walkPending = false;
            }
            if (total == 0) return;
            for (int i = 0; i < count; i++)
            {
                var s = samples[i];
                if (s.aimed)
                    Debug.Log(FormattableString.Invariant($"UNITY_B_AIM frame={s.frame} crouched={s.low} piece={s.kind} distance={s.distance:F2} home={s.home} door={s.door}"));
                string utc = epoch.AddTicks((long)(s.start * TimeSpan.TicksPerSecond)).ToString("O", CultureInfo.InvariantCulture);
                if (s.keys.Any)
                {
                    string key = s.keys.f1 ? "F1" : s.keys.alternate ? "I" : "none";
                    string source = s.keys.f1Age >= 0 ? "appkit" : s.keys.Toggle ? "unity" : "none";
                    string language = s.keys.f2Age >= 0 ? "appkit" : s.keys.f2 ? "unity" : "none";
                    Debug.Log(FormattableString.Invariant($"UNITY_B3_DIAGNOSTICS frame={s.frame} utc={utc} key={key} source={source} f2={language} enabled={s.diagnosticsOn} previous_update_ms={s.previousMs:F2} f1_to_poll_ms={s.keys.f1Age:F2} f2_to_poll_ms={s.keys.f2Age:F2} draw_frame={s.drawFrame} draw_wait_ms={s.drawDelay:F2} draw_ms={s.drawCost:F2}"));
                }
                if (s.keys.f1 || s.respawn != null)
                    Debug.Log(FormattableString.Invariant($"UNITY_B3_TRANSITION frame={s.frame} utc={utc} f1={s.keys.f1} choice={s.choice} phase={s.respawn ?? "none"} request_to_result_ms={s.latency:F2} worker_ms={s.workerMs:F2}"));
                string panel = s.opened ? "open" : s.closed ? "close" : "none";
                Debug.Log(FormattableString.Invariant($"UNITY_B_FRAME frame={s.frame} utc={utc} update_ms={s.interval:F2} input_ms={s.input:F2} gui_ms={s.gui:F2} cursor_ms={s.cursor:F2} save_ms={s.save:F2} gc={s.collections} lock_ms={s.lockTime:F2} visible_ms={s.visibleTime:F2} lock_writes={s.lockWrites} visible_writes={s.visibleWrites} steps={s.steps} travel_m={s.travel:F4} grove_ms={s.grove:F2} panel={panel}"));
            }
            Debug.Log(FormattableString.Invariant($"UNITY_B_MOTION moving={walking} moving_over25={walkingLate} no_step={noStep} multiple_steps={catchUp} travel_m={distance:F2} grove_peak_ms={peakGrove:F2}"));
            Debug.Log(FormattableString.Invariant($"UNITY_B_FRAMES updates={total} over25={slow} worst_ms={worst:F2} recorded={count} dropped={overflow}"));
            count = total = slow = overflow = 0;
            walking = walkingLate = noStep = catchUp = 0;
            distance = peakGrove = 0;
            worst = 0;
        }
    }
}
