using System;
using System.Numerics;

namespace Skifia.Prototypes
{
    // One call per active physics tick. The world supplies contacts, terrain and
    // held inputs after toggle handling. The horizontal plane is east, north.
    public sealed class Movement
    {
        public const float Dt = 1f / 60f;
        public const float Radius = 0.32f, Standing = 1.80f, Low = 1.20f;
        public const float Walk = 3.5f, Run = 6.4f, Creep = 1.8f, Swim = 2.1f;
        private const float Surface = -1.30f, DegreesPerPixel = 0.10f;

        public float YawDeg { get; private set; }
        public float PitchDeg { get; private set; }
        public float Height { get; private set; } = Standing;
        public float EyeHeight => Height - 0.18f;
        public bool Crouched => Height < Standing;
        public bool Swimming { get; private set; }
        public bool Sprinting { get; private set; }
        public Vector2 Stride { get; private set; }
        public float Vertical { get; private set; }
        private bool spaceHeld;

        // Idle ticks skip the rotated, nonzero wish and normalized acceleration.
        // Exercise both on a throwaway model before any player input or save.
        internal static Vector2 PrimeWalk()
        {
            var sample = new Movement();
            sample.Aim(135f, 0f);
            for (int i = 0; i < 9; i++)
                sample.Advance(1f, 1f, true, false, Vector2.UnitY, false, false, false, false);
            return sample.Travel(5f, -5f, 10f);
        }

        public void Aim(float yaw, float pitch)
        {
            YawDeg = yaw % 360f;
            if (YawDeg < 0f) YawDeg += 360f;
            PitchDeg = Clamp(pitch, -89f, 89f);
        }

        public void Look(float right, float up) =>
            Aim(YawDeg + right * DegreesPerPixel, PitchDeg + up * DegreesPerPixel);

        private static float Clamp(float value, float min, float max) =>
            Math.Max(min, Math.Min(value, max));

        private static float Approach(float current, float target, float step)
        {
            float gap = target - current;
            return Math.Abs(gap) <= step + 0.000001f ? target : current + Math.Sign(gap) * step;
        }

        private Vector2 ManualWish(Vector2 move)
        {
            if (move == Vector2.Zero) return Vector2.Zero;
            double angle = YawDeg * (Math.PI / 180);
            float s = (float)Math.Sin(angle), c = (float)Math.Cos(angle);
            float speed = Swimming ? Swim : Crouched ? Creep : Sprinting ? Run : Walk;
            return new Vector2(c * move.X + s * move.Y, c * move.Y - s * move.X)
                * (speed / move.Length());
        }

        public void Advance(float floorY, float feetY, bool grounded, bool overhead,
            Vector2 move, bool jump, bool crouch, bool sprint, bool dive, Vector2? guidedWish = null)
        {
            bool manual = !guidedWish.HasValue;
            Swimming = Swimming ? -floorY > 1.32f : -floorY >= 1.48f && feetY < -1.05f;
            bool lower = (manual && !Swimming && crouch) || (Crouched && overhead);
            Height = Approach(Height, lower ? Low : Standing, 4f * Dt);
            Sprinting = manual && sprint && !Swimming && !Crouched && move != Vector2.Zero;

            Vector2 wish = guidedWish ?? ManualWish(move);
            float step = (Swimming ? 8f : grounded ? 24f : 6f) * Dt;
            Vector2 gap = wish - Stride;
            Stride = gap.LengthSquared() <= step * step ? wish : Stride + Vector2.Normalize(gap) * step;

            bool pressed = manual && jump;
            bool takeOff = pressed && !spaceHeld && grounded && !Crouched && !Swimming;
            spaceHeld = pressed;
            if (Swimming)
            {
                float target = Clamp((Surface - feetY) * 3.5f, -1.7f, 0.95f);
                if (manual && dive) target = -1.7f;
                else if (pressed && feetY < Surface) target = Math.Min(2.5f, (Surface - feetY) * 5f);
                Vertical = Approach(Vertical, target, 9f * Dt);
            }
            else if (takeOff) Vertical = 6.1f;
            else Vertical = grounded ? 0f : Math.Max(Vertical - 19.6f * Dt, -35f);
        }

        public void ResolveContacts(bool below, bool above)
        {
            if ((below && Vertical < 0f) || (above && Vertical > 0f)) Vertical = 0f;
        }

        // Bound the requested displacement before the controller sweeps for obstacles.
        public Vector2 Travel(float x, float z, float extent)
        {
            float far = extent - Radius;
            return new Vector2(Clamp(Stride.X * Dt, Radius - x, far - x),
                               Clamp(Stride.Y * Dt, -far - z, -Radius - z));
        }
    }
}
