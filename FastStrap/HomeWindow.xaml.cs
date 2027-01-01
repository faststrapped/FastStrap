using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;

namespace FastStrap;

public partial class HomeWindow : Window
{
    readonly Settings _s;
    bool _fillingProfiles;
    const int MaxFavorites = 12;

    public HomeWindow(Settings s)
    {
        _s = s;
        InitializeComponent();
        Theme.DarkTitleBar(this);
        VersionText.Text = F("Version {0}", Updater.CurrentVersionText);
        CopyrightRun.Text = $"© {DateTime.Now.Year} FastStrap.";
        ShowGreeting();

        LaunchBtn.Click += (_, _) => StartLaunch(null);
        StudioBtn.Click += (_, _) => LaunchStudio();
        ServersBtn.Click += (_, _) => OpenServers(null);
        SettingsBtn.Click += (_, _) => OpenSettings("Graphics");
        AboutLink.Click += (_, _) => new AboutWindow { Owner = this }.Show();
        DonateLink.Click += (_, _) => new DonateWindow { Owner = this }.Show();
        ProfileBox.SelectionChanged += (_, _) => ProfileChosen();
        Closed += (_, _) => App.Quit();

        ShowProfiles();
        RefreshAll();
        Activated += (_, _) => _s.Refresh();
    }

    void RefreshAll()
    {
        ShowStats();
        ShowFavorites();
        ShowRecent();
    }

    void ShowGreeting()
    {
        var now = DateTime.Now;
        GreetingText.Text = now.Hour is >= 5 and < 12 ? T("Good morning")
            : now.Hour is >= 12 and < 18 ? T("Good afternoon")
            : T("Good evening");
        GreetingSub.Text = now.Month == 1 && now.Day <= 7
            ? T("Happy New Year! Ready when you are.")
            : T("Ready when you are.");
    }

    void OpenSettings(string page)
    {
        _s.Refresh();
        var w = new SettingsWindow(_s, page) { Owner = this };
        w.ShowDialog();
        ShowProfiles();
        RefreshAll();
        if (w.LaunchRequested) StartLaunch(null);
    }

    int _statsVersion;

    async void ShowStats()
    {
        int version = ++_statsVersion;
        StatsGrid.Children.Clear();

        var preset = PcInfo.PresetOf(_s);
        string graphics = preset switch { "MaxFps" => T("Max FPS"), "Performance" => T("Fast"), "Balanced" => T("Balanced"), "Best" => T("High"), _ => T("Custom") };
        string sky = _s.SkyChoice == "" ? T("Roblox default")
            : _s.SkyChoice.StartsWith("my:") ? T("Your own")
            : T(Skies.BuiltIn.FirstOrDefault(k => k.Id == _s.SkyChoice)?.Name ?? T("Custom"));

        var week = StatCard("\uE823", T("This week"), "…", () => new PlaytimeWindow { Owner = this }.ShowDialog());
        StatsGrid.Children.Add(week.root);
        StatsGrid.Children.Add(StatCard("\uE9D9", T("FPS cap"), _s.FpsCap > 0 ? F("{0} FPS", _s.FpsCap) : T("Unchanged"), () => OpenSettings("Graphics")).root);
        StatsGrid.Children.Add(StatCard("\uE7F4", T("Graphics"), graphics, () => OpenSettings("Graphics")).root);
        StatsGrid.Children.Add(StatCard("\uE753", T("Sky"), sky, () => OpenSettings("Skies")).root);

        try
        {
            var plays = await History.PlaytimeAsync();
            if (version != _statsVersion) return;
            var since = DateTime.UtcNow.AddDays(-7);
            var secs = plays.Where(p => p.StartUtc >= since).Sum(p => (long)p.Seconds);
            week.value.Text = Duration(secs);
        }
        catch { week.value.Text = "–"; }
    }

