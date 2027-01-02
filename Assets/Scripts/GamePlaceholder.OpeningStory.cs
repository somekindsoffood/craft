using System;
using System.Collections.Generic;
using UnityEngine;

public sealed partial class GamePlaceholder
{
    // 0 表示没有待播放的剧情。只保存行号，角色、使者和契约都从本局恢复。
    private int openingLine;
    private OpeningScene openingScene;
    private enum OpeningPact { None, Civilian }
    private static OpeningPact InitialPact(ArtisanMaster master) => master switch
    {
        ArtisanMaster.Edrick => OpeningPact.Civilian,
        ArtisanMaster.Bruen => OpeningPact.Civilian,
        ArtisanMaster.Vera => OpeningPact.Civilian,
        _ => OpeningPact.None
    };

    private sealed class OpeningScene
    {
        internal readonly List<(string speaker,string text)> lines=new();
        internal readonly GameCharacter smith;
        internal readonly GuildOffice envoy;
        internal readonly OpeningPact pact;
        internal readonly Fealty.Contract draft;
        internal readonly Faction authority;
        internal bool skipAfterSigning;
        internal string signingError;
        internal readonly int arrival,departure,signature;
        internal readonly string title,place;
        internal readonly Texture2D frame=Resources.Load<Texture2D>("UI/StoryDialogue");
        // 独白与对话共用站位，姓名牌始终对齐发言者。
        internal static float SpeakerX(Rect box,bool player) => box.center.x+(player?-1:1)*box.width*.315f;
        internal static readonly Color32 Foil=new(247,206,132,255), Ivory=new(255,241,207,255);
        internal readonly GUIStyle speech=PartySkin.Label(27,Ivory,false,false,true),
            name=PartySkin.Label(23,Ivory,true,true), note=PartySkin.Label(18,new Color32(238,218,183,255),false,true),
            placeLabel=PartySkin.Label(16,Foil), hot=PartySkin.Label(18,Color.white,true,true),
            forward=PartySkin.Label(20,Foil,true), arrow=PartySkin.Label(34,Foil,true,true),
            guide=PartySkin.Label(34,new Color32(95,255,155,255),true,true),
            heading=PartySkin.Label(22,Ivory,true), ink=PartySkin.Label(19,new Color32(59,36,22,255),true),
            stamp=PartySkin.Label(18,new Color32(87,43,17,255),true,true),
            fine=PartySkin.Label(17,new Color32(75,46,29,255),false,false,true);

        private string lastSpeech;
        private readonly GUIContent caption=new();

        // 长句优先在靠近中间的标点后断行，避免把句号或几个孤字挤到下一行。
        internal GUIContent Caption(string text,Rect body)
        {
            if(lastSpeech==text) return caption;
            caption.text=lastSpeech=text;
            speech.fontSize=27;
            if(speech.CalcSize(caption).x<=body.width) return caption;
            int split=-1;
            float best=float.MaxValue;
            for(int i=1;i<text.Length-1;i++)
            {
                if("。！？；，".IndexOf(text[i])<0) continue;
                float before=speech.CalcSize(new GUIContent(text.Substring(0,i+1))).x;
                float after=speech.CalcSize(new GUIContent(text.Substring(i+1))).x;
                float score=Mathf.Abs(before-after)+(text[i]=='，'?100:0);
                if(before>body.width || after>body.width || score>=best) continue;
                best=score;
                split=i+1;
            }
            if(split>0) caption.text=text.Insert(split,"\n");
            while(speech.fontSize>20 && speech.CalcHeight(caption,body.width)>body.height) speech.fontSize--;
            return caption;
        }

