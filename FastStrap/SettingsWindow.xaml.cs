using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace FastStrap;

public partial class SettingsWindow : Window
{
    readonly Settings _orig;   // the real settings
    readonly Settings _w;      // working copy, only saved when you press Save
    readonly Dictionary<string, UIElement> _pages = new();
    public bool LaunchRequested { get; private set; }

    public SettingsWindow(Settings s)
    {
        _orig = s;
        _w = s.Clone();
        InitializeComponent();
        Theme.DarkTitleBar(this);

        _gameMode = Optimizer.GameMode;
        _noRecording = Optimizer.GameRecordingOff;
        BuildPages("Graphics");

        SaveBtn.Click += (_, _) => Save();
        SaveLaunchBtn.Click += (_, _) => { if (Save()) { LaunchRequested = true; Close(); } };
        CloseBtn.Click += (_, _) => Close();

        // Close button or the window's X: ask before throwing away changes
        Closing += (_, e) =>
        {
            if (_skipPrompt || !HasUnsavedChanges()) return;
            var r = MessageBox.Show(this, T("You have unsaved changes. Save them before closing?"), "FastStrap",
                MessageBoxButton.YesNoCancel, MessageBoxImage.Question);
            if (r == MessageBoxResult.Cancel) e.Cancel = true;
            else if (r == MessageBoxResult.Yes) Save();
        };

        // Appearance changes preview live; if the window closes without saving, undo the preview.
        Closed += (_, _) => Theme.Apply(_orig);
    }

    // Windows settings shown on the Optimization page (live Windows values, written on Save)
    bool _gameMode, _noRecording;
    bool _skipPrompt;

    bool HasUnsavedChanges() =>
        System.Text.Json.JsonSerializer.Serialize(_w) != System.Text.Json.JsonSerializer.Serialize(_orig) ||
        _gameMode != Optimizer.GameMode || _noRecording != Optimizer.GameRecordingOff;

    // Builds (or rebuilds, after a preset changes values) every page and selects one.
    void BuildPages(string select)
    {
        PageHost.Children.Clear();
        NavPanel.Children.Clear();
        _pages.Clear();
        _nav.Clear();

        BuildGraphics();
        BuildPerformance();
        BuildOptimization();
        BuildFilters();
        BuildProfiles();
        BuildIntegrations();
        BuildBehavior();
        BuildDeployment();
        BuildAppearance();
        BuildFlags();
        BuildTools();
        BuildAbout();

        if (_nav.TryGetValue(select, out var rb)) rb.IsChecked = true;
    }

    readonly Dictionary<string, RadioButton> _nav = new();

    // ---------------------------------------------------------------- pages

    void BuildGraphics()
    {
        var note = new Border
        {
            Style = (Style)FindResource("CardBox"),
            Child = new TextBlock
            {
                Text = T("Since September 2025 Roblox only accepts a short list of settings and silently ignores the rest. Everything on this page is on that list. Changes apply the next time Roblox starts."),
                Style = (Style)FindResource("SubText")
            }
        };
        var best = new Button { Content = T("Apply"), Style = (Style)FindResource("AccentBtn") };
        best.Click += (_, _) =>
        {
            _w.Renderer = "Default";
            _w.Msaa = 8;
            _w.TextureQuality = 3;
            _w.ModelDetail = "High";
            _w.QualityLevel = 10;
            _w.RemoveGrass = false;
            _w.DisableGrassMotion = false;
            _w.GraySky = false;
            BuildPages("Graphics");
            StatusText.Text = T("Best visuals set. Press Save to keep it.");
        };

        var recommend = new Button { Content = T("Check my PC"), Style = (Style)FindResource("Btn") };
        recommend.Click += (_, _) =>
        {
            var pc = PcInfo.Read();
            var pick = PcInfo.Suggest(pc);
            RecommendWindow.ApplyPreset(_w, pick);
            BuildPages("Graphics");
            var name = pick switch { "Performance" => T("Performance"), "Best" => T("Best visuals"), _ => T("Balanced") };
            StatusText.Text = F("{0} set for {1}. Press Save to keep it.", name, pc.Gpu);
        };

        AddPage("Graphics", "\uE7F4", "Graphics", "Change how Roblox renders.", note,
            Row("Recommended for this PC", "Checks your graphics card and memory, then picks settings that fit.", recommend),
            Row("Best visuals preset", "Highest quality Roblox allows: graphics level 10, 8x anti-aliasing, high textures, full model detail. Needs a strong PC. How realistic a game looks still depends on how its creator built it.", best),
            Row("Renderer", "If the game crashes or looks wrong, set this back to Default.",
                StrChoice(new[] { "Default", "D3D11", "Vulkan", "OpenGL" }, () => _w.Renderer, v => _w.Renderer = v)),
            Row("Anti-aliasing (MSAA)", "Smoother edges at the cost of performance.",
                Choice(new[] { "Default", "2x", "4x", "8x" },
                    () => _w.Msaa switch { 2 => 1, 4 => 2, 8 => 3, _ => 0 },
                    i => _w.Msaa = new[] { 0, 2, 4, 8 }[i])),
            Row("Texture quality", "Lower quality uses less video memory.",
                Choice(new[] { "Default", "Lowest", "Low", "Medium", "High" },
                    () => _w.TextureQuality + 1, i => _w.TextureQuality = i - 1)),
            Row("Model detail distance", "Lower shows simpler models far away, for more FPS.",
                StrChoice(new[] { "Default", "Low", "Balanced", "High" }, () => _w.ModelDetail, v => _w.ModelDetail = v)),
            Row("Graphics quality level", "Roblox's own 1 to 10 graphics slider. Unchanged leaves your setting alone.", QualitySlider()),
            Row("Remove grass", "Hides terrain grass.",
                Toggle(() => _w.RemoveGrass, v => _w.RemoveGrass = v)),
            Row("Disable grass animation", "Stops grass swaying.",
                Toggle(() => _w.DisableGrassMotion, v => _w.DisableGrassMotion = v)),
            Row("Plain gray sky", "Replaces the sky with solid gray and removes stars.",
                Toggle(() => _w.GraySky, v => _w.GraySky = v)));
    }

