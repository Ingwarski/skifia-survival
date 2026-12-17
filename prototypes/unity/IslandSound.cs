using UnityEngine;

namespace Skifia.Prototypes
{
    // First-person rehearsal cues. The mixer owns playback, while simulation travel
    // decides when to trigger each step. No allocations on the fixed-tick path.
    internal sealed class IslandSound
    {
        private const int Rate = 16000;
        private enum Surface { Soft, Rock, Snow, Water }
        private readonly System.Random random = new System.Random(1701);
        private readonly AudioSource surf, wind;
        private readonly AudioSource[] feet;
        private readonly AudioClip[] impacts = new AudioClip[4];
        private float surfDb = -80f, windDb = -80f, seconds, distance;
        private int next;
        private Vector3 previous;
        private bool tracking, wasSwimming, paused;

        public IslandSound(Transform root)
        {
            var mixer = new GameObject("First-person audio");
            mixer.transform.SetParent(root, false);
            AudioSource Voice(AudioClip loop = null)
            {
                var voice = mixer.AddComponent<AudioSource>();
                voice.playOnAwake = false;
                voice.spatialBlend = 0f;
                if (loop)
                {
                    voice.volume = 0f;
                    voice.clip = loop;
                    voice.loop = true;
                    voice.Play();
                }
                return voice;
            }
            surf = Voice(Air(48000, true));
            wind = Voice(Air(60000, false));
            feet = new[] { Voice(), Voice() };
            for (int i = 0; i < impacts.Length; ++i) impacts[i] = Impact((Surface)i);
        }

        public void Pause(bool value)
        {
            if (paused == value) return;
            paused = value;
            void Set(AudioSource source)
            {
                if (paused) source.Pause();
                else source.UnPause();
            }
            Set(surf);
            Set(wind);
            foreach (var voice in feet) Set(voice);
        }

        private static float Gain(float db) => Mathf.Pow(10f, db / 20f);
        private static float Smooth(float a, float b, float x) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, x));
        private float Noise() => (float)(random.NextDouble() * 2.0 - 1.0);

        public void Listen(IslandWalker walker, int biome)
        {
            if (paused) return;
            const float step = 1f / SharedReplay.TickHz;
            seconds += step;
            Vector3 p = walker.Position;
            float submerged = Smooth(-0.07f, 0.23f, -walker.Camera.transform.position.y);
            float shore = 1f - Smooth(0f, 10f, p.y);
            float swell = Mathf.Sin(seconds * 0.95f) * 3.5f + Mathf.Sin(seconds * 1.41f) * 1.6f;
            float gust = Mathf.Sin(seconds * 0.45f) * 2.8f + Mathf.Sin(seconds * 1.16f);
            float blend = 1f - Mathf.Exp(-step * 5f);
            surfDb = Mathf.Lerp(surfDb, -62f + shore * 41f + swell - submerged * 12f, blend);
            windDb = Mathf.Lerp(windDb, -28f + Smooth(10f, 95f, p.y) * 8f + gust - submerged * 28f, blend);
            surf.volume = Gain(surfDb);
            wind.volume = Gain(windDb);

            Vector3 movement = p - previous;
            previous = p;
            bool swimming = walker.Swimming, entered = swimming && !wasSwimming;
            wasSwimming = swimming;
            // Spawning, teleporting or free fall must never produce a footstep.
            if (!tracking || movement.sqrMagnitude > 4f || (!swimming && !walker.Grounded))
            {
                tracking = true;
                distance = 0f;
                return;
            }
            if (!swimming) movement.y = 0f;
            float travel = movement.magnitude;
            float speed = travel / step;
            if (speed <= 0.12f && !entered) return;
            float pace = Smooth(2f, 5.8f, speed);
            bool softStep = walker.Crouched && !swimming;
            float stride = swimming ? 1.35f : softStep ? 0.70f : Mathf.Lerp(0.88f, 1.65f, pace);
            distance += travel;
            if (!entered && distance < stride) return;
            distance = entered ? 0f : distance % stride;

            Surface surface = Surface.Soft;
            if (swimming || p.y < -0.04f) surface = Surface.Water;
            else if (biome == 4) surface = Surface.Rock;
            else if (biome == 5) surface = Surface.Snow;
            var foot = feet[next];
            next = 1 - next;
            foot.clip = impacts[(int)surface];
            float db = -12f + pace * 3f - submerged * 11f + Noise();
            foot.volume = Gain(softStep ? db - 6f : db);
            foot.pitch = (1.005f + 0.065f * Noise()) * (1f - 0.4f * submerged);
            foot.Play();
        }

        private static AudioClip Clip(string name, float[] samples)
        {
            var clip = AudioClip.Create(name, samples.Length, 1, Rate, false);
            if (!clip.SetData(samples, 0))
                throw new System.InvalidOperationException($"Failed to synthesize {name}.");
            return clip;
        }

        private AudioClip Air(int frames, bool waves)
        {
            const int crossfade = 512;
            var samples = new float[frames];
            float low = 0f, middle = 0f, high = 0f;
            for (int i = 0; i < frames + crossfade; ++i)
            {
                float noise = Noise();
                low += (noise - low) * 0.025f;
                middle += (noise - middle) * 0.12f;
                high += (noise - high) * 0.52f;
                float sample = waves
                    ? (middle - low) * 1.15f + (high - middle) * 0.48f + (noise - high) * 0.10f
                    : (middle - low) * 1.45f + (high - middle) * 0.13f;
                int index = i % frames;
                if (i >= frames) sample = Mathf.Lerp(sample, samples[index], (float)index / crossfade);
                samples[index] = Mathf.Clamp(sample, -1f, 1f);
            }
            return Clip(waves ? "Surf" : "Wind", samples);
        }

        private AudioClip Impact(Surface surface)
        {
            const float tau = 2f * Mathf.PI;
            int frames = surface == Surface.Water ? 7200 : 4096;
            var samples = new float[frames];
            float soft = 0f, rumble = 0f;
            for (int i = 0; i < frames; ++i)
            {
                float t = (float)i / Rate;
                float noise = Noise();
                soft += (noise - soft) * 0.5f;
                rumble += (noise - rumble) * 0.075f;
                float grain = soft - rumble;
                float heel = Mathf.Exp(-t * 38f);
                float sole = Mathf.Exp(-Mathf.Abs(t - 0.074f) * 29f);
                float sample = (0.46f * Mathf.Sin(tau * (105f - 170f * t) * t) + rumble) * heel;
                switch (surface)
                {
                    case Surface.Rock:
                        sample += grain * (heel + 0.54f * sole) +
                            0.2f * Mathf.Sin(tau * 915f * t) * Mathf.Exp(-t * 126f);
                        break;
                    case Surface.Snow:
                        sample += (noise - soft) * (0.4f * heel + 0.66f * sole);
                        break;
                    case Surface.Water:
                        float wash = Mathf.Exp(-Mathf.Abs(t - 0.034f) * 13f);
                        float bubble = Mathf.Sin(tau * t * (360f + t * 1760f));
                        sample = (rumble * 1.4f + grain * 0.78f) * wash + 0.14f * bubble * sole;
                        break;
                    default:
                        sample += (0.58f * grain + 0.7f * rumble) * (heel + 0.65f * sole);
                        break;
                }
                sample *= Mathf.Min(1f, i / 48f) * Mathf.Min(1f, (frames - i) / 180f);
                samples[i] = Mathf.Clamp(sample, -1f, 1f);
            }
            return Clip(surface.ToString(), samples);
        }
    }
}
