using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// 领主契约使用世界日期；各期交付记录独立于普通委托和行会。
[Serializable]
internal sealed class Fealty
{
    internal const int Period = 10, RecallAt = -50, ForfeitAt = -100, JoinReputation = 25, LeaveReputation = 150;
    internal static readonly string[] Titles = { "基础效忠契约", "边防供给契约", "常备军契约", "王庭军需契约" };
    internal static readonly string[] Ranks = { "效忠即可", "友善 · 50", "信赖 · 200", "尊敬 · 500" };
    internal const int PerCategory = 30;
    internal const int InitialInfluence = 3000, DailyIncome = 120, RentDivisor = 40;
    internal string realm;
    internal SettlementRace race;
    internal int influence, remainder; // 旧档余额，仅迁移时使用
    internal Func<GuildOffice> account;
    internal long Credit
    {
        get => account?.Invoke()?.credit ?? influence;
        set
        {
            if (account?.Invoke() is GuildOffice office) office.credit=value;
            else influence=checked((int)value);
        }
    }
    // 保留旧版单契约的存档字段，读档后将其迁入独立的基础契约。
    internal int deadline;
    internal int daily = DailyIncome;
    internal string statement;
    internal List<Supply> orders;
    internal const int Grades = (int)EquipmentQuality.Holy + 1;
    internal int[] pendingQuality;
    [Serializable]
    internal sealed class Career
    {
        internal List<Contract> contracts = new();
        internal Dictionary<string,int> completions = new();
        internal HashSet<string> paid = new();
        internal List<Benefit> benefits = new();
    }

    [Serializable]
    internal sealed class Benefit
    {
        internal int day, tier;
        internal List<Package> choices = new();
    }

    [Serializable]
    internal sealed class Package
    {
        internal string name;
        internal List<InventoryItem> items = new();
    }

    internal Career career = new();
    internal ShortBoard temporary = new();
    internal List<Contract> Contracts => career.contracts;
    internal Contract Find(int tier) => Contracts.Find(c=>c.tier==tier);
    internal int Tier => Find(2)!=null ? 2 : Find(1)!=null ? 1 : 0;
    internal int DailyTotal => temporary.Daily + LongIncome;
    private int LongIncome => daily + (Find(1)!=null ? Income[1] : 0) + (Find(2)!=null ? Income[2] : 0);
    internal static readonly int[] Income = {DailyIncome,200,320};
    internal static readonly int[] Reward = {InitialInfluence,2000,3000};
    internal static readonly int[] StandingGain = {20,25,35};
    internal static readonly string[] Discounts = {"九折","八五折","八折"};
    internal int Completed(int tier) => career.completions.TryGetValue(realm+":"+tier,out int n) ? n : 0;
    internal int Bonus(int tier) => career.paid.Contains(realm+":"+tier) ? 0 : Reward[tier];
    internal void ClosePeriod(Contract contract,int day,int seed)
    {
        int tier=contract.tier;
        if (contract.Fulfilled) career.completions[realm+":"+tier]=Completed(tier)+1;
        if (tier>0 && contract.Target>0 && contract.Delivered*5>=contract.Target*4)
            career.benefits.Add(RollBenefit(tier,day,new System.Random(unchecked(seed ^ day*137389 ^ (int)race*839 ^ tier*491))));
    }

