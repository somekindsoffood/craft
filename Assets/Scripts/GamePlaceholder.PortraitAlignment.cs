using System.Collections.Generic;
using UnityEngine;

public sealed partial class GamePlaceholder
{
    // 统一使用从左上角起算的 192 × 192 参考坐标。两档装备只做整体平移。
    private readonly struct PortraitPose
    {
        public readonly Vector2 low, high;
        public readonly Vector4 face;
        public PortraitPose(float lx, float ly, float hx, float hy, float x, float y, float rx, float ry)
        {
            low = new Vector2(lx,-ly) / 192f;
            high = new Vector2(hx,-hy) / 192f;
            face = new Vector4(x,192f-y,rx,ry) / 192f;
        }
    }

    // 弱装偏移、精装偏移、原装表情中心与半径。全覆面头盔与机械不叠加表情。
    private static readonly Dictionary<string,PortraitPose> PortraitPoses = new()
    {
        ["human_4_catapult"] = new(1.8f, 2, -2, 0.9f, 0, 0, 0, 0),
        ["human_4_royal_griffin"] = new(-2.8f, 1, -8.5f, -10.6f, 119, 57, 12, 8),
        ["human_5_priest"] = new(-4.6f, -1, 0.3f, -1.1f, 120, 64, 20, 22),
        ["human_5_spellblade"] = new(4.7f, 2.2f, 0.2f, 2, 110, 81, 21, 22),
        ["human_5_shadow_assassin"] = new(4.1f, -0.3f, -3.7f, -0.5f, 102, 78, 13, 8),
        ["human_6_templar_knight"] = new(-1.2f, -1.1f, 0, 1.9f, 102, 72, 22, 21),
        ["human_6_artillery_mage"] = new(0, -1.6f, -0.5f, 1.3f, 117, 69, 29, 29),
        ["human_6_champion_swordsman"] = new(-2, -0.9f, 0, 0.5f, 108, 57, 23, 20),
        ["human_7_battle_angel"] = new(1.8f, 1.2f, 1.1f, 6.4f, 112, 78, 19, 21),
        ["human_7_arcane_guardian"] = new(-2, -2, 2, 2, 0, 0, 0, 0),
        ["human_7_dragon_knight"] = new(-4.7f, 2.9f, 0.9f, 7.3f, 102, 64, 15, 17),
        ["elf_1_scout"] = new(0.2f, 0.7f, -3.9f, 5, 105, 77, 24, 24),
        ["elf_1_sprite"] = new(-0.1f, 4.2f, -2.4f, 5.8f, 118, 85, 30, 30),
        ["elf_1_fairy"] = new(-2.6f, 3.6f, -8, 3, 102, 79, 26, 25),
        ["elf_2_young_warrior"] = new(1, 0.7f, -1.4f, -0.7f, 107, 81, 22, 23),
        ["elf_2_forest_wolf"] = new(-0.6f, 1.7f, 0.2f, 6.1f, 85, 90, 34, 26),
        ["elf_3_centaur"] = new(0.9f, -0.7f, -0.3f, -1.2f, 80, 72, 19, 21),
        ["elf_3_warrior"] = new(-0.5f, -0.6f, -1.8f, 3.1f, 112, 85, 21, 21),
        ["elf_3_huntress"] = new(0.3f, -0.5f, -1.7f, -4.2f, 115, 77, 22, 23),
        ["elf_4_nature_spirit"] = new(4.7f, 2.1f, -1.3f, 7.7f, 118, 79, 22, 21),
        ["elf_5_war_dancer"] = new(4.6f, -4.7f, -0.1f, -1.3f, 112, 80, 20, 21),
        ["elf_5_elementalist"] = new(5.1f, -2.1f, -0.5f, -0.1f, 111, 75, 21, 23),
        ["elf_5_stag_knight"] = new(4.1f, 3.5f, -0.1f, 0.8f, 105, 82, 18, 18),
        ["elf_6_mountain_giant"] = new(0.3f, -0.4f, 0.2f, 6.5f, 71, 95, 25, 23),
        ["elf_6_wind_guardian"] = new(1.3f, -0.3f, 0.8f, 4.4f, 111, 86, 21, 22),
        ["elf_6_unicorn"] = new(-3.3f, 1.3f, -3.1f, 4.1f, 113, 84, 20, 17),
        ["elf_7_ancient_treant"] = new(0.7f, 1.2f, 2, 3.1f, 119, 75, 17, 14),
        ["elf_7_moon_dragon"] = new(1.8f, 1.7f, -0.5f, 3.2f, 61, 87, 25, 19),
        ["elf_7_dream_guardian"] = new(7.3f, 3.5f, -0.8f, 3.7f, 121, 86, 20, 20),
        ["dwarf_1_miner"] = new(-0.3f, -0.9f, -5.7f, -0.3f, 118, 82, 28, 20),
        ["dwarf_1_probe_robot"] = new(-0.3f, 2, 0.9f, 2, 0, 0, 0, 0),
        ["dwarf_1_hound"] = new(-2.9f, -0.3f, -5.6f, 3.1f, 117, 87, 36, 34),
        ["dwarf_2_warrior"] = new(-3.2f, 3.5f, -8.1f, 7.6f, 119, 86, 28, 28),
        ["dwarf_2_gunner"] = new(1.4f, 4.4f, 1.6f, 7.3f, 101, 82, 23, 22),
        ["dwarf_2_mine_cart"] = new(-1, -2, 0, -2, 0, 0, 0, 0),
        ["dwarf_3_spider"] = new(2, -2, -2, -1.2f, 0, 0, 0, 0),
        ["dwarf_3_cannon"] = new(1.7f, 2, 2, 2, 0, 0, 0, 0),
        ["dwarf_3_balloon"] = new(-1.4f, -1.5f, -2, 2, 0, 0, 0, 0),
        ["dwarf_4_longbeard"] = new(-5.8f, -0.9f, 1.5f, -0.9f, 98, 61, 19, 16),
        ["dwarf_4_demolitionist"] = new(-4.4f, -0.6f, -0.1f, 1, 113, 78, 30, 24),
        ["dwarf_4_rune_warrior"] = new(2.6f, 1.1f, -0.1f, 0.9f, 94, 66, 21, 16),
        ["dwarf_5_giant_butcher"] = new(11.3f, 1.9f, 2.3f, 2.6f, 123, 92, 20, 18),
        ["dwarf_5_firework"] = new(2, 2, -2, 1.6f, 0, 0, 0, 0),
        ["dwarf_5_nanobot"] = new(1, 2, -2, -2, 0, 0, 0, 0),
        ["dwarf_6_steam_tank"] = new(-2, 2, 0, 1, 0, 0, 0, 0),
        ["dwarf_6_hammerer"] = new(-4.7f, -3.6f, -0.3f, 1.3f, 93, 68, 20, 15),
        ["dwarf_6_steel_ram"] = new(1.7f, 2.1f, -0.3f, -2.9f, 90, 58, 16, 15),
        ["dwarf_7_airship"] = new(-2, 2, -0.2f, 2, 0, 0, 0, 0),
        ["dwarf_7_alchemy_giant"] = new(-1.2f, 7.1f, 0.2f, 3.9f, 141, 84, 21, 10),
        ["dwarf_7_war_mountain"] = new(0.3f, 2, -2, -0.6f, 0, 0, 0, 0),
    };

