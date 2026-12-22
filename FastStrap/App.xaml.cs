using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace FastStrap;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        DispatcherUnhandledException += (_, ev) => { Report(ev.Exception); ev.Handled = true; };
        AppDomain.CurrentDomain.UnhandledException += (_, ev) => Report(ev.ExceptionObject as Exception);

        // We decide when to exit: FastStrap may need to stay in the background until Roblox closes.
        ShutdownMode = ShutdownMode.OnExplicitShutdown;

        var settings = Settings.Load();
        Loc.Load(settings.Language);   // before any window is built
        Updater.CleanUp();
        Optimizer.RecoverAfterCrash();
        Filters.RecoverAfterCrash();
        Bootstrapper.RefreshProtocolPath();
        Theme.Apply(settings);

        // Started by the browser: roblox-player:1+launchmode:play+gameinfo:...
        var uri = e.Args.FirstOrDefault(a => a.StartsWith("roblox", StringComparison.OrdinalIgnoreCase));
        // --launch: restarted by an update while launching Roblox from the home screen
        bool launch = e.Args.Contains("--launch");

        // First start: pick a language before anything else (not when joining a game from the browser)
        if (!settings.LanguageChosen && uri == null && !launch)
            new LanguageWindow(settings).ShowDialog();

        // Then, once: graphics settings that fit this PC. Never over someone's own setup.
        if (!settings.RecommendedShown && uri == null && !launch)
        {
            if (RecommendWindow.GraphicsUntouched(settings)) new RecommendWindow(settings).ShowDialog();
            else { settings.RecommendedShown = true; settings.Save(); }
        }

        Window w = uri != null || launch ? new LaunchWindow(settings, uri, standalone: true) : new HomeWindow(settings);
        MainWindow = w;
        w.Show();

        if (e.Args.Contains("--updated"))
            Toast.Show(T("FastStrap updated"), F("You're now on version {0}.", Updater.CurrentVersionText));
    }

    /// Exits once any "while playing" optimizations have been undone (that waits for Roblox to close).
    public static async void Quit()
    {
        try { await Task.WhenAll(Optimizer.Session, Filters.Session, GameWatcher.Session); } catch { }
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

    /// Dark | Light | AMOLED. Older settings files only have the AMOLED switch.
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

        // pick a colour per mode: dark, light, AMOLED
        string C(string dark, string lightHex, string black) => light ? lightHex : amoled ? black : dark;

        var bgColor = C("#202020", "#F3F3F3", "#000000");
        var image = LoadBackground(s.BackgroundImage);
        if (image != null)
        {
            // dark modes darken the picture, light mode lightens it, so text stays readable
            var b = WithDim(image, s.BackgroundDim, (Color)ColorConverter.ConvertFromString(bgColor), light);
            Application.Current.Resources["Bg"] = b;
        }
        else Set("Bg", bgColor);

        // with a picture behind them, panels and cards become a little see-through
        string P(string hex, string alpha) => image != null ? "#" + alpha + hex[1..] : hex;
        Set("Side", P(C("#1B1B1B", "#EBEBEB", "#0A0A0A"), "C8"));
        Set("Card", P(C("#2B2B2B", "#FFFFFF", "#141414"), "D0"));
        Set("CardHover", P(C("#333333", "#F5F5F5", "#1E1E1E"), "E0"));
        Set("Stroke", C("#383838", "#DCDCDC", "#2A2A2A"));
        Set("ButtonBg", C("#333333", "#E3E3E3", "#1E1E1E"));
        Set("Control", C("#363636", "#FFFFFF", "#1C1C1C"));
        Set("NavHover", P(C("#262626", "#E2E2E2", "#141414"), "D0"));
        Set("NavChecked", P(C("#2D2D2D", "#D9D9D9", "#1A1A1A"), "E0"));
        Set("Fg", light ? "#1A1A1A" : "#FFFFFF");
        Set("Sub", light ? "#5C5C5C" : "#A8A8A8");
        Set("SwitchThumb", light ? "#6E6E6E" : "#CFCFCF");

        _darkTitle = !light;
        foreach (Window w in Application.Current.Windows) SetTitleBar(w);
    }

    // ---- custom background

    static readonly string[] ImageTypes = { ".png", ".jpg", ".jpeg", ".bmp", ".gif" };
    public static string ImageFilter => T("Images") + " (*.png;*.jpg;*.jpeg;*.bmp;*.gif)|*.png;*.jpg;*.jpeg;*.bmp;*.gif";

    static string? _cachedKey;
    static BitmapSource? _cached;

    /// Loads the picture (null if empty, missing or not an image). Cached, so changing the accent is instant.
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
            bmp.CacheOption = BitmapCacheOption.OnLoad;     // read it all now, so the file isn't kept locked
            bmp.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
            bmp.DecodePixelWidth = 1920;                    // plenty for a window, keeps memory low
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

    /// On Save: keeps FastStrap's own copy of the picture (so moving or deleting the original
    /// doesn't break it) and removes old copies. Returns the path to store in the settings.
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
                    keep = chosen; // already our copy
                else
                {
                    var ext = Path.GetExtension(chosen).ToLowerInvariant();
                    if (Array.IndexOf(ImageTypes, ext) < 0) ext = ".png";
                    // new name each time, so the old file is never in use while it's replaced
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

    // Brushes used inside styles get frozen by WPF, so changing their Color throws.
    // Instead, put a new brush under the same key; every {DynamicResource} picks it up.
    static void Set(string key, string hex)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        brush.Freeze();
        Application.Current.Resources[key] = brush;
    }
}
