using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace FastStrap;

public class Settings
{
    public string Renderer { get; set; } = "Default";
    public int Msaa { get; set; } = 0;
    public int TextureQuality { get; set; } = -1;
    public string ModelDetail { get; set; } = "Default";
    public bool RemoveGrass { get; set; } = false;
    public bool DisableGrassMotion { get; set; } = false;
    public bool FreezeLighting { get; set; } = false;
    public bool LowestRenderQuality { get; set; } = false;

    public int FpsCap { get; set; } = 0;
    public int QualityLevel { get; set; } = 0;

    public bool DisableDpiScaling { get; set; } = false;

    public bool CloseAfterLaunch { get; set; } = true;
    public bool AutoUpdate { get; set; } = true;

    public string Accent { get; set; } = "Blue";
    public string Language { get; set; } = "en";
    public bool LanguageChosen { get; set; } = false;
    public bool ShowRecentGames { get; set; } = true;
    public bool AfkWarning { get; set; } = false;
    public bool MuteWhenTabbedOut { get; set; } = false;
    public bool KeepAwake { get; set; } = false;
    public bool CleanOldLogs { get; set; } = false;
    public string SkyChoice { get; set; } = "";
    public List<long> Favorites { get; set; } = new();
    public bool HandleRobloxLinks { get; set; } = true;
    public string DeathSound { get; set; } = "";
    public string CursorStyle { get; set; } = "";
    public int CursorSize { get; set; } = 100;
    public bool CustomFont { get; set; } = false;
    public bool ShortcutsCreated { get; set; } = false;
    public bool Amoled { get; set; } = false;
    public string ThemeMode { get; set; } = "";
    public string BackgroundImage { get; set; } = "";
    public int BackgroundDim { get; set; } = 45;

    public string RobloxPriority { get; set; } = "Normal";
    public bool NoPowerThrottling { get; set; } = false;
    public bool HighPerfGpu { get; set; } = false;
    public bool PowerPlanWhilePlaying { get; set; } = false;
    public bool LowerBackgroundApps { get; set; } = false;

    public string FilterPreset { get; set; } = "Off";
    public int FilterContrast { get; set; } = 0;
    public int FilterWarmth { get; set; } = 0;
    public int FilterBrightness { get; set; } = 0;
    public int FilterVignette { get; set; } = 0;

    public string ActiveProfile { get; set; } = "";
    public bool DiscordPresence { get; set; } = false;
    public bool DiscordShowGame { get; set; } = true;
    public bool ShowServerLocation { get; set; } = false;

    public string CustomFlags { get; set; } = "";

    public static readonly HashSet<string> Allowed = new()
    {
        "DFIntCSGLevelOfDetailSwitchingDistance",
        "DFIntCSGLevelOfDetailSwitchingDistanceL12",
        "DFIntCSGLevelOfDetailSwitchingDistanceL23",
        "DFIntCSGLevelOfDetailSwitchingDistanceL34",
        "FFlagHandleAltEnterFullscreenManually",
        "DFFlagTextureQualityOverrideEnabled",
        "DFIntTextureQualityOverride",
        "FIntDebugForceMSAASamples",
        "DFFlagDisableDPIScale",
        "FFlagDebugGraphicsPreferD3D11",
        "FFlagDebugGraphicsPreferVulkan",
        "FFlagDebugGraphicsPreferOpenGL",
        "FFlagDebugSkyGray",
        "DFFlagDebugPauseVoxelizer",
        "DFIntDebugFRMQualityLevelOverride",
        "FIntFRMMaxGrassDistance",
        "FIntFRMMinGrassDistance",
        "FIntGrassMovementReducedMotionFactor",
    };

    static string FilePath => Path.Combine(Bootstrapper.Root, "settings.json");

