Fantasy UI Borders by Kenney, version 1.0
Source: https://kenney.nl/assets/fantasy-ui-borders
License: CC0 1.0; see the original License.txt in this directory.

The 140 Kenney PNG files retain the original Default variant filenames and folders.
magic_border_0.png through magic_border_8.png are additional custom border
assets. FantasyUITheme now uses magic_border_8.png as the full-screen game
frame. It is already 1920x1080, so the original pixels are drawn at native size
without a runtime resize. The game content avoids the frame's inner rim and
center ornaments (x=78..1842, y=72..1037 at 1920x1080); an opaque outside mask
prevents map and UI from appearing beyond the frame. City, workshop, picker,
and battle overlays use the same safe opening rather than the full screen.
Other display sizes center the frame without scaling, so they may crop it or
leave space but will not blur it. Magic borders 1-4 are comparison variants on
the bottom navigation.

FantasyUIAssetImporter keeps these small masks readable and uncompressed,
disables mipmaps and resizing, and clamps texture edges.

magic_panel_0.png is the tiled background for the team, missions, inventory,
blueprints, units, battle reports, and world map pages. The colored material
is drawn directly at native pixel density instead of using the mask compositor.
The shared page background retains the existing panel rim. Magic panel
textures use bilinear filtering and repeat wrapping for tiling.

magic_panel_3.png is the tiled parchment background for individual character
options in the character list. The character view itself and the adjacent
combat-unit view continue to use magic_panel_0.png.

magic_panel_4.png fills the accepted-task list and the city mission list while
retaining the shared inset-panel rim. magic_panel_5.png fills the combat-unit
list using the same treatment. Both textures are drawn at native pixel density.

magic_panel_6.png fills both the character-list panel and the character-detail
panel inside the team interface. Individual character options continue to use
magic_panel_3.png.

magic_botton_0.png is the main-menu button source. Its generated white canvas
is removed at runtime, then the cropped artwork is downsampled into normal,
hover, pressed, and selected nine-slice textures. It is not used by in-game
buttons.

magic_botton_2.png is retained as an unused alternate in-game button source.

magic_botton_3.png is the primary in-game navigation-button source. Its
parchment surface uses dark brown text, and its four metal corner guards are
protected by the nine-slice margins. It supplies normal, hover, pressed, and
selected states to the seven navigation tabs.

magic_botton_4.png is the compact child-button source used inside the large
team, inventory, mission, character, and related interfaces. It shares the
parchment palette of magic_botton_3 but uses a thin rim without metal corner
guards. Other selectable rows, text fields, and inventory slots retain their
existing backgrounds.
