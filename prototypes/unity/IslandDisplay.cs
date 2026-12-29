using System;
using UnityEngine;
using Lighting = Skifia.Prototypes.IslandCoast.Lighting;

namespace Skifia.Prototypes
{
    // Draw in output pixels. URP can scale the island without softening the type.
    public sealed partial class IslandDisplay
    {
        public bool Detailed = true, LimitTo30, ToggleCrouch, ToggleSprint, Diagnostics, Hidden;
        public bool Ukrainian = true;
        public float Sensitivity = 1f;
        public Action Resume, Quit;

        private static readonly Color Paper = new Color32(255, 249, 232, 255);
        private static readonly Color Amber = new Color32(255, 176, 121, 255);
        private static readonly Color Steel = new Color32(41, 67, 68, 255);
        private static readonly Color Ink = new Color32(16, 33, 34, 255);
        private static readonly Color Shade = new Color32(6, 16, 18, 180);
        private static readonly string[][] Surfaces = {
            new[] { "Море", "Пляж", "Луки", "Сосновий ліс", "Скелі", "Сніг", "Сухий степ", "Мілководдя" },
            new[] { "Open sea", "Beach", "Meadow", "Pine forest", "Rock", "Snow", "Scrub", "Shallows" }
        };
        private static readonly string[][] Points = {
            new[] { "Пн", "ПнСх", "Сх", "ПдСх", "Пд", "ПдЗх", "Зх", "ПнЗх" },
            new[] { "N", "NE", "E", "SE", "S", "SW", "W", "NW" }
        };

        private GUIStyle label, thumb;
        private readonly GUIContent content = new GUIContent();
        private Texture2D mark;
        private float scale, width, height;
        private int previousHeading = -1, previousHeight, previousState = -1, sampleFrame;
        private double sampleTime;
        private bool menuOpen, wasBrowsing;
        private string compass, region, stats;

        private string Text(string uk, string en) => Ukrainian ? uk : en;
        internal static float BaseScale => Mathf.Min(Mathf.Clamp(Screen.height / 900f, 1f, 2.5f),
            Mathf.Min(Screen.width / 780f, Screen.height / 600f));

        public void Draw(IslandWalker walker, int biome, int tick, int cells, bool guided,
            bool atStart, bool paused, bool ended, Lighting? preview, InventorySession inventory)
        {
            if (Diagnostics && inventory != null && !paused && !ended && Event.current.type == EventType.ScrollWheel)
                inventory.ObserveScroll(Event.current.delta.y);
            bool browsing = inventory != null && inventory.Open && !paused && !ended;
            bool picking = inventory != null && inventory.Build.Radial && !paused && !ended;
            var recovery = inventory?.Recovery;
            bool recovering = recovery != null && (inventory.Items.Dead || recovery.MapOpen);
            if (!browsing) pressedSlot = -1;
            bool leavingInventory = wasBrowsing && !browsing;
            wasBrowsing = browsing;
            if (leavingInventory || (menuOpen && !paused && !ended))
            {
                // Escape can resume play while the slider is still being dragged.
                GUIUtility.hotControl = GUIUtility.keyboardControl = 0;
            }
            menuOpen = paused || ended;
            if (!menuOpen && recovery?.MapOpen == true) ScrollRecoveryMap();
            else if (recovery?.MapOpen != true) firstSite = 0;
            if (menuOpen || Hidden || !Diagnostics) stats = null;
            if (!menuOpen && !browsing && ((Hidden && !picking && !recovering) || Event.current.type != EventType.Repaint)) return;
            if (label == null)
            {
                label = new GUIStyle(GUI.skin.label) { padding = new RectOffset(), wordWrap = false };
                thumb = new GUIStyle();
            }
            scale = BaseScale;
            // Free play alone supplies a session. Wait for a usable GUI skin and
            // viewport. Use the panel's pixel sizes even when the HUD is wider.
            if (inventory != null && !panelPrepared && !inventory.Open &&
                scale > 0 && Event.current.type == EventType.Repaint)
            {
                double start = Time.realtimeSinceStartupAsDouble;
                PreparePanel(inventory, PanelScale(scale, Screen.width, Screen.height), MeasureLabel);
                double elapsed = (Time.realtimeSinceStartupAsDouble - start) * 1000;
                Debug.Log(FormattableString.Invariant($"UNITY_B_PANEL_WARM frame={Time.frameCount} ms={elapsed:F2}"));
            }
            if (browsing || (!menuOpen && recovery?.MapOpen == true)) scale = PanelScale(scale, Screen.width, Screen.height);
            if (scale <= 0f) return;
            width = Screen.width / scale;
            height = Screen.height / scale;
            if (menuOpen) Menu(tick, guided, atStart, ended, recovery);
            else if (recovering) RecoveryPanel(inventory, recovery, walker);
            else if (browsing) InventoryPanel(inventory, tick);
            else if (picking) Construction(inventory.Build, inventory.Items);
            else
            {
                Hud(walker, biome, tick, cells, guided, atStart, inventory);
                if (inventory != null) QuickBar(inventory);
                bool atPress = inventory?.Workshop?.Aiming == true;
                if (atPress) WorkshopHud(inventory.Items.Workshop, inventory.Workshop.Inspecting);
                else if (inventory != null && recovery?.Aiming != true) Construction(inventory.Build, inventory.Items);
                if (recovery != null) RecoveryHud(recovery, inventory.Build.Enabled || atPress);
                if (preview.HasValue) LightHint(preview.Value);
            }
        }

