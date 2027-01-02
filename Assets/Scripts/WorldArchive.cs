using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization;
using UnityEngine;

// 世界、队伍、任务和工坊共享对象。编号按引用分配，先注册对象再填字段，环形引用也能恢复。
// 只按程序声明的具体字段类型读写，文件不能指定要实例化的类型、构造函数或委托。
internal sealed class WorldArchive
{
    private sealed class Identity : IEqualityComparer<object>
    {
        public new bool Equals(object a, object b) => ReferenceEquals(a, b);
        public int GetHashCode(object value) => RuntimeHelpers.GetHashCode(value);
    }

    private readonly Dictionary<object, int> ids = new(new Identity());
    private readonly List<object> objects = new() { null };
    private readonly Dictionary<Type, FieldInfo[]> layouts = new();
    private readonly BinaryReader input;
    private readonly BinaryWriter output;
    private const int MaxCount = 1000000;
    private int budget = 4000000;

    public WorldArchive(BinaryWriter writer) => output = writer;
    public WorldArchive(BinaryReader reader) => input = reader;

    private static bool Persistent(FieldInfo field)
    {
        // 背包确认框仅供当次操作，读档不能恢复未确认的丢弃。
        if (field.DeclaringType == typeof(InventorySystem) && field.IsNotSerialized) return false;
        // 切割结果仅用于当次完工动画，存档中的在制订单只需保存原石、模式及进度。
        if (field.DeclaringType == typeof(BlacksmithJob) && field.Name==nameof(BlacksmithJob.cutResults)) return false;
        // 只保存已下单的配置，配方预览可从当前装配重新计算。
        if (field.DeclaringType == typeof(BlacksmithWorkshopSystem) && (field.Name==nameof(BlacksmithWorkshopSystem.LessonForge) || field.Name=="forgePreviews" || field.Name==nameof(BlacksmithWorkshopSystem.EffectsSample))) return false;
        // 世界模式从已有的地形版本恢复，保持旧档字段顺序。
        if (field.DeclaringType == typeof(GeneratedWorld) && field.Name == nameof(GeneratedWorld.districts) ||
            field.DeclaringType == typeof(PlayerTeamSystem) && field.Name == nameof(PlayerTeamSystem.garrisonOnly))
            return false;
        Type t = field.FieldType;
        if (typeof(Delegate).IsAssignableFrom(t) || typeof(UnityEngine.Object).IsAssignableFrom(t)
            || t == typeof(GUIStyle) || t == typeof(PartySkin)) return false;
        // 地形、变体和地点已保存，贴图与缩略图从这些数据重新绘制。
        if (field.DeclaringType == typeof(GeneratedWorld) &&
            field.Name is "features" or "thumbnails" or "crowns" or "regionMaskTextures" or "thumbnailForeground")
            return false;
        return true;
    }

