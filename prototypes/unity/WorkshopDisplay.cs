using UnityEngine;

namespace Skifia.Prototypes
{
    public sealed partial class IslandDisplay
    {
        // Counts and remaining seconds use a bounded set of strings. Only the
        // progress bar changes on every active tick.
        const int BatchSeconds = WorkshopState.BatchTicks / SharedReplay.TickHz;
        static readonly string[] Charges = Labels(WorkshopState.InitialEnergy, " / " + WorkshopState.InitialEnergy);
        static readonly string[] Blanks = Labels(WorkshopState.InitialBlanks, " / " + WorkshopState.InitialBlanks);
        static readonly string[] Fittings = Labels(WorkshopState.Capacity, " / " + WorkshopState.Capacity);
        static readonly string[] SecondsUk = Labels(BatchSeconds, " с"), SecondsEn = Labels(BatchSeconds, " s");

        // Visit each readout on a separate, disposable ledger. The live press
        // may still be idle or the saved game may be on the respawn screen.
        void PrepareWorkshop()
        {
            var sample = new WorkshopState();
            WorkshopHud(sample, false);
            sample.Start();
            sample.Advance(WorkshopState.BatchTicks / 2);
            WorkshopHud(sample, true);
            sample.Advance(WorkshopState.BatchTicks * 2);
            WorkshopHud(sample, false);
            sample.TakeOne();
            sample.Advance(WorkshopState.BatchTicks);
            WorkshopHud(sample, false);
            preparingText("0123456789", Mathf.RoundToInt(15 * scale), true);
        }

        // Replaces the right-hand construction and recovery hints only. Save
        // errors, actions and expiry messages keep their own central prompt.
        void WorkshopHud(WorkshopState line, bool inspecting)
        {
            float x = Mathf.Max(width - 304, width * .5f + 110);
            const float y = 22;
            bool actionable = !line.Started || line.Fittings > 0;
            Color accent = line.Running || !line.Started ? Mint : Amber;
            Fill(Area(x, y, 276, inspecting || actionable ? 198 : 158), Cell);
            Fill(Area(x, y, 276, 3), accent);
            x += 14;
            if (preparingText == null)
                GUI.DrawTexture(Area(x, y + 10, 42, 42), art.Icon(ItemId.Fitting));
            // The idle sample covers these labels once per language during warmup.
            if (preparingText == null || !line.Started)
            {
                Write(Area(x + 52, y + 9, 196, 23), Text("Прес", "Workshop press"), 17, Paper, TextAnchor.MiddleLeft, true);
                Write(Area(x + 52, y + 32, 196, 20), Text("2 заготовки · 4 енергії · 60 с",
                    "2 blanks · 4 energy · 60 s"), 13, Quiet);
                Fill(Area(x, y + 59, 248, 1), Steel);
                StockColumn(x, Text("Енергія", "Energy"), Charges[line.Energy], line.Energy == 0);
                StockColumn(x + 84, Text("Заготовки", "Blanks"), Blanks[line.Blanks], line.Blanks == 0);
                StockColumn(x + 168, Text("Скриня", "Crate"), Fittings[line.Fittings], line.Fittings == WorkshopState.Capacity);
            }
            Fill(Area(x, y + 112, 248, 3), Steel);
            if (line.Running)
            {
                int seconds = BatchSeconds - line.ProgressTicks / SharedReplay.TickHz;
                Fill(Area(x, y + 112, 248f * line.ProgressTicks / WorkshopState.BatchTicks, 3), Mint);
                Write(Area(x + 191, y + 120, 57, 29), (Ukrainian ? SecondsUk : SecondsEn)[seconds],
                    15, Paper, TextAnchor.MiddleRight, true);
            }
            string status = !line.Started ? NameOf(ItemId.Fitting)
                : line.Running ? Text("Виготовляє з’єднувач", "Making a fitting")
                : line.Energy == 0 ? Text("Немає енергії", "No power")
                : Text("Скриня заповнена", "Crate full");
            Write(Area(x, y + 120, 190, 29), status, 15, accent, TextAnchor.MiddleLeft, true);
            if (inspecting)
                Write(Area(x, y + 153, 248, 32), Text("Огляд · Відпустіть E", "Inspecting · Release E"),
                    15, Quiet, TextAnchor.MiddleCenter);
            else if (actionable)
            {
                Fill(Area(x, y + 153, 248, 32), Ink);
                Fill(Area(x, y + 153, 32, 32), Amber);
                Write(Area(x, y + 153, 32, 32), "E", 15, Ink, TextAnchor.MiddleCenter, true);
                Write(Area(x + 44, y + 153, 204, 32), line.Started ? Text("Забрати 1 з’єднувач", "Take 1 fitting")
                    : Text("Запустити прес", "Start press"), 15, Paper, TextAnchor.MiddleLeft, true);
            }

            void StockColumn(float left, string title, string count, bool warning)
            {
                Write(Area(left, y + 63, 80, 22), title, 13, Quiet, TextAnchor.MiddleCenter);
                Write(Area(left, y + 82, 80, 24), count, 15, warning ? Amber : Paper, TextAnchor.MiddleCenter, true);
            }
        }
    }
}