    internal static Benefit RollBenefit(int tier,int day,System.Random rng)
    {
        var result=new Benefit {day=day,tier=tier};
        bool regular=tier==2;
        string[] names=regular ? new[]{"军需物资","工坊物资","战备物资","军械物资","技术物资"} :
            new[]{"军需物资","工坊物资","战备物资"};
        foreach (var name in names.OrderBy(_=>rng.Next()).Take(3))
        {
            var choice=new Package { name=name };
            var items=choice.items;
            if (name=="军需物资")
            {
                int min=regular ? 2 : 1;
                var stock=ItemRegistry.Definitions.Where(d=>CitySupply.Basic(d.type) && d.rank>=min && d.rank<=min+1)
                    .OrderBy(_=>rng.Next()).GroupBy(d=>d.type).Take(regular ? 4 : 3);
                foreach (var group in stock)
                {
                    var item=group.First().CreateInstance();
                    item.SetQuality(regular ? ItemQuality.Fine : ItemQuality.Normal);
                    items.Add(item.ToInventoryItem(30));
                }
            }
            else if (name=="工坊物资")
            {
                if (regular)
                {
                    items.Add(CitySupply.Pick(ItemType.ProcessingSupply,rng.Next(2,4),rng).ToInventoryItem(20));
                    items.Add(CitySupply.Pick(ItemType.Decoration,rng.Next(2,4),rng).ToInventoryItem(20));
                }
                else
                    foreach (var part in ItemRegistry.Definitions.Where(d=>d.type==ItemType.ProcessingSupply && d.rank<=2)
                        .OrderBy(_=>rng.Next()).Take(2)) items.Add(part.CreateInstance().ToInventoryItem(10));
            }
            else if (name=="战备物资")
                items.Add(TreasureChest.Create(rng.Next(3),regular ? ChestSize.Medium : ChestSize.Small,
                    regular ? rng.Next(3,5) : 2,rng));
            else if (name=="军械物资")
                foreach (var def in EquipmentRegistry.Definitions.Where(d=>d.rank==3 || d.rank==4)
                    .OrderBy(_=>rng.Next()).Take(3))
                {
                    var gear=def.CreateInstance();
                    gear.SetQuality(rng.Next(2)==0 ? EquipmentQuality.Fine : EquipmentQuality.Excellent);
                    items.Add(gear.ToInventoryItem());
                }
            else items.Add(ItemRegistry.CreateInstance(EquipmentBlueprintItemRules.ScrollId).ToInventoryItem(10));
            result.choices.Add(choice);
        }
        return result;
    }

    internal void ResetTerms()
    {
        temporary=new ShortBoard();
        Contracts.Clear();
        career.benefits.Clear();
        daily=DailyIncome;
    }

    internal Contract Open(int tier,int day,int seed,Func<EquipmentDefinition,int> priority=null)
    {
        if (tier<0 || tier>2 || Find(tier)!=null) return null;
        var contract=new Contract { tier=tier };
        contract.StartPeriod(race,day,seed,priority);
        Contracts.Add(contract);
        Contracts.Sort((a,b)=>a.tier.CompareTo(b.tier));
        if (tier>0 && career.paid.Add(realm+":"+tier)) Credit+=Reward[tier];
        return contract;
    }

    internal List<Loan> loans = new();
    internal List<Loan> reserves = new();
    internal List<string> signed = new();

    [Serializable]
    internal sealed class Supply
    {
        internal string recipe;
        internal int delivered, required;
        internal EquipmentQuality minimum;
        internal bool exact;
        internal EquipmentDefinition Definition => EquipmentRegistry.Find(recipe);
        internal int Left => required - delivered;
        internal bool Matches(EquipmentItem gear) => gear != null && gear.playerCrafted && !gear.isLocked &&
            !gear.isBroken && (!exact || gear.definitionId==recipe) && gear.rank == Definition.rank && gear.category == Definition.category && gear.quality >= minimum;
    }

    [Serializable]
    internal sealed class Loan
    {
        internal string realm, origin;
        internal GameUnit unit;
        internal int power, originalCount;
        internal bool recalled;

        // 锁定租借时的价格。伤员仍在册，后续换装不重新定价。
        internal int CostBasis
        {
            get
            {
                if (recalled || unit.TotalUnitCount == 0) return 0;
                if (unit.TotalUnitCount >= originalCount) return power;
                return (int)(((long)power * unit.TotalUnitCount + originalCount / 2) / originalCount);
            }
        }
    }

    internal Faction Lord => realm == null ? null : FactionRegistry.Find(realm);
    internal long CostBasis => loans.Sum(l=>(long)l.CostBasis);
    internal int Maintenance => (int)((CostBasis + remainder) / RentDivisor);

    internal void SettleDailyIncome()
    {
        long bill = CostBasis + remainder;
        Credit += LongIncome - (int)(bill / RentDivisor);
        remainder = (int)(bill % RentDivisor);
    }