    private FieldInfo[] Layout(Type t)
    {
        if (layouts.TryGetValue(t, out var fields)) return fields;
        if (t.Assembly != typeof(GamePlaceholder).Assembly && t != typeof(System.Random) &&
            !(t.IsValueType && (t.Assembly == typeof(Vector2).Assembly || t.FullName.StartsWith("System.ValueTuple"))))
            throw new InvalidDataException("未支持的存档字段 " + t);
        fields = t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
            .Where(Persistent).OrderBy(f => f.Name, StringComparer.Ordinal).ToArray();
        // 上一版行会委托保存了限时金额。只在加载旧布局时读取，之后不再写入。
        if (t == typeof(GuildOrder) && output != null)
            fields = fields.Where(f => !f.IsNotSerialized).ToArray();
        // 不依赖反射枚举顺序。结构变动时拒绝错位读取。
        string signature = t + "|" + string.Join("|", fields.Select(f => f.Name + ":" + f.FieldType));
        if (output != null) output.Write(signature);
        else
        {
            string saved = input.ReadString();
            if (saved != signature)
            {
                // 仅接受明确支持的上一版字段布局。
                if (t == typeof(Visitor) || t == typeof(VisitorLine) || t == typeof(VisitorBook))
                    fields=fields.Where(f=>f.Name is not ("deal" or "service" or "target" or "serviceDebt" or "charge" or "board" or "arrivalSeed" or "lastBellDay" or "bellLimit" or "bellsUsed" or "introHeroes") ||
                        saved.Contains("|"+f.Name+":")).ToArray();
                else if (t == typeof(InventorySystem))
                    fields=fields.Where(f=>f.Name!="chestRun" || saved.Contains("|chestRun:")).ToArray();
                else if (t.Name=="ShopLesson" && t.DeclaringType==typeof(GamePlaceholder))
                    fields=fields.Where(f=>f.Name is not ("equipped" or "scrollHelp" or "studied" or "supplied" or "trained" or "boughtDay" or "completedChapter") ||
                        saved.Contains("|"+f.Name+":")).ToArray();
                else if (t == typeof(ChestRun))
                    fields=fields.Where(f=>f.Name!="displaying" || saved.Contains("|displaying:")).ToArray();
                else if (t == typeof(ChestPrize))
                    fields=fields.Where(f=>f.Name!=nameof(ChestPrize.gearBatch) || saved.Contains("|gearBatch:")).ToArray();
                else if (t == typeof(MissionInstance))
                    fields=fields.Where(f=>f.Name!="commission" || saved.Contains("|commission:")).ToArray();
                else if (t == typeof(LordCommission))
                    fields=fields.Where(f=>f.Name!="summons" || saved.Contains("|summons:")).ToArray();
                else if (t == typeof(LordNeed))
                    fields=fields.Where(f=>f.Name is not ("stageSize" or "rank") || saved.Contains("|"+f.Name+":")).ToArray();
                else if (t == typeof(MissionManager))
                    fields=fields.Where(f=>f.Name is not ("nextLordWave" or "nextLordAccept" or "lordPower") ||
                        saved.Contains("|"+f.Name+":")).ToArray();
                else if (t == typeof(ShopBoard))
                    fields=fields.Where(f=>f.Name is not ("positions" or "precision" or "volume" or "finishing") ||
                        saved.Contains("|"+f.Name+":")).ToArray();
                else if (t == typeof(TurnLedger))
                    fields=fields.Where(f=>f.Name is not ("income" or "previous" or "noticeFees" or "deployed") || saved.Contains("|"+f.Name+":")).ToArray();
                else if (t == typeof(TurnReceipt))
                    fields=fields.Where(f=>f.Name!="notices" || saved.Contains("|notices:")).ToArray();
                else if (t == typeof(VisitDeal))
                    fields=fields.Where(f=>f.Name is not ("lockedGift" or "charge" or "firstNature" or "secondNature" or "firstBonus" or "bargainDiscount" or "offer")
                        || saved.Contains("|"+f.Name+":")).ToArray();
                else if (t == typeof(VisitUnit))
                    fields=fields.Where(f=>f.Name!="repeated").ToArray();
                else if (t == typeof(GameItem))
                    fields=fields.Where(f=>f.Name is not ("design" or "stonePoints") || saved.Contains("|"+f.Name+":")).ToArray();
                else if (t == typeof(DecorationDesign))
                    fields=fields.Where(f=>f.Name is not ("grade" or "draftingLevel") || saved.Contains("|"+f.Name+":")).ToArray();
                else if (t == typeof(BlacksmithWorkshopSystem))
                    fields = fields.Where(f => f.Name is not ("processingSpent" or "magicSpent" or "forgeSpent" or "designs" or "designRemainders" or "forgeRack" or "processingRack" or "magicRack" or "masterActions" or "manualStations" or "carryStations" or "sampleCrafts" or "pendingRunes")
                        || saved.Contains("|" + f.Name + ":")).ToArray();
                else if (t == typeof(MagicPlan))
                    fields=fields.Where(f=>f.Name is not ("runeRank" or "affinity" or "engraving" or "drafting" or "focus")
                        || saved.Contains("|"+f.Name+":")).ToArray();
                else if (t == typeof(BlacksmithJob))
                    fields = fields.Where(f => f.Name is not ("stoneCut" or "materialQualityMask" or "preferHighQuality" or
                        "gemFinish" or "decorationTier" or "designOrder" or "designCredit" or "decorationFailed" or "design" or "copies" or "waived" or "keptRelic" or "processingPlan" or "magicPlan" or "salvage" or "salvageDrops" or "runeChoices" or "randomRunes" or "pendingEngrave" or "engravingsLeft" or "scheduled" or "secondsLeft")
                        || saved.Contains("|" + f.Name + ":")).ToArray();
                else if (t == typeof(CraftOptions))
                    fields=fields.Where(f=>f.Name!="plan" || saved.Contains("|plan:")).ToArray();
                else if (t == typeof(DistrictIncident))
                    fields=fields.Where(f=>f.Name is not ("commissionIssued" or "dispatch" or "guardGrade" or "entryPower") ||
                        saved.Contains("|"+f.Name+":")).ToArray();
                else if (t == typeof(DistrictOrder))
                    fields=fields.Where(f=>f.Name!=nameof(DistrictOrder.started) &&
                        f.Name!=nameof(DistrictOrder.executeDay)).ToArray();
                else if (t == typeof(CityAid))
                    fields=fields.Where(f=>f.Name is not ("pledgedDay" or "contingent") || saved.Contains("|"+f.Name+":")).ToArray();
                else if (t == typeof(ShortContract))
                    fields=fields.Where(f=>f.Name!=nameof(ShortContract.term)).ToArray();
                else if (t == typeof(TutorialProgress))
                    fields = fields.Where(f => f.Name != nameof(TutorialProgress.practice)).ToArray();
                else if (t == typeof(Fealty))
                    fields = fields.Where(f => f.Name != nameof(Fealty.temporary) &&
                        (f.Name != nameof(Fealty.career) || saved.Contains("|career:")) &&
                        (f.Name != nameof(Fealty.pendingQuality) || saved.Contains("|pendingQuality:"))).ToArray();
                else if (t == typeof(Fealty.Supply))
                    fields = fields.Where(f => f.Name != nameof(Fealty.Supply.exact) &&
                        (f.Name != nameof(Fealty.Supply.minimum) || saved.Contains("|minimum:"))).ToArray();
                else if (t == typeof(Fealty.Loan))
                    fields = fields.Where(f => f.Name != nameof(Fealty.Loan.originalCount)).ToArray();
                else if (t == typeof(PracticeProgress))
                    fields = fields.Where(f => f.Name != nameof(PracticeProgress.receipts)).ToArray();
                else if(t==typeof(BlueprintProficiencyTracker))
                    fields=fields.Where(f=>f.Name!="designs").ToArray();
                else if (t == typeof(BlueprintTraits))
                    fields=fields.Where(f=>f.Name is not ("third" or "thirdLevel" or "armyMaster")).ToArray();
                else if (t == typeof(BlueprintUpgrades))
                    fields = fields.Where(f => f.Name != nameof(BlueprintUpgrades.traits)).ToArray();
                else if (t == typeof(EquipmentItem) || t == typeof(UnitEquipmentSlot))
                    fields = fields.Where(f => f.Name is not ("traits" or "currentEfficiency" or "processMarks" or "runeTools" or "styleBonus" or "forgeInputs")
                        || saved.Contains("|"+f.Name+":")).ToArray();
                else if (t == typeof(Faction))
                    fields = fields.Where(f => f.Name != nameof(Faction.mobilizeDay)).ToArray();
                else if (t == typeof(GameCharacter))
                    fields = fields.Where(f => f.Name != "master" && (f.Name != nameof(GameCharacter.scrollSkillPoints) || saved.Contains("|scrollSkillPoints:")) &&
                        (f.Name != nameof(GameCharacter.trait) || saved.Contains("|trait:"))).ToArray();
                else if (t == typeof(BattleActor))
                {
                    fields = fields.Where(f => f.Name != nameof(BattleActor.formationReadyRound)).ToArray();
                    if (!saved.Contains("|trait:"))
                        fields = fields.Where(f => f.Name != nameof(BattleActor.trait) &&
                            f.Name != nameof(BattleActor.luckUsed) && f.Name != nameof(BattleActor.calmCredit)).ToArray();
                }
                else if (t == typeof(AdventureSite))
                    fields = fields.Where(f => f.Name is not ("supplies" or "marketStage") || saved.Contains("|"+f.Name+":")).ToArray();
                else if (t == typeof(AdventureSite.Offer))
                    fields = fields.Where(f => f.Name != nameof(AdventureSite.Offer.partId)).ToArray();
                else if (t == typeof(GuildOrder))
                    fields = fields.Where(f => f.Name != nameof(GuildOrder.openingGold) &&
                        (f.Name != nameof(GuildOrder.spec) || saved.Contains("|spec:"))).ToArray();
                else if (t == typeof(ArenaSeries))
                    fields = fields.Where(f => f.Name != nameof(ArenaSeries.npcLevel)).ToArray();
                else if (t == typeof(BattleReport))
                    fields = fields.Where(f => f.FieldType != typeof(BattleReport.Strength)).ToArray();
                if (saved != t + "|" + string.Join("|", fields.Select(f => f.Name + ":" + f.FieldType)))
                    throw new InvalidDataException("存档结构不兼容 " + t.Name);
            }
        }
        layouts.Add(t, fields);
        return fields;
    }

