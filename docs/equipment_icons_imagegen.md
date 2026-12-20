# 装备图标重绘记录

本批使用内置 ImageGen 绘制，覆盖 EquipmentRegistry 当前使用的 29 类、406 件装备。图标位于 Assets/Resources/equipments 下的同名目录。单件为 256 × 256 RGBA 透明 PNG，沿用原文件名与 Unity GUID。

每张原图默认按五列三行从左向右、从上到下排列。下表按原图顺序记录实际使用的格子和导出长边像素，空余备选格不导入。安魂曲与青燧石使用文末追加图集的第 9 格和第 8 格，原图集中的对应格跳过。匕首保留短刃与紧凑握柄，剑保留较长的剑身。装备大小随轮廓调整，左上角为强化点数留白。弓弦和弩臂之间保留透明区域。

法袍、皮甲、铠甲与装甲均以斜前方视角呈现，法袍和皮甲放大主体。领口、肩部、衣摆、材质和色彩用于区分各款。

鞋子、靴子、手套和护手每格一双。战兽爪牙使用角套、口衔、护爪等造型，战兽护甲保留胸甲和侧甲。大部分盾牌采用侧转视角，皇帝盾保持正面。戒指每阶两枚。青燧石沿用原装备的 whetstone 文件名。

## 匕首（dagger）

| 格 | 名称 | 文件 | 长边（px） |
| --- | --- | --- | --- |
| 1 | 锈刃小刀 | rusty_dagger.png | 138 |
| 2 | 兽骨短匕 | bone_dagger.png | 151 |
| 3 | 猎鹿匕首 | hunters_dagger.png | 158 |
| 4 | 雾影短匕 | mist_dagger.png | 146 |
| 5 | 寒鸦之喙 | crow_beak_dagger.png | 145 |
| 6 | 蛇牙 | snake_fang_dagger.png | 155 |
| 7 | 断喉 | throat_cutter_dagger.png | 164 |
| 8 | 影缝 | shadow_stitch_dagger.png | 153 |
| 9 | 夜枭之眼 | owl_eye_dagger.png | 166 |
| 10 | 血蔷薇 | blood_rose_dagger.png | 175 |
| 11 | 剥皮者 | skinner_dagger.png | 156 |
| 12 | 无面者 | faceless_dagger.png | 150 |
| 13 | 月陨 | moonfall_dagger.png | 173 |
| 14 | 千面之刃 | thousand_faces_dagger.png | 175 |

```text
Use case: game asset sprite sheet PNG. Exactly 15 distinct isolated single fantasy RPG inventory items in an immaculate rectangular array of 5 columns and 3 rows, canvas 5:3 landscape. True alpha transparency, all empty space alpha zero, including enclosed gaps. No scenery, absolutely NO background colors, no logos, no text or letters or labels or numbers, no boxes, no tiles, no drop shadows, no sparkles, no pedestals, no extra pieces. Every complete item centered in its own equal square cell at 74% size, clear wide transparent gaps, fully separated, no overlap, never touching edges. Beautiful cohesive hand-painted illustrated game inventory style: strong dark umber outline, crisp chunky readable shapes, clean color blocks, soft bevels, controlled specular painted highlights top left, lively rich colors. Not photoreal. Readable at 96px. Each item has its OWN very different outer silhouette, angle, color, design, proportions and finish. Vary direction deliberately. Humble functional to mythic crafted. SMALL HAND KNIVES AND STABBING DAGGERS only, never swords. Very SHORT broad stubby or hooked blades ONLY as long as the thick full-size handle, very small or no crossguards, large grips, one per cell. Mix slash and backslash angles and blades pointing down.
Left to right, EXACTLY FIVE items in each row.
Row 1: rusty chipped little iron utility knife; offwhite knapped bone shiv leather thongs points left; antler hilt broad dark hunting knife; silver mist curved skinner cloud blue pommel; black hooked raven beak dagger downwards.
Row 2: emerald wavy snake fang kris with tiny serpent hilt; crimson angular cleaver with finger hole black grip; needle thin black purple stiletto silver thread wrap; gold owl eye at root of broad indigo triangular blade; short red thorn dagger with rose pommel.
Row 3: crescent steel skinning knife brown ring handle; faceless white mask hilt dark kunai; glowing opal crescent hook blade midnight grip; faceted rainbow folding shard knife with mask pommel; dark gold short push dagger T grip.
```

## 剑（sword）

| 格 | 名称 | 文件 | 长边（px） |
| --- | --- | --- | --- |
| 1 | 铁剑 | iron_sword.png | 219 |
| 2 | 短剑 | short_sword.png | 185 |
| 3 | 阔剑 | broad_sword.png | 226 |
| 4 | 长剑 | long_sword.png | 194 |
| 5 | 霜纹剑 | frost_pattern_sword.png | 229 |
| 6 | 斩马刀 | horse_cutter_saber.png | 194 |
| 7 | 晨曦之刃 | dawn_blade.png | 231 |
| 8 | 暮色之剑 | dusk_sword.png | 194 |
| 9 | 龙焰之剑 | dragonflame_sword.png | 235 |
| 10 | 狮心剑 | lionheart_sword.png | 194 |
| 11 | 灰烬使者 | ashbringer_sword.png | 231 |
| 12 | 誓约胜利之剑 | oath_victory_sword.png | 198 |
| 13 | 王者之剑 | kings_sword.png | 225 |
| 14 | 诸神黄昏 | ragnarok_sword.png | 239 |

```text
Use case: game asset sprite sheet PNG. Exactly 15 distinct isolated single fantasy RPG inventory items in an immaculate rectangular array of 5 columns and 3 rows, canvas 5:3 landscape. True alpha transparency, all empty space alpha zero, including enclosed gaps. No scenery, absolutely NO background colors, no logos, no text or letters or labels or numbers, no boxes, no tiles, no drop shadows, no sparkles, no pedestals, no extra pieces. Every complete item centered in its own equal square cell at 74% size, clear wide transparent gaps, fully separated, no overlap, never touching edges. Beautiful cohesive hand-painted illustrated game inventory style: strong dark umber outline, crisp chunky readable shapes, clean color blocks, soft bevels, controlled specular painted highlights top left, lively rich colors. Not photoreal. Readable at 96px. Each item has its OWN very different outer silhouette, angle, color, design, proportions and finish. Vary direction deliberately. Humble functional to mythic crafted. ONLY complete long swords. Each has a very LONG blade, reaching 3.5 to 5 times the handle length, crossguard, pommel. Slender diagonal weapons extending between opposite corners of each cell. Alternate bottom left to upper right and bottom right to upper left pointing tips, several tip-down, some vertical. No daggers or knives.
Left to right, EXACTLY FIVE items in each row.
Row 1: long grey iron sword plain bar guard chestnut grip; short broad silver leaf sword bronze hilt points upper left; very wide rectangular teal steel greatsword; extra slender mirror steel longsword long quillons; ice blue saber with white frost etching.
Row 2: huge sweeping single edged red tasseled horse cleaver; ivory radiant dawn blade gold sunburst guard; curved dark dusk purple blade silver moon guard; flamberge with ruby lava cutting edge black hilt; lion pommel knight sword gold guard blue fuller.
Row 3: ashen jagged charcoal slab orange cracks; gleaming white ceremonial blade blue enamel wing crossguard; royal blue crystal crowned two handed gold sword; apocalyptic broken tip black obsidian greatsword fiery red fissure; slender sunset amber rapier.
```

## 皮甲（leather_armor）

| 格 | 名称 | 文件 | 长边（px） |
| --- | --- | --- | --- |
| 1 | 生皮甲 | rawhide_armor.png | 224 |
| 2 | 软革甲 | soft_leather_armor.png | 231 |
| 3 | 硬皮甲 | hard_leather_armor.png | 230 |
| 4 | 猎装 | hunting_garb.png | 234 |
| 5 | 游侠轻甲 | ranger_light_armor.png | 239 |
| 6 | 蛇皮甲 | snakeskin_armor.png | 231 |
| 7 | 影行甲 | shadowstep_armor.png | 236 |
| 8 | 夜行皮甲 | nightwalker_leather.png | 233 |
| 9 | 龙皮甲 | dragonhide_armor.png | 229 |
| 10 | 梦魇皮甲 | nightmare_leather.png | 241 |
| 11 | 魅影甲 | phantom_armor.png | 242 |
| 12 | 噬魂皮甲 | soul_eater_leather.png | 231 |
| 13 | 无影甲 | shadowless_armor.png | 236 |
| 14 | 混沌皮甲 | chaos_leather.png | 234 |

```text
Use case: stylized fantasy RPG game inventory sprite sheet. Exactly 15 isolated illustrations on fully transparent background, 5 columns by 3 rows of square cells, landscape 5:3. NO text, no numbers, no borders, no floor, no shadow, no human, no limbs, no head, no helmet, no mannequin. Bold dark umber outlines, bright rich game palette and painterly highlight from top left, broad crisp color blocks and sculptural hand-painted detail legible at 100px.
Light leather torso armor. Chunky broad shoulders, clear front opening, strap, pockets or unique buckle always seen. Show front details! From collar to belt. No arms.
LOCK CAMERA for every garment: same three-quarter FRONT view angled JUST 20 degrees toward screen LEFT. Both shoulders and full chest front visible. The chest center stripe sits just slightly LEFT of center, viewer sees the front panel and a little bit of the garment's right-hand edge. The near shoulder on image RIGHT is slightly bigger. Level perspective, upright, NO profile, no back view, no turning away, no tilt. Vary silhouette dramatically, shape, hem length, material, palette and luster based on each name. Large, broad, chunky and centered, full garment within 84 percent of each cell, clear transparent gutters, no overlap, no cropping. Absolutely empty alpha-zero negative space.
Exactly 5 items per row left to right.
Row 1: rough tan animal hide vest with shaggy sheepskin shoulder yolk and rawhide tie; buttery cinnamon soft sleeveless leather waistcoat with eyelets and zigzag cord down chest; hard claret cuirass with three rigid horizontal curved plates, brass studs and twin side buckles; olive hunters short leather jacket with crossbody belt, bulky tool pouches; woodland green ranger leaf mantle over pale chestnut leather with bow-shaped bronze buckle.
Row 2: jade snakeskin chevron scales on curved sleeveless bodice gold piping; asymmetrical smoke grey shoulder cape pinned over charcoal corslet with single clasp; navy stealth leathers woven cross straps, crimson wrapped obi; wine red overlapping dragon scale hide, swept spiny pauldrons; dark purple nightmare harness of twisted black thorn vines with eye gem.
Row 3: pearly opalescent icy aqua ghost duelist coat flared split tails silver trim; black and teal leather with large ivory raven skull clasp and turquoise feathers; sleek graphite sleeveless assassin wrap, high collar, diagonal silver slash of silk; chaos leather glossy plum with orange lava fissures and one horned shoulder; bronze riding jacket.
```

## 弓（bow）

| 格 | 名称 | 文件 | 长边（px） |
| --- | --- | --- | --- |
| 1 | 猎弓 | bow_hunter.png | 201 |
| 2 | 短弓 | bow_short.png | 169 |
| 3 | 长弓 | bow_long.png | 234 |
| 4 | 桦木弓 | bow_birch.png | 200 |
| 5 | 角弓 | bow_horn.png | 191 |
| 6 | 战弓 | bow_war.png | 198 |
| 7 | 穿云 | bow_cloudpiercer.png | 225 |
| 8 | 追风 | bow_windchaser.png | 206 |
| 9 | 落月 | bow_moonfall.png | 206 |
| 10 | 寒霜 | bow_frost.png | 198 |
| 11 | 破军 | bow_armybreaker.png | 230 |
| 12 | 贯日 | bow_sunpiercer.png | 199 |
| 13 | 精灵王之弓 | bow_elvenking.png | 237 |
| 14 | 逐星 | bow_starchaser.png | 198 |

