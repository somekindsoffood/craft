using System;
using System.Collections.Generic;
using UnityEngine;
using static ForgeId;
using T = BlueprintTrait;

// 数值写入存档，后续新增项只追加，不重排。
internal enum ForgeId
{
    空 = 0,
    铁匠手锤 = 1,
    风箱连锤 = 2,
    军械铸造台 = 3,
    恒温熔炉 = 4,
    月纹精铸炉 = 5,
    灰烬循环炉 = 6,
    泰坦锻造机 = 7,
    星陨天炉 = 8,
    青铜齿轮 = 9,
    轻型传动轴 = 10,
    水力飞轮 = 11,
    高速齿轮组 = 12,
    蒸汽活塞 = 13,
    永动核心 = 14,
    余料筛网 = 15,
    精细分料器 = 16,
    逆流回收器 = 17,
    贤者坩埚 = 18,
    恒温铜环 = 19,
    百炼砧面 = 20,
    龙鳞压板 = 21,
    鹰眼校准器 = 22,
    秘银导管 = 23,
    天平核心 = 24,
    无瑕炉衬 = 25,
    制式模具 = 26,
    轻裁刀组 = 27,
    导魔坩埚 = 28,
    精密砧座 = 29,
    星辉磨盘 = 30,
    龙息炉心 = 31,
    月光纺轮 = 32,
    王室印模 = 33,
    天工刻度盘 = 34,
    引火圣徽 = 35,
    双刃锻模 = 36,
    军团压模 = 37,
    连弦机 = 38,
    批量纺织机 = 39,
    流水装配线 = 40,
    千面铸模 = 41,
    铁匠磨石 = 100,
    黄铜切磨台 = 101,
    双轮精磨机 = 102,
    金刚钻床 = 103,
    银星精工台 = 104,
    月辉分光台 = 105,
    天衡精工机 = 106,
    星冠万象仪 = 107,
    铜制飞轮 = 108,
    水压传动轴 = 109,
    蒸汽增压器 = 110,
    永恒转子 = 111,
    粗纹砂轮 = 112,
    抛光毡轮 = 113,
    节料磨盘 = 114,
    秘银磨轮 = 115,
    龙鳞砥石 = 116,
    定位钻头 = 117,
    钨钢钻针 = 118,
    弹性夹具 = 119,
    螺旋钻芯 = 120,
    星钻钻头 = 121,
    羊绒抛光布 = 122,
    玉石刻刀 = 123,
    重力压台 = 124,
    冷凝水槽 = 125,
    碎晶分离器 = 126,
    三棱分光镜 = 127,
    双面切割盘 = 128,
    完美晶格 = 129,
    通用夹板 = 130,
    军械校准器 = 131,
    百炼钢模 = 132,
    潜能导芯 = 133,
    珠宝镶座 = 134,
    星纹刻针 = 135,
    王者印玺 = 136,
    秘银刻刀 = 200,
    彩羽画笔 = 201,
    双环铭刻仪 = 202,
    百花织机 = 203,
    星轨法阵 = 204,
    大师绘图台 = 205,
    万象魔典 = 206,
    神彩天工台 = 207,
    微光晶核 = 208,
    魔力传导器 = 209,
    奥术动力炉 = 210,
    永动星核 = 211,
    紫铜刻针 = 212,
    分叉刻针 = 213,
    聚魔透镜 = 214,
    回旋刻轮 = 215,
    空间刻刀 = 216,
    深渊魔眼 = 217,
    微光符盘 = 218,
    重纹印章 = 219,
    起源罗盘 = 220,
    元素棱镜 = 221,
    虚空容器 = 222,
    创世残页 = 223,
    柔毛笔尖 = 224,
    节彩墨盒 = 225,
    流金丝线 = 226,
    留白画框 = 227,
    神来之笔 = 228,
    加厚羊皮纸 = 229,
    专注墨水 = 230,
    灵感画架 = 231,
    万彩图册 = 232,
    素纹印板 = 233,
    军团纹章 = 234,
    秘法星盘 = 235,
    宫廷画架 = 236,
    英灵圣印 = 237,
}

internal sealed class ForgePart
{
    internal readonly ForgeId id;
    internal readonly int tier, price, capacity, upkeep;
    internal readonly string slots, text;
    internal readonly char kind;
    internal bool Main => kind=='主';
    internal int Level => 1+(tier-1)*8;
    internal string Name => id.ToString();

    ForgePart(ForgeId id,int tier,char kind,int price,string slots,int capacity,int upkeep,string text)
    {
        this.id=id; this.tier=tier; this.kind=kind; this.price=price;
        this.slots=slots; this.capacity=capacity; this.upkeep=upkeep; this.text=text;
    }

