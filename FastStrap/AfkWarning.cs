using System;
using System.Diagnostics;
using System.IO;
using System.Media;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Threading;

namespace FastStrap;

public static class AfkWarning
{
    const int FirstWarnSec = 17 * 60, LastWarnSec = 19 * 60;

    static DispatcherTimer? _timer;
    static TaskCompletionSource? _done;
    static uint _lastRobloxInput;
    static bool _warned1, _warned2, _seen;
    static int _ticks, _gone;

    public static Task Session => _done?.Task ?? Task.CompletedTask;

    public static void Start(Settings s)
    {
        if (!s.AfkWarning || _timer != null) return;
        _lastRobloxInput = (uint)Environment.TickCount;
        _warned1 = _warned2 = _seen = false;
        _ticks = _gone = 0;
        _done = new TaskCompletionSource();
        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        _timer.Tick += (_, _) => Tick();
        _timer.Start();
    }

    public static void Stop()
    {
        _timer?.Stop(); _timer = null;
        _done?.TrySetResult();
    }

    static void Tick()
    {
        _ticks++;
        var ps = Process.GetProcessesByName("RobloxPlayerBeta");
        int[] ids = new int[ps.Length];
        for (int i = 0; i < ps.Length; i++) { ids[i] = ps[i].Id; ps[i].Dispose(); }
        if (ids.Length == 0)
        {
            if (_seen ? ++_gone >= 3 : _ticks > 30) Stop();
            return;
        }
        _seen = true; _gone = 0;

        uint now = (uint)Environment.TickCount;
        uint lastInput = LastInputTick();
        if (RobloxInFront(ids) && unchecked(lastInput - _lastRobloxInput) < int.MaxValue && lastInput != _lastRobloxInput)
        {
            _lastRobloxInput = lastInput;
            _warned1 = _warned2 = false;
        }

        double idle = unchecked(now - _lastRobloxInput) / 1000.0;
        if (!_warned1 && idle >= FirstWarnSec)
        {
            _warned1 = true;
            Ding();
            Toast.Show(T("AFK Notice"), T("You've been idle in Roblox for 17 minutes. Move your mouse or press a key so Roblox doesn't disconnect you."));
        }
        else if (!_warned2 && idle >= LastWarnSec)
        {
            _warned2 = true;
            Ding();
            Toast.Show(T("AFK Notice"), T("About 1 minute left before Roblox disconnects you. Move your mouse or press a key now."));
        }
    }

    static void Ding()
    {
        var wav = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Media", "Windows Notify System Generic.wav");
        try
        {
            if (File.Exists(wav)) { new SoundPlayer(wav).Play(); return; }
        }
        catch { }
        SystemSounds.Exclamation.Play();
    }

    static bool RobloxInFront(int[] robloxIds)
    {
        var h = GetForegroundWindow();
        if (h == IntPtr.Zero) return false;
        GetWindowThreadProcessId(h, out uint pid);
        return Array.IndexOf(robloxIds, (int)pid) >= 0;
    }

    static uint LastInputTick()
    {
        var info = new LASTINPUTINFO { cbSize = (uint)Marshal.SizeOf<LASTINPUTINFO>() };
        return GetLastInputInfo(ref info) ? info.dwTime : (uint)Environment.TickCount;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct LASTINPUTINFO { public uint cbSize; public uint dwTime; }
    [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LASTINPUTINFO plii);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
}