    void BuildPerformance()
    {
        var box = new TextBox
        {
            Style = (Style)FindResource("Input"), Width = 90, Text = _w.FpsCap > 0 ? _w.FpsCap.ToString() : "",
            VerticalAlignment = VerticalAlignment.Center, HorizontalContentAlignment = HorizontalAlignment.Center
        };
        box.PreviewTextInput += (_, e) => e.Handled = !e.Text.All(char.IsDigit);
        box.TextChanged += (_, _) =>
        {
            if (box.Text.Length == 0) _w.FpsCap = 0;
            else if (int.TryParse(box.Text, out var v)) _w.FpsCap = Math.Clamp(v, 0, 9999);
        };
        box.LostFocus += (_, _) => box.Text = _w.FpsCap > 0 ? _w.FpsCap.ToString() : "";

        var fps = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        fps.Children.Add(box);
        foreach (var (label, value) in new[] { ("Unchanged", 0), ("60", 60), ("144", 144), ("240", 240), ("360", 360) })
        {
            var b = new Button { Content = T(label), Style = (Style)FindResource("Btn") };
            int v = value;
            b.Click += (_, _) => box.Text = v > 0 ? v.ToString() : "";
            fps.Children.Add(b);
        }

        AddPage("Performance", "\uE9D9", "Performance", "Frame rate and window behaviour.",
            Row("FPS cap", "Set through Roblox's own settings file. Leave empty to keep your current Roblox setting.", fps),
            Row("Disable DPI scaling", "Fixes blurry or oversized Roblox on high-DPI screens.",
                Toggle(() => _w.DisableDpiScaling, v => _w.DisableDpiScaling = v)),
            Row("Alt+Enter fullscreen fix", "Same fix Bloxstrap applies for flicker when toggling fullscreen.",
                Toggle(() => _w.FixAltEnter, v => _w.FixAltEnter = v)));
    }

    void BuildOptimization()
    {
        var warn = new Border
        {
            Style = (Style)FindResource("CardBox"),
            BorderBrush = new SolidColorBrush(Color.FromRgb(0xFF, 0x9F, 0x1A)),
            Child = new TextBlock
            {
                Style = (Style)FindResource("SubText"),
                Text = T("Use at own risk. These options change how Windows runs Roblox and your other apps. " +
                         "They don't modify Roblox, its files or its memory, and add no flags outside Roblox's allowed list. " +
                         "Gains are usually small and depend on your PC. If anything feels off, turn the option off again.")
            }
        };

        AddPage("Optimization", "\uE945", "Optimization", "Small performance boosts from the Windows side.", true, warn,
            Section("Roblox"),
            Row("Roblox priority", "Above normal lets Roblox use the CPU first when other apps compete. High can make other apps, and sometimes sound, stutter.",
                Choice(new[] { "Normal", "Above normal", "High" },
                    () => Math.Max(0, Array.IndexOf(PriorityValues, _w.RobloxPriority)),
                    i => _w.RobloxPriority = PriorityValues[i])),
            Row("Stop Windows from throttling Roblox", "Turns off Windows power saving (EcoQoS) for Roblox, so it isn't slowed down. Helps most on laptops.",
                Toggle(() => _w.NoPowerThrottling, v => _w.NoPowerThrottling = v)),
            Row("Use the high-performance graphics card", "On laptops with two graphics chips, Roblox uses the faster one. Does nothing on PCs with one.",
                Toggle(() => _w.HighPerfGpu, v => _w.HighPerfGpu = v)),

            Section("While playing"),
            Row("High performance power plan", "Switches Windows to the High performance plan while Roblox runs and back when it closes. Uses more power. Some laptops don't have this plan.",
                Toggle(() => _w.PowerPlanWhilePlaying, v => _w.PowerPlanWhilePlaying = v)),
            Row("Lower background apps", "Gives your other apps lower CPU priority while Roblox runs, and puts them back when it closes. Windows, Discord and OBS are left alone.",
                Toggle(() => _w.LowerBackgroundApps, v => _w.LowerBackgroundApps = v)),
            new TextBlock
            {
                Style = (Style)FindResource("SubText"), Margin = new Thickness(4, 0, 0, 8),
                Text = T("With either of these on, FastStrap stays running in the background until Roblox closes, so it can undo the change.")
            },

            Section("Windows settings"),
            Row("Windows Game Mode", "Windows holds back background work like updates while you play. Changes the Windows setting itself.",
                Toggle(() => _gameMode, v => _gameMode = v)),
            Row("Turn off Game Bar recording", "Stops Windows' background game capture (Game DVR), which can cost FPS. Win+Alt+R clips won't work while this is on. Changes the Windows setting itself.",
                Toggle(() => _noRecording, v => _noRecording = v)));
    }