    internal static readonly ForgePart[] All={
        new(铁匠手锤,1,'主',0,"材精",0,0,"1–2阶免耗20%，普通图纸再加5个百分点"),
        new(风箱连锤,1,'主',1200,"动",20,0,"1–2阶产能需求−20%，1阶双产+15个百分点。3阶及以上产能需求+25%"),
        new(军械铸造台,2,'主',5000,"动动材",30,0,"制式产能需求−20%、双产+15个百分点。5–7阶产能需求+25%"),
        new(恒温熔炉,2,'主',5000,"精专",20,0,"评分+0.75，强制集中70%，产能需求+15%"),
        new(月纹精铸炉,3,'主',15000,"精精专",50,0,"精密用料+20%、产能+40%，精密制造4阶及以上评分+0.5。常规产能需求+40%"),
        new(灰烬循环炉,3,'主',15000,"材材动专",40,0,"免耗25%，全完美再加15个百分点，免耗时+1加工点。产能需求+30%"),
        new(泰坦锻造机,4,'主',40000,"动动材材专",120,0,"产能需求−35%，同图纸每5单保底双产，制式改三产。简易或制式免耗20%。禁精密、圣遗物"),
        new(星陨天炉,4,'主',40000,"精精专万",60,0,"5–7阶放圣遗物评分+0.75，遗物免耗25%。英雄或潜力40%得2加工点，精密英雄+1装饰点。用料+50%，产能需求+40%，禁多产"),
        new(青铜齿轮,1,'动',500,"",15,0,"日产能+15"),
        new(轻型传动轴,1,'动',500,"",0,0,"产能需求−5%"),
        new(水力飞轮,2,'动',1800,"",35,15,"日产能+35，维护15金币/回合"),
        new(高速齿轮组,2,'动',1800,"",-20,0,"产能需求−12%，日产能−20"),
        new(蒸汽活塞,3,'动',5500,"",65,40,"日产能+65，维护40金币/回合"),
        new(永动核心,4,'动',15000,"",100,100,"日产能+100，产能需求−8%，维护100金币/回合"),
        new(余料筛网,1,'材',500,"",0,0,"基础材料免耗+3个百分点"),
        new(精细分料器,2,'材',1800,"",0,0,"基础材料免耗+6个百分点，产能需求+5%"),
        new(逆流回收器,3,'材',5500,"",0,0,"基础材料免耗+9个百分点，产能需求+8%"),
        new(贤者坩埚,4,'材',15000,"",-45,0,"基础材料免耗+12个百分点，日产能−45"),
        new(恒温铜环,1,'精',500,"",0,0,"品质集中度+15个百分点"),
        new(百炼砧面,2,'精',1800,"",0,0,"剑、匕首、战斧、战锤评分+0.5，产能需求+15%"),
        new(龙鳞压板,2,'精',1800,"",0,0,"铠甲、装甲、盾牌、头盔评分+0.5，用料+15%"),
        new(鹰眼校准器,3,'精',5500,"",0,0,"弓、弩、火枪、大炮评分+0.75，产能需求+25%"),
        new(秘银导管,3,'精',5500,"",0,0,"法杖、戒指、护身符、强化石评分+0.75，用料+25%"),
        new(天平核心,4,'精',15000,"",0,0,"品质集中度+45个百分点，产能需求+10%"),
        new(无瑕炉衬,4,'精',15000,"",0,0,"全完美精密制造评分+0.75、产能需求+30%"),
        new(制式模具,1,'专',500,"",0,0,"制式图纸产能需求−20%"),
        new(轻裁刀组,2,'专',1800,"",0,0,"简易图纸产能需求−20%，实用图纸双产+12个百分点"),
        new(导魔坩埚,2,'专',1800,"",0,0,"魔法图纸必得1个额外符文槽，产能需求+10%"),
        new(精密砧座,3,'专',5500,"",0,0,"精密制造产能需求−20%，常规制造产能需求+10%"),
        new(星辉磨盘,3,'专',5500,"",0,0,"闪耀图纸凹槽+1级，时尚图纸装饰点+1，命中任一产能需求+15%"),
        new(龙息炉心,4,'专',15000,"",0,0,"5–7阶或潜力图纸30%得1加工点，产能需求+15%"),
        new(月光纺轮,2,'专',1800,"",0,0,"时尚图纸评分+0.5，产能需求+15%"),
        new(王室印模,3,'专',5500,"",0,0,"英雄或奢华图纸评分+0.5，禁止基础材料免耗"),
        new(天工刻度盘,4,'专',15000,"",0,0,"大师熟练度且本单享受满级评分赐福时评分+1、产能需求+10%，不额外消耗赐福"),
        new(引火圣徽,3,'专',5500,"",0,0,"精良及以上装备锻造充能+50%，与充能科技相加。赐福生效期间暂停充能"),
        new(双刃锻模,2,'专',1800,"",0,0,"剑、匕首双产+20、三产+3个百分点，产能需求+10%。实用图纸双产再加10个百分点"),
        new(军团压模,2,'专',1800,"",0,0,"头盔、护手、战靴双产+25、三产+5个百分点，用料+10%。制式图纸双产再加10个百分点"),
        new(连弦机,2,'专',1800,"",0,0,"弓、弩双产+20、三产+5个百分点，产能需求+10%。潜力图纸双产再加10个百分点"),
        new(批量纺织机,3,'专',5500,"",0,0,"帽子、手套、鞋子、法袍双产+30、三产+8个百分点，禁止精密制造。时尚图纸双产再加10个百分点"),
        new(流水装配线,3,'专',5500,"",0,0,"火枪、大炮、科学部件双产+25、三产+6个百分点，产能需求+15%。简易图纸双产再加10个百分点"),
        new(千面铸模,4,'专',15000,"",0,0,"制式图纸双产+40、三产+10个百分点，用料+20%，禁止圣遗物"),
    };
    internal static readonly ForgePart[] ProcessingParts={
        new(铁匠磨石,1,'主',0,"研专",0,0,"破损、劣质精锻成功率+10点，精锻失败保点30%，普通图纸精锻辅料免耗20%"),
        new(黄铜切磨台,1,'主',1200,"晶钻",15,0,"1–2阶宝石产能需求−25%、三维各+8。首次开孔成功率+20点。精锻产能需求+25%"),
        new(双轮精磨机,2,'主',5000,"动研研",40,0,"精锻产能需求−25%、成功率+10点，成功后20%额外升一级。升级凹槽和合成宝石产能需求+30%"),
        new(金刚钻床,2,'主',5000,"钻钻专",20,0,"首次开孔必成，其余升级成功率+15点。成功后25%额外升一级。升级凹槽产能需求+50%，精锻成功率−5点"),
        new(银星精工台,3,'主',15000,"研钻专万",35,40,"精锻和升级凹槽失败保点35%、成功保点15%，两项产能需求+40%。维护40金币/回合"),
        new(月辉分光台,3,'主',15000,"晶晶专",45,0,"自动补强最低一项+30并免损，其余各−5。宝石合成产能需求+20%，精锻和升级凹槽+30%"),
        new(天衡精工机,4,'主',40000,"研研钻专万",80,120,"精锻和升级凹槽成功率+20点、保点30%。首次耗尽回1点，英雄或潜力回2点。产能需求+35%，维护120金币/回合"),
        new(星冠万象仪,4,'主',40000,"晶晶晶专万",60,150,"宝石损耗概率相对降低70%。3阶起继承30%最高值，4阶起三维各+15，5阶双产10%。合成产能需求+50%，其余+40%。维护150金币/回合"),
        new(铜制飞轮,1,'动',500,"",20,0,"每回合产能+20"),
        new(水压传动轴,2,'动',1800,"",0,0,"所有加工产能需求−10%"),
        new(蒸汽增压器,3,'动',5500,"",80,50,"每回合产能+80，维护50金币/回合"),
        new(永恒转子,4,'动',15000,"",100,120,"每回合产能+100，产能需求−10%，维护120金币/回合"),
        new(粗纹砂轮,1,'研',500,"",0,0,"破损、劣质精锻成功率+15点"),
        new(抛光毡轮,2,'研',1800,"",0,0,"合格精锻成功率+15点，对应产能需求+10%"),
        new(节料磨盘,2,'研',1800,"",-20,0,"精锻辅料免耗15%，每回合产能−20"),
        new(秘银磨轮,3,'研',5500,"",0,0,"优质精锻成功率+15点，对应产能需求+25%"),
        new(龙鳞砥石,4,'研',15000,"",0,0,"精锻成功后30%额外升一级，精锻产能需求+35%"),
        new(定位钻头,1,'钻',500,"",0,0,"0、1级凹槽升级成功率+15点"),
        new(钨钢钻针,2,'钻',1800,"",0,0,"凹槽升级成功率+10点，升级产能需求+20%"),
        new(弹性夹具,2,'钻',1800,"",0,0,"凹槽升级失败保点概率+25点"),
        new(螺旋钻芯,3,'钻',5500,"",0,0,"凹槽升级成功后25%额外升一级，升级产能需求+30%"),
        new(星钻钻头,4,'钻',15000,"",0,0,"3、4级凹槽升级成功率+25点，对应产能需求+50%"),
        new(羊绒抛光布,1,'晶',500,"",0,0,"合成宝石光泽+8"),
        new(玉石刻刀,1,'晶',500,"",0,0,"合成宝石花纹+8"),
        new(重力压台,1,'晶',500,"",0,0,"合成宝石质量+8"),
        new(冷凝水槽,2,'晶',1800,"",0,0,"宝石损耗概率相对降低25%，合成产能需求+10%"),
        new(碎晶分离器,2,'晶',1800,"",0,0,"1–3阶宝石合成8%免耗原石，对应产能需求+15%"),
        new(三棱分光镜,3,'晶',5500,"",0,0,"最低项+25，最高项−8"),
        new(双面切割盘,3,'晶',5500,"",0,0,"1–2阶宝石合成20%双产，对应成品三维各−8"),
        new(完美晶格,4,'晶',15000,"",0,0,"3阶以上（含3阶）宝石三维各+15、损耗点数减半，对应产能需求+35%"),
        new(通用夹板,1,'专',500,"",0,0,"普通、简易图纸装备精锻和凹槽升级产能需求−25%"),
        new(军械校准器,2,'专',1800,"",0,0,"制式装备精锻成功率+15点、成功保点概率+20点，对应产能需求+20%"),
        new(百炼钢模,2,'专',1800,"",0,0,"实用装备精锻成功后基础属性永久+5%，每件限一次。对应精锻产能需求+25%"),
        new(潜能导芯,3,'专',5500,"",0,0,"潜力装备精锻及凹槽升级保点概率+20点，对应产能需求+30%"),
        new(珠宝镶座,3,'专',5500,"",0,0,"闪耀、奢华装备本次镶嵌宝石有效三维+15%，拆卸失效。对应镶嵌产能需求+50%"),
        new(星纹刻针,3,'专',5500,"",0,0,"凹槽首次升到3级及以上，魔法装备+1符文槽、时尚装备+1装饰点。对应升级产能需求+30%"),
        new(王者印玺,4,'专',15000,"",0,0,"英雄装备凹槽升至5级后基础属性永久+10%、宝石有效三维+10%，每件限一次。对应升级产能需求+50%"),
    };
    internal static readonly ForgePart[] MagicParts={
        new(秘银刻刀,1,'主',0,"刻符",0,0,"刻印魔力至少3，首次刻印50%额外获得1槽"),
        new(彩羽画笔,1,'主',1200,"饰绘",15,0,"装饰失败率−20点，失败保点40%，设计图次数+1。刻印、附魔产能需求+25%"),
        new(双环铭刻仪,2,'主',5000,"动刻刻",30,0,"刻印固定2槽，30%再加1槽，魔力−1（最低1），刻印产能需求+20%"),
        new(百花织机,2,'主',5000,"饰饰专",40,0,"装饰产能需求−30%，材料免耗20%。无图最高阶+15点，有图加成×75%。设计产能需求+30%"),
        new(星轨法阵,3,'主',15000,"刻符符专",45,40,"每种起源符文属性+5%，满3组共鸣后共鸣+25%。刻印魔力取两次较高值，附魔产能需求+35%"),
        new(大师绘图台,3,'主',15000,"绘绘万",30,40,"专精图50%，主风格+6点，次数+2。设计产能需求+50%，装饰+25%"),
        new(万象魔典,4,'主',40000,"刻符符专万",70,180,"刻印魔力+2，首次+1槽。4/6种共鸣+40%/75%，符文−15%。刻印附魔产能需求+60%，装饰设计+40%"),
        new(神彩天工台,4,'主',40000,"饰饰绘专万",80,160,"主风格+12点，未中图中目标保点40%，套装+15%。无图用料+50%。装饰产能需求+50%，刻印附魔+40%"),
        new(微光晶核,1,'动',500,"",20,0,"每回合产能+20"),
        new(魔力传导器,2,'动',1800,"",0,0,"产能需求−10%"),
        new(奥术动力炉,3,'动',5500,"",85,50,"每回合产能+85"),
        new(永动星核,4,'动',15000,"",110,130,"每回合产能+110，产能需求−10%"),
        new(紫铜刻针,1,'刻',500,"",0,0,"刻印掷出1点魔力时改为3点"),
        new(分叉刻针,1,'刻',500,"",0,0,"刻印25%额外获得1槽"),
        new(聚魔透镜,2,'刻',1800,"",0,0,"刻印魔力+1，刻印产能需求+10%"),
        new(回旋刻轮,2,'刻',1800,"",0,0,"刻印保点15%，刻印产能需求+20%"),
        new(空间刻刀,3,'刻',5500,"",0,0,"原符文槽不超过3时，刻印额外+1槽，魔力−1（最低1）"),
        new(深渊魔眼,4,'刻',15000,"",0,0,"刻印25%魔力与槽位增量同时翻倍，刻印产能需求+35%"),
        new(微光符盘,1,'符',500,"",0,0,"原消耗1魔力的符文基础属性+25%"),
        new(重纹印章,2,'符',1800,"",0,0,"重复符文从第二枚起基础属性+35%，共鸣仍只计一种"),
        new(起源罗盘,2,'符',1800,"",0,0,"起源共鸣+20%，类型共鸣−10%"),
        new(元素棱镜,3,'符',5500,"",0,0,"类型共鸣+30%，起源共鸣−10%"),
        new(虚空容器,3,'符',5500,"",0,0,"整件装备前两枚4魔力符文各少耗1魔力，附魔产能需求+30%"),
        new(创世残页,4,'符',15000,"",0,0,"特殊组合共鸣+50%，至少两组时改为+70%。类型和起源共鸣−15%"),
        new(柔毛笔尖,1,'饰',500,"",0,0,"装饰失败率−10个百分点"),
        new(节彩墨盒,2,'饰',1800,"",0,0,"装饰材料免耗15%"),
        new(流金丝线,2,'饰',1800,"",0,0,"无图时最高已解锁阶风格总概率+10点。装饰产能需求+15%"),
        new(留白画框,3,'饰',5500,"",0,0,"装饰保点20%，装饰产能需求+25%"),
        new(神来之笔,4,'饰',15000,"",0,0,"设计图主风格+8点，装饰产能需求+35%"),
        new(加厚羊皮纸,1,'绘',500,"",0,0,"设计图次数+1，设计产能需求+10%"),
        new(专注墨水,2,'绘',1800,"",0,0,"专精设计图概率+15点，其余按比例降低"),
        new(灵感画架,3,'绘',5500,"",0,0,"60%从三、四阶随机主风格，40%正常抽取。设计产能需求+30%"),
        new(万彩图册,4,'绘',15000,"",0,50,"20%额外绘制一张独立的同族设计图，设计产能需求+30%"),
        new(素纹印板,1,'专',500,"",0,0,"普通、简易图纸的刻印、附魔、装饰产能需求−25%"),
        new(军团纹章,2,'专',1800,"",0,0,"制式、实用图纸首次刻印额外+2魔力、+1槽"),
        new(秘法星盘,3,'专',5500,"",0,0,"魔法、闪耀图纸的符文和共鸣属性+15%"),
        new(宫廷画架,3,'专',5500,"",0,0,"时尚、奢华图纸使用设计图时主风格+6点，装饰成功套装属性+10%"),
        new(英灵圣印,4,'专',15000,"",0,0,"英雄、潜力图纸首次刻印和首次装饰各50%返还对应点数，刻印和装饰产能需求+25%"),
    };
    internal BlacksmithFunction Station => (int)id>=200 ? BlacksmithFunction.Enchanting :
        (int)id>=100 ? BlacksmithFunction.Processing : BlacksmithFunction.Forging;
    static readonly Dictionary<ForgeId,ForgePart> index = new();
    static ForgePart()
    {
        foreach(var p in All) index.Add(p.id,p);
        foreach(var p in ProcessingParts) index.Add(p.id,p);
        foreach(var p in MagicParts) index.Add(p.id,p);
    }
    internal static ForgePart Get(ForgeId id) => index.TryGetValue(id,out var p) ? p : null;
    internal static string Kind(char c) => c switch
        { '刻'=>"刻印",'符'=>"符文",'饰'=>"装饰",'绘'=>"设计",'研'=>"研磨",'钻'=>"钻孔",'晶'=>"宝石",'动'=>"动力",'材'=>"材料",'精'=>"精密",'专'=>"专属",'万'=>"万用", _=>"主工具" };
}