    public static Settings Load()
    {
        try { return JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath)) ?? new(); }
        catch { return new(); }
    }

    public void Save()
    {
        Directory.CreateDirectory(Bootstrapper.Root);
        File.WriteAllText(FilePath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
    }

    public void CopyFrom(Settings o)
    {
        foreach (var p in typeof(Settings).GetProperties())
            if (p.CanWrite && p.CanRead) p.SetValue(this, p.GetValue(o));
    }

    public Settings Clone() { var c = new Settings(); c.CopyFrom(this); return c; }

    public static string NormalizeFlagValue(string val) =>
        bool.TryParse(val, out var b) ? (b ? "True" : "False") : val;

    public static Dictionary<string, string> ParseFlags(string text, out List<string> rejected, bool allowAll = false)
    {
        var ok = new Dictionary<string, string>();
        rejected = new List<string>();
        foreach (var raw in (text ?? "").Split('\n'))
        {
            var line = raw.Trim().TrimEnd(',');
            if (line.Length == 0 || line.StartsWith("#") || line.StartsWith("//")) continue;
            int i = line.IndexOfAny(new[] { '=', ':' });
            if (i <= 0) { rejected.Add(line); continue; }
            var name = line[..i].Trim().Trim('"');
            var val = line[(i + 1)..].Trim().Trim('"');
            if (name.Length == 0 || name.Any(char.IsWhiteSpace)) { rejected.Add(line); continue; }
            if (!allowAll && !Allowed.Contains(name)) { rejected.Add(name); continue; }
            ok[name] = NormalizeFlagValue(val);
        }
        return ok;
    }

    public Dictionary<string, string> BuildFlags()
    {
        var f = new Dictionary<string, string>();

        switch (Renderer)
        {
            case "D3D11": f["FFlagDebugGraphicsPreferD3D11"] = "True"; break;
            case "Vulkan": f["FFlagDebugGraphicsPreferVulkan"] = "True"; break;
            case "OpenGL": f["FFlagDebugGraphicsPreferOpenGL"] = "True"; break;
        }

        if (Msaa > 0) f["FIntDebugForceMSAASamples"] = Msaa.ToString();

        if (TextureQuality >= 0)
        {
            f["DFFlagTextureQualityOverrideEnabled"] = "True";
            f["DFIntTextureQualityOverride"] = TextureQuality.ToString();
        }

        switch (ModelDetail)
        {
            case "Lowest": SetLod(f, 0, 0, 0, 0); break;
            case "Low": SetLod(f, 100, 75, 100, 150); break;
            case "Balanced": SetLod(f, 2000, 1000, 1500, 2500); break;
            case "High": SetLod(f, 10000, 10000, 10000, 10000); break;
        }

        if (RemoveGrass)
        {
            f["FIntFRMMinGrassDistance"] = "0";
            f["FIntFRMMaxGrassDistance"] = "0";
        }
        if (DisableGrassMotion) f["FIntGrassMovementReducedMotionFactor"] = "0";
        if (DisableDpiScaling) f["DFFlagDisableDPIScale"] = "True";
        if (FreezeLighting) f["DFFlagDebugPauseVoxelizer"] = "True";
        if (LowestRenderQuality) f["DFIntDebugFRMQualityLevelOverride"] = "1";

        foreach (var kv in ParseFlags(CustomFlags, out _, true)) f[kv.Key] = kv.Value;
        return f;
    }

    static void SetLod(Dictionary<string, string> f, int a, int l12, int l23, int l34)
    {
        f["DFIntCSGLevelOfDetailSwitchingDistance"] = a.ToString();
        f["DFIntCSGLevelOfDetailSwitchingDistanceL12"] = l12.ToString();
        f["DFIntCSGLevelOfDetailSwitchingDistanceL23"] = l23.ToString();
        f["DFIntCSGLevelOfDetailSwitchingDistanceL34"] = l34.ToString();
    }

    public static string FlagsPath(string versionDir) =>
        Path.Combine(versionDir, "ClientSettings", "ClientAppSettings.json");

    const string FlagsMarker = ".faststrap-flags";

    public void WriteClientSettings(string versionDir)
    {
        var path = FlagsPath(versionDir);
        var folder = Path.GetDirectoryName(path)!;
        var marker = Path.Combine(folder, FlagsMarker);
        bool ours = versionDir.StartsWith(Bootstrapper.VersionsDir, StringComparison.OrdinalIgnoreCase);
        var flags = BuildFlags();
        if (flags.Count == 0)
        {
            if (ours || File.Exists(marker))
            {
                try { File.Delete(path); } catch { }
                try { File.Delete(marker); } catch { }
            }
            return;
        }
        Directory.CreateDirectory(folder);
        File.WriteAllText(path, JsonSerializer.Serialize(flags, new JsonSerializerOptions { WriteIndented = true }));
        if (!ours) try { File.WriteAllText(marker, ""); } catch { }
    }

    public string ApplyAll(string? versionDir = null)
    {
        var dirs = Skies.RobloxInstalls().ToList();
        if (versionDir != null && !dirs.Contains(versionDir, StringComparer.OrdinalIgnoreCase)) dirs.Insert(0, versionDir);
        string? firstError = null;
        foreach (var dir in dirs)
        {
            try { WriteClientSettings(dir); }
            catch (Exception ex) { firstError ??= ex.Message; }
        }
        var err = RobloxSettingsFile.Apply(this);
        return err != "" ? err : firstError ?? "";
    }
}
