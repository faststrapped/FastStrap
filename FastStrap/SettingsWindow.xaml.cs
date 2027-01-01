using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace FastStrap;

public partial class SettingsWindow : Window
{
    readonly Settings _orig;
    readonly Settings _w;
    readonly Dictionary<string, UIElement> _pages = new();
    public bool LaunchRequested { get; private set; }

    public SettingsWindow(Settings s, string page = "Graphics")
    {
        _orig = s;
        _w = s.Clone();
        InitializeComponent();
        Theme.DarkTitleBar(this);

        _gameMode = Optimizer.GameMode;
        _noRecording = Optimizer.GameRecordingOff;
        BuildPages(page);

        SaveBtn.Click += (_, _) => Save();
        SaveLaunchBtn.Click += (_, _) => { if (Save()) { LaunchRequested = true; Close(); } };
        CloseBtn.Click += (_, _) => Close();

        Closing += (_, e) =>
        {
            if (_skipPrompt || !HasUnsavedChanges()) return;
            DimLayer.Visibility = Visibility.Visible;
            var answer = SaveDialog.Ask(this);
            DimLayer.Visibility = Visibility.Collapsed;
            if (answer == SaveDialog.Result.Cancel) e.Cancel = true;
            else if (answer == SaveDialog.Result.Save) Save();
        };

        var watch = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
        watch.Tick += (_, _) => UnsavedText.Visibility = HasUnsavedChanges() ? Visibility.Visible : Visibility.Collapsed;
        watch.Start();
        Closed += (_, _) => watch.Stop();

        SearchBox.TextChanged += (_, _) => Search(SearchBox.Text);
        SearchBox.GotKeyboardFocus += (_, _) => SearchHint.Visibility = Visibility.Collapsed;
        SearchBox.LostKeyboardFocus += (_, _) => SearchHint.Visibility = SearchBox.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;

        Closed += (_, _) => Theme.Apply(_orig);
    }

    bool _gameMode, _noRecording;
    bool _skipPrompt;

    bool HasUnsavedChanges() =>
        System.Text.Json.JsonSerializer.Serialize(_w) != System.Text.Json.JsonSerializer.Serialize(_orig) ||
        _gameMode != Optimizer.GameMode || _noRecording != Optimizer.GameRecordingOff;

    void BuildPages(string select)
    {
        PageHost.Children.Clear();
        NavPanel.Children.Clear();
        _pages.Clear();
        _nav.Clear();

        BuildGraphics();
        BuildAppearance();
        BuildBehavior();
        BuildDeployment();
        BuildIntegrations();
        NavSeparator();
        BuildOptimization();
        BuildFilters();
        BuildSkies();
        BuildMods();
        NavSeparator();
        BuildProfiles();
        BuildExtras();
        BuildFlags();
        BuildTools();

        if (_nav.TryGetValue(select, out var rb)) rb.IsChecked = true;
    }

    readonly Dictionary<string, RadioButton> _nav = new();

    void BuildGraphics()
    {
        var pc = PcInfo.Read();
        var suggested = PcInfo.Suggest(pc);
        var styles = new StackPanel();
        styles.Children.Add(new TextBlock { Text = T("Graphics style"), FontSize = 15, FontWeight = FontWeights.SemiBold });
        styles.Children.Add(new TextBlock { Text = T("Most players only need to pick one of these."), Style = (Style)FindResource("SubText"), Margin = new Thickness(0, 2, 0, 8) });
        foreach (var (preset, label, desc) in new[]
        {
            ("Performance", "Fast", "More FPS, simpler graphics. Good for laptops and older PCs."),
            ("Balanced", "Balanced", "Smooth and still looks good."),
            ("Best", "High", "Highest quality Roblox allows. Needs a strong graphics card."),
            ("MaxFps", "Max FPS", "Every FPS trick Roblox still allows: lowest graphics, frozen lighting, no FPS cap and the safe Performance tweaks. Looks plain, runs as fast as your PC can."),
        })
        {
            var title = new TextBlock { Text = T(label) };
            if (preset == suggested) title.Inlines.Add(new System.Windows.Documents.Run(" · " + T("recommended for your PC")) { Foreground = (Brush)FindResource("Accent"), FontSize = 12 });
            var text = new StackPanel();
            text.Children.Add(title);
            text.Children.Add(new TextBlock { Text = T(desc), Style = (Style)FindResource("SubText"), TextWrapping = TextWrapping.Wrap });
            var rb = new RadioButton
            {
                Style = (Style)FindResource("Radio"), GroupName = "gfxstyle", Content = text,
                Padding = new Thickness(0), Margin = new Thickness(0, 6, 0, 6), IsChecked = PresetMatches(preset)
            };
            string pick = preset;
            rb.Checked += (_, _) =>
            {
                if (PresetMatches(pick)) return;
                PcInfo.ApplyPreset(_w, pick);
                BuildPages("Graphics");
            };
            styles.Children.Add(rb);
        }
        var styleCard = new Border { Style = (Style)FindResource("CardBox"), Child = styles, Tag = "row|" + T("Graphics style").ToLowerInvariant() };

        var more = Fold("More options", "Renderer, anti-aliasing, textures, grass, display scaling",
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
                StrChoice(new[] { "Default", "Lowest", "Low", "Balanced", "High" }, () => _w.ModelDetail, v => _w.ModelDetail = v)),
            Row("Graphics quality level", "Roblox's own 1 to 10 graphics slider. Unchanged leaves your setting alone.", QualitySlider()),
            Row("Remove grass", "Hides terrain grass.",
                Toggle(() => _w.RemoveGrass, v => _w.RemoveGrass = v)),
            Row("Disable grass animation", "Stops grass swaying.",
                Toggle(() => _w.DisableGrassMotion, v => _w.DisableGrassMotion = v)),
            Row("Disable DPI scaling", "Fixes blurry or oversized Roblox on high-DPI screens.",
                Toggle(() => _w.DisableDpiScaling, v => _w.DisableDpiScaling = v)),
            Row("Freeze lighting updates", "Big FPS boost in games with lots of lights and shadows. Lighting stops updating while you play, so moving lights and shadows can look wrong.",
                Toggle(() => _w.FreezeLighting, v => _w.FreezeLighting = v)),
            Row("Force lowest render quality", "Makes Roblox always draw at its lowest quality, no matter what the in-game graphics slider says.",
                Toggle(() => _w.LowestRenderQuality, v => _w.LowestRenderQuality = v)),
            new TextBlock
            {
                Text = T("Roblox only accepts a short list of settings and ignores the rest. Everything here is on that list. Changes apply the next time Roblox starts."),
                Style = (Style)FindResource("SubText"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(4, 6, 0, 0)
            });

        AddPage("Graphics", "\uE7F4", "Graphics", "Change how Roblox looks and runs.",
            styleCard,
            Row("Max FPS", "Match it to your monitor if you're not sure.", FpsPicker()),
            more);
    }

