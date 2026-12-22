using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using Microsoft.Win32;

namespace FastStrap;

/// What this PC has, read from Windows (no extra packages, nothing sent anywhere).
public static class PcInfo
{
    public record Info(string Gpu, long VramMb, long RamGb, bool Integrated);

    public static Info Read()
    {
        string gpu = ""; long vram = 0;
        try
        {
            // display adapters: HKLM\SYSTEM\CurrentControlSet\Control\Class\{4d36e968-...}\0000, 0001, ...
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

    /// "Performance", "Balanced" or "Best".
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
}

/// Shown once on first start (after the language): suggests graphics settings that fit this PC.
public sealed class RecommendWindow : Window
{
    readonly Settings _s;
    string _pick;

    /// Applies one of the presets to the settings (graphics only; nothing else changes).
    public static void ApplyPreset(Settings s, string preset)
    {
        s.Renderer = "Default";
        s.RemoveGrass = false;
        s.GraySky = false;
        switch (preset)
        {
            case "Performance":
                s.Msaa = 0; s.TextureQuality = 1; s.ModelDetail = "Low"; s.QualityLevel = 3; s.DisableGrassMotion = true; break;
            case "Balanced":
                s.Msaa = 0; s.TextureQuality = 2; s.ModelDetail = "Balanced"; s.QualityLevel = 6; s.DisableGrassMotion = false; break;
            case "Best":
                s.Msaa = 8; s.TextureQuality = 3; s.ModelDetail = "High"; s.QualityLevel = 10; s.DisableGrassMotion = false; break;
        }
    }

    /// true when the graphics settings were never touched (so a suggestion can't overwrite someone's own setup).
    public static bool GraphicsUntouched(Settings s) =>
        s.Renderer == "Default" && s.Msaa == 0 && s.TextureQuality == -1 && s.ModelDetail == "Default"
        && s.QualityLevel == 0 && !s.RemoveGrass && !s.DisableGrassMotion && !s.GraySky;

    public RecommendWindow(Settings s)
    {
        _s = s;
        var pc = PcInfo.Read();
        _pick = PcInfo.Suggest(pc);

        Title = "FastStrap";
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ResizeMode = ResizeMode.NoResize;
        SizeToContent = SizeToContent.WidthAndHeight;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        FontFamily = new FontFamily("Segoe UI");
        FontSize = 14;
        SetResourceReference(TextElement.ForegroundProperty, "Fg");

        var title = new TextBlock { Text = T("Recommended settings"), FontSize = 22, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center };
        var specs = pc.RamGb > 0 ? F("{0}, {1} GB RAM", pc.Gpu, pc.RamGb) : pc.Gpu;
        var sub = new TextBlock
        {
            Text = F("We checked your PC: {0}. This is what we'd suggest.", specs),
            FontSize = 12, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 18)
        };
        sub.SetResourceReference(TextBlock.ForegroundProperty, "Sub");

        var list = new StackPanel();
        foreach (var (key, name, desc) in new[]
        {
            ("Performance", "Performance", "Most FPS. Simpler graphics, good for laptops and older PCs."),
            ("Balanced", "Balanced", "Smooth FPS with good-looking graphics."),
            ("Best", "Best visuals", "Highest quality Roblox allows. Needs a strong graphics card."),
        })
        {
            var head = new StackPanel { Orientation = Orientation.Horizontal };
            head.Children.Add(new TextBlock { Text = T(name), FontWeight = FontWeights.SemiBold });
            if (key == _pick)
            {
                var tag = new Border { CornerRadius = new CornerRadius(4), Padding = new Thickness(6, 1, 6, 1), Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
                tag.SetResourceReference(Border.BackgroundProperty, "Accent");
                tag.Child = new TextBlock { Text = T("Recommended"), FontSize = 11, Foreground = Brushes.White };
                head.Children.Add(tag);
            }
            var d = new TextBlock { Text = T(desc), FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 3, 0, 0) };
            d.SetResourceReference(TextBlock.ForegroundProperty, "Sub");
            var content = new StackPanel(); content.Children.Add(head); content.Children.Add(d);

            var rb = new RadioButton
            {
                Content = content, GroupName = "firstPreset", IsChecked = key == _pick,
                HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Left,
                Padding = new Thickness(16, 10, 16, 10), FocusVisualStyle = null
            };
            rb.SetResourceReference(StyleProperty, "Seg");
            rb.Margin = new Thickness(0, 0, 0, 6);
            rb.Checked += (_, _) => _pick = key;
            list.Children.Add(rb);
        }

        var apply = new Button { Content = T("Apply"), IsDefault = true, HorizontalAlignment = HorizontalAlignment.Stretch };
        apply.SetResourceReference(StyleProperty, "AccentBtn");
        apply.Margin = new Thickness(0, 12, 0, 0);
        apply.Click += (_, _) => { ApplyPreset(_s, _pick); Done(); };

        var skip = new TextBlock
        {
            Text = T("Keep Roblox's defaults"), Cursor = Cursors.Hand, HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 12, 0, 0), FontSize = 12
        };
        skip.SetResourceReference(TextBlock.ForegroundProperty, "Sub");
        skip.MouseLeftButtonUp += (_, _) => Done();

        var later = new TextBlock
        {
            Text = T("You can change all of this later in Settings > Graphics."),
            FontSize = 11, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0)
        };
        later.SetResourceReference(TextBlock.ForegroundProperty, "Sub");

        var body = new StackPanel { Margin = new Thickness(30, 28, 30, 22), Width = 340 };
        body.Children.Add(title); body.Children.Add(sub); body.Children.Add(list);
        body.Children.Add(apply); body.Children.Add(skip); body.Children.Add(later);

        var card = new Border
        {
            CornerRadius = new CornerRadius(14), BorderThickness = new Thickness(1), Child = body, Margin = new Thickness(24),
            Effect = new DropShadowEffect { BlurRadius = 28, ShadowDepth = 6, Opacity = 0.45, Color = Colors.Black, Direction = 270 }
        };
        card.SetResourceReference(Border.BackgroundProperty, "Bg");
        card.SetResourceReference(Border.BorderBrushProperty, "Stroke");
        card.MouseLeftButtonDown += (_, e) => { if (e.ButtonState == MouseButtonState.Pressed) DragMove(); };
        Content = card;

        Opacity = 0;
        Loaded += (_, _) => BeginAnimation(OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(200)));
        Closing += (_, _) => Save();   // Alt+F4 counts as "keep defaults"; it isn't asked again
    }

    bool _saved;
    void Save()
    {
        if (_saved) return;
        _saved = true;
        _s.RecommendedShown = true;
        _s.Save();
    }

    void Done() { Save(); Close(); }
}
