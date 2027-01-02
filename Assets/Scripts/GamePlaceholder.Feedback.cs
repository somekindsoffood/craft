using System.Collections.Generic;
using UnityEngine;

public sealed partial class GamePlaceholder
{
    private const string BattleNoticeKey = "Craft.Alert.Battle", CraftNoticeKey = "Craft.Alert.Quality";
    private int craftThreshold = -1;
    private bool notifyBattle;
    private void LoadNotices()
    {
        notifyBattle = PlayerPrefs.GetInt(BattleNoticeKey,1) != 0;
        craftThreshold = Mathf.Clamp(PlayerPrefs.GetInt(CraftNoticeKey,(int)EquipmentQuality.Excellent),0,9);
    }

    private void DrawNoticeSettings(Rect area)
    {
        var toggle = partySkin.SettingSwitch(new Rect(area.x,area.y,area.width,30),notifyBattle,"遭遇战斗时提醒");
        if (toggle != notifyBattle) { notifyBattle = toggle; PlayerPrefs.SetInt(BattleNoticeKey,toggle?1:0); }
        GUI.Label(new Rect(area.x,area.y+37,150,29),"制造完成提醒",labelStyle);
        int change = 0;
        if (partySkin.Button(new Rect(area.x+154,area.y+34,34,33),"‹")) change=-1;
        if (partySkin.Button(new Rect(area.xMax-34,area.y+34,34,33),"›")) change=1;
        if (change!=0)
        {
            craftThreshold=(craftThreshold+10+change)%10;
            PlayerPrefs.SetInt(CraftNoticeKey,craftThreshold);
        }
        GUI.Label(new Rect(area.x+191,area.y+37,area.width-227,28),craftThreshold==9 ? "关闭" :
            EquipmentQualityRules.Label((EquipmentQuality)craftThreshold)+"及以上",partySkin.strong);
    }

    private sealed class Alert
    {
        public string title;
        public float until;
        public List<(string id,int count)> icons;
    }
    private readonly List<Alert> alerts = new();
    private void AlertPlayer(string title, List<(string,int)> icons=null)
    {
        alerts.Add(new Alert {title=title, icons=icons, until=Time.unscaledTime+5});
    }
    private void NotifyBattle(PlayerTeam team)
    {
        if (notifyBattle) AlertPlayer(team.Name+"  ·  遭遇战斗");
    }
    private void NotifyCraft(BlacksmithJob job)
    {
        ledger.products++;
        if (!job.IsBlueprintJob || job.IsGemBlueprintJob || job.equipment==null || craftThreshold<0 ||
            (int)job.equipment.quality<craftThreshold) return;
        AlertPlayer($"制造完成   {job.equipment.QualityLabel} · {job.equipment.displayName}",
            new(){(job.equipment.definitionId,job.OutputCount)});
    }

    private void RewardWindow(string label, string text, List<(string,int)> icons)
    {
        AlertPlayer(label+"   ·   "+text,icons);
    }

    private const string CoinId = "$gold";
    private void DrawGoodsIcon(Rect cell, InventoryItem entry, string paper = null)
    {
        string id = paper ?? entry?.equipment?.definitionId ?? entry?.item?.definitionId;
        if (id == null || Event.current.type != EventType.Repaint) return;
        if (cell.width >= 30)
        {
            if (entry?.equipment != null) partySkin.DrawQuality(cell,entry.equipment);
            else if (entry?.item != null) partySkin.DrawItemQuality(cell,entry.item);
        }
        DrawResource(PartySkin.Inset(cell,1),id);
        if (cell.Contains(Event.current.mousePosition))
            craftTip = ItemKinds.Hover(id,entry?.displayName ?? ItemRegistry.Find(id)?.displayName);
    }

    private void DrawResource(Rect rect,string id) => DrawResource(rect,id,true);
    private void DrawWorkshopResource(Rect rect,string id) => DrawResource(rect,id,false);

    private void DrawResource(Rect rect,string id,bool showKind)
    {
        if (string.IsNullOrEmpty(id) || Event.current.type != EventType.Repaint) return;
        if (id == CoinId) { DrawMapSymbol(rect,(int)LocationSymbol.Economy,false); return; }
        if (CraftRelic.Find(id) is CraftRelic relic)
        {
            partySkin.Relic(rect,relic);
            if(showKind) ItemKinds.Draw(rect,ItemKinds.Kind.特殊物品);
            return;
        }
        var gear = EquipmentRegistry.Find(id);
        var icon = gear != null ? GetEquipmentIcon(gear) : GetItemIcon(id);
        if (icon!=null) GUI.DrawTexture(rect,icon,ScaleMode.ScaleToFit);
        else if (!ItemIconAtlas.TryDraw(rect,id) && inventory?.TryDrawItemIcon(rect,id,false)!=true)
        {
            if (ItemRegistry.Find(id) is ItemDefinition def) partySkin.ItemEmblem(rect,def.type);
            else partySkin.DrawEmblem(rect,PartySkin.Emblem.Book);
        }
        if(showKind) ItemKinds.Draw(rect,id);
        if (rect.Contains(Event.current.mousePosition) && ItemKinds.Identify(id)==ItemKinds.Kind.基础材料)
            craftTip=ItemKinds.Hover(id,ItemRegistry.Find(id).displayName);
        DemandMark(rect,id);
    }

