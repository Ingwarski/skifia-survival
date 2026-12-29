using System;
using UnityEngine;

namespace Skifia.Prototypes
{
    // The press owns no clock or stock. Streaming changes its presentation only.
    internal sealed class WorkshopSession : IDisposable
    {
        readonly InventorySession owner;
        readonly IslandWalker walker;
        internal WorkshopSite Site { get; }
        internal bool Aiming { get; private set; }
        bool pressed;
        float since;
        internal bool Inspecting => pressed && Time.unscaledTime - since >= .36f;

        internal WorkshopSession(InventorySession owner, Transform parent, IslandWorld world)
        {
            this.owner = owner;
            walker = world.Walker;
            Site = new WorkshopSite(parent, world, owner.Items);
            Stream(true);
        }

        internal void Stream(bool active)
        {
            Site.Stream(active, walker.Position, owner.Items.Workshop);
            if (!Site.Loaded) ClearInput();
        }

        // A distant death can respawn the walker on the beach. Resolve the
        // destination against the press colliders before moving the player.
        internal void PrepareSpawn(RecoveryPoint? rest)
        {
            Vector3 point = rest.HasValue ? new Vector3(rest.Value.X, rest.Value.Y, rest.Value.Z) : Site.Centre;
            Site.Stream(true, point, owner.Items.Workshop);
        }

        internal void ClearInput() => pressed = Aiming = false;

        internal void BeginFrame()
        {
            if (!Aiming) pressed = false;
            Aiming = false;
        }

        // A tap must begin and finish on this press. Holding E is read-only.
        internal bool Aim(Camera view, bool down, bool held, bool up)
        {
            if (!Site.Loaded || owner.Items.Dead || !Site.Focus(view))
            {
                ClearInput();
                return false;
            }
            Aiming = true;
            if (down) { pressed = true; since = Time.unscaledTime; }
            if (up && pressed && !Inspecting) Use();
            if (up || !held) pressed = false;
            return true;
        }

        void Use()
        {
            var line = owner.Items.Workshop;
            if (line.Started && line.Fittings == 0) return;
            var next = owner.Items.Copy();
            if (!line.Started)
            {
                if (next.StartWorkshop() && owner.Publish(next))
                    owner.Recovery.Notice("Прес запущено", "Press started");
            }
            else if (!next.CollectFitting())
                owner.Recovery.Notice("Немає місця. З’єднувач у скрині.", "No room. Fitting left in the crate.");
            else if (owner.Publish(next))
                owner.Recovery.Notice("Забрано з’єднувач ×1", "Collected fitting ×1");
            Stream(true);
        }

        public void Dispose() => Site.Dispose();
    }
}