        internal OpeningScene(GamePlaceholder game)
        {
            forward.alignment=TextAnchor.MiddleRight;
            var city=game.playerTeams.BaseCity;
            smith=game.blacksmithWorkshop.Artisan;
            var lord=authority=game.LocationFaction(city);
            envoy=game.guilds.Lord(lord);
            pact=InitialPact(smith.master);
            title=smith.master switch
            {
                ArtisanMaster.Edrick=>"第一枚钢印",
                ArtisanMaster.Bruen=>"最后一炉火",
                ArtisanMaster.Vera=>"第十七稿",
                _=>"落脚之地"
            };
            place=city.name+"  ·  铁匠铺";
            var source=Resources.Load<TextAsset>("Data/story");
            if(!source) { Debug.LogError("找不到开场对白 Data/story"); return; }
            var origin=smith.master.ToString();
            var oath=origin+"."+pact;
            bool read=false;
            foreach(var raw in source.text.Split('\n'))
            {
                string line=raw.Trim();
                if(line.Length==0 || line[0]=='#') continue;
                if(line[0]=='[')
                {
                    string key=line.Trim('[',']');
                    read=key==origin || pact!=OpeningPact.None && key==oath || key=="Apprentice" && game.Learning;
                    continue;
                }
                if(!read) continue;
                int cut=line.IndexOf('|');
                if(cut<1) continue;
                string text=line.Substring(cut+1).Replace("{城}",city.name).Replace("{领}",lord?.displayName??city.name)
                    .Replace("{期}",Fealty.Period.ToString()).Replace("{量}",Fealty.PerCategory.ToString())
                    .Replace("{约}",Fealty.Titles[0]);
                lines.Add((line.Substring(0,cut),text));
            }
            arrival=lines.FindIndex(x=>x.speaker=="使者");
            departure=lines.FindLastIndex(x=>x.speaker=="使者");
            signature=lines.FindIndex(x=>x.speaker=="契书");
            if(signature>=0 && pact==OpeningPact.Civilian && game.fealty.Find(0)==null)
            {
                // 预览与正式签约使用相同种子和日期，不修改效忠、声望或贡献。
                draft=new Fealty.Contract { tier=0 };
                draft.StartPeriod(city.race,game.BuildingDay,game.settings.seed);
            }
        }
    }

    // 跳过剧情也只到契书预览。只有签约按钮能提交。
    private void AdvanceOpening(bool skip=false)
    {
        var scene=openingScene;
        int next=skip?scene.lines.Count:openingLine;
        if(scene.draft!=null && fealty.Find(0)==null && next>=scene.signature)
        {
            scene.skipAfterSigning=skip;
            openingLine=scene.signature+1;
            return;
        }
        if(next>=scene.lines.Count)
        {
            openingLine=0;
            openingScene=null;
            return;
        }
        openingLine=next+1;
    }