```text
Use case: transparent game asset sprite sheet PNG. Exactly 15 separate fantasy RPG inventory items, a precise rectangular array of 5 columns and 3 rows, canvas 5:3 landscape. True transparent alpha, all empty space alpha zero, including holes and enclosed gaps. Absolutely NO backgrounds, no text, no letters, labels, numbers, boxes, tiles, shadows on ground, sparkles, pedestals or secondary props. Complete items centered in equal square cells, 74% size with wide transparent gaps, no overlap, never touching edges. Beautiful consistent hand-painted fantasy strategy game inventory illustrations: bold dark umber outlines, crisp chunky readable shapes, clean color blocks, soft bevels and controlled painted highlights top left, lively rich colors, readable at 96px. Not photoreal. Make each design have a DISTINCT silhouette, angle, palette, proportions and finish. Alternate orientation right and left. Humble functional to mythic crafted. Only traditional archery BOWS in clear side view. For every bow exactly two balanced limbs joined by a narrow grip in the middle and one fine continuous straight DARK brown bowstring taut from tip to tip. The entire space INSIDE the bow is fully transparent, absolutely no white, no fill. No arrows, no sights, no crossbars, no quivers. Elegant D or recurve profiles leaning diagonally, alternate orientations.
In strict order left to right, EXACTLY FIVE separate icons each row.
Row 1: warm walnut hunting bow green wrapped grip; compact dark yew shortbow tilted left; tall simple graceful golden oak longbow; white birch bow red leather grip; black ivory tipped Mongol horn recurve.
Row 2: thick banded iron warbow; sky-blue tall silver wingtip bow; slender leaf green elven wind recurve; smooth indigo and gold lunar crescent bow; ice blue crystalline jagged frost recurve.
Row 3: crimson heavy military compound horn bow brass flanges; golden sunblade bow with red ends; green royal bow ivory filigree leaf tips; midnight blue star bow dotted golden limbs; plain reddish flatbow.
```

## 戒指（ring）

| 格 | 名称 | 文件 | 长边（px） |
| --- | --- | --- | --- |
| 1 | 铜环 | copper_band.png | 125 |
| 2 | 银戒 | silver_ring.png | 132 |
| 3 | 宝石戒 | gem_ring.png | 160 |
| 4 | 月辉戒 | moonlight_ring.png | 159 |
| 5 | 龙戒 | dragon_ring.png | 173 |
| 6 | 命运之戒 | fate_ring.png | 177 |
| 7 | 无界之戒 | boundless_ring.png | 189 |

```text
Use case: transparent game asset sprite sheet PNG. Exactly 15 separate fantasy RPG inventory items, a precise rectangular array of 5 columns and 3 rows, canvas 5:3 landscape. True transparent alpha, all empty space alpha zero, including holes and enclosed gaps. Absolutely NO backgrounds, no text, no letters, labels, numbers, boxes, tiles, shadows on ground, sparkles, pedestals or secondary props. Complete items centered in equal square cells, 74% size with wide transparent gaps, no overlap, never touching edges. Beautiful consistent hand-painted fantasy strategy game inventory illustrations: bold dark umber outlines, crisp chunky readable shapes, clean color blocks, soft bevels and controlled painted highlights top left, lively rich colors, readable at 96px. Not photoreal. Make each design have a DISTINCT silhouette, angle, palette, proportions and finish. Alternate orientation right and left. Humble functional to mythic crafted. ONE fantasy finger ring floating alone in each square. All have a CLEAR open hole through the ring showing fully TRANSPARENT negative space. Varied angle and sizes from a humble metal band to weighty magical signets. Different silhouettes. No fingers, no pedestals.
In strict order left to right, EXACTLY FIVE separate icons each row.
Row 1: weathered copper band; finely chased mirror silver ring; garnet cushion cut gem gold ring; crescent silver ring blue moonstone; coiled red dragon around fiery stone.
Row 2: wheel of fate sapphire filigree gold ring; iridescent prismatic band open floating amethyst; hammered rough iron ring; gold signet; emerald double serpent ring.
Row 3: cosmic blue star top ring; black obsidian signet; soul capture purple lantern ring; chaotic swirling fiery ring; verdigris ancient copper ring.
```

## 帽子（hat）

| 格 | 名称 | 文件 | 长边（px） |
| --- | --- | --- | --- |
| 1 | 布帽 | cloth_cap.png | 151 |
| 2 | 草帽 | straw_hat.png | 190 |
| 3 | 皮帽 | leather_cap.png | 163 |
| 4 | 风帽 | wind_hood.png | 174 |
| 5 | 旅者兜帽 | traveler_hood.png | 191 |
| 6 | 猎鹿帽 | deerstalker.png | 172 |
| 7 | 巫师尖帽 | wizard_hat.png | 221 |
| 8 | 暗影兜帽 | shadow_hood.png | 182 |
| 9 | 星织兜帽 | starwoven_hood.png | 206 |
| 10 | 夜行帽 | nightwalker_hat.png | 184 |
| 11 | 智者之冠 | sage_crown.png | 190 |
| 12 | 鸦羽帽 | raven_feather_hat.png | 202 |
| 13 | 无面兜帽 | faceless_hood.png | 197 |
| 14 | 命运之帽 | hat_of_fate.png | 225 |

```text
Use case: transparent game asset sprite sheet PNG. Exactly 15 separate fantasy RPG inventory items, a precise rectangular array of 5 columns and 3 rows, canvas 5:3 landscape. True transparent alpha, all empty space alpha zero, including holes and enclosed gaps. Absolutely NO backgrounds, no text, no letters, labels, numbers, boxes, tiles, shadows on ground, sparkles, pedestals or secondary props. Complete items centered in equal square cells, 74% size with wide transparent gaps, no overlap, never touching edges. Beautiful consistent hand-painted fantasy strategy game inventory illustrations: bold dark umber outlines, crisp chunky readable shapes, clean color blocks, soft bevels and controlled painted highlights top left, lively rich colors, readable at 96px. Not photoreal. Make each design have a DISTINCT silhouette, angle, palette, proportions and finish. Alternate orientation right and left. Humble functional to mythic crafted. Soft fantasy hats, caps, hoods and circlets ONLY. Absolutely no heads, faces, busts or bodies. Empty dark hollow hood interiors. Distinct silhouettes from many cultures, tilting in different directions, clearly different fabric textures.
In strict order left to right, EXACTLY FIVE separate icons each row.
Row 1: slouchy tan linen cap; broad round woven straw sunhat green cord; trapper leather cap ear flaps; billowing pale blue pointed cowl; olive travelers hood cream patch and small brass clasp.
Row 2: brown deerstalker tweed hunting cap; tall floppy purple wizard cone wide brim; dark charcoal angular assassin hood; blue starlit silk hood gold trim; black masked navy turban.
Row 3: ivory scholar tiara with jade center; dramatic dark teal tricorn hat with raven plumes; bone white faceless priest hood red lining; wide sweeping crimson astrologer hat with zodiac brass disc; noble green feather beret.
```

## 头盔（helmet）

| 格 | 名称 | 文件 | 长边（px） |
| --- | --- | --- | --- |
| 1 | 皮盔 | leather_helm.png | 162 |
| 2 | 铁盔 | iron_helm.png | 179 |
| 3 | 锁子盔 | chainmail_helm.png | 191 |
| 4 | 半面盔 | half_face_helm.png | 180 |
| 5 | 覆面盔 | visored_helm.png | 195 |
| 6 | 骑士盔 | knight_helm.png | 209 |
| 7 | 龙鳞盔 | dragonscale_helm.png | 197 |
| 8 | 黑铁盔 | black_iron_helm.png | 202 |
| 9 | 狮鹫盔 | griffin_helm.png | 221 |
| 10 | 霜盔 | frost_helm.png | 209 |
| 11 | 血誓盔 | blood_oath_helm.png | 216 |
| 12 | 梦魇盔 | nightmare_helm.png | 210 |
| 13 | 不死者之盔 | undying_helm.png | 215 |
| 14 | 皇帝盔 | emperor_helm.png | 219 |

```text
Use case: transparent game asset sprite sheet PNG. Exactly 15 clearly separated fantasy RPG inventory items, a precise rectangular array of 5 columns and 3 rows, canvas 5:3 landscape. True transparent alpha, all empty space alpha zero, including holes and enclosed gaps. Absolutely NO backgrounds, no text, no letters, labels, numbers, boxes, tiles, shadows on ground, sparkles, pedestals or secondary props. Complete items centered in equal square cells, 70% size with wide transparent gaps, no overlap, never touching edges. Beautiful consistent hand-painted fantasy strategy game inventory illustrations: bold dark umber outlines, crisp chunky readable shapes, clean color blocks, soft bevels and controlled painted highlights top left, lively rich colors, readable at 96px. Not photoreal. Make each design have a DISTINCT silhouette, angle, palette, proportions and finish. Alternate orientation right and left. Humble functional to mythic crafted. Empty wearable metal helmets. Show the side, cheek plates, visor and crest, never straight towards viewer. Strongly ANGLED 3/4 views like inventory art on a turntable. Each object is rotated 45-60 degrees in DEPTH around its vertical axis, revealing its side or back. Alternate between looking up, down and from side. Dramatically foreshortened, exaggerated depth. Avoid mirror symmetry, avoid straight-on front poses.
In strict order left to right, EXACTLY FIVE separate grouped icons each row.
Row 1: russet leather skullcap straps seen obliquely from above; steel kettle helm broad rim side profile facing right; grey chainmail coif covering neck empty black opening turned far left; open bronze nasal guard helm with cheeks three-quarter view to right; box shaped antique full faced iron great helm viewed from the left.
Row 2: pointed silver knight visor red crest seen obliquely from above; turquoise swept dragon scale helm side profile facing right; black iron ridged kabuto mask turned far left; white gold griffon eagle helmet wing fins three-quarter view to right; angular pale blue frost spires helmet viewed from the left.
Row 3: crimson gladiator helmet tall curved black crest seen obliquely from above; dark violet ram horn barbute side profile facing right; aged bone skull sallet tattered hood turned far left; ornate Byzantine gold emperor helm royal blue plume three-quarter view to right; copper archer helmet viewed from the left.
Preserve exactly the order of the 15 illustrated helmets in 5 columns by 3 rows, preserving their angled poses, proportions, colors and dark outlines. Give them a perfectly transparent background, completely remove every trace of hazy background and gray halo surrounding the objects and in gaps and holes, true zero alpha all around the helmets. Very clean separated inventory sprites. Retain space between them. No light, no shadow, no box, no background, no text.
```

## 法袍（robe）

| 格 | 名称 | 文件 | 长边（px） |
| --- | --- | --- | --- |
| 1 | 学徒袍 | apprentice_robe.png | 233 |
| 2 | 粗布袍 | coarse_robe.png | 232 |
| 3 | 元素长袍 | elemental_robe.png | 245 |
| 4 | 旅者袍 | traveler_robe.png | 235 |
| 5 | 贤者长袍 | sage_robe.png | 244 |
| 6 | 月光袍 | moonlight_robe.png | 244 |
| 7 | 星辉袍 | starlight_robe.png | 244 |
| 8 | 暗影袍 | shadow_robe.png | 246 |
| 9 | 巫师袍 | wizard_robe.png | 239 |
| 10 | 虚空织袍 | voidwoven_robe.png | 246 |
| 11 | 时空袍 | timestream_robe.png | 246 |
| 12 | 深渊袍 | abyssal_robe.png | 244 |
| 13 | 世界织袍 | worldwoven_robe.png | 246 |
| 14 | 寂灭袍 | annihilation_robe.png | 246 |

