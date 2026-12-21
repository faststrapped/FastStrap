using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace FastStrap;

/// Filters (beta): a colour filter for Roblox that works from OUTSIDE the game.
///  - Colour: adjusts the colour curve (gamma ramp) of the monitor Roblox is on, only
///    while Roblox is the window in front. Put back as soon as you switch away.
///  - Vignette: a click-through, see-through window laid over the Roblox window.
/// Nothing is injected into Roblox and none of its files or memory are touched.
public static class Filters
{
    public static readonly string[] Presets = { "Off", "Realistic", "Cinematic", "Vivid", "Warm", "Cold", "Custom" };

    public record Look(int Contrast, int Warmth, int Brightness, int Vignette)
    {
        public bool HasColor => Contrast != 0 || Warmth != 0 || Brightness != 0;
    }

    public static Look? PresetLook(string preset) => preset switch
    {
        "Realistic" => new(10, 4, -3, 25),
        "Cinematic" => new(16, 8, -6, 45),
        "Vivid" => new(14, 0, 2, 0),
        "Warm" => new(4, 14, 0, 15),
        "Cold" => new(6, -12, 0, 15),
        _ => null,
    };

    public static Look CurrentLook(Settings s) =>
        PresetLook(s.FilterPreset) ?? new(s.FilterContrast, s.FilterWarmth, s.FilterBrightness, s.FilterVignette);

    // ================================================================ colour maths

    /// 0..1 in, 0..1 out, per channel (0 = red, 1 = green, 2 = blue).
    public static double Curve(double x, int channel, Look l)
    {
        x += l.Brightness / 100.0 * 0.4;                         // brightness: -20..20 -> about -8%..+8%
        x = Math.Clamp(x, 0, 1);
        double s = x * x * (3 - 2 * x);                          // smooth S-curve
        x += (s - x) * (l.Contrast / 100.0 * 2.0);               // contrast: blend toward (or away from) the S-curve
        double gain = channel switch                             // warmth: more red, less blue (or the reverse)
        {
            0 => 1 + l.Warmth * 0.004,
            1 => 1 + l.Warmth * 0.001,
            _ => 1 - l.Warmth * 0.006,
        };
        return Math.Clamp(x * gain, 0, 1);
    }

    static ushort[] BuildRamp(Look l)
    {
        var ramp = new ushort[3 * 256];
        for (int c = 0; c < 3; c++)
            for (int i = 0; i < 256; i++)
                ramp[c * 256 + i] = (ushort)Math.Round(Curve(i / 255.0, c, l) * 65535);
        return ramp;
    }

    // ================================================================ preview for the settings page

    const int PW = 240, PH = 135;

    /// A small made-up scene (sky, sun, building, grass) for before/after previews.
    public static BitmapSource Sample(Look? look)
    {
        var px = new byte[PW * PH * 4];
        for (int y = 0; y < PH; y++)
            for (int x = 0; x < PW; x++)
            {
                double fy = y / (double)PH, fx = x / (double)PW, r, g, b;
                if (fy < 0.62)
                {   // sky
                    double t = fy / 0.62;
                    r = Lerp(0.36, 0.86, t); g = Lerp(0.6, 0.92, t); b = Lerp(0.9, 0.98, t);
                    double sun = Math.Sqrt(Math.Pow(fx - 0.78, 2) + Math.Pow((fy - 0.22) * PH / PW, 2));
                    if (sun < 0.06) { r = 1; g = 0.85; b = 0.45; }
                    else if (sun < 0.12) { double k = (0.12 - sun) / 0.06 * 0.5; r = Lerp(r, 1, k); g = Lerp(g, 0.85, k); b = Lerp(b, 0.5, k); }
                }
                else
                {   // grass
                    double t = (fy - 0.62) / 0.38;
                    r = Lerp(0.38, 0.17, t); g = Lerp(0.62, 0.32, t); b = Lerp(0.25, 0.12, t);
                }
                if (fx > 0.14 && fx < 0.36 && fy > 0.28 && fy < 0.7)
                {   // building, with windows
                    r = 0.62; g = 0.6; b = 0.58;
                    if (((int)(fx * 60) % 3 == 1) && ((int)(fy * 40) % 3 == 1)) { r = 0.2; g = 0.24; b = 0.3; }
                }

                if (look != null)
                {
                    r = Curve(r, 0, look); g = Curve(g, 1, look); b = Curve(b, 2, look);
                    if (look.Vignette > 0)
                    {
                        double d = Math.Sqrt(Math.Pow((fx - 0.5) / 0.71, 2) + Math.Pow((fy - 0.5) / 0.71, 2));
                        double v = 1 - Math.Clamp((d - 0.5) / 0.5, 0, 1) * look.Vignette / 100.0;
                        r *= v; g *= v; b *= v;
                    }
                }
                int i = (y * PW + x) * 4;
                px[i] = (byte)(b * 255); px[i + 1] = (byte)(g * 255); px[i + 2] = (byte)(r * 255); px[i + 3] = 255;
            }
        var bmp = BitmapSource.Create(PW, PH, 96, 96, PixelFormats.Bgra32, null, px, PW * 4);
        bmp.Freeze();
        return bmp;
    }