// 领取后永久解锁。更换主工具卸下模块，已获得的部件永久保留。
[Serializable]
internal sealed class ForgeRack
{
    internal List<ForgeId> owned=new();
    internal ForgeId main=空;
    internal ForgeId[] modules=Array.Empty<ForgeId>();
    internal string lastRecipe;
    internal int consecutive;

    internal ForgePart Main => ForgePart.Get(main);
    internal bool Incense => Array.IndexOf(modules,引火圣徽)>=0;
    internal int Capacity => Sum(true);
    internal int Upkeep => Sum(false);
    int Sum(bool capacity)
    {
        if(Main==null) return 0;
        int n=capacity?Main.capacity:Main.upkeep;
        foreach(var id in modules)
        {
            var mod=ForgePart.Get(id);
            if(mod!=null) n+=capacity?mod.capacity:mod.upkeep;
        }
        return n;
    }
    internal bool Fits(ForgePart mod,int slot) => Main!=null && mod!=null && !mod.Main && slot>=0 && slot<modules.Length &&
        mod.Station==Main.Station && mod.tier<=Main.tier && (Main.slots[slot]=='万' || Main.slots[slot]==mod.kind);

    internal bool Change(ForgeId id,int slot,out string note)
    {
        if(id!=空 && !owned.Contains(id)) {note="尚未获得";return false;}
        var part=ForgePart.Get(id);
        if(id==空 && slot<0)
        {
            main=空;
            modules=Array.Empty<ForgeId>();
            lastRecipe=null;
            consecutive=0;
            note="已卸下主工具和全部模块";
            return true;
        }
        if(part?.Main==true)
        {
            if(id==main) {note="已经装备";return false;}
            main=id;
            modules=new ForgeId[part.slots.Length];
            lastRecipe=null;
            consecutive=0;
            note="已换用"+part.Name+"，旧模块已收回";
            return true;
        }
        if(slot<0 || slot>=modules.Length || id!=空 && !Fits(part,slot))
        {note="模块类型不匹配或位阶超过主工具";return false;}
        if(id!=空 && Array.IndexOf(modules,id)>=0) {note="同名模块只能安装一次";return false;}
        modules[slot]=id;
        note=id==空?"模块已卸下":"已安装"+part.Name;
        return true;
    }

