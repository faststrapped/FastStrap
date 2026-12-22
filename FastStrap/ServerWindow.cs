using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace FastStrap;

/// Server finder: lists a game's public servers (from Roblox's public server list) sorted by
/// ping or player count, and joins the one you pick with Roblox's official join link.
public sealed class ServerWindow : Window
{
    /// The join link picked by the user, read by the home screen after this window closes.
    public string? ChosenUri { get; private set; }
    long? _placeId;
    List<RobloxGames.Server> _servers = new();
    string _sort = "ping";

    readonly TextBox _input;
    readonly Image _icon;
    readonly TextBlock _name, _creator, _status;
    readonly StackPanel _rows;
    readonly Button _refresh, _playAny;
    readonly Border _header;

    public ServerWindow(long? placeId)
    {
        Title = T("Server finder");
        Width = 640; Height = 600; MinWidth = 520; MinHeight = 420;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        FontFamily = new FontFamily("Segoe UI"); FontSize = 14;
        SetResourceReference(BackgroundProperty, "Bg");
        SetResourceReference(TextElement.ForegroundProperty, "Fg");
        try { Icon = new BitmapImage(new Uri("pack://application:,,,/FastStrap.ico")); } catch { }
        Theme.DarkTitleBar(this);

        var root = new DockPanel { Margin = new Thickness(22, 18, 22, 18) };

        // search box: a game link or place ID
        var search = new Grid { Margin = new Thickness(0, 0, 0, 12) };
        search.ColumnDefinitions.Add(new ColumnDefinition());
        search.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        _input = new TextBox { VerticalContentAlignment = VerticalAlignment.Center, ToolTip = T("Paste a game link or place ID") };
        _input.SetResourceReference(StyleProperty, "Input");
        _input.KeyDown += (_, e) => { if (e.Key == Key.Enter) Search(); };
        var go = new Button { Content = T("Search"), Margin = new Thickness(8, 0, 0, 0) };
        go.SetResourceReference(StyleProperty, "AccentBtn");
        go.Click += (_, _) => Search();
        Grid.SetColumn(go, 1);
        search.Children.Add(_input); search.Children.Add(go);
        var hint = new TextBlock { Text = T("Paste a game link or place ID"), FontSize = 12, Margin = new Thickness(2, 0, 0, 6) };
        hint.SetResourceReference(TextBlock.ForegroundProperty, "Sub");
        DockPanel.SetDock(hint, Dock.Top); root.Children.Add(hint);
        DockPanel.SetDock(search, Dock.Top); root.Children.Add(search);

        // game header
        _icon = new Image { Width = 56, Height = 56, Stretch = Stretch.UniformToFill };
        RenderOptions.SetBitmapScalingMode(_icon, BitmapScalingMode.HighQuality);
        var iconBox = new Border { Width = 56, Height = 56, CornerRadius = new CornerRadius(10), ClipToBounds = true, Child = _icon };
        iconBox.SetResourceReference(Border.BackgroundProperty, "Control");
        iconBox.Clip = new RectangleGeometry(new Rect(0, 0, 56, 56), 10, 10);
        _name = new TextBlock { FontSize = 17, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis };
        _creator = new TextBlock { FontSize = 12 };
        _creator.SetResourceReference(TextBlock.ForegroundProperty, "Sub");
        var names = new StackPanel { Margin = new Thickness(14, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        names.Children.Add(_name); names.Children.Add(_creator);
        _playAny = new Button { Content = T("Play"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) };
        _playAny.SetResourceReference(StyleProperty, "Btn");
        _playAny.ToolTip = T("Join any server, like the Play button on the website.");
        _playAny.Click += (_, _) => { if (_placeId is long id) Join(RobloxGames.JoinUri(id)); };
        var head = new Grid();
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        head.ColumnDefinitions.Add(new ColumnDefinition());
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        head.Children.Add(iconBox);
        Grid.SetColumn(names, 1); head.Children.Add(names);
        Grid.SetColumn(_playAny, 2); head.Children.Add(_playAny);
        _header = new Border { CornerRadius = new CornerRadius(10), Padding = new Thickness(12), Margin = new Thickness(0, 0, 0, 12), Child = head, Visibility = Visibility.Collapsed };
        _header.SetResourceReference(Border.BackgroundProperty, "Card");
        DockPanel.SetDock(_header, Dock.Top); root.Children.Add(_header);

        // sort + refresh
        var bar = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
        _refresh = new Button { Content = T("Refresh") };
        _refresh.SetResourceReference(StyleProperty, "Btn");
        _refresh.Click += (_, _) => Load();
        DockPanel.SetDock(_refresh, Dock.Right); bar.Children.Add(_refresh);
        var sorts = new WrapPanel { VerticalAlignment = VerticalAlignment.Center };
        foreach (var (key, label) in new[] { ("ping", "Lowest ping"), ("few", "Fewest players"), ("many", "Most players") })
        {
            var rb = new RadioButton { Content = T(label), GroupName = "serverSort", IsChecked = key == _sort, Margin = new Thickness(0, 0, 6, 0) };
            rb.SetResourceReference(StyleProperty, "Seg");
            rb.Checked += (_, _) => { _sort = key; ShowRows(); };
            sorts.Children.Add(rb);
        }
        bar.Children.Add(sorts);
        DockPanel.SetDock(bar, Dock.Top); root.Children.Add(bar);

        // footnote
        var note = new TextBlock
        {
            Text = T("Ping is the average of the players already on that server. Low ping usually means a healthy server near you, but your own ping can differ."),
            FontSize = 11, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(2, 10, 0, 0)
        };
        note.SetResourceReference(TextBlock.ForegroundProperty, "Sub");
        DockPanel.SetDock(note, Dock.Bottom); root.Children.Add(note);

        _status = new TextBlock { Margin = new Thickness(2, 0, 0, 8), TextWrapping = TextWrapping.Wrap };
        _status.SetResourceReference(TextBlock.ForegroundProperty, "Sub");
        DockPanel.SetDock(_status, Dock.Top); root.Children.Add(_status);

        _rows = new StackPanel();
        root.Children.Add(new ScrollViewer { Content = _rows, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });

        Content = root;
        _refresh.IsEnabled = false;

        if (placeId is long p) { _input.Text = p.ToString(); _placeId = p; Loaded += (_, _) => Load(); }
        else
        {
            _status.Text = T("Pick a recent game on the home screen, or paste a game link above.");
            Loaded += (_, _) => _input.Focus();
        }
    }

    void Search()
    {
        var id = RobloxGames.ParsePlaceId(_input.Text);
        if (id == null) { _status.Text = T("That doesn't look like a game link or place ID."); return; }
        _placeId = id;
        Load();
    }

    async void Load()
    {
        if (_placeId is not long id) return;
        _refresh.IsEnabled = false;
        _rows.Children.Clear();
        _status.Text = T("Loading servers…");

        var game = await RobloxGames.GetAsync(id);
        if (game == null)
        {
            _header.Visibility = Visibility.Collapsed;
            _status.Text = T("Couldn't find that game. Check the link or your internet connection.");
            _refresh.IsEnabled = true;
            return;
        }
        _header.Visibility = Visibility.Visible;
        _name.Text = game.Name;
        _creator.Text = game.Creator != "" ? F("by {0}", game.Creator) : "";
        _icon.Source = Thumb(game.IconUrl, 112);

        try
        {
            _servers = await RobloxGames.ServersAsync(id);
            ShowRows();
        }
        catch (RobloxGames.RateLimitedException)
        {
            _status.Text = T("Roblox is limiting how often servers can be listed. Try again in a minute.");
        }
        catch
        {
            _status.Text = T("Couldn't load servers. Check your internet connection.");
        }
        _refresh.IsEnabled = true;
    }

    void ShowRows()
    {
        _rows.Children.Clear();
        if (_placeId is not long id) return;
        if (_servers.Count == 0) { _status.Text = T("No open public servers right now."); return; }

        IEnumerable<RobloxGames.Server> list = _sort switch
        {
            "few" => _servers.OrderBy(s => s.Playing).ThenBy(s => PingKey(s)),
            "many" => _servers.OrderByDescending(s => s.Playing).ThenBy(s => PingKey(s)),
            _ => _servers.OrderBy(s => PingKey(s)).ThenByDescending(s => s.Playing),
        };
        var shown = list.Take(60).ToList();
        _status.Text = F("{0} open servers found. Showing the best {1}.", _servers.Count, shown.Count);
        foreach (var s in shown) _rows.Children.Add(Row(id, s));
    }

    // servers that report no ping go last
    static int PingKey(RobloxGames.Server s) => s.Ping > 0 ? s.Ping : int.MaxValue;

    UIElement Row(long placeId, RobloxGames.Server s)
    {
        var g = new Grid();
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(150) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        // players: count + fill bar
        var players = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        players.Children.Add(new TextBlock { Text = F("{0} / {1} players", s.Playing, s.MaxPlayers), FontSize = 13 });
        var track = new Border { Height = 4, Width = 120, CornerRadius = new CornerRadius(2), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 5, 0, 0) };
        track.SetResourceReference(Border.BackgroundProperty, "Control");
        var fill = new Border { Height = 4, CornerRadius = new CornerRadius(2), HorizontalAlignment = HorizontalAlignment.Left,
            Width = s.MaxPlayers > 0 ? Math.Max(4, 120.0 * s.Playing / s.MaxPlayers) : 4 };
        fill.SetResourceReference(Border.BackgroundProperty, "Accent");
        track.Child = fill;
        players.Children.Add(track);
        g.Children.Add(players);

        var ping = new TextBlock { Text = s.Ping > 0 ? F("{0} ms", s.Ping) : "–", VerticalAlignment = VerticalAlignment.Center, FontSize = 13 };
        if (s.Ping > 0) ping.Foreground = new SolidColorBrush(s.Ping < 80 ? Color.FromRgb(0x4C, 0xC2, 0x6B) : s.Ping < 160 ? Color.FromRgb(0xE0, 0xB0, 0x3A) : Color.FromRgb(0xE0, 0x5A, 0x4A));
        var pingBox = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        var pingLabel = new TextBlock { Text = T("Ping"), FontSize = 11 };
        pingLabel.SetResourceReference(TextBlock.ForegroundProperty, "Sub");
        pingBox.Children.Add(pingLabel); pingBox.Children.Add(ping);
        Grid.SetColumn(pingBox, 1); g.Children.Add(pingBox);

        var fpsBox = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        var fpsLabel = new TextBlock { Text = T("Server FPS"), FontSize = 11 };
        fpsLabel.SetResourceReference(TextBlock.ForegroundProperty, "Sub");
        fpsBox.Children.Add(fpsLabel);
        fpsBox.Children.Add(new TextBlock { Text = s.Fps > 0 ? Math.Round(s.Fps).ToString() : "–", FontSize = 13 });
        Grid.SetColumn(fpsBox, 2); g.Children.Add(fpsBox);

        var join = new Button { Content = T("Join"), VerticalAlignment = VerticalAlignment.Center };
        join.SetResourceReference(StyleProperty, "AccentBtn");
        join.Click += (_, _) => Join(RobloxGames.JoinUri(placeId, s.Id));
        Grid.SetColumn(join, 3); g.Children.Add(join);

        var card = new Border { CornerRadius = new CornerRadius(8), Padding = new Thickness(14, 10, 10, 10), Margin = new Thickness(0, 0, 6, 6), Child = g };
        card.SetResourceReference(Border.BackgroundProperty, "Card");
        card.MouseEnter += (_, _) => card.SetResourceReference(Border.BackgroundProperty, "CardHover");
        card.MouseLeave += (_, _) => card.SetResourceReference(Border.BackgroundProperty, "Card");
        return card;
    }

    void Join(string uri)
    {
        ChosenUri = uri;
        Close();
    }

    /// A web picture, downloaded by WPF in the background. Null if the address is missing.
    public static BitmapImage? Thumb(string? url, int px)
    {
        if (string.IsNullOrEmpty(url)) return null;
        try
        {
            var b = new BitmapImage();
            b.BeginInit();
            b.UriSource = new Uri(url);
            b.DecodePixelWidth = px;
            b.CacheOption = BitmapCacheOption.OnLoad;
            b.EndInit();
            return b;
        }
        catch { return null; }
    }
}
