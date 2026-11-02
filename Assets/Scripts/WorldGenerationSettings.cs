using System;
using UnityEngine;

[Serializable]
public sealed class WorldGenerationSettings
{
    public int seed = 12345;
    public int mapSize = 1;
    public float waterLevel = 0.38f;
    public float mountainLevel = 0.72f;
    public int settlementCount = 12;
    public int landmarkCount = 8;

    public int Width => mapSize switch
    {
        0 => 128,
        2 => 256,
        _ => 196
    };

    public int Height => mapSize switch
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
        PlayerPrefs.SetInt("Craft.World.Seed", seed);
        PlayerPrefs.SetInt("Craft.World.Size", mapSize);
        PlayerPrefs.SetFloat("Craft.World.Water", waterLevel);
        PlayerPrefs.SetFloat("Craft.World.Mountains", mountainLevel);
        PlayerPrefs.SetInt("Craft.World.Settlements", settlementCount);
        PlayerPrefs.SetInt("Craft.World.Landmarks", landmarkCount);
        PlayerPrefs.SetInt("Craft.HasSave", 1);
        PlayerPrefs.Save();
    }

    public static WorldGenerationSettings Load()
    {
        return new WorldGenerationSettings
        {
            seed = PlayerPrefs.GetInt("Craft.World.Seed", 12345),
            mapSize = PlayerPrefs.GetInt("Craft.World.Size", 1),
            waterLevel = PlayerPrefs.GetFloat("Craft.World.Water", 0.38f),
            mountainLevel = PlayerPrefs.GetFloat("Craft.World.Mountains", 0.72f),
            settlementCount = PlayerPrefs.GetInt("Craft.World.Settlements", 12),
            landmarkCount = PlayerPrefs.GetInt("Craft.World.Landmarks", 8)
        };
    }
}