    private int Count(int size)
    {
        if (output != null) output.Write(size);
        else size = input.ReadInt32();
        if (size < 0 || size > MaxCount || (budget -= size) < 0) throw new InvalidDataException("存档长度异常");
        return size;
    }

    public object Transfer(Type t, object value = null, int depth = 0)
    {
        if (depth > 512) throw new InvalidDataException("存档引用过深");
        bool write = output != null;
        if (t == typeof(int)) { if (!write) return input.ReadInt32(); output.Write((int)value); return value; }
        if (t == typeof(float)) { if (!write) return input.ReadSingle(); output.Write((float)value); return value; }
        if (t == typeof(bool)) { if (!write) return input.ReadBoolean(); output.Write((bool)value); return value; }
        if (t == typeof(byte)) { if (!write) return input.ReadByte(); output.Write((byte)value); return value; }
        if (t == typeof(uint)) { if (!write) return input.ReadUInt32(); output.Write((uint)value); return value; }
        if (t == typeof(long)) { if (!write) return input.ReadInt64(); output.Write((long)value); return value; }
        if (t == typeof(double)) { if (!write) return input.ReadDouble(); output.Write((double)value); return value; }
        if (t.IsEnum)
        {
            if (!write) return Enum.ToObject(t, input.ReadInt32());
            output.Write(Convert.ToInt32(value));
            return value;
        }
        if (t == typeof(string))
        {
            if (!write) return input.ReadBoolean() ? input.ReadString() : null;
            output.Write(value != null);
            if (value != null) output.Write((string)value);
            return value;
        }
        Type element = Nullable.GetUnderlyingType(t);
        if (element != null)
        {
            if (write) output.Write(value != null);
            if (write ? value == null : !input.ReadBoolean()) return null;
            return Transfer(element, value, depth + 1);
        }
        if (!t.IsValueType)
        {
            if (write)
            {
                if (value == null) { output.Write(0); return null; }
                if (ids.TryGetValue(value, out int existing)) { output.Write(existing); return value; }
                if (value.GetType() != t) throw new InvalidDataException($"未支持的存档类型 {t} / {value.GetType()}");
                ids.Add(value, ids.Count + 1);
                output.Write(ids.Count);
            }
            else
            {
                int id = input.ReadInt32();
                if (id < 0 || id > objects.Count || id > MaxCount) throw new InvalidDataException("存档引用异常");
                if (id < objects.Count)
                {
                    if (id != 0 && !t.IsInstanceOfType(objects[id])) throw new InvalidDataException("引用类型错误");
                    return objects[id];
                }
            }
        }
        if (t.IsArray)
        {
            if (t.GetArrayRank() != 1) throw new InvalidDataException(t.Name);
            int count = Count(write ? ((Array)value).Length : 0);
            element = t.GetElementType();
            Array array = write ? (Array)value : Array.CreateInstance(element, count);
            if (!write) objects.Add(array);
            if (element == typeof(byte))
            {
                if (write) output.Write((byte[])array);
                else if (input.Read((byte[])array, 0, count) != count) throw new EndOfStreamException();
            }
            else for (int i = 0; i < count; i++)
            {
                if (write) Transfer(element, array.GetValue(i), depth + 1);
                else array.SetValue(Transfer(element, null, depth + 1), i);
            }
            return array;
        }