        private void LightHint(Lighting preview)
        {
            string name = preview switch
            {
                Lighting.Day => Text("День   /   230°", "Daylight   /   230°"),
                Lighting.Dusk => Text("Сутінки   /   230°", "Dusk   /   230°"),
                Lighting.Moonrise => Text("Схід Місяця   /   130°", "Moonrise   /   130°"),
                Lighting.Moonset => Text("Захід Місяця   /   230°", "Moonset   /   230°"),
                _ => Text("Світанок   /   230°", "Dawn   /   230°")
            };
            var area = Area(width / 2 - 106, 62, 212, 28);
            Fill(area, Shade);
            Write(area, name, 15, Amber, TextAnchor.MiddleCenter);
        }

        private Rect Area(float x, float y, float w, float h) => new Rect(
            Mathf.Round(x * scale), Mathf.Round(y * scale), Mathf.Round(w * scale), Mathf.Round(h * scale));

        private void Fill(Rect rect, Color color)
        {
            if (preparingText != null || Event.current.type != EventType.Repaint) return;
            Color saved = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = saved;
        }

        private void Write(Rect rect, string value, int size, Color color,
            TextAnchor align = TextAnchor.MiddleLeft, bool bold = false)
        {
            if (preparingText != null)
            {
                preparingText(value, Mathf.RoundToInt(size * scale), bold);
                return;
            }
            if (Event.current.type != EventType.Repaint) return;
            label.fontSize = Mathf.RoundToInt(size * scale);
            label.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            label.normal.textColor = color;
            label.alignment = align;
            content.text = value;
            label.Draw(rect, content, false, false, false, false);
        }

        private string CurrentBearing(IslandWalker player)
        {
            int language = Ukrainian ? 0 : 1;
            int yaw = (Mathf.RoundToInt(player.YawDeg) + 360) % 360;
            int heading = 360 * language + yaw;
            if (heading != previousHeading)
            {
                compass = $"{Points[language][((yaw + 22) / 45) % 8]}    {yaw:000}°";
                previousHeading = heading;
            }
            return compass;
        }