    bool PresetMatches(string preset)
    {
        var c = _w.Clone();
        PcInfo.ApplyPreset(c, preset);
        return c.Renderer == _w.Renderer && c.Msaa == _w.Msaa && c.TextureQuality == _w.TextureQuality &&
               c.ModelDetail == _w.ModelDetail && c.QualityLevel == _w.QualityLevel &&
               c.RemoveGrass == _w.RemoveGrass && c.DisableGrassMotion == _w.DisableGrassMotion &&
               c.FreezeLighting == _w.FreezeLighting && c.LowestRenderQuality == _w.LowestRenderQuality;
    }

    FrameworkElement FpsPicker()
    {
        var box = new TextBox
        {
            Style = (Style)FindResource("Input"), Width = 90, Height = 34, MaxLength = 4, Padding = new Thickness(8, 0, 8, 0), Text = _w.FpsCap > 0 ? _w.FpsCap.ToString() : "",
            VerticalContentAlignment = VerticalAlignment.Center, HorizontalContentAlignment = HorizontalAlignment.Center,
            ToolTip = T("Custom")
        };
        var presets = new ComboBox { Style = (Style)FindResource("Combo"), Width = 130, Margin = new Thickness(8, 0, 0, 0) };
        var values = new[] { 0, 30, 60, 144, 240 };
        foreach (var v in values) presets.Items.Add(v == 0 ? T("Unchanged") : v.ToString());
        void Sync()
        {
            int idx = Array.IndexOf(values, _w.FpsCap);
            presets.SelectedIndex = idx;
        }
        bool busy = false;
        box.PreviewTextInput += (_, e) => e.Handled = !e.Text.All(char.IsDigit);
        box.TextChanged += (_, _) =>
        {
            if (busy) return;
            if (box.Text.Length == 0) _w.FpsCap = 0;
            else if (int.TryParse(box.Text, out var v)) _w.FpsCap = Math.Clamp(v, 0, 9999);
            busy = true; Sync(); busy = false;
        };
        box.LostFocus += (_, _) => box.Text = _w.FpsCap > 0 ? _w.FpsCap.ToString() : "";
        presets.SelectionChanged += (_, _) =>
        {
            if (busy || presets.SelectedIndex < 0) return;
            _w.FpsCap = values[presets.SelectedIndex];
            busy = true; box.Text = _w.FpsCap > 0 ? _w.FpsCap.ToString() : ""; busy = false;
        };
        Sync();
        var sp = new StackPanel { Orientation = Orientation.Horizontal };
        sp.Children.Add(box);
        sp.Children.Add(presets);
        return sp;
    }

