using UnityEngine;

namespace Skifia.Prototypes
{
    public sealed partial class IslandDisplay
    {
        static readonly string[][] PartNames = {
            new[] { "Фундамент", "Опора", "Балкон", "Стіна", "Двері", "Перила", "Сходи", "Перекриття", "Дах", "Скриня" },
            new[] { "Foundation", "Pillar", "Balcony", "Wall", "Door", "Railing", "Stairs", "Upper floor", "Roof", "Chest" }
        };
        static readonly string[][] TierNames = {
            new[] { "Гілля", "Деревина", "Камінь", "Листовий метал", "Броня HQM" },
            new[] { "Twig", "Wood", "Stone", "Sheet metal", "Armoured HQM" }
        };

        Texture2D plans;
        string PartName(Part kind) => PartNames[Ukrainian ? 0 : 1][(int)kind];
        string TierName(Grade tier) => TierNames[Ukrainian ? 0 : 1][(int)tier];
        string MaterialName(Grade tier) => tier == Grade.HQM ? "HQM" : TierName(tier == Grade.Twig ? Grade.Wood : tier);

        string SupportHint(Part kind) => kind switch
        {
            Part.Balcony => Text("Опора й настил поруч", "Pillar and adjacent deck"),
            Part.Stairs => Text("Спрямуйте до перекриття", "Face the next upper floor"),
            Part.Floor or Part.Roof => Text("2 стіни чи дверні рами", "2 walls or door frames"),
            Part.Pillar => Text("Підпирає балкон", "Supports a balcony"),
            Part.Foundation => Text("Основа будинку", "Start on bare ground"),
            Part.Chest => Text("Одна скриня на настилі", "One chest on a deck"),
            _ => Text("Потрібен настил", "Requires a deck")
        };

        string BuildReason(BuildError error, Part kind, bool hammer) => error switch
        {
            BuildError.Outside => Text("За межами ділянки", "Outside the plot"),
            BuildError.Occupied => Text("Місце вже зайняте", "Space already occupied"),
            BuildError.Unsupported => SupportHint(kind),
            BuildError.Limit => Text("Досягнуто ліміту споруд", "Building limit reached"),
            BuildError.Dependent => Text("Інші частини втратять опору", "Would remove required support"),
            BuildError.MaxGrade => Text("Найвищий рівень", "Fully upgraded"),
            BuildError.WrongTarget => hammer
                ? Text("Наведіть на частину споруди", "Aim at a built piece")
                : Text("Наведіть на ділянку", "Aim at the plot"),
            BuildError.Shortage => hammer ? Text("Бракує матеріалів", "More materials needed")
                : Text("Візьміть деревину", "Pick up wood"),
            BuildError.Loaded => Text("Спочатку спорожніть скриню", "Empty the chest first"),
            BuildError.Obstructed => Text("Є перешкода", "Clear the obstruction"),
            BuildError.TooFar => Text("Підійдіть ближче", "Move closer"),
            BuildError.SaveFailed => Text("Не вдалося зберегти зміни", "Could not save changes"),
            BuildError.NoRoom => Text("Звільніть місце в інвентарі", "Make room for the refund"),
            _ => hammer ? Text("ЛКМ    Поліпшити", "Left click    Upgrade") : Text("ЛКМ    Збудувати", "Left click    Build")
        };

        (int bearing, int metres, bool uk) lastSite;
        string direction;
        string SiteDirection(BuildSession b)
        {
            var site = (b.Bearing, Mathf.RoundToInt(b.Distance), Ukrainian);
            if (direction == null || lastSite != site)
            {
                lastSite = site;
                direction = Text("Ділянка", "Plot") + $" {b.Bearing:000}° · {lastSite.metres} " + Text("м", "m");
            }
            return direction;
        }

        (bool uk, bool hammer, Part kind, Grade tier, int turn, int support, int stock) lastReadout;
        string planDetail, strengthLabel, priceLabel, stockLabel;
        bool missing;

        // Reuse the same readout for the wheel and both tools between changes.
        void Readout(BuildSession b, InventoryState items, Part kind, Grade tier, bool hammer)
        {
            bool maxed = tier == Grade.HQM;
            Grade next = hammer && !maxed ? tier + 1 : tier;
            int stock = maxed ? 0 : items.Stock(next);
            var key = (Ukrainian, hammer, kind, tier, b.Turn, b.Support, stock);
            if (planDetail != null && key == lastReadout) return;
            lastReadout = key;
            planDetail = hammer ? TierName(tier) + (maxed ? "" : " → " + MaterialName(next))
                : TierName(tier) + "    /    " + Points[Ukrainian ? 0 : 1][b.Turn * 2] + $"   {b.Turn * 90}°";
            strengthLabel = b.Support + "%";
            if (maxed) return;
            int cost = InventoryState.Cost(kind, next);
            missing = stock < cost;
            priceLabel = MaterialName(next) + "  × " + cost;
            stockLabel = missing ? Text("Бракує ", "Missing ") + (cost - stock)
                : Text("У вас ", "Owned ") + stock;
        }

