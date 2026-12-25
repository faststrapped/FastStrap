using System;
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

    public HomeWindow(Settings s)
    {
        _s = s;
        InitializeComponent();
        Theme.DarkTitleBar(this);
        VersionText.Text = F("Version {0}", Updater.CurrentVersionText);

        LaunchBtn.Click += (_, _) => StartLaunch(null);
        StudioBtn.Click += (_, _) => LaunchStudio();
        ServersBtn.Click += (_, _) => OpenServers(null);
        SettingsBtn.Click += (_, _) =>
        {
            var w = new SettingsWindow(_s) { Owner = this };
            w.ShowDialog();
            ShowProfiles();
            ShowRecent();
            if (w.LaunchRequested) StartLaunch(null);
        };
        FindServersLink.Click += (_, _) => OpenServers(null);
        AboutLink.Click += (_, _) => new AboutWindow { Owner = this }.Show();
        DiscordLink.Click += (_, _) => OpenUrl("https://discord.gg/faststrap");
        ProfileBox.SelectionChanged += (_, _) => ProfileChosen();
        Closed += (_, _) => App.Quit();

        ShowProfiles();
        ShowRecent();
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
        if (_s.ActiveProfile != "" && !Profiles.Matches(_s.ActiveProfile, _s)) { _s.ActiveProfile = ""; _s.Save(); }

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

    static void OpenUrl(string url)
    {
        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch { }
    }

    void StartLaunch(string? uri)
    {
        Hide();
        new LaunchWindow(_s, uri).ShowDialog();
        if (_s.CloseAfterLaunch) Close();
        else { Show(); ShowRecent(); }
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
            RecentStatus.Text = T("Games you play show up here, so you can jump back in with one click.");
            return;
        }
        RecentBox.Visibility = Visibility.Visible;
        RecentStatus.Text = "";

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

        var servers = new Button { Content = T("Servers"), Style = (Style)FindResource("Btn"), FontSize = 13 };
        servers.Click += (_, _) => OpenServers(e.PlaceId);
        var play = new Button { Content = T("Play"), Style = (Style)FindResource("AccentBtn"), FontSize = 13 };
        play.Click += (_, _) => StartLaunch(RobloxGames.JoinUri(e.PlaceId));
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        buttons.Children.Add(servers); buttons.Children.Add(play);

        var g = new Grid();
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        g.ColumnDefinitions.Add(new ColumnDefinition());
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        g.Children.Add(iconBox);
        Grid.SetColumn(text, 1); g.Children.Add(text);
        Grid.SetColumn(buttons, 2); g.Children.Add(buttons);

        var root = new Border { Height = 64, Padding = new Thickness(12, 0, 14, 0), Child = g, BorderThickness = new Thickness(0, 0, 0, last ? 0 : 1) };
        root.SetResourceReference(Border.BorderBrushProperty, "CardLine");
        root.SetResourceReference(Border.BackgroundProperty, "Card");
        root.MouseEnter += (_, _) => root.SetResourceReference(Border.BackgroundProperty, "CardHover");
        root.MouseLeave += (_, _) => root.SetResourceReference(Border.BackgroundProperty, "Card");

        var menu = new ContextMenu();
        void Item(string label, Action act)
        {
            var mi = new MenuItem { Header = T(label) };
            mi.Click += (_, _) => act();
            menu.Items.Add(mi);
        }
        Item("Play", () => StartLaunch(RobloxGames.JoinUri(e.PlaceId)));
        Item("Find a server", () => OpenServers(e.PlaceId));
        Item("Copy game link", () => { try { Clipboard.SetText($"https://www.roblox.com/games/{e.PlaceId}"); } catch { } });
        root.ContextMenu = menu;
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