    internal bool Guaranteed(string id) => main==泰坦锻造机 && lastRecipe==id && consecutive==4;
    internal void Completed(string id)
    {
        if(main!=泰坦锻造机) return;
        consecutive=lastRecipe==id ? (consecutive+1)%5 : 1;
        lastRecipe=id;
    }
}

// 每件订单只保存已生效的参数。基础材料与圣遗物均先预留，整单免耗在成功入库时结算。
[Serializable]
internal sealed class ForgePlan
{
    internal ForgeId main;
    internal bool noPrecision,noRelic,standard,incense,dial,lining,freeBlock,dragon;
    internal int capacityDelta, materialExtra, free, focus, twice, triple,points,decor,magicSlots,sockets;
    internal float score;
    internal bool Moon => main==月纹精铸炉;
    internal string Blocked(CraftOptions opt) =>
        opt.precise && noPrecision ? "当前工具或模块禁止这件装备精密制造" :
        opt.relic!=null && noRelic ? "当前工具或模块禁止这件装备使用圣遗物" : null;
    internal int MaterialExtra(bool precise) =>
        (precise ? (Moon ? 20 : 50) : 0)+(main==星陨天炉?50:0)+materialExtra;
    internal int Required(int normal,bool precise) =>
        default(BlueprintUpgrades).RequiredAmount(normal,MaterialExtra(precise));
    internal float ToolScore(bool perfect,bool master,float blessing) => Mathf.Min(1.5f,score+
        (lining && perfect ? .75f:0)+(dial && master && blessing>=2 ? 1:0));
    internal float OrderCost(bool perfect,bool master,float blessing) =>
        1+Mathf.Max(-60,capacityDelta+(lining && perfect?30:0)+(dial && master && blessing>=2?10:0))/100f;
    internal int Waiver(bool perfect) => freeBlock?0:Math.Min(45,free+(main==灰烬循环炉 && perfect?15:0));
    internal int Triple => main==星陨天炉?0:Math.Min(30,triple);
    internal int Double(bool twin) => main==星陨天炉?0:Math.Min(90-Triple,twice+(twin?10:0));

