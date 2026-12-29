using UnityEngine;
using static Skifia.Prototypes.InventoryState;
using Result = Skifia.Prototypes.InventorySession.Result;

namespace Skifia.Prototypes
{
    public sealed partial class IslandDisplay
    {
        readonly InventoryArt art = new InventoryArt();
        static readonly Color Mint = new Color32(156, 214, 189, 255);
        static readonly Color Quiet = new Color32(174, 196, 190, 255);
        static readonly Color Cell = new Color32(27, 50, 52, 242);
        static readonly string[][] Names = {
            new[] { "Порожньо", "Кам’яна сокира", "Смолоскип", "Деревина", "Камінь", "Тканина", "Металобрухт",
                "Шапка", "Маска", "Куртка", "Рукавиці", "Штани", "Чоботи", "Рюкзак", "З’єднувач" },
            new[] { "Empty", "Stone hatchet", "Torch", "Wood", "Stone", "Cloth", "Scrap",
                "Cap", "Mask", "Jacket", "Gloves", "Trousers", "Boots", "Backpack", "Fitting" }
        };
        static readonly string[] Keys = { "1", "2", "3", "4", "5", "6" };
        static readonly string[] Counts = StackCounts();
        static readonly string[] Carried = Labels(Belt - Main, " / " + (Belt - Main));
        static readonly string[] Storage = Labels(Ground - Chest, " / " + (Ground - Chest));
        int pressedSlot = -1, hoverSlot;
        bool dragging;
        Vector2 origin;
        string NameOf(ItemId id) => Names[Ukrainian ? 0 : 1][(int)id];

        internal void PrepareInventoryDisplay(InventoryState items)
        {
            if (mark == null) mark = Trident();
            art.Prepare(items);
        }

        public void DisposeInventory()
        {
            art.Dispose();
            InventoryArt.Release(mark);
            InventoryArt.Release(islandChart);
            islandChart = null;
            newestPin = null;
            mark = null;
        }