    void BuildFilters()
    {
        bool syncing = false;
        var presetButtons = new Dictionary<string, RadioButton>();
        var sliders = new List<(Slider slider, Func<Filters.Look, int> pick)>();
        var after = new Image { Width = 240, Height = 135, Stretch = Stretch.Fill };

        // makes sliders + preview match the current preset (or custom values)
        void ShowLook()
        {
            var look = Filters.CurrentLook(_w);
            syncing = true;
            foreach (var (slider, pick) in sliders) slider.Value = pick(look);
            syncing = false;
            after.Source = Filters.Sample(_w.FilterPreset == "Off" ? null : look);
        }

        // switching to Custom starts from whatever was showing, so nothing jumps
        void SeedCustom()
        {
            var look = Filters.CurrentLook(_w);
            _w.FilterContrast = look.Contrast; _w.FilterWarmth = look.Warmth;
            _w.FilterBrightness = look.Brightness; _w.FilterVignette = look.Vignette;
        }

        var presets = new WrapPanel();
        foreach (var name in Filters.Presets)
        {
            var rb = new RadioButton
            {
                Content = T(name), GroupName = "filterPreset", Style = (Style)FindResource("Seg"),
                IsChecked = _w.FilterPreset == name, Margin = new Thickness(0, 0, 6, 6)
            };
            rb.Checked += (_, _) =>
            {
                if (syncing) return;
                if (name == "Custom") SeedCustom();
                _w.FilterPreset = name;
                ShowLook();
            };
            presetButtons[name] = rb;
            presets.Children.Add(rb);
        }

        FrameworkElement FilterSlider(int min, int max, bool percent, Func<Filters.Look, int> pick, Action<int> set)
        {
            var label = new TextBlock { Width = 50, TextAlignment = TextAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
            var sl = new Slider
            {
                Minimum = min, Maximum = max, TickFrequency = 1, IsSnapToTickEnabled = true, Width = 200,
                VerticalAlignment = VerticalAlignment.Center,
                Value = pick(Filters.CurrentLook(_w))
            };
            string Fmt(int v) => percent ? $"{v}%" : v > 0 ? $"+{v}" : v.ToString();
            label.Text = Fmt((int)sl.Value);
            sl.ValueChanged += (_, _) =>
            {
                int v = (int)sl.Value;
                label.Text = Fmt(v);
                if (syncing) return;
                if (_w.FilterPreset != "Custom")
                {   // moving a slider makes your own look
                    SeedCustom();
                    _w.FilterPreset = "Custom";
                    syncing = true; presetButtons["Custom"].IsChecked = true; syncing = false;
                }
                set(v);
                ShowLook();
            };
            sliders.Add((sl, pick));
            var sp = new StackPanel { Orientation = Orientation.Horizontal };
            sp.Children.Add(sl);
            sp.Children.Add(label);
            return sp;
        }

        var info = new Border
        {
            Style = (Style)FindResource("CardBox"),
            BorderBrush = new SolidColorBrush(Color.FromRgb(0xFF, 0x9F, 0x1A)),
            Child = new TextBlock
            {
                Style = (Style)FindResource("SubText"),
                Text = T("Use at own risk. Filters work from outside Roblox: while Roblox is the window in front, FastStrap changes the colours " +
                         "of that screen and can lay a see-through dark edge (vignette) over the Roblox window. Switch to another window and your " +
                         "screen goes back to normal. Nothing is added to Roblox itself. This is colour grading, not DLSS: it can't add new lighting or detail.")
            }
        };

        var pickCard = new StackPanel();
        pickCard.Children.Add(new TextBlock { Text = T("Look"), Margin = new Thickness(0, 0, 0, 10) });
        pickCard.Children.Add(presets);

        var previews = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 0) };
        StackPanel Labeled(string text, Image img)
        {
            var sp = new StackPanel { Margin = new Thickness(0, 0, 16, 0) };
            sp.Children.Add(new TextBlock { Text = T(text), Style = (Style)FindResource("SubText"), Margin = new Thickness(0, 0, 0, 6) });
            sp.Children.Add(new Border { CornerRadius = new CornerRadius(4), ClipToBounds = true, Child = img });
            return sp;
        }
        previews.Children.Add(Labeled("Before", new Image { Width = 240, Height = 135, Stretch = Stretch.Fill, Source = Filters.Sample(null) }));
        previews.Children.Add(Labeled("After", after));
        pickCard.Children.Add(previews);

        var limits = new TextBlock
        {
            Style = (Style)FindResource("SubText"), Margin = new Thickness(4, 4, 0, 8),
            Text = T("Colours don't change while Windows HDR is on. The dark edge may not show in exclusive fullscreen. " +
                     "Night light and apps like f.lux can fight with the colour change. FastStrap stays in the background until Roblox closes, then puts your screen back.")
        };

        AddPage("Filters", "\uE722", "Filters", "Give Roblox a different look, applied from outside the game.", true, info,
            new Border { Style = (Style)FindResource("CardBox"), Child = pickCard },
            Row("Contrast", "Deeper shadows and brighter highlights.",
                FilterSlider(-20, 20, false, l => l.Contrast, v => _w.FilterContrast = v)),
            Row("Warmth", "Warmer (orange) or cooler (blue) colours.",
                FilterSlider(-20, 20, false, l => l.Warmth, v => _w.FilterWarmth = v)),
            Row("Brightness", "Lighter or darker overall.",
                FilterSlider(-20, 20, false, l => l.Brightness, v => _w.FilterBrightness = v)),
            Row("Vignette", "Darker edges around the Roblox window, like a camera lens.",
                FilterSlider(0, 60, true, l => l.Vignette, v => _w.FilterVignette = v)),
            limits);

