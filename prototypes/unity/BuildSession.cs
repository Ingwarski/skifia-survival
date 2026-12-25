using UnityEngine;

namespace Skifia.Prototypes
{
    // Free play owns one inventory and one construction plan. The interface
    // never edits live solids or spends a stack before a successful save.
    public sealed class BuildSession : System.IDisposable
    {
        readonly InventorySession bag;
        readonly IslandWalker walker;
        readonly BuildSite site;
        InventoryState Items => bag.Items;
        public bool Enabled { get; private set; }
        public bool Hammer { get; private set; }
        public bool Radial { get; private set; }
        public int Hover { get; private set; } = -1;
        public int Turn { get; private set; }
        public Part Choice { get; private set; }
        public Piece? Target { get; private set; }
        public int Support { get; private set; }
        public bool Near => site.Loaded;
        public float Distance { get; private set; }
        public int Bearing { get; private set; }
        public bool OnDoor => !Enabled && Target?.Kind == Part.Door;
        public bool OnChest => !Enabled && Target?.Kind == Part.Chest;
        public bool Pulse => Time.unscaledTime < successUntil;
        public BuildError Error => Time.unscaledTime < errorUntil ? lastError : previewError;
        float successUntil, errorUntil;
        BuildError lastError, previewError;
        Piece cached;
        InventoryState cachedItems;
        BuildError cachedRule;
        int cachedSupport;
        internal BuildSite Site => site;
        internal IslandWalker Walker => walker;

        internal BuildSession(InventorySession inventory, Transform root, IslandWorld world)
        {
            bag = inventory;
            walker = world.Walker;
            site = new BuildSite(root, world.Land, walker.Body);
            site.Prepare();
            Stream(true);
        }

        internal void Stream(bool active)
        {
            Vector3 delta = BuildSite.Centre - walker.Position;
            delta.y = 0f;
            Distance = delta.magnitude;
            Bearing = (Mathf.RoundToInt(Mathf.Atan2(delta.x, delta.z) * Mathf.Rad2Deg) + 360) % 360;
            if (!active) Cancel();
            site.Stream(active, Distance, Items.Plan);
        }

        internal void Cancel()
        {
            Enabled = Hammer = Radial = false;
            Target = null;
            errorUntil = successUntil = 0f;
            site.Hide();
        }

        static bool Press(KeyCode code) => Input.GetKeyDown(code);
        internal static int Sector(Vector2 offset, float scale)
        {
            if (offset.sqrMagnitude < 2500f * scale * scale) return -1;
            float angle = Mathf.Atan2(offset.x, offset.y) * Mathf.Rad2Deg;
            return Mathf.FloorToInt((angle + 378f) / 36f) % 10;
        }

        bool Picker()
        {
            var centre = new Vector2(Screen.width, Screen.height) * .5f;
            Hover = Sector((Vector2)Input.mousePosition - centre, IslandDisplay.BaseScale);
            bool choose = Input.GetMouseButtonDown(0) && Hover >= 0;
            if (choose || Input.GetMouseButtonDown(1) || Press(KeyCode.Escape) || Press(KeyCode.B))
            {
                if (choose)
                {
                    Choice = (Part)Hover;
                    Hammer = false;
                }
                Radial = false;
                errorUntil = 0f;
                bag.OnClose?.Invoke();
            }
            return true;
        }

        // Evaluate the graph only when the snapped target or snapshot changes.
        // Range, occlusion and player clearance are checked every frame.
        internal BuildError Assess(Piece p)
        {
            if (!BuildPlan.InBounds(p.X, p.Z)) return BuildError.Outside;
            if (cachedItems != Items || cached.X != p.X || cached.Z != p.Z ||
                cached.Turn != p.Turn || cached.Kind != p.Kind)
            {
                var plan = Items.Plan.Copy();
                cachedRule = plan.Place(p);
                cachedSupport = cachedRule == BuildError.None ? plan.Stability(plan.Pieces.Count - 1) : 0;
                if (cachedRule == BuildError.None && (p.Kind == Part.Foundation || p.Kind == Part.Pillar)
                        && !site.Seated(p.X, p.Z)) cachedRule = BuildError.Obstructed;
                if (cachedRule == BuildError.None && Items.Stock(Grade.Twig) < InventoryState.Cost(p.Kind, Grade.Twig))
                    cachedRule = BuildError.Shortage;
                cachedItems = Items;
                cached = p;
            }
            Support = cachedSupport;
            if (cachedRule != BuildError.None) return cachedRule;
            return BuildSite.BlocksPlayer(p, walker.Position, walker.Height) ? BuildError.Obstructed : BuildError.None;
        }

        BuildError Commit(InventoryState next, int index, BuildError result)
        {
            if (result == BuildError.None)
            {
                if (!bag.Publish(next)) result = BuildError.SaveFailed;
                else
                {
                    site.Changed(next.Plan, index);
                    site.HideGhost();
                    successUntil = Time.unscaledTime + 1.3f;
                    errorUntil = 0f;
                    return BuildError.None;
                }
            }
            lastError = result;
            errorUntil = Time.unscaledTime + 1.3f;
            return result;
        }

