using UnityEngine;

namespace Skifia.Prototypes
{
    public sealed partial class IslandDisplay
    {
        const int VisibleSites = 4;
        const float ChartSize = 560;
        Texture2D islandChart;
        int firstSite, chartCount;
        DeathRecord newestPin;

        internal static string ExpiryLabel(DeathRecord d, bool uk)
        {
            string where = uk ? "Суходіл" : "Land";
            if (d.Water)
            {
                if (d.PackCount == 0) where = uk ? "Дно" : "Seabed";
                else if (d.HeldCount == 0) where = uk ? "Поверхня води" : "Surface";
                else where = uk ? "Вода" : "Water";
            }
            string lost = d.PackCount > 0 ? (uk ? "Рюкзак" : "Pack") + " ×" + d.PackCount : "";
            if (d.HeldCount > 0)
            {
                if (d.PackCount > 0) lost += " + ";
                lost += Names[uk ? 0 : 1][(int)d.Held] + " ×" + d.HeldCount;
            }
            return (uk ? "Час минув" : "Time’s up") + $" · #{d.Id} · {where} · {lost}";
        }

        void AirMeter(RecoverySession recovery, float x, float y)
        {
            Color colour = recovery.Air <= .25f ? Amber : Mint;
            Fill(Area(x, y, 208, 30), Ink);
            Write(Area(x + 10, y, 76, 30), Text("Повітря", "Air"), 15, colour, TextAnchor.MiddleLeft, true);
            Fill(Area(x + 86, y + 12, 112, 6), Steel);
            Fill(Area(x + 86, y + 12, 112 * Mathf.Clamp01(recovery.Air), 6), colour);
        }

        void RecoveryHud(RecoverySession recovery, bool building)
        {
            if (recovery.Underwater) AirMeter(recovery, width * .5f - 104, 96);
            if (building || recovery.Aiming) return;
            float x = Mathf.Max(width - 304, width * .5f + 110);
            Fill(Area(x, 60, 276, 100), Shade);
            Write(Area(x + 12, 63, 252, 23), Text("G    Мапа повернення речей", "G    Recovery map"), 15, Mint);
            Write(Area(x + 12, 86, 252, 23), Text("J    Спальник     Shift+J    Ліжко",
                "J    Sleeping bag     Shift+J    Bed"), 15, Paper);
            Write(Area(x + 12, 109, 252, 23), Text("Ставте на сухій вільній ділянці", "Place on clear, dry ground"), 14, Quiet);
            Write(Area(x + 12, 132, 252, 23), Text("K    Тестова смерть    ·    1,5 с",
                "K    Test death    ·    Hold 1.5 s"), 15, Quiet);
        }

        // One prompt owns the crosshair, even where the chest and a drop overlap.
        bool RecoveryPrompt(InventorySession session)
        {
            var recovery = session.Recovery;
            if (!recovery.SavePending && session.Notice == InventorySession.Result.SaveFailed) return false;
            string text = recovery.Message(Ukrainian);
            bool holding = !recovery.SavePending && recovery.DeathHold > 0;
            if (holding) text = Text("Відпустіть K, щоб скасувати тестову смерть", "Release K to cancel test death");
            else if (string.IsNullOrEmpty(text) && recovery.Aiming)
            {
                var deaths = session.Items.Deaths;
                for (int i = 0; i < deaths.Count; i++)
                {
                    var site = deaths[i];
                    if (site.Id != recovery.TargetId) continue;
                    aimLabel.Update(site, Ukrainian);
                    text = recovery.Loose ? aimLabel.TakeLoose : aimLabel.TakePack;
                    break;
                }
            }
            if (string.IsNullOrEmpty(text)) return false;
            float x = width * .5f - 320, y = height * .5f + 32;
            Fill(Area(x, y, 640, 38), Cell);
            Write(Area(x, y, 640, 38), text, 16, holding ? Amber : Paper, TextAnchor.MiddleCenter, true);
            if (holding) Fill(Area(x, y + 35, 640 * recovery.DeathHold, 3), Amber);
            return true;
        }