    FrameworkElement Fold(string title, string desc, params UIElement[] content)
    {
        var body = new StackPanel { Visibility = Visibility.Collapsed, Margin = new Thickness(0, 4, 0, 0) };
        foreach (var c in content) body.Children.Add(c);

        var chevron = new TextBlock { Text = "\uE70D", FontFamily = new FontFamily("Segoe MDL2 Assets"), FontSize = 11, VerticalAlignment = VerticalAlignment.Center };
        chevron.SetResourceReference(TextBlock.ForegroundProperty, "Sub");
        var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        text.Children.Add(new TextBlock { Text = T(title) });
        text.Children.Add(new TextBlock { Text = T(desc), Style = (Style)FindResource("SubText") });
        var g = new Grid();
        g.ColumnDefinitions.Add(new ColumnDefinition());
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        g.Children.Add(text);
        Grid.SetColumn(chevron, 1); g.Children.Add(chevron);

        var header = new Border { Style = (Style)FindResource("CardBox"), Child = g, Cursor = System.Windows.Input.Cursors.Hand };
        header.MouseLeftButtonUp += (_, _) =>
        {
            bool open = body.Visibility != Visibility.Visible;
            body.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
            chevron.Text = open ? "\uE70E" : "\uE70D";
        };
        var root = new StackPanel { Tag = "fold" };
        root.Children.Add(header);
        root.Children.Add(body);
        return root;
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

        AddPage("Optimization", "\uE945", "Performance", "Small performance boosts from the Windows side.", true, warn,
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

        void ShowLook()
        {
            var look = Filters.CurrentLook(_w);
            syncing = true;
            foreach (var (slider, pick) in sliders) slider.Value = pick(look);
            syncing = false;
            after.Source = Filters.Sample(_w.FilterPreset == "Off" ? null : look);
        }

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
                {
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

        AddToPage("General", Section("Discord and server location"), info,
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
            CornerRadius = new CornerRadius(4), Padding = new Thickness(5, 0, 5, 1), BorderThickness = new Thickness(1),
            Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center,
            Child = new TextBlock { Text = T("Beta"), FontSize = size }
        };
        tag.SetResourceReference(Border.BorderBrushProperty, "Stroke");
        ((TextBlock)tag.Child).SetResourceReference(TextBlock.ForegroundProperty, "Sub");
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
        AddPage("General", "\uE713", "Behavior", "What happens when you press Launch, updates and Discord.",
            Section("Launching"),
            Row("Close FastStrap after launch", "Exit FastStrap once Roblox has started. When off, the home screen comes back.",
                Toggle(() => _w.CloseAfterLaunch, v => _w.CloseAfterLaunch = v)),
            Row("Update FastStrap automatically", "When you open FastStrap or launch Roblox, FastStrap checks for a new version of itself and installs it first. Only takes updates from FastStrap's official GitHub page.",
                Toggle(() => _w.AutoUpdate, v => _w.AutoUpdate = v)));
    }

    void BuildExtras()
    {
        AddPage("Extras", "\uE734", "Extras", "Handy extras. Everything here is off until you turn it on.",
            Section("While playing"),
            Row("AFK Notice", "Plays a sound and shows a pop-up reminding you to move your mouse or press a key before Roblox kicks you for being idle (about 20 minutes). FastStrap only watches how long you've been away; it never presses keys for you.",
                Toggle(() => _w.AfkWarning, v => _w.AfkWarning = v)),
            Row("Mute Roblox when tabbed out", "Roblox goes quiet when you switch to another window and the sound comes back when you return. Uses Windows' own volume mixer.",
                Toggle(() => _w.MuteWhenTabbedOut, v => _w.MuteWhenTabbedOut = v)),
            Row("Keep PC awake while playing", "Stops Windows from going to sleep or turning off the screen while Roblox is open.",
                Toggle(() => _w.KeepAwake, v => _w.KeepAwake = v)),
            Section("Your games"),
            Row("Playtime", "How long you've played each game, this week and in total. Worked out from Roblox's log files on this PC.",
                Tool("Show", () => new PlaytimeWindow { Owner = this }.ShowDialog())),
            Row("Clean up old Roblox logs", "Roblox keeps its log files forever. When FastStrap starts, it deletes the ones older than a week. Your playtime is saved first, so it isn't lost.",
                Toggle(() => _w.CleanOldLogs, v => _w.CleanOldLogs = v)));
    }

    bool _skyWarned;

    void BuildSkies()
    {
        var warn = new Border
        {
            Style = (Style)FindResource("CardBox"),
            BorderBrush = new SolidColorBrush(Color.FromRgb(0xFF, 0x9F, 0x1A)),
            Child = new TextBlock
            {
                Style = (Style)FindResource("SubText"), TextWrapping = TextWrapping.Wrap,
                Text = T("Unlike everything else in FastStrap, skies change Roblox's own files. Roblox doesn't officially allow that. " +
                         "Other launchers have offered this for years without known bans, but there's no guarantee. Picking Roblox default puts the original sky back.")
            }
        };

        var gallery = new WrapPanel { Margin = new Thickness(0, 4, 0, 0) };
        var tiles = new List<(string choice, Border border)>();

        void Mark()
        {
            foreach (var (choice, border) in tiles)
            {
                bool on = choice == _w.SkyChoice;
                border.BorderThickness = new Thickness(on ? 2 : 1);
                border.SetResourceReference(Border.BorderBrushProperty, on ? "Accent" : "CardLine");
            }
        }

        void Pick(string choice)
        {
            if (choice != "" && _orig.SkyChoice == "" && !_skyWarned)
            {
                var ok = MessageBox.Show(this,
                    T("Custom skies change Roblox's own files. Roblox doesn't officially allow this, so use it at your own risk. Continue?"),
                    "FastStrap", MessageBoxButton.YesNo, MessageBoxImage.Warning) == MessageBoxResult.Yes;
                if (!ok) return;
                _skyWarned = true;
            }
            _w.SkyChoice = choice;
            Mark();
        }

        Border Tile(string choice, string label, ImageSource? image, UIElement? placeholder, Action? remove)
        {
            var picture = new Border { Height = 96, CornerRadius = new CornerRadius(4, 4, 0, 0), ClipToBounds = true };
            picture.SetResourceReference(Border.BackgroundProperty, "Control");
            if (image != null) picture.Child = new Image { Source = image, Stretch = Stretch.UniformToFill };
            else if (placeholder != null) picture.Child = placeholder;
            var name = new TextBlock { Text = label, Margin = new Thickness(10, 7, 10, 8), TextTrimming = TextTrimming.CharacterEllipsis, FontSize = 13 };
            var stack = new StackPanel();
            stack.Children.Add(picture); stack.Children.Add(name);
            var b = new Border { Width = 170, Margin = new Thickness(0, 0, 10, 10), CornerRadius = new CornerRadius(5), Child = stack, Cursor = System.Windows.Input.Cursors.Hand };
            b.SetResourceReference(Border.BackgroundProperty, "Card");
            b.MouseEnter += (_, _) => b.SetResourceReference(Border.BackgroundProperty, "CardHover");
            b.MouseLeave += (_, _) => b.SetResourceReference(Border.BackgroundProperty, "Card");
            b.MouseLeftButtonUp += (_, _) => Pick(choice);
            if (remove != null)
            {
                var menu = new ContextMenu();
                var del = new MenuItem { Header = T("Remove") };
                del.Click += (_, _) => remove();
                menu.Items.Add(del);
                b.ContextMenu = menu;
            }
            tiles.Add((choice, b));
            return b;
        }

        TextBlock Glyph(string g) => new()
        {
            Text = g, FontFamily = new FontFamily("Segoe MDL2 Assets"), FontSize = 28, Opacity = 0.7,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
        };

        ImageSource? Web(Uri uri)
        {
            try
            {
                var bmp = new BitmapImage();
                bmp.BeginInit(); bmp.UriSource = uri; bmp.DecodePixelWidth = 340; bmp.CacheOption = BitmapCacheOption.OnLoad; bmp.EndInit();
                return bmp;
            }
            catch { return null; }
        }

        ImageSource? Local(string? path)
        {
            if (path == null) return null;
            try
            {
                var bmp = new BitmapImage();
                bmp.BeginInit(); bmp.UriSource = new Uri(path); bmp.DecodePixelWidth = 340; bmp.CacheOption = BitmapCacheOption.OnLoad; bmp.EndInit();
                return bmp;
            }
            catch { return null; }
        }

        void Fill()
        {
            gallery.Children.Clear(); tiles.Clear();
            gallery.Children.Add(Tile("", T("Roblox default"), null, Glyph("\uE753"), null));
            foreach (var sky in Skies.BuiltIn)
                gallery.Children.Add(Tile("fs:" + sky.Id, T(sky.Name), Web(Skies.ThumbUri(sky.Id)), null, null));
            foreach (var mine in Skies.Mine())
            {
                string n = mine;
                gallery.Children.Add(Tile("my:" + n, n, Local(Skies.MinePreview(n)), Glyph("\uE91B"), () =>
                {
                    if (_w.SkyChoice == "my:" + n) _w.SkyChoice = "";
                    Skies.Delete(n);
                    Fill();
                }));
            }
            var add = new Border { Width = 170, Height = 128, Margin = new Thickness(0, 0, 10, 10), CornerRadius = new CornerRadius(5), BorderThickness = new Thickness(1), Cursor = System.Windows.Input.Cursors.Hand };
            add.SetResourceReference(Border.BorderBrushProperty, "Stroke");
            var addText = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            addText.Children.Add(Glyph("\uE710"));
            addText.Children.Add(new TextBlock { Text = T("Import sky"), Margin = new Thickness(0, 6, 0, 0), HorizontalAlignment = HorizontalAlignment.Center, FontSize = 13 });
            add.Child = addText;
            add.MouseLeftButtonUp += (_, _) =>
            {
                var dlg = new Microsoft.Win32.OpenFileDialog
                {
                    Title = T("Pick a 360° picture or a sky pack"),
                    Filter = T("Skies") + " (*.png;*.jpg;*.jpeg;*.bmp;*.zip;*.tex)|*.png;*.jpg;*.jpeg;*.bmp;*.zip;*.tex|" + T("All files") + " (*.*)|*.*"
                };
                if (dlg.ShowDialog(this) != true) return;
                System.Windows.Input.Mouse.OverrideCursor = System.Windows.Input.Cursors.Wait;
                (string? name, string? err) result;
                try { result = Skies.ImportFile(dlg.FileName); }
                finally { System.Windows.Input.Mouse.OverrideCursor = null; }
                var (name, err) = result;
                if (err != null) { StatusText.Text = err; return; }
                Fill();
                Pick("my:" + name);
                StatusText.Text = F("Imported {0}.", name!);
            };
            gallery.Children.Add(add);
            Mark();
        }
        Fill();

        var card = new Border { Style = (Style)FindResource("CardBox"), Tag = "row|" + (T("Skies") + " " + T("Custom sky") + " " + T("Import sky")).ToLowerInvariant() };
        var inner = new StackPanel();
        inner.Children.Add(new TextBlock { Text = T("Pick a sky"), FontSize = 15, FontWeight = FontWeights.SemiBold });
        inner.Children.Add(new TextBlock
        {
            Text = T("Changes the next time Roblox starts. Shows in games that use Roblox's classic built-in sky, like plain baseplates and many obbies and hangouts. Games with their own sky keep it. Right-click your own skies to remove them."),
            Style = (Style)FindResource("SubText"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 12)
        });
        inner.Children.Add(gallery);
        card.Child = inner;

        var help = new TextBlock
        {
            Style = (Style)FindResource("SubText"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(4, 6, 0, 0),
            Text = T("To add your own sky, click Import sky and pick any 360° picture (the wide 2:1 kind). FastStrap turns it into a sky by itself. Sky packs (.zip) made for other launchers work too.")
        };

        AddPage("Skies", "\uE753", "Skies", "Change the sky you see in Roblox.", true, warn, card, help);
    }

    bool _modWarned;

    bool ModWarning()
    {
        if (_modWarned || Mods.AnyOn(_orig)) return true;
        var ok = MessageBox.Show(this,
            T("Mods change Roblox's own files. Roblox doesn't officially allow this, so use them at your own risk. Continue?"),
            "FastStrap", MessageBoxButton.YesNo, MessageBoxImage.Warning) == MessageBoxResult.Yes;
        if (ok) _modWarned = true;
        return ok;
    }

    void BuildMods()
    {
        var warn = new Border
        {
            Style = (Style)FindResource("CardBox"),
            BorderBrush = new SolidColorBrush(Color.FromRgb(0xFF, 0x9F, 0x1A)),
            Child = new TextBlock
            {
                Style = (Style)FindResource("SubText"), TextWrapping = TextWrapping.Wrap,
                Text = T("Mods change Roblox's own files, like skies do. Roblox doesn't officially allow that, so use them at your own risk. They work in almost every game, because games rarely replace these files. Switching a mod back to Roblox default puts the original file back.")
            }
        };

        var soundBox = new ComboBox { Style = (Style)FindResource("Combo"), Width = 200 };
        var soundIds = new List<string> { "" };
        void FillSounds()
        {
            soundBox.Items.Clear(); soundIds.Clear();
            soundBox.Items.Add(T("Roblox default")); soundIds.Add("");
            foreach (var snd in Mods.Sounds) { soundBox.Items.Add(T(snd.Name)); soundIds.Add("fs:" + snd.Id); }
            if (File.Exists(Mods.MySound)) { soundBox.Items.Add(T("Your own sound")); soundIds.Add("my"); }
            soundBox.SelectedIndex = Math.Max(0, soundIds.IndexOf(_w.DeathSound));
        }
        bool fillingSound = false;
        soundBox.SelectionChanged += (_, _) =>
        {
            if (fillingSound || soundBox.SelectedIndex < 0) return;
            var pick = soundIds[soundBox.SelectedIndex];
            if (pick != "" && _w.DeathSound == "" && !ModWarning()) { fillingSound = true; soundBox.SelectedIndex = 0; fillingSound = false; return; }
            _w.DeathSound = pick;
        };
        fillingSound = true; FillSounds(); fillingSound = false;

        var player = new MediaPlayer();
        player.MediaFailed += (_, _) => StatusText.Text = T("Windows can't preview .ogg files on this PC, but Roblox will still play your sound.");
        var play = Tool("Play", async () =>
        {
            if (_w.DeathSound.StartsWith("fs:"))
            {
                var id = _w.DeathSound[3..];
                var err = await Mods.DownloadPreviewAsync(id);
                if (err != null) { StatusText.Text = F("Couldn't download the sound: {0}", err); return; }
                try { new System.Media.SoundPlayer(Mods.PreviewFile(id)).Play(); }
                catch (Exception e) { StatusText.Text = e.Message; }
            }
            else if (_w.DeathSound == "my")
            {
                try { player.Open(new Uri(Mods.MySound)); player.Volume = 1; player.Play(); }
                catch { StatusText.Text = T("Windows can't preview .ogg files on this PC, but Roblox will still play your sound."); }
            }
            else StatusText.Text = T("Pick a sound first.");
        });
        var ownSound = Tool("Choose .ogg…", () =>
        {
            var dlg = new Microsoft.Win32.OpenFileDialog { Filter = "Ogg (*.ogg)|*.ogg" };
            if (dlg.ShowDialog(this) != true) return;
            var err = Mods.ImportSound(dlg.FileName);
            if (err != null) { StatusText.Text = err; return; }
            if (_w.DeathSound == "" && !ModWarning()) { fillingSound = true; FillSounds(); fillingSound = false; return; }
            _w.DeathSound = "my";
            fillingSound = true; FillSounds(); fillingSound = false;
        });
        var soundRow = new StackPanel { Orientation = Orientation.Horizontal };
        soundRow.Children.Add(soundBox); soundRow.Children.Add(play); soundRow.Children.Add(ownSound);

        Action? refreshCursorSize = null;
        var cursorTiles = new WrapPanel { Margin = new Thickness(0, 4, 0, 0) };
        var cursorBorders = new List<(string id, Border b)>();
        void MarkCursor()
        {
            foreach (var (id, b) in cursorBorders)
            {
                bool on = id == _w.CursorStyle;
                b.BorderThickness = new Thickness(on ? 2 : 1);
                b.SetResourceReference(Border.BorderBrushProperty, on ? "Accent" : "CardLine");
            }
        }
        void FillCursors()
        {
            cursorTiles.Children.Clear(); cursorBorders.Clear();
            void Add(string id, string label, ImageSource? img)
            {
                var pic = new Border { Height = 64, Background = new SolidColorBrush(Color.FromRgb(0x5A, 0x7F, 0xA8)), CornerRadius = new CornerRadius(4, 4, 0, 0) };
                if (img != null) { pic.ClipToBounds = true; pic.Child = new Image { Source = img, Width = 64, Height = 64, RenderTransform = new TranslateTransform(-8, -12) }; }
                else pic.Child = new TextBlock { Text = T("Default"), Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, FontSize = 12 };
                var stack = new StackPanel();
                stack.Children.Add(pic);
                stack.Children.Add(new TextBlock { Text = label, FontSize = 12, Margin = new Thickness(8, 5, 8, 6), TextTrimming = TextTrimming.CharacterEllipsis });
                var b = new Border { Width = 104, Margin = new Thickness(0, 0, 8, 8), CornerRadius = new CornerRadius(5), Child = stack, Cursor = System.Windows.Input.Cursors.Hand };
                b.SetResourceReference(Border.BackgroundProperty, "Card");
                b.MouseLeftButtonUp += (_, _) =>
                {
                    if (id != "" && _w.CursorStyle == "" && !ModWarning()) return;
                    _w.CursorStyle = id; MarkCursor(); refreshCursorSize?.Invoke();
                };
                cursorBorders.Add((id, b));
                cursorTiles.Children.Add(b);
            }
            Add("", T("Roblox default"), null);
            foreach (var cur in Mods.Cursors) Add("fs:" + cur.Id, T(cur.Name), Mods.CursorImage(cur.Id));
            if (File.Exists(Mods.MyCursor))
            {
                try
                {
                    var bmp = new BitmapImage();
                    bmp.BeginInit(); bmp.UriSource = new Uri(Mods.MyCursor); bmp.CacheOption = BitmapCacheOption.OnLoad; bmp.CreateOptions = BitmapCreateOptions.IgnoreImageCache; bmp.EndInit();
                    Add("my", T("Your own"), bmp);
                }
                catch { }
            }
            MarkCursor();
        }
        FillCursors();
        var ownCursor = Tool("Choose PNG…", () =>
        {
            var dlg = new Microsoft.Win32.OpenFileDialog { Filter = T("Pictures") + " (*.png;*.jpg;*.jpeg)|*.png;*.jpg;*.jpeg" };
            if (dlg.ShowDialog(this) != true) return;
            var err = Mods.ImportCursor(dlg.FileName);
            if (err != null) { StatusText.Text = err; return; }
            if (_w.CursorStyle == "" && !ModWarning()) { FillCursors(); return; }
            _w.CursorStyle = "my";
            FillCursors();
            refreshCursorSize?.Invoke();
        });

        var sizePreviewImg = new Image { Stretch = Stretch.Fill, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        RenderOptions.SetBitmapScalingMode(sizePreviewImg, BitmapScalingMode.HighQuality);
        var sizePreviewNote = new TextBlock { Text = T("Pick a cursor to change its size."), Foreground = Brushes.White, FontSize = 12, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center, Margin = new Thickness(10), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        var sizePreviewGrid = new Grid { ClipToBounds = true };
        sizePreviewGrid.Children.Add(sizePreviewImg); sizePreviewGrid.Children.Add(sizePreviewNote);
        var sizePreview = new Border { Width = 150, Height = 150, CornerRadius = new CornerRadius(6), Background = new SolidColorBrush(Color.FromRgb(0x5A, 0x7F, 0xA8)), Child = sizePreviewGrid, Margin = new Thickness(0, 0, 20, 0) };
        var sizeValue = new TextBlock { Width = 50, VerticalAlignment = VerticalAlignment.Center, TextAlignment = TextAlignment.Right };
        var sizeSlider = new Slider
        {
            Minimum = Mods.MinCursorSize, Maximum = Mods.MaxCursorSize, TickFrequency = 10, IsSnapToTickEnabled = true,
            Width = 240, VerticalAlignment = VerticalAlignment.Center, Value = Math.Clamp(_w.CursorSize, Mods.MinCursorSize, Mods.MaxCursorSize)
        };
        ImageSource? SelectedCursorImage()
        {
            if (_w.CursorStyle.StartsWith("fs:")) return Mods.CursorImage(_w.CursorStyle[3..]);
            if (_w.CursorStyle == "my" && File.Exists(Mods.MyCursor))
            {
                try
                {
                    var bmp = new BitmapImage();
                    bmp.BeginInit(); bmp.UriSource = new Uri(Mods.MyCursor); bmp.CacheOption = BitmapCacheOption.OnLoad; bmp.CreateOptions = BitmapCreateOptions.IgnoreImageCache; bmp.EndInit();
                    return bmp;
                }
                catch { }
            }
            return null;
        }
        void ShowCursorSize()
        {
            int pct = (int)sizeSlider.Value;
            sizeValue.Text = pct + "%";
            var img = SelectedCursorImage();
            sizeSlider.IsEnabled = img != null;
            sizePreviewImg.Source = img;
            sizePreviewImg.Visibility = img != null ? Visibility.Visible : Visibility.Collapsed;
            sizePreviewNote.Visibility = img != null ? Visibility.Collapsed : Visibility.Visible;
            sizePreviewImg.Width = sizePreviewImg.Height = 64 * pct / 100.0;
        }
        sizeSlider.ValueChanged += (_, _) => { _w.CursorSize = (int)sizeSlider.Value; ShowCursorSize(); };
        refreshCursorSize = ShowCursorSize;
        ShowCursorSize();

        var sizeLabels = new Grid { Width = 240, Margin = new Thickness(0, 4, 0, 0) };
        var smallLbl = new TextBlock { Text = T("Smaller"), Style = (Style)FindResource("SubText"), HorizontalAlignment = HorizontalAlignment.Left };
        var bigLbl = new TextBlock { Text = T("Bigger"), Style = (Style)FindResource("SubText"), HorizontalAlignment = HorizontalAlignment.Right };
        sizeLabels.Children.Add(smallLbl); sizeLabels.Children.Add(bigLbl);
        var sliderLine = new StackPanel { Orientation = Orientation.Horizontal };
        sliderLine.Children.Add(sizeSlider); sliderLine.Children.Add(sizeValue);
        var sizeControls = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        sizeControls.Children.Add(new TextBlock { Text = T("Cursor size"), FontWeight = FontWeights.SemiBold });
        sizeControls.Children.Add(new TextBlock { Text = T("Drag right to make it bigger, left to make it smaller. The preview shows the real size."), Style = (Style)FindResource("SubText"), TextWrapping = TextWrapping.Wrap, MaxWidth = 300, Margin = new Thickness(0, 2, 0, 10) });
        sizeControls.Children.Add(sliderLine);
        sizeControls.Children.Add(sizeLabels);
        var sizeRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 14, 0, 0) };
        sizeRow.Children.Add(sizePreview); sizeRow.Children.Add(sizeControls);

        var fontStatus = new TextBlock { Style = (Style)FindResource("SubText"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) };
        void ShowFont() => fontStatus.Text = _w.CustomFont && Mods.MyFont != null ? (Mods.MyFontName ?? T("Your font")) : T("Roblox's default font");
        var pickFont = Tool("Choose font…", () =>
        {
            var dlg = new Microsoft.Win32.OpenFileDialog { Filter = T("Fonts") + " (*.ttf;*.otf)|*.ttf;*.otf" };
            if (dlg.ShowDialog(this) != true) return;
            if (!_w.CustomFont && !ModWarning()) return;
            var err = Mods.ImportFont(dlg.FileName);
            if (err != null) { StatusText.Text = err; return; }
            _w.CustomFont = true; ShowFont();
        });
        var resetFont = Tool("Remove", () => { _w.CustomFont = false; ShowFont(); });
        ShowFont();
        var fontRow = new StackPanel { Orientation = Orientation.Horizontal };
        fontRow.Children.Add(fontStatus); fontRow.Children.Add(pickFont); fontRow.Children.Add(resetFont);

        Border Card(string title, string desc, UIElement body, UIElement? extra = null)
        {
            var inner = new StackPanel();
            inner.Children.Add(new TextBlock { Text = T(title), FontSize = 15, FontWeight = FontWeights.SemiBold });
            inner.Children.Add(new TextBlock { Text = T(desc), Style = (Style)FindResource("SubText"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 12) });
            inner.Children.Add(body);
            if (extra != null) inner.Children.Add(extra);
            return new Border { Style = (Style)FindResource("CardBox"), Child = inner, Tag = "row|" + (T(title) + " " + T(desc)).ToLowerInvariant() };
        }

        var cursorExtra = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 0) };
        cursorExtra.Children.Add(ownCursor);
        var cursorBody = new StackPanel();
        cursorBody.Children.Add(cursorTiles); cursorBody.Children.Add(cursorExtra); cursorBody.Children.Add(sizeRow);

        AddPage("Mods", "\uE74C", "Mods", "Change Roblox's death sound, mouse cursor and font.", true,
            warn,
            Card("Death sound", "The sound when your character dies. Pick one of ours or use your own .ogg file.", soundRow),
            Card("Mouse cursor", "The cursor you see in Roblox, also used in shift lock. Pick one of ours or use your own picture.", cursorBody),
            Card("Font", "Use your own font for Roblox's menus and in-game text that uses Roblox's built-in fonts.", fontRow),
            new TextBlock
            {
                Style = (Style)FindResource("SubText"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(4, 6, 0, 0),
                Text = T("Changes apply the next time Roblox starts.")
            });
    }

    void BuildDeployment()
    {
        AddToPage("General", Section("Roblox installation"),
            Row("Open Roblox links with FastStrap", "Makes the Play button on roblox.com start the game through FastStrap, so your settings, FastFlags and sky always apply. FastStrap checks this every time it starts, in case Roblox took the links back.",
                Toggle(() => _w.HandleRobloxLinks, v => _w.HandleRobloxLinks = v)));
    }

    void BuildAppearance()
    {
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
        var flags = Settings.ParseFlags(_w.CustomFlags, out _, true).ToList();
        var selected = new HashSet<string>();
        var rows = new StackPanel();
        var empty = new TextBlock { Style = (Style)FindResource("SubText"), Margin = new Thickness(14, 18, 14, 18), HorizontalAlignment = HorizontalAlignment.Center };
        var count = new TextBlock { Style = (Style)FindResource("SubText"), VerticalAlignment = VerticalAlignment.Center };
        var search = new TextBox { Style = (Style)FindResource("Input"), Height = 34, VerticalContentAlignment = VerticalAlignment.Center, Padding = new Thickness(32, 0, 10, 0) };
        Button removeSel = null!;

        void Store()
        {
            _w.CustomFlags = string.Join("\n", flags.Select(kv => kv.Key + "=" + kv.Value));
        }

        string Json() => "{\n" + string.Join(",\n", flags.Select(kv =>
            "  " + System.Text.Json.JsonSerializer.Serialize(kv.Key) + ": " + System.Text.Json.JsonSerializer.Serialize(kv.Value))) + "\n}";

        void Merge(IEnumerable<KeyValuePair<string, string>> add)
        {
            foreach (var kv in add)
            {
                int at = flags.FindIndex(f => f.Key.Equals(kv.Key, StringComparison.OrdinalIgnoreCase));
                if (at >= 0) flags[at] = kv; else flags.Add(kv);
            }
            Store(); Fill();
        }

        void Fill()
        {
            rows.Children.Clear();
            var q = search.Text.Trim();
            var shown = flags.Where(f => q.Length == 0 || f.Key.Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();
            selected.RemoveWhere(k => flags.All(f => f.Key != k));
            int unlisted = flags.Count(f => !Settings.Allowed.Contains(f.Key));
            count.Text = flags.Count == 0 ? "" : F("{0} flags", flags.Count) + (unlisted > 0 ? " · " + F("{0} not on Roblox's list", unlisted) : "");
            removeSel.IsEnabled = selected.Count > 0;

            if (shown.Count == 0)
            {
                empty.Text = flags.Count == 0 ? T("No FastFlags yet. Click Add to create one.") : T("No flags match your search.");
                rows.Children.Add(empty);
                return;
            }
            for (int i = 0; i < shown.Count; i++)
            {
                var (name, value) = (shown[i].Key, shown[i].Value);
                var pick = new CheckBox { IsChecked = selected.Contains(name), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) };
                pick.Checked += (_, _) => { selected.Add(name); removeSel.IsEnabled = true; };
                pick.Unchecked += (_, _) => { selected.Remove(name); removeSel.IsEnabled = selected.Count > 0; };

                var nameRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                nameRow.Children.Add(new TextBlock { Text = name, FontFamily = new FontFamily("Consolas"), FontSize = 13, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center });
                if (!Settings.Allowed.Contains(name))
                {
                    var badge = RiskBadge(16);
                    ((FrameworkElement)badge).ToolTip = T("Use at own risk. This flag isn't on Roblox's allowed list, so Roblox will probably ignore it.");
                    nameRow.Children.Add(badge);
                }

                var val = new TextBox
                {
                    Style = (Style)FindResource("Input"), Text = value, Width = 150, Height = 30, FontFamily = new FontFamily("Consolas"), FontSize = 13,
                    VerticalContentAlignment = VerticalAlignment.Center, Padding = new Thickness(8, 0, 8, 0)
                };
                val.LostFocus += (_, _) =>
                {
                    int at = flags.FindIndex(f => f.Key == name);
                    var v = Settings.NormalizeFlagValue(val.Text.Trim());
                    if (at >= 0 && v.Length > 0) { flags[at] = new(name, v); val.Text = v; Store(); }
                    else val.Text = at >= 0 ? flags[at].Value : val.Text;
                };

                var del = new Button { Content = "\uE711", FontFamily = new FontFamily("Segoe MDL2 Assets"), FontSize = 11, Style = (Style)FindResource("QuietBtn"), Margin = new Thickness(6, 0, 0, 0), ToolTip = T("Remove") };
                del.Click += (_, _) => { flags.RemoveAll(f => f.Key == name); selected.Remove(name); Store(); Fill(); };

                var g = new Grid { Margin = new Thickness(14, 6, 8, 6) };
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                g.ColumnDefinitions.Add(new ColumnDefinition());
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                g.Children.Add(pick);
                Grid.SetColumn(nameRow, 1); g.Children.Add(nameRow);
                Grid.SetColumn(val, 2); g.Children.Add(val);
                Grid.SetColumn(del, 3); g.Children.Add(del);
                var row = new Border { Child = g, BorderThickness = new Thickness(0, 1, 0, 0) };
                row.SetResourceReference(Border.BorderBrushProperty, "CardLine");
                rows.Children.Add(row);
            }
        }

        Button Bar(string glyph, string label, Action act, bool accent = false)
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal };
            sp.Children.Add(new TextBlock { Text = glyph, FontFamily = new FontFamily("Segoe MDL2 Assets"), FontSize = 12, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) });
            sp.Children.Add(new TextBlock { Text = T(label), VerticalAlignment = VerticalAlignment.Center });
            var b = new Button { Content = sp, Style = (Style)FindResource(accent ? "AccentBtn" : "Btn"), Margin = new Thickness(0, 0, 8, 8), Padding = new Thickness(12, 6, 14, 6) };
            b.Click += (_, _) => act();
            return b;
        }

