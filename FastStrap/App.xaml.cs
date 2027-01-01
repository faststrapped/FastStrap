using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace FastStrap;

public partial class App : Application
{
    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        DispatcherUnhandledException += (_, ev) => { Report(ev.Exception); ev.Handled = true; };
        AppDomain.CurrentDomain.UnhandledException += (_, ev) => Report(ev.ExceptionObject as Exception);

        ShutdownMode = ShutdownMode.OnExplicitShutdown;

        var settings = Settings.Load();
        Loc.Load(settings.Language);
        Updater.CleanUp();
        Optimizer.RecoverAfterCrash();
        Filters.RecoverAfterCrash();
        Bootstrapper.RefreshProtocolPath();
        if (settings.HandleRobloxLinks) Bootstrapper.ClaimProtocols();
        Theme.Apply(settings);

        var uri = e.Args.FirstOrDefault(a => a.StartsWith("roblox", StringComparison.OrdinalIgnoreCase));
        bool launch = e.Args.Contains("--launch");

        if (uri == null && !launch && !TakeSingleInstance(e.Args.Contains("--updated") || e.Args.Contains("--restart")))
        {
            Current.Shutdown();
            return;
        }

        if (!settings.LanguageChosen && uri == null && !launch)
            new LanguageWindow(settings).ShowDialog();

        if (uri == null && !launch && settings.AutoUpdate && !e.Args.Contains("--updated") && !e.Args.Contains("--restart"))
        {
            var rel = await Updater.CheckAsync(2500);
            if (rel != null)
            {
                var updater = new UpdateWindow(rel);
                updater.ShowDialog();
                if (updater.Updated)
                {
                    Current.Shutdown();
                    return;
                }
            }
        }

        Shortcuts.EnsureOnFirstRun(settings);
        if (settings.CleanOldLogs) _ = History.CleanOldLogsAsync();
        if (uri == null && !launch)
        {
            var snapshot = settings.Clone();
            _ = Task.Run(() => { try { snapshot.ApplyAll(Bootstrapper.NewestInstalled()); } catch { } });
            _ = Skies.SyncAsync(settings.SkyChoice);
            _ = Mods.SyncAsync(settings);
        }

        Window w = uri != null || launch ? new LaunchWindow(settings, uri, standalone: true) : new HomeWindow(settings);
        MainWindow = w;
        w.Show();

        if (e.Args.Contains("--updated"))
            Toast.Show(T("FastStrap updated"), F("You're now on version {0}.", Updater.CurrentVersionText));
    }

    const string InstanceName = @"Local\FastStrap.Home";
    static System.Threading.Mutex? _instance;
    static System.Threading.EventWaitHandle? _showSignal;

    static bool TakeSingleInstance(bool justUpdated)
    {
        _showSignal = new System.Threading.EventWaitHandle(false, System.Threading.EventResetMode.AutoReset, InstanceName + ".Show");
        _instance = new System.Threading.Mutex(false, InstanceName);
        bool owned;
        try { owned = _instance.WaitOne(justUpdated ? 8000 : 0); }
        catch (System.Threading.AbandonedMutexException) { owned = true; }
        if (!owned)
        {
            _showSignal.Set();
            return false;
        }
        var listener = new System.Threading.Thread(() =>
        {
            while (true)
            {
                _showSignal.WaitOne();
                Current?.Dispatcher.BeginInvoke(BringHomeToFront);
            }
        }) { IsBackground = true };
        listener.Start();
        return true;
    }

    static void BringHomeToFront()
    {
        var busy = Current.Windows.OfType<LaunchWindow>().FirstOrDefault(w => w.IsVisible);
        if (busy != null)
        {
            if (busy.WindowState == WindowState.Minimized) busy.WindowState = WindowState.Normal;
            busy.Activate();
            return;
        }
        var home = Current.Windows.OfType<HomeWindow>().FirstOrDefault();
        if (home == null)
        {
            home = new HomeWindow(Settings.Load());
            Current.MainWindow ??= home;
        }
        if (!home.IsVisible) home.Show();
        if (home.WindowState == WindowState.Minimized) home.WindowState = WindowState.Normal;
        home.Activate();
        home.Topmost = true;
        home.Topmost = false;
        home.Focus();
    }

    public static async void Quit()
    {
        try { await Task.WhenAll(Optimizer.Session, Filters.Session, GameWatcher.Session, AfkWarning.Session, PlayHelpers.Session); } catch { }
        Tray.Hide();
        Current.Shutdown();
    }

    static void Report(Exception? ex)
    {
        var text = ex?.ToString() ?? "Unknown error";
        try
        {
            Directory.CreateDirectory(Bootstrapper.Root);
            File.WriteAllText(Path.Combine(Bootstrapper.Root, "crash.log"), text);
        }
        catch { }
        MessageBox.Show(text, T("FastStrap crashed"));
    }
}

static class Theme
{
    public static readonly string[] AccentNames = { "Blue", "Purple", "Green", "Red", "Orange", "Pink" };
    static readonly string[] AccentHex = { "#3AA0FF", "#A66BFF", "#3DD68C", "#FF5D5D", "#FFA23A", "#FF6BB5" };

    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

    public static readonly string[] Modes = { "Dark", "Light", "AMOLED" };

    public static string ModeOf(Settings s) =>
        Array.IndexOf(Modes, s.ThemeMode) >= 0 ? s.ThemeMode : s.Amoled ? "AMOLED" : "Dark";

    static bool _darkTitle = true;

    public static void DarkTitleBar(Window w)
    {
        w.SourceInitialized += (_, _) => SetTitleBar(w);
    }