        private void Hud(IslandWalker player, int biome, int tick, int cells, bool guided, bool atStart, InventorySession inventory)
        {
            bool withItems = inventory != null;
            int language = Ukrainian ? 0 : 1;
            Fill(Area(width / 2 - 74, 22, 148, 32), Shade);
            Fill(Area(width / 2 - 1, 50, 2, 7), Amber);
            Write(Area(width / 2 - 74, 21, 148, 32), CurrentBearing(player), 17, Paper, TextAnchor.MiddleCenter, true);
            Fill(Area(width / 2 - 3, height / 2 - 3, 6, 6), Shade);
            Fill(Area(width / 2 - 2, height / 2 - 2, 4, 4), Paper);

            Vector3 p = player.Position;
            int elevation = Mathf.RoundToInt(p.y * 10f);
            int stance = player.Swimming ? (player.Camera.transform.position.y < 0f ? 3 : 2) : player.Crouched ? 1 : 0;
            int state = (language * 8 + biome) * 4 + stance;
            if (previousState != state || previousHeight != elevation)
            {
                string place = Surfaces[language][biome];
                if (stance == 1) place += Text("   /   У присіді", "   /   Crouched");
                if (stance == 2) place = Text("Плавання", "Swimming");
                if (stance == 3) place = Text("Під водою", "Underwater");
                region = $"{place}   /   {elevation / 10f:F1} " + Text("м", "m");
                previousState = state;
                previousHeight = elevation;
            }

            string hint = null;
            if (preparingText == null && Cursor.lockState != CursorLockMode.Locked)
                hint = Text("Клацніть лівою кнопкою миші, щоб озирнутися", "Left click to look around");
            else if (guided)
                hint = Text("Маршрут   /   Миша   Огляд     T   Керувати рухом", "Guided route   /   Mouse   Look     T   Take control");
            else if (player.Swimming)
                hint = Text("Ctrl   Пірнути     Пробіл   Спливти", "Ctrl   Dive     Space   Surface");
            else if (tick < 720 || atStart)
                hint = Text("WASD  Рух     Миша  Огляд     Shift  Біг     Ctrl / C  Присісти     Пробіл  Стрибок",
                    "WASD  Move     Mouse  Look     Shift  Sprint     Ctrl / C  Crouch     Space  Jump");
            float bottom = height - (withItems ? 118 : 26);
            if (hint != null)
            {
                Badge(bottom -= 27, withItems
                    ? Text("Tab  Інвентар     E  Взаємодія     L  Освітлення     Esc  Меню     F2  English",
                        "Tab  Inventory     E  Interact     L  Lighting     Esc  Menu     F2  Українська")
                    : atStart
                    ? Text("T  Маршрут     L  Освітлення     Esc  Меню     F2  English",
                        "T  Guided route     L  Lighting     Esc  Menu     F2  Українська")
                    : Text("Esc  Меню     F2  English", "Esc  Menu     F2  Українська"), 15, Amber);
                Badge(bottom -= 27, hint, 15, Paper);
            }
            Badge(bottom - 37, region, 19, Paper);

            if (!Diagnostics || preparingText != null) return;
            double now = Time.realtimeSinceStartupAsDouble;
            if (stats == null || now - sampleTime >= 0.5)
            {
                string rate = stats == null ? "—" : Math.Round((Time.frameCount - sampleFrame) / (now - sampleTime)).ToString();
                stats = StatsText(tick, rate, p, cells, inventory);
                sampleFrame = Time.frameCount;
                sampleTime = now;
            }
            float panelHeight = withItems ? 104 : 82;
            Fill(Area(28, 22, 216, panelHeight), Shade);
            Write(Area(40, 24, 196, panelHeight - 4), stats, 15, Paper);
            inventory?.Frames.StatsDrawn(now);
        }

        string StatsText(int tick, string rate, Vector3 p, int cells, InventorySession inventory)
        {
            string text = $"{tick / 3600:00}:{tick / 60 % 60:00}    {rate} FPS\nX {p.x:F1}   Z {p.z:F1}\n" +
                Text("Ділянок", "Cells") + $" {cells}";
            if (inventory != null)
                text += "\n" + Text("Колесо", "Wheel") + $"   {inventory.WheelEvents} / {inventory.WheelFrames} / {inventory.WheelSaved}";
            return text;
        }