    private Material poseMaterial;

    private Texture2D AlignPortrait(Texture2D gear, string path, string slug, string variant)
    {
        // 新版轻装肖像已对齐原装，不能再套用旧图的偏移和面部蒙版。
        if (variant == "_low" && slug is "elf_1_scout" or "elf_2_young_warrior" or "elf_3_centaur"
            or "elf_3_warrior" or "elf_4_nature_spirit" or "elf_3_huntress" or "elf_5_elementalist"
            or "elf_6_wind_guardian" or "elf_1_fairy" or "elf_1_sprite") return gear;
        if (variant.Length == 0 || !PortraitPoses.TryGetValue(slug, out var pose)) return gear;
        var original = Resources.Load<Texture2D>(path);
        if (!original || original == gear) return gear;
        if (!poseMaterial)
        {
            var shader = Resources.Load<Shader>("UI/PortraitAlignment");
            if (!shader || !shader.isSupported) return gear;
            poseMaterial = new Material(shader);
        }

        Vector2 shift = variant == "_low" ? pose.low : pose.high;
        poseMaterial.SetTexture("_Original",original);
        poseMaterial.SetVector("_Offset",new Vector4(shift.x,shift.y,0,0));
        poseMaterial.SetVector("_Face",pose.face);
        // 每档首次加载时合成一次，复用原有的肖像缓存与销毁流程。
        var previous = RenderTexture.active;
        var target = RenderTexture.GetTemporary(gear.width,gear.height,0,RenderTextureFormat.ARGB32);
        try
        {
            Graphics.Blit(gear,target,poseMaterial);
            var result = new Texture2D(gear.width,gear.height,TextureFormat.RGBA32,gear.mipmapCount > 1)
                { name = gear.name, wrapMode = TextureWrapMode.Clamp, filterMode = gear.filterMode };
            RenderTexture.active = target;
            result.ReadPixels(new Rect(0,0,gear.width,gear.height),0,0,false);
            result.Apply(true,true);
            generatedUnitPortraits.Add(result);
            return result;
        }
        finally
        {
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(target);
        }
    }
}