    static void SetTitleBar(Window w)
    {
        var handle = new WindowInteropHelper(w).Handle;
        if (handle == IntPtr.Zero) return;
        int on = _darkTitle ? 1 : 0;
        DwmSetWindowAttribute(handle, 20, ref on, sizeof(int));
    }

    public static void Apply(Settings s)
    {
        var mode = ModeOf(s);
        bool amoled = mode == "AMOLED", light = mode == "Light";
        int i = Array.IndexOf(AccentNames, s.Accent);
        Set("Accent", AccentHex[i < 0 ? 0 : i]);

        string C(string dark, string lightHex, string black) => light ? lightHex : amoled ? black : dark;

        var bgColor = C("#202020", "#F3F3F3", "#000000");
        var image = LoadBackground(s.BackgroundImage);
        if (image != null)
        {
            var b = WithDim(image, s.BackgroundDim, (Color)ColorConverter.ConvertFromString(bgColor), light);
            Application.Current.Resources["Bg"] = b;
        }
        else Set("Bg", bgColor);

        string P(string hex, string alpha) => image != null ? "#" + alpha + hex[1..] : hex;
        Set("Side", P(C("#202020", "#F3F3F3", "#000000"), "B0"));
        Set("Card", P(C("#2B2B2B", "#FBFBFB", "#121212"), "D8"));
        Set("CardHover", P(C("#323232", "#F5F5F5", "#1A1A1A"), "E0"));
        Set("CardLine", C("#232323", "#EAEAEA", "#0A0A0A"));
        Set("Stroke", C("#3D3D3D", "#D5D5D5", "#2A2A2A"));
        Set("ButtonBg", P(C("#2D2D2D", "#FDFDFD", "#1A1A1A"), "E0"));
        Set("Control", C("#2D2D2D", "#FFFFFF", "#161616"));
        Set("NavHover", P(C("#2A2A2A", "#EAEAEA", "#141414"), "D0"));
        Set("NavChecked", P(C("#2D2D2D", "#E5E5E5", "#1C1C1C"), "E0"));
        Set("Footer", P(C("#1C1C1C", "#EEEEEE", "#080808"), "E0"));
        Set("Fg", light ? "#1A1A1A" : "#FFFFFF");
        Set("Sub", light ? "#5C5C5C" : "#A0A0A0");
        Set("SwitchThumb", light ? "#5C5C5C" : "#CFCFCF");

        var res = Application.Current.Resources;
        res["SolidBg"] = res["Bg"];
        res["Menu"] = res["Card"];

        res["Rim"] = res["Stroke"];
        res["CardRadius"] = new CornerRadius(6);
        res["BtnRadius"] = new CornerRadius(4);

        _darkTitle = !light;
        foreach (Window w in Application.Current.Windows) SetTitleBar(w);
    }

    static readonly string[] ImageTypes = { ".png", ".jpg", ".jpeg", ".bmp", ".gif" };
    public static string ImageFilter => T("Images") + " (*.png;*.jpg;*.jpeg;*.bmp;*.gif)|*.png;*.jpg;*.jpeg;*.bmp;*.gif";

    static string? _cachedKey;
    static BitmapSource? _cached;

    public static BitmapSource? LoadBackground(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return null;
        var key = path + "|" + File.GetLastWriteTimeUtc(path).Ticks;
        if (key == _cachedKey) return _cached;
        try
        {
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.UriSource = new Uri(path);
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
            bmp.DecodePixelWidth = 1920;
            bmp.EndInit();
            bmp.Freeze();
            _cachedKey = key; _cached = bmp;
            return bmp;
        }
        catch { return null; }
    }

    static Brush WithDim(BitmapSource img, int dimPercent, Color behind, bool light)
    {
        var rect = new Rect(0, 0, img.PixelWidth, img.PixelHeight);
        var g = new DrawingGroup();
        g.Children.Add(new GeometryDrawing(new SolidColorBrush(behind), null, new RectangleGeometry(rect)));
        g.Children.Add(new ImageDrawing(img, rect));
        var dim = (byte)(Math.Clamp(dimPercent, 0, 85) * 255 / 100);
        byte shade = light ? (byte)255 : (byte)0;
        g.Children.Add(new GeometryDrawing(new SolidColorBrush(Color.FromArgb(dim, shade, shade, shade)), null, new RectangleGeometry(rect)));
        var brush = new DrawingBrush(g) { Stretch = Stretch.UniformToFill };
        brush.Freeze();
        return brush;
    }

    static string BackgroundBase => Path.Combine(Bootstrapper.Root, "background");

    public static string StoreBackground(string chosen)
    {
        try
        {
            Directory.CreateDirectory(Bootstrapper.Root);
            string? keep = null;
            if (!string.IsNullOrWhiteSpace(chosen) && File.Exists(chosen))
            {
                if (Path.GetDirectoryName(Path.GetFullPath(chosen))!.Equals(Path.GetFullPath(Bootstrapper.Root), StringComparison.OrdinalIgnoreCase)
                    && Path.GetFileNameWithoutExtension(chosen).StartsWith("background", StringComparison.OrdinalIgnoreCase))
                    keep = chosen;
                else
                {
                    var ext = Path.GetExtension(chosen).ToLowerInvariant();
                    if (Array.IndexOf(ImageTypes, ext) < 0) ext = ".png";
                    keep = $"{BackgroundBase}-{DateTime.UtcNow.Ticks}{ext}";
                    File.Copy(chosen, keep, true);
                }
            }
            foreach (var f in Directory.GetFiles(Bootstrapper.Root, "background*"))
                if (keep == null || !f.Equals(keep, StringComparison.OrdinalIgnoreCase))
                    try { File.Delete(f); } catch { }
            return keep ?? "";
        }
        catch { return chosen; }
    }

    static void Set(string key, string hex)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        brush.Freeze();
        Application.Current.Resources[key] = brush;
    }
}
