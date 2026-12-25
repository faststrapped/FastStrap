using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Threading;

namespace FastStrap;

public static class PlayHelpers
{
    static DispatcherTimer? _timer;
    static TaskCompletionSource? _done;
    static Settings? _s;
    static bool _weMuted, _awake, _seen;
    static int _ticks, _gone;

    public static Task Session => _done?.Task ?? Task.CompletedTask;

    public static void Start(Settings s)
    {
        _s = s;
        if (!s.MuteWhenTabbedOut && !s.KeepAwake) { Stop(); return; }
        if (_timer != null) return;
        _seen = false;
        _ticks = _gone = 0;
        _done = new TaskCompletionSource();
        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _timer.Tick += (_, _) => Tick();
        _timer.Start();
    }

    public static void Stop()
    {
        _timer?.Stop(); _timer = null;
        if (_weMuted) { SetRobloxMute(RobloxIds(), false); _weMuted = false; }
        SetAwake(false);
        _done?.TrySetResult();
    }

    static void Tick()
    {
        _ticks++;
        var ids = RobloxIds();
        if (ids.Count == 0)
        {
            if (_seen ? ++_gone >= 3 : _ticks > 60) Stop();
            return;
        }
        _seen = true; _gone = 0;
        var s = _s!;

        SetAwake(s.KeepAwake);

        if (s.MuteWhenTabbedOut)
        {
            bool front = RobloxInFront(ids);
            if (!front && (!_weMuted || _ticks % 5 == 0)) { SetRobloxMute(ids, true); _weMuted = true; }
            else if (front && _weMuted) { SetRobloxMute(ids, false); _weMuted = false; }
        }
        else if (_weMuted) { SetRobloxMute(ids, false); _weMuted = false; }
    }

    static List<int> RobloxIds()
    {
        var list = new List<int>();
        foreach (var p in Process.GetProcessesByName("RobloxPlayerBeta")) { list.Add(p.Id); p.Dispose(); }
        return list;
    }

    static bool RobloxInFront(List<int> ids)
    {
        var h = GetForegroundWindow();
        if (h == IntPtr.Zero) return false;
        GetWindowThreadProcessId(h, out uint pid);
        return ids.Contains((int)pid);
    }

    static void SetAwake(bool on)
    {
        if (on == _awake) return;
        _awake = on;
        SetThreadExecutionState(on ? ES_CONTINUOUS | ES_SYSTEM_REQUIRED | ES_DISPLAY_REQUIRED : ES_CONTINUOUS);
    }

    static void SetRobloxMute(List<int> ids, bool mute)
    {
        if (ids.Count == 0) return;
        try
        {
            var enumerator = (IMMDeviceEnumerator)new MMDeviceEnumerator();
            if (enumerator.EnumAudioEndpoints(0, 1, out var devices) != 0) return;
            devices.GetCount(out uint count);
            var managerId = typeof(IAudioSessionManager2).GUID;
            var none = Guid.Empty;
            for (uint d = 0; d < count; d++)
            {
                if (devices.Item(d, out var device) != 0) continue;
                if (device.Activate(ref managerId, 1, IntPtr.Zero, out var obj) != 0) continue;
                var manager = (IAudioSessionManager2)obj;
                if (manager.GetSessionEnumerator(out var sessions) != 0) continue;
                sessions.GetCount(out int n);
                for (int i = 0; i < n; i++)
                {
                    if (sessions.GetSession(i, out var ctl) != 0) continue;
                    if (ctl is IAudioSessionControl2 ctl2 && ctl2.GetProcessId(out uint pid) == 0 && ids.Contains((int)pid)
                        && ctl is ISimpleAudioVolume vol)
                        vol.SetMute(mute, ref none);
                }
            }
        }
        catch { }
    }

    const uint ES_CONTINUOUS = 0x80000000, ES_SYSTEM_REQUIRED = 0x1, ES_DISPLAY_REQUIRED = 0x2;
    [DllImport("kernel32.dll")] static extern uint SetThreadExecutionState(uint flags);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);

    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class MMDeviceEnumerator { }

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceEnumerator
    {
        [PreserveSig] int EnumAudioEndpoints(int dataFlow, int stateMask, out IMMDeviceCollection devices);
    }

    [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceCollection
    {
        [PreserveSig] int GetCount(out uint count);
        [PreserveSig] int Item(uint index, out IMMDevice device);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDevice
    {
        [PreserveSig] int Activate(ref Guid iid, int clsCtx, IntPtr activationParams, [MarshalAs(UnmanagedType.IUnknown)] out object result);
    }

    [ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioSessionManager2
    {
        [PreserveSig] int GetAudioSessionControl(IntPtr groupingParam, int flags, out IntPtr control);
        [PreserveSig] int GetSimpleAudioVolume(IntPtr groupingParam, int flags, out IntPtr volume);
        [PreserveSig] int GetSessionEnumerator(out IAudioSessionEnumerator sessions);
    }

    [ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioSessionEnumerator
    {
        [PreserveSig] int GetCount(out int count);
        [PreserveSig] int GetSession(int index, [MarshalAs(UnmanagedType.IUnknown)] out object session);
    }

    [ComImport, Guid("bfb7ff88-7239-4fc9-8fa2-07c950be9c6d"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioSessionControl2
    {
        [PreserveSig] int GetState(out int state);
        [PreserveSig] int GetDisplayName(out IntPtr name);
        [PreserveSig] int SetDisplayName(IntPtr name, ref Guid context);
        [PreserveSig] int GetIconPath(out IntPtr path);
        [PreserveSig] int SetIconPath(IntPtr path, ref Guid context);
        [PreserveSig] int GetGroupingParam(out Guid param);
        [PreserveSig] int SetGroupingParam(ref Guid param, ref Guid context);
        [PreserveSig] int RegisterAudioSessionNotification(IntPtr client);
        [PreserveSig] int UnregisterAudioSessionNotification(IntPtr client);
        [PreserveSig] int GetSessionIdentifier(out IntPtr id);
        [PreserveSig] int GetSessionInstanceIdentifier(out IntPtr id);
        [PreserveSig] int GetProcessId(out uint pid);
    }

    [ComImport, Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ISimpleAudioVolume
    {
        [PreserveSig] int SetMasterVolume(float level, ref Guid context);
        [PreserveSig] int GetMasterVolume(out float level);
        [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool mute, ref Guid context);
    }
}