        private void Badge(float y, string value, int size, Color color)
        {
            if (preparingText != null)
            {
                preparingText(value, Mathf.RoundToInt(size * scale), false);
                return;
            }
            content.text = value;
            label.fontSize = Mathf.RoundToInt(size * scale);
            label.fontStyle = FontStyle.Normal;
            float w = Mathf.Ceil(label.CalcSize(content).x / scale);
            float h = size == 19 ? 34 : 27;
            Fill(Area(28, y, w + 24, h), Shade);
            Write(Area(40, y, w + 2, h), value, size, color);
        }

        string RetrySaveLabel => Text("Прогрес не збережено. Повторити спробу", "Unsaved progress. Retry save");

        private void Menu(int tick, bool guided, bool atStart, bool ended, RecoverySession recovery)
        {
            if (mark == null) mark = Trident();
            float x = (width - 620) / 2, h = ended ? 196 : 600, y = (height - h) / 2;
            Fill(Area(0, 0, width, height), Shade);
            Fill(Area(x, y, 620, h), Ink);
            Fill(Area(x, y, 620, 3), Amber);
            GUI.DrawTexture(Area(x + 26, y + 24, 66, 66), mark);
            Write(Area(x + 108, y + 14, 300, 50), "Скіфія", 37, Paper, TextAnchor.MiddleLeft, true);
            string title = ended
                ? Text("Минуло 15 хвилин. Дайте Mac охолонути.", "15 minutes complete. Let the Mac cool.")
                : Text("Пауза   /   Острів 1701", "Paused   /   Island 1701");
            if (recovery?.SavePending == true)
            {
                if (Button(x + 108, y + 56, 480, RetrySaveLabel, true)) recovery.Suspend();
            }
            else Write(Area(x + 110, y + 63, 480, 28), title, 19, Amber);
            x += 32;
            if (!ended)
            {
                Write(Area(x + 380, y + 30, 176, 34), $"{tick / 3600:00}:{tick / 60 % 60:00}  /  15:00",
                    16, Paper, TextAnchor.MiddleRight);
                Binding(x, y + 110, "WASD", Text("Рух", "Move"));
                Binding(x, y + 140, "Shift", Text("Біг", "Sprint"));
                Binding(x, y + 170, "Ctrl / C", Text("Присісти", "Crouch"));
                Binding(x, y + 200, Text("Пробіл", "Space"), Text("Стрибнути", "Jump"));
                Binding(x + 282, y + 110, Text("Миша", "Mouse"), Text("Огляд", "Look"));
                Binding(x + 282, y + 140, "Ctrl", Text("Пірнути у воду", "Dive in water"));
                Binding(x + 282, y + 170, Text("Пробіл", "Space"), Text("Спливти", "Surface"));
                if (guided || atStart)
                    Binding(x + 282, y + 200, "T", guided ? Text("Керувати рухом", "Take control") : Text("Маршрут", "Guided route"));
                else Binding(x + 282, y + 200, "Esc", Text("Продовжити", "Resume"));
                Write(Area(x, y + 235, 556, 26), Text("F1  Показники     F2  Мова     H  Інтерфейс     L  Освітлення",
                    "F1  Statistics     F2  Language     H  Interface     L  Lighting"), 15, Paper);
                Fill(Area(x, y + 273, 556, 1), Steel);
                Write(Area(x, y + 284, 450, 27), Text("Чутливість миші", "Mouse sensitivity"), 17, Paper);
                Write(Area(x + 460, y + 284, 96, 27), $"{Sensitivity:F2} ×", 17, Amber, TextAnchor.MiddleRight);
                thumb.fixedWidth = thumb.fixedHeight = 18 * scale;
                float value = GUI.HorizontalSlider(Area(x, y + 314, 556, 26), Sensitivity, 0.25f, 2f, GUIStyle.none, thumb);
                Sensitivity = Mathf.Round(value * 20f) / 20f;
                float pos = (Sensitivity - 0.25f) / 1.75f * 538;
                Fill(Area(x, y + 325, 556, 4), Steel);
                Fill(Area(x, y + 325, pos + 9, 4), Amber);
                Fill(Area(x + pos, y + 318, 18, 18), Paper);
                ToggleSprint = Option(x, y + 348, Text("Біг без утримання Shift", "Toggle sprint with Shift"), ToggleSprint);
                ToggleCrouch = Option(x, y + 386, Text("Присідання без утримання Ctrl або C", "Toggle crouch with Ctrl or C"), ToggleCrouch);
                Detailed = Option(x, y + 424, Text("Вища чіткість  ·  до 1920 × 1200", "Sharper image  ·  up to 1920 × 1200"), Detailed);
                LimitTo30 = Option(x, y + 462, Text("Обмежити до 30 кадрів/с", "Limit to 30 FPS"), LimitTo30);
            }
            float row = y + h - 80;
            if (!ended && Button(x, row, 190, Text("Продовжити", "Resume"), true)) Resume?.Invoke();
            if (Button(ended ? x : x + 202, row, ended ? 272 : 171, Text("English", "Українська"), false))
                Ukrainian = !Ukrainian;
            if (Button(x + (ended ? 284 : 385), row, ended ? 272 : 171, Text("Вийти", "Quit"), ended)) Quit?.Invoke();
        }