```text
Use case: stylized fantasy RPG game inventory sprite sheet. Exactly 15 isolated illustrations on fully transparent background, 5 columns by 3 rows of square cells, landscape 5:3. NO text, no numbers, no borders, no floor, no shadow, no human, no limbs, no head, no helmet, no mannequin. Bold dark umber outlines, bright rich game palette and painterly highlight from top left, broad crisp color blocks and sculptural hand-painted detail legible at 100px.
Cloth mage robes. Close, wide full silhouettes, short and mid-length flared hems, very wide swinging sleeves give maximum width. Hood, collar, fabric drape and sash prominently visible.
LOCK CAMERA for every garment: same three-quarter FRONT view angled JUST 20 degrees toward screen LEFT. Both shoulders and full chest front visible. The chest center stripe sits just slightly LEFT of center, viewer sees the front panel and a little bit of the garment's right-hand edge. The near shoulder on image RIGHT is slightly bigger. Level perspective, upright, NO profile, no back view, no turning away, no tilt. Vary silhouette dramatically, shape, hem length, material, palette and luster based on each name. Large, broad, chunky and centered, full garment within 84 percent of each cell, clear transparent gutters, no overlap, no cropping. Absolutely empty alpha-zero negative space.
Exactly 5 items per row left to right.
Row 1: apprentice creamy hooded robe, navy shoulder stole, rope belt; rough ochre sackcloth poncho robe, patch-stitched with wide sleeves; split crimson flame and sapphire ice elemental coat with tall sculpted collar; olive hooded travelers robe cross body satchel; sage ivory wide ceremonial sleeves and long jade lapel.
Row 2: midnight silver crescent flowing moonlit robe with flying ribbons; navy astrologer star print, gold flared sleeves, gold scarf; black tattered shadow cloak torn violet lining; violet wizard belted overcoat broad cuffs, tan leather scroll pouches; deep peacock green spiral folded silk gown.
Row 3: clockmaker ivory brocade coat with bronze gear shaped front buckle; oxblood abyss robe hooked high collar and claw sleeves; lush emerald and cream world tree mantle with gold embroidered roots and white blooms; ashen ragged shroud, black sunburst over torn bone white strips; amber linen monk tunic.
Edit this sprite sheet. Keep the same count, order, all 15 individual robe identities, colors, motifs and style. Keep landscape EXACTLY FIVE COLUMNS and THREE ROWS. Make these changes: turn every torso into a consistent oblique THREE QUARTER FRONT pose, facing LEFT by 30 degrees. Do not face the viewer directly. Show most of chest AND some of side panel on image RIGHT. The chest medallion or closure sits LEFT of center; near shoulder at viewer right is slightly larger. NO back views or profiles. Maintain the full garment, dynamism of the outlines, glossy bevels, handpainted detail. No heads, no limbs. Leave some room between sprites by shrinking each to 85 percent within its cell. Genuine transparent background, all empty areas alpha zero. Completely remove faint low opacity haze, shadows and noise from between icons. No text, props, background, frames or cast shadows.
```

## 铠甲（armor）

| 格 | 名称 | 文件 | 长边（px） |
| --- | --- | --- | --- |
| 1 | 铁片甲 | iron_scale_armor.png | 208 |
| 2 | 链甲 | chainmail.png | 204 |
| 3 | 锁子甲 | chain_armor.png | 229 |
| 4 | 半身板甲 | half_plate.png | 215 |
| 5 | 全身板甲 | full_plate.png | 217 |
| 6 | 骑士甲 | knight_armor.png | 222 |
| 7 | 龙鳞甲 | dragonscale_armor.png | 226 |
| 8 | 霜铁甲 | frost_iron_armor.png | 215 |
| 9 | 秘银铠甲 | mithril_armor.png | 223 |
| 10 | 黑曜甲 | obsidian_armor.png | 227 |
| 11 | 血誓铠甲 | blood_oath_armor.png | 228 |
| 12 | 堕落者甲 | fallen_armor.png | 223 |
| 13 | 皇帝铠甲 | emperor_armor.png | 224 |
| 14 | 不死战甲 | undying_battle_armor.png | 213 |

```text
Use case: stylized fantasy RPG game inventory sprite sheet. Exactly 15 isolated illustrations on fully transparent background, 5 columns by 3 rows of square cells, landscape 5:3. NO text, no numbers, no borders, no floor, no shadow, no human, no limbs, no head, no helmet, no mannequin. Bold dark umber outlines, bright rich game palette and painterly highlight from top left, broad crisp color blocks and sculptural hand-painted detail legible at 100px.
Medieval metal armor. Focus on the chest insignia and both shoulder pieces. Empty torso only.
LOCK CAMERA for every garment: same three-quarter FRONT view angled JUST 20 degrees toward screen LEFT. Both shoulders and full chest front visible. The chest center stripe sits just slightly LEFT of center, viewer sees the front panel and a little bit of the garment's right-hand edge. The near shoulder on image RIGHT is slightly bigger. Level perspective, upright, NO profile, no back view, no turning away, no tilt. Vary silhouette dramatically, shape, hem length, material, palette and luster based on each name. Large, broad, chunky and centered, full garment within 84 percent of each cell, clear transparent gutters, no overlap, no cropping. Absolutely empty alpha-zero negative space.
Exactly 5 items per row left to right.
Row 1: rusted rough iron lamellar apron vest with vertical brown rope ties; short sleeve bronze chain shirt over red-brown padding; long silver ringmail hauberk cobalt blue shoulder cloth with crescent trim; polished slim fluted half breastplate with diagonal brown strap and no sleeves; shining full steel armor with big articulated shoulder cups high gorget and waist lames.
Row 2: white knight surcoat with crimson cross over iron pauldrons and flowing single scarlet cape; emerald dragon scale jacket golden hooked trim; frost-forged blue steel mail with very large white fur collar; elegant silver mithril leaf shaped breastplate turquoise silk waist sash; faceted black obsidian cuirass angular asymmetric spikes violet drape.
Row 3: lacquered vermilion samurai lamellar box pauldrons braided cords; dark fallen knight with one tattered steel wing pauldron cracked breastplate; baroque imperial gold embossed muscle cuirass red cloak across one shoulder; undead armor made of pale curved ribs and tattered grey mail; bronze city guard jacket.
```

## 装甲（plate_armor）

| 格 | 名称 | 文件 | 长边（px） |
| --- | --- | --- | --- |
| 1 | 铁板甲 | iron_plate.png | 212 |
| 2 | 重装甲 | heavy_armor.png | 216 |
| 3 | 攻城甲 | siege_armor.png | 212 |
| 4 | 堡垒甲 | bastion_armor.png | 218 |
| 5 | 壁垒甲 | rampart_armor.png | 224 |
| 6 | 巨人甲 | giant_armor.png | 218 |
| 7 | 魔像甲 | golem_armor.png | 224 |
| 8 | 黑曜装甲 | obsidian_plate.png | 225 |
| 9 | 龙钢甲 | dragonsteel_armor.png | 226 |
| 10 | 泰坦甲 | titan_armor.png | 213 |
| 11 | 深渊装甲 | abyssal_plate.png | 226 |
| 12 | 霜巨人甲 | frost_giant_armor.png | 229 |
| 13 | 灭世装甲 | worldender_plate.png | 221 |
| 14 | 世界之甲 | world_armor.png | 218 |

```text
Use case: stylized fantasy RPG game inventory sprite sheet. Exactly 15 isolated illustrations on fully transparent background, 5 columns by 3 rows of square cells, landscape 5:3. NO text, no numbers, no borders, no floor, no shadow, no human, no limbs, no head, no helmet, no mannequin. Bold dark umber outlines, bright rich game palette and painterly highlight from top left, broad crisp color blocks and sculptural hand-painted detail legible at 100px.
Very heavy massive tank-like fantasy torso plate armor. Broad bodied chest and both exaggerated shoulder guards, oversized chunky silhouette. Clearly recognizable as wearable armor with an open collar at top.
LOCK CAMERA for every garment: same three-quarter FRONT view angled JUST 20 degrees toward screen LEFT. Both shoulders and full chest front visible. The chest center stripe sits just slightly LEFT of center, viewer sees the front panel and a little bit of the garment's right-hand edge. The near shoulder on image RIGHT is slightly bigger. Level perspective, upright, NO profile, no back view, no turning away, no tilt. Vary silhouette dramatically, shape, hem length, material, palette and luster based on each name. Large, broad, chunky and centered, full garment within 84 percent of each cell, clear transparent gutters, no overlap, no cropping. Absolutely empty alpha-zero negative space.
Exactly 5 items per row left to right.
Row 1: dark grey riveted iron rectangle breastplate with two wide leather straps; rounded heavy navy diving suit armor with vented brass circle on chest; rusty iron siege armor with massive curled ram horns and a skull relief; fortress armor with two turret pauldrons, mossy stone battlements and green chest; ivory tower shield armor of overlapping white protective panels gold braces.
Row 2: primitive giant basalt harness with shaggy fur collar and bone ties; oxidized bronze and jade golem plates turquoise round chest reactor; deep amethyst obsidian crystal shard chestpiece with jagged spires; red dragon steel forged breastplate and two crimson swept wings; golden titan power suit with gigantic brass cog shoulders.
Row 3: violet sea abyss suit with curled octopus tendrils around a dark mouth vent; frost giant glacier ice armor with asymmetric crystal peaks; black apocalyptic boiler torso orange molten lava furnace grille twin chimneys; blue enamel world globe armor with bright gilded orbital rings floating over chest; green boiler breastplate.
Edit this sprite sheet. Keep the same count, order, all 15 individual plate armor identities, colors, motifs and style. Keep landscape EXACTLY FIVE COLUMNS and THREE ROWS. Make these changes: turn every torso into a consistent oblique THREE QUARTER FRONT pose, facing LEFT by 30 degrees. Do not face the viewer directly. Show most of chest AND some of side panel on image RIGHT. The chest medallion or closure sits LEFT of center; near shoulder at viewer right is slightly larger. NO back views or profiles. Maintain the full garment, dynamism of the outlines, glossy bevels, handpainted detail. No heads, no limbs. Leave some room between sprites by shrinking each to 85 percent within its cell. Genuine transparent background, all empty areas alpha zero. Completely remove faint low opacity haze, shadows and noise from between icons. No text, props, background, frames or cast shadows.
```

## 鞋子（shoes）

| 格 | 名称 | 文件 | 长边（px） |
| --- | --- | --- | --- |
| 1 | 布鞋 | cloth_shoes.png | 166 |
| 2 | 草鞋 | straw_sandals.png | 176 |
| 3 | 皮靴 | leather_shoes.png | 183 |
| 4 | 旅者靴 | traveler_boots.png | 198 |
| 5 | 游侠靴 | ranger_boots.png | 199 |
| 6 | 软底靴 | softsole_boots.png | 185 |
| 7 | 影靴 | shadow_boots.png | 181 |
| 8 | 夜行靴 | nightwalker_boots.png | 185 |
| 9 | 疾风靴 | gale_boots.png | 206 |
| 10 | 风行者之靴 | windwalker_boots.png | 208 |
| 11 | 无影靴 | shadowless_boots.png | 189 |
| 12 | 逐星靴 | starchaser_boots.png | 201 |
| 13 | 瞬息靴 | blink_boots.png | 193 |
| 14 | 虚空之靴 | void_boots.png | 208 |