        var add = Bar("\uE710", "Add", () =>
        {
            var dlg = new FlagDialog { Owner = this };
            if (dlg.ShowDialog() == true) Merge(dlg.Result);
        }, true);
        removeSel = Bar("\uE74D", "Remove selected", () => { flags.RemoveAll(f => selected.Contains(f.Key)); selected.Clear(); Store(); Fill(); });
        var removeAll = Bar("\uE894", "Remove all", () =>
        {
            if (flags.Count == 0) return;
            if (MessageBox.Show(this, T("Remove all custom FastFlags?"), "FastStrap", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
            flags.Clear(); selected.Clear(); Store(); Fill();
        });
        var copy = Bar("\uE8C8", "Copy all", () =>
        {
            try { Clipboard.SetText(Json()); StatusText.Text = T("FastFlags copied as JSON."); } catch { }
        });
        var export = Bar("\uEDE1", "Export", () =>
        {
            var dlg = new Microsoft.Win32.SaveFileDialog { FileName = "FastFlags.json", Filter = "JSON (*.json)|*.json" };
            if (dlg.ShowDialog(this) != true) return;
            try { File.WriteAllText(dlg.FileName, Json()); StatusText.Text = T("FastFlags exported."); } catch (Exception e) { StatusText.Text = e.Message; }
        });
        var import = Bar("\uE8B5", "Import", () =>
        {
            var dlg = new Microsoft.Win32.OpenFileDialog { Filter = T("FastFlag files") + " (*.json;*.txt)|*.json;*.txt|" + T("All files") + " (*.*)|*.*" };
            if (dlg.ShowDialog(this) != true) return;
            try
            {
                var list = FlagDialog.Parse(File.ReadAllText(dlg.FileName), out var err);
                if (err != null) { StatusText.Text = err; return; }
                Merge(list);
                StatusText.Text = F("Imported {0} flags.", list.Count);
            }
            catch (Exception e) { StatusText.Text = e.Message; }
        });

        var toolbar = new WrapPanel();
        foreach (var b in new[] { add, removeSel, removeAll, copy, export, import }) toolbar.Children.Add(b);

        var searchBox = new Grid { Margin = new Thickness(0, 4, 0, 12) };
        searchBox.Children.Add(search);
        var glass = new TextBlock { Text = "\uE721", FontFamily = new FontFamily("Segoe MDL2 Assets"), FontSize = 12, IsHitTestVisible = false, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(11, 0, 0, 0) };
        glass.SetResourceReference(TextBlock.ForegroundProperty, "Sub");
        var hint = new TextBlock { Text = T("Search flags"), FontSize = 13, IsHitTestVisible = false, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(32, 0, 0, 0) };
        hint.SetResourceReference(TextBlock.ForegroundProperty, "Sub");
        searchBox.Children.Add(glass); searchBox.Children.Add(hint);
        search.TextChanged += (_, _) => { hint.Visibility = search.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed; Fill(); };

        var head = new Grid { Margin = new Thickness(14, 8, 8, 8) };
        head.ColumnDefinitions.Add(new ColumnDefinition());
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(186) });
        var hn = new TextBlock { Text = T("Name"), FontSize = 12, FontWeight = FontWeights.SemiBold, Margin = new Thickness(26, 0, 0, 0) };
        var hv = new TextBlock { Text = T("Value"), FontSize = 12, FontWeight = FontWeights.SemiBold };
        hn.SetResourceReference(TextBlock.ForegroundProperty, "Sub"); hv.SetResourceReference(TextBlock.ForegroundProperty, "Sub");
        head.Children.Add(hn); Grid.SetColumn(hv, 1); head.Children.Add(hv);

