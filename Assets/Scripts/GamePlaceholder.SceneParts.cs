using System.Collections.Generic;
using UnityEngine;

public sealed partial class GamePlaceholder
{
    // 轮廓和铭牌共用原画左上角坐标。城镇只需在悬停时提取前景，
    // 工坊按解锁情况逐个合成。点击判断和渲染使用同一条轮廓。
    private sealed class PaintedPart
    {
        private const float Width = 1672, Height = 941;
        private readonly int[] polygon;
        private readonly Rect bounds;
        private readonly Vector2 caption;
        private Texture2D mask;

        public PaintedPart(int labelX, int labelY, params int[] points)
        {
            polygon = points;
            caption = new Vector2(labelX / Width, labelY / Height);
            int left = points[0], right = left, top = points[1], bottom = top;
            for (int i = 2; i < points.Length; i += 2)
            {
                left = Mathf.Min(left, points[i]);
                right = Mathf.Max(right, points[i]);
                top = Mathf.Min(top, points[i+1]);
                bottom = Mathf.Max(bottom, points[i+1]);
            }
            bounds = Rect.MinMaxRect(left, top, right, bottom);
        }

        private static Rect Place(Rect canvas, Rect pixels) => new(
            canvas.x + canvas.width * pixels.x / Width, canvas.y + canvas.height * pixels.y / Height,
            canvas.width * pixels.width / Width, canvas.height * pixels.height / Height);

        public Rect Area(Rect canvas) => Place(canvas, bounds);

        public Rect Label(Rect canvas, float width, float height)
        {
            var center = canvas.position + Vector2.Scale(canvas.size, caption);
            return new Rect(center.x - width / 2, center.y - height / 2, width, height);
        }

        public bool Contains(Rect canvas, Vector2 mouse)
        {
            if (!Area(canvas).Contains(mouse)) return false;
            float x = (mouse.x - canvas.x) * Width / canvas.width;
            float y = (mouse.y - canvas.y) * Height / canvas.height;
            bool inside = false;
            for (int i = 0, j = polygon.Length - 2; i < polygon.Length; j = i, i += 2)
                if (Crosses(i, j, y) && x < Intersection(i, j, y)) inside = !inside;
            return inside;
        }

        private bool Crosses(int i, int j, float y) => (polygon[i+1] > y) != (polygon[j+1] > y);
        private float Intersection(int i, int j, float y) => polygon[i] +
            (polygon[j] - polygon[i]) * (y - polygon[i+1]) / (polygon[j+1] - polygon[i+1]);

        // 每个区域按需生成一次单通道蒙版。缩小层用于柔化边缘和保留物件的投影。
        private Texture2D CreateMask(Rect frame)
        {
            int w = (int)frame.width, h = (int)frame.height;
            var alpha = new byte[w*h];
            var intersections = new List<int>();
            for (int row = 0; row < h; row++)
            {
                float y = frame.y + row + .5f;
                intersections.Clear();
                for (int i = 0, j = polygon.Length - 2; i < polygon.Length; j = i, i += 2)
                    if (Crosses(i, j, y))
                        intersections.Add(Mathf.RoundToInt(Intersection(i,j,y) - frame.x));
                intersections.Sort();
                for (int k = 1; k < intersections.Count; k += 2)
                    for (int x = intersections[k-1]; x < intersections[k]; x++)
                        alpha[(h-1-row)*w + x] = 255;
            }
            var result = new Texture2D(w, h, TextureFormat.Alpha8, true, true)
                { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            result.SetPixelData(alpha, 0);
            result.Apply(true, true);
            return result;
        }

        public void Draw(Rect canvas, Texture2D painting, Material material, bool hover, bool station)
        {
            if (Event.current.type != EventType.Repaint || (!hover && !station)) return;
            Rect frame = ShopInset(bounds, -32);
            if (!mask) mask = CreateMask(frame);
            Rect uv = new Rect(frame.x / Width, 1 - frame.yMax / Height, frame.width / Width, frame.height / Height);
            material.SetTexture("_Mask", mask);
            material.SetVector("_Cell", new Vector4(uv.x, uv.y, uv.width, uv.height));
            material.SetFloat("_Hover", hover ? 1 : 0);
            material.SetFloat("_Station", station ? 1 : 0);
            Graphics.DrawTexture(Place(canvas, frame), painting, uv, 0, 0, 0, 0, Color.white, material);
        }

        public void Release()
        {
            if (mask) Object.Destroy(mask);
            mask = null;
        }
    }

