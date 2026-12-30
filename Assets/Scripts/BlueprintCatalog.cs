using System.Collections.Generic;
using T = BlueprintTrait;

// 图纸特性按装备 ID 固定。未列出的普通装备和其他配方不附加特性。
internal static class BlueprintCatalog
{
    private static readonly Dictionary<string, BlueprintTraits> traits = new()
    {
        // 匕首
        { "doc_dagger_01_bone", new(T.闪耀) }, // 1阶 兽骨短匕
        { "doc_dagger_02", new(T.时尚, T.潜力) }, // 2阶 猎鹿匕首
        { "doc_dagger_03", new(T.魔法) }, // 3阶 蛇牙
        { "doc_dagger_04_throat", new(T.实用) }, // 4阶 断喉
        { "doc_dagger_05_owl", new(T.奢华) }, // 5阶 夜枭之眼
        { "doc_dagger_05", new(T.制式) }, // 5阶 血蔷薇
        { "doc_dagger_06_skinner", new(T.实用) }, // 6阶 剥皮者
        { "doc_dagger_07", new(T.英雄, T.潜力) }, // 7阶 千面之刃
        // 剑
        { "doc_sword_01_short", new(T.简易) }, // 1阶 短剑
        { "doc_sword_02", new(T.实用, T.奢华) }, // 2阶 阔剑
        { "doc_sword_03", new(T.魔法) }, // 3阶 霜纹剑
        { "doc_sword_04_dusk", new(T.英雄) }, // 4阶 暮色之剑
        { "doc_sword_05_lionheart", new(T.英雄) }, // 5阶 狮心剑
        { "doc_sword_05", new(T.潜力) }, // 5阶 龙焰之剑
        { "doc_sword_06", new(T.英雄) }, // 6阶 灰烬使者
        { "doc_sword_07_ragnarok", new(T.魔法, T.英雄) }, // 7阶 诸神黄昏
        // 战斧
        { "doc_battleaxe_hatchet", new(T.潜力) }, // 1阶 单手斧
        { "doc_battleaxe_woodcutter", new(T.简易) }, // 1阶 伐木斧
        { "doc_battleaxe_wavebreaker", new(T.奢华) }, // 2阶 断浪斧
        { "doc_battleaxe_rocksplitter", new(T.魔法) }, // 3阶 裂岩斧
        { "doc_battleaxe_bloodthirst", new(T.制式, T.简易) }, // 4阶 嗜血斧
        { "doc_battleaxe_northern", new(T.英雄) }, // 5阶 北境之斧
        { "doc_battleaxe_calamity", new(T.制式) }, // 6阶 灾厄之斧
        { "doc_battleaxe_bloodfang", new(T.实用) }, // 6阶 血牙
        { "doc_battleaxe_skyswallow", new(T.闪耀) }, // 7阶 吞天者
        // 战锤
        { "doc_warhammer_mace", new(T.实用) }, // 1阶 钉头锤
        { "doc_warhammer_iron", new(T.闪耀) }, // 2阶 铁锤
        { "doc_warhammer_earthsplitter", new(T.制式, T.潜力) }, // 3阶 裂地
        { "doc_warhammer_thunder", new(T.实用) }, // 4阶 雷音
        { "doc_warhammer_heavypressure", new(T.简易) }, // 5阶 重压
        { "doc_warhammer_mountainshaker", new(T.英雄) }, // 5阶 撼岳
        { "doc_warhammer_titan", new(T.时尚) }, // 6阶 泰坦之握
        { "doc_warhammer_starfall", new(T.时尚, T.闪耀) }, // 7阶 星陨
        // 长矛
        { "doc_spear_harpoon", new(T.简易) }, // 1阶 鱼叉
        { "doc_spear_short", new(T.制式, T.魔法) }, // 2阶 短枪
        { "doc_spear_dragontooth", new(T.潜力) }, // 3阶 龙牙枪
        { "doc_spear_cavalry", new(T.时尚) }, // 3阶 骑枪
        { "doc_spear_skyripper", new(T.闪耀) }, // 4阶 裂空
        { "doc_spear_dragonslayer", new(T.时尚) }, // 5阶 屠龙长枪
        { "doc_spear_frost", new(T.时尚) }, // 6阶 寒霜长枪
        { "doc_spear_eternal", new(T.魔法, T.实用) }, // 7阶 永恒之枪
        // 弓
        { "hunter_bow_001", new(T.闪耀) }, // 1阶 猎弓
        { "doc_bow_birch", new(T.时尚, T.潜力) }, // 2阶 桦木弓
        { "doc_bow_war", new(T.实用) }, // 3阶 战弓
        { "doc_bow_horn", new(T.英雄) }, // 3阶 角弓
        { "doc_bow_windchaser", new(T.制式) }, // 4阶 追风
        { "doc_bow_frost", new(T.奢华) }, // 5阶 寒霜
        { "doc_bow_sunpiercer", new(T.魔法, T.潜力) }, // 6阶 贯日
        { "doc_bow_elvenking", new(T.闪耀) }, // 7阶 精灵王之弓
        { "doc_bow_starchaser", new(T.魔法) }, // 7阶 逐星
        // 弩
        { "doc_crossbow_hand", new(T.制式) }, // 1阶 手弩
        { "doc_crossbow_repeating", new(T.制式) }, // 2阶 连弩
        { "doc_crossbow_heavy", new(T.简易) }, // 2阶 重弩
        { "doc_crossbow_power", new(T.实用) }, // 3阶 劲弩
        { "doc_crossbow_soulchaser", new(T.魔法) }, // 4阶 追魂
        { "doc_crossbow_citylink", new(T.闪耀, T.时尚) }, // 5阶 连城
        { "doc_crossbow_soullock", new(T.奢华) }, // 6阶 锁魂
        { "doc_crossbow_shadow", new(T.英雄) }, // 7阶 暗影弩
        { "doc_crossbow_dragonslayer", new(T.潜力) }, // 7阶 屠龙弩
        // 火枪
        { "doc_musket_flint", new(T.制式) }, // 1阶 燧石短铳
        { "doc_musket_double", new(T.简易) }, // 2阶 双管枪
        { "doc_musket_long", new(T.奢华) }, // 2阶 长火铳
        { "doc_musket_demonhunter", new(T.奢华, T.实用) }, // 3阶 猎魔枪
        { "doc_musket_burst", new(T.英雄) }, // 4阶 爆裂
        { "doc_musket_dragonbreath", new(T.时尚) }, // 5阶 龙息
        { "doc_musket_silverbullet", new(T.时尚) }, // 6阶 银弹
        { "doc_musket_judgment", new(T.魔法) }, // 7阶 审判
        { "doc_musket_endtimes", new(T.潜力, T.英雄) }, // 7阶 终焉
        // 大炮
        { "doc_cannon_mortar", new(T.实用) }, // 1阶 石臼炮
        { "doc_cannon_long", new(T.奢华) }, // 2阶 长管炮
        { "doc_cannon_siege", new(T.魔法) }, // 3阶 攻城炮
        { "doc_cannon_landslide", new(T.魔法) }, // 4阶 山崩
        { "doc_cannon_thunder", new(T.制式, T.实用) }, // 4阶 雷霆
        { "doc_cannon_dragonroar", new(T.实用) }, // 5阶 龙吼
        { "doc_cannon_sunset", new(T.时尚) }, // 6阶 落日
        { "doc_cannon_requiem", new(T.潜力) }, // 7阶 安魂曲
        // 法杖
        { "doc_staff_apprentice", new(T.魔法) }, // 1阶 学徒杖
        { "doc_staff_elemental", new(T.奢华) }, // 2阶 元素杖
        { "doc_staff_oak", new(T.潜力) }, // 2阶 橡木法杖
        { "doc_staff_crystal", new(T.潜力, T.简易) }, // 3阶 水晶杖
        { "doc_staff_starspeech", new(T.魔法) }, // 4阶 星语
        { "doc_staff_chaos", new(T.闪耀) }, // 5阶 混沌
        { "doc_staff_myriad", new(T.制式) }, // 6阶 万象
        { "doc_staff_world", new(T.实用) }, // 7阶 世界之杖
        { "doc_staff_archmage", new(T.魔法, T.闪耀) }, // 7阶 大法师之杖
        // 战兽爪牙
        { "doc_beast_wolf", new(T.魔法) }, // 1阶 狼牙
        { "doc_beast_bear", new(T.时尚) }, // 2阶 熊爪
        { "doc_beast_lion", new(T.潜力) }, // 3阶 狮鬃
        { "doc_beast_frostwolf", new(T.实用) }, // 4阶 霜狼獠牙
        { "doc_beast_nightmare", new(T.制式) }, // 5阶 梦魇獠牙
        { "doc_beast_wyvern", new(T.实用) }, // 5阶 翼龙爪
        { "doc_beast_fenrir", new(T.英雄, T.潜力) }, // 6阶 芬里尔爪
        { "doc_beast_behemoth", new(T.闪耀) }, // 7阶 贝希摩斯之颚
        // 帽子
        { "doc_armor_156", new(T.时尚) }, // 1阶 草帽
        { "doc_armor_158", new(T.时尚) }, // 2阶 风帽
        { "doc_armor_160", new(T.奢华) }, // 3阶 猎鹿帽
        { "doc_armor_159", new(T.实用) }, // 3阶 旅者兜帽
        { "doc_armor_162", new(T.制式) }, // 4阶 暗影兜帽
        { "doc_armor_163", new(T.奢华, T.闪耀) }, // 5阶 星织兜帽
        { "doc_armor_166", new(T.简易) }, // 6阶 鸦羽帽
        { "doc_armor_168", new(T.魔法) }, // 7阶 命运之帽
        // 头盔
        { "doc_armor_170", new(T.简易) }, // 1阶 铁盔
        { "doc_armor_171", new(T.魔法) }, // 2阶 锁子盔
        { "doc_armor_173", new(T.实用) }, // 3阶 覆面盔
        { "doc_armor_174", new(T.简易) }, // 3阶 骑士盔
        { "doc_armor_176", new(T.英雄) }, // 4阶 黑铁盔
        { "doc_armor_178", new(T.潜力, T.闪耀) }, // 5阶 霜盔
        { "doc_armor_179", new(T.魔法) }, // 6阶 血誓盔
        { "doc_armor_182", new(T.英雄) }, // 7阶 皇帝盔
        // 法袍
        { "doc_armor_183", new(T.魔法) }, // 1阶 学徒袍
        { "doc_armor_184", new(T.闪耀) }, // 1阶 粗布袍
        { "doc_armor_186", new(T.魔法) }, // 2阶 旅者袍
        { "doc_armor_187", new(T.制式) }, // 3阶 贤者长袍
        { "doc_armor_190", new(T.奢华, T.时尚) }, // 4阶 暗影袍
        { "doc_armor_192", new(T.奢华) }, // 5阶 虚空织袍
        { "doc_armor_193", new(T.英雄) }, // 6阶 时空袍
        { "doc_armor_194", new(T.简易) }, // 6阶 深渊袍
        { "doc_armor_195", new(T.潜力, T.时尚) }, // 7阶 世界织袍
        // 皮甲
        { "doc_armor_198", new(T.简易) }, // 1阶 软革甲
        { "doc_armor_200", new(T.时尚) }, // 2阶 猎装
        { "doc_leather_03", new(T.闪耀) }, // 3阶 游侠轻甲
        { "doc_leather_04", new(T.实用, T.时尚) }, // 4阶 影行甲
        { "doc_leather_05", new(T.英雄) }, // 5阶 龙皮甲
        { "doc_armor_206", new(T.魔法) }, // 5阶 梦魇皮甲
        { "doc_leather_06", new(T.奢华) }, // 6阶 魅影甲
        { "doc_leather_07", new(T.潜力) }, // 7阶 无影甲
        // 铠甲
        { "doc_armor_212", new(T.时尚) }, // 1阶 链甲
        { "doc_armor_211", new(T.奢华) }, // 1阶 铁片甲
        { "doc_armor_214", new(T.制式) }, // 2阶 半身板甲
        { "doc_armor_215", new(T.潜力, T.英雄) }, // 3阶 全身板甲
        { "doc_armor_217", new(T.简易) }, // 4阶 龙鳞甲
        { "doc_armor_220", new(T.闪耀) }, // 5阶 黑曜甲
        { "doc_armor_221", new(T.闪耀) }, // 6阶 血誓铠甲
        { "doc_armor_222", new(T.时尚) }, // 6阶 堕落者甲
        { "doc_armor_224", new(T.制式, T.实用) }, // 7阶 不死战甲
        // 装甲
        { "doc_armor_225", new(T.制式) }, // 1阶 铁板甲
        { "doc_armor_226", new(T.实用) }, // 1阶 重装甲
        { "doc_armor_228", new(T.闪耀) }, // 2阶 堡垒甲
        { "doc_armor_229", new(T.潜力) }, // 3阶 壁垒甲
        { "doc_armor_232", new(T.实用, T.简易) }, // 4阶 黑曜装甲
        { "doc_armor_234", new(T.英雄) }, // 5阶 泰坦甲
        { "doc_armor_235", new(T.英雄) }, // 6阶 深渊装甲
        { "doc_armor_236", new(T.魔法) }, // 6阶 霜巨人甲
        { "doc_armor_238", new(T.闪耀, T.英雄) }, // 7阶 世界之甲
        // 鞋子
        { "doc_armor_239", new(T.制式, T.奢华) }, // 1阶 布鞋
        { "doc_armor_242", new(T.时尚) }, // 2阶 旅者靴
        { "doc_armor_241", new(T.魔法) }, // 2阶 皮靴
        { "doc_armor_243", new(T.英雄) }, // 3阶 游侠靴
        { "doc_armor_246", new(T.时尚) }, // 4阶 夜行靴
        { "doc_armor_248", new(T.时尚) }, // 5阶 风行者之靴
        { "doc_armor_250", new(T.闪耀, T.潜力) }, // 6阶 逐星靴
        { "doc_armor_252", new(T.简易) }, // 7阶 虚空之靴
        { "doc_armor_251", new(T.实用) }, // 7阶 瞬息靴
        // 战靴
        { "doc_armor_253", new(T.时尚) }, // 1阶 铁靴
        { "doc_armor_255", new(T.奢华) }, // 2阶 重靴
        { "doc_armor_258", new(T.制式) }, // 3阶 马刺靴
        { "doc_armor_260", new(T.时尚) }, // 4阶 岩靴
        { "doc_armor_259", new(T.英雄) }, // 4阶 雷音靴
        { "doc_armor_261", new(T.简易, T.魔法) }, // 5阶 龙爪靴
        { "doc_armor_264", new(T.潜力) }, // 6阶 碎地靴
        { "doc_armor_265", new(T.魔法) }, // 7阶 泰坦战靴
        // 手套
        { "doc_armor_267", new(T.闪耀) }, // 1阶 布手套
        { "doc_armor_270", new(T.潜力) }, // 2阶 猎手套
        { "doc_armor_272", new(T.时尚) }, // 3阶 精工手套
        { "doc_armor_273", new(T.魔法) }, // 4阶 影织手套
        { "doc_armor_274", new(T.实用, T.简易) }, // 4阶 法师手套
        { "doc_armor_276", new(T.英雄) }, // 5阶 疾风手套
        { "doc_armor_278", new(T.奢华) }, // 6阶 吸魂手套
        { "doc_armor_280", new(T.魔法) }, // 7阶 混沌手套
        // 护手
        { "doc_armor_281", new(T.实用) }, // 1阶 铁护手
        { "doc_armor_284", new(T.制式) }, // 2阶 尖刺护手
        { "doc_armor_285", new(T.闪耀) }, // 3阶 壁垒护手
        { "doc_armor_288", new(T.制式) }, // 4阶 岩拳
        { "doc_armor_287", new(T.英雄) }, // 4阶 雷音护手
        { "doc_armor_289", new(T.简易, T.时尚) }, // 5阶 龙爪护手
        { "doc_armor_292", new(T.实用) }, // 6阶 山岳护手
        { "doc_armor_294", new(T.闪耀) }, // 7阶 灭世护手
        // 战兽护甲
        { "doc_armor_295", new(T.制式) }, // 1阶 兽皮甲
        { "doc_armor_297", new(T.闪耀) }, // 2阶 硬革兽甲
        { "doc_armor_298", new(T.实用) }, // 2阶 鳞甲
        { "doc_armor_300", new(T.制式, T.简易) }, // 3阶 刺甲
        { "doc_armor_302", new(T.简易) }, // 4阶 霜狼甲
        { "doc_armor_303", new(T.制式) }, // 5阶 龙兽甲
        { "doc_armor_305", new(T.潜力) }, // 6阶 利维坦甲
        { "doc_armor_306", new(T.奢华) }, // 6阶 芬里尔甲
        { "doc_armor_307", new(T.时尚, T.简易) }, // 7阶 巨龙甲
        // 盾牌
        { "doc_armor_309", new(T.简易) }, // 1阶 木盾
        { "doc_armor_312", new(T.简易) }, // 2阶 铁盾
        { "doc_armor_314", new(T.闪耀) }, // 3阶 塔盾
        { "doc_armor_313", new(T.潜力) }, // 3阶 骑士盾
        { "doc_armor_315", new(T.制式) }, // 4阶 龙鳞盾
        { "doc_armor_317", new(T.制式) }, // 5阶 秘银盾
        { "doc_armor_320", new(T.时尚, T.英雄) }, // 6阶 梦魇盾
        { "doc_armor_322", new(T.英雄) }, // 7阶 不死者之盾
        // 强化石
        { "doc_accessory_324", new(T.时尚) }, // 1阶 青燧石
        { "doc_accessory_325", new(T.制式) }, // 2阶 坚硬石
        { "doc_accessory_327", new(T.潜力) }, // 3阶 精炼石
        { "doc_accessory_328", new(T.魔法) }, // 3阶 磨心石
        { "doc_accessory_329", new(T.奢华) }, // 4阶 元素结晶
        { "doc_accessory_331", new(T.闪耀, T.奢华) }, // 5阶 星屑石
        { "doc_accessory_333", new(T.简易) }, // 6阶 深渊结晶
        { "doc_accessory_336", new(T.英雄) }, // 7阶 混沌核心
        // 护身符
        { "doc_accessory_337", new(T.魔法) }, // 1阶 木符
        { "doc_accessory_340", new(T.闪耀) }, // 2阶 护身铜牌
        { "doc_accessory_339", new(T.潜力) }, // 2阶 铜符
        { "doc_accessory_342", new(T.奢华) }, // 3阶 月长石符
        { "doc_accessory_344", new(T.奢华) }, // 4阶 蛇形符
        { "doc_accessory_346", new(T.闪耀) }, // 5阶 梦魇符
        { "doc_accessory_348", new(T.时尚, T.制式) }, // 6阶 渡鸦符
        { "doc_accessory_350", new(T.实用) }, // 7阶 世界之符
        { "doc_accessory_349", new(T.英雄) }, // 7阶 无面符
        // 戒指
        { "doc_ring_01", new(T.实用) }, // 1阶 铜环
        { "doc_accessory_352", new(T.魔法) }, // 1阶 铁指环
        { "doc_accessory_354", new(T.奢华) }, // 2阶 金戒
        { "doc_ring_03", new(T.闪耀) }, // 3阶 宝石戒
        { "doc_ring_04", new(T.时尚) }, // 4阶 月辉戒
        { "doc_accessory_360", new(T.潜力) }, // 5阶 黑曜戒
        { "doc_ring_06", new(T.简易) }, // 6阶 命运之戒
        { "doc_accessory_362", new(T.时尚, T.闪耀) }, // 6阶 吸魂戒
        { "doc_accessory_364", new(T.奢华) }, // 7阶 混沌之戒
        // 技能卷轴
        { "doc_accessory_366", new(T.魔法) }, // 1阶 基础卷
        { "doc_accessory_368", new(T.简易) }, // 2阶 速成卷
        { "doc_accessory_370", new(T.英雄) }, // 3阶 秘术卷
        { "doc_accessory_372", new(T.奢华) }, // 4阶 禁咒卷
        { "doc_accessory_371", new(T.潜力) }, // 4阶 大师卷
        { "doc_accessory_373", new(T.实用) }, // 5阶 宗师卷
        { "doc_accessory_375", new(T.潜力, T.制式) }, // 6阶 传说卷
        { "doc_accessory_377", new(T.英雄) }, // 7阶 禁典残页
        // 药剂
        { "doc_accessory_380", new(T.潜力, T.简易) }, // 1阶 提神剂
        { "doc_accessory_382", new(T.潜力) }, // 2阶 熊力剂
        { "doc_accessory_384", new(T.制式) }, // 3阶 铁肤剂
        { "doc_accessory_385", new(T.制式) }, // 4阶 龙血剂
        { "doc_accessory_388", new(T.奢华) }, // 5阶 梦魇露
        { "doc_accessory_387", new(T.闪耀) }, // 5阶 不死鸟之泪
        { "doc_accessory_389", new(T.英雄, T.奢华) }, // 6阶 不死之泉
        { "doc_accessory_391", new(T.实用) }, // 7阶 世界树之露
        // 科学部件
        { "doc_accessory_394", new(T.实用) }, // 1阶 简易发条
        { "doc_accessory_396", new(T.时尚) }, // 2阶 铁连杆
        { "doc_accessory_398", new(T.简易) }, // 3阶 蒸汽阀
        { "doc_accessory_399", new(T.潜力) }, // 4阶 魔能核心
        { "doc_accessory_400", new(T.魔法) }, // 4阶 差分机
        { "doc_accessory_402", new(T.闪耀, T.潜力) }, // 5阶 永动轴
        { "doc_accessory_404", new(T.简易) }, // 6阶 时空曲轴
        { "doc_accessory_406", new(T.魔法) }, // 7阶 混沌引擎
    };

    internal static BlueprintTraits For(string id) =>
        id != null && traits.TryGetValue(id, out var pair) ? pair : default;
}
