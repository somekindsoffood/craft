// Installed only in Builds/TerrainLayers/CheckProject by SetupUnity2022.ps1.
#if UNITY_EDITOR_WIN
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using UnityEditor;
using UnityEngine;

[InitializeOnLoad]
internal static class CraftAssetSync
{
    static readonly string Project = Directory.GetParent(Application.dataPath).FullName;
    static readonly string Main = Path.GetFullPath(Path.Combine(Project, @"..\..\.."));
    static readonly string State = Path.Combine(Project, "AssetSync");
    static readonly string[] Folders = { "Resources", "Scenes" };
    static readonly List<FileSystemWatcher> Watchers = new();
    static long lastChange;
    static int codeChanged;
    static double nextCheck;

    static CraftAssetSync()
    {
        if (Application.isBatchMode || !Installed()) return;
        EditorApplication.delayCall += () =>
        {
            // Unity disables directory monitoring when it finds junctions.
            foreach (string root in new[] { Main, Project })
            foreach (string folder in root == Main ? Folders.Concat(new[] { "Scripts", "Editor" }) : Folders)
            {
                var watcher = new FileSystemWatcher(Path.Combine(root, "Assets", folder))
                {
                    IncludeSubdirectories = true,
                    NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName |
                                   NotifyFilters.LastWrite | NotifyFilters.Size
                };
                bool shared = folder == "Scripts" || folder == "Editor";
                void Notify(object sender, EventArgs e)
                {
                    if (shared) Interlocked.Exchange(ref codeChanged, 1);
                    Changed(sender, e);
                }
                watcher.Changed += Notify;
                watcher.Created += Notify;
                watcher.Deleted += Notify;
                watcher.Renamed += Notify;
                watcher.Error += Notify;
                watcher.EnableRaisingEvents = true;
                Watchers.Add(watcher);
            }
            AssemblyReloadEvents.beforeAssemblyReload += Stop;
            EditorApplication.quitting += Stop;
            EditorApplication.update += Update;
            Sync();
        };
    }

    static bool Installed() =>
        string.Equals(Project, Path.Combine(Main, @"Builds\TerrainLayers\CheckProject"),
            StringComparison.OrdinalIgnoreCase) &&
        File.Exists(Path.Combine(Main, "ProjectSettings", "ProjectVersion.txt")) &&
        File.Exists(Path.Combine(Project, "AssetSync", "enabled"));

    static void Stop()
    {
        foreach (var watcher in Watchers) watcher.Dispose();
        Watchers.Clear();
        EditorApplication.update -= Update;
        if (Interlocked.Read(ref lastChange) != 0) Sync();
    }

    static void Changed(object sender, EventArgs args) =>
        Interlocked.Exchange(ref lastChange, DateTime.UtcNow.Ticks);