    // 消息只在重绘阶段绘制，交易、教学和地图的点击都能穿过提示层。
    private void DrawAlerts()
    {
        if (Event.current.type!=EventType.Repaint || gameSettingsOpen || partySkin==null) return;
        alerts.RemoveAll(x=>x.until<=Time.unscaledTime);
        float y=GameUi.Height-99;
        const float w=376;
        for(int i=alerts.Count-1;i>=0;i--)
        {
            var a=alerts[i];
            int count=a.icons?.Count ?? 0;
            var style=alertStyle ??= PartySkin.Label(16,PartySkin.Cream,true,false,true);
            float h=Mathf.Max(23,style.CalcHeight(new GUIContent(a.title),w-30));
            float height=h+22+((count+5)/6)*55;
            if (y-height<68) break;
            // 让出下一回合上方的常驻操作区。
            float margin=AtShopTurn || (!cityInterfaceOpen && ShowMapShortcuts) ? 100 : 14;
            Rect box=new(GameUi.Width-w-margin,y-height,w,height);
            if (Teaching && box.Overlaps(guideRect)) box.x=12;
            PartySkin.Fill(box,new Color32(25,44,45,245),8);
            PartySkin.Fill(new Rect(box.x,box.y+5,4,height-10),PartySkin.Gold,2);
            GUI.Label(new Rect(box.x+15,box.y+9,w-30,h+3),a.title,style);
            for(int j=0;j<count;j++)
            {
                var (id,n)=a.icons[j];
                var cell=new Rect(box.x+14+58*(j%6),box.y+14+h+55*(j/6),51,51);
                PartySkin.Fill(cell,new Color32(243,227,192,245),5);
                DrawResource(PartySkin.Inset(cell,3),id);
                if(n>0)
                {
                    var tag=new Rect(cell.x+10,cell.yMax-17,41,17);
                    PartySkin.Fill(tag,PartySkin.Teal,4);
                    GUI.Label(tag,"×"+n,partySkin.level);
                }
            }
            y-=height+6;
        }
    }
    private void SkillMark(Rect cell,GameCharacter person)
    {
        if (person?.Role != CharacterRole.Craftsman || ArtisanGrowth.Points(person)<=0) return;
        partySkin.SkillAlert(cell);
    }
    // 只保存待展示的收据，确认按钮不触发发奖。一次更新中可能完成多个阶段。
    private readonly Queue<(Practice stage, string summary, List<(string id,int count)> icons)> practiceDialogs = new();
    private bool CompletionOpen => practiceDialogs.Count > 0 && !battleViewOpen && !gameSettingsOpen && decision == null;
    private void DrawCompletion()
    {
        var receipt = practiceDialogs.Peek();
        var task = PracticeProgress.Tasks[(int)receipt.stage];
        int count = receipt.icons.Count;
        int rows = (count+5)/6;
        float h = 276 + rows * 94;
        Rect panel = new((GameUi.Width-660)/2,(GameUi.Height-h)/2,660,h);
        PartySkin.Fill(new Rect(0,0,GameUi.Width,GameUi.Height),new Color32(14,20,24,158));
        partySkin.Panel(panel);
        GUI.BeginGroup(panel);
        partySkin.Banner(new Rect(12,12,636,58));
        GUI.Label(new Rect(32,24,530,34),$"任务完成    ·    {task.title}",partySkin.onJade);
        bool close = partySkin.Button(new Rect(596,24,38,34),"×");
        GUI.Label(new Rect(34,80,592,54),task.ending,partySkin.body);
        receiptStyle ??= PartySkin.Label(16,PartySkin.Teal,true,true,true);
        GUI.Label(new Rect(34,133,592,48),"已获得   "+receipt.summary,receiptStyle);
        for(int i=0;i<count;i++)
        {
            var (id,n) = receipt.icons[i];
            float left = (660-94*Mathf.Min(count-i/6*6,6))/2f;
            Rect cell = new(left+94*(i%6)+6,190+94*(i/6),82,82);
            partySkin.Tile(cell,false,false);
            DrawResource(PartySkin.Inset(cell,7),id);
            if (n>0)
            {
                Rect tag = new(cell.xMax-62,cell.yMax-21,60,20);
                PartySkin.Fill(tag,PartySkin.Teal,4);
                GUI.Label(tag,"×"+n.ToString("N0"),partySkin.level);
            }
            if (cell.Contains(Event.current.mousePosition))
                craftTip = id==CoinId ? "金币" : ItemRegistry.Find(id)?.displayName;
        }
        if (partySkin.Button(new Rect(240,h-64,180,42),"继续",true) || close) practiceDialogs.Dequeue();
        GUI.EndGroup();
    }

    private GUIStyle receiptStyle, alertStyle;
}
