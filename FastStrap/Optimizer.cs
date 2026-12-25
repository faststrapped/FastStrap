using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace FastStrap;

public static class Optimizer
{
    static Process[] Roblox() => Process.GetProcessesByName("RobloxPlayerBeta");

    static bool AnyRoblox()
    {
        var ps = Roblox();
        foreach (var p in ps) p.Dispose();
        return ps.Length > 0;
    }

    public static void BeforeLaunch(Settings s, string exe) => SetGpuPreference(exe, s.HighPerfGpu);

    const string GpuKey = @"Software\Microsoft\DirectX\UserGpuPreferences";

    static void SetGpuPreference(string exe, bool on)
    {
        try
        {
            using var k = Registry.CurrentUser.CreateSubKey(GpuKey);
            foreach (var name in k.GetValueNames())
                if (name.StartsWith(Bootstrapper.VersionsDir, StringComparison.OrdinalIgnoreCase) &&
                    (!on || !name.Equals(exe, StringComparison.OrdinalIgnoreCase)))
                    k.DeleteValue(name, false);
            if (on) k.SetValue(exe, "GpuPreference=2;");
        }
        catch { }
    }

    public static void ApplyToRoblox(Settings s)
    {
        foreach (var p in Roblox())
        {
            try
            {
                if (s.RobloxPriority == "AboveNormal") p.PriorityClass = ProcessPriorityClass.AboveNormal;
                else if (s.RobloxPriority == "High") p.PriorityClass = ProcessPriorityClass.High;
                if (s.NoPowerThrottling) DisableThrottling(p);
            }
            catch { }
            finally { p.Dispose(); }
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    struct PowerThrottlingState { public uint Version, ControlMask, StateMask; }

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool SetProcessInformation(IntPtr process, int infoClass, ref PowerThrottlingState info, uint size);

    static void DisableThrottling(Process p)
    {
        var st = new PowerThrottlingState { Version = 1, ControlMask = 0x1 | 0x4, StateMask = 0 };
        SetProcessInformation(p.Handle, 4 , ref st, (uint)Marshal.SizeOf<PowerThrottlingState>());
    }

    public static Task Session { get; private set; } = Task.CompletedTask;

    public static void StartSession(Settings s)
    {
        if (!(s.PowerPlanWhilePlaying || s.LowerBackgroundApps) || !Session.IsCompleted) return;
        bool plan = s.PowerPlanWhilePlaying, bg = s.LowerBackgroundApps;
        Session = Task.Run(() => RunSession(plan, bg));
    }

    static readonly object _planLock = new();
    static string? _oldPlan;

    public static bool PowerPlanSwitched { get { lock (_planLock) return _oldPlan != null; } }

    public static void RestorePowerPlanNow()
    {
        string? plan;
        lock (_planLock) { plan = _oldPlan; _oldPlan = null; }
        if (plan != null) RestorePlan(plan);
    }

    static async Task RunSession(bool plan, bool background)
    {
        var lowered = new List<Process>();
        try
        {
            if (plan) { var old = SwitchToHighPerformance(); lock (_planLock) _oldPlan = old; }

            for (int i = 0; i < 30 && !AnyRoblox(); i++) await Task.Delay(1000);
            int gone = 0, tick = 0;
            while (gone < 2)
            {
                if (background && tick % 8 == 0) LowerBackground(lowered);
                await Task.Delay(2000);
                tick++;
                gone = AnyRoblox() ? 0 : gone + 1;
            }
        }
        catch { }
        finally
        {
            foreach (var p in lowered)
            {
                try
                {
                    if (!p.HasExited && p.PriorityClass == ProcessPriorityClass.BelowNormal)
                        p.PriorityClass = ProcessPriorityClass.Normal;
                }
                catch { }
                p.Dispose();
            }
            RestorePowerPlanNow();
        }
    }

    static readonly HashSet<string> Keep = new(StringComparer.OrdinalIgnoreCase)
    {
        "FastStrap", "explorer", "dwm", "csrss", "winlogon", "wininit", "services", "lsass", "smss", "svchost",
        "System", "Idle", "Registry", "Memory Compression", "audiodg", "ctfmon", "sihost", "taskhostw",
        "RuntimeBroker", "StartMenuExperienceHost", "ShellExperienceHost", "SearchHost", "SearchApp",
        "TextInputHost", "fontdrvhost", "conhost", "dllhost", "SecurityHealthSystray", "SecurityHealthService",
        "MsMpEng", "LockApp", "ApplicationFrameHost", "SystemSettings", "Taskmgr",
        "Discord", "DiscordPTB", "DiscordCanary", "obs64", "obs32", "Streamlabs OBS", "ts3client_win64",
        "TeamSpeak", "mumble", "Medal", "nvcontainer", "NVIDIA Share", "NVIDIA Overlay", "NVIDIA app",
        "RadeonSoftware", "AMDRSServ", "amdow",
    };

    static void LowerBackground(List<Process> lowered)
    {
        int session = Process.GetCurrentProcess().SessionId;
        int self = Environment.ProcessId;
        foreach (var p in Process.GetProcesses())
        {
            try
            {
                if (p.Id != self && p.SessionId == session && !Keep.Contains(p.ProcessName) &&
                    !p.ProcessName.StartsWith("Roblox", StringComparison.OrdinalIgnoreCase) &&
                    !lowered.Any(l => l.Id == p.Id) &&
                    p.PriorityClass == ProcessPriorityClass.Normal)
                {
                    p.PriorityClass = ProcessPriorityClass.BelowNormal;
                    lowered.Add(p);
                    continue;
                }
            }
            catch { }
            p.Dispose();
        }
    }

    const string HighPerf = "8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c";
    static readonly Regex GuidRx = new("[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}");
    static string RestoreFile => Path.Combine(Bootstrapper.Root, "powerplan-restore.txt");

    static string? SwitchToHighPerformance()
    {
        var cur = ActivePlan();
        if (cur == null || cur == HighPerf) return null;
        if (!PowerCfg("/list").Contains(HighPerf, StringComparison.OrdinalIgnoreCase)) return null;
        Directory.CreateDirectory(Bootstrapper.Root);
        File.WriteAllText(RestoreFile, cur);
        PowerCfg($"/setactive {HighPerf}");
        return cur;
    }

    static void RestorePlan(string guid)
    {
        if (GuidRx.IsMatch(guid) && ActivePlan() == HighPerf) PowerCfg($"/setactive {GuidRx.Match(guid).Value}");
        try { File.Delete(RestoreFile); } catch { }
    }

    public static void RecoverAfterCrash()
    {
        try
        {
            if (File.Exists(RestoreFile) && !AnyRoblox()) RestorePlan(File.ReadAllText(RestoreFile).Trim());
        }
        catch { }
    }

    static string? ActivePlan()
    {
        var m = GuidRx.Match(PowerCfg("/getactivescheme"));
        return m.Success ? m.Value.ToLowerInvariant() : null;
    }

    static string PowerCfg(string args)
    {
        try
        {
            var psi = new ProcessStartInfo("powercfg", args)
            { RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true };
            using var p = Process.Start(psi)!;
            var output = p.StandardOutput.ReadToEnd();
            p.WaitForExit(5000);
            return output;
        }
        catch { return ""; }
    }

    public static bool GameMode
    {
        get => ReadDword(@"Software\Microsoft\GameBar", "AutoGameModeEnabled") != 0;
        set => WriteDword(@"Software\Microsoft\GameBar", "AutoGameModeEnabled", value ? 1 : 0);
    }

    public static bool GameRecordingOff
    {
        get => ReadDword(@"Software\Microsoft\Windows\CurrentVersion\GameDVR", "AppCaptureEnabled") == 0;
        set
        {
            WriteDword(@"Software\Microsoft\Windows\CurrentVersion\GameDVR", "AppCaptureEnabled", value ? 0 : 1);
            WriteDword(@"System\GameConfigStore", "GameDVR_Enabled", value ? 0 : 1);
        }
    }

    static int ReadDword(string key, string name)
    {
        try
        {
            using var k = Registry.CurrentUser.OpenSubKey(key);
            return k?.GetValue(name) is int v ? v : -1;
        }
        catch { return -1; }
    }

    static void WriteDword(string key, string name, int value)
    {
        try
        {
            using var k = Registry.CurrentUser.CreateSubKey(key);
            k.SetValue(name, value, RegistryValueKind.DWord);
        }
        catch { }
    }
}
