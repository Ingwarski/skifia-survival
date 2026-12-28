using UnityEngine;

namespace Skifia.Prototypes
{
    // Free play uses the actual collision surface, including the refined alpine
    // patches. Never snap a saved location to a different spot on collection.
    internal sealed class RecoveryWorld
    {
        const float Reach = 2.5f;
        readonly IslandLandscape land;
        readonly IslandWalker walker;
        readonly Collider[] overlaps = new Collider[2];
        readonly RaycastHit[] hits = new RaycastHit[12];

        internal RecoveryWorld(IslandWorld world)
        {
            land = world.Land;
            walker = world.Walker;
        }

        static RecoveryPoint Point(Vector3 p) => new RecoveryPoint(p.x, p.y, p.z);
        static Vector3 Position(RecoveryPoint p) => new Vector3(p.X, p.Y, p.Z);

        // Keep the complete construction plot free even when the walls are
        // streamed out. A future foundation must never bury a saved drop.
        bool Ground(ref Vector3 p, bool water, bool bed = false)
        {
            float w = bed ? .52f : .4f, d = bed ? 1.04f : .4f;
            if (p.x < w || p.x > SharedTerrain.ExtentM - w ||
                p.z > -d || p.z < d - SharedTerrain.ExtentM) return false;
            Vector3 delta = p - BuildSite.Centre;
            if (Mathf.Abs(delta.x) < 6.1f + w && Mathf.Abs(delta.z) < 4.6f + d) return false;

            p.y = land.HeightAt(p.x, p.z);
            float highest = p.y;
            for (int x = -1; x <= 1; x++)
            for (int z = -1; z <= 1; z++)
            {
                float y = land.HeightAt(p.x + w * x, p.z + d * z);
                if (water ? y > -.1f : y < .05f) return false;
                if (Mathf.Abs(y - p.y) > (bed ? .2f : .18f)) return false;
                highest = Mathf.Max(highest, y);
            }

            // Query the full standing volume above the high edge, or the
            // entire water column. Include the beach bundles' trigger boxes.
            float low = highest + .025f;
            float high = Mathf.Max(p.y, 0f) + Movement.Standing + .1f;
            var centre = new Vector3(p.x, (low + high) * .5f, p.z);
            var half = new Vector3(w, (high - low) * .5f, d);
            int n = Physics.OverlapBoxNonAlloc(centre, half, overlaps, Quaternion.identity,
                Physics.AllLayers, QueryTriggerInteraction.Collide);
            if (n > 1 || (n == 1 && overlaps[0] != walker.Body)) return false;

            // On a slope the high edge can sit above the actual feet. Verify
            // the rounded bottom of the walker's capsule against that gap too.
            Vector3 feet = p + Vector3.up * .05f;
            n = Physics.OverlapCapsuleNonAlloc(feet + Vector3.up * Movement.Radius,
                feet + Vector3.up * (Movement.Standing - Movement.Radius), Movement.Radius,
                overlaps, Physics.AllLayers, QueryTriggerInteraction.Collide);
            return n == 0 || (n == 1 && overlaps[0] == walker.Body);
        }

        static bool Occupied(Vector3 p, InventoryState items, bool bed)
        {
            if (items == null) return false;
            bool Near(RecoveryPoint q, bool otherBed) =>
                Mathf.Abs(p.x - q.X) < (bed ? .52f : .4f) + (otherBed ? .52f : .4f) &&
                Mathf.Abs(p.z - q.Z) < (bed ? 1.04f : .4f) + (otherBed ? 1.04f : .4f);

            if (items.Roll.HasValue && Near(items.Roll.Value, true) ||
                items.Bed.HasValue && Near(items.Bed.Value, true)) return true;
            for (int i = 0; i < items.Deaths.Count; i++)
            {
                var death = items.Deaths[i];
                if (death.PackCount > 0 && Near(death.Pack, false) ||
                    death.HeldCount > 0 && Near(death.Loose, false)) return true;
            }
            return false;
        }