        var kind = t.IsGenericType ? t.GetGenericTypeDefinition() : null;
        if (kind == typeof(Dictionary<,>) || kind == typeof(List<>) || kind == typeof(HashSet<>) || kind == typeof(Queue<>))
        {
            Type[] args = t.GetGenericArguments();
            if (write)
            {
                Count((int)t.GetProperty("Count").GetValue(value));
                if (value is IDictionary map)
                {
                    foreach (DictionaryEntry entry in map)
                    {
                        Transfer(args[0], entry.Key, depth + 1);
                        Transfer(args[1], entry.Value, depth + 1);
                    }
                }
                else foreach (object item in (IEnumerable)value) Transfer(args[0], item, depth + 1);
            }
            else
            {
                int count = Count(0);
                value = Activator.CreateInstance(t);
                objects.Add(value);
                var add = t.GetMethod(kind == typeof(Queue<>) ? "Enqueue" : "Add", args);
                for (int i = 0; i < count; i++)
                {
                    object key = Transfer(args[0], null, depth + 1);
                    if (value is IDictionary map) map.Add(key, Transfer(args[1], null, depth + 1));
                    else if (value is IList list) list.Add(key);
                    else add.Invoke(value, new[] { key });
                }
            }
            return value;
        }

        int referenceIndex = objects.Count;
        var fields = Layout(t);
        if (!write)
        {
            value = t == typeof(GeneratedWorld) ? new GeneratedWorld() : FormatterServices.GetUninitializedObject(t);
            if (!t.IsValueType) objects.Add(value);
        }
        foreach (FieldInfo field in fields)
        {
            if (write) Transfer(field.FieldType, field.GetValue(value), depth + 1);
            else field.SetValue(value, Transfer(field.FieldType, null, depth + 1));
        }
        if (!write)
        {
            if (value is TurnLedger savedTurn) savedTurn.deployed ??= new();
            if (value is GameCharacter person)
            {
                // 已生成的地下城守将保留本关定制的训练倍率。
                if (person.id?.StartsWith("dungeon_", StringComparison.Ordinal) != true)
                    CharacterRegistry.RefreshHeroStats(person);
                ArtisanGrowth.RestoreTalents(person);
                TraitPool.Ensure(person);
            }
            if (value is GameUnit troop) UnitRegistry.RefreshFormationLimit(troop);
            if (value is GameSkill skill) skill.RestoreSpecialization();
            // 已入队的任务保留原评分，仅将选项及返还物品归入当前目录。
            if (value is CraftRelic saved && CraftRelic.Find(saved.id) is CraftRelic relic)
                objects[referenceIndex] = value = relic;
            if (value is GameItem item) item.RestoreItemData();
            if (value is InventoryItem loose) loose.RestoreLooseRune();
            if (value is VisitorLine visitorLine && visitorLine.service==ServiceKind.扩槽)
                visitorLine.service=ServiceKind.刻印;
            if (value is InventoryItem stackItem && (stackItem.item?.type==ItemType.ManaShard ||
                CraftRelic.Find(stackItem.item?.definitionId) != null))
                stackItem.displayName = stackItem.item.displayName;
            // 旧版访客和公会交易货位按原报价换成同阶加工品，不再出售建材。
            if(value is GuildLot lot && lot.product==GuildProduct.Building)
            {
                var kit=ItemRegistry.Definitions.First(d=>d.type==ItemType.ProcessingSupply &&
                    d.rank==ItemRegistry.MaterialTier(Math.Max(1,lot.tier)));
                int count=Math.Max(1,lot.goods.Sum(x=>x.quantity));
                lot.goods.Clear();
                lot.product=GuildProduct.Kit;
                lot.goods.Add(ItemRegistry.CreateInstance(kit.id).ToInventoryItem(count));
            }
            if (value is AdventureSite site) site.RestoreTradeValues();
            if (value is MarketGood listing) listing.RestoreListingData();
            if (value is MissionInstance mission && mission.commission==null && mission.IsDistrict && mission.reward!=null)
                mission.reward.gold=DistrictCalendar.LordGold(mission.type,mission.rank);
            // 保留已结算的连单记录。旧单未完成的两类附加条件在读档时移除。
            if(value is VisitUnit unitOrder && unitOrder.Open)
                unitOrder.extras.RemoveAll(x=>x.kind is ExtraKind.图纸特性 or ExtraKind.贡献);
            if(value is VisitDeal terms) terms.offer??=new ShopOffer();
            if (value is VisitDeal deal && deal.firstNature==GuestNature.无)
            {
                deal.charge=Math.Clamp(deal.interactions*20,0,100);
                deal.interactions=0;
                // 旧档可能停在三选一界面，保留原单并退还这次互动。
                foreach(var unit in deal.units)
                {
                    if(unit.offers==null) continue;
                    unit.offers=null;
                    unit.pitched=false;
                    deal.charge=Math.Min(100,deal.charge+20);
                }
                // 已经谈好的旧单不追加性格溢价，也不改动已抽定的谢礼。
                deal.firstNature=GuestNature.务实;
            }
            if(value is ShopBoard board) board.RestorePositions();
            // 旧版当天已经自动到店，即使交完了全部订单也不能再补一批。
            if(value is VisitorBook oldBook && !fields.Any(f=>f.Name=="lastBellDay"))
                oldBook.lastBellDay=oldBook.lastDay;
            if(value is VisitorBook bellBook && !fields.Any(f=>f.Name=="bellLimit"))
            {
                bellBook.bellLimit=1;
                bellBook.bellsUsed=bellBook.lastBellDay>0 ? 1 : 0;
            }
            if(value is VisitorBook previous && !fields.Any(f=>f.Name=="introHeroes") && previous.lastHero>=3)
                previous.introHeroes=VisitorBook.IntroLimit;
            if(value is VisitorBook guests && !fields.Any(f=>f.Name=="charge"))
            {
                guests.board=new ShopBoard();
                var existing=guests.slots.Concat(guests.accepted).Select(v=>v?.deal)
                    .Where(d=>d!=null && !d.finished).Distinct().ToList();
                guests.charge=existing.Count==0?60:Math.Clamp(VisitUnit.Round(existing.Average(d=>d.charge)),0,100);
            }
            if (value is VisitorLine line) line.materialQuality = ItemQualityRules.Normalize(line.materialQuality);
            if (value is GuildOrder order && order.Delivery && order.text != null)
                order.text = order.text.Replace("纯粹以上", "优质以上").Replace("优良以上", "优质以上");
            if (value is CampLootStack stack) stack.quality = ItemQualityRules.Normalize(stack.quality);
            if (value is GatheringDropStack drop) drop.quality = ItemQualityRules.Normalize(drop.quality);
            if (value is EquipmentItem gear) gear.RestoreEfficiency();
            if (value is UnitEquipmentSlot slot) slot.RestoreEfficiency();
        }
        return value;
    }
}