        // Leave the compass, lighting hint and belt clear even at 780 × 600 logical units.
        private void Construction(BuildSession b, InventoryState items)
        {
            if (Event.current.type != EventType.Repaint) return;
            if (b.Radial)
            {
                DrawWheel(b, items);
                return;
            }
            float x = Mathf.Max(width - 304, width * .5f + 110);
            const float y = 22;
            if (!b.Enabled)
            {
                bool interacting = b.OnChest || b.OnDoor;
                string hint = b.OnChest ? Text("E   Відкрити скриню", "E   Open chest")
                    : b.OnDoor ? (b.Target?.Open == true ? Text("E   Зачинити двері", "E   Close door") : Text("E   Відчинити двері", "E   Open door"))
                    : Text("B   Будувати", "B   Build");
                if (b.OnDoor && b.Error == BuildError.Obstructed)
                    hint = Text("Відійдіть від дверей", "Step clear of the door");
                else if (b.OnDoor && b.Error == BuildError.SaveFailed)
                    hint = BuildReason(b.Error, Part.Door, false);
                Fill(Area(x, y, 276, 36), Shade);
                Write(Area(x + 12, y, 252, 36), hint, 15, Amber, interacting ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft, true);
                if (!interacting) Write(Area(x + 116, y, 148, 36), SiteDirection(b), 14, Paper, TextAnchor.MiddleRight);
                return;
            }

            bool hammer = b.Hammer;
            Piece? target = b.Target;
            bool show = !hammer || target.HasValue;
            Part kind = hammer ? target.GetValueOrDefault().Kind : b.Choice;
            Grade tier = hammer ? target.GetValueOrDefault().Tier : Grade.Twig;
            bool valid = b.Error == BuildError.None;
            Fill(Area(x, y, 276, 204), Cell);
            Fill(Area(x, y, 276, 3), b.Pulse ? Mint : Amber);
            x += 14;
            Write(Area(x, y + 9, 100, 20), hammer ? Text("МОЛОТОК", "HAMMER") : Text("ПЛАН", "PLAN"), 13, Amber, TextAnchor.MiddleLeft, true);
            Write(Area(x + 88, y + 9, 160, 20), SiteDirection(b), 14, Quiet, TextAnchor.MiddleRight);

            if (show)
            {
                Readout(b, items, kind, tier, hammer);
                PartIcon(kind, x + 22, y + 55, 42, Paper);
                Write(Area(x + 55, y + 30, 193, 26), PartName(kind), 20, Paper, TextAnchor.MiddleLeft, true);
                Write(Area(x + 55, y + 55, 193, 20), planDetail, 14, Quiet);
                Write(Area(x, y + 80, 183, 22), Text("Стійкість", "Stability"), 15, Paper);
                Write(Area(x + 180, y + 80, 68, 22), strengthLabel, 15, Paper, TextAnchor.MiddleRight, true);
                Fill(Area(x, y + 104, 248, 3), Steel);
                if (b.Support > 0) Fill(Area(x, y + 104, 248 * b.Support / 100f, 3), Mint);
                if (tier != Grade.HQM)
                {
                    Write(Area(x, y + 110, 154, 24), priceLabel, 15, Paper);
                    Write(Area(x + 154, y + 110, 94, 24), stockLabel, 15, missing ? Amber : Mint, TextAnchor.MiddleRight, true);
                }
            }
            else
            {
                Write(Area(x, y + 32, 248, 92),
                    Text("Виберіть частину споруди,\nщоб побачити її стійкість\nі ціну поліпшення.",
                        "Point at a building piece\nto see its stability and\nthe cost of upgrading."), 16, Paper);
            }

            string message = BuildReason(b.Error, kind, hammer);
            if (valid && !show) message = BuildReason(BuildError.WrongTarget, kind, hammer);
            Fill(Area(x - 14, y + 136, 276, 28), Ink);
            Write(Area(x, y + 136, 248, 28), message, 15, valid ? Mint : Amber, TextAnchor.MiddleCenter, true);
            Write(Area(x, y + 165, 248, 36), hammer
                ? Text("X   Розібрати    ·    V   План", "X   Dismantle    ·    V   Plan")
                : Text("R   Обернути    ·    V   Молоток", "R   Rotate    ·    V   Hammer"), 15, Quiet, TextAnchor.MiddleCenter);
            Fill(Area(x - 14, y + 205, 276, 32), Shade);
            Write(Area(x, y + 205, 248, 32), Text("ПКМ   Деталі    ·    B   Сховати", "Right click   Parts    ·    B   Stow"),
                15, Paper, TextAnchor.MiddleCenter);
        }