        void RecoveryPanel(InventorySession session, RecoverySession recovery, IslandWalker player)
        {
            Fill(Area(0, 0, width, height), Shade);
            string notice = recovery.Message(Ukrainian);
            var items = session.Items;
            if (!items.Dead)
            {
                DrawRecoveryMap(items, recovery, player, notice);
                return;
            }

            float x = (width - 620) / 2, y = (height - 410) / 2;
            Fill(Area(x, y, 620, 410), Ink);
            Fill(Area(x, y, 620, 3), Amber);
            Write(Area(x + 28, y + 18, 556, 46), Text("Де відродитися?", "Where will you respawn?"),
                30, Paper, TextAnchor.MiddleLeft, true);
            Write(Area(x + 28, y + 66, 556, 28),
                Text("Ви отримаєте кам’яну сокиру й смолоскип.", "You’ll start with a stone hatchet and a torch."), 17, Quiet);
            Choice(0, Text("Випадковий пляж", "Random beach"), true);
            Choice(1, Text("Спальник", "Sleeping bag"), items.Roll.HasValue);
            Choice(2, Text("Ліжко", "Bed"), items.Bed.HasValue);
            Write(Area(x + 28, y + 306, 564, 40), string.IsNullOrEmpty(notice)
                ? Text("Після відродження натисніть G, щоб знайти речі.", "After respawning, press G to locate your belongings.")
                : notice, 16, Amber);
            Write(Area(x + 28, y + 357, 156, 28), Text("Esc    Пауза", "Esc    Pause"), 15, Quiet);
            if (items.Deaths.Count > 0)
            {
                aimLabel.Update(items.Deaths[items.Deaths.Count - 1], Ukrainian);
                Write(Area(x + 188, y + 357, 326, 28), Text("Час на повернення речей", "Recovery time left"),
                    15, Quiet, TextAnchor.MiddleRight);
                Write(Area(x + 518, y + 357, 74, 28), aimLabel.Timer, 17, Mint, TextAnchor.MiddleRight, true);
            }

            void Choice(int index, string name, bool available)
            {
                float top = y + 111 + index * 64;
                Fill(Area(x + 28, top, 564, 54), Cell);
                Fill(Area(x + 39, top + 10, 34, 34), available ? Mint : Steel);
                Write(Area(x + 39, top + 10, 34, 34), Keys[index], 18, available ? Ink : Quiet, TextAnchor.MiddleCenter, true);
                Write(Area(x + 93, top, 275, 54), name, 18, available ? Paper : Quiet, TextAnchor.MiddleLeft, true);
                if (!available) Write(Area(x + 378, top, 196, 54), Text("Не встановлено", "Not placed"), 15, Quiet, TextAnchor.MiddleRight);
            }
        }

        void ScrollRecoveryMap()
        {
            var e = Event.current;
            if (e.type != EventType.KeyDown) return;
            if (e.keyCode == KeyCode.DownArrow) firstSite++;
            else if (e.keyCode == KeyCode.UpArrow) firstSite--;
            else return;
            e.Use();
        }

        // Cache only the visible records and the current target. The countdown
        // rounds up so a collectable site never reads 00:00 in its last second.
        sealed class SiteLabel
        {
            (bool uk, int id, int pack, ItemId held, int count, bool water) last;
            int second = -1;
            public string Title, Timer, Pack, Loose, TakePack, TakeLoose;