        // The hosted player can check texture and text reuse without drawing
        // a frame or changing the player's inventory.
        internal static void CheckInventoryDisplay(InventorySession session)
        {
            var items = session.Items;
            var hud = new IslandDisplay();
            void Check(bool ok, string step)
            {
                if (!ok) throw new System.InvalidOperationException("Inventory display check failed at " + step);
            }
            try
            {
                hud.PrepareInventoryDisplay(items);
                Check(hud.mark != null && hud.art.Prepared, "startup art");
                var portrait = hud.art.Survivor(items);
                var logo = hud.mark;
                // Batch mode has no GUI skin. Record the exact requests the
                // foreground pass would make at the M1 display scale.
                var requests = new System.Collections.Generic.HashSet<(string, int, bool)>();
                int selected = items.Selected;
                hud.PreparePanel(session, 0, (text, size, bold) => Check(false, "zero size"));
                Check(!hud.panelPrepared, "defer until sized");
                hud.PreparePanel(session, PanelScale(2, 2880, 1800),
                    (text, size, bold) => requests.Add((text, size, bold)));
                hud.PreparePanel(session, 2, (text, size, bold) => Check(false, "repeated preparation"));
                Check(hud.panelPrepared && hud.preparingText == null && hud.scale == 0 && hud.Ukrainian &&
                    hud.pressedSlot == -1 && !hud.dragging && session.Items == items && selected == items.Selected &&
                    !session.Open && !session.ChestOpen && !items.HomeActive, "noninteractive preparation");
                Check(requests.Contains(("Інвентар", 60, true)) && requests.Contains(("Inventory", 60, true)) &&
                    requests.Contains(("Домашня скриня", 34, true)) && requests.Contains(("Home chest", 34, true)) &&
                    requests.Contains(("Скриня", 34, true)) && requests.Contains(("Beach chest", 34, true)) &&
                    requests.Contains(("Сортувати", 30, true)) && requests.Contains(("Select an item", 36, false)) &&
                    requests.Contains(("0123456789:", 32, false)) && requests.Contains(("0123456789", 30, true)) &&
                    PanelScale(2, 1160, 1800) == 1 && PanelScale(2, 2880, 790) == 1, "scaled panel text");
                Debug.Log("UNITY_B_PANEL_PLAN_OK passes=1 languages=2 chests=2");
                Check(requests.Contains(("З’єднувач", 30, true)) && requests.Contains(("Fitting", 30, true)) &&
                    requests.Contains(("Запустити прес", 30, true)) && requests.Contains(("Start press", 30, true)) &&
                    requests.Contains(("Забрати 1 з’єднувач", 30, true)) && requests.Contains(("Take 1 fitting", 30, true)) &&
                    requests.Contains(("Скриня заповнена", 30, true)) && requests.Contains(("Crate full", 30, true)) &&
                    requests.Contains(("Немає енергії", 30, true)) && requests.Contains(("No power", 30, true)) &&
                    requests.Contains(("30 с", 30, true)) && requests.Contains(("30 s", 30, true)), "workshop readouts");
                Debug.Log("UNITY_B4_HUD_OK languages=2 states=4");
                var icons = new Texture2D[(int)ItemId.Fitting + 1];
                for (int i = 1; i < icons.Length; i++) icons[i] = hud.art.Icon((ItemId)i);
                hud.PrepareInventoryDisplay(items);
                Check(hud.mark == logo && hud.art.Survivor(items) == portrait, "portrait and logo");
                for (int i = 1; i < icons.Length; i++)
                    Check(hud.art.Icon((ItemId)i) == icons[i] && Limit((ItemId)i) < Counts.Length, "icons and counts");
                Check(Carried[Belt - Main] == "24 / 24" && Storage[Chest - Bag] == "12 / 12", "capacity");
                var clock = hud.InventoryClock(0);
                var pickup = hud.PickupText(ItemId.Wood, 18, false);
                var moved = hud.TransferText(Result.Moved, ItemId.Wood, 6, 12);
                Check(ReferenceEquals(clock, hud.InventoryClock(59)) &&
                    ReferenceEquals(pickup, hud.PickupText(ItemId.Wood, 18, false)) &&
                    ReferenceEquals(moved, hud.TransferText(Result.Moved, ItemId.Wood, 6, 12)), "reuse");
                hud.Ukrainian = false;
                Check(clock != hud.InventoryClock(59) && pickup != hud.PickupText(ItemId.Wood, 18, false) &&
                    moved != hud.TransferText(Result.Moved, ItemId.Wood, 6, 12), "language");
                Check(hud.InventoryClock(60).Contains("00:01") &&
                    hud.PickupText(ItemId.Wood, 18, true).Contains("Stack limit 20") &&
                    hud.TransferText(Result.Moved, ItemId.Wood, 6, 0).EndsWith("Moved 6") &&
                    hud.TransferText(Result.Split, ItemId.Wood, 6, 0).EndsWith("Split off 6") &&
                    hud.StackText(6, 20) != hud.StackText(6, 10), "changed content");
                Debug.Log($"UNITY_B_HUD_OK icons={icons.Length - 1} portrait=1 labels=2");
            }
            finally { hud.DisposeInventory(); }
        }

        static string[] StackCounts()
        {
            int max = 0;
            for (int i = 1; i <= (int)ItemId.Fitting; i++) max = System.Math.Max(max, Limit((ItemId)i));
            return Labels(max, "");
        }

        static string[] Labels(int max, string suffix)
        {
            var labels = new string[max + 1];
            for (int i = 0; i <= max; i++) labels[i] = i.ToString() + suffix;
            return labels;
        }

        // Retain one value per changing readout, including the language in
        // its key so F2 updates an already open panel on the next repaint.
        (bool uk, int second) clockKey;
        (bool uk, ItemId id, int count, bool inspect) pickupKey;
        (bool uk, Result result, ItemId id, int moved, int left) transferKey;
        (bool uk, int count, int limit) stackKey;
        string clockText, pickupText, transferText, stackText;

        string InventoryClock(int tick)
        {
            var key = (Ukrainian, tick / 60);
            if (clockText != null && clockKey == key) return clockText;
            clockKey = key;
            return clockText = Text("Час у грі     ", "Time in play     ") +
                $"{tick / 3600:00}:{tick / 60 % 60:00}     ·     F2  " + Text("English", "Українська");
        }