    internal void RestoreContract()
    {
        temporary ??= new ShortBoard();
        career ??= new Career();
        daily = DailyIncome;
        if (realm!=null && Contracts.Count==0 && orders!=null)
            Contracts.Add(new Contract { orders=orders, deadline=deadline, pendingQuality=pendingQuality });
        orders=null;
        deadline=0;
        pendingQuality=null;
        // 旧档只有租借战力，以首次读档时的在册人数作为后续战损基准。
        foreach (var loan in loans)
            if (loan.originalCount == 0) loan.originalCount = loan.unit.TotalUnitCount;
    }

    internal static int Power(GameUnit u) => u.EstimateFormationPower(u.formationCount);
    internal static List<EquipmentDefinition> Pool(SettlementRace race,int rank=1)
    {
        var categories = UnitRegistry.Units.Where(u=>u.race==(UnitRace)race && u.rank==rank)
            .SelectMany(u=>u.equipmentSlots).SelectMany(s=>s.allowedNames).ToHashSet();
        return EquipmentRegistry.Definitions.Where(d=>d.rank==rank && d.materialRequirements.Count>0 && categories.Contains(d.category))
            .GroupBy(d=>d.category).Select(g=>g.First()).ToList();
    }

    [Serializable]
    internal sealed class Contract
    {
        internal int tier, deadline;
        internal bool stopAfterPeriod;
        internal int[] pendingQuality;
        internal List<Supply> orders = new();
        internal string Title => Titles[tier];
        internal bool Fulfilled => orders.Count > 0 && orders.TrueForAll(s => s.Left == 0);
        internal int Delivered => orders.Sum(s=>s.delivered);
        internal int Target => orders.Sum(s=>s.required);
        internal int Penalty => Fulfilled || Target==0 ? 0 : (int)Math.Round(5d*Income[tier]*(Target-Delivered)/Target,MidpointRounding.AwayFromZero);

        internal void RecordSupply(int rank, EquipmentQuality quality, int count)
        {
            if ((pendingQuality?.Length ?? 0) < rank*Grades) Array.Resize(ref pendingQuality,rank*Grades);
            pendingQuality[(rank-1)*Grades+(int)quality] += count;
        }

        internal void StartPeriod(SettlementRace race,int day, int seed, Func<EquipmentDefinition,int> priority=null)
        {
            var random = new System.Random(unchecked(seed ^ day*15485863 ^ (int)race*7919 ^ tier*1091));
            deadline = day + Period;
            orders.Clear();
            pendingQuality = null;
            var stations = new HashSet<BlacksmithFunction>();
            void Draw(int rank,int types,int count,EquipmentQuality minimum)
            {
                var pool=Pool(race,rank);
                for(int i=0;i<types;i++)
                {
                    // 优先可生产的类别，同等条件下分散工位。
                    int Score(EquipmentDefinition d) => (priority?.Invoke(d) ?? 0)*2 +
                        (BlacksmithFunctionRules.TryGetBlueprintSpecialty(d,out var f) && !stations.Contains(f) ? 1 : 0);
                    var pick=tier==0 ? pool[random.Next(pool.Count)] :
                        pool.OrderByDescending(Score).ThenBy(_=>random.Next()).First();
                    if (BlacksmithFunctionRules.TryGetBlueprintSpecialty(pick,out var station)) stations.Add(station);
                    orders.Add(new Supply { recipe=pick.id, required=count, minimum=minimum });
                    pool.Remove(pick);
                }
            }
            if (tier==0) Draw(1,2,PerCategory,EquipmentQuality.Damaged);
            else if (tier==1)
            {
                Draw(1,1,30,EquipmentQuality.Qualified);
                Draw(2,2,15,EquipmentQuality.Qualified);
            }
            else
            {
                Draw(2,1,20,EquipmentQuality.Qualified);
                Draw(3,2,12,EquipmentQuality.Qualified);
                Draw(4,1,6,EquipmentQuality.Fine);
            }
        }
    }
}