        ShowLook();
    }

    void BuildProfiles()
    {
        var nameBox = new TextBox { Style = (Style)FindResource("Input"), Width = 200, VerticalAlignment = VerticalAlignment.Center };
        var saveAs = new Button { Content = T("Save as profile"), Style = (Style)FindResource("AccentBtn") };
        saveAs.Click += (_, _) =>
        {
            var name = Profiles.Clean(nameBox.Text);
            if (name.Length == 0) { MessageBox.Show(this, T("Type a name first (letters, numbers, spaces, - and _)."), "FastStrap"); return; }
            if (Profiles.Exists(name) &&
                MessageBox.Show(this, F("Replace the profile \"{0}\"?", name), "FastStrap", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
            Profiles.Save(name, _w);
            _w.ActiveProfile = name;
            BuildPages("Profiles");
            StatusText.Text = F("Profile \"{0}\" saved. Press Save to keep it as your current profile.", name);
        };
        var create = new StackPanel { Orientation = Orientation.Horizontal };
        create.Children.Add(nameBox);
        create.Children.Add(saveAs);

        var content = new List<UIElement>
        {
            Row("Save current settings as a profile",
                "Takes the settings on these pages as they are now: graphics, performance, optimization, filters and custom flags. Look and install settings aren't included.",
                create),
            Section("Your profiles"),
        };

        var names = Profiles.List();
        if (names.Length == 0)
            content.Add(new TextBlock
            {
                Style = (Style)FindResource("SubText"), Margin = new Thickness(4, 0, 0, 8),
                Text = T("No profiles yet. Tip: make a \"Competitive\" one (low graphics, high FPS) and a \"Pretty\" one (best visuals, a filter), then switch from the home screen.")
            });
        foreach (var name in names)
        {
            var load = new Button { Content = T("Load"), Style = (Style)FindResource("Btn") };
            load.Click += (_, _) =>
            {
                if (!Profiles.LoadInto(name, _w)) { MessageBox.Show(this, F("Couldn't read \"{0}\".", name), "FastStrap"); return; }
                _w.ActiveProfile = name;
                BuildPages("Profiles");
                StatusText.Text = F("Loaded \"{0}\". Press Save to apply it.", name);
            };
            var update = new Button { Content = T("Update"), Style = (Style)FindResource("Btn") };
            update.Click += (_, _) =>
            {
                Profiles.Save(name, _w);
                _w.ActiveProfile = name;
                StatusText.Text = F("\"{0}\" now has the settings on these pages.", name);
                BuildPages("Profiles");
            };
            var delete = new Button { Content = T("Delete"), Style = (Style)FindResource("Btn") };
            delete.Click += (_, _) =>
            {
                if (MessageBox.Show(this, F("Delete the profile \"{0}\"?", name), "FastStrap", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
                Profiles.Delete(name);
                if (_w.ActiveProfile == name) _w.ActiveProfile = "";
                BuildPages("Profiles");
            };
            var buttons = new StackPanel { Orientation = Orientation.Horizontal };
            buttons.Children.Add(load);
            buttons.Children.Add(update);
            buttons.Children.Add(delete);
            content.Add(Row(name, name == _w.ActiveProfile ? "Current profile" : "", buttons));
        }

        AddPage("Profiles", "\uE77B", "Profiles", "Save setups and switch between them in one click on the home screen.", content.ToArray());
    }

    void BuildIntegrations()
    {
        var discord = Toggle(() => _w.DiscordPresence, v => _w.DiscordPresence = v);
        discord.IsEnabled = DiscordRpc.Available;

        var info = new Border
        {
            Style = (Style)FindResource("CardBox"),
            Child = new TextBlock
            {
                Style = (Style)FindResource("SubText"),
                Text = T("These read Roblox's own log file to see which game you joined. Nothing is added to Roblox. " +
                         "While one of them is on, FastStrap stays in the tray until Roblox closes.")
            }
        };

        AddPage("Integrations", "\uE71B", "Integrations", "Discord status and server location.", info,
            Row("Show what you're playing on Discord",
                DiscordRpc.Available
                    ? "Your Discord profile shows the game you're in and for how long. Discord must be open."
                    : "Not set up in this build: it needs a Discord application ID (see README).",
                discord),
            Row("Show the game's name and picture", "When off, Discord only shows that you're playing Roblox.",
                Toggle(() => _w.DiscordShowGame, v => _w.DiscordShowGame = v)),
            Row("Show server location", "After you join a server, a small popup shows roughly where it is (city and country). Looks up the server's address with ipinfo.io.",
                Toggle(() => _w.ShowServerLocation, v => _w.ShowServerLocation = v)));
    }

    static readonly string[] PriorityValues = { "Normal", "AboveNormal", "High" };

    TextBlock Section(string text) => new()
    {
        Text = T(text), FontWeight = FontWeights.SemiBold, Margin = new Thickness(4, 14, 0, 8)
    };

    static FrameworkElement BetaTag(double size)
    {
        var tag = new Border
        {
            CornerRadius = new CornerRadius(4), Padding = new Thickness(5, 0, 5, 1),
            Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center,
            Child = new TextBlock { Text = "beta", FontSize = size, FontWeight = FontWeights.SemiBold, Foreground = Brushes.Black }
        };
        tag.SetResourceReference(Border.BackgroundProperty, "Accent");
        return tag;
    }

    static FrameworkElement RiskBadge(double d)
    {
        var badge = new Border
        {
            Width = d, Height = d, CornerRadius = new CornerRadius(d / 2),
            Background = new SolidColorBrush(Color.FromRgb(0xFF, 0x9F, 0x1A)),
            Margin = new Thickness(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center,
            ToolTip = T("Use at Own Risk"), Cursor = System.Windows.Input.Cursors.Help,
            Child = new TextBlock
            {
                Text = "!", FontWeight = FontWeights.Bold, FontSize = d * 0.7, Foreground = Brushes.Black,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, -1, 0, 0)
            }
        };
        ToolTipService.SetInitialShowDelay(badge, 100);
        return badge;
    }

    void BuildBehavior()
    {
        AddPage("Behavior", "\uE713", "Behavior", "How FastStrap acts when you launch Roblox.",
            Row("Close FastStrap after launch", "Exit FastStrap once Roblox has started. When off, the home screen comes back.",
                Toggle(() => _w.CloseAfterLaunch, v => _w.CloseAfterLaunch = v)),
            Row("Launch installed version if offline", "If the update check fails, start the newest Roblox you already have.",
                Toggle(() => _w.OfflineFallback, v => _w.OfflineFallback = v)),
            Row("Update FastStrap automatically", "When you launch Roblox, FastStrap checks for a new version of itself and installs it first. Only takes updates from FastStrap's official GitHub page.",
                Toggle(() => _w.AutoUpdate, v => _w.AutoUpdate = v)));
    }

    void BuildDeployment()
    {
        var register = new Button { Content = T("Register"), Style = (Style)FindResource("Btn") };
        register.Click += (_, _) =>
        {
            Bootstrapper.RegisterProtocols();
            MessageBox.Show(T("Done. Roblox links now open through FastStrap."), "FastStrap");
        };

        AddPage("Deployment", "\uE896", "Deployment", "Change installation settings for Roblox and FastStrap.",
            Row("Force Roblox reinstallation", "Roblox will be installed fresh on next launch.",
                Toggle(() => _w.ForceReinstall, v => _w.ForceReinstall = v)),
            Row("Keep old Roblox versions", "Don't delete older versions after an update. Uses more disk space.",
                Toggle(() => _w.KeepOldVersions, v => _w.KeepOldVersions = v)),
            Row("Open Roblox links with FastStrap", "Makes the Play button on roblox.com start the game through FastStrap.", register));
    }

    void BuildAppearance()
    {
        // thumbnail + Choose / Remove
        var thumb = new Border
        {
            Width = 96, Height = 54, CornerRadius = new CornerRadius(4), BorderThickness = new Thickness(1),
            VerticalAlignment = VerticalAlignment.Center
        };
        thumb.SetResourceReference(Border.BorderBrushProperty, "Stroke");
        thumb.SetResourceReference(Border.BackgroundProperty, "Control");

        var remove = new Button { Content = T("Remove"), Style = (Style)FindResource("Btn") };
        void ShowThumb()
        {
            var img = Theme.LoadBackground(_w.BackgroundImage);
            thumb.Child = img == null
                ? new TextBlock { Text = T("None"), Style = (Style)FindResource("SubText"), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
                : new Border { CornerRadius = new CornerRadius(3), Background = new ImageBrush(img) { Stretch = Stretch.UniformToFill } };
            remove.IsEnabled = img != null;
        }

        var choose = new Button { Content = T("Choose image…"), Style = (Style)FindResource("AccentBtn") };
        choose.Click += (_, _) =>
        {
            var dlg = new Microsoft.Win32.OpenFileDialog { Title = T("Choose a background image"), Filter = Theme.ImageFilter };
            if (dlg.ShowDialog(this) != true) return;
            if (Theme.LoadBackground(dlg.FileName) == null)
            {
                MessageBox.Show(T("FastStrap couldn't open that image. Try a PNG or JPG file."), "FastStrap");
                return;
            }
            _w.BackgroundImage = dlg.FileName;
            Theme.Apply(_w);
            ShowThumb();
            StatusText.Text = T("Background set. Press Save to keep it.");
        };
        remove.Click += (_, _) =>
        {
            _w.BackgroundImage = "";
            Theme.Apply(_w);
            ShowThumb();
        };
        ShowThumb();

        var bgControls = new StackPanel { Orientation = Orientation.Horizontal };
        bgControls.Children.Add(thumb);
        bgControls.Children.Add(choose);
        bgControls.Children.Add(remove);

        // dimming slider
        var dimLabel = new TextBlock { Width = 50, TextAlignment = TextAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
        var dim = new Slider
        {
            Minimum = 0, Maximum = 85, TickFrequency = 5, IsSnapToTickEnabled = true, Width = 200,
            Value = _w.BackgroundDim, VerticalAlignment = VerticalAlignment.Center
        };
        dimLabel.Text = $"{_w.BackgroundDim}%";
        dim.ValueChanged += (_, _) =>
        {
            _w.BackgroundDim = (int)dim.Value;
            dimLabel.Text = $"{_w.BackgroundDim}%";
            Theme.Apply(_w);
        };
        var dimRow = new StackPanel { Orientation = Orientation.Horizontal };
        dimRow.Children.Add(dim);
        dimRow.Children.Add(dimLabel);

        var langs = new WrapPanel { MaxWidth = 440 };
        foreach (var lang in Loc.Languages)
        {
            var rb = new RadioButton
            {
                Content = lang.Name, GroupName = "language", Style = (Style)FindResource("Seg"),
                IsChecked = _w.Language == lang.Code, Margin = new Thickness(6, 0, 0, 6)
            };
            rb.Checked += (_, _) => _w.Language = lang.Code;
            langs.Children.Add(rb);
        }

        AddPage("Appearance", "\uE790", "Appearance", "Make FastStrap look the way you like.",
            Row("Language", "The language of FastStrap's windows. Switching restarts FastStrap.", langs),
            Row("Accent color", "Used for buttons, switches and highlights.",
                StrChoice(Theme.AccentNames, () => _w.Accent, v => { _w.Accent = v; Theme.Apply(_w); })),
            Row("Theme", "Dark, light, or AMOLED (pure black).",
                StrChoice(Theme.Modes, () => Theme.ModeOf(_w), v => { _w.ThemeMode = v; _w.Amoled = v == "AMOLED"; Theme.Apply(_w); })),
            Row("Custom background", "Use your own picture behind FastStrap's windows. PNG, JPG, BMP or GIF.", bgControls),
            Row("Background fade", "Darkens the picture (lightens it in the light theme) so text stays easy to read.", dimRow),
            Row("Recent games on the home screen", "Shows the games you played last, with one-click rejoin. Read from Roblox's own log files on this PC.",
                Toggle(() => _w.ShowRecentGames, v => _w.ShowRecentGames = v)),
            Row("Clear recent games", "Empties the list. Games you play from now on still show up.",
                Tool("Clear", () => { History.Clear(); StatusText.Text = T("Recent games cleared."); })));
    }

    void BuildFlags()
    {
        var box = new TextBox
        {
            Style = (Style)FindResource("Input"), AcceptsReturn = true, TextWrapping = TextWrapping.Wrap,
            Height = 200, VerticalContentAlignment = VerticalAlignment.Top, FontFamily = new FontFamily("Consolas"),
            Text = _w.CustomFlags
        };
        box.TextChanged += (_, _) => _w.CustomFlags = box.Text;

        var check = new Button { Content = T("Check flags"), Style = (Style)FindResource("Btn"), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 12, 0, 0) };
        check.Click += (_, _) =>
        {
            var ok = Settings.ParseFlags(_w.CustomFlags, out var bad);
            MessageBox.Show(F("{0} flag(s) accepted.", ok.Count) +
                (bad.Count > 0 ? "\n\n" + T("Not on the allowed list (ignored):") + "\n" + string.Join("\n", bad) : ""), "FastStrap");
        };

        var inner = new StackPanel();
        inner.Children.Add(new TextBlock { Text = T("Custom FastFlags") });
        inner.Children.Add(new TextBlock
        {
            Text = T("One per line, like  FIntDebugForceMSAASamples=4. Only flags on Roblox's allowed list are used. Roblox silently ignores everything else, so FastStrap leaves it out."),
            Style = (Style)FindResource("SubText"), Margin = new Thickness(0, 2, 0, 10)
        });
        inner.Children.Add(box);
        inner.Children.Add(check);

        var allowed = new StackPanel();
        allowed.Children.Add(new TextBlock { Text = T("Allowed flags") });
        allowed.Children.Add(new TextBlock
        {
            Text = string.Join(", ", Settings.Allowed.OrderBy(x => x)),
            Style = (Style)FindResource("SubText"), Margin = new Thickness(0, 4, 0, 0)
        });

        AddPage("FastFlags", "\uE7C1", "FastFlags", "Advanced: fine-tune the Roblox client.",
            new Border { Style = (Style)FindResource("CardBox"), Child = inner },
            new Border { Style = (Style)FindResource("CardBox"), Child = allowed });
    }

    Button Tool(string label, Action act)
    {
        var b = new Button { Content = T(label), Style = (Style)FindResource("Btn") };
        b.Click += (_, _) => act();
        return b;
    }

    void BuildTools()
    {
        AddPage("Tools", "\uE90F", "Tools", "Folders, cleanup and resets.",
            Row("FastStrap folder", "Settings and crash logs live here.", Tool("Open", () => OpenFolder(Bootstrapper.Root))),
            Row("Roblox files", "Where FastStrap installs Roblox.", Tool("Open", () => OpenFolder(Bootstrapper.VersionsDir))),
            Row("Show applied flags", "Opens the exact settings file FastStrap gave Roblox on its last launch.", Tool("Open", ShowFlagsFile)),
            Row("Check last Roblox log", "Looks in Roblox's newest log for settings it refused.", Tool("Check", CheckLog)),
            Row("Clear Roblox logs", "Deletes Roblox's log files to free space.", Tool("Clear", ClearLogs)),
            Row("Delete downloaded Roblox files", "Removes the installed Roblox. It re-downloads on next launch.", Tool("Delete", () =>
            {
                if (MessageBox.Show(T("Delete the Roblox files FastStrap installed?"), "FastStrap", MessageBoxButton.YesNo) == MessageBoxResult.Yes)
                    Bootstrapper.WipeVersions();
            })),
            Row("Reset all settings", "Puts every FastStrap setting back to its default.", Tool("Reset", () =>
            {
                if (MessageBox.Show(T("Reset all settings to default?"), "FastStrap", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
                _orig.CopyFrom(new Settings());
                _orig.Save();
                var installed = Bootstrapper.NewestInstalled();
                if (installed != null)
                {
                    _orig.ApplyAll(installed);   // removes FastStrap's flags from the installed Roblox now
                    Optimizer.BeforeLaunch(_orig, Path.Combine(installed, "RobloxPlayerBeta.exe")); // clears GPU choice
                }
                Theme.StoreBackground("");
                Theme.Apply(_orig);
                _skipPrompt = true;
                Close();
            })));
    }

    void BuildAbout()
    {
        var sp = new StackPanel();
        sp.Children.Add(new Image
        {
            Source = new System.Windows.Media.Imaging.BitmapImage(new Uri("pack://application:,,,/FastStrap.png")),
            Width = 72, Height = 72, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 4, 0, 12)
        });
        sp.Children.Add(new TextBlock { Text = "FastStrap " + Updater.CurrentVersionText, FontSize = 16 });
        sp.Children.Add(new TextBlock
        {
            Style = (Style)FindResource("SubText"), Margin = new Thickness(0, 6, 0, 0),
            Text = T("A lightweight launcher for Roblox. It downloads the official client, applies your settings and starts the game. It never modifies the game itself. FastStrap is not made by or affiliated with Roblox. Use any third-party launcher at your own risk.")
        });
        var check = new Button
        {
            Content = T("Check for updates"), Style = (Style)FindResource("Btn"),
            HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 14, 0, 0)
        };
        check.Click += async (_, _) =>
        {
            check.IsEnabled = false;
            var rel = await Updater.CheckAsync(8000);
            check.IsEnabled = true;
            if (rel == null)
                MessageBox.Show(this, F("You're on the newest version ({0}), or GitHub couldn't be reached.", Updater.CurrentVersionText), "FastStrap");
            else
                MessageBox.Show(this, _orig.AutoUpdate
                    ? F("Version {0} is out. It installs the next time you launch Roblox.", rel.Version.ToString(3))
                    : F("Version {0} is out. It installs the next time you launch Roblox if \"Update FastStrap automatically\" is on (Behavior page).", rel.Version.ToString(3)),
                    "FastStrap");
        };
        sp.Children.Add(check);
        var link = new TextBlock { Text = "github.com/" + Updater.Repo, Cursor = System.Windows.Input.Cursors.Hand, Margin = new Thickness(0, 10, 0, 0) };
        link.SetResourceReference(TextBlock.ForegroundProperty, "Accent");
        link.MouseLeftButtonUp += (_, _) =>
            Process.Start(new ProcessStartInfo("https://github.com/" + Updater.Repo) { UseShellExecute = true });
        sp.Children.Add(link);
        AddPage("About", "\uE946", "About", "", sp);
    }

    // ------------------------------------------------------------- plumbing

    void AddPage(string name, string glyph, string title, string sub, params UIElement[] content) =>
        AddPage(name, glyph, title, sub, false, content);

    void AddPage(string name, string glyph, string title, string sub, bool beta, params UIElement[] content)
    {
        var page = new StackPanel();
        var heading = new StackPanel { Orientation = Orientation.Horizontal };
        heading.Children.Add(new TextBlock { Text = T(title), Style = (Style)FindResource("PageTitle") });
        if (beta) { heading.Children.Add(BetaTag(13)); heading.Children.Add(RiskBadge(22)); }
        page.Children.Add(heading);
        page.Children.Add(new TextBlock { Text = T(sub), Style = (Style)FindResource("SubText"), Margin = new Thickness(0, 2, 0, 20) });
        foreach (var c in content) page.Children.Add(c);
        page.Visibility = Visibility.Collapsed;
        PageHost.Children.Add(page);
        _pages[name] = page;

        var label = new StackPanel { Orientation = Orientation.Horizontal };
        label.Children.Add(new TextBlock { FontFamily = new FontFamily("Segoe MDL2 Assets"), Text = glyph, Width = 30 });
        label.Children.Add(new TextBlock { Text = T(name), VerticalAlignment = VerticalAlignment.Center });
        if (beta) { label.Children.Add(BetaTag(10)); label.Children.Add(RiskBadge(15)); }
        var rb = new RadioButton { GroupName = "nav", Style = (Style)FindResource("Nav"), Content = label };
        rb.Checked += (_, _) => ShowPage(name);
        NavPanel.Children.Add(rb);
        _nav[name] = rb;
    }

    void ShowPage(string name)
    {
        foreach (var kv in _pages)
            kv.Value.Visibility = kv.Key == name ? Visibility.Visible : Visibility.Collapsed;
    }

    Border Row(string title, string desc, FrameworkElement control)
    {
        var g = new Grid();
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 16, 0) };
        text.Children.Add(new TextBlock { Text = T(title), TextWrapping = TextWrapping.Wrap });
        text.Children.Add(new TextBlock { Text = T(desc), Style = (Style)FindResource("SubText"), TextWrapping = TextWrapping.Wrap });

        control.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(control, 1);
        g.Children.Add(text);
        g.Children.Add(control);
        return new Border { Style = (Style)FindResource("CardBox"), Child = g };
    }

    FrameworkElement Toggle(Func<bool> get, Action<bool> set)
    {
        var cb = new CheckBox { Style = (Style)FindResource("Switch"), IsChecked = get() };
        cb.Checked += (_, _) => set(true);
        cb.Unchecked += (_, _) => set(false);
        return cb;
    }

    FrameworkElement Choice(string[] labels, Func<int> get, Action<int> set)
    {
        var sp = new StackPanel { Orientation = Orientation.Horizontal };
        var group = Guid.NewGuid().ToString();
        for (int i = 0; i < labels.Length; i++)
        {
            int idx = i;
            var rb = new RadioButton
            {
                Content = T(labels[i]), GroupName = group, Style = (Style)FindResource("Seg"),
                IsChecked = get() == idx
            };
            rb.Checked += (_, _) => set(idx);
            sp.Children.Add(rb);
        }
        return sp;
    }

    FrameworkElement StrChoice(string[] opts, Func<string> get, Action<string> set) =>
        Choice(opts, () => Math.Max(0, Array.IndexOf(opts, get())), i => set(opts[i]));

    FrameworkElement QualitySlider()
    {
        var label = new TextBlock
        {
            Width = 90, TextAlignment = TextAlignment.Right, VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(10, 0, 0, 0)
        };
        var sl = new Slider
        {
            Minimum = 0, Maximum = 10, TickFrequency = 1, IsSnapToTickEnabled = true, Width = 170,
            Value = _w.QualityLevel, VerticalAlignment = VerticalAlignment.Center
        };
        label.Text = _w.QualityLevel == 0 ? T("Unchanged") : _w.QualityLevel.ToString();
        sl.ValueChanged += (_, _) =>
        {
            _w.QualityLevel = (int)sl.Value;
            label.Text = _w.QualityLevel == 0 ? T("Unchanged") : _w.QualityLevel.ToString();
        };
        var sp = new StackPanel { Orientation = Orientation.Horizontal };
        sp.Children.Add(sl);
        sp.Children.Add(label);
        return sp;
    }

    static void OpenFolder(string path)
    {
        Directory.CreateDirectory(path);
        Process.Start(new ProcessStartInfo("explorer.exe", $"\"{path}\"") { UseShellExecute = true });
    }

    static void ClearLogs()
    {
        var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Roblox", "logs");
        int n = 0;
        if (Directory.Exists(dir))
            foreach (var f in Directory.GetFiles(dir))
                try { File.Delete(f); n++; } catch { }
        MessageBox.Show(F("Deleted {0} log file(s).", n), "FastStrap");
    }

    static bool RobloxRunning() => Process.GetProcessesByName("RobloxPlayerBeta").Length > 0;

    void ShowFlagsFile()
    {
        var dir = Bootstrapper.NewestInstalled();
        var path = dir == null ? null : Settings.FlagsPath(dir);
        if (path == null || !File.Exists(path))
        {
            MessageBox.Show(T("No flags file yet. Either no flag-based settings are turned on, or Roblox hasn't been launched through FastStrap."), "FastStrap");
            return;
        }
        Process.Start(new ProcessStartInfo("notepad.exe", $"\"{path}\"") { UseShellExecute = true });
    }

    void CheckLog()
    {
        var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Roblox", "logs");
        var newest = Directory.Exists(dir)
            ? new DirectoryInfo(dir).GetFiles("*.log").OrderByDescending(f => f.LastWriteTime).FirstOrDefault() : null;
        if (newest == null) { MessageBox.Show(T("No Roblox log found yet. Launch Roblox once first."), "FastStrap"); return; }

        string[] lines;
        try
        {
            using var fs = new FileStream(newest.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using var sr = new StreamReader(fs);
            lines = sr.ReadToEnd().Split('\n');
        }
        catch (Exception ex) { MessageBox.Show(T("Couldn't read the log:") + " " + ex.Message, "FastStrap"); return; }

        var denied = lines.Where(l => l.Contains("Denied local configuration", StringComparison.OrdinalIgnoreCase)).Select(l => l.Trim()).ToList();
        var msg = F("Checked: {0}", newest.Name) + "\n\n";
        msg += denied.Count == 0
            ? T("Roblox did not report refusing any settings in this log.")
            : F("Roblox refused {0} setting(s):", denied.Count) + "\n\n" + string.Join("\n", denied.Take(15).Select(l => l.Length > 160 ? l[..160] + "…" : l));
        MessageBox.Show(msg, "FastStrap");
    }

    bool Save()
    {
        Settings.ParseFlags(_w.CustomFlags, out var bad);
        if (bad.Count > 0)
            MessageBox.Show(T("These custom flags aren't on Roblox's allowed list, so Roblox would ignore them. They won't be used:") + "\n\n" + string.Join("\n", bad), "FastStrap");
        _w.BackgroundImage = Theme.StoreBackground(_w.BackgroundImage); // keep our own copy of the picture
        if (_w.ActiveProfile != "" && !Profiles.Matches(_w.ActiveProfile, _w)) _w.ActiveProfile = ""; // edited since
        bool languageChanged = _w.Language != _orig.Language;
        _w.LanguageChosen = true;
        _orig.CopyFrom(_w);
        _orig.Save();

        if (_gameMode != Optimizer.GameMode) Optimizer.GameMode = _gameMode;
        if (_noRecording != Optimizer.GameRecordingOff) Optimizer.GameRecordingOff = _noRecording;
        Optimizer.ApplyToRoblox(_orig); // priority/throttling take effect right away if Roblox is open
        if (RobloxRunning())
        {
            Filters.Start(_orig);                 // filter follows the new look right away
            GameWatcher.StartForRunning(_orig);   // Discord / server location, if just turned on
            Tray.Show();
        }

        // apply straight away to the installed Roblox, not only at launch
        var dir = Bootstrapper.NewestInstalled();
        if (dir == null)
            StatusText.Text = T("Saved. Your settings are applied the first time you launch Roblox.");
        else
        {
            var err = _orig.ApplyAll(dir);
            Optimizer.BeforeLaunch(_orig, Path.Combine(dir, "RobloxPlayerBeta.exe"));
            StatusText.Text = err != "" ? err
                : RobloxRunning() ? T("Saved and applied. Roblox is open: close it and launch again for changes to take effect.")
                : T("Saved and applied. Changes take effect next time Roblox starts.");
        }

        if (languageChanged) OfferRestartForLanguage();
        return true;
    }

    /// The new language is used from the next start. Restart now if nothing is running in the background.
    void OfferRestartForLanguage()
    {
        Loc.Load(_orig.Language); // so this question already appears in the new language
        bool busy = !Optimizer.Session.IsCompleted || !Filters.Session.IsCompleted || !GameWatcher.Session.IsCompleted;
        if (busy)
        {
            MessageBox.Show(this, T("The new language is used the next time FastStrap starts."), "FastStrap");
            return;
        }
        if (MessageBox.Show(this, T("FastStrap needs to restart to switch the language. Restart now?"), "FastStrap",
                MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        try { Process.Start(new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false }); } catch { return; }
        _skipPrompt = true;
        Application.Current.Shutdown();
    }
}