```text
Use case: transparent game asset sprite sheet PNG. Exactly 15 clearly separated fantasy RPG inventory items, a precise rectangular array of 5 columns and 3 rows, canvas 5:3 landscape. True transparent alpha, all empty space alpha zero, including holes and enclosed gaps. Absolutely NO backgrounds, no text, no letters, labels, numbers, boxes, tiles, shadows on ground, sparkles, pedestals or secondary props. Complete items centered in equal square cells, 70% size with wide transparent gaps, no overlap, never touching edges. Beautiful consistent hand-painted fantasy strategy game inventory illustrations: bold dark umber outlines, crisp chunky readable shapes, clean color blocks, soft bevels and controlled painted highlights top left, lively rich colors, readable at 96px. Not photoreal. Make each design have a DISTINCT silhouette, angle, palette, proportions and finish. Alternate orientation right and left. Humble functional to mythic crafted. IMPORTANT EVERY icon is a full MATCHING PAIR of fantasy footwear, left AND right shoe, standing parallel one just behind the other, both toes and both cuffs visible, staggered and partly overlapping. Point pairs diagonally left or right, vary the angle. Each of the 15 icons contains TWO pieces touching as one connected group, equal color and design within pair. No singletons. Each row is FIVE PAIRS, compact and clearly separated from neighboring pairs. No legs, people, bodies, text, frame, floor or background.
In strict order left to right, EXACTLY FIVE separate grouped icons each row.
Row 1: pair of simple tan cloth slipper brown sole; pair of braided straw sandal green ties; pair of short chestnut folded leather ankle boot; pair of tan travel boot with straps thick cuff; pair of forest green ranger boot with leaf clasp.
Row 2: pair of auburn leather moccasin with soft fringe; pair of short black shadow shoe violet straps; pair of midnight navy ninja split toe ankle boot; pair of high jade winged speed boot; pair of cream long riding boot with gold feather cuff.
Row 3: pair of shadowless boot: slim matte charcoal suede ankle boot with indigo laces, pale cyan crescent clasp and tapered toe, leather sole; pair of dark royal blue gold star pointed boot; pair of red magical racing shoe with little gold wings; pair of black amethyst void boot with swirling cutout trim; pair of elegant smoky black hooded ankle boot dark teal silver buckles.
```

## 战靴（boots）

| 格 | 名称 | 文件 | 长边（px） |
| --- | --- | --- | --- |
| 1 | 铁靴 | iron_boots.png | 183 |
| 2 | 钉靴 | spiked_boots.png | 194 |
| 3 | 重靴 | heavy_boots.png | 208 |
| 4 | 骑士靴 | knight_boots.png | 213 |
| 5 | 壁垒战靴 | rampart_boots.png | 219 |
| 6 | 马刺靴 | spur_boots.png | 209 |
| 7 | 雷音靴 | thunder_boots.png | 212 |
| 8 | 岩靴 | rock_boots.png | 201 |
| 9 | 龙爪靴 | dragonclaw_boots.png | 215 |
| 10 | 践踏者 | trampler.png | 216 |
| 11 | 梦魇蹄铁 | nightmare_horseshoes.png | 208 |
| 12 | 碎地靴 | earthshatter_boots.png | 212 |
| 13 | 泰坦战靴 | titan_boots.png | 223 |
| 14 | 灭世之靴 | worldender_boots.png | 222 |

```text
Use case: transparent game asset sprite sheet PNG. Exactly 15 clearly separated fantasy RPG inventory items, a precise rectangular array of 5 columns and 3 rows, canvas 5:3 landscape. True transparent alpha, all empty space alpha zero, including holes and enclosed gaps. Absolutely NO backgrounds, no text, no letters, labels, numbers, boxes, tiles, shadows on ground, sparkles, pedestals or secondary props. Complete items centered in equal square cells, 70% size with wide transparent gaps, no overlap, never touching edges. Beautiful consistent hand-painted fantasy strategy game inventory illustrations: bold dark umber outlines, crisp chunky readable shapes, clean color blocks, soft bevels and controlled painted highlights top left, lively rich colors, readable at 96px. Not photoreal. Make each design have a DISTINCT silhouette, angle, palette, proportions and finish. Alternate orientation right and left. Humble functional to mythic crafted. IMPORTANT EVERY icon is a full MATCHING PAIR of fantasy footwear, left AND right shoe, standing parallel one just behind the other, both toes and both cuffs visible, staggered and partly overlapping. Point pairs diagonally left or right, vary the angle. Each of the 15 icons contains TWO pieces touching as one connected group, equal color and design within pair. No singletons. Each row is FIVE PAIRS, compact and clearly separated from neighboring pairs. No legs, people, bodies, text, frame, floor or background.
In strict order left to right, EXACTLY FIVE separate grouped icons each row.
Row 1: pair of plain short iron plated boot black straps; pair of hobnail brown steel boot studded sole; pair of thick blocky dark steel heavy greave; pair of shining articulated pointed knight sabaton with blue lining; pair of huge olive square toe fortress boot.
Row 2: pair of rust cavalry boot brass star spur; pair of bronze lightning greave with cyan inlay; pair of chunky stone foot armor basalt orange lines; pair of green dragon scale boot split metal toe claws; pair of enormous industrial stomper layered piston sole.
Row 3: pair of black & violet hoof-shaped nightmare boot with horseshoe; pair of fractured lava tread rock sabaton; pair of gold ivory titan high boot winged knee plate; pair of black red obsidian armored boot with jagged spikes; pair of short broad copper combat boot.
```

## 手套（gloves）

| 格 | 名称 | 文件 | 长边（px） |
| --- | --- | --- | --- |
| 1 | 布手套 | cloth_gloves.png | 166 |
| 2 | 粗皮手套 | rough_leather_gloves.png | 173 |
| 3 | 锁子手套 | chainmail_gloves.png | 182 |
| 4 | 猎手套 | hunter_gloves.png | 185 |
| 5 | 箭手手套 | archer_gloves.png | 181 |
| 6 | 精工手套 | finework_gloves.png | 186 |
| 7 | 影织手套 | shadowwoven_gloves.png | 191 |
| 8 | 法师手套 | mage_gloves.png | 208 |
| 9 | 龙鳞手套 | dragonscale_gloves.png | 200 |
| 10 | 疾风手套 | gale_gloves.png | 191 |
| 11 | 无影手套 | shadowless_gloves.png | 180 |
| 12 | 吸魂手套 | soul_drain_gloves.png | 194 |
| 13 | 命运手套 | gloves_of_fate.png | 204 |
| 14 | 混沌手套 | chaos_gloves.png | 201 |

```text
Use case: transparent game asset sprite sheet PNG. Exactly 15 clearly separated fantasy RPG inventory items, a precise rectangular array of 5 columns and 3 rows, canvas 5:3 landscape. True transparent alpha, all empty space alpha zero, including holes and enclosed gaps. Absolutely NO backgrounds, no text, no letters, labels, numbers, boxes, tiles, shadows on ground, sparkles, pedestals or secondary props. Complete items centered in equal square cells, 70% size with wide transparent gaps, no overlap, never touching edges. Beautiful consistent hand-painted fantasy strategy game inventory illustrations: bold dark umber outlines, crisp chunky readable shapes, clean color blocks, soft bevels and controlled painted highlights top left, lively rich colors, readable at 96px. Not photoreal. Make each design have a DISTINCT silhouette, angle, palette, proportions and finish. Alternate orientation right and left. Humble functional to mythic crafted. IMPORTANT EVERY icon is a full MATCHING PAIR of empty fantasy handwear, a LEFT and RIGHT glove in each cell. Pose each matching pair overlapped diagonally side-by-side in a compact fan with cuffs touching. Anatomically correct thumbs and fingers, dynamic three quarter perspective, no flesh. Each of the 15 icons contains TWO pieces touching as one connected group, equal color and design within pair. No singletons. Each row is FIVE PAIRS, compact and clearly separated from neighboring pairs. No legs, people, bodies, text, frame, floor or background.
In strict order left to right, EXACTLY FIVE separate grouped icons each row.
Row 1: pair of small oatmeal canvas work glove; pair of brown rough hide lace back glove; pair of silver mesh finger glove with short cuff; pair of moss green fingerless hunter glove; pair of chestnut archery glove reinforced fingertips.
Row 2: pair of cream suede red tailor glove brass clasp; pair of dark purple silk shadow weave silver stitches; pair of deep blue wizard glove broad gold star cuff; pair of forest green scaled claw tip glove; pair of aqua glove white wing cuff.
Row 3: pair of narrow graphite fingerless stealth glove; pair of violet palm side glove turquoise soul orb; pair of ivory long glove with golden thread crossing palm; pair of cracked black and orange chaos leather glove; pair of blue cavalry riding glove.
```

## 护手（gauntlets）

| 格 | 名称 | 文件 | 长边（px） |
| --- | --- | --- | --- |
| 1 | 铁护手 | iron_gauntlets.png | 185 |
| 2 | 链甲护手 | chainmail_gauntlets.png | 191 |
| 3 | 重护手 | heavy_gauntlets.png | 201 |
| 4 | 尖刺护手 | spiked_gauntlets.png | 209 |
| 5 | 壁垒护手 | rampart_gauntlets.png | 214 |
| 6 | 骑士护手 | knight_gauntlets.png | 207 |
| 7 | 雷音护手 | thunder_gauntlets.png | 208 |
| 8 | 岩拳 | stone_fist.png | 210 |
| 9 | 龙爪护手 | dragonclaw_gauntlets.png | 211 |
| 10 | 碎骨者 | bonebreaker.png | 214 |
| 11 | 梦魇之握 | nightmare_grip.png | 201 |
| 12 | 山岳护手 | mountain_gauntlets.png | 208 |
| 13 | 泰坦之拳 | titan_fist.png | 212 |
| 14 | 灭世护手 | worldender_gauntlets.png | 210 |

```text
Use case: transparent game asset sprite sheet PNG. Exactly 15 clearly separated fantasy RPG inventory items, a precise rectangular array of 5 columns and 3 rows, canvas 5:3 landscape. True transparent alpha, all empty space alpha zero, including holes and enclosed gaps. Absolutely NO backgrounds, no text, no letters, labels, numbers, boxes, tiles, shadows on ground, sparkles, pedestals or secondary props. Complete items centered in equal square cells, 70% size with wide transparent gaps, no overlap, never touching edges. Beautiful consistent hand-painted fantasy strategy game inventory illustrations: bold dark umber outlines, crisp chunky readable shapes, clean color blocks, soft bevels and controlled painted highlights top left, lively rich colors, readable at 96px. Not photoreal. Make each design have a DISTINCT silhouette, angle, palette, proportions and finish. Alternate orientation right and left. Humble functional to mythic crafted. IMPORTANT EVERY icon is a full MATCHING PAIR of empty fantasy handwear, a LEFT and RIGHT glove in each cell. Pose each matching pair overlapped diagonally side-by-side in a compact fan with cuffs touching. Anatomically correct thumbs and fingers, dynamic three quarter perspective, no flesh. Each of the 15 icons contains TWO pieces touching as one connected group, equal color and design within pair. No singletons. Each row is FIVE PAIRS, compact and clearly separated from neighboring pairs. No legs, people, bodies, text, frame, floor or background.
In strict order left to right, EXACTLY FIVE separate grouped icons each row.
Row 1: pair of plain beaten iron plated wrist glove; pair of grey chain mail mitten brown gauntlet cuff; pair of heavy square riveted black steel clenched fist; pair of leather steel armored fist with bronze knuckle spikes; pair of wide shield attached to heavy olive gauntlet.
Row 2: pair of bright fluted blue steel articulated knight glove; pair of thunder copper fist lightning blue rings; pair of primitive massive rocky knuckle fist dark stone; pair of red dragon claw armored gauntlet; pair of ivory bone knuckle crushing iron fist.
Row 3: pair of wicked crooked purple talon glove; pair of massive mountain gauntlet bronze and jade cuff; pair of gigantic golden mechanical titan fist; pair of black volcanic knuckles spikes burning red cracks; pair of white falcon knight bracer fist.
```

## 战兽护甲（beast_armor）

| 格 | 名称 | 文件 | 长边（px） |
| --- | --- | --- | --- |
| 1 | 兽皮甲 | beast_hide_armor.png | 177 |
| 2 | 骨甲 | bone_armor.png | 194 |
| 3 | 硬革兽甲 | hard_leather_beast_armor.png | 186 |
| 4 | 鳞甲 | scale_armor.png | 199 |
| 5 | 合金兽甲 | alloy_beast_armor.png | 208 |
| 6 | 刺甲 | spike_armor.png | 218 |
| 7 | 魔鳞甲 | magic_scale_armor.png | 203 |
| 8 | 霜狼甲 | frostwolf_armor.png | 215 |
| 9 | 龙兽甲 | drake_armor.png | 228 |
| 10 | 梦魇鞍甲 | nightmare_saddle.png | 205 |
| 11 | 利维坦甲 | leviathan_armor.png | 222 |
| 12 | 芬里尔甲 | fenrir_armor.png | 229 |
| 13 | 巨龙甲 | dragon_armor.png | 213 |
| 14 | 贝希摩斯甲 | behemoth_armor.png | 235 |

