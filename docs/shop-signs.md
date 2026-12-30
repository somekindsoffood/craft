# 铁匠铺招牌美术记录

使用内置图像生成工具（image_gen）分别绘制 12 张透明 PNG。参考图为 [铁匠铺工艺标识](../Assets/Resources/UI/AtelierSigns.png)。店内悬挂招牌与经营看板使用同一份图片。

## 生成提示词

每张图使用以下共用提示词，末尾接表格中的对应主题。

> 单独绘制一块架空西幻游戏铁匠铺的实体悬挂招牌，透明背景，作二维游戏精灵。仅参考示例的手绘材质、铜金色轮廓、光影和物品概括方式。只画一个招牌，构图正面平视，牌面是横向紧凑的立体雕刻徽章，整体宽高比约 1.55 比 1，上边缘有两个很短的深铁链挂环。中央一枚巨大、简单、具有辨识度的彩绘浮雕图案填满牌面，不留文字位置，不要横条按钮。大色块、干净的深棕色描边、少量暖亮切面、细节适中，游戏中缩到100像素宽也清晰，统一从左上方受光。横向画布，主体居中完整，约占画幅宽度90%，四周透明边距。无任何汉字、数字、字母，无场景、墙、投影、水印、图集、旋转视角。主题细节：

| 招牌 | 图片路径 | 主题 |
| --- | --- | --- |
| 老铁匠铺 | [Assets/Resources/UI/ShopSigns/Forge.png](../Assets/Resources/UI/ShopSigns/Forge.png) | 一只巨大的钢铁方锤斜放在银灰色铁砧上，铁砧下方三簇暖橘火苗，深胡桃木盾牌底，黄铜包边。 |
| 百炼军械 | [Assets/Resources/UI/ShopSigns/Arsenal.png](../Assets/Resources/UI/ShopSigns/Arsenal.png) | 两把交叉的宽刃银剑衬在一顶钢盔背后，头盔有短短的暗红色羽缨。铁灰色切角盾面，暗红漆边。 |
| 皇家御造 | [Assets/Resources/UI/ShopSigns/Royal.png](../Assets/Resources/UI/ShopSigns/Royal.png) | 深靛蓝与金色盾徽，中央是一顶醒目的三尖黄金王冠，王冠正中一颗红色方宝石，两侧短金月桂叶。 |
| 英雄工坊 | [Assets/Resources/UI/ShopSigns/Hero.png](../Assets/Resources/UI/ShopSigns/Hero.png) | 绛红色厚木圆盾中央铸造金色五角勇士勋章，勋章两侧张开一对大而简洁的象牙白羽翼。 |
| 万货商行 | [Assets/Resources/UI/ShopSigns/Merchant.png](../Assets/Resources/UI/ShopSigns/Merchant.png) | 青绿色宽木招牌中央一架古铜色双盘天秤，盘子里是一摞金色钱币与一卷红色布匹。 |
| 七曜珠宝 | [Assets/Resources/UI/ShopSigns/Jewel.png](../Assets/Resources/UI/ShopSigns/Jewel.png) | 孔雀蓝色的八边木质牌匾，中央一颗非常大的切面翡翠嵌在黄金托架内，配两颗小四角星。 |
| 星环秘坊 | [Assets/Resources/UI/ShopSigns/Arcane.png](../Assets/Resources/UI/ShopSigns/Arcane.png) | 深紫蓝的椭圆牌匾，中央一枚发光的紫色水晶球，倾斜的金色星轨和一弯月牙环抱着水晶球。 |
| 金丝华庭 | [Assets/Resources/UI/ShopSigns/Silk.png](../Assets/Resources/UI/ShopSigns/Silk.png) | 暖酒红色的雕花木牌，中央一个饱满的金丝线轴，斜插一枚银色缝衣针，顺滑的玫红丝带在两侧飘动。 |
| 精工修造 | [Assets/Resources/UI/ShopSigns/Repair.png](../Assets/Resources/UI/ShopSigns/Repair.png) | 墨绿切角牌匾，巨大的黄铜齿轮上交叉着一把窄头锻锤和一支银色工匠扳手，造型朴实。 |
| 平价铁铺 | [Assets/Resources/UI/ShopSigns/Bargain.png](../Assets/Resources/UI/ShopSigns/Bargain.png) | 朴素原木多边形牌匾，中央悬挂一枚厚实的银色马蹄铁和叠放的一对亮铜币，深棕铁制包角。 |
| 珍品阁 | [Assets/Resources/UI/ShopSigns/Rare.png](../Assets/Resources/UI/ShopSigns/Rare.png) | 深紫漆木牌匾，中央开启的古铜色宝箱中露出一颗大红宝石和几枚金币，发出温暖的金色微光。 |
| 冒险者之家 | [Assets/Resources/UI/ShopSigns/Explorer.png](../Assets/Resources/UI/ShopSigns/Explorer.png) | 松绿色木质牌匾上，中央一枚鲜明的黄铜罗盘，红色磁针指向右上方，后面一卷展开的浅色旧羊皮地图。 |