    (Button root, TextBlock value) StatCard(string glyph, string label, string value, Action click)
    {
        var icon = new TextBlock { FontFamily = new FontFamily("Segoe MDL2 Assets"), Text = glyph, FontSize = 14, Margin = new Thickness(0, 0, 0, 8) };
        icon.SetResourceReference(TextBlock.ForegroundProperty, "Accent");
        var lbl = new TextBlock { Text = label, FontSize = 12 };
        lbl.SetResourceReference(TextBlock.ForegroundProperty, "Sub");
        var val = new TextBlock { Text = value, FontSize = 17, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 2, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis };
        var panel = new StackPanel();
        panel.Children.Add(icon); panel.Children.Add(lbl); panel.Children.Add(val);
        var b = new Button { Style = (Style)FindResource("CardButton"), Content = panel, Padding = new Thickness(16, 14, 16, 14), Margin = new Thickness(4, 0, 4, 0) };
        b.Click += (_, _) => click();
        return (b, val);
    }

    static string Duration(long seconds)
    {
        if (seconds < 60) return T("None yet");
        var h = seconds / 3600;
        var m = seconds % 3600 / 60;
        return h > 0 ? F("{0} h {1} min", h, m) : F("{0} min", m);
    }

    bool IsFavorite(long placeId) => _s.Favorites.Contains(placeId);

    void ToggleFavorite(long placeId)
    {
        _s.Refresh();
        var list = new List<long>(_s.Favorites);
        if (!list.Remove(placeId))
        {
            if (list.Count >= MaxFavorites)
            {
                MessageBox.Show(this, F("You can pin up to {0} games. Remove one first.", MaxFavorites), "FastStrap");
                return;
            }
            list.Add(placeId);
        }
        _s.Favorites = list;
        _s.Save();
        ShowFavorites();
        ShowRecent();
    }

    int _favVersion;

    async void ShowFavorites()
    {
        int version = ++_favVersion;
        FavGames.Children.Clear();
        if (_s.Favorites.Count == 0)
        {
            FavStatus.Visibility = Visibility.Visible;
            FavStatus.Text = T("Pin a game with the star next to it in Recent games to keep it here.");
            return;
        }
        FavStatus.Visibility = Visibility.Collapsed;

        var tiles = _s.Favorites.Select(id => (id, tile: FavTile(id))).ToList();
        foreach (var t in tiles) FavGames.Children.Add(t.tile.root);

        foreach (var (id, tile) in tiles)
        {
            var g = await RobloxGames.GetAsync(id);
            if (version != _favVersion) return;
            if (g == null) continue;
            tile.name.Text = g.Name;
            tile.root.ToolTip = g.Creator != "" ? g.Name + "\n" + F("by {0}", g.Creator) : g.Name;
            tile.icon.Source = ServerWindow.Thumb(g.IconUrl, 150);
        }
    }

    (Border root, TextBlock name, Image icon) FavTile(long placeId)
    {
        const double size = 132;
        var icon = new Image { Width = size, Height = size, Stretch = Stretch.UniformToFill };
        RenderOptions.SetBitmapScalingMode(icon, BitmapScalingMode.HighQuality);
        var iconBox = new Border { Width = size, Height = size, Child = icon, Clip = new RectangleGeometry(new Rect(0, 0, size, size), 6, 6) };
        iconBox.SetResourceReference(Border.BackgroundProperty, "Control");

        var name = new TextBlock { Text = F("Place {0}", placeId), TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(2, 8, 2, 8), FontSize = 13 };
        var play = new Button { Content = T("Play"), Style = (Style)FindResource("AccentBtn"), FontSize = 13, Margin = new Thickness(0), HorizontalAlignment = HorizontalAlignment.Stretch };
        play.Click += (_, _) => StartLaunch(RobloxGames.JoinUri(placeId));

        var panel = new StackPanel();
        panel.Children.Add(iconBox); panel.Children.Add(name); panel.Children.Add(play);

        var root = new Border { Width = size + 20, Padding = new Thickness(10), Margin = new Thickness(5, 0, 5, 10), BorderThickness = new Thickness(1), Child = panel };
        root.SetResourceReference(Border.BackgroundProperty, "Card");
        root.SetResourceReference(Border.BorderBrushProperty, "Rim");
        root.SetResourceReference(Border.CornerRadiusProperty, "CardRadius");
        root.MouseEnter += (_, _) => root.SetResourceReference(Border.BackgroundProperty, "CardHover");
        root.MouseLeave += (_, _) => root.SetResourceReference(Border.BackgroundProperty, "Card");
        root.ContextMenu = GameMenu(placeId);
        return (root, name, icon);
    }