```text
Use case: transparent game asset sprite sheet PNG. Exactly 15 separate fantasy RPG inventory items, a precise rectangular array of 5 columns and 3 rows, canvas 5:3 landscape. True transparent alpha, all empty space alpha zero, including holes and enclosed gaps. Absolutely NO backgrounds, no text, no letters, labels, numbers, boxes, tiles, shadows on ground, sparkles, pedestals or secondary props. Complete items centered in equal square cells, 74% size with wide transparent gaps, no overlap, never touching edges. Beautiful consistent hand-painted fantasy strategy game inventory illustrations: bold dark umber outlines, crisp chunky readable shapes, clean color blocks, soft bevels and controlled painted highlights top left, lively rich colors, readable at 96px. Not photoreal. Make each design have a DISTINCT silhouette, angle, palette, proportions and finish. Alternate orientation right and left. Humble functional to mythic crafted. War mounts armor sets. A connected wearable horse BARDING chest piece for a large quadruped, displayed EMPTY. Clearly visible broad convex armored chest plate, overlapping articulated side plates protecting flanks, wide open arched neck and leather buckled straps or hanging armored skirt along the back. Profile or dynamic 3/4 side with depth, alternating directions, not symmetrical. NO headpieces or masks. NO saddles alone. NO animal, NO human. Each is a substantial shell of armor for a beast.
In strict order left to right, EXACTLY FIVE separate icons each row.
Row 1: tan stitched hide chest guard with fur edging; layered ivory rib plates dark leather straps; chestnut leather flank armor brass studs; overlapping olive green scalloped plates; polished blue steel broad horse plate armor with rivets.
Row 2: blackened steel plated breast guard with bronze spikes; shimmering amethyst scale coat; ice blue silver armor with white wolf pelt trim; red draconic articulated dragon scale plating; black nightmare saddle ATTACHED to layered armor with purple armored barding covering flanks.
Row 3: turquoise leviathan shell armor sea fin pauldrons; steel silver Fenrir spiked armor blue fur heavy chain; golden crimson sweeping wing plate barding; massive squared basalt plate barding with tusk spikes gold studs; copper layered chest piece.
```

## 盾牌（shield）

| 格 | 名称 | 文件 | 长边（px） |
| --- | --- | --- | --- |
| 1 | 木盾 | wooden_shield.png | 177 |
| 2 | 柳条盾 | wicker_shield.png | 183 |
| 3 | 圆盾 | round_shield.png | 162 |
| 4 | 铁盾 | iron_shield.png | 195 |
| 5 | 骑士盾 | knight_shield.png | 208 |
| 6 | 塔盾 | tower_shield.png | 213 |
| 7 | 龙鳞盾 | dragonscale_shield.png | 212 |
| 8 | 黑铁盾 | black_iron_shield.png | 210 |
| 9 | 秘银盾 | mithril_shield.png | 198 |
| 10 | 壁垒盾 | rampart_shield.png | 218 |
| 11 | 血誓盾 | blood_oath_shield.png | 222 |
| 12 | 梦魇盾 | nightmare_shield.png | 209 |
| 13 | 皇帝盾 | emperor_shield.png | 219 |
| 14 | 不死者之盾 | undying_shield.png | 224 |

```text
Use case: transparent game asset sprite sheet PNG. Exactly 15 separate fantasy RPG inventory items, a precise rectangular array of 5 columns and 3 rows, canvas 5:3 landscape. True transparent alpha, all empty space alpha zero, including holes and enclosed gaps. Absolutely NO backgrounds, no text, no letters, labels, numbers, boxes, tiles, shadows on ground, sparkles, pedestals or secondary props. Complete items centered in equal square cells, 74% size with wide transparent gaps, no overlap, never touching edges. Beautiful consistent hand-painted fantasy strategy game inventory illustrations: bold dark umber outlines, crisp chunky readable shapes, clean color blocks, soft bevels and controlled painted highlights top left, lively rich colors, readable at 96px. Not photoreal. Make each design have a DISTINCT silhouette, angle, palette, proportions and finish. Alternate orientation right and left. Humble functional to mythic crafted. Three-dimensional shield icons, like an equipment turntable in an RPG. Show them obliquely in strong 3/4 PERSPECTIVE, rotate in DEPTH around their vertical axis by 45-60 degrees, NOT flat or perpendicular to camera. Broad raised near edge, foreshortened shield face, show thick sidewall and visible grip peeking out behind. Tilt and lean in varying directions. Circles look like narrow ovals due to perspective. Avoid flat head-on emblems. Only the regal imperial eagle may face straight ahead.
In strict order left to right, EXACTLY FIVE separate icons each row.
Row 1: simple round wooden oak planks boss facing right, in profile; oval wicker hide shield facing left, thick right edge visible; small blue red Viking round steel buckler facing right, in profile; square dark wrought iron boss shield facing left, thick right edge visible; white and azure kite shield gold lion facing right, in profile.
Row 2: long red Roman rectangular tower shield facing left, thick right edge visible; dragon scale red pointed teardrop facing right, in profile; black iron hexagonal spike shield facing left, thick right edge visible; sleek silver elven mithril leaf shield facing right, in profile; enormous stone door shield battlements facing left, thick right edge visible.
Row 3: crimson angular gold oath cross shield facing right, in profile; purple nightmare buckler black horn rim facing left, thick right edge visible; gold imperial eagle spread wing shield ceremonial frontal; dark bone undying coffin shield teal skull facing left, thick right edge visible; simple round oak blue rim. facing right, in profile.
```

## 战斧（battleaxe）

| 格 | 名称 | 文件 | 长边（px） |
| --- | --- | --- | --- |
| 1 | 伐木斧 | battleaxe_woodcutter.png | 185 |
| 2 | 单手斧 | battleaxe_hatchet.png | 160 |
| 3 | 战斧 | battleaxe_war.png | 199 |
| 4 | 断浪斧 | battleaxe_wavebreaker.png | 209 |
| 5 | 裂岩斧 | battleaxe_rocksplitter.png | 192 |
| 6 | 劈山斧 | battleaxe_mountain.png | 214 |
| 7 | 嗜血斧 | battleaxe_bloodthirst.png | 209 |
| 8 | 狂怒之斧 | battleaxe_fury.png | 228 |
| 9 | 碎颅者 | battleaxe_skullcrusher.png | 208 |
| 10 | 北境之斧 | battleaxe_northern.png | 222 |
| 11 | 血牙 | battleaxe_bloodfang.png | 210 |
| 12 | 灾厄之斧 | battleaxe_calamity.png | 223 |
| 13 | 吞天者 | battleaxe_skyswallow.png | 211 |
| 14 | 裂世者 | battleaxe_worldrend.png | 215 |

```text
Use case: transparent game asset sprite sheet PNG. Exactly 15 separate fantasy RPG inventory items, a precise rectangular array of 5 columns and 3 rows, canvas 5:3 landscape. True transparent alpha, all empty space alpha zero, including holes and enclosed gaps. Absolutely NO backgrounds, no text, no letters, labels, numbers, boxes, tiles, shadows on ground, sparkles, pedestals or secondary props. Complete items centered in equal square cells, 74% size with wide transparent gaps, no overlap, never touching edges. Beautiful consistent hand-painted fantasy strategy game inventory illustrations: bold dark umber outlines, crisp chunky readable shapes, clean color blocks, soft bevels and controlled painted highlights top left, lively rich colors, readable at 96px. Not photoreal. Make each design have a DISTINCT silhouette, angle, palette, proportions and finish. Alternate orientation right and left. Humble functional to mythic crafted. Battle axes. Each must have one anatomically sound haft ending in one dramatic axe head with obvious broad crescent cutting edge. Show complete handles. Alternate tilts left/right, one handed to great axes. Diverse fantasy cultures and silhouettes.
In strict order left to right, EXACTLY FIVE separate icons each row.
Row 1: rustic woodcutter single axe long curved oak haft; short bronze hatchet wrapped grip; Danish broad battle axe silver crescent; blue wave shaped maritime hooked axe; matt stone splitting wedge massive slab blade.
Row 2: large bronze mountain axe double beard; black bloodthirst axe crimson cutting edge; fiery orange two bladed berserker axe; steel skull crusher axe spike poll; frosty blue single northern bearded axe white fur.
Row 3: twin red hooked blood fang blades; toxic violet jagged calamity poleaxe; huge black crescent under gold sun disk; double world cleaver split cracking magma wings; silver moon dwarven axe.
```

## 战锤（warhammer）

| 格 | 名称 | 文件 | 长边（px） |
| --- | --- | --- | --- |
| 1 | 石槌 | warhammer_stone.png | 167 |
| 2 | 钉头锤 | warhammer_mace.png | 184 |
| 3 | 铁锤 | warhammer_iron.png | 184 |
| 4 | 破城锤 | warhammer_gatebreaker.png | 213 |
| 5 | 山崩 | warhammer_landslide.png | 221 |
| 6 | 裂地 | warhammer_earthsplitter.png | 213 |
| 7 | 雷音 | warhammer_thunder.png | 209 |
| 8 | 碎星 | warhammer_starbreaker.png | 219 |
| 9 | 撼岳 | warhammer_mountainshaker.png | 224 |
| 10 | 重压 | warhammer_heavypressure.png | 211 |
| 11 | 泰坦之握 | warhammer_titan.png | 205 |
| 12 | 碎心之锤 | warhammer_heartshatter.png | 205 |
| 13 | 灭顶之锤 | warhammer_doomfall.png | 201 |
| 14 | 星陨 | warhammer_starfall.png | 238 |

```text
Use case: transparent game asset sprite sheet PNG. Exactly 15 separate fantasy RPG inventory items, a precise rectangular array of 5 columns and 3 rows, canvas 5:3 landscape. True transparent alpha, all empty space alpha zero, including holes and enclosed gaps. Absolutely NO backgrounds, no text, no letters, labels, numbers, boxes, tiles, shadows on ground, sparkles, pedestals or secondary props. Complete items centered in equal square cells, 74% size with wide transparent gaps, no overlap, never touching edges. Beautiful consistent hand-painted fantasy strategy game inventory illustrations: bold dark umber outlines, crisp chunky readable shapes, clean color blocks, soft bevels and controlled painted highlights top left, lively rich colors, readable at 96px. Not photoreal. Make each design have a DISTINCT silhouette, angle, palette, proportions and finish. Alternate orientation right and left. Humble functional to mythic crafted. Medieval impact weapons with huge heavy blunt heads; precisely one long straight shaft secured through the HEAD. No axes, no edged blades. Weighty geometric shapes and convincing handles. Alternate diagonal directions, heads near top left and top right.
In strict order left to right, EXACTLY FIVE separate icons each row.
Row 1: river stone mallet bound to oak handle; iron flanged mace with blunt studs; flat rectangular iron smith hammer; copper banded steel ram long pole; large granite landslide hammer brass corners.
Row 2: earth splitting volcanic sledge; silver lightning forked thunder hammer cyan bolts; amethyst starbreaker flanged meteor mace; mountain boulder mallet prayer ribbons; dark cast iron compression cylinder on long piston rod.
Row 3: titan gold giant fist shaped hammer; ruby heart cracked hammerhead with dark pointed back; obsidian spiked dread maul; celestial deep blue and ivory gilded meteor hammer; copper octagonal club.
```

## 长矛（spear）