        string PickupText(ItemId id, int count, bool inspect)
        {
            var key = (Ukrainian, id, count, inspect);
            if (pickupText != null && pickupKey == key) return pickupText;
            pickupKey = key;
            return pickupText = (inspect ? "" : Text("E   Взяти     ", "E   Pick up     ")) +
                NameOf(id) + "  ×" + count + (inspect ? Text("   /   Межа стосу ", "   /   Stack limit ") + Limit(id)
                    : Text("     ·     Утримуйте E для огляду", "     ·     Hold E to inspect"));
        }

        string TransferText(Result result, ItemId id, int moved, int left)
        {
            var key = (Ukrainian, result, id, moved, left);
            if (transferText != null && transferKey == key) return transferText;
            transferKey = key;
            return transferText = NameOf(id) + (result == Result.Split ? Text("   /   Відділено ", "   /   Split off ")
                : Text("   /   Перенесено ", "   /   Moved ")) + moved +
                (left > 0 ? Text("   ·   Залишок ", "   ·   Left ") + left : "");
        }

        string StackText(int count, int limit)
        {
            var key = (Ukrainian, count, limit);
            if (stackText != null && stackKey == key) return stackText;
            stackKey = key;
            return stackText = Text("Кількість   ", "Stack   ") + count + " / " + limit;
        }

        string Feedback(InventorySession s)
        {
            var notice = s.Notice;
            switch (notice)
            {
                case Result.LoadFailed: return Text("Збереження не читається. Зміни заблоковано.", "Save unreadable. Inventory locked.");
                case Result.SaveFailed: return s.LastSaveProblem.Cancelled(Ukrainian);
                case Result.Blocked: return Text("Немає місця або комірка не підходить", "No space or incompatible slot");
                case Result.PackFull: return Text("Спершу спорожніть рюкзак", "Empty the backpack first");
                case Result.Sorted: return Text("Речі впорядковано", "Inventory sorted");
                case Result.Moved:
                case Result.Split:
                    return TransferText(notice, s.LastItem, s.Moved, s.Remaining);
                default: return null;
            }
        }

        void QuickBar(InventorySession s)
        {
            float x = width * .5f;
            int belt = Belt + s.Items.Selected;
            Fill(Area(x - 208, height - 88, 416, 76), Shade);
            for (int i = 0; i < 6; i++) Slot(s, Belt + i, x - 202 + i * 68, height - 82, false);
            var title = Area(x - 100, height - 114, 200, 26);
            Fill(title, Shade);
            Write(title, NameOf(s.Items.Item(belt)), 15, Paper, TextAnchor.MiddleCenter, true);

            if (s.Recovery != null && RecoveryPrompt(s)) return;
            string tip = Feedback(s);
            if (tip == null && s.Target >= Chest)
            {
                if (s.Target == Chest)
                    tip = s.Inspecting ? Text("Скриня   /   12 комірок", "Chest   /   12 slots")
                        : Text("E   Відкрити скриню", "E   Open chest");
                else tip = PickupText(s.Items.Item(s.Target), s.Items.Count(s.Target), s.Inspecting);
            }
            if (tip == null) return;
            float promptWidth = s.Notice == Result.SaveFailed ? 640 : 470;
            var prompt = Area(x - promptWidth * .5f, height / 2 + 32, promptWidth, 38);
            Fill(prompt, Shade);
            Write(prompt, tip, 16, Paper, TextAnchor.MiddleCenter, true);
        }

        // The first inventory repaint used to compile the panel and populate
        // several sizes of the dynamic font while the player was opening it.
        // Traverse the same text paths once. This pass has no controls, texture
        // draws, pointer events or changes to the live chest selection.
        bool panelPrepared;
        System.Action<string, int, bool> preparingText;

        static float PanelScale(float basis, int pixelsX, int pixelsY) =>
            Mathf.Min(basis, Mathf.Min(pixelsX / 1160f, pixelsY / 790f));

        void MeasureLabel(string value, int pixels, bool bold)
        {
            label.fontSize = pixels;
            label.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            content.text = value;
            // Request layout even if the graphics backend culls the offscreen
            // glyphs. No render target or retained copy of the panel is needed.
            Vector2 bounds = label.CalcSize(content);
            label.normal.textColor = Color.clear;
            label.Draw(new Rect(-bounds.x - 64, -bounds.y - 64, bounds.x, bounds.y),
                content, false, false, false, false);
        }

