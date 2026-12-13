using UnityEngine;

// 地图和访问窗口共用 48 像素透明图标。坐标原点在左上角。
internal static class SiteIcons
{
    private const int Size = 48;
    private const int Ink = 0x221c27, Wood = 0x814326, Oak = 0xc87a38, Gold = 0xffbf42,
        Cream = 0xffebaf, White = 0xfff6dc, Teal = 0x188588, Mint = 0x7bf5db, Red = 0xc04435,
        Wine = 0x692632, Slate = 0x514959, Steel = 0x9493a1, Blue = 0x33639a;

    public static Texture2D Create(SiteKind kind)
    {
        var icon = new Texture2D(Size, Size, TextureFormat.RGBA32, true)
        {
            name = kind.ToString(), filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp
        };
        icon.SetPixels32(Pixels(kind));
        icon.Apply(true, true);
        return icon;
    }

    internal static Color32[] Pixels(SiteKind kind)
    {
        var data = new Color32[Size * Size];
        void Box(int x, int y, int w, int h, int rgb)
        {
            var color = new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
            for (int j = y; j < y + h; j++)
                for (int i = x; i < x + w; i++)
                    if (i >= 0 && j >= 0 && i < Size && j < Size)
                        data[(Size - j - 1) * Size + i] = color;
        }
        void Disk(int x, int y, int radius, int rgb)
        {
            for (int j = -radius; j <= radius; j++)
            {
                int w = (int)System.Math.Sqrt(radius * radius - j * j);
                Box(x - w, y + j, 2 * w + 1, 1, rgb);
            }
        }
        void Beam(int x, int y, int w, int h, int color)
        {
            Box(x - 1, y - 1, w + 2, h + 2, Ink);
            Box(x, y, w, h, color);
            Box(x, y, w, 1, Cream);
        }
        void Wheel(int x, int y, int r)
        {
            Disk(x, y, r, Ink);
            Disk(x, y, r - 2, Oak);
            Disk(x, y, r - 4, Ink);
            for (int i = 1 - r; i < r; i++)
            {
                Box(x + i, y - 1, 1, 2, Oak);
                Box(x - 1, y + i, 2, 1, Oak);
                if (System.Math.Abs(i) * 3 <= r * 2)
                {
                    Box(x + i, y + i, 2, 2, Wood);
                    Box(x + i, y - i, 2, 2, Gold);
                }
            }
            Disk(x, y, 4, Ink);
            Disk(x, y, 2, Gold);
        }
        void Roof(int x, int y, int half, int color)
        {
            for (int i = 0; i <= half; i++)
            {
                Box(x - i - 2, y + i, 2 * i + 5, 3, Ink);
                Box(x - i, y + i, i + 1, 1, color);
                Box(x + 1, y + i, i, 1, Wine);
                Box(x - i, y + i, 2, 1, Gold);
            }
        }
        void Stall(int cloth, int trim)
        {
            Box(7, 23, 34, 18, Ink);
            Box(11, 25, 26, 10, Wood);
            Beam(8, 25, 2, 14, Oak);
            Beam(38, 25, 2, 14, Oak);
            Beam(6, 36, 36, 5, Wood);
            Box(10, 38, 28, 1, Oak);
            for (int y = 0; y < 10; y++)
                Box(9 - y / 2, 16 + y, 30 + (y / 2) * 2, 3, Ink);
            for (int i = 0; i < 6; i++)
            {
                int c = i % 2 == 0 ? cloth : trim;
                for (int y = 0; y < 9; y++)
                    Box(11 - y / 2 + i * (26 + y) / 6, 17 + y, 1 + (26 + y) / 6, 1, c);
                Disk(9 + 6 * i, 25, 3, Ink);
                Disk(9 + 6 * i, 25, 2, c);
            }
        }
        void Coin(int x, int y, int r)
        {
            Disk(x, y, r, Ink);
            Disk(x, y, r - 1, Gold);
            Disk(x, y, r - 3, Oak);
            Box(x - 1, y - r + 2, 2, r * 2 - 3, Cream);
        }
        // 所有建筑落在同一条基线上。
        Box(6, 40, 36, 3, Ink);
        Box(10, 43, 28, 1, Wood);
        switch (kind)
        {
            case SiteKind.Watermill:
                Box(6, 18, 22, 23, Ink);
                Box(8, 20, 19, 19, Cream);
                Box(10, 23, 6, 16, Wood);
                Box(12, 25, 2, 5, Gold);
                Roof(17, 5, 13, Red);
                Box(3, 39, 42, 3, Blue);
                Box(5, 38, 17, 2, Mint);
                Box(15, 42, 24, 2, Teal);
                Wheel(31, 28, 13);
                break;
            case SiteKind.Windmill:
                for (int i = 0; i < 24; i++)
                {
                    int w = 7 + i / 5;
                    Box(22 - w, 17 + i, 2 * w + 4, 1, Ink);
                    Box(24 - w, 17 + i, w, 1, White);
                    Box(24, 17 + i, w, 1, Oak);
                }
                Roof(24, 5, 11, Red);
                Box(21, 32, 6, 9, Wood);
                for (int pass = 0; pass < 2; pass++)
                {
                    int rim = 1 - pass;
                    for (int i = -16; i <= 16; i++)
                    {
                        int w = System.Math.Abs(i) > 5 ? 6 : 2;
                        int x = 24 + i - w / 2 - rim;
                        Box(x, 20 + i - rim, w + 2 * rim, 2 + 2 * rim, pass == 0 ? Ink : Cream);
                        Box(x, 20 - i - rim, w + 2 * rim, 2 + 2 * rim, pass == 0 ? Ink : Gold);
                    }
                }
                for (int i = -15; i <= 15; i++)
                {
                    Box(24 + i, 20 + i, 1, 2, Oak);
                    Box(24 + i, 20 - i, 1, 2, Wood);
                }
                Disk(24, 20, 5, Ink);
                Disk(24, 20, 3, Red);
                break;
            case SiteKind.Mine:
                for (int i = 0; i < 5; i++)
                {
                    int x = 9 + i * 7, y = 30 - (2 - System.Math.Abs(i - 2)) * 7;
                    Disk(x, y, 9, Ink);
                    Disk(x, y, 8, Slate);
                    Disk(x - 1, y - 2, 6, Steel);
                }
                Box(12, 21, 24, 20, Ink);
                Beam(11, 20, 4, 19, Wood);
                Beam(33, 20, 4, 19, Wood);
                Beam(8, 17, 32, 5, Oak);
                for (int y = 0; y < 11; y++)
                {
                    Box(19 - y / 2, 32 + y, 3, 1, Steel);
                    Box(26 + y / 2, 32 + y, 3, 1, Steel);
                }
                Box(28, 24, 3, 5, Gold);
                Box(29, 25, 1, 3, White);
                break;
            case SiteKind.Wanderer:
                Stall(Red, Cream);
                Beam(22, 6, 3, 11, Oak);
                Box(25, 6, 12, 7, Wine);
                Box(25, 6, 10, 5, Red);
                Box(28, 7, 3, 3, Gold);
                Disk(16, 32, 4, Gold);
                Disk(32, 32, 4, Teal);
                break;
            case SiteKind.BlackMarket:
                Stall(0x593882, Slate);
                Disk(24, 19, 14, Ink);
                Disk(24, 18, 12, 0x744991);
                Disk(24, 22, 10, Ink);
                Box(17, 20, 5, 2, Mint);
                Box(26, 20, 5, 2, Mint);
                Box(19, 22, 3, 1, Teal);
                Box(26, 22, 3, 1, Teal);
                Coin(33, 35, 6);
                break;
            case SiteKind.Goblin:
                Stall(0x418739, Gold);
                for (int i = 0; i < 10; i++)
                    Box(3 + i, 10 + i, 42 - i * 2, 5, Ink);
                for (int i = 0; i < 9; i++)
                    Box(5 + i, 11 + i, 38 - i * 2, 2, 0x80bd45);
                Disk(24, 18, 13, Ink);
                Disk(24, 18, 11, 0x78ac3d);
                Box(17, 14, 5, 4, Ink);
                Box(26, 14, 5, 4, Ink);
                Box(18, 15, 3, 2, Gold);
                Box(27, 15, 3, 2, Gold);
                Box(18, 22, 12, 3, Ink);
                Box(19, 21, 2, 3, White);
                Box(27, 21, 2, 3, White);
                break;
            case SiteKind.Jeweler:
                Stall(Teal, Blue);
                for (int i = 0; i < 24; i++)
                {
                    int w = i < 8 ? 7 + i : 23 - i;
                    Box(22 - w, 5 + i, w * 2 + 5, 3, Ink);
                    Box(24 - w, 5 + i, w * 2 + 1, 1, i < 8 ? Mint : Blue);
                    Box(24 - w / 2, 5 + i, w, 1, i < 8 ? White : 0x36d7fa);
                }
                break;
            case SiteKind.Blueprint:
                Stall(Blue, Cream);
                Beam(12, 6, 24, 26, Cream);
                Box(14, 8, 20, 22, Blue);
                Beam(10, 5, 28, 3, Oak);
                Beam(10, 30, 28, 3, Oak);
                Disk(24, 19, 8, White);
                Disk(24, 19, 6, Blue);
                Box(23, 10, 2, 18, Mint);
                Box(15, 18, 18, 2, Mint);
                break;
            case SiteKind.Exchange:
                Beam(20, 7, 7, 30, Wood);
                Beam(6, 12, 36, 3, Gold);
                Beam(11, 36, 26, 5, Wood);
                foreach (int x in new[]{10, 37})
                {
                    for (int j = 0; j < 12; j++)
                    {
                        Box(x - j / 2, 16 + j, 2, 1, Ink);
                        Box(x + j / 2, 16 + j, 2, 1, Ink);
                    }
                    Disk(x, 27, 5, x == 10 ? Red : Teal);
                    Beam(x - 7, 27, 14, 3, Gold);
                }
                Coin(24, 10, 6);
                break;
            case SiteKind.Auction:
                Beam(7, 34, 32, 6, Wine);
                Beam(10, 30, 26, 3, Oak);
                for (int i = 0; i < 21; i++)
                    Box(18 + i, 11 + i, 8, 6, Ink);
                for (int i = 0; i < 21; i++)
                {
                    Box(19 + i, 12 + i, 5, 4, Wood);
                    Box(21 + i, 12 + i, 3, 2, Oak);
                }
                for (int i = 0; i < 20; i++)
                    Box(21 - i, 2 + i, 14, 9, Ink);
                for (int i = 0; i < 18; i++)
                {
                    bool end = i < 4 || i > 13;
                    Box(22 - i, 4 + i, 10, 7, end ? Gold : Wood);
                    Box(22 - i, 4 + i, 5, 3, end ? White : Oak);
                }
                Box(12, 35, 23, 2, Gold);
                break;
            case SiteKind.Caravan:
                Disk(21, 22, 16, Ink);
                Disk(21, 22, 14, Cream);
                Disk(27, 22, 10, Oak);
                Disk(29, 23, 9, Ink);
                Beam(4, 25, 34, 9, Red);
                Beam(32, 31, 12, 3, Wood);
                Wheel(13, 35, 8);
                Wheel(32, 35, 8);
                Coin(34, 15, 10);
                break;
        }
        return data;
    }
}
