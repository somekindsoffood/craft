using System;
using UnityEngine;

[Serializable]
public sealed class WorldGenerationSettings
{
    public const int NoTestScenario = 0;
    // 城市与基地按坐标存档，读取已有世界时必须复用当时的地形生成规则。
    public const int CurrentTerrainVersion = 4;
    public int terrainVersion = CurrentTerrainVersion;
    public int seed = 12345;
    public int mapSize = 1;
    public float waterLevel = 0.38f;
    public float mountainLevel = 0.72f;
    public int settlementCount = 12;
    public int landmarkCount = 8;
    public int testScenario; // 保留旧存档字段布局，不参与新世界生成。
    public bool fogOfWar;
    public bool tutorial;

    public bool FogOfWarEnabled => fogOfWar;
    public bool Districts => terrainVersion >= 3;
    internal const int ApprenticeScenario=0x545531;
    internal bool ApprenticeMap => testScenario==ApprenticeScenario && settlementCount==3;
    internal int CityCount => ApprenticeMap ? 3 : Mathf.Clamp(settlementCount, 6, 64);
    internal int Columns => Mathf.CeilToInt(Mathf.Sqrt(CityCount * 1.12f));
    public int Width => Districts ? Columns * 4 + 8 : mapSize switch
    {
        0 => 128,
        2 => 256,
        _ => 196
    };

    public int Height => Districts ? ((CityCount + Columns - 1) / Columns) * 3 + 8 : mapSize switch
    {
        0 => 128,
        2 => 256,
        _ => 196
    };

    public string SizeLabel => mapSize switch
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
        PlayerPrefs.SetInt("Craft.Tutorial", tutorial ? 1 : 0);
        PlayerPrefs.SetInt("Craft.HasSave", 1);
        PlayerPrefs.Save();
    }

    public static WorldGenerationSettings Load()
    {
        return new WorldGenerationSettings
        {
            terrainVersion = PlayerPrefs.GetInt("Craft.World.TerrainVersion",
                PlayerPrefs.GetInt("Craft.HasSave", 0) == 1 ? 0 : CurrentTerrainVersion),
            tutorial = PlayerPrefs.GetInt("Craft.Tutorial", 0) == 1,
            seed = PlayerPrefs.GetInt("Craft.World.Seed", 12345),
            mapSize = PlayerPrefs.GetInt("Craft.World.Size", 1),
            waterLevel = PlayerPrefs.GetFloat("Craft.World.Water", 0.38f),
            mountainLevel = PlayerPrefs.GetFloat("Craft.World.Mountains", 0.72f),
            settlementCount = PlayerPrefs.GetInt("Craft.World.Settlements", 12),
            landmarkCount = PlayerPrefs.GetInt("Craft.World.Landmarks", 8),
            fogOfWar = PlayerPrefs.GetInt("Craft.World.FogOfWar", 0) == 1
        };
    }
}