    internal ForgePlan(ForgeRack rack,EquipmentDefinition d,CraftOptions opt,BlueprintTraits? current=null)
    {
        main=rack.main;
        var traits=current??BlueprintCatalog.For(d.id);
        bool Has(T t)=>traits.Level(t)>=0;
        int rank=d.rank;
        standard=Has(T.制式);
        bool hero=Has(T.英雄);
        bool potential=Has(T.潜力);
        switch(main)
        {
            case 铁匠手锤: free=(rank<=2?20:0)+(traits.Count==0?5:0);break;
            case 风箱连锤: capacityDelta=rank<=2?-20:25; if(rank==1) twice=15;break;
            case 军械铸造台:
                if(standard){capacityDelta=-20;twice=15;}
                if(rank>=5) capacityDelta+=25;
                break;
            case 恒温熔炉: score=.75f;focus=70;capacityDelta=15;break;
            case 月纹精铸炉:
                if(!opt.precise) capacityDelta=40;
                else if(rank>=4) score=.5f;
                break;
            case 灰烬循环炉: free=25;capacityDelta=30;break;
            case 泰坦锻造机:
                capacityDelta=-35;noPrecision=noRelic=true;
                if(standard || Has(T.简易)) free=20;
                break;
            case 星陨天炉:
                capacityDelta=40;
                if(rank>=5 && opt.relic!=null) score=.75f;
                if(hero || potential) points=2;
                if(hero && opt.precise) decor=1;
                break;
        }
        string c=d.category;
        foreach(var id in rack.modules)
        {
            switch(id)
            {
                case 轻型传动轴: capacityDelta-=5;break;
                case 高速齿轮组: capacityDelta-=12;break;
                case 永动核心: capacityDelta-=8;break;
                case 余料筛网: free+=3;break;
                case 精细分料器: free+=6;capacityDelta+=5;break;
                case 逆流回收器: free+=9;capacityDelta+=8;break;
                case 贤者坩埚: free+=12;break;
                case 恒温铜环: focus+=15;break;
                case 百炼砧面 when c is "剑" or "匕首" or "战斧" or "战锤": score+=.5f;capacityDelta+=15;break;
                case 龙鳞压板 when c is "铠甲" or "装甲" or "盾牌" or "头盔":score+=.5f;materialExtra+=15;break;
                case 鹰眼校准器 when c is "弓" or "弩" or "火枪" or "大炮":score+=.75f;capacityDelta+=25;break;
                case 秘银导管 when c is "法杖" or "戒指" or "护身符" or "强化石":score+=.75f;materialExtra+=25;break;
                case 天平核心: focus+=45;capacityDelta+=10;break;
                case 无瑕炉衬: lining=opt.precise;break;
                case 制式模具 when standard:capacityDelta-=20;break;
                case 轻裁刀组:
                    if(Has(T.简易)) capacityDelta-=20;
                    if(Has(T.实用)) twice+=12;
                    break;
                case 导魔坩埚 when Has(T.魔法):magicSlots=1;capacityDelta+=10;break;
                case 精密砧座:capacityDelta+=opt.precise?-20:10;break;
                case 星辉磨盘:
                    if(Has(T.闪耀)) sockets=1;
                    if(Has(T.时尚)) decor++;
                    if(Has(T.闪耀)||Has(T.时尚)) capacityDelta+=15;
                    break;
                case 龙息炉心 when rank>=5 || potential:capacityDelta+=15;dragon=true;break;
                case 月光纺轮 when Has(T.时尚):score+=.5f;capacityDelta+=15;break;
                case 王室印模 when hero || Has(T.奢华):score+=.5f;freeBlock=true;break;
                case 天工刻度盘:dial=true;break;
                case 引火圣徽:incense=true;break;
                case 双刃锻模 when c is "剑" or "匕首": twice+=Has(T.实用) ? 30 : 20;triple+=3;capacityDelta+=10;break;
                case 军团压模 when c is "头盔" or "护手" or "战靴":twice+=Has(T.制式) ? 35 : 25;triple+=5;materialExtra+=10;break;
                case 连弦机 when c is "弓" or "弩":twice+=Has(T.潜力) ? 30 : 20;triple+=5;capacityDelta+=10;break;
                case 批量纺织机 when c is "帽子" or "手套" or "鞋子" or "法袍":twice+=Has(T.时尚) ? 40 : 30;triple+=8;noPrecision=true;break;
                case 流水装配线 when c is "火枪" or "大炮" or "科学部件":twice+=Has(T.简易) ? 35 : 25;triple+=6;capacityDelta+=15;break;
                case 千面铸模 when standard:twice+=40;triple+=10;materialExtra+=20;noRelic=true;break;
            }
        }
        if(standard && traits.armyMaster) twice+=18;
        focus=Math.Min(85,focus);
    }