    ContextMenu GameMenu(long placeId)
    {
        var menu = new ContextMenu();
        void Item(string label, Action act)
        {
            var mi = new MenuItem { Header = label };
            mi.Click += (_, _) => act();
            menu.Items.Add(mi);
        }
        Item(T("Play"), () => StartLaunch(RobloxGames.JoinUri(placeId)));
        Item(T("Find a server"), () => OpenServers(placeId));
        Item(IsFavorite(placeId) ? T("Remove from favorites") : T("Add to favorites"), () => ToggleFavorite(placeId));
        Item(T("Copy game link"), () => { try { Clipboard.SetText($"https://www.roblox.com/games/{placeId}"); } catch { } });
        return menu;
    }

    void ShowProfiles()
    {
        _fillingProfiles = true;
        ProfileBox.Items.Clear();
        ProfileStatus.Text = "";
        var names = Profiles.List();
        if (names.Length == 0)
        {
            ProfileBox.Items.Add(T("None yet"));
            ProfileBox.SelectedIndex = 0;
            ProfileBox.IsEnabled = false;
            ProfileStatus.Text = T("Make one in Settings > Profiles.");
            _fillingProfiles = false;
            return;
        }
        _s.Refresh();
        if (_s.ActiveProfile != "" && !Profiles.Matches(_s.ActiveProfile, _s)) { _s.ActiveProfile = ""; try { _s.Save(); } catch { } }

        ProfileBox.IsEnabled = true;
        ProfileBox.Items.Add(T("No profile"));
        foreach (var name in names) ProfileBox.Items.Add(name);
        int idx = Array.IndexOf(names, _s.ActiveProfile);
        ProfileBox.SelectedIndex = idx >= 0 ? idx + 1 : 0;
        _fillingProfiles = false;
    }

    void ProfileChosen()
    {
        if (_fillingProfiles || ProfileBox.SelectedIndex <= 0) return;
        var name = (string)ProfileBox.SelectedItem;
        bool robloxOpen = Process.GetProcessesByName("RobloxPlayerBeta").Length > 0;
        ProfileStatus.Text = Profiles.Activate(name, _s)
            ? F("Switched to {0}.", name) + (robloxOpen ? " " + T("Restart Roblox for graphics changes.") : "")
            : F("Couldn't load {0}.", name);
        ShowStats();
    }

    void LaunchStudio()
    {
        using var key = Registry.ClassesRoot.OpenSubKey("roblox-studio");
        if (key == null)
        {
            MessageBox.Show(this, T("Roblox Studio isn't installed on this PC. You can get it from create.roblox.com."), "FastStrap");
            return;
        }
        try { Process.Start(new ProcessStartInfo("roblox-studio:") { UseShellExecute = true }); }
        catch { MessageBox.Show(this, T("Couldn't start Roblox Studio."), "FastStrap"); }
    }

    void StartLaunch(string? uri)
    {
        _s.Refresh();
        Hide();
        new LaunchWindow(_s, uri).ShowDialog();
        if (_s.CloseAfterLaunch) Close();
        else { Show(); RefreshAll(); }
    }

    void OpenServers(long? placeId)
    {
        var w = new ServerWindow(placeId) { Owner = this };
        w.ShowDialog();
        if (w.ChosenUri != null) StartLaunch(w.ChosenUri);
    }

    int _recentVersion;

    async void ShowRecent()
    {
        RecentPanel.Visibility = _s.ShowRecentGames ? Visibility.Visible : Visibility.Collapsed;
        if (!_s.ShowRecentGames) return;
        int version = ++_recentVersion;

        var recent = await History.RefreshAsync(6);
        if (version != _recentVersion) return;
        RecentGames.Children.Clear();
        if (recent.Count == 0)
        {
            RecentBox.Visibility = Visibility.Collapsed;
            RecentStatus.Visibility = Visibility.Visible;
            RecentStatus.Text = T("Games you play show up here, so you can jump back in with one click.");
            return;
        }
        RecentBox.Visibility = Visibility.Visible;
        RecentStatus.Visibility = Visibility.Collapsed;

        var rows = recent.Select((e, i) => (e, row: GameRow(e, i == recent.Count - 1))).ToList();
        foreach (var r in rows) RecentGames.Children.Add(r.row.root);

        foreach (var (e, row) in rows)
        {
            var g = await RobloxGames.GetAsync(e.PlaceId);
            if (version != _recentVersion) return;
            if (g == null) continue;
            row.name.Text = g.Name;
            row.root.ToolTip = g.Creator != "" ? g.Name + "\n" + F("by {0}", g.Creator) : g.Name;
            row.icon.Source = ServerWindow.Thumb(g.IconUrl, 96);
        }
    }

