using UnityEngine;

// 图集原图按行从左至右。分界取自透明间隙，避免不等宽的武器、兽角裁到相邻格子。
internal static class QuestArt
{
    private sealed class Sheet
    {
        private readonly string path;
        private readonly Rect[] cells;
        private Texture2D texture;

        public Sheet(string name, int width, int height, int[] rows, params int[][] columns)
        {
            path = "UI/QuestArt/" + name;
            int count = columns[0].Length - 1;
            cells = new Rect[count * (rows.Length - 1)];
            for (int y = 0; y < rows.Length - 1; y++)
            for (int x = 0; x < count; x++)
            {
                var edges = columns.Length == 1 ? columns[0] : columns[y];
                int left = name == "Wilds" && y == 3 && x == 1 ? 405 : edges[x];
                cells[y * count + x] = new Rect((left + 1f) / width,
                    1 - (rows[y + 1] - 1f) / height, (edges[x + 1] - left - 2f) / width,
                    (rows[y + 1] - rows[y] - 2f) / height);
            }
        }

        public void Draw(Rect rect, int index)
        {
            if (Event.current.type != EventType.Repaint) return;
            if (!texture) texture = Resources.Load<Texture2D>(path);
            if (!texture) return;
            var uv = cells[index];
            float ratio = texture.width * uv.width / (texture.height * uv.height);
            float w = Mathf.Min(rect.width, rect.height * ratio);
            float h = w / ratio;
            GUI.DrawTextureWithTexCoords(new Rect(rect.center.x - w / 2, rect.center.y - h / 2, w, h), texture, uv);
        }
    }

    private static readonly Sheet[] Orders =
    {
        new("Wilds", 1402, 1122, new[]{0,279,553,835,1122},
            new[]{0,280,559,849,1117,1402}, new[]{0,280,559,845,1117,1402},
            new[]{0,278,560,848,1125,1402}, new[]{0,263,667,862,1131,1402}),
        new("Craft", 1402, 1122, new[]{0,283,559,838,1122},
            new[]{0,290,565,838,1126,1402}, new[]{0,300,568,837,1126,1402},
            new[]{0,282,568,833,1120,1402}, new[]{0,282,562,833,1126,1402}),
        new("War", 1402, 1122, new[]{0,282,555,828,1122},
            new[]{0,278,576,850,1110,1402}, new[]{0,303,550,832,1103,1402},
            new[]{0,290,556,829,1112,1402}, new[]{0,280,555,843,1106,1402}),
        new("Road", 1402, 1122, new[]{0,283,554,831,1122},
            new[]{0,288,565,853,1116,1402}, new[]{0,292,560,856,1106,1402},
            new[]{0,282,579,828,1125,1402}, new[]{0,288,570,827,1106,1402})
    };
    private static readonly Sheet Offices = new("Offices",1254,1254,new[]{0,308,625,937,1254},
        new[]{0,319,622,939,1254}, new[]{0,315,621,927,1254},
        new[]{0,317,620,930,1254}, new[]{0,309,620,929,1254});
    private static readonly Sheet Tasks = new("Tasks",1254,1254,new[]{0,312,621,940,1254},
        new[]{0,319,628,942,1254});

    internal static void Contract(Rect rect) => Tasks.Draw(rect, 13);

    internal static void Seal(Rect rect, Guild kind) => Offices.Draw(rect, (int)kind);

    internal static void Order(Rect rect, Guild kind, GuildOrder order)
    {
        int guild = (int)kind;
        // 一张图集对应相邻两个行会的委托目录。重复目标也按各自故事区分。
        var catalog = GuildLeague.Catalog[guild];
        for (int i = 0; i < catalog.Length; i++)
            if (catalog[i].title == order.title)
            {
                Orders[guild / 2].Draw(rect, guild % 2 * 10 + i);
                return;
            }
        if (order.Gear) Offices.Draw(rect, 8 + guild);
        else Seal(rect, kind);
    }

    internal static void TaskBadge(Rect rect) => Tasks.Draw(rect,13);

    internal static void Mission(Rect rect, MissionInstance m, bool lesson)
    {
        var site = m.targetLocation?.site;
        int icon = m.type switch
        {
            MissionType.ClearCamp => 0,
            MissionType.ClearTeam => 1,
            MissionType.GarrisonEquipment => 2,
            MissionType.HeroEquipment => 3,
            MissionType.CraftOrder when lesson => m.recipeId == EquipmentRegistry.HunterBowId ? 14 : 15,
            MissionType.CraftOrder => 4,
            MissionType.SiteVisit when site?.kind == SiteKind.Dungeon => 5,
            MissionType.SiteVisit when site?.IsRecruitment == true => 6,
            MissionType.SiteVisit when site?.Permanent == false => 7,
            MissionType.SiteVisit => 8,
            MissionType.GuildGather => 9,
            MissionType.GuildTrade => 10,
            MissionType.DistrictAid => 13,
            MissionType.DistrictVictory => 1,
            MissionType.DistrictHarvest => 9,
            MissionType.Construction => m.project?.level > 1 ? 12 : 11,
            _ => 13
        };
        Tasks.Draw(rect, icon);
    }
}
