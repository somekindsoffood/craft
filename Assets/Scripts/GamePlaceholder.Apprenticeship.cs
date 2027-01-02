using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;

// 自由任务只响应成功结算的游戏事件。进度和奖励发放记录随原教学存档保存。
internal enum Practice { Gather, Process, Earn, Quality, Gem, Allegiance, Camp, Guild, Style, Rune, Finished }
internal enum PracticeEvent { Harvest, Process, Income, Quality, Cut, Socket, Borrow, Camp, Commission, Exchange, Style, Rune }

[Serializable]
internal sealed class PracticeProgress
{
    internal Practice stage;
    internal int amount;
    internal bool folded, dismissed, scrollFallback;
    [System.Runtime.Serialization.OptionalField] internal string[] receipts;
    internal static readonly (string title, string guide, string ending)[] Tasks =
    {
        ("寻一处矿脉", "带队寻找任意野外资源点，右键选择采集，等第一批材料入包。遇到守卫时先赢得战斗。",
            "第一批收获已经装车。稳定的原料供应让你有余力打磨装备，去试试加工吧。"),
        ("再淬一火", "在铁匠铺的「加工」工位，选一件有剩余加工次数的装备，完成一次精锻或凹槽升级。尝试完成即计入。",
            "你已懂得怎样利用有限的加工次数。接下来，试着把手艺变成一笔周转金。"),
        ("第一桶金", "从本阶段开始累计赚取 5,000 金币。柜台、交易、委托、战斗和地点收入都算，花费不扣进度。",
            "这笔收入足够工坊再开几炉了。用刚领到的原料练练手，再挑好料打造一件得意之作吧。"),
        ("精良之作", "亲手制造一件精良或更高品质的装备，事后精锻不计入。\n先用普通原料反复打造同款装备，提升图纸熟练度。再挑选高品质原料，安排掌握对应装备专精的工匠，开启精密制造。\n升级图纸品质线、提高同阶收藏进度、使用圣遗物或开启锻造之神赐福，也能提升出品品质。",
            "这件作品足以挂在店里最显眼的位置。接下来，用一颗亲手加工的宝石赋予装备新的技能。"),
        ("点亮宝石", "在「加工」制作一颗宝石，再到「科学」给有合适凹槽的装备镶嵌宝石。没有凹槽可先在加工工位升级。",
            "宝石在灯下亮了起来。把新装备交给英雄，去检验队伍的实战本领吧。"),
        ("效忠势力", "独自求生不容易，招兵和养兵都很贵。前往基地城市的领主大厅签约，再用贡献点租借一支编队。每十天须交付自制装备。长期来看，培养英雄、改善装备的收益远高于维持大量士兵。此任务可在任务页跳过。",
            "军队能守住道路，合适的装备能让英雄走得更远。准备好后试着扫清一座营地。"),
        ("扫清营地", "在世界地图上选一座战力合适的野怪营地，带队消灭守军。击败路过的野怪不算清剿。",
            "附近的道路又安全了。行会正在寻找值得托付差事的伙伴，去听听他们的委托吧。"),
        ("行会的朋友", "在城市行会大厅完成一份行会委托并领取报酬，使用贡献兑换任意一份货柜供应。两项顺序不限。",
            "你已经学会用贡献换取物资。挑一件满意的装备，给它添上属于工坊的纹样吧。"),
        ("匠心纹章", "解锁「装饰」工位，安排掌握相应技能的工匠，选有装饰点的装备和对应材料完成一次装饰。",
            "纹章让装备有了独特的样貌。最后，试着让符文的力量也留在作品上。"),
        ("符文落定", "在「魔法与装饰」给有空槽和魔力的装备添加残片。完工后点「下一回合」上方的符文选择，或入队前点骰子随机选取。",
            "从第一把铁剑到今天的符文装备，你已经能独立经营工坊、带队远征了。往后的路由你决定，愿你的炉火长明！")
    };