| 格 | 名称 | 文件 | 长边（px） |
| --- | --- | --- | --- |
| 1 | 木矛 | spear_wood.png | 211 |
| 2 | 鱼叉 | spear_harpoon.png | 212 |
| 3 | 猎矛 | spear_hunter.png | 226 |
| 4 | 短枪 | spear_short.png | 189 |
| 5 | 骑枪 | spear_cavalry.png | 234 |
| 6 | 龙牙枪 | spear_dragontooth.png | 193 |
| 7 | 裂空 | spear_skyripper.png | 191 |
| 8 | 镇魂 | spear_soulseal.png | 191 |
| 9 | 屠龙长枪 | spear_dragonslayer.png | 193 |
| 10 | 狮鹫枪 | spear_griffin.png | 195 |
| 11 | 寒霜长枪 | spear_frost.png | 235 |
| 12 | 不毁之枪 | spear_unbreakable.png | 198 |
| 13 | 冈尼尔 | spear_gungnir.png | 239 |
| 14 | 永恒之枪 | spear_eternal.png | 198 |

```text
Use case: transparent game asset sprite sheet PNG. Exactly 15 separate fantasy RPG inventory items, a precise rectangular array of 5 columns and 3 rows, canvas 5:3 landscape. True transparent alpha, all empty space alpha zero, including holes and enclosed gaps. Absolutely NO backgrounds, no text, no letters, labels, numbers, boxes, tiles, shadows on ground, sparkles, pedestals or secondary props. Complete items centered in equal square cells, 74% size with wide transparent gaps, no overlap, never touching edges. Beautiful consistent hand-painted fantasy strategy game inventory illustrations: bold dark umber outlines, crisp chunky readable shapes, clean color blocks, soft bevels and controlled painted highlights top left, lively rich colors, readable at 96px. Not photoreal. Make each design have a DISTINCT silhouette, angle, palette, proportions and finish. Alternate orientation right and left. Humble functional to mythic crafted. ONLY polearms with straight extra-long slim shafts. Entire spear including pommel and tip, diagonally fills the cell, occasionally inverted. Strong clean continuous straight axis, spearhead attached in line with pole. Emphasize distinct tips, not too thick, never swords.
In strict order left to right, EXACTLY FIVE separate icons each row.
Row 1: sharpened whittled wooden spear with leather; three barbed rusty steel fishing trident; winged boar hunting spear fur grip; short pike broad leaf steel point red tassel; long tapered conical tournament lance brass guard.
Row 2: ivory dragon tooth spear black wood; sky blue openwork two prong spear; jade funeral spear red prayer knot; huge crimson serrated dragonslayer lance; white gold gryphon wing partisan.
Row 3: blue crystal icicle spear; dark steel unbreakable spear with round bronze collar; royal gold ancient long runic spear cobalt inlay; iridescent silver double helix eternity pike; crimson spear with flag pennant.
```

## 弩（crossbow）

| 格 | 名称 | 文件 | 长边（px） |
| --- | --- | --- | --- |
| 1 | 手弩 | crossbow_hand.png | 165 |
| 2 | 猎弩 | crossbow_hunter.png | 189 |
| 3 | 连弩 | crossbow_repeating.png | 204 |
| 4 | 重弩 | crossbow_heavy.png | 217 |
| 5 | 破甲弩 | crossbow_armorpiercer.png | 203 |
| 6 | 劲弩 | crossbow_power.png | 220 |
| 7 | 追魂 | crossbow_soulchaser.png | 209 |
| 8 | 暴雨 | crossbow_rainstorm.png | 205 |
| 9 | 连城 | crossbow_citylink.png | 229 |
| 10 | 裂石 | crossbow_stonesplitter.png | 223 |
| 11 | 锁魂 | crossbow_soullock.png | 212 |
| 12 | 鹰眼 | crossbow_eagleeye.png | 216 |
| 13 | 屠龙弩 | crossbow_dragonslayer.png | 238 |
| 14 | 暗影弩 | crossbow_shadow.png | 213 |

```text
Use case: transparent game asset sprite sheet PNG. Exactly 15 separate fantasy RPG inventory items, a precise rectangular array of 5 columns and 3 rows, canvas 5:3 landscape. True transparent alpha, all empty space alpha zero, including holes and enclosed gaps. Absolutely NO backgrounds, no text, no letters, labels, numbers, boxes, tiles, shadows on ground, sparkles, pedestals or secondary props. Complete items centered in equal square cells, 74% size with wide transparent gaps, no overlap, never touching edges. Beautiful consistent hand-painted fantasy strategy game inventory illustrations: bold dark umber outlines, crisp chunky readable shapes, clean color blocks, soft bevels and controlled painted highlights top left, lively rich colors, readable at 96px. Not photoreal. Make each design have a DISTINCT silhouette, angle, palette, proportions and finish. Alternate orientation right and left. Humble functional to mythic crafted. Fantasy RPG loot icons depicting enchanted CROSSBOWS only. Whimsical illustrative painterly fantasy shapes like medieval board game pieces. A distinct T silhouette for each item seen from above at a slight diagonal, readable curved wings to either side. Fine dark string. Open gaps are completely transparent. No white fill. Only the isolated magical object. No arrows, figures or hands. Variation in orientation and style.
In strict order left to right, EXACTLY FIVE separate icons each row.
Row 1: pocket maple hand crossbow; forest hunting crossbow ivy; red lacquer repeating crossbow; stout dark iron crossbow; gold thorn crossbow.
Row 2: brass and bone crossbow; spectral blue elven crossbow; jade tempest crossbow; tiny ornate castle ballista; stone and copper dwarven crossbow.
Row 3: violet spirit crystal crossbow; golden eagle wing crossbow; red dragon bone crossbow; dark indigo crescent moon crossbow; silver branch crossbow.
```

## 火枪（musket）

| 格 | 名称 | 文件 | 长边（px） |
| --- | --- | --- | --- |
| 1 | 燧石短铳 | musket_flint.png | 161 |
| 2 | 鸟铳 | musket_bird.png | 202 |
| 3 | 长火铳 | musket_long.png | 225 |
| 4 | 双管枪 | musket_double.png | 204 |
| 5 | 猎魔枪 | musket_demonhunter.png | 218 |
| 6 | 连珠枪 | musket_repeating.png | 193 |
| 7 | 爆裂 | musket_burst.png | 214 |
| 8 | 雷霆 | musket_thunder.png | 226 |
| 9 | 龙息 | musket_dragonbreath.png | 219 |
| 10 | 湮灭 | musket_annihilation.png | 230 |
| 11 | 银弹 | musket_silverbullet.png | 176 |
| 12 | 死亡低语 | musket_deathwhisper.png | 237 |
| 13 | 终焉 | musket_endtimes.png | 225 |
| 14 | 审判 | musket_judgment.png | 223 |

```text
Use case: transparent game asset sprite sheet PNG. Exactly 15 separate fantasy RPG inventory items, a precise rectangular array of 5 columns and 3 rows, canvas 5:3 landscape. True transparent alpha, all empty space alpha zero, including holes and enclosed gaps. Absolutely NO backgrounds, no text, no letters, labels, numbers, boxes, tiles, shadows on ground, sparkles, pedestals or secondary props. Complete items centered in equal square cells, 74% size with wide transparent gaps, no overlap, never touching edges. Beautiful consistent hand-painted fantasy strategy game inventory illustrations: bold dark umber outlines, crisp chunky readable shapes, clean color blocks, soft bevels and controlled painted highlights top left, lively rich colors, readable at 96px. Not photoreal. Make each design have a DISTINCT silhouette, angle, palette, proportions and finish. Alternate orientation right and left. Humble functional to mythic crafted. Original high-fantasy RPG class icons for a magical musketeer. Stylized toy-like enchanted spellcasters with curved handles and mythic flared trumpet ends. Purely imaginary wizards' props, diagonal, decorative enchanted objects, nothing realistic, no mechanical details. Playfully alternate left facing and right facing.
In strict order left to right, EXACTLY FIVE separate icons each row.
Row 1: stubby little pirate magic blunderbuss acorn grip; slender wood songbird musket feather motif; long red and gold oriental fire lance; twin brass trumpet magic blaster; white witch hunter cross-shaped relic musket.
Row 2: short pearl-studded many mouth spellcaster; red volcano horn blunderbuss; electric blue thunder crystal musket; gold dragon breath dragon face blaster; violet portal-ring void musket.
Row 3: mini silver moon pistol; black raven feather elongated whisper musket; huge red eclipse dark crystal musket; holy angel wing ivory gold trumpet musket; jade elf enchanted musket.
```

## 大炮（cannon）

| 格 | 名称 | 文件 | 长边（px） |
| --- | --- | --- | --- |
| 1 | 石臼炮 | cannon_mortar.png | 173 |
| 2 | 回旋炮 | cannon_swivel.png | 182 |
| 3 | 铁炮 | cannon_iron.png | 194 |
| 4 | 长管炮 | cannon_long.png | 224 |
| 5 | 攻城炮 | cannon_siege.png | 229 |
| 6 | 榴弹炮 | cannon_howitzer.png | 204 |
| 7 | 雷霆 | cannon_thunder.png | 221 |
| 8 | 山崩 | cannon_landslide.png | 231 |
| 9 | 龙吼 | cannon_dragonroar.png | 217 |
| 10 | 裂地 | cannon_earthsplitter.png | 227 |
| 11 | 落日 | cannon_sunset.png | 229 |
| 12 | 天罚 | cannon_divinepunishment.png | 231 |
| 13 | 末日钟 | cannon_doomsbell.png | 207 |

```text
Use case: transparent game asset sprite sheet PNG. Exactly 15 separate fantasy RPG inventory items, a precise rectangular array of 5 columns and 3 rows, canvas 5:3 landscape. True transparent alpha, all empty space alpha zero, including holes and enclosed gaps. Absolutely NO backgrounds, no text, no letters, labels, numbers, boxes, tiles, shadows on ground, sparkles, pedestals or secondary props. Complete items centered in equal square cells, 74% size with wide transparent gaps, no overlap, never touching edges. Beautiful consistent hand-painted fantasy strategy game inventory illustrations: bold dark umber outlines, crisp chunky readable shapes, clean color blocks, soft bevels and controlled painted highlights top left, lively rich colors, readable at 96px. Not photoreal. Make each design have a DISTINCT silhouette, angle, palette, proportions and finish. Alternate orientation right and left. Humble functional to mythic crafted. Fifteen wildly DIFFERENT fantasy artillery cannons. Emphasize breech, massive bore and distinct support structures. Every piece is an independent artillery gun with an open dark muzzle. Serious weighty engineering. NO WHEELS anywhere, no tires, NO little carts, NO wheeled carriages, no backgrounds. Vary monumental proportions, barrel lengths, bore diameters, materials and facing direction a great deal.
In strict order left to right, EXACTLY FIVE separate icons each row.
Row 1: short broad stone bombard mortar pointing up in iron cradle; naval bronze swivel cannon on forked pivot; heavy black iron ribbed bombard on oak skids; very long narrow brass culverin propped bipod facing left; huge chain banded siege howitzer on chunky stone wedge.
Row 2: short squat angled red brass howitzer with side recoil pistons; cobalt electric rail cannon two blue tuning fins; rock avalanche cannon carved of basalt blocks; red dragon head cannon roaring hollow muzzle; earth splitting multi-barrel drill bombard industrial yellow struts.
Row 3: sunset orange solar brass gun with large radial sun flanges; long white temple cannon with gold feathered fins; ancient green bronze bell-shaped vertical doom mortar; cathedral organ pipe cannon cluster purple and brass; dark gunmetal whale-shaped coastal cannon.
Edit this 5 columns by 3 rows sheet of 15 RPG icons. Reproduce all 15 items in their original order with the same individual shapes and colors, preserve warm hand painted contours. Create actual clean transparent background: completely remove ALL haze, colored noise, speckles, shadows and any translucent pixels between the icons, outside the objects and in all holes, alpha zero. Crisp isolated sprites with perfectly cut transparent silhouettes. Slightly increased breathing room: scale each item down to 80% within each square cell, keep large transparent margins on all sides. No text, no boxes, no cast shadows, no glow. Preserve original 5:3 landscape aspect ratio.
```

