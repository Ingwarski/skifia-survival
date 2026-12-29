using System;
using UnityEngine;

namespace Skifia.Prototypes
{
    // Original cut-paper studies for the trial. Coordinates run down from the top
    // left. Paint at twice the design size, then let the GPU sample it.
    public sealed class InventoryArt : IDisposable
    {
        readonly Texture2D[] icons = new Texture2D[(int)ItemId.Fitting + 1];
        Texture2D portrait;
        Canvas body;
        int worn = -1;

        // One scratch buffer for all fixed icons. Upload copies the pixels
        // before the next clear. Only the portrait changes with equipment.
        internal void Prepare(InventoryState items)
        {
            Canvas scratch = null;
            for (int i = 1; i < icons.Length; i++)
            {
                if (icons[i] != null) continue;
                if (scratch == null) scratch = new Canvas(64, 64);
                else scratch.Clear();
                icons[i] = Paint((ItemId)i, scratch);
            }
            Survivor(items);
        }

        internal bool Prepared
        {
            get
            {
                for (int i = 1; i < icons.Length; i++) if (icons[i] == null) return false;
                return portrait != null;
            }
        }

        public Texture2D Icon(ItemId id)
        {
            int index = (int)id;
            if (id == ItemId.Empty || (uint)index >= icons.Length) return null;
            if (icons[index] == null) icons[index] = Paint(id, new Canvas(64, 64));
            return icons[index];
        }

        static Texture2D Paint(ItemId id, Canvas c)
        {
            switch (id)
            {
                case ItemId.StoneTool: Hatchet(c); break;
                case ItemId.Torch: Torch(c); break;
                case ItemId.Wood: Wood(c); break;
                case ItemId.Stone: Stone(c); break;
                case ItemId.Cloth: Cloth(c); break;
                case ItemId.Scrap: Scrap(c); break;
                case ItemId.Cap: Cap(c); break;
                case ItemId.Mask: Mask(c); break;
                case ItemId.Jacket: Jacket(c); break;
                case ItemId.Gloves: Gloves(c); break;
                case ItemId.Trousers: Trousers(c); break;
                case ItemId.Boots: Boots(c); break;
                case ItemId.Pack: Pack(c); break;
                case ItemId.Fitting: Fitting(c); break;
            }
            return c.Upload(null, false);
        }

        public Texture2D Survivor(InventoryState items)
        {
            int gear = 0;
            for (int i = InventoryState.Gear; i < InventoryState.Bag; i++)
                if (items.Item(i) != ItemId.Empty) gear |= 1 << (i - InventoryState.Gear);
            if (gear == worn && portrait != null) return portrait;
            body ??= new Canvas(128, 256);
            body.Clear();
            Figure(body, gear);
            portrait = body.Upload(portrait, true);
            worn = gear;
            return portrait;
        }

        public void Dispose()
        {
            foreach (var icon in icons) Release(icon);
            Array.Clear(icons, 0, icons.Length);
            Release(portrait);
            portrait = null;
            body = null;
            worn = -1;
        }

