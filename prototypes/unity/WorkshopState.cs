using System;
using System.IO;

namespace Skifia.Prototypes
{
    // One sealed test supply and one producer. Only the player can remove
    // output, so a running batch always has a reserved space in its crate.
    public sealed class WorkshopState
    {
        public const int BatchTicks = 60 * 60, Capacity = 2;
        internal const int InitialEnergy = 12, InitialBlanks = 10, Draw = 4, Cost = 2;

        // Keep a single ledger. A batch pays both costs when its output lands.
        int completed;
        public bool Started { get; private set; }
        public int ProgressTicks { get; private set; }
        public int Collected { get; private set; }
        public int Energy => InitialEnergy - Draw * completed;
        public int Blanks => InitialBlanks - Cost * completed;
        public int Fittings => completed - Collected;
        public bool Running => Started && Fittings < Capacity && Energy >= Draw && Blanks >= Cost;

        internal WorkshopState Copy() => (WorkshopState)MemberwiseClone();

        internal bool Start()
        {
            if (Started) return false;
            Started = true;
            return true;
        }

        internal void TakeOne() => Collected++;

        internal bool Advance(int ticks)
        {
            // Bound work by possible outputs, even after a long absence. Discard
            // blocked time so emptying a full crate cannot create an instant batch.
            int before = completed;
            while (ticks > 0 && Running)
            {
                int step = Math.Min(ticks, BatchTicks - ProgressTicks);
                ticks -= step;
                ProgressTicks += step;
                if (ProgressTicks < BatchTicks) break;
                ProgressTicks = 0;
                completed++;
            }
            return completed != before;
        }

        internal void Validate()
        {
            if (Energy < 0 || Blanks < 0 || Fittings < 0 || Fittings > Capacity ||
                ProgressTicks >= BatchTicks || (!Running && ProgressTicks != 0) ||
                (!Started && completed != 0))
                throw new InvalidDataException("Invalid workshop balance or progress");
        }

        // Schema 4 itself marks the workshop as started. No redundant balances
        // to reconcile on load, and no wall clock to advance while offline.
        internal const int Bytes = 4;

        internal void Write(BinaryWriter writer)
        {
            writer.Write((byte)completed);
            writer.Write((byte)Collected);
            writer.Write((ushort)ProgressTicks);
        }

        internal static WorkshopState Read(BinaryReader reader) => new WorkshopState
        {
            Started = true,
            completed = reader.ReadByte(),
            Collected = reader.ReadByte(),
            ProgressTicks = reader.ReadUInt16()
        };
    }

    public sealed partial class InventoryState
    {
        public WorkshopState Workshop { get; private set; }

        public bool StartWorkshop() => !Dead && Workshop.Start();

        public bool CollectFitting()
        {
            if (Dead || Workshop.Fittings == 0 || Stow(slots, ItemId.Fitting, 1) != 0) return false;
            Workshop.TakeOne();
            return true;
        }

        public bool AdvanceWorkshop(int ticks) => Workshop.Advance(ticks);
    }
}
