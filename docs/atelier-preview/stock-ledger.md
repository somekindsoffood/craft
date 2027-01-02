# 背包与交易区 · 浅色羊皮纸方案

背包、交易区和交付窗口共用浅色底图。筛选栏和底部操作栏用木条区分，交易双方的物品栏之间另加一根窄木梁。物品放在方形槽中，名称在槽外下方。选料时，绿色边框与四个向内的金色三角指向当前槽位。

美术资源使用内置 imagegen 工具绘制。布局与切片坐标见 `Assets/Scripts/StockLedger.cs`。

## Assets/Resources/UI/ArtisanLedger.png

```text
Create one full-bleed landscape 3:2 empty inventory background for an original polished hand-painted medieval fantasy craftsman's trading game. Production game GUI backdrop texture, straight on orthographic. A beautifully crafted, elegant, BRIGHT warm ivory bookbinder's leather workbench with a narrow dark honey walnut hardwood perimeter, restrained antique brass corner inlays with little turquoise diamond pins. Slightly rounded corners. Precise level horizontal lines and verticals, flat front view edge-to-edge. The outer edges of this board TOUCH the four edges of the image. All 4 corner details fully visible, no margins or wall outside. The whole image is an INTERFACE BACKGROUND only. No text, no letters, icons, objects, buttons, slots or grid. Three empty zones built into this single board:
1. Across the top approximately the upper 18 percent is one shallow empty header inset of warm honey-yellow parchment for controls. A quiet luminous center, faintly tooled pale leaf flourish at each far left and right end. Bottom edge of header is a single completely straight continuous slender carved wood divider with a very thin muted brass inlay, centered at y=18%.
2. Largest area (18-90% height) is one LARGE uninterrupted luminous pale cream ivory smooth vellum surface, fully EMPTY, very subtle illustrated texture, soft golden shading and inward depth along edges. A faint embossed pattern of fine curling acanthus vines pressed into the very corners, very low contrast. Keep the whole central field quiet and light near cream #f1dfb8, for many dark item captions. NO vertical separation, no grid or lines.
3. At 90% height a second perfectly straight slim walnut moulding, below it a slim horizontal footer strip with the SAME light golden parchment as the header, smooth and blank, fully open to hold controls.
The beautiful beveled polished wood frame is narrow (about 1.5% of width), thin handpainted notched edge, restrained warm reflected highlights, gently shaded seams with depth. Details concentrated around four corners, very legible clean large painted forms. Cozy fantasy merchant atmosphere. Color is light and airy. Pure UI background. No realism, no modern elements, no fantasy emblems in the middle, no repeated interface lines.
```

## Assets/Resources/UI/ArtisanStockSlots.png

```text
Create ONE transparent SQUARE sprite atlas for a cohesive hand-painted medieval fantasy game inventory. It comprises four completely separate SQUARE items in a 2 by 2 grid. Precision front view, all square shapes same size, each asset centered in its own quadrant, using 93% of the quadrant width AND height with a slim transparent margin. Bright illustrated RPG item-slot style. Compact broad shapes and restrained details, soft satin edge lighting. The slots are shallow INSET SQUARES viewed straight on with very slightly softened corners and straight edges.
TOP LEFT: one blank beautiful square item slot. Light creamy pale parchment leather cushion lining, medium tan soft inner shadow especially under the top lip with pale ivory warm center, very narrow rich saddle brown leather embossed edge trimmed with a fine antique brass inner fillet. Soothing low contrast clean inset. A single tiny stitched line along the border only. Center 92% blank very light warm beige with only subtle texture.
TOP RIGHT: same exact slot in HOVER STATE. Luminous thin honey gold lip, clean ivory highlight. The center is also light warm cream, slightly brighter. No objects.
BOTTOM LEFT: the same slot EMPTY STATE, darker muted beige natural tan suede recess with unobtrusive dark inset shading near the top. Nearly invisible small subtle low-contrast tooled depression of a simple rhombus in the exact center.
BOTTOM RIGHT: a glowing GREEN SELECTION FRAME, flat front view square ring. The CENTER IS A FULLY TRANSPARENT HOLE. This square edge consists of narrow radiant bright sea green jade with slim dark teal outline and golden highlights, little polished gold triangular inward pointers on the middle of each of its four straight sides, slightly brighter shining corners. Clear, unmistakable even at tiny scale. Border is about 6% of frame width, its whole center 85% square fully TRANSPARENT. It overlays a selected item perfectly.
Exactly 4 square shapes. No words numbers or icons, no badges, no circles, no protruding ornaments, no scrollwork, no emboss on the top two centers. Keep the margins and gutters completely transparent, no scene, no drop shadow outside, no background or checkerboard.
```