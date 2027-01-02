using System;
using UnityEngine;

// 主菜单与暂停页共用。同一次打开只读取一遍栏位摘要。
internal sealed class SaveSlotPanel
{
    private readonly GamePlaceholder current;
    private readonly bool saving;
    private readonly SaveSlots.Info[] rows = new SaveSlots.Info[SaveSlots.ManualSlots + 1];
    private int selected = -1;
    private string status;

    internal SaveSlotPanel(GamePlaceholder current, bool saving)
    {
        this.current = current;
        this.saving = saving;
        for (int i = saving ? 1 : 0; i < rows.Length; i++) rows[i] = SaveSlots.Describe(i);
    }

    private static string Label(int slot) => slot == 0 ? "自动存档" : $"存档 {slot:00}";
    private static string ShortName(string name, GUIStyle style)
    {
        if (style.CalcSize(new GUIContent(name)).x <= 218) return name;
        int length = Mathf.Min(name.Length, 30);
        while (length > 1 && style.CalcSize(new GUIContent(name.Substring(0, length) + "…")).x > 218) length--;
        return name.Substring(0, length) + "…";
    }

    private void Confirm()
    {
        int slot = selected;
        selected = -1;
        try
        {
            if (!saving) GamePlaceholder.LoadSlot(slot, current);
            else
            {
                current.WriteSlot(slot);
                rows[slot] = SaveSlots.Describe(slot);
                status = $"已保存到{Label(slot)}   ·   {rows[slot].date}";
            }
        }
        catch (Exception e)
        {
            Debug.LogWarning(e);
            status = saving ? "保存失败，请检查磁盘空间及写入权限。" : "无法读取该存档，请检查版本或选择其他栏位。";
        }
    }

    internal bool Back()
    {
        if (selected < 0) return true;
        selected = -1;
        return false;
    }

    internal bool Draw(PartySkin skin, float width, float height)
    {
        const float w = 736, h = 602;
        float scale = Mathf.Min(1, width / (w + 24), height / (h + 24));
        var matrix = GUI.matrix;
        var pointer = Event.current.mousePosition;
        var panel = new Rect((width / scale - w) / 2, (height / scale - h) / 2, w, h);
        if (scale != 1) GUIUtility.ScaleAroundPivot(new Vector2(scale, scale), Vector2.zero);
        GUI.BeginGroup(panel);
        try
        {
            Event.current.mousePosition = pointer / scale - panel.position;
            skin.Panel(new Rect(0, 0, w, h - 3));
            GUI.Label(new Rect(28, 17, 440, 35), saving ? "保存游戏" : "读取存档", skin.heading);
            if (skin.Button(new Rect(w - 118, 17, 90, 34), "返回")) return Back();
            PartySkin.Fill(new Rect(26, 62, w - 52, 1), PartySkin.Rule);
            int first = saving ? 1 : 0;
            float step = saving ? 77 : 66;
            for (int i = first; i < rows.Length; i++)
            {
                var info = rows[i];
                var row = new Rect(24, 73 + (i - first) * step, w - 48, step - 6);
                bool available = saving || (info != null && !info.damaged);
                bool hover = available && row.Contains(Event.current.mousePosition);
                skin.Tile(row, selected == i, hover, available);
                float y = row.center.y;
                GUI.Label(new Rect(42, y - 15, 99, 30), Label(i), skin.section);
                if (info == null || info.damaged)
                    GUI.Label(new Rect(150, y - 15, 350, 30), info == null ? "空栏位" : "存档损坏或版本不兼容", skin.hint);
                else
                {
                    GUI.Label(new Rect(150, y - 25, 225, 24), ShortName(info.player, skin.section), skin.section);
                    GUI.Label(new Rect(383, y - 25, 210, 24), info.date, skin.hint);
                    GUI.Label(new Rect(150, y, 446, 24), info.details, skin.body);
                }
                if (available)
                {
                    var action = new Rect(596, y - 17, 98, 34);
                    string label = saving ? (info == null ? "保存" : "覆盖") : (info.backup ? "读取备份" : "读取");
                    if (skin.Button(action, label, true) || GUI.Button(row, GUIContent.none, GUIStyle.none))
                    {
                        selected = i;
                        status = null;
                        if ((saving && info == null) || (!saving && current == null)) Confirm();
                    }
                }
            }
            PartySkin.Fill(new Rect(26, 540, w - 52, 1), PartySkin.Rule);
            if (selected >= 0)
            {
                string prompt = saving ? $"覆盖{Label(selected)}的原有进度？" :
                    $"读取{Label(selected)}？当前未保存的进度会丢失。";
                GUI.Label(new Rect(28, 550, 460, 32), prompt, skin.strong);
                if (skin.Button(new Rect(495, 549, 95, 34), "取消")) { selected = -1; return false; }
                if (skin.Button(new Rect(601, 549, 107, 34), saving ? "确认覆盖" : "确认读取", false, true)) Confirm();
            }
            else
            {
                GUI.Label(new Rect(28, 549, 550, 34), status ?? (saving ? "手动存档独立保存，自动存档不会覆盖这些栏位。" :
                    "选择栏位继续游戏。损坏的存档会优先使用上一次备份。"), skin.hint);
                if (!saving && current == null && SaveSlots.HasLegacy &&
                    skin.Button(new Rect(577, 549, 130, 34), "读取旧版存档"))
                    GamePlaceholder.LoadLegacy();
            }
            return false;
        }
        finally
        {
            GUI.EndGroup();
            if (scale != 1) GUI.matrix = matrix;
            Event.current.mousePosition = pointer;
        }
    }
}