        void PrepareSaveWarnings(float panelScale)
        {
            // Normal text on the map and respawn screen, bold in inventory and HUD.
            int panelSize = Mathf.RoundToInt(16 * panelScale), hudSize = Mathf.RoundToInt(16 * scale);
            void Warm(string text)
            {
                preparingText(text, panelSize, false);
                preparingText(text, panelSize, true);
                if (hudSize == panelSize) return;
                preparingText(text, hudSize, false);
                preparingText(text, hudSize, true);
            }
            foreach (var problem in SaveProblem.All)
            {
                Warm(problem.Retrying(Ukrainian));
                Warm(problem.Cancelled(Ukrainian));
            }
            preparingText(RetrySaveLabel, Mathf.RoundToInt(17 * scale), true);
        }

        void PreparePanel(InventorySession session, float panelScale, System.Action<string, int, bool> measure)
        {
            if (panelPrepared || panelScale <= 0 || session.Open) return;
            float savedScale = scale;
            bool language = Ukrainian;
            try
            {
                scale = panelScale;
                preparingText = measure;
                for (int i = 0; i < 2; i++)
                {
                    Ukrainian = i == 0;
                    InventoryPanel(session, 0);
                }
                // Other counts and times can be visible on the first real open.
                measure("0123456789 /", Mathf.RoundToInt(15 * scale), false);
                measure("0123456789", Mathf.RoundToInt(15 * scale), true);
                measure("0123456789:", Mathf.RoundToInt(16 * scale), false);
                // The belt and diagnostics use the full HUD scale, even when
                // the inventory panel had to shrink to fit the window.
                scale = savedScale > 0 ? savedScale : panelScale;
                for (int i = 0; i < 2; i++)
                {
                    Ukrainian = i == 0;
                    var walker = session.Build.Walker;
                    PrepareWorkshop();
                    PrepareSaveWarnings(panelScale);
                    measure(StatsText(0, "—", walker.Position, 0, session), Mathf.RoundToInt(15 * scale), false);
                    measure("0123456789.-", Mathf.RoundToInt(15 * scale), false);
                    if (!session.Items.Dead) continue;
                    // Loading a pending choice skips the first normal HUD draw.
                    // Exercise its text paths only, without spawning or opening UI.
                    Hud(walker, 1, 0, 0, false, false, session);
                    measure("0123456789°", Mathf.RoundToInt(17 * scale), true);
                    measure("0123456789.-", Mathf.RoundToInt(19 * scale), false);
                    measure(NameOf(ItemId.StoneTool), Mathf.RoundToInt(15 * scale), true);
                    foreach (string key in Keys) measure(key, Mathf.RoundToInt(13 * scale), true);
                    measure(Text("B   Будувати", "B   Build"), Mathf.RoundToInt(15 * scale), true);
                    measure(SiteDirection(session.Build), Mathf.RoundToInt(14 * scale), false);
                    RecoveryHud(session.Recovery, false);
                }
                panelPrepared = true;
            }
            finally
            {
                preparingText = null;
                scale = savedScale;
                Ukrainian = language;
            }
        }

        internal static void CheckRespawnText(InventorySession session)
        {
            var hud = new IslandDisplay { scale = 2, Ukrainian = false };
            var items = session.Items;
            int remaining = items.Deaths[0].RemainingTicks;
            var requests = new System.Collections.Generic.HashSet<(string, int, bool)>();
            hud.PreparePanel(session, 1, (text, size, bold) => requests.Add((text, size, bold)));
            bool ok = requests.Contains(("Inventory", 30, true)) && requests.Contains(("6", 26, true)) &&
                requests.Contains(("Кам’яна сокира", 30, true)) && requests.Contains(("Stone hatchet", 30, true)) &&
                requests.Contains(("G    Recovery map", 30, false)) && requests.Contains(("0123456789.-", 38, false)) &&
                requests.Contains(("0123456789°", 34, true));
            foreach (bool uk in new[] { true, false })
            {
                hud.Ukrainian = uk;
                ok &= requests.Contains((hud.StatsText(0, "—", session.Build.Walker.Position, 0, session), 30, false));
                ok &= requests.Contains((hud.RetrySaveLabel, 34, true));
                foreach (var problem in SaveProblem.All)
                    foreach (int size in new[] { 16, 32 })
                        foreach (bool bold in new[] { true, false })
                            ok &= requests.Contains((problem.Retrying(uk), size, bold)) &&
                                requests.Contains((problem.Cancelled(uk), size, bold));
            }
            if (!ok || !hud.panelPrepared || hud.preparingText != null || hud.scale != 2 || hud.Diagnostics ||
                hud.stats != null || session.Open || session.Items != items || !items.Dead ||
                items.Deaths[0].RemainingTicks != remaining || session.Recovery.Spawning)
                throw new System.InvalidOperationException("Pending respawn HUD preparation");
            Debug.Log("UNITY_B3_HUD_OK pending=1 languages=2 panel=1 hud=2 diagnostics=off");
        }