## 法杖（staff）

| 格 | 名称 | 文件 | 长边（px） |
| --- | --- | --- | --- |
| 1 | 学徒杖 | staff_apprentice.png | 165 |
| 2 | 木杖 | staff_wood.png | 182 |
| 3 | 橡木法杖 | staff_oak.png | 211 |
| 4 | 元素杖 | staff_elemental.png | 191 |
| 5 | 水晶杖 | staff_crystal.png | 204 |
| 6 | 贤者杖 | staff_sage.png | 198 |
| 7 | 月辉 | staff_moonlight.png | 205 |
| 8 | 星语 | staff_starspeech.png | 215 |
| 9 | 巫毒 | staff_voodoo.png | 197 |
| 10 | 混沌 | staff_chaos.png | 220 |
| 11 | 万象 | staff_myriad.png | 225 |
| 12 | 幽寂 | staff_silence.png | 204 |
| 13 | 大法师之杖 | staff_archmage.png | 236 |
| 14 | 世界之杖 | staff_world.png | 237 |

```text
Use case: transparent game asset sprite sheet PNG. Exactly 15 separate fantasy RPG inventory items, a precise rectangular array of 5 columns and 3 rows, canvas 5:3 landscape. True transparent alpha, all empty space alpha zero, including holes and enclosed gaps. Absolutely NO backgrounds, no text, no letters, labels, numbers, boxes, tiles, shadows on ground, sparkles, pedestals or secondary props. Complete items centered in equal square cells, 74% size with wide transparent gaps, no overlap, never touching edges. Beautiful consistent hand-painted fantasy strategy game inventory illustrations: bold dark umber outlines, crisp chunky readable shapes, clean color blocks, soft bevels and controlled painted highlights top left, lively rich colors, readable at 96px. Not photoreal. Make each design have a DISTINCT silhouette, angle, palette, proportions and finish. Alternate orientation right and left. Humble functional to mythic crafted. ONLY ornate magic walking staffs and scepters. Each has a complete long shaft ending with one magical focus. Readable cutout. Vary from crooked natural wands to perfectly straight delicate filigree scepters. Some diagonal leaning to left, others right, a few upright. Non luminous exteriors.
In strict order left to right, EXACTLY FIVE separate icons each row.
Row 1: short maple apprentice rod with tiny ruby; knotted shepherd wooden cane; gnarled oak staff sprouting green leaves; twisted twin fire and ice branches holding a marble; straight silver violet crystal wand.
Row 2: wise ivory crook bronze rings and bead tassel; midnight blue staff with silver crescent; slim navy wand with brass star astrolabe; tribal bone totem feathers red bindings; chaos black thorn staff holding ember orb.
Row 3: multicolor prismatic kaleidoscope spear shaped staff; pale wood ghost bell with teal cords; architectural gold archmage scepter emerald; tree of life with globe and golden root branches; bronze sun spoked scepter.
Edit this 5 columns by 3 rows sheet of 15 RPG icons. Reproduce all 15 items in their original order with the same individual shapes and colors, preserve warm hand painted contours. Create actual clean transparent background: completely remove ALL haze, colored noise, speckles, shadows and any translucent pixels between the icons, outside the objects and in all holes, alpha zero. Crisp isolated sprites with perfectly cut transparent silhouettes. Slightly increased breathing room: scale each item down to 80% within each square cell, keep large transparent margins on all sides. No text, no boxes, no cast shadows, no glow. Preserve original 5:3 landscape aspect ratio.
```

## 战兽爪牙（beast）

| 格 | 名称 | 文件 | 长边（px） |
| --- | --- | --- | --- |
| 1 | 野猪獠牙 | beast_boar.png | 168 |
| 2 | 狼牙 | beast_wolf.png | 175 |
| 3 | 熊爪 | beast_bear.png | 193 |
| 4 | 鹰喙 | beast_eagle.png | 175 |
| 5 | 狮鬃 | beast_lion.png | 195 |
| 6 | 蟒牙 | beast_python.png | 178 |
| 7 | 霜狼獠牙 | beast_frostwolf.png | 202 |
| 8 | 岩鳄之颚 | beast_crocodile.png | 203 |
| 9 | 翼龙爪 | beast_wyvern.png | 203 |
| 10 | 梦魇獠牙 | beast_nightmare.png | 200 |
| 11 | 利维坦之齿 | beast_leviathan.png | 218 |
| 12 | 芬里尔爪 | beast_fenrir.png | 217 |
| 13 | 巨龙獠牙 | beast_dragon.png | 221 |
| 14 | 贝希摩斯之颚 | beast_behemoth.png | 227 |

```text
Use case: transparent game asset sprite sheet PNG. Exactly 15 separate fantasy RPG inventory items, a precise rectangular array of 5 columns and 3 rows, canvas 5:3 landscape. True transparent alpha, all empty space alpha zero, including holes and enclosed gaps. Absolutely NO backgrounds, no text, no letters, labels, numbers, boxes, tiles, shadows on ground, sparkles, pedestals or secondary props. Complete items centered in equal square cells, 74% size with wide transparent gaps, no overlap, never touching edges. Beautiful consistent hand-painted fantasy strategy game inventory illustrations: bold dark umber outlines, crisp chunky readable shapes, clean color blocks, soft bevels and controlled painted highlights top left, lively rich colors, readable at 96px. Not photoreal. Make each design have a DISTINCT silhouette, angle, palette, proportions and finish. Alternate orientation right and left. Humble functional to mythic crafted. War beast equipment. Creative attachable war animal gear. These are small individually wearable protective armor parts for a monster, each designed to fit a different part of their body, angled 3/4 side perspective. ONLY show the forged accessory. DISTINCT and varied silhouettes. NO animal itself, no faces, not all claws!
In strict order left to right, EXACTLY FIVE separate icons each row.
Row 1: curved boar tusk capped in engraved copper horn sleeve with leather strap; silver wolf fang jaw bridle dark leather nose band with two small teeth; broad bearskin paw gauntlet with three blunt claws; curved gold metal eagle beak guard sideways with leather buckle; lion mane tawny fur collar with bronze sunplate.
Row 2: emerald scaled serpent fang with curved gold cap; blue ice wolf muzzle made of frosted iron with short ivory fangs; stone crocodile jaw clamp with blunt studded lower plate; rose bone wyvern triple talon with a wing fin; coiled black nightmare ram horn covered in purple armor bands.
Row 3: curving giant ivory sea tusk adorned with turquoise scales coral and shell; Fenrir dark steel wolf paw gauntlet with blue fur and broken chains; red scaled armored dragon horn sheath with gold rings; massive blunt bronze behemoth lower jaw guard with two side tusk cups; leather cuff with two claws.
```

## 强化石（enhancement_stone）

| 格 | 名称 | 文件 | 长边（px） |
| --- | --- | --- | --- |
| 1 | 粗砾石 | crude_gravel_stone.png | 142 |
| 3 | 坚硬石 | hard_stone.png | 157 |
| 4 | 淬火石 | quenching_stone.png | 182 |
| 5 | 精炼石 | refining_stone.png | 167 |
| 6 | 磨心石 | grindheart_stone.png | 169 |
| 7 | 元素结晶 | elemental_crystal.png | 193 |
| 8 | 魔纹石 | runestone.png | 180 |
| 9 | 星屑石 | stardust_stone.png | 177 |
| 10 | 龙血石 | dragonblood_stone.png | 196 |
| 11 | 深渊结晶 | abyss_crystal.png | 201 |
| 12 | 时空碎片 | timestream_shard.png | 188 |
| 13 | 世界碎片 | world_fragment.png | 210 |
| 14 | 混沌核心 | chaos_core.png | 216 |

```text
Use case: game asset sprite sheet PNG. Exactly 15 distinct isolated single fantasy RPG inventory items in an immaculate rectangular array of 5 columns and 3 rows, canvas 5:3 landscape. True alpha transparency, all empty space alpha zero, including enclosed gaps. No scenery, absolutely NO background colors, no logos, no text or letters or labels or numbers, no boxes, no tiles, no drop shadows, no sparkles, no pedestals, no extra pieces. Every complete item centered in its own equal square cell at 74% size, clear wide transparent gaps, fully separated, no overlap, never touching edges. Beautiful cohesive hand-painted illustrated game inventory style: strong dark umber outline, crisp chunky readable shapes, clean color blocks, soft bevels, controlled specular painted highlights top left, lively rich colors. Not photoreal. Readable at 96px. Each item has its OWN very different outer silhouette, angle, color, design, proportions and finish. Vary direction deliberately. Humble functional to mythic crafted. Each cell shows ONE solid magic SMITHING STONE or natural crystal ONLY. NO weapons, no sword, no armor, no jewelry, no piles of fragments. Distinct unmounted mineral silhouettes. Clearly readable simple outlines.
Left to right, EXACTLY FIVE items in each row.
Row 1: crude jagged pebble with ochre inclusions; gray rectangular whetstone shallow groove; dark tough iron cube with metallic facets; rough black basalt nugget hot orange seams; polished bevel edged pale silver refinement stone ingot with a single gold inlay spiral.
Row 2: oval green grinding core white mineral stripe; tri-color intergrown large crystal point; dark slate runestone with cyan carving; one midnight-blue irregular faceted gemstone with a tiny golden star constellation trapped inside; raw crimson dragonblood crystal tooth.
Row 3: tall black violet abyss geode amethyst core; floating angular turquoise time prism with gold vein; green and azure world fragment cliff crystal; dark jagged chaos stone with swirling red blue core; frosted blue silver meteorite with star freckles.
```

## 护身符（amulet）

| 格 | 名称 | 文件 | 长边（px） |
| --- | --- | --- | --- |
| 1 | 木符 | wooden_charm.png | 136 |
| 2 | 骨符 | bone_charm.png | 149 |
| 3 | 铜符 | copper_charm.png | 140 |
| 4 | 护身铜牌 | guardian_bronze_plaquette.png | 161 |
| 5 | 银符 | silver_charm.png | 157 |
| 6 | 月长石符 | moonstone_charm.png | 168 |
| 7 | 星辉符 | starlight_charm.png | 179 |
| 8 | 蛇形符 | serpent_charm.png | 177 |
| 9 | 龙鳞符 | dragonscale_charm.png | 164 |
| 10 | 梦魇符 | nightmare_charm.png | 184 |
| 11 | 命运之符 | fate_charm.png | 191 |
| 12 | 渡鸦符 | raven_charm.png | 176 |
| 13 | 无面符 | faceless_charm.png | 169 |
| 14 | 世界之符 | world_charm.png | 198 |

```text
Use case: transparent game asset sprite sheet PNG. Exactly 15 clearly separated fantasy RPG inventory items, a precise rectangular array of 5 columns and 3 rows, canvas 5:3 landscape. True transparent alpha, all empty space alpha zero, including holes and enclosed gaps. Absolutely NO backgrounds, no text, no letters, labels, numbers, boxes, tiles, shadows on ground, sparkles, pedestals or secondary props. Complete items centered in equal square cells, 70% size with wide transparent gaps, no overlap, never touching edges. Beautiful consistent hand-painted fantasy strategy game inventory illustrations: bold dark umber outlines, crisp chunky readable shapes, clean color blocks, soft bevels and controlled painted highlights top left, lively rich colors, readable at 96px. Not photoreal. Make each design have a DISTINCT silhouette, angle, palette, proportions and finish. Alternate orientation right and left. Humble functional to mythic crafted. Solid sculptural hanging pendants with a little ring at top, gently tipped and foreshortened. NO flat facing medallions. Strongly ANGLED 3/4 views like inventory art on a turntable. Each object is rotated 45-60 degrees in DEPTH around its vertical axis, revealing its side or back. Alternate between looking up, down and from side. Dramatically foreshortened, exaggerated depth. Avoid mirror symmetry, avoid straight-on front poses.
In strict order left to right, EXACTLY FIVE separate grouped icons each row.
Row 1: simple whittled wood lozenge charm with leather knot seen obliquely from above; bleached bone tooth charm tied string side profile facing right; square copper handmade tablet turned far left; round green patina bronze shield medallion three-quarter view to right; sleek silver feather pendant viewed from the left.
Row 2: blue crescent moonstone pendant seen obliquely from above; gold eight pointed star sapphire side profile facing right; emerald serpent charm coiled with fangs turned far left; large red dragon scale gold loop three-quarter view to right; black violet spiny demon eye amulet viewed from the left.
Row 3: astrolabe gold fate wheel charm seen obliquely from above; polished raven shaped black brooch side profile facing right; faceless porcelain white mask pendant crimson strings turned far left; golden tree around a blue planet brooch three-quarter view to right; moss carved jade rune charm viewed from the left.
```

