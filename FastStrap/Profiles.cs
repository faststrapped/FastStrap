using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace FastStrap;

/// Named snapshots of the gameplay settings (graphics, performance, optimization,
/// filters, custom flags). Look, install and integration settings are not part of a profile.
public static class Profiles
{
    static readonly HashSet<string> NotInProfile = new()
    {
        nameof(Settings.Accent), nameof(Settings.Amoled), nameof(Settings.Language), nameof(Settings.LanguageChosen), nameof(Settings.RecommendedShown), nameof(Settings.ShowRecentGames), nameof(Settings.ThemeMode),
        nameof(Settings.BackgroundImage), nameof(Settings.BackgroundDim),
        nameof(Settings.CloseAfterLaunch), nameof(Settings.OfflineFallback),
        nameof(Settings.ForceReinstall), nameof(Settings.KeepOldVersions), nameof(Settings.AutoUpdate),
        nameof(Settings.ActiveProfile), nameof(Settings.DiscordPresence),
        nameof(Settings.DiscordShowGame), nameof(Settings.ShowServerLocation),
    };

    static string Dir => Path.Combine(Bootstrapper.Root, "Profiles");
    static string FileOf(string name) => Path.Combine(Dir, name + ".json");

    public static string[] List()
    {
        if (!Directory.Exists(Dir)) return Array.Empty<string>();
        return Directory.GetFiles(Dir, "*.json")
            .Select(f => Path.GetFileNameWithoutExtension(f))
            .OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToArray();
    }

    /// Letters, digits, spaces, - and _ only, so the name is always a safe file name.
    public static string Clean(string name)
    {
        var s = new string((name ?? "").Where(c => char.IsLetterOrDigit(c) || c is ' ' or '-' or '_').ToArray()).Trim();
        return s.Length > 40 ? s[..40].Trim() : s;
    }

    public static bool Exists(string name) => name.Length > 0 && File.Exists(FileOf(name));

    static JsonObject Snapshot(Settings s)
    {
        var node = JsonSerializer.SerializeToNode(s)!.AsObject();
        foreach (var k in NotInProfile) node.Remove(k);
        return node;
    }

    public static void Save(string name, Settings s)
    {
        Directory.CreateDirectory(Dir);
        File.WriteAllText(FileOf(name), Snapshot(s).ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
    }

    public static void Delete(string name)
    {
        try { File.Delete(FileOf(name)); } catch { }
    }

    /// Copies a profile's values into s. Values the profile doesn't have are left as they are.
    public static bool LoadInto(string name, Settings s)
    {
        try
        {
            var node = JsonNode.Parse(File.ReadAllText(FileOf(name)))?.AsObject();
            if (node == null) return false;
            foreach (var p in typeof(Settings).GetProperties())
                if (p.CanWrite && !NotInProfile.Contains(p.Name) && node.TryGetPropertyValue(p.Name, out var v) && v != null)
                    p.SetValue(s, v.Deserialize(p.PropertyType));
            return true;
        }
        catch { return false; }
    }

    /// true if s still has exactly the profile's values.
    public static bool Matches(string name, Settings s)
    {
        if (!Exists(name)) return false;
        var c = s.Clone();
        if (!LoadInto(name, c)) return false;
        return Snapshot(c).ToJsonString() == Snapshot(s).ToJsonString();
    }

    /// Switches to a profile right away: saves, and applies to the installed (or running) Roblox.
    public static bool Activate(string name, Settings s)
    {
        if (!LoadInto(name, s)) return false;
        s.ActiveProfile = name;
        s.Save();
        var dir = Bootstrapper.NewestInstalled();
        if (dir != null)
        {
            s.ApplyAll(dir);
            Optimizer.BeforeLaunch(s, Path.Combine(dir, "RobloxPlayerBeta.exe"));
        }
        Optimizer.ApplyToRoblox(s);
        if (System.Diagnostics.Process.GetProcessesByName("RobloxPlayerBeta").Length > 0) Filters.Start(s);
        return true;
    }
}
