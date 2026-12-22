using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace FastStrap;

public partial class HomeWindow : Window
{
    readonly Settings _s;

    public HomeWindow(Settings s)
    {
        _s = s;
        InitializeComponent();
        Theme.DarkTitleBar(this);
        VersionText.Text = F("Version {0}", Updater.CurrentVersionText);

        LaunchBtn.Click += (_, _) => StartLaunch(null);
        SettingsBtn.Click += (_, _) =>
        {
            var w = new SettingsWindow(_s) { Owner = this };
            w.ShowDialog();
            ShowProfiles(); // profiles may have been added, removed or changed
            ShowRecent();   // the recent games option may have changed
            if (w.LaunchRequested) StartLaunch(null);
        };
        Closed += (_, _) => App.Quit();
        ShowProfiles();
        ShowRecent();
        FindServersLink.MouseLeftButtonUp += (_, _) => OpenServers(null);
        AboutLink.MouseLeftButtonUp += (_, _) => new AboutWindow { Owner = this }.Show();
    }

    void ShowProfiles()
    {
        ProfileChips.Children.Clear();
        ProfileStatus.Text = "";
        var names = Profiles.List();
        if (names.Length == 0)
        {
            ProfileStatus.Text = T("None yet. Make one in Configure settings > Profiles.");
            return;
        }
        // the active profile only counts while the settings still match it
        if (_s.ActiveProfile != "" && !Profiles.Matches(_s.ActiveProfile, _s)) { _s.ActiveProfile = ""; _s.Save(); }

        foreach (var name in names)
        {
            var chip = new System.Windows.Controls.RadioButton
            {
                Content = name, GroupName = "homeProfile", Style = (Style)FindResource("Seg"),
                IsChecked = name == _s.ActiveProfile, Margin = new Thickness(0, 0, 6, 6)
            };
            chip.Checked += (_, _) =>
            {
                ProfileStatus.Text = Profiles.Activate(name, _s)
                    ? F("Switched to {0}.", name) + (System.Diagnostics.Process.GetProcessesByName("RobloxPlayerBeta").Length > 0
                        ? " " + T("Restart Roblox for graphics changes.") : "")
                    : F("Couldn't load {0}.", name);
            };
            ProfileChips.Children.Add(chip);
        }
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
        int version = ++_recentVersion;   // a newer refresh wins if two overlap

        var recent = await History.RefreshAsync(6);
        if (version != _recentVersion) return;
        RecentGames.Children.Clear();
        if (recent.Count == 0)
        {
            RecentStatus.Text = T("Games you play show up here, so you can jump back in with one click.");
            return;
        }
        RecentStatus.Text = "";

        var tiles = recent.Select(e => (e, tile: Tile(e))).ToList();
        foreach (var t in tiles) RecentGames.Children.Add(t.tile.root);

        // names and pictures load in after the tiles are on screen
        foreach (var (e, tile) in tiles)
        {
            var g = await RobloxGames.GetAsync(e.PlaceId);
            if (version != _recentVersion) return;
            if (g == null) continue;
            tile.name.Text = g.Name;
            tile.root.ToolTip = g.Creator != "" ? g.Name + "\n" + F("by {0}", g.Creator) : g.Name;
            tile.icon.Source = ServerWindow.Thumb(g.IconUrl, 184);
        }
    }

    (Border root, TextBlock name, Image icon) Tile(History.Entry e)
    {
        var icon = new Image { Width = 92, Height = 92, Stretch = Stretch.UniformToFill };
        RenderOptions.SetBitmapScalingMode(icon, BitmapScalingMode.HighQuality);
        var iconBox = new Border { Width = 92, Height = 92, Child = icon, Clip = new RectangleGeometry(new Rect(0, 0, 92, 92), 8, 8) };
        iconBox.SetResourceReference(Border.BackgroundProperty, "Control");

        var name = new TextBlock
        {
            Text = F("Place {0}", e.PlaceId), FontSize = 12, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 7, 0, 0),
            TextTrimming = TextTrimming.CharacterEllipsis, TextWrapping = TextWrapping.NoWrap
        };
        var when = new TextBlock { Text = Ago(e.LastPlayedUtc), FontSize = 11 };
        when.SetResourceReference(TextBlock.ForegroundProperty, "Sub");

        var servers = new TextBlock { Text = T("Servers"), FontSize = 11, Cursor = Cursors.Hand, Margin = new Thickness(0, 4, 0, 0) };
        servers.SetResourceReference(TextBlock.ForegroundProperty, "Accent");
        servers.MouseLeftButtonUp += (_, ev) => { ev.Handled = true; OpenServers(e.PlaceId); };

        var stack = new StackPanel();
        stack.Children.Add(iconBox); stack.Children.Add(name); stack.Children.Add(when); stack.Children.Add(servers);

        var root = new Border
        {
            Width = 108, Padding = new Thickness(8), Margin = new Thickness(0, 0, 8, 8), CornerRadius = new CornerRadius(10),
            Child = stack, Cursor = Cursors.Hand
        };
        root.SetResourceReference(Border.BackgroundProperty, "Card");
        root.MouseEnter += (_, _) => root.SetResourceReference(Border.BackgroundProperty, "CardHover");
        root.MouseLeave += (_, _) => root.SetResourceReference(Border.BackgroundProperty, "Card");
        root.MouseLeftButtonUp += (_, _) => StartLaunch(RobloxGames.JoinUri(e.PlaceId));

        var menu = new ContextMenu();
        void Item(string text, Action act)
        {
            var mi = new MenuItem { Header = T(text) };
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