        void Slot(InventorySession s, int index, float x, float y, bool interactive = true)
        {
            if (preparingText != null) return;
            var rect = Area(x, y, 64, 64);
            var e = Event.current;
            bool over = interactive && rect.Contains(e.mousePosition);
            if (!over && e.type != EventType.Repaint) return;
            int count = s.Items.Count(index);
            if (over)
            {
                hoverSlot = index;
                if (e.type == EventType.MouseDown && (e.button == 0 || e.button == 1))
                {
                    pressedSlot = -1;
                    dragging = false;
                    s.HighlightSlot(index);
                    if (count > 0)
                    {
                        if (e.button == 1) { if (count > 1) s.Transfer(index, split: count / 2); }
                        else if (e.shift) s.Transfer(index);
                        else { pressedSlot = index; origin = e.mousePosition; }
                    }
                    e.Use();
                }
            }
            if (e.type != EventType.Repaint) return;
            var item = s.Items.Item(index);
            bool belt = index >= Belt && index < Gear;
            bool selected = interactive && index == s.Highlight;
            bool equipped = belt && index == Belt + s.Items.Selected;
            Fill(rect, over ? Mint : selected || equipped ? Amber : Steel);
            float rim = over || selected || equipped ? 2 : 1;
            Fill(Area(x + rim, y + rim, 64 - 2 * rim, 64 - 2 * rim), over || selected ? Steel : Cell);
            if (item != ItemId.Empty)
            {
                GUI.DrawTexture(Area(x + 6, y + 5, 52, 52), art.Icon(item));
                if (Limit(item) > 1)
                {
                    var badge = Area(x + 32, y + 41, 28, 19);
                    Fill(badge, Ink);
                    Write(badge, Counts[count], 15, Paper, TextAnchor.MiddleCenter, true);
                    Fill(Area(x + 4, y + 60, 56f * count / Limit(item), 2), Mint);
                }
            }
            else if (index >= Gear && index < Bag)
            {
                Color saved = GUI.color;
                GUI.color = new Color(1, 1, 1, .32f);
                GUI.DrawTexture(Area(x + 10, y + 10, 44, 44), art.Icon((ItemId)((int)ItemId.Cap + index - Gear)));
                GUI.color = saved;
            }
            if (!belt) return;
            var key = Area(x + 1, y + 1, 18, 19);
            Fill(key, equipped ? Amber : Ink);
            Write(key, Keys[index - Belt], 13, equipped ? Ink : Quiet, TextAnchor.MiddleCenter, true);
        }

        void Heading(float x, float y, string text, InventoryState items, int start, string[] labels)
        {
            if (preparingText == null && Event.current.type != EventType.Repaint) return;
            Write(Area(x, y, 225, 30), text, 17, Paper, TextAnchor.MiddleLeft, true);
            int used = Occupied(items, start, start + labels.Length - 1);
            Write(Area(x + 200, y, 86, 30), labels[used], 15, Mint, TextAnchor.MiddleRight);
        }

        static int Occupied(InventoryState items, int start, int end)
        {
            int total = 0;
            for (int i = start; i < end; i++) if (items.Count(i) > 0) total++;
            return total;
        }

        void Grid(InventorySession s, int start, int count, int columns, float x, float y)
        {
            for (int i = 0; i < count; i++) Slot(s, start + i, x + 70 * (i % columns), y + 70 * (i / columns));
        }

        bool ActionKey(float x, float y, float w, string caption, bool primary = false)
        {
            var r = Area(x, y, w, 36);
            bool hot = preparingText == null && r.Contains(Event.current.mousePosition);
            Fill(r, hot ? Mint : primary ? Amber : Steel);
            Write(r, caption, 15, hot || primary ? Ink : Paper, TextAnchor.MiddleCenter, true);
            return preparingText == null && GUI.Button(r, GUIContent.none, GUIStyle.none);
        }