        // Hover is computed from the screen centre by BuildSession. Never use
        // individual IMGUI controls here: their rectangular hit areas overlap.
        void DrawWheel(BuildSession b, InventoryState items)
        {
            float cx = width * .5f, cy = height * .5f;
            float radius = Mathf.Min(320f, cy - 54f);
            int focus = b.Hover >= 0 ? b.Hover : (int)b.Choice;
            Part kind = (Part)focus;
            Readout(b, items, kind, Grade.Twig, false);
            Fill(Area(0, 0, width, height), Shade);
            Write(Area(cx - 220, cy - radius - 47, 440, 34), Text("ПЛАН БУДІВНИЦТВА", "BUILDING PLAN"), 17, Paper, TextAnchor.MiddleCenter, true);

            // Rotate only the wedge. Symbols and captions stay upright.
            var saved = GUI.matrix;
            var pivot = new Vector2(cx * scale, cy * scale);
            var wedge = new Rect(pivot.x - .32f * radius * scale, pivot.y - 1.015f * radius * scale,
                .64f * radius * scale, .57f * radius * scale);
            try
            {
                for (int i = 0; i < 10; i++)
                {
                    GUI.matrix = saved;
                    GUIUtility.RotateAroundPivot(i * 36, pivot);
                    Stamp(wedge, 0, 0, 256, 228, i == focus ? Amber : Ink);
                }
            }
            finally { GUI.matrix = saved; }

            bool compact = radius < 280;
            for (int i = 0; i < 10; i++)
            {
                float angle = i * 36 * Mathf.Deg2Rad;
                float x = cx + Mathf.Sin(angle) * radius * .75f;
                float y = cy - Mathf.Cos(angle) * radius * .75f;
                Part part = (Part)i;
                var ink = i == focus ? Ink : Paper;
                PartIcon(part, x, y - 12, compact ? 35 : 44, ink);
                Write(Area(x - 57, y + 9, 114, 23), PartName(part), compact ? 14 : 16, ink, TextAnchor.MiddleCenter, i == focus);
                if (b.Choice == part) Fill(Area(x - 10, y + 35, 20, 3), i == focus ? Ink : Amber);
            }
            float core = radius * .94f;
            Stamp(Area(cx - core / 2, cy - core / 2, core, core), 256, 0, 256, 256, Cell);
            if (mark == null) mark = Trident();
            GUI.DrawTexture(Area(cx - 19, cy - 91, 38, 38), mark);
            Write(Area(cx - 100, cy - 53, 200, 32), PartName(kind), 21, Paper, TextAnchor.MiddleCenter, true);
            Write(Area(cx - 107, cy - 21, 214, 23), b.Hover < 0
                ? Text("Наведіть на деталь", "Point at a piece") : SupportHint(kind), 14, Quiet, TextAnchor.MiddleCenter);
            Fill(Area(cx - 74, cy + 12, 148, 1), Steel);
            Write(Area(cx - 98, cy + 19, 196, 23), priceLabel, 16, Paper, TextAnchor.MiddleCenter, true);
            Write(Area(cx - 98, cy + 43, 196, 24), stockLabel, 15, missing ? Amber : Mint, TextAnchor.MiddleCenter);
            Write(Area(cx - 280, cy + radius + 8, 560, 32),
                Text("ЛКМ   Вибрати     ·     ПКМ або Esc   Закрити", "Left click   Choose     ·     Right click or Esc   Close"),
                16, Paper, TextAnchor.MiddleCenter);
        }

        void PartIcon(Part part, float cx, float cy, float size, Color ink) =>
            Stamp(Area(cx - size * .5f, cy - size * .5f, size, size),
                (int)part % 5 * 96, 260 + (int)part / 5 * 96, 96, 96, ink);

        internal void PrepareBuildDisplay()
        {
            if (!plans) plans = PlanSymbols();
        }

        void Stamp(Rect destination, int x, int y, int w, int h, Color tint)
        {
            Color old = GUI.color;
            GUI.color = tint;
            GUI.DrawTextureWithTexCoords(destination, plans, new Rect(x / 512f, (512 - y - h) / 512f, w / 512f, h / 512f));
            GUI.color = old;
        }

        public void DisposeBuildDisplay()
        {
            if (plans) Object.Destroy(plans);
        }