    internal int Copies(int roll,bool twin,bool guaranteed)
    {
        if(main==星陨天炉) return 1;
        if(roll<Triple || (guaranteed && standard)) return 3;
        return guaranteed || roll<Triple+Double(twin)?2:1;
    }
    internal void Finish(BlacksmithJob job,bool guaranteed)
    {
        var gear=job.equipment;
        bool twin=job.upgrades.commerce>=3;
        job.copies=Copies(Triple+Double(twin)>0?UnityEngine.Random.Range(0,100):99,twin,guaranteed);
        job.doubleOutput=job.copies==2;
        int percent=Waiver(job.materialQualityScore>=2);
        bool spared=percent>0 && UnityEngine.Random.Range(0,100)<percent;
        job.waived=spared;
        job.keptRelic=main==星陨天炉 && job.options.relic!=null && UnityEngine.Random.Range(0,100)<25;
        if(spared && main==灰烬循环炉) gear.processingPoints++;
        if(points>0 && UnityEngine.Random.Range(0,100)<40) gear.processingPoints+=points;
        if(dragon && UnityEngine.Random.Range(0,100)<30) gear.processingPoints++;
        gear.decorationPoints+=decor;
        gear.runeSlotCount=Math.Min(EquipmentProcessingRules.MaxRuneSlotCount,gear.runeSlotCount+magicSlots);
        gear.socketCount=Math.Min(EquipmentProcessingRules.MaxSocketLevel,gear.socketCount+sockets);
    }
}