    static void Update()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating ||
            EditorApplication.timeSinceStartup < nextCheck) return;
        nextCheck = EditorApplication.timeSinceStartup + 0.5;
        long stamp = Interlocked.Read(ref lastChange);
        if (stamp != 0 && DateTime.UtcNow.Ticks - stamp > TimeSpan.TicksPerSecond) Sync();
    }

    // Track both copies separately. Unity 2022 can rewrite import settings during refresh.
    static Dictionary<string,string> Scan(string root)
    {
        var files = new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        void Visit(DirectoryInfo dir)
        {
            if ((dir.Attributes & FileAttributes.ReparsePoint) != 0)
                throw new IOException("Unexpected directory link: " + dir.FullName);
            foreach (var entry in dir.EnumerateFileSystemInfos())
            {
                if (entry.Name.StartsWith(".") || entry.Name.EndsWith("~") ||
                    entry.Name.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase)) continue;
                if (entry is DirectoryInfo sub) Visit(sub);
                else if (entry is FileInfo file && (file.Attributes & FileAttributes.ReparsePoint) == 0)
                    files.Add(file.FullName.Substring(root.Length + 1), Stamp(file));
            }
        }
        foreach (string folder in Folders) Visit(new DirectoryInfo(Path.Combine(root, "Assets", folder)));
        return files;
    }

    static string Stamp(FileInfo file) => file.Exists ? $"{file.Length}:{file.LastWriteTimeUtc.Ticks}" : "-";

    static bool Equal(string a, string b)
    {
        if (new FileInfo(a).Length != new FileInfo(b).Length) return false;
        using var sha = SHA256.Create();
        using var left = File.OpenRead(a);
        using var right = File.OpenRead(b);
        return sha.ComputeHash(left).SequenceEqual(sha.ComputeHash(right));
    }

    [MenuItem("Tools/Craft/Sync Assets Now")]
    public static void Sync()
    {
        if (!Installed()) return;
        if (File.Exists(Path.Combine(Main, ".git", "index.lock")))
        {
            Changed(null, null);
            return;
        }
        Interlocked.Exchange(ref lastChange, 0);
        try
        {
            int changes = Reconcile(Main, Project, State);
            bool refreshCode = Interlocked.Exchange(ref codeChanged, 0) != 0;
            if (Watchers.Count > 0 && (refreshCode || changes > 0)) AssetDatabase.Refresh();
            Debug.Log($"[Craft Sync] {changes} asset changes. Main project: {Main}");
        }
        catch (Exception e)
        {
            Debug.LogError("[Craft Sync] " + e);
            Changed(null, null);
        }
    }

    internal static int Reconcile(string main, string local, string state)
    {
        var a = Scan(main);
        var b = Scan(local);
        string index = Path.Combine(state, "snapshot.tsv");
        var prior = new Dictionary<string,string[]>(StringComparer.OrdinalIgnoreCase);
        if (File.Exists(index))
            foreach (var line in File.ReadLines(index))
            {
                var fields = line.Split('\t');
                prior.Add(fields[0], fields);
            }

        int changed = 0;
        var rows = new List<string>();
        var paths = a.Keys.Concat(b.Keys).Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(p => p.Count(c => c == Path.DirectorySeparatorChar))
            .ThenBy(p => p.EndsWith(".meta", StringComparison.OrdinalIgnoreCase)).ThenBy(p => p, StringComparer.OrdinalIgnoreCase);
        foreach (string path in paths)
        {
            string left = Path.Combine(main, path), right = Path.Combine(local, path);
            string x = a.TryGetValue(path, out var av) ? av : "-";
            string y = b.TryGetValue(path, out var bv) ? bv : "-";
            bool known = prior.TryGetValue(path, out var old);
            bool fromMain = x != (known ? old[1] : "-");
            bool fromLocal = y != (known ? old[2] : "-");
            bool meta = path.EndsWith(".meta", StringComparison.OrdinalIgnoreCase);
            if (meta && x != "-" && y != "-")
            {
                // Existing .meta changes flow only from Unity 6. Keep 2022 reimports local.
                if (!known) fromMain = false;
                fromLocal = false;
            }
            if (fromMain && fromLocal && (x == "-" || y == "-" || !Equal(left, right)))
            {
                Debug.LogWarning("[Craft Sync] Both copies changed. Resolve manually: " + path);
                if (known) rows.Add(string.Join("\t", old));
                continue;
            }
            if (fromMain != fromLocal)
            {
                string source = fromMain ? left : right, target = fromMain ? right : left;
                string expected = fromMain ? y : x;
                if (meta && !fromMain && x != "-" && y == "-" &&
                    File.Exists(right.Substring(0, right.Length - 5)))
                {
                    // Losing a local importer must never remove a tracked GUID.
                    source = left;
                    target = right;
                    expected = y;
                }
                if (Stamp(new FileInfo(source)) != (source == left ? x : y))
                    throw new IOException("Changed before sync: " + path);
                if (!File.Exists(source))
                {
                    // Keep removals recoverable. Never recursively remove a folder.
                    if (meta)
                    {
                        string folder = target.Substring(0, target.Length - 5);
                        if (Directory.Exists(folder))
                        {
                            if (Directory.EnumerateFileSystemEntries(folder).Any()) continue;
                            Directory.Delete(folder, false);
                        }
                    }
                    string backup = Path.Combine(state, "Removed", DateTime.UtcNow.Ticks.ToString(), path);
                    Directory.CreateDirectory(Path.GetDirectoryName(backup));
                    if (Stamp(new FileInfo(target)) != expected) throw new IOException("Changed: " + target);
                    File.Move(target, backup);
                    changed++;
                    continue;
                }

                Directory.CreateDirectory(Path.GetDirectoryName(target));
                string temp = Path.Combine(state, Guid.NewGuid().ToString("N") + ".tmp");
                try
                {
                    File.Copy(source, temp);
                    if (Stamp(new FileInfo(target)) != expected ||
                        Stamp(new FileInfo(source)) != (source == left ? x : y))
                        throw new IOException("Changed during sync: " + path);
                    if (expected == "-") File.Move(temp, target);
                    else File.Replace(temp, target, null);
                }
                finally { if (File.Exists(temp)) File.Delete(temp); }
                x = Stamp(new FileInfo(left));
                y = Stamp(new FileInfo(right));
                changed++;
            }
            rows.Add($"{path}\t{x}\t{y}");
        }
        File.WriteAllLines(index + ".tmp", rows);
        if (File.Exists(index)) File.Replace(index + ".tmp", index, null);
        else File.Move(index + ".tmp", index);
        return changed;
    }
}
#endif