            public void Update(DeathRecord d, bool uk)
            {
                var key = (uk, d.Id, d.PackCount, d.Held, d.HeldCount, d.Water);
                if (Title == null || last != key)
                {
                    last = key;
                    Title = "#" + d.Id;
                    string take = uk ? "E   Забрати    " : "E   Take    ";
                    Pack = (uk ? "Рюкзак із речами" : "Recovery pack") + "  ×" + d.PackCount;
                    Loose = Names[uk ? 0 : 1][(int)d.Held] + "  ×" + d.HeldCount;
                    TakePack = take + Pack + "    ·    " + Title;
                    TakeLoose = take + Loose + "    ·    " + Title;
                    Loose = (uk ? "З руки   ·   " : "Held   ·   ") + Loose;
                    if (d.Water)
                    {
                        Pack += uk ? "   ·   поверхня" : "   ·   surface";
                        Loose += uk ? "   ·   дно" : "   ·   seabed";
                    }
                }
                const int hz = SharedReplay.TickHz;
                int now = (d.RemainingTicks + hz - 1) / hz;
                if (now == second) return;
                second = now;
                Timer = $"{now / 60:00}:{now % 60:00}";
            }
        }

        readonly SiteLabel aimLabel = new SiteLabel();
        readonly SiteLabel[] siteLabels = { new SiteLabel(), new SiteLabel(), new SiteLabel(), new SiteLabel() };
        readonly (int bearing, int distance, bool uk, string label)[] directions =
            new (int, int, bool, string)[VisibleSites * 2 + 2];

        string RouteTo(int row, Vector3 from, RecoveryPoint point)
        {
            float dx = point.X - from.x, dz = point.Z - from.z;
            int bearing = (Mathf.RoundToInt(Mathf.Atan2(dx, dz) * Mathf.Rad2Deg) + 360) % 360;
            int distance = Mathf.RoundToInt(Mathf.Sqrt(dx * dx + dz * dz));
            var cache = directions[row];
            if (cache.label != null && cache.bearing == bearing && cache.distance == distance && cache.uk == Ukrainian)
                return cache.label;
            string text = $"{bearing:000}°    ·    {distance} " + Text("м", "m");
            directions[row] = (bearing, distance, Ukrainian, text);
            return text;
        }

        // One 256 KiB chart for seed 1701, sampled at cell centres from the
        // landscape's own biome grid. Texture row zero is the southern edge.
        void PrepareChart(IslandLandscape land, InventoryState items)
        {
            // For long lists, bake the small site dots into the chart rather
            // than submitting a GUI draw per off-page record every frame.
            var deaths = items.Deaths;
            int count = deaths.Count > VisibleSites ? deaths.Count : 0;
            var newest = count == 0 ? null : deaths[count - 1];
            if (islandChart != null && chartCount == count && newestPin == newest) return;
            chartCount = count;
            newestPin = newest;
            const int side = 256;
            Color32[] colours = {
                new Color32(23, 54, 65, 255), new Color32(191, 166, 118, 255),
                new Color32(90, 125, 93, 255), new Color32(48, 89, 73, 255),
                new Color32(118, 121, 111, 255), new Color32(198, 212, 203, 255),
                new Color32(151, 140, 90, 255), new Color32(50, 103, 113, 255)
            };
            var pixels = new Color32[side * side];
            const float step = SharedTerrain.ExtentM / side;
            for (int row = 0; row < side; row++)
            for (int col = 0; col < side; col++)
                pixels[row * side + col] = colours[land.ClassAt((col + .5f) * step, (row + .5f - side) * step)];
            for (int i = 0; i < count; i++)
            {
                var d = deaths[i];
                var p = d.PackCount > 0 ? d.Pack : d.Loose;
                int col = Mathf.Clamp(Mathf.RoundToInt(p.X / step) - 1, 0, side - 2);
                int row = Mathf.Clamp(Mathf.RoundToInt(p.Z / step) + side - 1, 0, side - 2);
                int offset = row * side + col;
                pixels[offset] = pixels[offset + 1] = pixels[offset + side] = pixels[offset + side + 1] = Amber;
            }
            InventoryArt.Release(islandChart);
            islandChart = new Texture2D(side, side, TextureFormat.RGBA32, false)
                { name = "Island 1701 chart", wrapMode = TextureWrapMode.Clamp };
            islandChart.SetPixels32(pixels);
            islandChart.Apply(false, true);
        }

