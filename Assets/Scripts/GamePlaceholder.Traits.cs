using UnityEngine;
using static TraitId;
using E = PartySkin.Emblem;

public sealed partial class GamePlaceholder
{
    private static Color TraitColor(int level) => level switch
    {
        1 => new Color32(34,117,67,255),
        2 => new Color32(34,94,159,255),
        3 => new Color32(125,60,157,255),
        _ => new Color32(147,91,30,255)
    };

    private void DrawTraitIcon(Rect box, TraitId id, int level)
    {
        E art = id switch
        {
            强健 or 顽强 or 嗜血 or 不屈 or 庇护者 => E.Healing,
            钢筋铁骨 or 铁卫 or 巨人杀手 => E.Armor,
            魔力亲和 or 灵感 or 魔力共鸣 or 灵媒 => E.Orb,
            坚韧 or 壁垒 or 复仇心 => E.Shield,
            敏捷 or 迅猛 or 勤勉 or 吃苦耐劳 => E.Speed,
            精准 or 猎杀者 or 火眼金睛 or 开孔能手 => E.Aim,
            残忍 or 狂战 or 斗志昂扬 or 炉火纯青 => E.Fire,
            冷静 => E.Ice,
            领袖 or 统帅 or 先锋 => E.Banner,
            老猎手 or 巧手 => E.Bow,
            天才 or 好学 or 符文通晓 or 老练 => E.Book,
            幸运儿 or 宝石巧匠 or 艺术家 or 寻宝者 => E.Gem,
            精益求精 or 精雕细琢 or 奇思妙想 => E.Forge,
            山林之子 or 屠夫 or 寻矿者 or 拾荒者 or 节俭 => E.Harvest,
            建筑师 => E.Build,
            _ => E.Swords
        };
        PartySkin.Fill(box, TraitColor(level), 6);
        partySkin.DrawEmblem(PartySkin.Inset(box, 2), art);
    }

    private float TraitRow(GameCharacter person, float y, float width, bool draw)
    {
        if (person == null || person.trait.id == TraitId.None) return 0;
        var t = person.trait;
        float h = Mathf.Max(22, partySkin.notes.CalcHeight(new GUIContent(t.Effect), width - 46));
        if (draw)
        {
            DrawTraitIcon(new Rect(0, y + 4, 39, 39), t.id, t.level);
            GUI.Label(new Rect(46, y, width - 46, 24), $"特质 · {t.Label}", partySkin.section);
            GUI.Label(new Rect(46, y + 24, width - 46, h), t.Effect, partySkin.notes);
            PartySkin.Fill(new Rect(0, y + h + 28, width, 1), PartySkin.Rule);
        }
        return h + 34;
    }
}
