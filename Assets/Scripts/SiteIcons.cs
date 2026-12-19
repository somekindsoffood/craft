using UnityEngine;

// 地图和访问窗口共用 48 像素透明图标。坐标原点在左上角。
internal static class SiteIcons
{
    private const int Size = 48;
    private const int Ink = 0x221c27, Wood = 0x814326, Oak = 0xc87a38, Gold = 0xffbf42,
        Cream = 0xffebaf, White = 0xfff6dc, Teal = 0x188588, Mint = 0x7bf5db, Red = 0xc04435,
        Wine = 0x692632, Slate = 0x514959, Steel = 0x9493a1, Blue = 0x33639a;

    public static Texture2D Create(SiteKind kind, bool withBase = true)
    {
        var icon = new Texture2D(64, 64, TextureFormat.RGBA32, true)
        {
            name = "SiteIcon_" + kind, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp
        };
        icon.SetPixels32(TilePixels(kind, withBase));
        icon.Apply(true, true);
        return icon;
    }

    // 详情图标保留底座，地图上仅叠加透明建筑。
    private static Color32[] TilePixels(SiteKind kind, bool withBase)
    {
        var tile = new Color32[64 * 64];
        var top = AdventureSite.IsWonder(kind) ? new Color32(94, 89, 131, 255) :
            kind is SiteKind.Hunter or SiteKind.Watchtower ? new Color32(106, 130, 77, 255)
                : new Color32(157, 124, 83, 255);
        for (int y = 15; withBase && y < 49; y++)
        {
            float width = (2f - Mathf.Abs(y - 31.5f) / 17f) * 44f / 3f;
            for (int x = 0; x < 64; x++)
            {
                float edge = width - Mathf.Abs(x - 31.5f);
                if (edge < 0) continue;
                tile[y * 64 + x] = edge < 1 || y == 15 || y == 48 ? new Color32(68, 58, 57, 255) :
                    y < 19 ? new Color32(93, 78, 65, 255) : top;
            }
        }
        var building = Pixels(kind);
        for (int y = 0; y < Size; y++)
        for (int x = 0; x < Size; x++)
        {
            var pixel = building[y * Size + x];
            if (pixel.a != 0) tile[(y + 16) * 64 + x + 8] = pixel;
        }
        return tile;
    }