    private Material SceneMaterial => sceneOutline ??= new Material(Resources.Load<Shader>("UI/Town/SceneOutline"));

    private void ReleaseSceneArt()
    {
        foreach (var group in TownLots)
            foreach (var piece in group) piece.Release();
        foreach (var gate in dungeonArt) if (gate) Destroy(gate);
        if (sceneOutline) Destroy(sceneOutline);
    }

    // 各行依次为铭牌中心和交互轮廓的顶点，单位为原画像素。
    private static readonly PaintedPart[][] TownLots =
    {
        new PaintedPart[] // humanAreas
        {
            new(336, 460, 79, 258, 159, 144, 176, 144, 173, 111, 215, 109, 211, 152,
                246, 155, 336, 135, 362, 170, 411, 173, 468, 249, 430, 249, 431, 262,
                504, 256, 503, 266, 483, 268, 482, 278, 500, 278, 499, 326, 472, 340,
                444, 327, 444, 280, 456, 278, 455, 268, 432, 270, 430, 321, 451, 337,
                440, 343, 441, 388, 478, 400, 480, 430, 440, 434, 373, 434, 365, 452,
                245, 450, 232, 426, 163, 424, 102, 393),
            new(846, 380, 614, 153, 704, 131, 707, 101, 699, 98, 743, 30, 787, 97,
                783, 102, 798, 102, 798, 88, 901, 56, 902, 98, 924, 118, 956, 122,
                947, 109, 988, 40, 1031, 109, 1022, 110, 1028, 289, 1095, 291, 1095, 327,
                1019, 348, 1038, 385, 983, 385, 921, 353, 853, 338, 707, 343, 617, 308),
            new(1510, 431, 1237, 279, 1339, 187, 1455, 186, 1454, 125, 1509, 121, 1512, 218,
                1636, 297, 1618, 302, 1622, 352, 1641, 359, 1640, 389, 1555, 408, 1499, 410,
                1366, 415, 1252, 401, 1256, 283),
            new(348, 843, 1, 735, 44, 610, 39, 531, 56, 530, 54, 496, 18, 491,
                122, 425, 228, 491, 201, 496, 202, 574, 432, 552, 435, 606, 667, 670,
                665, 756, 294, 832, 206, 821, 69, 783),
            new(806, 658, 574, 593, 610, 474, 709, 426, 751, 440, 852, 413, 989, 461,
                1021, 569, 1023, 606, 847, 622, 728, 643, 611, 605),
            new(1370, 841, 1090, 658, 1178, 582, 1205, 584, 1240, 478, 1231, 463, 1247, 460,
                1391, 424, 1408, 427, 1407, 444, 1395, 446, 1397, 501, 1426, 546, 1425, 575,
                1432, 574, 1433, 516, 1504, 510, 1505, 485, 1514, 484, 1517, 509, 1541, 510,
                1552, 469, 1583, 470, 1588, 489, 1607, 505, 1619, 534, 1640, 530, 1640, 500,
                1651, 501, 1659, 588, 1649, 592, 1668, 703, 1665, 761, 1421, 826, 1145, 777,
                1084, 707),
        },
        new PaintedPart[] // eElfAreas
        {
            new(329, 465, 52, 265, 93, 245, 114, 219, 125, 177, 124, 131, 142, 144,
                210, 157, 341, 120, 355, 158, 371, 191, 410, 203, 425, 191, 443, 231,
                480, 254, 504, 257, 504, 265, 490, 266, 487, 281, 501, 282, 498, 325,
                470, 338, 441, 328, 444, 280, 452, 278, 452, 268, 426, 268, 423, 305,
                454, 333, 437, 334, 443, 390, 486, 405, 478, 430, 366, 442, 364, 454,
                242, 451, 91, 390, 102, 287),
            new(873, 391, 574, 296, 580, 194, 620, 173, 686, 122, 697, 77, 717, 89,
                729, 49, 744, 70, 785, 81, 829, 66, 917, 26, 924, 73, 949, 119,
                980, 107, 1011, 63, 1022, 102, 1043, 98, 1037, 129, 1050, 143, 1030, 145,
                1030, 206, 1061, 227, 1061, 294, 1116, 306, 1095, 333, 1028, 351, 1041, 389,
                956, 390, 892, 351, 748, 345),
            new(1510, 431, 1226, 296, 1263, 249, 1277, 175, 1311, 190, 1379, 201, 1448, 180,
                1457, 169, 1455, 115, 1493, 110, 1511, 115, 1505, 163, 1554, 141, 1559, 203,
                1585, 246, 1646, 299, 1620, 298, 1628, 350, 1626, 398, 1537, 415, 1261, 409,
                1255, 305),
            new(332, 842, 7, 739, 48, 602, 48, 507, 12, 507, 64, 483, 107, 445,
                130, 408, 158, 448, 200, 483, 232, 499, 195, 506, 197, 581, 432, 558,
                436, 611, 665, 669, 667, 767, 296, 836, 202, 818, 62, 783),
            new(809, 660, 586, 576, 622, 474, 708, 430, 765, 441, 860, 415, 990, 473,
                998, 561, 1027, 566, 1023, 599, 992, 608, 749, 644, 615, 602),
            new(1365, 840, 1086, 682, 1158, 597, 1203, 571, 1243, 459, 1396, 427, 1408, 428,
                1407, 442, 1396, 445, 1393, 503, 1427, 548, 1422, 573, 1448, 553, 1454, 519,
                1491, 515, 1495, 500, 1503, 514, 1524, 506, 1570, 472, 1602, 503, 1604, 461,
                1615, 462, 1616, 526, 1645, 530, 1652, 682, 1670, 700, 1664, 749, 1405, 829,
                1141, 778, 1085, 711),
        },
        new PaintedPart[] // eDwarfAreas
        {
            new(324, 468, 30, 417, 62, 324, 74, 322, 74, 291, 45, 272, 107, 210,
                106, 201, 142, 176, 143, 116, 178, 105, 211, 116, 209, 162, 227, 154,
                234, 137, 302, 127, 334, 133, 338, 150, 345, 153, 346, 169, 408, 206,
                449, 256, 501, 259, 501, 267, 489, 268, 489, 281, 502, 282, 502, 331,
                472, 351, 439, 330, 439, 282, 451, 279, 452, 269, 434, 270, 417, 294,
                418, 311, 439, 335, 430, 376, 445, 390, 445, 422, 482, 429, 481, 444,
                375, 445, 365, 461, 228, 454, 166, 435),
            new(871, 394, 530, 355, 538, 302, 577, 301, 600, 199, 576, 192, 596, 162,
                635, 153, 644, 120, 694, 104, 693, 83, 728, 46, 748, 45, 781, 84,
                838, 45, 901, 29, 928, 45, 951, 87, 981, 55, 998, 58, 1033, 93,
                1026, 141, 1061, 169, 1079, 175, 1096, 199, 1080, 201, 1101, 317, 1156, 302,
                1164, 351, 1072, 366, 1069, 401, 951, 408, 902, 374, 759, 374),
            new(1510, 443, 1216, 304, 1253, 269, 1276, 246, 1298, 245, 1323, 219, 1356, 213,
                1358, 176, 1382, 171, 1453, 181, 1447, 153, 1454, 126, 1497, 119, 1538, 139,
                1531, 158, 1546, 230, 1573, 237, 1583, 260, 1639, 305, 1620, 311, 1649, 409,
                1533, 426, 1360, 425, 1222, 414, 1243, 312),
            new(335, 849, 3, 750, 40, 608, 31, 572, 42, 569, 42, 497, 20, 490,
                107, 430, 124, 428, 222, 488, 205, 503, 208, 581, 430, 554, 438, 610,
                673, 678, 670, 767, 301, 838, 252, 847, 48, 761),
            new(802, 657, 601, 600, 599, 478, 623, 463, 689, 441, 708, 423, 728, 439,
                852, 428, 865, 419, 977, 470, 1003, 478, 993, 561, 1031, 571, 1028, 608,
                754, 643),
            new(1370, 842, 1087, 713, 1106, 639, 1190, 581, 1205, 584, 1240, 502, 1232, 488,
                1233, 460, 1242, 452, 1280, 452, 1390, 430, 1410, 435, 1409, 453, 1396, 457,
                1397, 507, 1426, 548, 1424, 578, 1435, 577, 1434, 524, 1488, 526, 1492, 501,
                1504, 525, 1512, 486, 1524, 484, 1525, 513, 1550, 481, 1606, 481, 1625, 512,
                1625, 533, 1638, 529, 1638, 500, 1646, 500, 1656, 589, 1670, 678, 1666, 756,
                1403, 834, 1142, 789),
        },
    };
}
