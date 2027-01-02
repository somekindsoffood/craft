# 工坊金属底板与宝石选料

使用内置 imagegen 工具绘制，参考项目中的 `Assets/Resources/UI/WorkshopToolSigns.png`。图集保留透明原图，Unity 按图案边界取样。

## 工具、宝石属性和原料槽

资源 `Assets/Resources/UI/AtelierInlays.png`

第一行是三组不带吊链的工具，第二行依次是质量、光泽、花纹。第三行是添加残片、空槽和当前选中的槽。

```text
Create one high resolution SQUARE transparent PNG UI sprite atlas, THREE columns by THREE rows, exactly 9 distinct clean isolated icons in exact evenly spaced square cells. Medieval magical blacksmith game. Faithfully follow the reference image's rich hand-painted sculpted style, warm brushed golden brass rims, outlined dark ink edges, bold readable highlights and cohesive steel texture. Completely bare transparent alpha beyond the cutout silhouettes. Each object centered at midpoint of its equal cell with a wide uniform clear margin, occupies 82% of cell, absolutely no overlap. All objects complete inside their individual cells. No grid lines, no text, no lettering, no numbers, no shadows behind objects.
ROW 1: carefully redraw the reference's three tools as standalone cutouts WITHOUT ANY CHAINS, hooks, beams or signs. FIRST a steel blacksmith hammer with brown wood handle crossing a pair of forged iron tongs. SECOND a green gemstone under a golden lens crossed over a turquoise handle jeweller's chisel. THIRD the purple and gold calligraphy quill resting in a blue glass inkwell. No hanging rods, no chains or supports of any kind.
ROW 2: Three gem stat pictograms. Quality: one spectacular icy blue perfectly cut symmetrical brilliant diamond gemstone viewed from the side showing the facets in a clear geometric cut, thin gold outline. Lustre: a perfectly smooth round highly polished golden pearl with one large dazzling white curved specular reflection and a small crisp diamond of reflected light. Pattern: one oval polished natural purple agate in a thin golden bezel with broad repeated pale lavender and dark violet swirling concentric wavy stripes, very recognizable even at 22 px. No tools or backgrounds in this row.
ROW 3: FIRST a single large chunky beautifully bevelled emerald-green PLUS sign with lustrous gold rim, equal lengths and thickness, no background or circle. SECOND one EMPTY square recessed socket for a gem card. Deep dark chocolate velvet empty inset, rounded chunky aged bronze and steel bevel, short burnished golden corner claws. Face-on small magical tabletop cutout slot. No gem or symbol in it. THIRD same type of square empty bronze socket, activated with a soft mint-green shine along the inner rim, still dark and EMPTY inside. Only these last two have any frames. Perfect square shape. Keep the same placement and sizes in row 3.
Each sprite separated with ample totally transparent gutters. Absolutely NO text or numbers and no extra floating ornaments.
```

## 金属底板和筛选按钮

资源 `Assets/Resources/UI/AtelierFasteners.png`

上排用于工艺侧栏，下排用于筛选。左侧为常态，右侧为选中态。绘制时固定两端的铆钉与倒角。

```text
Paint ONE transparent fantasy game UI skin atlas, SQUARE image, art assets ready for direct use. Close visual style and richness of the source's hand-painted fantasy blacksmith utensils, warm bronze highlights, navy-black iron. Perfectly orthographic straight-on, no perspective. Geometry: the image is divided into 4 equal square quadrants with fully transparent space between them. Within each quadrant center precisely ONE EMPTY WIDE horizontal rectangular object. All FOUR distinct objects have NO TEXT, NO decorative center marks, absolutely no lettering, no labels, no logos, no tools, nothing on top of the plates, no chains or bars.
TOP LEFT: empty rectangular riveted horizontal backplate in dark slightly blue forged iron, broad uninterrupted empty dark cool slate iron surface with slight hand-painted patina. 1.67 to 1 width to height. Sculpted dark metal bevel, clipped chamfered corners, narrow burnished bronze edges, four obvious hammered golden nail heads very close to the four corners to nail it to wood. The center 86% is blank clean metal for a future icon.
TOP RIGHT: identical outline, same dimensions and placement and nail heads as top left, SELECTED state of the backplate. Antique gold bronze rim catches the light, lighter muted teal-blue steel center with a very subtle honey glow behind the center.
BOTTOM LEFT: a distinct small blank toggle button for a game filter, about 2.2 to 1 horizontal oblong rectangle with softly rounded clipped corners, beveled gold lip around a smooth pale light cream bone enamel face. The middle 90% of this button MUST be empty and very light so a dark number can be placed upon it. Not a banner, no ribbon ends, no nail heads.
BOTTOM RIGHT: activated state of the same filter button with IDENTICAL outline and dimensions, sunny bright gold beveled rim and deep jewel emerald green polished enamel inset, blank and very dark green inner face, suitable for a white number to be drawn over it.
Use 88% width of each quadrant for the plate or button, enough empty space. Only 4 objects. Completely transparent surrounding each side, no background, no drop shadow or checkerboard or grid. No gradient texturing in empty space.
```