        internal static void Release(Texture2D image)
        {
            if (image == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(image);
            else UnityEngine.Object.DestroyImmediate(image);
        }

        // Scanline painter. All primitives share a small intersection buffer.
        // The slight falloff within each facet keeps folds readable at hotbar size.
        sealed class Canvas
        {
            readonly int width, height;
            readonly Color32[] pixels;
            readonly int[] cuts = new int[32];
            public bool Mirror;

            public Canvas(int w, int h)
            {
                width = w * 2;
                height = h * 2;
                pixels = new Color32[width * height];
            }

            public void Clear()
            {
                Array.Clear(pixels, 0, pixels.Length);
                Mirror = false;
            }

            public Texture2D Upload(Texture2D image, bool editable)
            {
                if (image == null)
                    image = new Texture2D(width, height, TextureFormat.RGBA32, true)
                    {
                        wrapMode = TextureWrapMode.Clamp,
                        filterMode = FilterMode.Trilinear,
                        hideFlags = HideFlags.HideAndDontSave
                    };
                image.SetPixels32(pixels);
                image.Apply(true, !editable);
                return image;
            }

            void Span(int y, int left, int right, int rgb, int light)
            {
                if (Mirror) (left, right) = (width - right, width - left);
                int start = (height - y - 1) * width;
                var color = new Color32((byte)Math.Min(255, (rgb >> 16) * light >> 8),
                    (byte)Math.Min(255, ((rgb >> 8) & 255) * light >> 8),
                    (byte)Math.Min(255, (rgb & 255) * light >> 8), 255);
                for (int x = left; x < right; x++) pixels[start + x] = color;
            }

            public void Oval(int rgb, int x, int y, int rx, int ry)
            {
                for (int row = -2 * ry; row < 2 * ry; row++)
                {
                    double v = (row + .5) / (2 * ry);
                    int r = (int)(2 * rx * Math.Sqrt(1 - v * v) + .5);
                    Span(2 * y + row, 2 * x - r, 2 * x + r, rgb, 256 - (int)(v * 32));
                }
            }

            public void Poly(int rgb, params int[] p)
            {
                int top = height, bottom = 0;
                for (int i = 1; i < p.Length; i += 2)
                {
                    top = Math.Min(top, 2 * p[i]);
                    bottom = Math.Max(bottom, 2 * p[i]);
                }
                for (int y = top; y < bottom; y++)
                {
                    int n = 0;
                    for (int i = 0, j = p.Length - 2; i < p.Length; j = i, i += 2)
                    {
                        int a = 2 * p[j + 1], b = 2 * p[i + 1];
                        if ((a > y) == (b > y)) continue;
                        int x = 2 * p[j] + (int)Math.Round((y + .5 - a) * 2 * (p[i] - p[j]) / (b - a));
                        int k = n++;
                        while (k > 0 && cuts[k - 1] > x)
                        {
                            cuts[k] = cuts[k - 1];
                            k--;
                        }
                        cuts[k] = x;
                    }
                    int light = 278 - 44 * (y - top) / (bottom - top);
                    for (int k = 0; k < n; k += 2) Span(y, cuts[k], cuts[k + 1], rgb, light);
                }
            }
        }

        const int Deep = 0x343a38, Cord = 0xe0bf86, Hide = 0x995d39, Brass = 0xdfa45a;
        const int Pine = 0x667868, Moss = 0x98a68a, Slate = 0x627580, Ice = 0xb5c2bf;

        // The two flared brass sockets and steel band also identify the
        // fittings on the press and the loose item after a death.
        static void Fitting(Canvas c)
        {
            c.Oval(0x86502a, 45,23, 14,18);
            c.Oval(Brass, 41,25, 14,18);
            c.Poly(Cord, 31,12, 38,6, 47,5, 54,9, 42,10);
            c.Poly(0x8f5429, 14,24, 37,11, 49,20, 48,36, 25,52);
            c.Poly(Brass, 14,24, 37,11, 45,15, 50,26, 24,42);
            c.Poly(0xffdf90, 19,24, 40,12, 43,14, 22,28);
            c.Oval(Slate, 36,29, 12,16);
            c.Oval(Ice, 32,31, 12,16);
            c.Poly(0xf6f2d9, 26,17, 32,13, 40,14, 44,17, 37,21);
            c.Oval(Brass, 29,33, 11,15);
            c.Oval(0x9a5d32, 25,37, 15,18);
            c.Poly(0xf7c777, 10,24, 19,19, 28,19, 35,23, 30,27, 21,23);
            c.Oval(0xf4c879, 20,40, 15,18);
            c.Oval(0x714222, 20,40, 11,14);
            c.Oval(0x302b29, 22,39, 9,12);
            c.Poly(0xffebb2, 6,35, 10,26, 18,22, 23,22, 13,28);
        }

        static void Hatchet(Canvas c)
        {
            c.Poly(0x754832, 6,55, 24,36, 42,9, 48,13, 33,37, 12,60, 7,59);
            c.Poly(0xc88953, 6,55, 24,36, 42,9, 45,11, 29,36, 9,58);
            c.Poly(Cord, 9,53, 23,37, 18,45);
            c.Poly(Deep, 22,8, 34,6, 47,16, 60,29, 58,38, 50,43, 39,34, 19,18);
            c.Poly(0x85979b, 22,8, 34,6, 49,18, 60,29, 52,34, 38,29, 19,16);
            c.Poly(0xc8ccc3, 22,8, 34,6, 47,16, 32,11, 19,16);
            c.Poly(0x536469, 45,20, 56,24, 49,28, 50,36, 40,30);
            c.Poly(Ice, 49,36, 56,31, 60,27, 58,37, 50,43);
            c.Poly(0xece4d4, 50,42, 57,35, 60,27, 58,37);
            for (int i = 0; i < 3; i++)
            {
                int x = 26 + i * 4, y = 21 + i * 3;
                c.Poly(0x694935, x,y, x+10,y-13, x+14,y-10, x+4,y+4);
                c.Poly(Cord, x,y, x+10,y-13, x+12,y-11, x+2,y+2);
            }
            c.Poly(0xb88454, 29,14, 46,19, 44,23, 27,17);
        }

        static void Torch(Canvas c)
        {
            c.Poly(0x845136, 13,58, 31,26, 40,31, 19,61);
            c.Poly(0xe1a665, 13,58, 31,26, 35,29, 16,59);
            c.Poly(0xdb5125, 30,32, 26,21, 33,24, 32,12, 40,16, 47,3, 50,15, 57,11, 54,27, 43,36);
            c.Poly(0xff9d35, 32,29, 33,20, 38,23, 42,13, 47,8, 45,21, 53,18, 49,28, 41,34);
            c.Poly(0xffef9a, 33,30, 41,20, 40,27, 47,23, 42,34);
            c.Poly(Deep, 28,26, 45,34, 36,43, 25,37);
            for (int i = 0; i < 3; i++)
                c.Poly(i == 0 ? Brass : Cord, 28-i*2,26+i*4, 45-i*3,33+i*4,
                    43-i*3,36+i*4, 27-i*2,28+i*4);
            c.Oval(Brass, 28,13, 1,2);
            c.Oval(0xffcd69, 38,6, 1,2);
        }

        static void Wood(Canvas c)
        {
            void Log(int x, int y)
            {
                c.Poly(0x694736, x-5,y-7, x+26,y-22, x+33,y-19, x+36,y-9, x+5,y+8);
                c.Poly(0xb57748, x-6,y-7, x+26,y-22, x+32,y-20, x+33,y-16, x+3,y);
                c.Poly(0xe2a765, x-5,y-7, x+26,y-22, x+27,y-20, x,y-5);
                c.Poly(0x845436, x+5,y-8, x+24,y-17, x+20,y-13);
                c.Poly(0xd69a5f, x+7,y+3, x+34,y-12, x+29,y-8);
                c.Oval(0x73492e, x,y, 9,9);
                c.Oval(Cord, x,y, 8,8);
                c.Oval(0xa46940, x,y, 5,6);
                c.Oval(0xf0bd7e, x,y, 4,5);
                c.Poly(0x75452d, x-7,y-5, x,y, x-7,y-2);
            }
            Log(13,37);
            Log(24,47);
            Log(23,30);
        }

        static void Stone(Canvas c)
        {
            c.Poly(0x57605f, 4,38, 13,22, 29,12, 46,16, 58,30, 60,44, 44,53, 20,51, 7,46);
            c.Poly(0xa2aaa5, 4,38, 13,22, 29,12, 46,16, 53,24, 34,32, 18,43);
            c.Poly(0xd0cdbd, 13,22, 29,12, 46,16, 34,18, 29,24);
            c.Poly(0x858d8a, 4,38, 13,22, 21,25, 18,33, 21,44, 7,46);
            c.Poly(0xc0c5bc, 21,25, 36,21, 32,28, 18,33);
            c.Poly(0x788587, 18,43, 34,32, 46,16, 43,36, 37,45);
            c.Poly(0x424e53, 43,36, 57,30, 60,44, 44,53, 37,45);
            c.Poly(0x969d97, 44,29, 46,16, 57,30, 49,24);
            c.Poly(Ice, 18,43, 34,32, 26,40);
            c.Poly(0x394444, 29,24, 40,19, 34,23, 35,26);
        }

        static void Cloth(Canvas c)
        {
            c.Poly(0xaa8e70, 6,27, 38,12, 59,30, 57,45, 27,54, 5,39);
            c.Poly(0xe3d3af, 5,32, 27,44, 58,35, 55,40, 27,51, 5,38);
            c.Poly(0x877968, 9,35, 26,45, 55,38, 26,48);
            c.Poly(0xc5ad89, 6,26, 35,11, 58,25, 57,34, 27,44, 6,33);
            c.Poly(0xf2e4c8, 6,26, 35,11, 58,25, 27,36);
            c.Poly(0xa19b83, 11,23, 33,34, 32,43, 29,44, 29,35, 8,25);
            c.Poly(0x9b866f, 14,32, 28,38, 51,32, 28,41);
            c.Poly(0xd4bc98, 29,14, 32,12, 53,27, 53,35, 49,36, 50,28);
            c.Poly(0xeadaaf, 35,40, 55,33, 51,36);
        }

        static void Scrap(Canvas c)
        {
            c.Poly(0x753e2c, 4,39, 20,19, 26,23, 46,12, 57,25, 54,37, 30,55, 11,49);
            c.Poly(0xce7040, 4,39, 20,19, 26,23, 46,12, 51,18, 22,43);
            c.Poly(0xeca15a, 4,39, 20,19, 26,23, 19,23, 12,36);
            c.Poly(Slate, 9,12, 19,8, 53,44, 47,50, 40,49);
            c.Poly(Ice, 9,12, 19,8, 53,44, 44,46);
            c.Poly(0x79523c, 36,19, 46,18, 55,26, 51,38, 44,41, 32,35, 30,24);
            c.Poly(Brass, 36,18, 46,16, 55,23, 51,34, 44,37, 32,31, 30,22);
            c.Oval(0x754935, 42,26, 7,7);
            c.Oval(Deep, 42,27, 6,5);
            c.Oval(Deep, 18,15, 3,3);
            c.Oval(Deep, 44,41, 3,2);
            c.Poly(0x8b9994, 11,43, 32,28, 37,33, 30,41, 17,51);
            c.Poly(0xe3d6bc, 11,43, 32,28, 34,30, 12,46);
        }

        static void Cap(Canvas c)
        {
            c.Oval(0xb15938, 32,32, 22,22);
            c.Oval(0xd4774b, 28,29, 16,18);
            for (int x = 13; x < 52; x += 5)
                c.Poly(0x994b33, x,35, 28+(x-28)/2,14, x+2,35);
            c.Poly(0x69392a, 8,36, 28,30, 55,31, 57,45, 31,47, 10,53);
            c.Poly(0xcb7147, 8,36, 28,31, 53,31, 55,43, 31,44, 10,50);
            c.Poly(0xf1a366, 8,36, 28,30, 54,30, 27,33, 8,38);
            c.Poly(0xe0bf91, 34,34, 45,33, 46,41, 35,42);
            c.Poly(Hide, 37,39, 39,35, 42,39);
        }

        static void Mask(Canvas c)
        {
            c.Poly(Ice, 6,15, 24,19, 21,24, 9,19, 11,32, 24,34, 22,39, 6,35);
            c.Poly(Ice, 58,15, 40,19, 43,24, 55,19, 53,32, 40,34, 42,39, 58,35);
            c.Poly(Slate, 13,21, 32,10, 51,21, 46,43, 32,55, 18,43);
            c.Poly(0x9cacac, 13,21, 32,10, 32,26, 20,35);
            c.Poly(Deep, 20,35, 32,26, 50,23, 46,43, 32,55, 18,43);
            c.Oval(Brass, 32,36, 12,12);
            c.Oval(Deep, 32,36, 10,10);
            for (int y = 31; y <= 40; y += 4)
                c.Poly(Ice, 25,y, 39,y, 39,y+2, 25,y+2);
        }

        static void Jacket(Canvas c)
        {
            for (int side = 0; side < 2; side++)
            {
                c.Mirror = side == 1;
                c.Poly(side == 0 ? Moss : Pine, 32,14, 23,8, 12,14, 6,25, 3,49, 12,52,
                    18,30, 17,56, 32,58);
                c.Poly(0x45584f, 12,52, 16,25, 20,21, 20,52, 32,55, 32,58, 17,56, 18,30);
                c.Poly(0xbbbea2, 7,25, 12,14, 23,8, 14,16);
                c.Poly(0x4d5b4d, 21,24, 29,24, 29,33, 25,35, 21,33);
                c.Poly(Moss, 21,24, 29,24, 29,27, 21,28);
                c.Poly(0xa5af8d, 21,9, 23,5, 32,14, 32,22);
                c.Poly(Deep, 3,46, 13,48, 12,52, 3,50);
                c.Poly(0x3d4a42, 20,45, 27,41, 21,48);
            }
            c.Mirror = false;
            c.Poly(Cord, 31,15, 33,15, 33,57, 31,57);
            c.Poly(Brass, 31,18, 35,18, 35,24, 31,24);
        }

        static void Gloves(Canvas c)
        {
            for (int side = 0; side < 2; side++)
            {
                c.Mirror = side == 1;
                c.Poly(Hide, 8,18, 24,15, 27,31, 29,23, 31,26, 30,37, 26,44, 27,55, 11,57, 10,42, 6,31);
                for (int i = 0; i < 4; i++)
                {
                    int x = 7 + i * 5, y = 8 + (i-2)*(i-2)*2;
                    c.Poly(0xc48352, x-2,y+2, x,y, x+2,y+1, x+4,30, x,31);
                    c.Poly(Cord, x-2,y+2, x,y, x,22);
                }
                c.Poly(0x623e2c, 9,31, 25,29, 24,38, 12,41);
                c.Poly(0xbf7d4c, 9,31, 24,29, 23,33, 11,35);
                c.Poly(Deep, 10,44, 26,42, 27,50, 11,52);
                c.Poly(Brass, 13,45, 19,44, 19,48, 13,49);
            }
            c.Mirror = false;
        }

        static void Trousers(Canvas c)
        {
            for (int side = 0; side < 2; side++)
            {
                c.Mirror = side == 1;
                c.Poly(side == 0 ? 0x86969c : Slate, 32,6, 16,6, 11,34, 10,57, 23,59, 32,26);
                c.Poly(0x42545f, 32,26, 23,59, 20,58, 24,37, 18,36, 25,32, 29,18);
                c.Poly(Ice, 16,9, 24,12, 14,19);
                c.Poly(0x465965, 12,21, 22,23, 21,32, 10,31);
                c.Poly(0xa6b2b3, 11,21, 23,22, 22,26, 11,25);
                c.Poly(Deep, 16,6, 32,6, 32,11, 16,11);
                c.Poly(0x485a61, 11,48, 21,45, 16,49, 23,52);
            }
            c.Mirror = false;
            c.Poly(Brass, 28,6, 36,6, 36,11, 28,11);
        }

        static void Boots(Canvas c)
        {
            void Boot(int x, int y)
            {
                c.Poly(Deep, x,y+6, x+3,y-3, x+18,y-10, x+20,y-27, x+38,y-27, x+38,y+6, x+28,y+6,
                    x+24,y+4, x+19,y+8, x+5,y+8);
                c.Poly(0xb4764d, x,y+2, x+3,y-3, x+16,y-9, x+20,y-25, x+37,y-25, x+35,y+1, x+22,y, x+16,y+4);
                c.Poly(0x78513c, x+26,y-21, x+36,y-23, x+35,y+1, x+23,y-1, x+19,y-6);
                c.Poly(Cord, x+2,y-2, x+14,y-9, x+20,y-4, x+13,y-6);
                c.Poly(0x57504a, x+18,y-27, x+38,y-27, x+38,y-20, x+18,y-20);
                for (int i = 0; i < 3; i++)
                    c.Poly(Cord, x+16+i,y-10-i*4, x+25+i,y-8-i*4, x+23+i,y-6-i*4, x+15+i,y-8-i*4);
            }
            Boot(21,35);
            Boot(5,49);
        }

        static void Pack(Canvas c)
        {
            c.Oval(Cord, 32,11, 9,7);
            c.Oval(Deep, 32,11, 6,5);
            c.Poly(0x845132, 8,29, 14,26, 17,15, 48,15, 51,27, 57,30, 57,51, 46,55, 32,59, 8,54);
            c.Poly(0xc89052, 15,20, 49,20, 48,54, 33,57, 16,54);
            c.Poly(0x76523a, 14,16, 22,10, 44,10, 51,17, 49,32, 32,36, 14,32);
            c.Poly(0xe1ab66, 14,16, 22,10, 44,10, 51,17, 48,28, 32,32, 15,28);
            c.Poly(Cord, 14,16, 22,10, 44,10, 21,14);
            c.Poly(Hide, 21,38, 43,38, 43,52, 21,52);
            c.Poly(Brass, 20,37, 44,37, 44,42, 32,44, 20,42);
            for (int x = 20; x <= 40; x += 20)
            {
                c.Poly(Deep, x,12, x+5,12, x+5,35, x,35);
                c.Poly(Ice, x-1,24, x+6,24, x+6,28, x-1,28);
            }
        }

        // One clothed base figure. A rucksack goes behind the shoulders, its
        // straps over the shirt or jacket. Cuffs overlap the wrists and ankles.
        static void Figure(Canvas c, int gear)
        {
            bool cap = (gear & 1) != 0, mask = (gear & 2) != 0, jacket = (gear & 4) != 0;
            bool gloves = (gear & 8) != 0, cargo = (gear & 16) != 0, boots = (gear & 32) != 0;
            bool pack = (gear & 64) != 0;
            const int skin = 0xd1a781, shade = 0x926c58;
            if (pack)
            {
                c.Poly(0xb9824a, 27,94, 26,47, 38,37, 90,37, 102,47, 101,94);
                c.Poly(Cord, 26,48, 38,37, 90,37, 42,41);
            }
            c.Poly(shade, 56,31, 72,31, 74,44, 84,48, 64,64, 44,48, 54,44);
            c.Poly(skin, 57,35, 68,39, 64,57, 49,46, 55,43);
            for (int side = 0; side < 2; side++)
            {
                c.Mirror = side == 1;
                bool lit = side == 0;
                int arm = lit ? skin : 0xae846a;
                int leg = cargo ? (lit ? 0x8fa1a5 : Slate) : (lit ? 0xb6af98 : 0x8f8c7c);
                int top = jacket ? (lit ? Moss : Pine) : (lit ? 0xe2dac4 : 0xbcb8ac);

                c.Poly(arm, 37,67, 23,69, 19,92, 15,103, 11,127, 21,129, 30,103);
                c.Poly(shade, 19,94, 31,83, 24,108, 16,127, 22,98);
                c.Poly(gloves ? Hide : arm, 12,122, 21,125, 23,137, 20,141, 18,136, 17,147,
                    11,145, 8,136);
                if (gloves)
                {
                    c.Poly(Deep, 11,120, 23,123, 21,130, 10,127);
                    c.Poly(Brass, 10,131, 19,134, 17,138, 10,136);
                }

                c.Poly(leg, 64,107, 39,107, 35,132, 35,166, 31,180, 33,188, 30,197, 34,232,
                    50,232, 53,211, 54,192, 57,175, 64,141);
                c.Poly(cargo ? 0x465e69 : 0x706f64, 64,129, 58,140, 51,174, 39,180, 51,181,
                    44,190, 53,188, 48,222, 38,227, 50,230, 57,175, 64,141);
                c.Poly(cargo ? Ice : 0xd7d0b7, 39,123, 47,126, 36,156);
                c.Poly(cargo ? Slate : 0x858373, 34,188, 49,184, 38,190, 46,198);
                if (cargo)
                {
                    c.Poly(0x435a61, 34,140, 49,142, 46,161, 32,158);
                    c.Poly(Slate, 34,141, 48,143, 45,158, 32,156);
                    c.Poly(Ice, 33,139, 49,141, 48,146, 32,145);
                }
                c.Poly(boots ? Hide : 0x797266, 33,228, 50,228, 51,245, 41,249, 23,248,
                    23,242, 31,236);
                c.Poly(Deep, 23,245, 40,246, 51,242, 51,247, 40,250, 23,249);
                c.Poly(boots ? Brass : 0xb3a78b, 23,243, 32,235, 43,237, 40,241);
                if (boots)
                {
                    c.Poly(Hide, 31,214, 52,214, 49,237, 33,237);
                    c.Poly(Deep, 30,213, 53,213, 52,219, 31,219);
                    for (int y = 221; y <= 233; y += 4)
                        c.Poly(Cord, 34,y, 45,y+1, 45,y+3, 34,y+2);
                }

                c.Poly(top, 64,55, 51,44, 33,50, 26,58, 20,80, 34,84, 38,74, 43,98, 38,113,
                    64,116);
                c.Poly(jacket ? 0x485d53 : 0x898b80, 37,65, 46,84, 59,88, 45,88, 53,102,
                    44,105, 56,112, 39,110, 43,98);
                c.Poly(jacket ? 0xbec5a7 : 0xf5ecd6, 25,65, 33,50, 51,44, 36,53);
                if (jacket)
                {
                    c.Poly(top, 24,66, 37,69, 32,99, 23,124, 10,121, 14,96);
                    c.Poly(0x526557, 13,105, 25,100, 17,98, 32,94, 23,124, 16,122, 24,105);
                    c.Poly(Deep, 11,116, 25,119, 23,125, 10,121);
                    c.Poly(0x47584d, 44,67, 59,67, 59,79, 52,82, 45,79);
                    c.Poly(Moss, 44,67, 59,67, 59,72, 44,73);
                    c.Poly(Pine, 46,45, 54,40, 64,55, 64,63);
                }
                if (pack)
                {
                    c.Poly(Deep, 32,51, 40,44, 43,46, 41,77, 48,98, 41,94, 34,75);
                    c.Poly(Brass, 33,50, 39,45, 38,77, 34,72);
                    c.Poly(Cord, 33,65, 42,65, 42,70, 33,70);
                }
            }
            c.Mirror = false;
            c.Poly(Deep, 39,111, 64,114, 89,111, 89,118, 64,121, 39,118);
            c.Poly(Brass, 59,114, 69,114, 69,120, 59,120);
            if (jacket) c.Poly(Cord, 63,55, 65,55, 65,114, 63,114);
            c.Poly(skin, 51,17, 58,9, 73,11, 77,17, 75,33, 68,41, 60,41, 53,34);
            c.Poly(shade, 64,14, 77,17, 75,33, 68,41, 60,41, 54,32, 64,37, 70,33, 64,30);
            c.Poly(0x533e31, 50,22, 51,12, 57,7, 70,6, 78,13, 76,26, 72,16, 56,18, 52,26);
            c.Poly(Deep, 54,22, 62,23, 61,25, 56,24);
            c.Poly(Deep, 66,23, 74,22, 71,24, 67,25);
            c.Poly(0x79513e, 60,33, 69,33, 65,35);
            if (mask)
            {
                c.Poly(Slate, 52,26, 63,24, 76,26, 74,36, 66,42, 60,41, 54,36);
                c.Oval(Brass, 64,33, 6,6);
                c.Oval(Deep, 64,33, 4,4);
                c.Poly(Ice, 61,32, 67,32, 67,34, 61,34);
            }
            if (cap)
            {
                c.Oval(0xb45636, 64,13, 14,10);
                c.Poly(0xd07b4c, 49,14, 65,11, 79,13, 79,20, 64,18, 49,21);
                c.Poly(Cord, 68,13, 74,14, 74,18, 68,17);
            }
        }
    }
}
