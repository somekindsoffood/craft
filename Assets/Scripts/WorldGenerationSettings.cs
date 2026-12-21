using System;
using UnityEngine;

[Serializable]
public sealed class WorldGenerationSettings
{
    public const int NoTestScenario = 0;
    public const int ResourceGatheringTest = 1;
    public const int ForgingTest = 2;
    public const int ForgingProcessingTest = 3;
    public const int GemTest = 4;
    public const int BlueprintTest = 5;
    public const int EnchantTest = 6;
    public const int DecorationTest = 7;
    public const int HeroEquipmentTest = 8;
    public const int SaleTest = 9;
    public const int TeamTest = 10;
    public const int SiteTest = 11;
    public const int EquipmentEffectsTest = 12;
    public const int AllItemsTest = 13;
    public const int BlacksmithTest = 14;
    public const int GuildTest = 15;

    // 城市与基地按坐标存档，读取已有世界时必须复用当时的地形生成规则。
    public const int CurrentTerrainVersion = 2;
    public int terrainVersion = CurrentTerrainVersion;
    public int seed = 12345;
    public int mapSize = 1;
    public float waterLevel = 0.38f;
    public float mountainLevel = 0.72f;
    public int settlementCount = 12;
    public int landmarkCount = 8;
    public int testScenario;
    public bool fogOfWar;
    public bool tutorial;

    public bool FogOfWarEnabled => !IsTestScenario && fogOfWar;

    public bool IsTestScenario => testScenario != NoTestScenario;

    internal const int SiteIslandStep = 36; // 24 格岛屿，另留 12 格海面用于切换视角。
    public int Width => testScenario == SiteTest ? SiteIslandStep * 4 : IsTestScenario ? 24 : mapSize switch
    {
        0 => 128,
        2 => 256,
        _ => 196
    };

    public int Height => IsTestScenario ? 24 : mapSize switch
    {
        0 => 128,
        2 => 256,
        _ => 196
    };

    public string SizeLabel => IsTestScenario ? $"TEST {Width}x{Height}" : mapSize switch
    {
        0 => "SMALL",
        2 => "LARGE",
        _ => "MEDIUM"
    };

    public void Save()
    {
        PlayerPrefs.SetInt("Craft.World.TerrainVersion", terrainVersion);
        PlayerPrefs.SetInt("Craft.World.Seed", seed);
        PlayerPrefs.SetInt("Craft.World.Size", mapSize);
        PlayerPrefs.SetFloat("Craft.World.Water", waterLevel);
        PlayerPrefs.SetFloat("Craft.World.Mountains", mountainLevel);
        PlayerPrefs.SetInt("Craft.World.Settlements", settlementCount);
        PlayerPrefs.SetInt("Craft.World.Landmarks", landmarkCount);
        PlayerPrefs.SetInt("Craft.World.FogOfWar", fogOfWar ? 1 : 0);
        PlayerPrefs.SetInt("Craft.Tutorial", tutorial && !IsTestScenario ? 1 : 0);
        PlayerPrefs.SetInt("Craft.HasSave", 1);
        PlayerPrefs.Save();
    }

    public static WorldGenerationSettings Load()
    {
        return new WorldGenerationSettings
        {
            terrainVersion = PlayerPrefs.GetInt("Craft.World.TerrainVersion",
                PlayerPrefs.GetInt("Craft.HasSave", 0) == 1 ? 0 : CurrentTerrainVersion),
            tutorial = PlayerPrefs.GetInt("Craft.Tutorial", 0) == 1 && PlayerPrefs.GetInt("Craft.TestScenario", 0) == 0,
            seed = PlayerPrefs.GetInt("Craft.World.Seed", 12345),
            mapSize = PlayerPrefs.GetInt("Craft.World.Size", 1),
            waterLevel = PlayerPrefs.GetFloat("Craft.World.Water", 0.38f),
            mountainLevel = PlayerPrefs.GetFloat("Craft.World.Mountains", 0.72f),
            settlementCount = PlayerPrefs.GetInt("Craft.World.Settlements", 12),
            landmarkCount = PlayerPrefs.GetInt("Craft.World.Landmarks", 8),
            fogOfWar = PlayerPrefs.GetInt("Craft.World.FogOfWar", 0) == 1,
            testScenario = PlayerPrefs.GetInt("Craft.TestScenario", NoTestScenario)
        };
    }
}