    internal static Color32[] Pixels(SiteKind kind, CityBuildingPlan building = null, int level = 1)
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
        // 施工图标用零级表示。木吊架、悬吊石料和未砌完的墙共用建筑基线。
        if (building != null && level == 0)
        {
            Beam(10, 5, 4, 35, Wood);
            Beam(21, 15, 3, 25, Oak);
            for (int i = 0; i < 13; i++)
            {
                Box(12 + i, 21 - i, 4, 4, Ink);
                Box(13 + i, 22 - i, 2, 2, Oak);
            }
            Beam(5, 6, 35, 3, Oak);
            Box(33, 9, 2, 9, Ink);
            Disk(34, 8, 4, Ink);
            Disk(34, 8, 2, Gold);
            Beam(28, 18, 12, 5, Steel);
            Box(30, 18, 2, 6, Wood);
            Box(37, 18, 2, 6, Wood);
            Beam(5, 24, 22, 3, Oak);
            for (int row = 0; row < 3; row++)
                for (int col = 0; col < 3 - row; col++)
                    Beam(17 + 9 * col + row % 2 * 4, 36 - 5 * row, 8, 4, row == 1 ? Slate : Steel);
            Beam(4, 35, 12, 4, Wood);
            Beam(6, 31, 10, 3, Oak);
            return data;
        }
        if (building != null)
        {
            void Tower(int x, int y, int color)
            {
                Beam(x - 5, y + 8, 11, 31 - y, Steel);
                Box(x - 3, y + 11, 3, 5, Ink);
                Roof(x, y, 8, color);
            }
            void Lodge(int color)
            {
                if (level >= 2) Tower(10, 11, color);
                if (level >= 3) Tower(37, 6, color);
                Beam(12, 22, 24, 17, Oak);
                Box(17, 29, 7, 11, Wood);
                Box(28, 30, 5, 5, Gold);
                Roof(24, 9, 14, color);
            }
            switch (building.kind)
            {
                case CityBuildingKind.Farm:
                    Lodge(Gold);
                    for (int i = 6; i < 16; i += 4) { Beam(i, 31, 1, 9, Oak); Disk(i, 30, 2, Gold); }
                    break;
                case CityBuildingKind.Forest:
                    Lodge(Teal);
                    for (int i = 0; i < 3; i++) { Disk(10 + i * 7, 36, 5, Wood); Disk(10 + i * 7, 36, 3, Cream); }
                    break;
                case CityBuildingKind.Caravan:
                    Lodge(Red); Stall(Wine, Cream); break;
                case CityBuildingKind.Pasture:
                    Lodge(Blue); Disk(12, 35, 7, White); Disk(18, 34, 4, Ink); Box(17, 32, 2, 2, White); break;
                case CityBuildingKind.Mine:
                    Lodge(Slate); Disk(23, 35, 9, Ink); Box(15, 34, 17, 6, Ink);
                    Disk(34, 37, 5, Teal); Disk(33, 35, 3, Mint); break;
                case CityBuildingKind.Workshop:
                    Lodge(Oak); Wheel(12, 31, 10); break;
                case CityBuildingKind.Leather:
                    Lodge(Wine); Beam(8, 24, 27, 2, Oak); Box(11, 26, 9, 11, Cream); Box(23, 26, 8, 8, Red); break;
                case CityBuildingKind.Altar:
                    Lodge(Blue); Beam(9, 34, 30, 5, Slate); Disk(24, 25, 10, Ink);
                    Disk(24, 25, 8, Teal); Disk(24, 24, 5, Mint); Disk(24, 23, 2, White); break;
                case CityBuildingKind.Guild:
                    Lodge(Teal); Beam(13, 21, 19, 15, Cream); Box(17, 26, 11, 2, Wood); Box(17, 30, 7, 2, Wood); Disk(30, 34, 3, Red); break;
                case CityBuildingKind.Barracks:
                    Tower(10, 8, Red); Tower(37, 8, Red); Beam(16, 24, 15, 15, Slate);
                    Box(20, 30, 8, 10, Ink); Beam(22, 4, 2, 19, Gold); Box(25, 5, 11, 7, Red); break;
                case CityBuildingKind.Exchange:
                    Tower(9, 5, Blue); Tower(38, 5, Blue); Stall(Gold, Blue); Coin(24, 14, 9); break;
                case CityBuildingKind.Auction:
                    for (int x = 9; x <= 39; x += 10) Beam(x, 20, 3, 19, Cream);
                    Roof(24, 2, 18, Wine); Beam(4, 37, 40, 3, Gold); Coin(24, 14, 6); break;
                case CityBuildingKind.Furnace:
                    for (int x = 10; x <= 34; x += 12) Beam(x, 7, 5, 31, Slate);
                    Disk(24, 27, 16, Ink); Disk(24, 27, 13, Red); Disk(24, 30, 10, Gold); Disk(24, 32, 6, Cream);
                    Beam(6, 37, 36, 3, Slate); break;
                case CityBuildingKind.Anvil:
                    Beam(8, 35, 32, 5, Gold); Beam(16, 23, 15, 11, Steel); Beam(4, 14, 40, 9, Slate);
                    Beam(5, 12, 38, 3, Mint); Disk(24, 7, 3, Gold); break;
                case CityBuildingKind.Mirror:
                    Tower(11, 14, Teal); Tower(37, 14, Teal); Beam(16, 18, 16, 21, Gold);
                    Disk(24, 15, 13, Ink); Disk(24, 15, 11, Gold); Disk(24, 15, 9, Blue); Disk(21, 12, 5, Mint); Disk(19, 10, 2, White); break;
                case CityBuildingKind.Arena:
                    for (int x = 6; x <= 38; x += 8) { Beam(x, 10, 2, 15, Oak); Box(x + 2, 10, 6, 5, Red); }
                    Beam(5, 17, 38, 22, Cream); Beam(3, 24, 42, 4, Gold);
                    for (int x = 8; x < 40; x += 7) { Disk(x + 2, 33, 2, Ink); Box(x, 33, 5, 7, Ink); }
                    break;
            }
            for (int i = 0; i < level; i++) Disk(24 + (i * 2 - level + 1) * 4, 42, 2, building.Wonder ? Mint : Gold);
            return data;
        }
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
            case SiteKind.Post:
                Box(10, 21, 29, 19, Ink);
                Box(12, 22, 25, 17, Oak);
                Roof(24, 5, 16, Teal);
                Beam(18, 26, 11, 14, Wood);
                Beam(6, 27, 11, 8, Cream);
                Wheel(35, 34, 7);
                break;
            case SiteKind.Watchtower:
                Beam(15, 15, 18, 25, Slate);
                Beam(11, 13, 26, 8, Oak);
                for (int x = 14; x < 36; x += 8) Box(x, 15, 5, 5, Ink);
                Roof(24, 2, 11, Red);
                Box(21, 27, 6, 12, Ink);
                Box(22, 27, 4, 5, Gold);
                break;
            case SiteKind.Survey:
                Roof(21, 9, 16, Slate);
                Beam(10, 23, 4, 16, Wood);
                Beam(29, 23, 4, 16, Wood);
                Disk(22, 28, 11, Ink);
                Disk(22, 28, 8, Blue);
                Disk(24, 26, 4, Mint);
                for (int i = 0; i < 10; i++) Box(28+i, 33+i, 4, 3, Oak);
                break;
            case SiteKind.Hunter:
                Beam(8, 24, 29, 15, Wood);
                Roof(22, 8, 16, Teal);
                Beam(18, 27, 9, 13, Oak);
                for (int i = 0; i < 12; i++)
                {
                    Box(22-i, 22-i, 2, 4, Cream);
                    Box(22+i, 22-i, 2, 4, Cream);
                }
                Disk(23, 22, 4, Cream);
                break;
            case SiteKind.Monastery:
                Beam(7, 22, 32, 17, Cream);
                Roof(23, 6, 16, Blue);
                Beam(18, 10, 10, 28, White);
                Roof(23, 2, 7, Blue);
                Box(22, 15, 3, 11, Red);
                Box(19, 18, 9, 3, Red);
                Beam(20, 30, 6, 10, Wood);
                break;
            case SiteKind.Refinery:
                Beam(8, 6, 9, 23, Steel);
                Beam(7, 19, 32, 20, Slate);
                Disk(22, 30, 10, Ink);
                Disk(22, 31, 8, Red);
                Disk(22, 34, 5, Gold);
                Beam(26, 15, 6, 20, Wood);
                Beam(21, 9, 19, 8, Steel);
                break;
            case SiteKind.Observatory:
                Beam(13, 23, 23, 17, Blue);
                Disk(24, 17, 15, Ink);
                Disk(24, 17, 13, Gold);
                Disk(24, 17, 11, Blue);
                Disk(24, 17, 6, Mint);
                Beam(6, 16, 36, 2, Gold);
                Beam(9, 36, 30, 4, Gold);
                break;
            case SiteKind.Gate:
                Disk(24, 20, 17, Ink);
                Disk(24, 20, 15, Gold);
                Disk(24, 20, 12, Teal);
                Disk(24, 20, 9, Mint);
                Disk(24, 20, 6, Blue);
                Beam(7, 17, 5, 21, Steel);
                Beam(36, 17, 5, 21, Steel);
                Beam(6, 37, 36, 4, Gold);
                break;
            case SiteKind.Abyss:
                Disk(24, 26, 16, Wine);
                Disk(24, 26, 12, Red);
                Disk(24, 26, 9, Ink);
                for (int i = 0; i < 23; i++)
                {
                    Box(6, 9+i, 2+i/4, 1, Ink);
                    Box(41-i/4, 9+i, 2+i/4, 1, Ink);
                    Box(24+(i%7)/2, 16+i, 2, 1, Gold);
                }
                Beam(11, 38, 26, 3, Red);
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
