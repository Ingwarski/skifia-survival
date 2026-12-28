using UnityEngine;
using Planar = System.Numerics.Vector2;

namespace Skifia.Prototypes
{
    public sealed class IslandWalker
    {
        private const float Snap = 0.28f;
        private Vector3 fraction;
        private Movement motion = new Movement();
        private readonly IslandLandscape land;
        private readonly CharacterController body;
        // At most one result can be the player's own collider.
        private readonly Collider[] headroom = new Collider[2];

        public Camera Camera { get; }
        internal CharacterController Body => body;
        public Vector3 Position => body.transform.position;
        public float YawDeg => motion.YawDeg;
        public float PitchDeg => motion.PitchDeg;
        public float Height => motion.Height;
        public bool Crouched => motion.Crouched;
        public bool Swimming => motion.Swimming;
        public bool Sprinting => motion.Sprinting;
        public bool Grounded { get; private set; }
        public float Speed { get; private set; }

        public IslandWalker(Transform root, IslandLandscape land, Vector3 spawn, float yaw, float pitch)
        {
            this.land = land;
            var player = new GameObject("Walker");
            player.transform.SetParent(root, false);
            spawn.y = land.HeightAt(spawn.x, spawn.z) + 0.05f;
            player.transform.position = spawn;
            body = player.AddComponent<CharacterController>();
            body.radius = Movement.Radius;
            body.skinWidth = Movement.Radius * 0.10f;
            body.minMoveDistance = 0f;
            body.slopeLimit = 47f;
            body.stepOffset = Snap;

            var view = new GameObject("First person");
            view.transform.SetParent(player.transform, false);
            view.tag = "MainCamera";
            Camera = view.AddComponent<Camera>();
            Camera.fieldOfView = SharedReplay.VerticalFovDeg;
            Camera.nearClipPlane = 0.05f;
            Camera.farClipPlane = SharedTerrain.ExtentM;
            view.AddComponent<AudioListener>();
            ApplyStance();
            motion.Aim(yaw, pitch);
            ApplyView();
        }

        private void ApplyView() =>
            Camera.transform.localRotation = Quaternion.Euler(-PitchDeg, YawDeg, 0f);

        public void Respawn(Vector3 feet, float yaw, float pitch)
        {
            // Discard the old controller contacts and pending jump, stride and
            // dive velocity. The caller has already checked standing clearance.
            body.enabled = false;
            body.transform.position = feet;
            fraction = Vector3.zero;
            Grounded = false;
            Speed = 0f;
            motion = new Movement();
            motion.Aim(yaw, pitch);
            ApplyStance();
            ApplyView();
            body.enabled = true;
            Physics.SyncTransforms();
        }

        public void Look(Vector2 delta)
        {
            motion.Look(delta.x, delta.y);
            ApplyView();
        }

        private void ApplyStance()
        {
            body.height = Height;
            body.center = Vector3.up * (Height * 0.5f);
            Camera.transform.localPosition = Vector3.up * motion.EyeHeight;
        }

        private bool Blocked(Vector3 feet)
        {
            // Only sweep the rising cap so the ground cannot veto standing.
            Vector3 low = feet + Vector3.up * (Movement.Low - Movement.Radius);
            Vector3 high = feet + Vector3.up * (Movement.Standing - Movement.Radius);
            int count = Physics.OverlapCapsuleNonAlloc(low, high, Movement.Radius,
                headroom, Physics.AllLayers, QueryTriggerInteraction.Ignore);
            return count > 1 || (count == 1 && headroom[0] != body);
        }

        public void Step(Vector2 move, bool jump, bool crouch, bool sprint,
            SharedReplay.Frame? guide, bool followView, bool dive = false)
        {
            Planar? wish = null;
            if (guide.HasValue)
            {
                SharedReplay.Frame frame = guide.Value;
                wish = new Planar(frame.WishVelocity.x, frame.WishVelocity.z);
                if (followView)
                {
                    motion.Aim((float)frame.YawDeg, (float)frame.PitchDeg);
                    ApplyView();
                }
            }

            Vector3 feet = Position;
            float oldHeight = Height;
            motion.Advance(land.HeightAt(feet.x, feet.z), feet.y, Grounded, Crouched && Blocked(feet),
                new Planar(move.x, move.y), jump, crouch, sprint, dive, wish);
            if (Height != oldHeight) ApplyStance();

            // CharacterController takes horizontal displacement directly and handles
            // uphill steps. Keep contact downhill without adding fall velocity.
            Planar travel = motion.Travel(feet.x, feet.z, SharedTerrain.ExtentM);
            float dy = motion.Vertical * Movement.Dt;
            if (Grounded && !Swimming && dy == 0f) dy = -Snap;
            // Carry sub-millimetre floor sweep remainders, never wall contact or route error.
            Vector3 request = new Vector3(travel.X, dy, travel.Y) + fraction;
            CollisionFlags hit = body.Move(request);
            Grounded = (hit & CollisionFlags.Below) != 0;
            motion.ResolveContacts(Grounded, (hit & CollisionFlags.Above) != 0);
            Vector3 actual = Position - feet;
            fraction = Vector3.zero;
            if (guide.HasValue && (hit & CollisionFlags.Sides) == 0)
            {
                Vector3 remaining = request - actual;
                if (Mathf.Abs(remaining.x) < .00095f) fraction.x = remaining.x;
                if (Mathf.Abs(remaining.z) < .00095f) fraction.z = remaining.z;
            }
            Speed = new Vector2(actual.x, actual.z).magnitude / Movement.Dt;
        }
    }
}