        // A single 1 MiB mask shared by both tools. The top row holds a
        // 36-degree sector and centre disk. The rest is drawn on a 24-unit grid.
        static Texture2D PlanSymbols()
        {
            var pixels = new Color32[512 * 512];
            void InkAt(int x, int y, float coverage)
            {
                int i = (511 - y) * 512 + x;
                byte alpha = (byte)Mathf.RoundToInt(255 * Mathf.Clamp01(coverage));
                if (alpha > pixels[i].a) pixels[i] = new Color32(255, 255, 255, alpha);
            }
            float edge = Mathf.Tan(Mathf.PI / 10);
            for (int y = 0; y < 256; y++)
            for (int x = 0; x < 256; x++)
            {
                float u = x - 127.5f, v = y - 127.5f;
                InkAt(x + 256, y, 126f - Mathf.Sqrt(u * u + v * v));
                if (y >= 228) continue;
                v = 405.5f - y;
                float distance = Mathf.Sqrt(u * u + v * v);
                float side = edge * v - Mathf.Abs(u) - 2.5f;
                InkAt(x, y, Mathf.Min(side, Mathf.Min(400 - distance, distance - 193)));
            }

            // Round-ended strokes are baked once rather than redrawn per frame.
            void Line(Part part, int x0, int y0, int x1, int y1)
            {
                int left = (int)part % 5 * 96, top = 260 + (int)part / 5 * 96;
                Vector2 a = new Vector2(x0, y0) * 4, d = new Vector2(x1 - x0, y1 - y0) * 4;
                for (int y = Mathf.Min(y0, y1) * 4 - 4; y < Mathf.Max(y0, y1) * 4 + 4; y++)
                for (int x = Mathf.Min(x0, x1) * 4 - 4; x < Mathf.Max(x0, x1) * 4 + 4; x++)
                {
                    Vector2 offset = new Vector2(x + .5f, y + .5f) - a;
                    float t = Mathf.Clamp01(Vector2.Dot(offset, d) / d.sqrMagnitude);
                    InkAt(left + x, top + y, 3.5f - (offset - d * t).magnitude);
                }
            }
            void Path(Part part, params int[] points)
            {
                for (int i = 2; i < points.Length; i += 2)
                    Line(part, points[i - 2], points[i - 1], points[i], points[i + 1]);
            }
            Path(Part.Foundation, 2,10, 12,5, 22,10, 12,15, 2,10, 2,14, 12,19, 22,14, 22,10);
            Line(Part.Foundation, 12,15, 12,19);
            Path(Part.Pillar, 9,5, 9,19, 15,19, 15,5, 9,5);
            Line(Part.Pillar, 6,2, 18,2);
            Line(Part.Pillar, 6,22, 18,22);
            Path(Part.Balcony, 3,3, 3,21, 3,13, 21,13, 21,10, 3,10);
            Path(Part.Balcony, 4,19, 11,13, 18,19, 18,13);
            Path(Part.Wall, 2,5, 22,5, 22,19, 2,19, 2,5);
            Line(Part.Wall, 2,12, 22,12);
            Line(Part.Wall, 10,5, 10,12);
            Line(Part.Wall, 15,12, 15,19);
            Path(Part.Door, 5,21, 5,3, 19,3, 19,21);
            Path(Part.Door, 8,21, 8,6, 16,6, 16,21);
            Line(Part.Door, 13,13, 14,13);
            Line(Part.Rail, 2,7, 22,7);
            Line(Part.Rail, 2,18, 22,18);
            for (int i = 4; i <= 20; i += 4) Line(Part.Rail, i,7, i,18);
            Path(Part.Stairs, 2,20, 6,20, 6,16, 10,16, 10,12, 14,12, 14,8, 18,8, 18,4, 22,4);
            Line(Part.Stairs, 11,21, 22,10);
            Path(Part.Floor, 3,20, 3,6, 21,6, 21,20);
            Line(Part.Floor, 3,10, 21,10);
            Line(Part.Floor, 7,6, 7,10);
            Line(Part.Floor, 12,6, 12,10);
            Line(Part.Floor, 17,6, 17,10);
            Path(Part.Roof, 2,15, 12,5, 22,15, 22,19, 12,9, 2,19, 2,15);
            Path(Part.Chest, 3,7, 6,4, 18,4, 21,7, 21,20, 3,20, 3,7);
            Line(Part.Chest, 3,10, 21,10);
            Path(Part.Chest, 10,10, 10,13, 14,13, 14,10);
            var atlas = new Texture2D(512, 512, TextureFormat.RGBA32, false) { name = "Plan symbols", wrapMode = TextureWrapMode.Clamp };
            atlas.SetPixels32(pixels);
            atlas.Apply(false, true);
            return atlas;
        }
    }
}