    internal bool Finished => stage == Practice.Finished;
    internal string Progress => stage switch
    {
        Practice.Earn => $"累计收入  {amount:N0} / 5,000",
        Practice.Gem => $"宝石加工 {amount & 1}/1    装备镶嵌 {(amount >> 1) & 1}/1",
        Practice.Guild => $"领取委托报酬 {amount & 1}/1    贡献兑换 {(amount >> 1) & 1}/1",
        _ => "进度  0 / 1"
    };
    // 旧档的已结算阶段沿用原有金额，不能用现在的图纸库存倒推当时发了什么。
    private static readonly int[] legacyCoins = { 800,1000,1200,1600,2000,0,2400,2600,3000,5000 };
    internal void UpgradeLegacyTasks()
    {
        int index = (int)Practice.Allegiance;
        if (receipts != null)
        {
            var old = receipts.ToList();
            old.Insert(index, null);
            receipts = old.ToArray();
        }
        if ((int)stage >= index) stage++;
    }
    internal bool Skipped(int index) => index == (int)Practice.Allegiance && receipts?[index] == null;
    internal string Reward(int index) => Skipped(index)
        ? "未领奖" : receipts?[index] ?? $"{legacyCoins[index]:N0} 金币" + ((Practice)index switch {
        Practice.Quality => scrollFallback ? "、升星卷轴 ×5、赤榴石 ×1" : "、余烬图纸、赤榴石 ×1",
        Practice.Style => "、战斗魔力残片（3级倾向）×1",
        Practice.Rune => "、升星卷轴 ×15",
        _ => ""
    });
    internal string Intro => stage == Practice.Gather ?
        "做得好！七章教学已经完成，你掌握了基本操作。现在可以自由探索。以下任务不限时，随时可收起或继续。" :
        Skipped((int)stage-1) ? "已跳过效忠教学。今后仍可在基地领主大厅签约，准备好后去清剿营地吧。" :
        $"已完成「{Tasks[(int)stage-1].title}」。\n{Tasks[(int)stage-1].ending}";

    internal bool Accept(PracticeEvent action, int income)
    {
        switch (stage,action)
        {
            case (Practice.Gather,PracticeEvent.Harvest):
            case (Practice.Process,PracticeEvent.Process):
            case (Practice.Quality,PracticeEvent.Quality):
            case (Practice.Allegiance,PracticeEvent.Borrow):
            case (Practice.Camp,PracticeEvent.Camp):
            case (Practice.Style,PracticeEvent.Style):
            case (Practice.Rune,PracticeEvent.Rune): break;
            case (Practice.Earn,PracticeEvent.Income):
                amount += Mathf.Clamp(income,0,5000-amount);
                if (amount < 5000) return false;
                break;
            case (Practice.Gem,PracticeEvent.Cut): amount |= 1; return false;
            case (Practice.Gem,PracticeEvent.Socket): if (amount != 1) return false; break;
            case (Practice.Guild,PracticeEvent.Commission):
            case (Practice.Guild,PracticeEvent.Exchange):
                amount |= action == PracticeEvent.Commission ? 1 : 2;
                if (amount != 3) return false;
                break;
            default: return false;
        }
        stage++;
        amount = 0;
        return true;
    }
}

public sealed partial class GamePlaceholder
{
    private PracticeProgress PracticeState => LessonState?.step == Lesson.Complete
        ? LessonState.practice ??= new PracticeProgress() : null;
    // 预览与实际发放共用配方。预览不创建物品，也不改变图纸解锁状态。
    private sealed class TutorialRewards
    {
        private readonly GamePlaceholder game;
        private readonly bool grant;
        private readonly List<string> lines = new();
        internal readonly List<(string,int)> icons = new();
        internal TutorialRewards(GamePlaceholder game, bool grant) { this.game = game; this.grant = grant; }
        public override string ToString() => string.Join("、", lines);

        internal void Coins(int count)
        {
            if (count <= 0) return;
            if (grant) { game.gold += count; game.ledger.income+=count; }
            icons.Add((CoinId,count));
            lines.Add($"{count:N0} 金币");
        }

        internal void Item(string id, int count)
        {
            var def = ItemRegistry.Find(id);
            if (grant) game.inventory.Receive(def.CreateInstance().ToInventoryItem(count));
            icons.Add((id,count));
            lines.Add($"{def.displayName} ×{count}");
        }

        internal void Supplies(int count)
        {
            Item(ProcessingSupplyRules.ItemId(ProcessingSupplyKind.Whetstone, 1), count);
            Item(ProcessingSupplyRules.ItemId(ProcessingSupplyKind.Sandpaper, 1), count);
        }

        internal void Scrolls(int count) => Item(EquipmentBlueprintItemRules.ScrollId, count);

        internal void Materials(EquipmentDefinition recipe, int sets)
        {
            if (grant)
                foreach (var part in recipe.materialRequirements)
                {
                    var item = ItemRegistry.CreateInstance(part.id);
                    item.SetQuality(ItemQuality.Normal);
                    icons.Add((part.id,part.amount*sets));
                    game.inventory.Receive(item.ToInventoryItem(part.amount * sets));
                }
            lines.Add($"{recipe.displayName}用普通原料 ×{sets}套");
        }

        internal void Plan(int tier, EquipmentType preferred, int sets = 0)
        {
            var plans = EquipmentRegistry.Definitions.Where(d => d.rank == tier &&
                d.materialRequirements.Count > 0 && !game.inventory.Blueprints.HasBlueprint(d.id));
            var recipe = plans.FirstOrDefault(d => d.type == preferred) ?? plans.FirstOrDefault();
            if (recipe == null) Scrolls(5 * tier);
            else
            {
                if (grant) game.inventory.Blueprints.Grant(recipe.id);
                icons.Add((EquipmentBlueprintItemRules.GetItemId(recipe.id),0));
                lines.Add($"{recipe.displayName}图纸");
            }
            if (sets > 0) Materials(recipe ?? EquipmentRegistry.Find(Sword), sets);
        }

