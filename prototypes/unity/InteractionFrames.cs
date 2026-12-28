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
            public bool diagnosticsChanged;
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

        internal double Stamp() => active ? Time.realtimeSinceStartupAsDouble : 0;

        internal void Begin(bool enabled, bool diagnosticsChanged = false)
        {
            if (!enabled)
            {
                // The preceding update still belongs to the measured span.
                if (active) Finish(Stamp(), GC.CollectionCount(0));
                active = false;
                return;
            }
            if (!active && total == 0)
            {
                epoch = DateTime.UtcNow;
                origin = Time.realtimeSinceStartupAsDouble;
            }
            double now = Time.realtimeSinceStartupAsDouble;
            int gc = GC.CollectionCount(0);
            if (active) Finish(now, gc);
            current = new Sample { frame = Time.frameCount, start = now - origin, collections = gc,
                diagnosticsChanged = diagnosticsChanged };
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
            if (!late && !current.diagnosticsChanged && current.respawn == null &&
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

        // No string formatting, log writes or stack traces during a measured interaction.
        internal void Flush()
        {
            active = false;
            if (total == 0) return;
            for (int i = 0; i < count; i++)
            {
                var s = samples[i];
                if (s.aimed)
                    Debug.Log(FormattableString.Invariant($"UNITY_B_AIM frame={s.frame} crouched={s.low} piece={s.kind} distance={s.distance:F2} home={s.home} door={s.door}"));
                string utc = epoch.AddSeconds(s.start).ToString("O", CultureInfo.InvariantCulture);
                if (s.diagnosticsChanged || s.respawn != null)
                    Debug.Log(FormattableString.Invariant($"UNITY_B3_TRANSITION frame={s.frame} utc={utc} f1={s.diagnosticsChanged} choice={s.choice} phase={s.respawn ?? "none"} request_to_result_ms={s.latency:F2} worker_ms={s.workerMs:F2}"));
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