    static double Lerp(double a, double b, double t) => a + (b - a) * t;

    // ================================================================ running

    static Settings? _s;
    static DispatcherTimer? _timer;
    static TaskCompletionSource? _done;
    static VignetteWindow? _overlay;
    static readonly HashSet<int> _robloxPids = new();
    static int _ticks, _gone;
    static bool _seen;

    /// Completes once Roblox has closed and the screen is back to normal.
    public static Task Session => _done?.Task ?? Task.CompletedTask;

    /// Call on the UI thread after Roblox starts (or on Save while Roblox is open).
    public static void Start(Settings s)
    {
        _s = s;
        if (s.FilterPreset == "Off" || _timer != null) return;
        _done = new TaskCompletionSource();
        _ticks = 0; _gone = 0; _seen = false;
        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        _timer.Tick += (_, _) => Tick();
        _timer.Start();
    }

    static void Tick()
    {
        try
        {
            if (_ticks++ % 4 == 0) RefreshPids(); // look for Roblox once a second
            if (_robloxPids.Count == 0)
            {
                Off();
                if (_seen ? ++_gone >= 2 : _ticks > 120) Stop(); // closed, or never showed up within 30 s
                return;
            }
            _seen = true; _gone = 0;

            var fg = GetForegroundWindow();
            GetWindowThreadProcessId(fg, out var pid);
            if (_s == null || _s.FilterPreset == "Off" || !_robloxPids.Contains((int)pid) || IsIconic(fg)) { Off(); return; }

            var look = CurrentLook(_s);
            if (look.HasColor) ApplyRamp(fg, look); else RestoreRamp();
            if (look.Vignette > 0) ShowVignette(fg, look.Vignette); else _overlay?.Hide();
        }
        catch { Off(); }
    }

    static void RefreshPids()
    {
        _robloxPids.Clear();
        foreach (var p in Process.GetProcessesByName("RobloxPlayerBeta")) { _robloxPids.Add(p.Id); p.Dispose(); }
    }

    static void Off()
    {
        RestoreRamp();
        _overlay?.Hide();
    }

    public static bool Running => _timer != null;

    /// Tray "Stop filters": screen back to normal now, for the rest of this game session.
    public static void StopNow() => Stop();

    static void Stop()
    {
        Off();
        _timer?.Stop();
        _timer = null;
        _overlay?.Close();
        _overlay = null;
        _done?.TrySetResult();
    }

    // ---- colour (gamma ramp)

    static string? _dev;           // monitor the ramp is on
    static Look? _rampLook;
    static ushort[]? _original;
    static string RestoreFile => Path.Combine(Bootstrapper.Root, "gamma-restore.txt");

    /// true if Windows refused the last colour change (HDR on, or a curve beyond Windows' limits).
    public static bool LastRampFailed { get; private set; }

    static void ApplyRamp(IntPtr hwnd, Look look)
    {
        var dev = DeviceOf(hwnd);
        if (dev == null || (dev == _dev && look == _rampLook)) return;
        if (dev != _dev) RestoreRamp();

        var hdc = CreateDC(null, dev, null, IntPtr.Zero);
        if (hdc == IntPtr.Zero) return;
        try
        {
            if (_dev == null)
            {
                _original = new ushort[768];
                if (!GetDeviceGammaRamp(hdc, _original)) return;
                Directory.CreateDirectory(Bootstrapper.Root);
                File.WriteAllText(RestoreFile, dev + "|" + Convert.ToBase64String(MemoryMarshal.AsBytes(_original.AsSpan()).ToArray()));
            }
            _dev = dev;
            _rampLook = look;
            LastRampFailed = !SetDeviceGammaRamp(hdc, BuildRamp(look));
        }
        finally { DeleteDC(hdc); }
    }

    static void RestoreRamp()
    {
        if (_dev == null) return;
        SetRamp(_dev, _original);
        _dev = null; _rampLook = null; _original = null;
        try { File.Delete(RestoreFile); } catch { }
    }

