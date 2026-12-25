using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace FastStrap;

public sealed class PlaytimeWindow : Window
{
    readonly TextBlock _week, _total, _status;
    readonly StackPanel _rows;
    readonly Border _list;

    public PlaytimeWindow()
    {
        Title = T("Playtime");
        Width = 600; Height = 600; MinWidth = 480; MinHeight = 420;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        FontFamily = new FontFamily("Segoe UI"); FontSize = 14;
        SetResourceReference(BackgroundProperty, "Bg");
        SetResourceReference(TextElement.ForegroundProperty, "Fg");
        try { Icon = new BitmapImage(new Uri("pack://application:,,,/FastStrap.ico")); } catch { }
        Theme.DarkTitleBar(this);

        var root = new DockPanel { Margin = new Thickness(24, 20, 24, 20) };

        var title = new TextBlock { Text = T("Playtime"), FontSize = 24, FontWeight = FontWeights.SemiBold };
        DockPanel.SetDock(title, Dock.Top); root.Children.Add(title);
        var sub = new TextBlock { Text = T("Worked out from Roblox's log files on this PC."), FontSize = 13, Margin = new Thickness(0, 2, 0, 16) };
        sub.SetResourceReference(TextBlock.ForegroundProperty, "Sub");
        DockPanel.SetDock(sub, Dock.Top); root.Children.Add(sub);

        var stats = new UniformGrid { Columns = 2, Margin = new Thickness(0, 0, 0, 16) };
        stats.Children.Add(Stat(T("This week"), out _week, new Thickness(0, 0, 6, 0)));
        stats.Children.Add(Stat(T("All time"), out _total, new Thickness(6, 0, 0, 0)));
        DockPanel.SetDock(stats, Dock.Top); root.Children.Add(stats);

        _status = new TextBlock { Text = T("Loading…"), FontSize = 13 };
        _status.SetResourceReference(TextBlock.ForegroundProperty, "Sub");
        DockPanel.SetDock(_status, Dock.Top); root.Children.Add(_status);

        _rows = new StackPanel();
        _list = new Border
        {
            CornerRadius = new CornerRadius(6), BorderThickness = new Thickness(1), VerticalAlignment = VerticalAlignment.Top,
            Visibility = Visibility.Collapsed, Child = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = _rows }
        };
        _list.SetResourceReference(Border.BackgroundProperty, "Card");
        _list.SetResourceReference(Border.BorderBrushProperty, "CardLine");
        root.Children.Add(_list);

        Content = root;
        Loaded += (_, _) => Fill();
    }

    static Border Stat(string label, out TextBlock value, Thickness margin)
    {
        value = new TextBlock { Text = "–", FontSize = 22, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 4, 0, 0) };
        var l = new TextBlock { Text = label, FontSize = 13 };
        l.SetResourceReference(TextBlock.ForegroundProperty, "Sub");
        var sp = new StackPanel();
        sp.Children.Add(l); sp.Children.Add(value);
        var b = new Border { CornerRadius = new CornerRadius(6), Padding = new Thickness(16, 12, 16, 12), Margin = margin, Child = sp };
        b.SetResourceReference(Border.BackgroundProperty, "Card");
        return b;
    }

    async void Fill()
    {
        var plays = await History.PlaytimeAsync();
        var now = DateTime.Now;
        int sinceMonday = ((int)now.DayOfWeek + 6) % 7;
        var weekStart = now.Date.AddDays(-sinceMonday).ToUniversalTime();

        _week.Text = Duration(plays.Where(p => p.StartUtc >= weekStart).Sum(p => (long)p.Seconds));
        _total.Text = Duration(plays.Sum(p => (long)p.Seconds));

        var games = plays.GroupBy(p => p.PlaceId)
            .Select(g => (place: g.Key, week: g.Where(p => p.StartUtc >= weekStart).Sum(p => (long)p.Seconds), total: g.Sum(p => (long)p.Seconds)))
            .OrderByDescending(g => g.week).ThenByDescending(g => g.total).Take(20).ToList();

        if (games.Count == 0)
        {
            _status.Text = T("Play a game and your playtime shows up here.");
            return;
        }
        _status.Text = "";
        _status.Visibility = Visibility.Collapsed;
        _list.Visibility = Visibility.Visible;

        var rows = games.Select((g, i) => (g, row: Row(g.place, g.week, g.total, i == games.Count - 1))).ToList();
        foreach (var r in rows) _rows.Children.Add(r.row.root);
        foreach (var (g, row) in rows)
        {
            var info = await RobloxGames.GetAsync(g.place);
            if (info == null) continue;
            row.name.Text = info.Name;
            row.icon.Source = ServerWindow.Thumb(info.IconUrl, 96);
        }
    }

    (Border root, TextBlock name, Image icon) Row(long place, long week, long total, bool last)
    {
        var icon = new Image { Width = 40, Height = 40, Stretch = Stretch.UniformToFill };
        RenderOptions.SetBitmapScalingMode(icon, BitmapScalingMode.HighQuality);
        var iconBox = new Border { Width = 40, Height = 40, Child = icon, Clip = new RectangleGeometry(new Rect(0, 0, 40, 40), 4, 4) };
        iconBox.SetResourceReference(Border.BackgroundProperty, "Control");

        var name = new TextBlock { Text = F("Place {0}", place), TextTrimming = TextTrimming.CharacterEllipsis };
        var detail = new TextBlock { Text = F("{0} total", Duration(total)), FontSize = 12, Margin = new Thickness(0, 2, 0, 0) };
        detail.SetResourceReference(TextBlock.ForegroundProperty, "Sub");
        var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 12, 0) };
        text.Children.Add(name); text.Children.Add(detail);

        var weekText = new TextBlock { Text = week > 0 ? Duration(week) : "–", VerticalAlignment = VerticalAlignment.Center, FontWeight = FontWeights.SemiBold };
        weekText.ToolTip = T("This week");

        var g = new Grid();
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        g.ColumnDefinitions.Add(new ColumnDefinition());
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        g.Children.Add(iconBox);
        Grid.SetColumn(text, 1); g.Children.Add(text);
        Grid.SetColumn(weekText, 2); g.Children.Add(weekText);

        var root = new Border { Height = 58, Padding = new Thickness(12, 0, 16, 0), Child = g, BorderThickness = new Thickness(0, 0, 0, last ? 0 : 1) };
        root.SetResourceReference(Border.BorderBrushProperty, "CardLine");
        return (root, name, icon);
    }

    static string Duration(long seconds)
    {
        var t = TimeSpan.FromSeconds(seconds);
        if (t.TotalMinutes < 1) return T("Under 1 min");
        if (t.TotalHours < 1) return F("{0} min", (int)t.TotalMinutes);
        return F("{0} h {1} min", (int)t.TotalHours, t.Minutes);
    }
}