    private void DrawOpeningStory(Rect view)
    {
        var s=openingScene??=new OpeningScene(this);
        int index=openingLine-1;
        if(index<0 || index>=s.lines.Count) { AdvanceOpening(true); return; }
        var line=s.lines[index];
        var signed=fealty.Find(0);
        bool signing=s.draft!=null && signed==null;
        bool document=index==s.signature && (signing || signed!=null);
        bool awaitingSignature=document && signing;
        float cx=view.center.x;
        var box=new Rect(cx-610,view.yMax-246,1220,216);
        var page=AtCenter(new Vector2(cx,(box.y+view.y+64)*.5f),948,432);
        var skip=new Rect(view.xMax-220,view.y+23,190,44);
        var back=new Rect(box.x+64,box.yMax-67,112,42);
        var next=new Rect(box.xMax-241,back.y,175,42);
        bool last=index==s.lines.Count-1;
        string action=last?"点火开工":index+1==s.signature && signing?"查看契约":document?"收好契书":"继续";
        var ev=Event.current;

        if(ev.type==EventType.Repaint)
        {
            workshopInterior??=Resources.Load<Texture2D>("UI/Town/shopBG");
            if(workshopInterior) GUI.DrawTexture(view,workshopInterior,ScaleMode.ScaleAndCrop);
            PartySkin.Fill(view,new Color32(18,10,13,document?(byte)184:(byte)105));
            HallGlyph(new Rect(view.x+38,view.y+28,48,48),Seal.Oath);
            GUI.Label(new Rect(view.x+98,view.y+21,380,32),"序章   ·   "+s.title,s.heading);
            GUI.Label(new Rect(view.x+99,view.y+52,380,26),s.place,s.placeLabel);
            if(!awaitingSignature) GUI.Label(skip,signing?"Esc    跳至签约":"Esc    跳过剧情",skip.Contains(ev.mousePosition)?s.hot:s.note);

            if(document)
                DrawOpeningCharter(s,page,signed??s.draft,awaitingSignature);
            else
            {
                bool pair=s.arrival>=0 && index>=s.arrival && index<=s.departure;
                bool narrator=line.speaker=="旁白";
                void Portrait(bool player,bool speaking)
                {
                    float side=Mathf.Min(360,box.y-view.y-86);
                    var art=new Rect(OpeningScene.SpeakerX(box,player)-side/2,box.y+28-side,side,side);
                    if(speaking)
                    {
                        partySkin.Glow(art.center,side*1.63f,new Color(1f,.64f,.23f,.55f));
                        partySkin.Glow(art.center,side*1.14f,new Color(1f,.82f,.44f,.42f));
                    }
                    var tint=GUI.color;
                    if(!speaking) GUI.color*=new Color(.49f,.47f,.5f,1);
                    if(player) DrawGuildSprite(art,ArtisanPortraitIndex(s.smith));
                    else if(s.envoy!=null)
                    {
                        var matrix=GUI.matrix;
                        GUI.matrix*=Matrix4x4.TRS(new Vector3(art.center.x*2,0,0),Quaternion.identity,new Vector3(-1,1,1));
                        DrawGuildOfficer(art,s.envoy);
                        GUI.matrix=matrix;
                    }
                    else DrawFactionBanner(AtCenter(art.center,side*.58f,side*.87f),LocationFaction(playerTeams.BaseCity));
                    GUI.color=tint;
                }
                Portrait(true,narrator || line.speaker=="工匠");
                if(pair) Portrait(false,narrator || line.speaker=="使者");
            }
            DrawOpeningBox(s,box,line.speaker,awaitingSignature
                ? s.signingError??"核对军需与交付期限后，点击契书右下角的「签约」，盖上你的工坊印记。"
                : line.text);
            if(index>0) GUI.Label(back,"‹   上一句",back.Contains(ev.mousePosition)?s.hot:s.note);
            if(!awaitingSignature)
            {
                bool hover=next.Contains(ev.mousePosition);
                s.forward.normal.textColor=s.forward.hover.textColor=hover?Color.white:OpeningScene.Foil;
                GUI.Label(new Rect(next.x,next.y,next.width-35,next.height),action,s.forward);
                float pulse=Mathf.Sin(Time.unscaledTime*3.2f)*3;
                GUI.Label(new Rect(next.xMax-25+pulse,next.y-2,25,next.height),"›",Learning?s.guide:s.arrow);
            }
        }

        if(awaitingSignature)
        {
            var sign=new Rect(page.xMax-203,page.yMax-54,174,44);
            if(WorkshopChoice(sign,"签约",true))
            {
                if(!SwearOath(playerTeams.BaseCity))
                    s.signingError="暂时无法签约，请检查基地所属势力和战斗状态。";
                else if(s.skipAfterSigning) AdvanceOpening(true);
                return;
            }
        }
        else if(GUI.Button(skip,GUIContent.none,GUIStyle.none)) { AdvanceOpening(true); return; }
        if(index>0 && GUI.Button(back,GUIContent.none,GUIStyle.none)) { openingLine--; return; }
        if(ev.type==EventType.KeyDown)
        {
            var key=ev.keyCode;
            ev.Use();
            if(awaitingSignature && key!=KeyCode.LeftArrow) return;
            if(key==KeyCode.Escape) AdvanceOpening(true);
            else if(key==KeyCode.LeftArrow && index>0) openingLine--;
            else if(key is KeyCode.Space or KeyCode.Return or KeyCode.KeypadEnter or KeyCode.RightArrow)
                AdvanceOpening();
            return;
        }
        if(!awaitingSignature && GUI.Button(view,GUIContent.none,GUIStyle.none)) AdvanceOpening();
    }