        var table = new Border { CornerRadius = new CornerRadius(6), BorderThickness = new Thickness(1), ClipToBounds = true };
        table.SetResourceReference(Border.BorderBrushProperty, "CardLine");
        table.SetResourceReference(Border.BackgroundProperty, "Control");
        var tableStack = new StackPanel();
        tableStack.Children.Add(head);
        tableStack.Children.Add(new ScrollViewer { MaxHeight = 360, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = rows });
        table.Child = tableStack;

        var titleRow = new DockPanel { Margin = new Thickness(0, 0, 0, 12) };
        DockPanel.SetDock(count, Dock.Right); titleRow.Children.Add(count);
        var t = new StackPanel { Orientation = Orientation.Horizontal };
        t.Children.Add(new TextBlock { Text = T("FastFlag editor"), FontSize = 15, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center });
        t.Children.Add(RiskBadge(18));
        titleRow.Children.Add(t);

        var editor = new StackPanel();
        editor.Children.Add(titleRow);
        editor.Children.Add(toolbar);
        editor.Children.Add(searchBox);
        editor.Children.Add(table);

        var info = new Border
        {
            Style = (Style)FindResource("CardBox"),
            BorderBrush = new SolidColorBrush(Color.FromRgb(0xFF, 0x9F, 0x1A)),
            Child = new TextBlock
            {
                Style = (Style)FindResource("SubText"), TextWrapping = TextWrapping.Wrap,
                Text = T("Use at own risk. You can add any FastFlag here. Since September 2025 Roblox only uses flags on its allowed list and ignores the rest, so flags marked ! will probably do nothing. Wrong values can make Roblox look or run worse; remove the flag to undo it.")
            }
        };

