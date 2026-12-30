using UnityEngine;

internal static class BlueprintArt
{
    // 原画中心存在较多透明留白的图标。只裁展示 UV，保留物品原贴图与特性圆框的尺寸。
    public static void Draw(Rect area,Texture2D icon)
    {
        if(!icon || Event.current.type!=EventType.Repaint) return;
        float span=icon.name switch
        {
            "wooden_charm" or "copper_band" or "iron_ring" or "silver_ring" => 0.64f,
            "bone_charm" or "copper_charm" or "bone_dagger" or "crow_beak_dagger" or
            "faceless_dagger" or "hunters_dagger" or "mist_dagger" or "rusty_dagger" or
            "shadow_stitch_dagger" or "skinner_dagger" or "snake_fang_dagger" or "crude_gravel_stone" or
            "whetstone" or "cloth_cap" or "healing_tonic" or "wakefulness_tonic" or
            "gold_ring" or "simple_clockwork" or "wooden_gear" or "novice_scroll" => 0.74f,
            "dragonscale_charm" or "faceless_charm" or "guardian_bronze_plaquette" or "moonstone_charm" or
            "raven_charm" or "silver_charm" or "battleaxe_hatchet" or "beast_boar" or
            "beast_wolf" or "bow_short" or "cannon_mortar" or "crossbow_hand" or
            "blood_rose_dagger" or "moonfall_dagger" or "owl_eye_dagger" or "throat_cutter_dagger" or
            "grindheart_stone" or "hard_stone" or "refining_stone" or "cloth_gloves" or
            "rough_leather_gloves" or "deerstalker" or "leather_cap" or "wind_hood" or
            "leather_helm" or "musket_flint" or "musket_silverbullet" or "bear_strength_tonic" or
            "gale_tonic" or "phoenix_tear" or "strong_healing_tonic" or "dragon_ring" or
            "gem_ring" or "moonlight_ring" or "obsidian_ring" or "serpent_ring" or
            "starscar_ring" or "copper_gear" or "advanced_scroll" or "basic_scroll" or
            "quick_study_scroll" or "round_shield" or "cloth_shoes" or "staff_apprentice" or
            "warhammer_stone" => 0.82f,
            _=>1f
        };
        float side=Mathf.Min(area.width,area.height);
        var square=new Rect(area.center.x-side/2,area.center.y-side/2,side,side);
        GUI.DrawTextureWithTexCoords(square,icon,new Rect((1-span)/2,(1-span)/2,span,span));
    }

    // 在小奖励图上按比例绘制图纸角标，避免固定大小的文字块盖住物品。
    public static void Badge(Rect area)
    {
        float side=Mathf.Min(25,Mathf.Min(area.width,area.height)*.42f);
        var box=new Rect(area.x,area.y,side,side);
        PartySkin.Fill(box,new Color32(30,58,99,255),side*.12f);
        PartySkin.Fill(PartySkin.Inset(box,side*.10f),new Color32(54,123,197,255),side*.08f);
        Color ink=PartySkin.Cream;
        for(int i=0;i<3;i++)
            PartySkin.Fill(new Rect(box.x+side*.22f,box.y+side*(.24f+i*.22f),
                side*(i==2?.34f:.56f),Mathf.Max(1,side*.09f)),ink);
    }
}