        internal BuildError Place(Piece p)
        {
            var error = Assess(p);
            if (error != BuildError.None) return error;
            var next = Items.Copy();
            return Commit(next, Items.Plan.Pieces.Count, next.Place(p));
        }

        internal BuildError Change(int index, bool remove)
        {
            var next = Items.Copy();
            return Commit(next, index, remove ? next.Remove(index) : next.Upgrade(index));
        }

        internal BuildError Door(int index)
        {
            var p = Items.Plan.Pieces[index];
            if (p.Open && BuildSite.BlocksPlayer(p, walker.Position, walker.Height))
                return Commit(null, index, BuildError.Obstructed);
            var next = Items.Copy();
            return Commit(next, index, next.Toggle(index));
        }

        internal void ClearAim()
        {
            Target = null;
            Support = 0;
            previewError = BuildError.TooFar;
            site.HideGhost();
        }

        internal bool InputFrame(Camera view, bool diagnose)
        {
            if (Radial) return Picker();
            if (Press(KeyCode.B) || Press(KeyCode.V))
            {
                if (Press(KeyCode.B) && Enabled) { Cancel(); return true; }
                Hammer = Press(KeyCode.V) && !Hammer;
                Enabled = true;
                errorUntil = 0f;
            }
            if (Enabled && Press(KeyCode.Escape)) { Cancel(); return true; }
            if (Enabled && Input.GetMouseButtonDown(1))
            {
                Radial = true;
                Hover = -1;
                site.HideGhost();
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                return true;
            }
            if (Enabled && !Hammer && Press(KeyCode.R)) { Turn = (Turn + 1) % 4; errorUntil = 0f; }
            var eye = view.transform;
            return Aim(new Ray(eye.position, eye.forward), Press(KeyCode.E), diagnose);
        }

        int aimLogs;
        int firstPreviewFrame = -1;
        double previewStart;
        internal bool Aim(Ray ray, bool useDown, bool diagnose = false)
        {
            // Sample only the first visible preview. Delay the log so file
            // output cannot contaminate its initial draw or the next presents.
            if (firstPreviewFrame >= 0 && Time.frameCount >= firstPreviewFrame + 6)
            {
                double ms = (Time.realtimeSinceStartupAsDouble - previewStart) * 1000;
                Debug.Log($"UNITY_B_PREVIEW first={firstPreviewFrame} frames={Time.frameCount - firstPreviewFrame} elapsed_ms={ms:F2}");
                firstPreviewFrame = -2;
            }
            Target = null;
            Support = 0;
            previewError = BuildError.TooFar;
            if (!Near) return false;

            int aimIndex = site.Pick(ray, out var hit);
            if (aimIndex >= 0 && (Enabled || hit.distance <= 3.25f))
                Target = Items.Plan.Pieces[aimIndex];
            if (!Enabled)
            {
                previewError = BuildError.None;
                if (!useDown) return false;
                var aimed = Target;
                if (OnChest) bag.OpenHome();
                else if (OnDoor && Door(aimIndex) == BuildError.None) Target = Items.Plan.Pieces[aimIndex];
                if (diagnose && aimLogs++ < 24)
                    Debug.Log($"UNITY_B_AIM frame={Time.frameCount} crouched={walker.Crouched} " +
                        $"piece={aimed?.Kind} distance={hit.distance:F2} home={bag.Open} door={Target?.Open}");
                return bag.Open;
            }

            site.ShowGrid();
            if (Hammer)
            {
                site.HideGhost();
                if (!Target.HasValue) { previewError = BuildError.WrongTarget; return false; }
                var target = Target.Value;
                Support = Items.Plan.Stability(aimIndex);
                previewError = target.Tier == Grade.HQM ? BuildError.MaxGrade :
                    Items.Stock(target.Tier + 1) < InventoryState.Cost(target.Kind, target.Tier + 1)
                    ? BuildError.Shortage : BuildError.None;
                if (Press(KeyCode.X)) Change(aimIndex, true);
                else if (Input.GetMouseButtonDown(0)) Change(aimIndex, false);
                return false;
            }

            if (!hit.collider) { site.HideGhost(); return false; }
            // A hit on a wall belongs to the bay that paid for it, including
            // its outer face. Empty ground snaps directly to the three-metre grid.
            Piece p = Target.HasValue
                ? new Piece(Choice, Target.Value.X, Target.Value.Z, Turn)
                : site.Snap(Choice, Turn, hit.point);
            if (!BuildPlan.InBounds(p.X, p.Z))
            {
                previewError = BuildError.Outside;
                site.HideGhost();
                return false;
            }
            if (firstPreviewFrame == -1)
            {
                firstPreviewFrame = diagnose ? Time.frameCount : -2;
                previewStart = Time.realtimeSinceStartupAsDouble;
            }
            previewError = Assess(p);
            site.Preview(p, previewError == BuildError.None);
            if (Input.GetMouseButtonDown(0)) Place(p);
            return false;
        }

        public void Dispose() => site.Dispose();
    }
}
