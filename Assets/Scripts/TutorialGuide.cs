using UnityEngine;

// 箭头旁说明具体操作，中下方保留当前目标。提示层只参与绘制，点击仍交给原控件。
internal sealed class TutorialGuide
{
    // 暂停箭头和点击区域限制，教学任务及首位英雄订单仍按游戏规则推进。
    internal static bool Enabled => false;
    private static readonly Color32 Gold = new(255,202,77,255), Ink = new(37,29,27,248);
    private GUIStyle title, goal, key, detail;

    internal static (Rect label, Vector2 tip, float angle) Marker(Rect screen, Rect target, Vector2 size)
    {
        const float gap = 90;
        var label = new Rect(Vector2.zero, size);
        if (Mathf.Max(target.xMin,screen.width-target.xMax) >= size.x+gap+12)
        {
            bool left = target.xMin >= screen.width-target.xMax;
            label.x = left ? target.xMin-gap-size.x : target.xMax+gap;
            label.y = Mathf.Clamp(target.center.y-size.y/2, 10, screen.height-size.y-10);
            return (label, new Vector2(left ? target.xMin-10 : target.xMax+10,target.center.y),left ? 0 : 180);
        }
        bool above = target.yMin >= screen.height-target.yMax;
        label.x = Mathf.Clamp(target.center.x-size.x/2,10,screen.width-size.x-10);
        label.y = above ? target.yMin-gap-size.y : target.yMax+gap;
        return (label,new Vector2(target.center.x,above ? target.yMin-10 : target.yMax+10),above ? 90 : -90);
    }

    internal static Rect GoalPanel(Rect screen, Vector2 size, Rect target, Rect marker)
    {
        var panel = new Rect((screen.width-size.x)/2,screen.height*.72f-size.y/2,size.x,size.y);
        if (target.width <= 0) return panel;
        // 优先就近向上或向下避让，给箭头动画和高亮框留白。
        float start = panel.y;
        for (int i=0; i<screen.height/4; i++)
        {
            panel.y = start + (i%2 == 0 ? 1 : -1) * ((i+1)/2) * 8;
            if (panel.y < 12 || panel.yMax > screen.height-12) continue;
            var padded = PartySkin.Inset(panel,-14);
            if (!padded.Overlaps(target) && !padded.Overlaps(marker)) return panel;
        }
        panel.y = 12;
        return panel;
    }

    internal void Draw(Rect target, bool rightClick, string instruction, string chapter, string objective)
    {
        title ??= PartySkin.Label(17,Gold,true,true);
        goal ??= PartySkin.Label(24,Color.white,true,true,true);
        key ??= PartySkin.Label(17,Ink,true,true);
        detail ??= PartySkin.Label(19,Color.white,true,true,true);
        var screen = new Rect(0,0,GameUi.Width,GameUi.Height);
        Rect marker = default;
        if (target.width > 0 && screen.Overlaps(target))
        {
            var text = new GUIContent(instruction);
            float w = Mathf.Clamp(detail.CalcSize(text).x+40,158,398);
            float h = Mathf.Max(76,detail.CalcHeight(text,w-28)+52);
            var (label,tip,angle) = Marker(screen,target,new Vector2(w,h));
            marker = Rect.MinMaxRect(Mathf.Min(label.x,tip.x-32),Mathf.Min(label.y,tip.y-32),
                Mathf.Max(label.xMax,tip.x+32),Mathf.Max(label.yMax,tip.y+32));
            Frame(target);
            Arrow(tip,angle);
            DrawBox(label);
            var badge = new Rect(label.center.x-52,label.y+8,104,26);
            PartySkin.Fill(badge,Gold,6);
            GUI.Label(badge,rightClick ? "右键点击" : "左键点击",key);
            GUI.Label(new Rect(label.x+14,label.y+38,w-28,h-46),text,detail);
        }
        var content = new GUIContent(objective);
        float width = Mathf.Clamp(Mathf.Max(goal.CalcSize(content).x+64, title.CalcSize(new GUIContent(chapter)).x+40),500,760);
        var panel = GoalPanel(screen,new Vector2(width,Mathf.Max(86,goal.CalcHeight(content,width-40)+54)),target,marker);
        DrawBox(panel);
        GUI.Label(new Rect(panel.x+10,panel.y+9,width-20,24),chapter,title);
        GUI.Label(new Rect(panel.x+20,panel.y+36,width-40,panel.height-48),content,goal);
    }

    // 访客面板中下方已有奖励和招募按钮，将提示移到面板上沿。
    internal void DrawVisitorStep(Rect target,string instruction)
    {
        title ??= PartySkin.Label(17,Gold,true,true);
        detail ??= PartySkin.Label(19,Color.white,true,true,true);
        float w=Mathf.Min(850,GameUi.Width-40);
        var panel=new Rect((GameUi.Width-w)*.5f,8,w,76);
        DrawBox(panel);
        GUI.Label(new Rect(panel.x+10,panel.y+6,w-20,25),"新手教程  ·  第一位英雄",title);
        GUI.Label(new Rect(panel.x+10,panel.y+32,w-20,36),instruction,detail);
        Frame(target);
        if(target.center.y>GameUi.Height*.7f)
            Arrow(new Vector2(target.center.x,target.yMin-10),90);
        else
            Arrow(new Vector2(target.xMin-10,target.center.y),0);
    }

    private static void DrawBox(Rect rect)
    {
        PartySkin.Fill(rect,Gold,10);
        PartySkin.Fill(PartySkin.Inset(rect,2),Ink,8);
    }

    private static void Frame(Rect r)
    {
        PartySkin.Fill(new Rect(r.x-3,r.y-3,r.width+6,3),Gold,0);
        PartySkin.Fill(new Rect(r.x-3,r.yMax,r.width+6,3),Gold,0);
        PartySkin.Fill(new Rect(r.x-3,r.y,3,r.height),Gold,0);
        PartySkin.Fill(new Rect(r.xMax,r.y,3,r.height),Gold,0);
    }

    private static void Arrow(Vector2 tip,float angle)
    {
        var previous = GUI.matrix;
        GUIUtility.RotateAroundPivot(angle,tip);
        tip.x += Mathf.Sin(Time.unscaledTime*5)*4;
        for (int edge=3; edge>=0; edge-=3)
        {
            Color color = edge > 0 ? Ink : Gold;
            PartySkin.Fill(new Rect(tip.x-68-edge,tip.y-9-edge,44+edge*2,18+edge*2),color,3);
            for (int i=0; i<28; i++)
                PartySkin.Fill(new Rect(tip.x-i-edge,tip.y-i-edge,2+edge*2,i*2+1+edge*2),color,0);
        }
        GUI.matrix = previous;
    }
}
