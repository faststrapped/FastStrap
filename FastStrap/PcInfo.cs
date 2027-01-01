using System;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace FastStrap;

public static class PcInfo
{
    public record Info(string Gpu, long VramMb, long RamGb, bool Integrated);

    public static Info Read()
    {
        string gpu = ""; long vram = 0;
        try
        {
            using var cls = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}");
            if (cls != null)
                foreach (var sub in cls.GetSubKeyNames())
                {
                    if (sub.Length != 4 || !char.IsDigit(sub[0])) continue;
                    try
                    {
                        using var k = cls.OpenSubKey(sub);
                        var name = k?.GetValue("DriverDesc") as string;
                        if (string.IsNullOrWhiteSpace(name) || name.Contains("Basic", StringComparison.OrdinalIgnoreCase)
                            || name.Contains("Virtual", StringComparison.OrdinalIgnoreCase) || name.Contains("Remote", StringComparison.OrdinalIgnoreCase)) continue;
                        long mb = Bytes(k!.GetValue("HardwareInformation.qwMemorySize")) ?? Bytes(k.GetValue("HardwareInformation.MemorySize")) ?? 0;
                        mb /= 1048576;
                        if (gpu == "" || mb > vram) { gpu = name.Trim(); vram = mb; }
                    }
                    catch { }
                }
        }
        catch { }

        long ram = 0;
        var m = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf<MEMORYSTATUSEX>() };
        if (GlobalMemoryStatusEx(ref m)) ram = (long)Math.Round(m.ullTotalPhys / 1073741824.0);

        var g = gpu.ToLowerInvariant();
        bool integrated = g.Contains("intel") && !g.Contains("arc")
                          || g.Contains("radeon") && !g.Contains(" rx") && !g.Contains("pro ")
                          || vram > 0 && vram < 1536;
        return new Info(gpu == "" ? T("Unknown graphics card") : gpu, vram, ram, integrated);
    }

    static long? Bytes(object? v) => v switch
    {
        long l => l,
        int i => (uint)i,
        byte[] b when b.Length >= 8 => BitConverter.ToInt64(b, 0),
        byte[] b when b.Length >= 4 => BitConverter.ToUInt32(b, 0),
        _ => null
    };

    public static string Suggest(Info i)
    {
        if (i.Integrated || (i.RamGb > 0 && i.RamGb < 8)) return "Performance";
        if (i.VramMb >= 6000 && (i.RamGb == 0 || i.RamGb >= 12)) return "Best";
        return "Balanced";
    }

    [StructLayout(LayoutKind.Sequential)]
    struct MEMORYSTATUSEX
    {
        public uint dwLength, dwMemoryLoad;
        public ulong ullTotalPhys, ullAvailPhys, ullTotalPageFile, ullAvailPageFile, ullTotalVirtual, ullAvailVirtual, ullAvailExtendedVirtual;
    }
    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX m);
    public static string? PresetOf(Settings s)
    {
        foreach (var preset in new[] { "MaxFps", "Performance", "Balanced", "Best" })
        {
            var c = s.Clone();
            ApplyPreset(c, preset);
            if (c.Renderer == s.Renderer && c.Msaa == s.Msaa && c.TextureQuality == s.TextureQuality &&
                c.ModelDetail == s.ModelDetail && c.QualityLevel == s.QualityLevel &&
                c.RemoveGrass == s.RemoveGrass && c.DisableGrassMotion == s.DisableGrassMotion &&
                c.FreezeLighting == s.FreezeLighting && c.LowestRenderQuality == s.LowestRenderQuality)
                return preset;
        }
        return null;
    }

    public static void ApplyPreset(Settings s, string preset)
    {
        s.Renderer = "Default";
        s.RemoveGrass = false;
        s.FreezeLighting = false;
        s.LowestRenderQuality = false;
        switch (preset)
        {
            case "MaxFps":
                s.Msaa = 0; s.TextureQuality = 0; s.ModelDetail = "Lowest"; s.QualityLevel = 1;
                s.RemoveGrass = true; s.DisableGrassMotion = true; s.FreezeLighting = true; s.LowestRenderQuality = true;
                if (s.FpsCap == 0 || s.FpsCap < 240) s.FpsCap = 9999;
                s.NoPowerThrottling = true; s.HighPerfGpu = true;
                if (s.RobloxPriority == "Normal") s.RobloxPriority = "AboveNormal";
                break;
            case "Performance":
                s.Msaa = 0; s.TextureQuality = 1; s.ModelDetail = "Low"; s.QualityLevel = 3; s.DisableGrassMotion = true; break;
            case "Balanced":
                s.Msaa = 0; s.TextureQuality = 2; s.ModelDetail = "Balanced"; s.QualityLevel = 6; s.DisableGrassMotion = false; break;
            case "Best":
                s.Msaa = 8; s.TextureQuality = 3; s.ModelDetail = "High"; s.QualityLevel = 10; s.DisableGrassMotion = false; break;
        }
    }
}