public sealed partial class BlacksmithWorkshopSystem
{
    private ForgeRack forgeRack;
    // 配方列表在一次重绘中会多次查询同一配方，入队快照不再修改。
    [NonSerialized] private Dictionary<string,CraftOptions> forgePreviews;
    private CraftOptions ForgePreview(string id, CraftOptions raw)
    {
        forgePreviews ??= new();
        if (forgePreviews.TryGetValue(id,out var cached) && cached.precise==raw.precise && cached.relic==raw.relic)
            return cached;
        var definition=EquipmentRegistry.Find(id);
        if (definition==null) return raw;
        return forgePreviews[id]=new CraftOptions(raw,new ForgePlan(Forge,definition,raw,blueprintProficiency.GetUpgrades(id).traits));
    }
    internal ForgeRack Forge => forgeRack ??= new ForgeRack();
    internal bool CanChangeForge => forgeSpent<=0 && QueueFor(BlacksmithFunction.Forging).Count==0;
    // 预览队尾追加一单。取消前面的订单会改变保底位置，结算仍以实际入库顺序为准。
    internal bool NextForgeGuaranteed(string recipe)
    {
        if (Forge.main!=泰坦锻造机) return false;
        int run=Forge.consecutive;
        string previous=Forge.lastRecipe;
        foreach(var job in QueueFor(BlacksmithFunction.Forging))
        {
            if(job?.options.plan==null) continue;
            run=previous==job.blueprintId ? (run+1)%5 : 1;
            previous=job.blueprintId;
        }
        return previous==recipe && run==4;
    }
    internal int ForgeLevel => ArtisanGrowth.Level(Artisan?.productionExperience ?? 0);