        private void Binding(float x, float y, string key, string action)
        {
            Write(Area(x, y, 94, 30), key, 16, Amber, TextAnchor.MiddleLeft, true);
            Write(Area(x + 96, y, 178, 30), action, 17, Paper);
        }

        private bool Option(float x, float y, string caption, bool enabled)
        {
            Rect area = Area(x, y, 556, 36);
            if (GUI.Button(area, GUIContent.none, GUIStyle.none)) enabled = !enabled;
            Write(area, caption, 17, area.Contains(Event.current.mousePosition) ? Amber : Paper);
            Fill(Area(x + 514, y + 8, 42, 20), enabled ? Amber : Steel);
            Fill(Area(x + (enabled ? 536 : 517), y + 11, 17, 14), enabled ? Ink : Paper);
            return enabled;
        }

        private bool Button(float x, float y, float w, string caption, bool primary)
        {
            Rect area = Area(x, y, w, 48);
            Color color = primary ? Amber : Steel;
            Fill(area, area.Contains(Event.current.mousePosition) ? Color.Lerp(color, Paper, 0.2f) : color);
            Write(area, caption, 17, primary ? Ink : Paper, TextAnchor.MiddleCenter, true);
            return GUI.Button(area, GUIContent.none, GUIStyle.none);
        }

        // The project mark in prototypes/godot/trident.svg. Brand artwork rights
        // remain reserved under CONTENT_LICENSE.md. Free play prepares the mark at startup.
        private static Texture2D Trident()
        {
            int[] outline = {
                64,11, 71,29, 68,65, 78,76, 84,68, 86,45, 80,52, 81,35, 98,20, 95,74,
                85,85, 90,94, 72,94, 64,115, 56,94, 38,94, 43,85, 33,74, 30,20, 47,35,
                48,52, 42,45, 44,68, 50,76, 60,65, 57,29, 64,11
            };
            int[] inset = { 64,73, 55,85, 61,85, 64,92, 67,85, 73,85, 64,73 };
            var pixels = new Color32[128 * 128];
            foreach (int[] path in new[] { outline, inset })
            {
                for (int i = 0; i < path.Length - 2; i += 2)
                {
                    int x = path[i], y = path[i + 1], dx = path[i + 2] - x, dy = path[i + 3] - y;
                    for (int row = Math.Min(y, y + dy); row < Math.Max(y, y + dy); row++)
                    {
                        int right = Mathf.RoundToInt(x + (row + 0.5f - y) * dx / dy);
                        for (int col = 0; col < right; col++)
                        {
                            int index = (127 - row) * 128 + col;
                            pixels[index] = pixels[index].a == 0 ? new Color32(239, 153, 94, 255) : default;
                        }
                    }
                }
            }
            var icon = new Texture2D(128, 128, TextureFormat.RGBA32, false);
            icon.SetPixels32(pixels);
            icon.Apply(false, true);
            return icon;
        }
    }
}