        void InventoryPanel(InventorySession s, int tick)
        {
            bool preparing = preparingText != null;
            if (!preparing)
            {
                var e = Event.current;
                hoverSlot = -1;
                if (pressedSlot >= 0 && e.type == EventType.MouseDrag &&
                    (e.mousePosition - origin).sqrMagnitude >= 9f * scale * scale) dragging = true;
            }
            float x = (width - 1112) / 2, y = (height - 758) / 2;
            float left = x + 22, mid = x + 330, right = x + 808;
            Fill(Area(0, 0, width, height), Shade);
            Fill(Area(x, y, 1112, 758), Ink);
            Fill(Area(x, y, 1112, 3), Amber);
            if (preparing || Event.current.type == EventType.Repaint)
            {
                if (!preparing)
                {
                    if (mark == null) mark = Trident();
                    GUI.DrawTexture(Area(x + 12, y + 9, 56, 56), mark);
                }
                Write(Area(x + 72, y + 8, 460, 56), Text("Інвентар", "Inventory"), 30, Paper, TextAnchor.MiddleLeft, true);
                Write(Area(x + 570, y + 12, 338, 48), InventoryClock(tick), 16, Quiet, TextAnchor.MiddleRight);
            }
            if (ActionKey(x + 930, y + 18, 160, Text("Закрити    Esc", "Close    Esc"))) { s.Close(); return; }
            Fill(Area(x, y + 72, 1112, 1), Steel);
            if (!preparing && s.Recovery?.Underwater == true) AirMeter(s.Recovery, x + 330, y + 21);
            Fill(Area(mid - 24, y + 96, 1, 568), Steel);
            Fill(Area(right - 32, y + 96, 1, 568), Steel);

            Write(Area(left, y + 92, 256, 32), Text("Спорядження", "Equipment"), 17, Paper, TextAnchor.MiddleLeft, true);
            Fill(Area(left, y + 134, 260, 310), Cell);
            if (!preparing && Event.current.type == EventType.Repaint)
                GUI.DrawTexture(Area(left + 55, y + 139, 150, 300), art.Survivor(s.Items));
            for (int i = 0; i < 7; i++)
            {
                float gx = left + (i < 4 ? 0 : 33) + (i % 4) * 66;
                float gy = y + (i < 4 ? 460 : 558);
                Slot(s, Gear + i, gx, gy);
                Write(Area(gx - 3, gy + 65, 70, 22), NameOf((ItemId)((int)ItemId.Cap + i)), 13, Quiet, TextAnchor.MiddleCenter);
            }

            Heading(mid, y + 92, Text("Речі", "Carried"), s.Items, Main, Carried);
            if (ActionKey(mid + 308, y + 88, 106, Text("Сортувати", "Sort"))) s.SortCarried();
            Grid(s, Main, 24, 6, mid, y + 134);
            Heading(mid, y + 420, Text("Рюкзак", "Backpack"), s.Items, Bag, Storage);
            if (!preparing && s.Items.HasPack) Grid(s, Bag, 12, 6, mid, y + 456);
            else
            {
                var empty = Area(mid, y + 456, 414, 134);
                Fill(empty, Cell);
                Write(empty, Text("Надіньте рюкзак, щоб відкрити 12 комірок", "Equip a backpack to unlock 12 slots"),
                    16, Quiet, TextAnchor.MiddleCenter);
            }
            Write(Area(mid, y + 597, 414, 28), Text("Пояс    /    1–6 або коліщатко", "Belt    /    1–6 or mouse wheel"),
                16, Quiet, TextAnchor.MiddleLeft, true);
            Grid(s, Belt, 6, 6, mid, y + 630);
            if (preparing || s.ChestOpen)
            {
                if (preparing || s.Items.HomeActive)
                    Heading(right, y + 92, Text("Домашня скриня", "Home chest"), s.Items, Chest, Storage);
                if (preparing || !s.Items.HomeActive)
                    Heading(right, y + 92, Text("Скриня", "Beach chest"), s.Items, Chest, Storage);
                Grid(s, Chest, 12, 4, right, y + 134);
            }
            else
            {
                Write(Area(right, y + 92, 280, 32), Text("На березі", "On the beach"), 17, Paper, TextAnchor.MiddleLeft, true);
                Write(Area(right, y + 137, 280, 90),
                    Text("Наведіть приціл на знахідку.\nУтримуйте E, щоб оглянути її.\nНатисніть E, щоб забрати річ\nабо відкрити скриню.",
                        "Aim at a bundle or the chest.\nHold E to inspect it.\nTap E to pick up the bundle\nor open the chest."), 16, Quiet);
            }
            Fill(Area(right, y + 362, 278, 1), Steel);
            ItemDetail(s, right, y + 376);
            Fill(Area(x, y + 706, 1112, 1), Steel);
            string message = null;
            if (!preparing && Event.current.type == EventType.Repaint)
                message = (s.Recovery?.SavePending == true ? null : Feedback(s)) ?? s.Recovery?.Message(Ukrainian);
            Write(Area(left, y + 712, 1068, 38), message ??
                Text("Перетягніть, щоб перемістити     ·     ПКМ   Розділити навпіл     ·     Shift + клік   Швидка дія",
                     "Drag to move or swap     ·     Right click to split in half     ·     Shift + click for quick action"),
                16, message == null ? Quiet : Amber, TextAnchor.MiddleCenter, message != null);
            if (!preparing) Pointer(s);
        }