        // Keep pins at their real coordinates. Offset only the label so that
        // repeated deaths beside a spawn point still have distinct readouts.
        readonly Rect[] pinLabels = new Rect[VisibleSites + 3];
        int pinCount;
        void Pin(float x, float y, Vector2 point, string name, Color colour, string timer = null)
        {
            float w = timer == null ? 92 : 86 + name.Length * 9;
            float left = point.x < ChartSize / 2 ? point.x + 10 : point.x - w - 10;
            float top = Mathf.Clamp(point.y - 12, 3, ChartSize - 27);
            var box = new Rect(x + left, y + top, w, 24);
            for (int i = 0; i <= 4 * pinCount; i++)
            {
                float delta = ((i + 1) / 2) * 28 * (i % 2 == 1 ? 1 : -1);
                if (top + delta < 3 || top + delta > ChartSize - 27) continue;
                box.y = y + top + delta;
                bool clear = true;
                for (int j = 0; j < pinCount; j++)
                    if (box.Overlaps(pinLabels[j])) { clear = false; break; }
                if (clear) break;
            }
            pinLabels[pinCount++] = box;
            float px = x + point.x, py = y + point.y;
            float mid = box.center.y;
            Fill(Area(px - 1, Mathf.Min(py, mid), 2, Mathf.Abs(mid - py)), colour);
            Fill(Area(px < box.x ? px : px - 10, mid - 1, 10, 2), colour);
            Fill(Area(px - 5, py - 5, 10, 10), Ink);
            Fill(Area(px - 3, py - 3, 6, 6), colour);
            Fill(Area(box.x, box.y, w, 24), Ink);
            if (timer == null)
                Write(Area(box.x, box.y, w, 24), name, 14, colour, TextAnchor.MiddleCenter, true);
            else
            {
                Write(Area(box.x + 6, box.y, w - 64, 24), name, 14, colour, TextAnchor.MiddleLeft, true);
                Write(Area(box.x + w - 62, box.y, 56, 24), timer, 15, Paper, TextAnchor.MiddleRight, true);
            }
        }

        static Vector2 Project(float x, float z) =>
            new Vector2(x, -z) * (ChartSize / SharedTerrain.ExtentM);