    static void SetRamp(string dev, ushort[]? ramp)
    {
        if (ramp == null) return;
        var hdc = CreateDC(null, dev, null, IntPtr.Zero);
        if (hdc == IntPtr.Zero) return;
        try { SetDeviceGammaRamp(hdc, ramp); } finally { DeleteDC(hdc); }
    }

    /// At startup: if FastStrap was closed while a filter was on, put the screen colours back.
    public static void RecoverAfterCrash()
    {
        try
        {
            if (!File.Exists(RestoreFile)) return;
            var parts = File.ReadAllText(RestoreFile).Split('|');
            if (parts.Length == 2)
            {
                var bytes = Convert.FromBase64String(parts[1]);
                if (bytes.Length == 768 * 2)
                    SetRamp(parts[0], MemoryMarshal.Cast<byte, ushort>(bytes).ToArray());
            }
            File.Delete(RestoreFile);
        }
        catch { }
    }

    static string? DeviceOf(IntPtr hwnd)
    {
        var mon = MonitorFromWindow(hwnd, 2 /* nearest */);
        var mi = new MONITORINFOEX { cbSize = Marshal.SizeOf<MONITORINFOEX>() };
        return GetMonitorInfo(mon, ref mi) ? mi.szDevice : null;
    }

    // ---- vignette overlay

    static void ShowVignette(IntPtr hwnd, int strength)
    {
        if (!GetClientRect(hwnd, out var rc)) return;
        var topLeft = new POINT { X = 0, Y = 0 };
        if (!ClientToScreen(hwnd, ref topLeft)) return;

        _overlay ??= new VignetteWindow();
        _overlay.Strength = strength;
        if (!_overlay.IsVisible) _overlay.Show();
        _overlay.Cover(topLeft.X, topLeft.Y, rc.Right - rc.Left, rc.Bottom - rc.Top);
    }

    sealed class VignetteWindow : Window
    {
        readonly GradientStop _edge = new(Color.FromArgb(0, 0, 0, 0), 1);
        IntPtr _hwnd;

        public VignetteWindow()
        {
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            Topmost = true;
            ShowInTaskbar = false;
            ShowActivated = false;
            Focusable = false;
            IsHitTestVisible = false;
            ResizeMode = ResizeMode.NoResize;
            Left = -32000; Top = -32000; Width = 1; Height = 1;

            var brush = new RadialGradientBrush { RadiusX = 0.71, RadiusY = 0.71 };
            brush.GradientStops.Add(new GradientStop(Color.FromArgb(0, 0, 0, 0), 0.5));
            brush.GradientStops.Add(_edge);
            Content = new Border { Background = brush };

            SourceInitialized += (_, _) =>
            {
                _hwnd = new WindowInteropHelper(this).Handle;
                // click-through, never takes focus, not in Alt+Tab
                const int exStyle = -20;
                SetWindowLong(_hwnd, exStyle, GetWindowLong(_hwnd, exStyle) | 0x20 | 0x80000 | 0x80 | 0x08000000);
            };
        }

        public int Strength
        {
            set => _edge.Color = Color.FromArgb((byte)(Math.Clamp(value, 0, 100) * 255 / 100), 0, 0, 0);
        }

        public void Cover(int x, int y, int w, int h)
        {
            if (_hwnd == IntPtr.Zero || w <= 0 || h <= 0) return;
            SetWindowPos(_hwnd, new IntPtr(-1) /* topmost */, x, y, w, h, 0x10 /* no activate */ | 0x40 /* show */);
        }
    }

    // ================================================================ Win32

    [StructLayout(LayoutKind.Sequential)] struct RECT { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] struct POINT { public int X, Y; }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct MONITORINFOEX
    {
        public int cbSize;
        public RECT rcMonitor, rcWork;
        public uint dwFlags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string szDevice;
    }

    [DllImport("gdi32.dll")] static extern bool SetDeviceGammaRamp(IntPtr hdc, [In] ushort[] ramp);
    [DllImport("gdi32.dll")] static extern bool GetDeviceGammaRamp(IntPtr hdc, [Out] ushort[] ramp);
    [DllImport("gdi32.dll", CharSet = CharSet.Unicode)] static extern IntPtr CreateDC(string? driver, string device, string? output, IntPtr init);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr hdc);
    [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint flags);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool GetMonitorInfo(IntPtr monitor, ref MONITORINFOEX info);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr hwnd);
    [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr hwnd, out RECT rect);
    [DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr hwnd, ref POINT point);
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr hwnd, int index);
    [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr hwnd, int index, int value);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
}