        var allowedList = new TextBlock { Text = string.Join(", ", Settings.Allowed.OrderBy(x => x)), Style = (Style)FindResource("SubText"), TextWrapping = TextWrapping.Wrap, FontFamily = new FontFamily("Consolas"), FontSize = 12, Margin = new Thickness(18, 10, 18, 14) };

        Fill();
        AddPage("Advanced", "\uE90F", "Advanced", "FastFlags and tools for experienced users.", Section("FastFlags"),
            info,
            new Border { Style = (Style)FindResource("CardBox"), Child = editor, Tag = "row|" + (T("FastFlag editor") + " fastflags flags").ToLowerInvariant() },
            Fold("Roblox's allowed flags", "The flags Roblox still uses. Anything else is ignored.", allowedList));
    }

    Button Tool(string label, Action act)
    {
        var b = new Button { Content = T(label), Style = (Style)FindResource("Btn") };
        b.Click += (_, _) => act();
        return b;
    }

    void BuildTools()
    {
        AddToPage("Advanced", Section("Tools"),
            Row("FastStrap folder", "Settings and crash logs live here.", Tool("Open", () => OpenFolder(Bootstrapper.Root))),
            Row("Desktop shortcut", "Puts a FastStrap shortcut on your desktop.", Tool("Create", () =>
            {
                var err = Shortcuts.CreateDesktop();
                StatusText.Text = err == "" ? T("Shortcut created on your desktop.") : F("Couldn't create the shortcut: {0}", err);
            })),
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
                    _orig.ApplyAll(installed);
                    Optimizer.BeforeLaunch(_orig, Path.Combine(installed, "RobloxPlayerBeta.exe"));
                }
                Theme.StoreBackground("");
                Theme.Apply(_orig);
                _skipPrompt = true;
                Close();
            })));
    }

    void AddPage(string name, string glyph, string title, string sub, params UIElement[] content) =>
        AddPage(name, glyph, title, sub, false, content);

    void AddPage(string name, string glyph, string title, string sub, bool beta, params UIElement[] content)
    {
        var page = new StackPanel { Margin = new Thickness(0, 0, 0, 28) };
        var heading = new StackPanel { Orientation = Orientation.Horizontal, Tag = "head" };
        heading.Children.Add(new TextBlock { Text = T(title), Style = (Style)FindResource("PageTitle") });
        if (beta) { heading.Children.Add(BetaTag(12)); heading.Children.Add(RiskBadge(20)); }
        page.Children.Add(heading);
        page.Children.Add(new TextBlock { Text = T(sub), Style = (Style)FindResource("SubText"), Margin = new Thickness(0, 2, 0, 20), Tag = "head" });
        foreach (var c in content) page.Children.Add(c);
        page.Visibility = Visibility.Collapsed;
        PageHost.Children.Add(page);
        _pages[name] = page;

        var label = new StackPanel { Orientation = Orientation.Horizontal };
        label.Children.Add(new TextBlock { FontFamily = new FontFamily("Segoe MDL2 Assets"), Text = glyph, Width = 30, VerticalAlignment = VerticalAlignment.Center });
        label.Children.Add(new TextBlock { Text = T(title), VerticalAlignment = VerticalAlignment.Center });
        if (beta) label.Children.Add(BetaTag(10));
        if (name == "Skies" || name == "Mods") label.Children.Add(RiskBadge(15));
        var rb = new RadioButton { GroupName = "nav", Style = (Style)FindResource("Nav"), Content = label };
        rb.Checked += (_, _) => { _current = name; if (SearchBox.Text.Length > 0) SearchBox.Text = ""; else ShowPage(name); };
        NavPanel.Children.Add(rb);
        _nav[name] = rb;
    }

    string _current = "Graphics";

    void NavSeparator()
    {
        var line = new Border { Height = 1, Margin = new Thickness(20, 8, 20, 8) };
        line.SetResourceReference(Border.BackgroundProperty, "Stroke");
        NavPanel.Children.Add(line);
    }

    void AddToPage(string name, params UIElement[] content)
    {
        var page = (StackPanel)_pages[name];
        foreach (var c in content) page.Children.Add(c);
    }

    void ShowPage(string name)
    {
        foreach (var kv in _pages)
            kv.Value.Visibility = kv.Key == name ? Visibility.Visible : Visibility.Collapsed;
    }

    void Search(string query)
    {
        SearchHint.Visibility = query.Length == 0 && !SearchBox.IsKeyboardFocused ? Visibility.Visible : Visibility.Collapsed;
        var q = query.Trim().ToLowerInvariant();
        foreach (var page in _pages.Values.Cast<StackPanel>())
        {
            bool any = Filter(page, q, true);
            page.Visibility = q.Length == 0 ? Visibility.Collapsed : any ? Visibility.Visible : Visibility.Collapsed;
        }
        if (q.Length == 0) ShowPage(_current);
        StatusText.Text = q.Length > 0 && _pages.Values.All(p => p.Visibility != Visibility.Visible) ? T("No settings match your search.") : "";
    }

    static bool Filter(Panel panel, string q, bool top)
    {
        bool any = false;
        foreach (UIElement child in panel.Children)
        {
            var tag = (child as FrameworkElement)?.Tag as string;
            if (q.Length == 0)
            {
                child.Visibility = Visibility.Visible;
                if (tag == "fold") { var f = (StackPanel)child; Filter(f, q, false); f.Children[1].Visibility = Visibility.Collapsed; }
                continue;
            }
            bool show;
            if (tag == "head") show = true;
            else if (tag != null && tag.StartsWith("row|")) show = tag.Contains(q);
            else if (tag == "fold")
            {
                var f = (StackPanel)child;
                var body = (Panel)f.Children[1];
                show = Filter(body, q, false);
                body.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
                f.Children[0].Visibility = Visibility.Collapsed;
            }
            else show = false;
            child.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
            if (show && tag != "head") any = true;
        }
        return any;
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
        return new Border { Style = (Style)FindResource("CardBox"), Child = g, Tag = "row|" + (T(title) + " " + T(desc)).ToLowerInvariant() };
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

    static bool RobloxRunning() => Process.GetProcessesByName("RobloxPlayerBeta").Length > 0;

    bool Save()
    {
        _w.BackgroundImage = Theme.StoreBackground(_w.BackgroundImage);
        if (_w.ActiveProfile != "" && !Profiles.Matches(_w.ActiveProfile, _w)) _w.ActiveProfile = "";
        bool languageChanged = _w.Language != _orig.Language;
        _w.LanguageChosen = true;
        _orig.CopyFrom(_w);
        try { _orig.Save(); }
        catch (Exception ex)
        {
            StatusText.Text = ex.Message;
            MessageBox.Show(this, ex.Message + "\n\n" + T("Close any program that might be using FastStrap's folder, then try again."), "FastStrap");
            return false;
        }
        Settings.Log("saved settings");

        if (_gameMode != Optimizer.GameMode) Optimizer.GameMode = _gameMode;
        if (_noRecording != Optimizer.GameRecordingOff) Optimizer.GameRecordingOff = _noRecording;
        Optimizer.ApplyToRoblox(_orig);
        if (_orig.HandleRobloxLinks) Bootstrapper.ClaimProtocols();
        _ = Skies.SyncAsync(_orig.SkyChoice);
        _ = Mods.SyncAsync(_orig);
        if (RobloxRunning())
        {
            Filters.Start(_orig);
            GameWatcher.StartForRunning(_orig);
            if (_orig.AfkWarning) AfkWarning.Start(_orig); else AfkWarning.Stop();
            PlayHelpers.Start(_orig);
            Tray.Show();
        }

        var dir = Bootstrapper.NewestInstalled();
        var applyErr = _orig.ApplyAll(dir);
        if (dir != null) Optimizer.BeforeLaunch(_orig, Path.Combine(dir, "RobloxPlayerBeta.exe"));
        if (!Skies.RobloxInstalls().Any())
            StatusText.Text = T("Saved. Your settings are applied the first time you launch Roblox.");
        else
            StatusText.Text = applyErr != "" ? applyErr
                : RobloxRunning() ? T("Saved and applied. Roblox is open: close it and launch again for changes to take effect.")
                : T("Saved and applied. Changes take effect next time Roblox starts.");

        if (languageChanged)
            OfferRestart("FastStrap needs to restart to switch the language. Restart now?", "The new language is used the next time FastStrap starts.");
        return true;
    }

    void OfferRestart(string question, string later)
    {
        Loc.Load(_orig.Language);
        bool busy = !Optimizer.Session.IsCompleted || !Filters.Session.IsCompleted || !GameWatcher.Session.IsCompleted || !AfkWarning.Session.IsCompleted || !PlayHelpers.Session.IsCompleted;
        if (busy)
        {
            MessageBox.Show(this, T(later), "FastStrap");
            return;
        }
        if (MessageBox.Show(this, T(question), "FastStrap",
                MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        try { Process.Start(new ProcessStartInfo(Environment.ProcessPath!, "--restart") { UseShellExecute = false }); } catch { return; }
        _skipPrompt = true;
        Application.Current.Shutdown();
    }
}