        (int count, int first, bool uk) lastRange;
        string range;
        void DrawRecoveryMap(InventoryState items, RecoverySession recovery, IslandWalker player, string notice)
        {
            var deaths = items.Deaths;
            int count = deaths.Count;
            firstSite = Mathf.Clamp(firstSite, 0, Mathf.Max(0, count - VisibleSites));
            int end = Mathf.Min(firstSite + VisibleSites, count);
            float x = (width - 1112) / 2, y = (height - 720) / 2;
            float left = x + 22, top = y + 84, right = x + 606;
            var pos = player.Position;
            Fill(Area(x, y, 1112, 720), Ink);
            Fill(Area(x, y, 1112, 3), Amber);
            Write(Area(left, y + 14, 520, 48), Text("Повернення речей", "Recovery map"), 30, Paper, TextAnchor.MiddleLeft, true);
            Write(Area(right, y + 14, 484, 48), Text("Відлік триває    ·    G / Esc    Закрити", "Time is running    ·    G / Esc    Close"),
                16, Amber, TextAnchor.MiddleRight);
            Fill(Area(x, y + 66, 1112, 1), Steel);
            PrepareChart(recovery.World.Land, items);
            GUI.DrawTexture(Area(left, top, ChartSize, ChartSize), islandChart);
            var grid = new Color32(241, 244, 214, 50);
            for (int i = 1; i < 6; i++)
            {
                float offset = ChartSize * i / 6;
                Fill(Area(left + offset, top, 1, ChartSize), grid);
                Fill(Area(left, top + offset, ChartSize, 1), grid);
            }
            pinCount = 0;
            string you = Text("Ви", "You");
            Pin(left, top, Project(pos.x, pos.z), you, Paper);
            Write(Area(right, top, 360, 30), Text("Ви    ·    напрямок погляду", "You    ·    facing"), 16, Paper);
            Write(Area(right + 342, top, 130, 30), CurrentBearing(player), 16, Paper, TextAnchor.MiddleRight, true);
            SpawnRow(0, Text("Спальник", "Sleeping bag"), items.Roll);
            SpawnRow(1, Text("Ліжко", "Bed"), items.Bed);
            Fill(Area(right, top + 105, 484, 1), Steel);
            Write(Area(right, top + 110, 226, 32), Text("Місця загибелі", "Death sites"), 17, Paper, TextAnchor.MiddleLeft, true);
            if (count > VisibleSites)
            {
                if (lastRange != (count, firstSite, Ukrainian))
                {
                    lastRange = (count, firstSite, Ukrainian);
                    range = $"↑  ↓     {firstSite + 1}–{end} / {count}";
                }
                Write(Area(right + 226, top + 110, 246, 32), range, 16, Mint, TextAnchor.MiddleRight, true);
            }
            if (count == 0)
                Write(Area(right, top + 156, 484, 32), Text("Немає загублених речей", "No belongings to recover"), 16, Quiet);
            for (int index = firstSite; index < end; index++)
            {
                var d = deaths[count - 1 - index];
                var point = d.PackCount > 0 ? d.Pack : d.Loose;
                Vector2 spot = Project(point.X, point.Z);
                int row = index - firstSite;
                var info = siteLabels[row];
                info.Update(d, Ukrainian);
                Pin(left, top, spot, info.Title, Amber, info.Timer);
                float line = top + 148 + row * 104;
                Fill(Area(right, line, 484, 98), Cell);
                Write(Area(right + 12, line + 3, 340, 30), info.Title, 17, Amber, TextAnchor.MiddleLeft, true);
                Write(Area(right + 342, line + 3, 130, 30), info.Timer, 18, Paper, TextAnchor.MiddleRight, true);
                DropRow(line + 33, d.PackCount > 0, info.Pack, d.Pack, 2 + row * 2);
                DropRow(line + 62, d.HeldCount > 0, info.Loose, d.Loose, 3 + row * 2);
            }
            Fill(Area(x, y + 662, 1112, 1), Steel);
            if (string.IsNullOrEmpty(notice))
                Write(Area(left, y + 675, 810, 28),
                    Text("Північ угорі    ·    Клітинка 250 м    ·    Наведіть приціл і натисніть E, щоб забрати річ",
                        "North up    ·    250 m grid    ·    Aim and press E to collect a drop"), 16, Quiet);
            else Write(Area(left, y + 675, 810, 28), notice, 16, Amber);
            if (recovery.Underwater) AirMeter(recovery, right + 276, y + 674);

            void SpawnRow(int row, string name, RecoveryPoint? point)
            {
                float line = top + 32 + 32 * row;
                if (point.HasValue) Pin(left, top, Project(point.Value.X, point.Value.Z), name, Mint);
                Write(Area(right, line, 310, 30), name, 16, point.HasValue ? Mint : Quiet);
                Write(Area(right + 310, line, 162, 30), point.HasValue ? RouteTo(row, pos, point.Value)
                    : Text("Не встановлено", "Not placed"), 16, Quiet, TextAnchor.MiddleRight);
            }

            void DropRow(float line, bool exists, string description, RecoveryPoint point, int row)
            {
                if (!exists) return;
                Write(Area(right + 12, line, 318, 28), description, 16, Paper);
                Write(Area(right + 330, line, 142, 28), RouteTo(row, pos, point), 16, Mint, TextAnchor.MiddleRight);
            }
        }
    }
}