        void ItemDetail(InventorySession s, float x, float y)
        {
            int index = preparingText != null ? -1 : s.Highlight;
            var item = s.Items.Item(index);
            int count = s.Items.Count(index);
            if (count == 0)
            {
                Write(Area(x, y, 278, 80), Text("Виберіть предмет", "Select an item"), 18, Quiet, TextAnchor.MiddleCenter);
                return;
            }
            if (Event.current.type == EventType.Repaint)
                GUI.DrawTexture(Area(x + 91, y, 96, 96), art.Icon(item));
            Write(Area(x, y + 94, 278, 34), NameOf(item), 21, Paper, TextAnchor.MiddleCenter, true);
            Write(Area(x, y + 125, 278, 27), StackText(count, Limit(item)),
                16, Mint, TextAnchor.MiddleCenter);
            if (count > 1)
            {
                if (ActionKey(x, y + 178, 34, "−")) s.Amount = Mathf.Max(1, s.Amount - 1);
                Write(Area(x + 34, y + 178, 45, 36), Counts[s.Amount], 16, Paper, TextAnchor.MiddleCenter);
                if (ActionKey(x + 79, y + 178, 34, "+")) s.Amount = Mathf.Min(count - 1, s.Amount + 1);
                if (ActionKey(x + 123, y + 178, 155, Text("Відділити", "Split off")))
                    s.Transfer(index, split: s.Amount);
            }
            string action = index >= Chest ? Text("Забрати", "Take") :
                s.ChestOpen ? Text("Покласти в скриню", "Store in chest") :
                index >= Belt && index < Bag ? Text("До інвентарю", "Move to inventory") :
                item >= ItemId.Cap && item <= ItemId.Pack ? Text("Надіти", "Equip") : Text("На пояс", "Move to belt");
            if (ActionKey(x, y + 226, 278, action, true)) s.Transfer(index);
        }

        void Pointer(InventorySession s)
        {
            var e = Event.current;
            if (e.rawType == EventType.MouseUp && e.button == 0 && pressedSlot >= 0)
            {
                if (dragging && hoverSlot >= 0 && hoverSlot != pressedSlot) s.Transfer(pressedSlot, hoverSlot);
                dragging = false;
                pressedSlot = -1;
            }
            if (e.type != EventType.Repaint) return;
            var p = e.mousePosition / scale;
            if (pressedSlot >= 0 && dragging)
            {
                var id = s.Items.Item(pressedSlot);
                if (id != ItemId.Empty) GUI.DrawTexture(Area(p.x - 30, p.y - 30, 60, 60), art.Icon(id));
            }
            else if (hoverSlot >= 0 && s.Items.Count(hoverSlot) != 0)
            {
                var r = Area(Mathf.Min(p.x + 14, width - 202), p.y > height - 60 ? p.y - 42 : p.y + 16, 190, 34);
                Fill(r, Shade);
                Write(r, NameOf(s.Items.Item(hoverSlot)), 16, Paper, TextAnchor.MiddleCenter, true);
            }
        }
    }
}
