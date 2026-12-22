using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace FastStrap;

public class Settings
{
    // ---- Graphics (Roblox allowlisted flags) ----
    public string Renderer { get; set; } = "Default";       // Default | D3D11 | Vulkan | OpenGL
    public int Msaa { get; set; } = 0;                      // 0 = default, else 1/2/4/8
    public int TextureQuality { get; set; } = -1;           // -1 = default, 0..3
    public string ModelDetail { get; set; } = "Default";    // Default | Low | Balanced | High
    public bool RemoveGrass { get; set; } = false;
    public bool DisableGrassMotion { get; set; } = false;
    public bool GraySky { get; set; } = false;

    // ---- Roblox's own settings file (GlobalBasicSettings_13.xml) ----
    public int FpsCap { get; set; } = 0;                    // 0 = leave Roblox's value alone
    public int QualityLevel { get; set; } = 0;              // 0 = leave alone, else 1..10

    // ---- Window / display (allowlisted flags) ----
    public bool DisableDpiScaling { get; set; } = false;
    public bool FixAltEnter { get; set; } = false;

    // ---- Behaviour / deployment ----
    public bool CloseAfterLaunch { get; set; } = true;
    public bool ForceReinstall { get; set; } = false;
    public bool KeepOldVersions { get; set; } = false;
    public bool OfflineFallback { get; set; } = true;
    public bool AutoUpdate { get; set; } = true;            // update FastStrap itself from GitHub on launch

    // ---- Appearance ----
    public string Accent { get; set; } = "Blue";
    public string Language { get; set; } = "en";            // see Loc.Languages; English is the default
    public bool LanguageChosen { get; set; } = false;       // false until the first-start language picker was shown
    public bool RecommendedShown { get; set; } = false;     // first-start "recommended settings" offer was shown
    public bool ShowRecentGames { get; set; } = true;       // recent games row on the home screen
    public bool Amoled { get; set; } = false;                // kept for older settings files; ThemeMode wins
    public string ThemeMode { get; set; } = "";              // Dark | Light | AMOLED ("" = from Amoled)
    public string BackgroundImage { get; set; } = "";       // "" = plain colour; saved copy lives in the FastStrap folder
    public int BackgroundDim { get; set; } = 45;            // 0..85 %, darkens the image so text stays readable

    // ---- Optimization (beta): Windows-side only, never touches Roblox itself ----
    public string RobloxPriority { get; set; } = "Normal";  // Normal | AboveNormal | High
    public bool NoPowerThrottling { get; set; } = false;
    public bool HighPerfGpu { get; set; } = false;
    public bool PowerPlanWhilePlaying { get; set; } = false;
    public bool LowerBackgroundApps { get; set; } = false;

    // ---- Filters (beta): colour filter applied from outside Roblox ----
    public string FilterPreset { get; set; } = "Off";       // see Filters.Presets
    public int FilterContrast { get; set; } = 0;            // -20..20 (Custom only)
    public int FilterWarmth { get; set; } = 0;              // -20..20
    public int FilterBrightness { get; set; } = 0;          // -20..20
    public int FilterVignette { get; set; } = 0;            // 0..60

    // ---- Profiles / integrations ----
    public string ActiveProfile { get; set; } = "";
    public bool DiscordPresence { get; set; } = false;
    public bool DiscordShowGame { get; set; } = true;
    public bool ShowServerLocation { get; set; } = false;

    // ---- Custom flags ("Name=Value" per line, allowlist only) ----
    public string CustomFlags { get; set; } = "";

    /// Roblox's official client allowlist (DevForum, Sept 29 2025; checked against
    /// community mirrors updated Oct 2026). Roblox silently IGNORES every other flag
    /// in ClientAppSettings.json, and may change this list at any time.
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

    /// Parses lines like  FIntDebugForceMSAASamples=4  (also accepts "name: value").
    public static Dictionary<string, string> ParseFlags(string text, out List<string> rejected)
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
            if (!Allowed.Contains(name)) { rejected.Add(name); continue; }
            if (bool.TryParse(val, out var b)) val = b ? "True" : "False";
            ok[name] = val;
        }
        return ok;
    }

    /// Roblox expects every value as text ("True", "144"), exactly like Bloxstrap writes them.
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
        if (GraySky) f["FFlagDebugSkyGray"] = "True";
        if (DisableDpiScaling) f["DFFlagDisableDPIScale"] = "True";
        if (FixAltEnter) f["FFlagHandleAltEnterFullscreenManually"] = "False";

        foreach (var kv in ParseFlags(CustomFlags, out _)) f[kv.Key] = kv.Value;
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

    public void WriteClientSettings(string versionDir)
    {
        var path = FlagsPath(versionDir);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var flags = BuildFlags();
        // no flags selected -> remove the file so Roblox runs completely stock
        if (flags.Count == 0) { try { File.Delete(path); } catch { } return; }
        File.WriteAllText(path, JsonSerializer.Serialize(flags, new JsonSerializerOptions { WriteIndented = true }));
    }

    /// Writes the flags file and Roblox's own settings file. Returns "" or an error message.
    public string ApplyAll(string versionDir)
    {
        WriteClientSettings(versionDir);
        return RobloxSettingsFile.Apply(this);
    }
}