    private static void DrawOpeningBox(OpeningScene s,Rect box,string speaker,string text)
    {
        DrawCutout(box,s.frame,new Rect(11,200,1514,276));
        float x=speaker switch
        {
            "工匠"=>OpeningScene.SpeakerX(box,true), "使者"=>OpeningScene.SpeakerX(box,false), _=>box.center.x
        };
        var plate=AtCenter(new Vector2(x,box.y+9),328,50);
        DrawCutout(plate,s.frame,new Rect(169,729,1198,179));
        string label=speaker switch {"工匠"=>s.smith.displayName,"使者"=>"领主府使者","契书"=>Fealty.Titles[0],_=>"旁白"};
        GUI.Label(plate,label,s.name);
        var body=new Rect(box.x+72,box.y+45,box.width-144,99);
        GUI.Label(body,s.Caption(text,body),s.speech);
    }

    private void DrawOpeningCharter(OpeningScene s,Rect page,Fealty.Contract pact,bool unsigned)
    {
        StockLedger.Board(page,page.y+68,page.yMax-57);
        float x=page.x+42, y=page.y;
        DrawFactionBanner(new Rect(x-12,y+5,50,74),s.authority);
        GUI.Label(new Rect(x+52,y+4,280,60),pact.Title+(unsigned?"   ·   待签署":"   ·   已签署"),s.ink);
        GUI.Label(new Rect(page.xMax-460,y+4,425,60),s.authority.displayName+"   ·   "+s.smith.displayName,s.stamp);
        void Term(float left,float top,Seal icon,string text)
        {
            HallGlyph(new Rect(left,top,39,39),icon);
            GUI.Label(new Rect(left+48,top,380,39),text,s.ink);
        }
        float col=x+438;
        Term(x,y+79,Seal.Credit,$"首次签约 +{Fealty.InitialInfluence:N0} 贡献点，每回合 +{fealty.daily}");
        Term(col,y+79,Seal.Standing,$"宣誓声望 +{Fealty.JoinReputation}，按期交齐再加 {Fealty.StandingGain[0]}");
        Term(x,y+123,Seal.Market,"本势力材料"+Fealty.Discounts[0]+"，可用贡献点征兵");
        Term(col,y+123,Seal.Alliance,"共享外交，禁止攻击本势力");
        StockLedger.Seam(x,y+171,page.width-84);
        GUI.Label(new Rect(x,y+178,880,31),$"本期军需    ·    第 {pact.deadline} 回合结束前交齐    ·    每 {Fealty.Period} 回合续约",s.ink);
        for(int i=0;i<pact.orders.Count;i++)
        {
            var line=pact.orders[i];
            var gear=line.Definition;
            var icon=new Rect(x+i*438,y+212,76,76);
            BlueprintArt.Draw(icon,GetEquipmentIcon(gear));
            GUI.Label(new Rect(icon.xMax+16,icon.y,320,icon.height),$"{gear.rank} 阶{gear.category}   × {line.required}",s.ink);
        }
        GUI.Label(new Rect(x,y+292,878,77),
            $"基地战役支援有 50% 概率强制接取。到期按缺额扣除贡献点，最多 {Fealty.Income[0]*5} 点。\n贡献点降至 {Fealty.RecallAt} 召回征用部队，降至 {Fealty.ForfeitAt} 解除契约并扣除 {Fealty.LeaveReputation} 声望。",s.fine);
        GUI.Label(new Rect(page.x,page.yMax-56,page.width-(unsigned?200:0),49),"交付地点    ·    领主大厅　›　契约　›　"+pact.Title,s.stamp);
    }
}
