using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Runtime.Serialization.Json;
using UnityEngine;

internal static class SaveSlots
{
    internal const int ManualSlots = 6;
    private const int Version = 1;
    private const int MaxBytes = 64 * 1024 * 1024;
    private const int DigestLength = 32;
    internal static string Folder => Path.Combine(Application.persistentDataPath, "Saves");

    internal static string PathFor(int slot)
    {
        if (slot < 0 || slot > ManualSlots) throw new ArgumentOutOfRangeException(nameof(slot));
        return Path.Combine(Folder, slot == 0 ? "auto.sav" : $"slot-{slot:D2}.sav");
    }

    // 旧版单档仍保留在原位置。单独保留它的地图参数，避免被新游戏覆盖。
    [Serializable]
    internal sealed class Legacy
    {
        public WorldGenerationSettings settings;
        public string player;
        public bool fast;
    }

    private const string LegacyKey = "Craft.LegacyWorld";
    internal static bool HasLegacy => PlayerPrefs.HasKey(PlayerTeamSystem.SaveKey) && PlayerPrefs.HasKey(LegacyKey);
    internal static void RememberLegacy(bool fast)
    {
        if (HasLegacy || !PlayerPrefs.HasKey(PlayerTeamSystem.SaveKey)) return;
        var copy = WorldGenerationSettings.Load();
        copy.testScenario = WorldGenerationSettings.NoTestScenario;
        copy.tutorial = PlayerPrefs.GetInt("Craft.Tutorial", 0) == 1;
        using var stream = new MemoryStream();
        new DataContractJsonSerializer(typeof(Legacy)).WriteObject(stream, new Legacy
        {
            settings = copy, player = PlayerPrefs.GetString("Craft.PlayerName", "THE WAYFARERS"), fast = fast
        });
        PlayerPrefs.SetString(LegacyKey, Encoding.UTF8.GetString(stream.ToArray()));
        PlayerPrefs.Save();
    }

    internal static Legacy OldWorld()
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(PlayerPrefs.GetString(LegacyKey)));
        return (Legacy)new DataContractJsonSerializer(typeof(Legacy)).ReadObject(stream);
    }

    internal sealed class Info
    {
        public string player, details, date;
        public bool backup, damaged;
    }

    private static BinaryReader Open(string path, out Info info)
    {
        long length = new FileInfo(path).Length;
        if (length <= DigestLength || length > MaxBytes) throw new InvalidDataException();
        byte[] bytes = File.ReadAllBytes(path);
        int count = bytes.Length - DigestLength;
        using var sha = SHA256.Create();
        byte[] hash = sha.ComputeHash(bytes, 0, count);
        for (int i = 0; i < hash.Length; i++)
            if (bytes[count+i] != hash[i]) throw new InvalidDataException("存档校验失败");
        var reader = new BinaryReader(new MemoryStream(bytes, 0, count, false), Encoding.UTF8);
        if (reader.ReadString() != "Craft" || reader.ReadInt32() != Version)
            throw new InvalidDataException("存档版本不兼容");
        info = new Info { player = reader.ReadString(), details = reader.ReadString(), date = reader.ReadString() };
        return reader;
    }

    internal static Info Describe(int slot)
    {
        string file = PathFor(slot);
        foreach (string path in new[] { file, file + ".bak" })
        {
            if (!File.Exists(path)) continue;
            try
            {
                using var reader = Open(path, out Info info);
                info.backup = path != file;
                return info;
            }
            catch (Exception) { /* 尝试上一次完整写入 */ }
        }
        return File.Exists(file) || File.Exists(file + ".bak") ? new Info { damaged = true } : null;
    }

    internal static GamePlaceholder.Session Read(int slot)
    {
        string file = PathFor(slot);
        var info = Describe(slot);
        if (info == null || info.damaged) throw new InvalidDataException("存档缺失或损坏");
        using var reader = Open(info.backup ? file + ".bak" : file, out _);
        var result = new GamePlaceholder.Session(reader);
        if (reader.BaseStream.Position != reader.BaseStream.Length) throw new InvalidDataException("存档长度不匹配");
        return result;
    }

    internal static void Write(int slot, string player, string details, Action<BinaryWriter> save)
    {
        string file = PathFor(slot);
        Directory.CreateDirectory(Folder);
        using var data = new MemoryStream();
        using var writer = new BinaryWriter(data, Encoding.UTF8, true);
        writer.Write("Craft");
        writer.Write(Version);
        writer.Write(player ?? "");
        writer.Write(details);
        writer.Write(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
        save(writer);
        writer.Flush();
        if (data.Length > MaxBytes - DigestLength) throw new InvalidDataException("存档过大");
        using var sha = SHA256.Create();
        byte[] hash = sha.ComputeHash(data.GetBuffer(), 0, (int)data.Length);
        string temp = file + ".tmp";
        try
        {
            using (var stream = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                data.WriteTo(stream);
                stream.Write(hash, 0, hash.Length);
                stream.Flush(true);
            }
            if (File.Exists(file))
            {
                var prior = Describe(slot);
                File.Replace(temp, file, prior != null && !prior.damaged && !prior.backup ? file + ".bak" : null);
            }
            else File.Move(temp, file);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }
}