## 技能卷轴（scroll）

| 格 | 名称 | 文件 | 长边（px） |
| --- | --- | --- | --- |
| 1 | 入门卷 | novice_scroll.png | 151 |
| 2 | 基础卷 | basic_scroll.png | 174 |
| 3 | 进阶卷 | advanced_scroll.png | 174 |
| 4 | 速成卷 | quick_study_scroll.png | 167 |
| 5 | 专家卷 | expert_scroll.png | 187 |
| 6 | 秘术卷 | arcane_scroll.png | 191 |
| 7 | 大师卷 | master_scroll.png | 195 |
| 8 | 禁咒卷 | forbidden_scroll.png | 199 |
| 9 | 宗师卷 | grandmaster_scroll.png | 204 |
| 10 | 上古卷 | ancient_scroll.png | 193 |
| 11 | 传说卷 | legend_scroll.png | 206 |
| 12 | 失落卷 | lost_scroll.png | 194 |
| 13 | 禁典残页 | forbidden_tome_page.png | 185 |
| 14 | 世界卷轴 | world_scroll.png | 226 |

```text
Use case: transparent game asset sprite sheet PNG. Exactly 15 separate fantasy RPG inventory items, a precise rectangular array of 5 columns and 3 rows, canvas 5:3 landscape. True transparent alpha, all empty space alpha zero, including holes and enclosed gaps. Absolutely NO backgrounds, no text, no letters, labels, numbers, boxes, tiles, shadows on ground, sparkles, pedestals or secondary props. Complete items centered in equal square cells, 74% size with wide transparent gaps, no overlap, never touching edges. Beautiful consistent hand-painted fantasy strategy game inventory illustrations: bold dark umber outlines, crisp chunky readable shapes, clean color blocks, soft bevels and controlled painted highlights top left, lively rich colors, readable at 96px. Not photoreal. Make each design have a DISTINCT silhouette, angle, palette, proportions and finish. Alternate orientation right and left. Humble functional to mythic crafted. Distinct fantasy magical spell scrolls, each illustration a single readable item made of parchment with rolled edges. Vary compact rolled tubes, open vertical scrolls, sweeping curled sheets and torn leaves. Only one bold illustrated magical symbol on any open page, no writing whatsoever, no unreadable small text. Different angles and closures.
In strict order left to right, EXACTLY FIVE separate icons each row.
Row 1: plain tied paper roll with twine; tan open scroll with simple green sprout; blue wrapped scroll red wax seal; short roll gold wings and speed rune; cylindrical brass ends dark red expert scroll.
Row 2: curled open indigo arcane scroll moon symbol; green and gold grand master scroll jade clasp; locked chained black scroll red evil eye seal; ivory purple silk scroll broad golden rods; tattered unfurled ochre ancient rune sheet.
Row 3: lavish red rolled scroll royal gold ends; faded unrolled map scroll green compass; single ragged scorched forbidden page violet sigil; azure glowing world tree scroll ornate gold rods; weathered vellum rolled scroll leather knot.
```

## 药剂（potion）

| 格 | 名称 | 文件 | 长边（px） |
| --- | --- | --- | --- |
| 1 | 治疗剂 | healing_tonic.png | 142 |
| 2 | 提神剂 | wakefulness_tonic.png | 151 |
| 3 | 强效治疗 | strong_healing_tonic.png | 174 |
| 4 | 熊力剂 | bear_strength_tonic.png | 175 |
| 5 | 疾风剂 | gale_tonic.png | 170 |
| 6 | 铁肤剂 | ironhide_tonic.png | 184 |
| 7 | 龙血剂 | dragonblood_tonic.png | 196 |
| 8 | 暗影剂 | shadow_tonic.png | 186 |
| 9 | 不死鸟之泪 | phoenix_tear.png | 174 |
| 10 | 梦魇露 | nightmare_dew.png | 183 |
| 11 | 不死之泉 | fountain_of_life.png | 213 |
| 12 | 星尘剂 | stardust_tonic.png | 194 |
| 13 | 世界树之露 | worldtree_dew.png | 211 |
| 14 | 混沌药剂 | chaos_elixir.png | 216 |

```text
Use case: transparent game asset sprite sheet PNG. Exactly 15 separate fantasy RPG inventory items, a precise rectangular array of 5 columns and 3 rows, canvas 5:3 landscape. True transparent alpha, all empty space alpha zero, including holes and enclosed gaps. Absolutely NO backgrounds, no text, no letters, labels, numbers, boxes, tiles, shadows on ground, sparkles, pedestals or secondary props. Complete items centered in equal square cells, 74% size with wide transparent gaps, no overlap, never touching edges. Beautiful consistent hand-painted fantasy strategy game inventory illustrations: bold dark umber outlines, crisp chunky readable shapes, clean color blocks, soft bevels and controlled painted highlights top left, lively rich colors, readable at 96px. Not photoreal. Make each design have a DISTINCT silhouette, angle, palette, proportions and finish. Alternate orientation right and left. Humble functional to mythic crafted. Only individual magic potions in distinctive handcrafted glass bottles, one single sealed flask in each cell. Make every silhouette very different: squat, tall, twisted, angular, heart, tear, onion bulb. Bold saturated liquid, simple reflection. Chunks of cork and metal stoppers. Transparent around glass. No sticker labels or writing.
In strict order left to right, EXACTLY FIVE separate icons each row.
Row 1: small round red healing potion tan cork; pale green narrow mint tonic bottle leaf; rich crimson heart shaped bottle with gold neck; large brown bear strength potion hide and teeth binding; aqua winged speed flask.
Row 2: square grey iron skin flask with steel reinforcement; dragon horn bottle red molten liquid; violet shadow potion tilted crescent shape; orange phoenix feather tear bottle; dark purple nightmare elixir thorn vine stopper.
Row 3: opal luminous pale blue water fluted holy chalice flask; hourglass star potion midnight blue flecks; green world tree dew bottle glass wrapped by copper roots; dual red blue swirling chaos potion dark cork; gold square elixir crystal vial.
```

## 科学部件（science_part）

| 格 | 名称 | 文件 | 长边（px） |
| --- | --- | --- | --- |
| 1 | 木齿轮 | wooden_gear.png | 153 |
| 2 | 简易发条 | simple_clockwork.png | 148 |
| 3 | 铜齿轮 | copper_gear.png | 165 |
| 4 | 铁连杆 | iron_connecting_rod.png | 178 |
| 5 | 精钢齿轮 | steel_gear.png | 185 |
| 6 | 蒸汽阀 | steam_valve.png | 197 |
| 7 | 魔能核心 | mana_core.png | 189 |
| 8 | 差分机 | difference_engine.png | 208 |
| 9 | 星能装置 | star_energy_device.png | 205 |
| 10 | 永动轴 | perpetual_axle.png | 199 |
| 11 | 虚空引擎 | void_engine.png | 222 |
| 12 | 时空曲轴 | timestream_crankshaft.png | 212 |
| 13 | 世界核心 | world_core.png | 224 |
| 14 | 混沌引擎 | chaos_engine.png | 228 |

```text
Use case: transparent game asset sprite sheet PNG. Exactly 15 separate fantasy RPG inventory items, a precise rectangular array of 5 columns and 3 rows, canvas 5:3 landscape. True transparent alpha, all empty space alpha zero, including holes and enclosed gaps. Absolutely NO backgrounds, no text, no letters, labels, numbers, boxes, tiles, shadows on ground, sparkles, pedestals or secondary props. Complete items centered in equal square cells, 74% size with wide transparent gaps, no overlap, never touching edges. Beautiful consistent hand-painted fantasy strategy game inventory illustrations: bold dark umber outlines, crisp chunky readable shapes, clean color blocks, soft bevels and controlled painted highlights top left, lively rich colors, readable at 96px. Not photoreal. Make each design have a DISTINCT silhouette, angle, palette, proportions and finish. Alternate orientation right and left. Humble functional to mythic crafted. Only single fantasy clockwork inventions. Distinct self-contained industrial parts, brass, wood and enamel in isometric view. Clean simple shapes with few functional moving parts and lively colored power sources. A cohesive single object per icon, no loose gears or individual pieces beside it.
In strict order left to right, EXACTLY FIVE separate icons each row.
Row 1: large carved wooden cog round hub; coiled spring of flat iron; copper cog six teeth; iron connecting rod with a ring at each end; polished steel gear with spokes.
Row 2: red hand wheel on bronze pipe valve; emerald energy cylinder brass casing; compact Victorian mechanical difference calculator crank and number wheels; blue star astrolabe gold arms; horizontal flywheel axle with copper magnet rings.
Row 3: dark purple spherical portal engine with turbine aperture; silver time crankshaft small blue gears; azure planet encased by heavy gold gyroscope; black iron red energy chaos reactor exhaust pipes; bronze bellows steam turbine.
```

## 追加图集（三列三行）

| 格 | 名称 | 文件 | 长边（px） |
| --- | --- | --- | --- |
| 1 | 铁指环 | iron_ring.png | 132 |
| 2 | 金戒 | gold_ring.png | 151 |
| 3 | 蛇戒 | serpent_ring.png | 158 |
| 4 | 星痕戒 | starscar_ring.png | 161 |
| 5 | 黑曜戒 | obsidian_ring.png | 171 |
| 6 | 吸魂戒 | soul_ring.png | 180 |
| 7 | 混沌之戒 | chaos_ring.png | 189 |
| 8 | 青燧石 | whetstone.png | 154 |
| 9 | 安魂曲 | cannon_requiem.png | 228 |

```text
Game asset: 3 by 3 square sprite atlas. Exactly NINE isolated fantasy RPG inventory icons in nine equal square cells, three per row, three rows, separated by wide gaps with genuine transparent alpha zero throughout all empty space. No printed grid, boxes, text, lettering, figures, floor, glows outside objects, drop shadows or background. Warm hand-painted fantasy strategy game art, bold dark umber outlines, rich contrasting colors, clear chunky silhouettes, top left painted highlights and crisp rounded bevels. Full unclipped object within 75% of each tile. First seven are individual finger rings presented in dramatic diagonal three-quarter perspective with fully transparent open finger holes. Vary orientation and tilt.
Row one left to right: plain hammered grey iron band with two rivets, chunky bright gold lion signet ring with embossed seal, emerald green coiled serpent ring biting its tail with amber eyes.
Row two: sapphire blue band with golden shooting star inlay, dark silver gothic ring with a giant angular black obsidian gem, blackened violet claw ring holding an ethereal turquoise trapped ghost flame gemstone.
Row three left: infernal chaos ring two swirling interlaced strands of lava red and violet metal, hollow center.
Row three CENTER: a single small rough chipped chunk of pale green flint with large sharp knapped planes, jade green chert core, creamy white chalky stone crust, in three quarter view. Just the raw rock, not jewelry.
Row three RIGHT: Requiem, a mighty fantasy CANNON. Wide single long cylindrical deep violet iron barrel with a very large open dark circular muzzle facing upward to the left in 3/4 perspective and silver bands, clearly mounted on a low wide black and gold artillery carriage, small silver angel wing relief on side. The barrel dominates. No wheels, no organ pipes.
```