        internal void GemKit()
        {
            var gem = GemRegistry.Find("gem_1");
            if (game.inventory.Blueprints.HasBlueprint("gem_1")) Scrolls(5);
            else
            {
                if (grant) game.inventory.Blueprints.Grant("gem_1");
                icons.Add((GemBlueprintItemRules.GetItemId("gem_1"),0));
                lines.Add(gem.displayName + "图纸");
            }
            foreach (var part in gem.materialRequirements) Item(part.definitionId, part.amount);
        }

        internal void Chest(int tier, int theme, ChestSize size)
        {
            lines.Add(grant ? TreasureChest.Award(game.inventory,
                TreasureChest.Create(theme, size, tier, game.playerLootRandom), game.craftBlessing, icons)
                : ItemRegistry.Find(TreasureChest.ThemeId(tier, theme, size)).displayName);
            if (!grant) icons.Add((TreasureChest.ThemeId(tier,theme,size),1));
        }

        internal void BattleShard()
        {
            var shard=ManaShard.Get(1,3,(int)RuneType.Battle);
            if(grant) game.inventory.Receive(shard.item.CreateInstance().ToInventoryItem());
            icons.Add((shard.item.id,1));
            lines.Add(shard.Label+" ×1");
        }
    }

    private string PracticeReward(Practice stage, bool grant)
    {
        var rewards = new TutorialRewards(this, grant);
        switch (stage)
        {
            case Practice.Gather: rewards.Supplies(6); break;
            case Practice.Process: rewards.Plan(1, EquipmentType.Helmet, 10); break;
            case Practice.Earn: rewards.Materials(EquipmentRegistry.Find(Sword), 16); break;
            case Practice.Quality: rewards.GemKit(); rewards.Coins(1000); break;
            case Practice.Gem: rewards.Chest(2, 2, ChestSize.Small); break;
            case Practice.Allegiance: rewards.Scrolls(5); break;
            case Practice.Camp: rewards.Plan(2, EquipmentType.Armor); rewards.Chest(1, 1, ChestSize.Medium); break;
            case Practice.Guild:
                rewards.Item(ItemRegistry.Definitions.First(d => d.type == ItemType.Decoration &&
                    d.rank == 1 && d.decorationAttributes.race == DecorationRace.Human).id, 40);
                rewards.Coins(1000);
                break;
            case Practice.Style: rewards.BattleShard(); rewards.Coins(1000); break;
            case Practice.Rune: rewards.Chest(3, 2, ChestSize.Large); rewards.Scrolls(15); break;
        }
        if (grant) practiceDialogs.Enqueue((stage,rewards.ToString(),rewards.icons));
        return rewards.ToString();
    }

    private void PracticeAction(PracticeEvent action, int income=0)
    {
        var state = PracticeState;
        if (state == null || !state.Accept(action,income)) return;
        var done = state.stage - 1;
        int index = (int)done;
        state.receipts ??= new string[PracticeProgress.Tasks.Length];
        state.receipts[index] = PracticeReward(done, true);

        CraftAudio.Play(Cue.CommissionReward);
        if (state.stage == Practice.Allegiance && fealty.loans.Exists(l=>!l.recalled))
            PracticeAction(PracticeEvent.Borrow);
    }

    private void PracticeJob(BlacksmithJob job)
    {
        if (PracticeState == null) return;
        var gear = job.equipment;
        if (job.IsGemBlueprintJob)
        {
            if (job.gem != null) PracticeAction(PracticeEvent.Cut);
        }
        else if (job.IsBlueprintJob)
        {
            if (gear.quality >= EquipmentQuality.Excellent) PracticeAction(PracticeEvent.Quality);
        }
        else if (job.function == BlacksmithFunction.Processing &&
            job.processingOption is EquipmentProcessingOption.Polish or EquipmentProcessingOption.Socket)
            PracticeAction(PracticeEvent.Process);
        else if (job.function == BlacksmithFunction.Socketing && gear.SocketedGem != null)
            PracticeAction(PracticeEvent.Socket);
        else if (job.function == BlacksmithFunction.Decoration && !job.decorationFailed && gear.decorationStyleRank > 0)
            PracticeAction(PracticeEvent.Style);
        else if (job.function == BlacksmithFunction.Enchanting && job.processingOption == EquipmentProcessingOption.Enchant &&
            job.runes.Count > 0 && job.runes.All(r=>gear.socketedRunes.Any(x=>x.instanceId==r.instanceId)))
            PracticeAction(PracticeEvent.Rune);
    }