    internal ForgeRack RackFor(BlacksmithFunction function) => BlacksmithFunctionRules.Station(function) switch
    {
        BlacksmithFunction.Processing => ProcessingTools,
        BlacksmithFunction.Enchanting => MagicTools,
        _ => Forge
    };

    internal bool UnlockPart(ForgeId id)
    {
        var part=ForgePart.Get(id);
        if(part==null) return false;
        var list=RackFor(part.Station).owned;
        if(list.Contains(id)) return false;
        list.Add(id);
        return true;
    }

    internal bool ChangeForge(ForgeId id,int slot,out string note,bool processing=false)
        => ChangeForge(id,slot,out note,processing?BlacksmithFunction.Processing:BlacksmithFunction.Forging);

    internal bool ChangeForge(ForgeId id,int slot,out string note,BlacksmithFunction station)
    {
        station=BlacksmithFunctionRules.Station(station);
        if(id!=空)
        {
            var part=ForgePart.Get(id);
            if(part==null || part.Station!=station) {note="工具所属工艺不符";return false;}
            if(ForgeLevel<part.Level) {note=$"需要工匠达到 {part.Level} 级";return false;}
        }
        if(station==BlacksmithFunction.Enchanting)
        {
            if(!CanChangeMagic) {note="本回合已使用魔法与装饰产能或队列未清空";return false;}
            return MagicTools.Change(id,slot,out note);
        }
        if(station==BlacksmithFunction.Processing)
        {
            if(!CanChangeProcessing) {note="本回合已加工或加工队列未清空，暂不能更换";return false;}
            return ProcessingTools.Change(id,slot,out note);
        }
        if(!CanChangeForge) {note="本回合已锻造或锻造队列未清空，暂不能更换";return false;}
        if (!Forge.Change(id,slot,out note)) return false;
        forgePreviews?.Clear();
        return true;
    }
}
