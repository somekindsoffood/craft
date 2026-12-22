using System.Linq;
using UnityEngine;

public sealed partial class GamePlaceholder
{
    // GuildArt 的设计尺寸为 800×336。上两行是八种柜格，下方是行业徽章和贡献币。
    private Texture2D guildArt;
    private GUIStyle shelfPrice, shelfQuantity, shelfCaption, shelfLegend;

    private void GuildArt(Rect dest, int x, int y, int w, int h)
    {
        if (Event.current.type!=EventType.Repaint) return;
        if (!guildArt) guildArt=Resources.Load<Texture2D>("UI/GuildArt");
        if (!guildArt) return;
        const float edge=.3f;
        GUI.DrawTextureWithTexCoords(dest,guildArt,new Rect((x+edge)/800f,1-(y+h-edge)/336f,
            (w-2*edge)/800f,(h-2*edge)/336f));
    }

    private void DrawGuildCoin(Rect rect) => GuildArt(rect,512,272,64,64);

    private void DrawGuildSeal(Rect rect,GuildOffice origin)
    {
        QuestArt.Seal(rect,origin.kind);
        if(origin.lord!=null)
            DrawFactionBanner(new Rect(rect.xMax-rect.width*.36f,rect.center.y,rect.width*.37f,rect.height*.56f),origin.lord);
    }

    private void DrawGuildCabinet()
    {
        shelfPrice ??= PartySkin.Label(18,PartySkin.Gold,true);
        shelfQuantity ??= PartySkin.Label(15,PartySkin.Cream,true,true);
        shelfCaption ??= PartySkin.Label(13,Color.white,true,true);
        shelfLegend ??= PartySkin.Label(15,PartySkin.Cream,true,true);
        int kind=(int)office.kind;
        PartySkin.Fill(new Rect(315,189,806,414),Walnut,5);
        for (int i=0;i<12;i++)
        {
            var rect=new Rect(318+i%4*200,192+i/4*136,200,136);
            GuildArt(rect,kind%4*200,kind/4*136,200,136);
            bool over=GUI.enabled && rect.Contains(Event.current.mousePosition);
            var plaque=new Rect(rect.x+27,rect.y+91,146,33);
            if (i>=office.Slots)
            {
                DrawGuildSeal(new Rect(rect.x+79,rect.y+21,42,42),office);
                PartySkin.Fill(rect,new Color(0,0,0,.43f));
                GUI.Label(plaque,GuildOffice.Ranks[office.OpenAt(i)]+"解锁",shelfLegend);
                continue;
            }

            var lot=office.lots[i];
            bool known=lot.OwnedPlan(inventory);
            if(over)
            {
                string grade=GuildOffice.Quality(i) switch {1=>"稀有",2=>"特供",_=>"常规"};
                guildTip=grade+(lot.secondary ? " · 次供" : " · 主供")+
                    (lot.sold ? " · 已兑换" : known ? " · 已获得" : $" · {lot.price:N0} 贡献")+"\n"+Bundle(lot);
            }
            if(!lot.sold && !known && GUI.Button(rect,GUIContent.none,GUIStyle.none))
            {
                var issuer=office;
                AskGuild($"消耗 {lot.price:N0} 贡献，领取以下物品\n"+Bundle(lot),
                    ()=>
                    {
                        bool available = !lot.sold;
                        var message = issuer.Exchange(lot,BuildingDay,inventory,craftBlessing,guilds.rng);
                        if (available && lot.sold) PracticeAction(PracticeEvent.Exchange);
                        return message;
                    });
            }
            if (over && !lot.sold && !known) PartySkin.Fill(PartySkin.Inset(rect,2),new Color(1,.88f,.55f,.14f),5);
            DrawShelfGoods(rect,lot,over && !lot.sold && !known);
            if(lot.sold || known)
            {
                PartySkin.Fill(rect,new Color(0,0,0,.55f));
                GUI.Label(plaque,lot.sold ? "已兑换" : "已获得",shelfLegend);
                continue;
            }
            GUI.Label(new Rect(rect.x+68,rect.y+68,64,22),"×"+lot.goods.Sum(x=>x.quantity),shelfQuantity);
            string cost=lot.price.ToString("N0");
            float width=shelfPrice.CalcSize(new GUIContent(cost)).x+32;
            float left=plaque.center.x-width/2;
            DrawGuildCoin(new Rect(left,plaque.y+3,27,27));
            GUI.Label(new Rect(left+32,plaque.y,width,33),cost,shelfPrice);
        }
    }

    private void DrawShelfGoods(Rect cell,GuildLot lot,bool hover)
    {
        if (Event.current.type!=EventType.Repaint) return;
        var first=lot.goods[0];
        var light=PartySkin.QualityLight(first);
        var center=new Vector2(cell.center.x,cell.y+(hover ? 34 : 37));
        // 背包同色的柔光与品质字样，物品轮廓周围保持透明。
        var old=GUI.color;
        partySkin.Glow(center,hover ? 118 : 104,light);
        int visible=Mathf.Min(3,lot.goods.Count);
        float size=(visible==1 ? 62 : 42)+(hover ? 4 : 0);
        for(int j=0;j<visible;j++)
        {
            float dx=(j-(visible-1)*.5f)*27;
            GuildIcon(new Rect(center.x+dx-size/2,center.y-size/2+Mathf.Abs(dx)*.17f,size,size),lot.goods[j]);
        }

        if (lot.goods.Any(x=>x.item!=null && demand.Contains(x.item.definitionId)))
            DrawPin(new Rect(cell.x+3,cell.y+4,19,19));
        int rank=first.equipment?.rank ?? first.item.rank;
        string info=first.equipment?.QualityLabel ??
            (InventorySystem.IsMaterial(first.item.type) ? first.item.QualityLabel : "");
        if(lot.goods.Count>1) info=lot.goods.Count+"项";
        else if(lot.product is GuildProduct.Plan or GuildProduct.GemPlan) info="图纸";
        else if(lot.product==GuildProduct.Rune) info=first.item.runeAttributes.magic+"魔";
        else if(lot.product==GuildProduct.Chest) info=TreasureChest.SizeLabel(first.item.definitionId);
        var right=new Rect(cell.x+139,cell.y+46,48,22);
        GUI.Label(new Rect(cell.x+13,cell.y+46,48,22),rank+"阶",shelfCaption);
        GUI.color=Color.Lerp(light,Color.white,.32f);
        GUI.Label(right,info,shelfCaption);
        GUI.color=old;
    }
}