    private void EarnGold(int value)
    {
        gold += value;
        RecordIncome(value);
    }

    private void RecordIncome(int value)
    {
        if(value>0 && ledger.initialized) ledger.income+=value;
        PracticeAction(PracticeEvent.Income,value);
    }

    private GUIStyle practiceText,practiceHeader;
    private bool practiceJournal;
    private Vector2 practiceScroll;

    private void DrawPracticeJournal(Rect panel, PracticeProgress state)
    {
        float width = Mathf.Min(795, panel.width - 22);
        int count = (int)state.stage;
        const float entry = 112;
        float card = state.stage is Practice.Quality or Practice.Allegiance ? 380 : 294;
        practiceScroll = GUI.BeginScrollView(panel,practiceScroll,
            new Rect(0,0,width,card+entry*count));
        DrawPractice(state,new Rect(0,0,width,0),true);
        if (state.stage == Practice.Allegiance && partySkin.Button(new Rect(width-166,card-49,158,40),"跳过效忠教学"))
        {
            state.stage = Practice.Camp;
            state.amount = 0;
            practiceScroll = Vector2.zero;
        }
        float y = state.Finished ? 175 : card;
        for(int i=count-1;i>=0;i--)
        {
            var step = PracticeProgress.Tasks[i];
            var row = new Rect(0,y,width,entry-7);
            partySkin.Panel(row,true);
            GUI.Label(new Rect(14,y+6,width-28,28),$"{(state.Skipped(i)?"已跳过":"已完成")}   {i+1}. {step.title}    ·    {state.Reward(i)}",partySkin.strong);
            GUI.Label(new Rect(14,y+36,width-28,60),state.Skipped(i) ? "今后仍可在基地领主大厅查看并签署契约。" : step.ending,partySkin.body);
            y+=entry;
        }
        GUI.EndScrollView();
    }
    private bool PracticeVisible => PracticeState is { dismissed:false } && activeBottomTab<0 &&
        !MapOverlayOpen && decision==null && !DeliveryOpen && !dragging;

    private void DrawPractice(PracticeProgress state, Rect box, bool journal)
    {
        practiceText ??= PartySkin.Label(16,Color.white,false,false,true);
        practiceHeader ??= PartySkin.Label(18,new Color32(255,215,127,255),true,false,true);
        int i=(int)state.stage;
        bool done=state.Finished, closed=!journal && state.folded;
        string title=done ? "自由任务 · 全部完成" : $"自由任务 {i+1}/{PracticeProgress.Tasks.Length}   {PracticeProgress.Tasks[i].title}";
        float width=box.width-32;
        var intro=new GUIContent(state.Intro);
        var guide=new GUIContent(done ? "" : PracticeProgress.Tasks[i].guide);
        string expected = done || !journal ? "" : PracticeReward(state.stage, false);
        var reward=new GUIContent(done ? "" : "奖励  "+expected);
        float H(GUIStyle style,GUIContent text)=>Mathf.Ceil(style.CalcHeight(text,width))+5;
        float first=H(practiceText,intro), second=H(practiceText,guide), last=journal ? H(practiceHeader,reward) : 0;
        box.height=closed ? 42 : 57+first+(done ? 0 : second+last+52);
        PartySkin.Fill(box,new Color32(33,34,31,239),8);
        GUI.Label(new Rect(box.x+16,box.y+6,width-68,30),title,practiceHeader);
        if (!journal && partySkin.Button(new Rect(box.xMax-68,box.y+6,60,30),closed ? "展开" : done ? "关闭" : "收起"))
        {
            if (done && !closed) state.dismissed=true;
            else state.folded=!state.folded;
        }
        if (closed) return;
        float y=box.y+44;
        GUI.Label(new Rect(box.x+16,y,width,first),intro,practiceText);
        if (done) return;
        y+=first+4;
        PartySkin.Fill(new Rect(box.x+16,y,width,1),new Color32(178,145,91,255),0);
        y+=10;
        GUI.Label(new Rect(box.x+16,y,width,second),guide,practiceText);
        string progress = state.stage == Practice.Allegiance ?
            $"效忠势力  {(fealty.realm==null?0:1)}/1    租借编队  0/1   ·   可选" : state.Progress;
        GUI.Label(new Rect(box.x+16,y+second,width,27),progress,practiceText);
        if (journal) GUI.Label(new Rect(box.x+16,y+second+32,width,last),reward,practiceHeader);
    }

    private Rect PracticeBox => new(GameUi.Width-410,106,392,0);
    private bool OverPracticeToggle(Vector2 pos) => PracticeVisible &&
        new Rect(PracticeBox.xMax-68, PracticeBox.y+6,60,30).Contains(pos);
}