        bool Clear(Vector3 a, Vector3 b)
        {
            Vector3 ray = b - a;
            int n = Physics.RaycastNonAlloc(a, ray.normalized, hits, ray.magnitude,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (n == hits.Length) return false;
            for (int i = 0; i < n; i++)
                if (hits[i].collider != walker.Body) return false;
            return true;
        }

        static Vector3 Direction(float degrees) => Quaternion.Euler(0, degrees, 0) * Vector3.forward;

        internal bool Drops(out RecoveryPoint pack, out RecoveryPoint loose, out bool water,
            InventoryState items = null)
        {
            pack = loose = default;
            Vector3 at = walker.Position;
            water = walker.Swimming || at.y < -.15f;
            // Walk outward from the death site when a wall, an earlier death
            // or the reserved plot prevents recovery directly at the feet.
            for (int ring = 0; ring <= 12; ring++)
            for (int i = 0; i < (ring == 0 ? 1 : 16); i++)
            {
                Vector3 p = at + Direction(i * 22.5f) * (.85f * ring);
                if (!Ground(ref p, water) || Occupied(p, items, false)) continue;
                if (water)
                {
                    loose = Point(p);
                    p.y = 0;
                    pack = Point(p);
                    return true;
                }
                for (int side = 0; side < 8; side++)
                {
                    Vector3 q = p + Direction(90 + side * 45) * .95f;
                    if (!Ground(ref q, false) || Occupied(q, items, false) ||
                        !Clear(p + Vector3.up * .24f, q + Vector3.up * .1f)) continue;
                    pack = Point(p);
                    loose = Point(q);
                    return true;
                }
            }
            return false;
        }

        internal bool TryRest(out RecoveryPoint point, InventoryState items = null)
        {
            point = default;
            Vector3 feet = walker.Position;
            if (walker.Swimming || feet.y <= 0 ||
                Mathf.Abs(feet.y - land.HeightAt(feet.x, feet.z)) > .25f) return false;
            for (int i = 0; i < 12; i++)
            {
                Vector3 p = feet + Direction(walker.YawDeg + i * 30f) * 1.6f;
                if (!Ground(ref p, false, true) || Occupied(p, items, true) ||
                    !Clear(walker.Camera.transform.position, p + Vector3.up * .15f) ||
                    !BesideRest(p, items, out _)) continue;
                point = Point(p);
                return true;
            }
            return false;
        }

        bool BesideRest(Vector3 anchor, InventoryState items, out Vector3 feet)
        {
            feet = default;
            for (int i = 0; i < 8; i++)
            {
                Vector3 p = anchor + Direction(90 + i * 45) * 1.6f;
                if (!Ground(ref p, false) || Occupied(p, items, false) ||
                    Mathf.Abs(p.y - anchor.y) > .45f ||
                    !Clear(anchor + Vector3.up * .5f, p + Vector3.up * .5f)) continue;
                feet = p + Vector3.up * .05f;
                return true;
            }
            return false;
        }

        // On either side of the starting supplies, above the seed-1701 tide line.
        static readonly Vector3[] Beaches =
        {
            new Vector3(765, 0, -1283), new Vector3(776, 0, -1275),
            new Vector3(787, 0, -1288), new Vector3(793, 0, -1279),
            new Vector3(799, 0, -1286), new Vector3(805, 0, -1281)
        };

        internal bool Spawn(RecoveryPoint? rest, out Vector3 feet, InventoryState items = null)
        {
            feet = default;
            if (rest.HasValue)
            {
                Vector3 anchor = Position(rest.Value);
                return Ground(ref anchor, false, true) && Mathf.Abs(anchor.y - rest.Value.Y) <= .05f &&
                    BesideRest(anchor, items, out feet);
            }

            // Repeated deaths at all six starting points must not lock out
            // beach respawn. Fall back to nearby patches of the same biome.
            int start = Random.Range(0, Beaches.Length);
            for (int ring = 0; ring <= 4; ring++)
            for (int side = 0; side < (ring == 0 ? 1 : 8); side++)
            for (int i = 0; i < Beaches.Length; i++)
            {
                Vector3 p = Beaches[(start + i) % Beaches.Length] + Direction(side * 45) * (ring * 2f);
                if (land.ClassAt(p.x, p.z) != 1 || !Ground(ref p, false) || Occupied(p, items, false)) continue;
                feet = p + Vector3.up * .05f;
                return true;
            }
            return false;
        }

        internal bool Aim(Camera view, InventoryState items, out int id, out bool loose)
        {
            id = -1;
            loose = false;
            if (items.Deaths.Count == 0) return false;
            Vector3 eye = view.transform.position, forward = view.transform.forward;
            float nearest = Reach;
            for (int i = 0; i < items.Deaths.Count; i++)
            {
                var death = items.Deaths[i];
                if (death.RemainingTicks <= 0) continue;
                for (int slot = 0; slot < 2; slot++)
                {
                    bool held = slot == 1;
                    if ((held ? death.HeldCount : death.PackCount) == 0) continue;
                    if (held && death.Water && death.Loose.Y <= -2f &&
                        (!walker.Swimming || eye.y >= 0f)) continue;
                    Vector3 centre = Position(held ? death.Loose : death.Pack)
                        + Vector3.up * (held ? .1f : .24f);
                    Vector3 delta = centre - eye;
                    float distance = delta.sqrMagnitude;
                    if (distance > Reach * Reach) continue;
                    float along = Vector3.Dot(delta, forward);
                    if (along <= 0f) continue;
                    float radius = held ? .2f : .29f;
                    float chord = radius * radius - (distance - along * along);
                    if (chord < 0f) continue;
                    float entry = along - Mathf.Sqrt(chord);
                    // An edge of the proxy can sit behind a wall even when its
                    // centre is clear. Check the crosshair path as well.
                    if (entry >= nearest || !Clear(eye, centre) ||
                        (entry > 0 && !Clear(eye, eye + forward * entry))) continue;
                    nearest = entry;
                    id = death.Id;
                    loose = held;
                }
            }
            return id >= 0;
        }

        // The jetty waypoint itself is dry. Its southern approach reaches
        // open swimming water 66 m offshore from the waypoint.
        internal bool Harbour(out Vector3 feet)
        {
            feet = new Vector3(960, -1.30f, -1330);
            Vector3 bottom = feet;
            return Ground(ref bottom, true) && bottom.y < -4f && bottom.y > -5f;
        }
    }
}