    (Border root, TextBlock name, Image icon) GameRow(History.Entry e, bool last)
    {
        var icon = new Image { Width = 44, Height = 44, Stretch = Stretch.UniformToFill };
        RenderOptions.SetBitmapScalingMode(icon, BitmapScalingMode.HighQuality);
        var iconBox = new Border { Width = 44, Height = 44, Child = icon, Clip = new RectangleGeometry(new Rect(0, 0, 44, 44), 4, 4) };
        iconBox.SetResourceReference(Border.BackgroundProperty, "Control");

        var name = new TextBlock { Text = F("Place {0}", e.PlaceId), TextTrimming = TextTrimming.CharacterEllipsis };
        var when = new TextBlock { Text = Ago(e.LastPlayedUtc), FontSize = 12, Margin = new Thickness(0, 2, 0, 0) };
        when.SetResourceReference(TextBlock.ForegroundProperty, "Sub");
        var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(14, 0, 12, 0) };
        text.Children.Add(name); text.Children.Add(when);

        bool fav = IsFavorite(e.PlaceId);
        var star = new Button
        {
            Style = (Style)FindResource("QuietBtn"), Width = 36, Height = 32, Padding = new Thickness(0), Margin = new Thickness(0, 0, 4, 0),
            ToolTip = fav ? T("Remove from favorites") : T("Add to favorites"),
            Content = new TextBlock { FontFamily = new FontFamily("Segoe MDL2 Assets"), Text = fav ? "\uE735" : "\uE734", FontSize = 15 }
        };
        if (fav) star.SetResourceReference(ForegroundProperty, "Accent");
        star.Click += (_, _) => ToggleFavorite(e.PlaceId);

        var servers = new Button { Content = T("Servers"), Style = (Style)FindResource("Btn"), FontSize = 13 };
        servers.Click += (_, _) => OpenServers(e.PlaceId);
        var play = new Button { Content = T("Play"), Style = (Style)FindResource("AccentBtn"), FontSize = 13 };
        play.Click += (_, _) => StartLaunch(RobloxGames.JoinUri(e.PlaceId));
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        buttons.Children.Add(star); buttons.Children.Add(servers); buttons.Children.Add(play);

        var g = new Grid();
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        g.ColumnDefinitions.Add(new ColumnDefinition());
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        g.Children.Add(iconBox);
        Grid.SetColumn(text, 1); g.Children.Add(text);
        Grid.SetColumn(buttons, 2); g.Children.Add(buttons);

        var root = new Border { Height = 64, Padding = new Thickness(12, 0, 14, 0), Child = g, BorderThickness = new Thickness(0, 0, 0, last ? 0 : 1) };
        root.SetResourceReference(Border.BorderBrushProperty, "CardLine");
        root.Background = Brushes.Transparent;
        root.MouseEnter += (_, _) => root.SetResourceReference(Border.BackgroundProperty, "NavHover");
        root.MouseLeave += (_, _) => root.Background = Brushes.Transparent;
        root.ContextMenu = GameMenu(e.PlaceId);
        return (root, name, icon);
    }

    static string Ago(DateTime utc)
    {
        var d = DateTime.UtcNow - utc;
        if (d.TotalMinutes < 2) return T("Just now");
        if (d.TotalHours < 1) return F("{0} min ago", (int)d.TotalMinutes);
        if (d.TotalDays < 1) return F("{0} h ago", (int)d.TotalHours);
        if (d.TotalDays < 2) return T("Yesterday");
        return F("{0} days ago", (int)d.TotalDays);
    }
}
