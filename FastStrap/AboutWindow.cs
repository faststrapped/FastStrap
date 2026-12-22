using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;

namespace FastStrap;

/// The "About FastStrap" pop-up: rounded, themed, with links and an update check.
/// Closes when you click anywhere outside it, press Esc, or press the X.
/// Open it with Show(), not ShowDialog(): a dialog would block clicks on the window behind it.
public sealed class AboutWindow : Window
{
    const string Discord = "https://discord.gg/faststrap";
    static string GitHub => "https://github.com/" + Updater.Repo;

    readonly TextBlock _updateText;
    readonly Button _updateBtn;

    public AboutWindow()
    {
        Title = T("About FastStrap");
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ResizeMode = ResizeMode.NoResize;
        SizeToContent = SizeToContent.WidthAndHeight;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ShowInTaskbar = false;
        FontFamily = new FontFamily("Segoe UI");
        FontSize = 14;
        SetResourceReference(TextElement.ForegroundProperty, "Fg");

        // ---- header: logo + name + version
        var logo = new Image
        {
            Source = new BitmapImage(new Uri("pack://application:,,,/FastStrap.png")),
            Width = 64, Height = 64, Margin = new Thickness(0, 0, 0, 10),
            HorizontalAlignment = HorizontalAlignment.Center
        };
        RenderOptions.SetBitmapScalingMode(logo, BitmapScalingMode.HighQuality);

        var name = new TextBlock
        {
            Text = "FastStrap", FontSize = 24, FontWeight = FontWeights.SemiBold,
            HorizontalAlignment = HorizontalAlignment.Center
        };

        var versionText = new TextBlock
        {
            Text = F("Version {0}", Updater.CurrentVersionText), FontSize = 12, FontWeight = FontWeights.SemiBold,
            Foreground = Brushes.Black
        };
        var version = new Border
        {
            CornerRadius = new CornerRadius(10), Padding = new Thickness(10, 3, 10, 4),
            Margin = new Thickness(0, 6, 0, 0), HorizontalAlignment = HorizontalAlignment.Center,
            Child = versionText
        };
        version.SetResourceReference(Border.BackgroundProperty, "Accent");

        var tagline = new TextBlock
        {
            Text = T("A lightweight, feature-packed launcher for Roblox."),
            TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 12, 0, 0), MaxWidth = 280, FontSize = 13
        };

        // ---- links
        var links = new StackPanel { Margin = new Thickness(0, 16, 0, 0) };
        links.Children.Add(LinkRow("\uE774", T("Website & source code"), "github.com/" + Updater.Repo, GitHub));
        links.Children.Add(LinkRow("\uE8BD", T("Community & support"), "discord.gg/faststrap", Discord));

        // ---- update check
        _updateBtn = new Button { Content = T("Check for updates") };
        _updateBtn.SetResourceReference(StyleProperty, "Btn");
        _updateBtn.Margin = new Thickness(0);
        _updateBtn.FocusVisualStyle = null;
        _updateBtn.Click += async (_, _) =>
        {
            _updateBtn.IsEnabled = false;
            _updateText.Text = T("Checking…");
            var rel = await Updater.CheckAsync(8000);
            _updateBtn.IsEnabled = true;
            _updateText.Text = rel == null
                ? T("You're on the newest version.")
                : F("Version {0} is out. It installs the next time you launch Roblox.", rel.Version.ToString(3));
        };
        _updateText = new TextBlock
        {
            TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center, FontSize = 12,
            Margin = new Thickness(0, 6, 0, 0), MaxWidth = 280
        };
        _updateText.SetResourceReference(TextBlock.ForegroundProperty, "Sub");

        var update = new StackPanel { Margin = new Thickness(0, 10, 0, 0), HorizontalAlignment = HorizontalAlignment.Center };
        update.Children.Add(_updateBtn);
        update.Children.Add(_updateText);

        // ---- footer
        var legal = new TextBlock
        {
            Text = "© 2026 FastStrap. " + T("All rights reserved.") + "\n" + T("Not affiliated with Roblox Corporation."),
            FontSize = 11, TextAlignment = TextAlignment.Center, Margin = new Thickness(0, 14, 0, 0)
        };
        legal.SetResourceReference(TextBlock.ForegroundProperty, "Sub");

        var body = new StackPanel { Margin = new Thickness(26, 26, 26, 20), Width = 290 };
        body.Children.Add(logo);
        body.Children.Add(name);
        body.Children.Add(version);
        body.Children.Add(tagline);
        body.Children.Add(links);
        body.Children.Add(update);
        body.Children.Add(legal);

        // ---- close button (top right)
        var close = new Button
        {
            Content = new TextBlock { Text = "\uE711", FontFamily = new FontFamily("Segoe MDL2 Assets"), FontSize = 11 },
            Width = 28, Height = 28, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, 8, 8, 0), ToolTip = T("Close"), Cursor = Cursors.Hand,
            Template = CloseTemplate()
        };
        close.SetResourceReference(ForegroundProperty, "Fg");
        close.FocusVisualStyle = null;
        close.Click += (_, _) => FadeClose();

        var grid = new Grid();
        grid.Children.Add(body);
        grid.Children.Add(close);

        var card = new Border
        {
            CornerRadius = new CornerRadius(14), BorderThickness = new Thickness(1), Child = grid,
            Margin = new Thickness(24), // room for the shadow
            Effect = new DropShadowEffect { BlurRadius = 28, ShadowDepth = 6, Opacity = 0.45, Color = Colors.Black, Direction = 270 }
        };
        card.SetResourceReference(Border.BackgroundProperty, "Bg");
        card.SetResourceReference(Border.BorderBrushProperty, "Stroke");
        card.MouseLeftButtonDown += (_, e) => { if (e.ButtonState == MouseButtonState.Pressed) DragMove(); };
        Content = card;

        // open with a quick fade + lift; Esc closes
        Opacity = 0;
        card.RenderTransformOrigin = new Point(0.5, 0.5);
        var scale = new ScaleTransform(0.96, 0.96);
        card.RenderTransform = scale;
        Loaded += (_, _) =>
        {
            var d = TimeSpan.FromMilliseconds(180);
            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            BeginAnimation(OpacityProperty, new DoubleAnimation(1, d) { EasingFunction = ease });
            scale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(1, d) { EasingFunction = ease });
            scale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(1, d) { EasingFunction = ease });
        };
        KeyDown += (_, e) => { if (e.Key == Key.Escape) FadeClose(); };
        Deactivated += (_, _) => FadeClose();   // clicked anywhere outside the pop-up
    }

    bool _closing;
    void FadeClose()
    {
        if (_closing) return;
        _closing = true;
        var a = new DoubleAnimation(0, TimeSpan.FromMilliseconds(120));
        a.Completed += (_, _) => Close();
        BeginAnimation(OpacityProperty, a);
    }

    /// One clickable row: icon, title, address, arrow. Lights up on hover.
    static Border LinkRow(string glyph, string title, string shown, string url)
    {
        var icon = new TextBlock
        {
            Text = glyph, FontFamily = new FontFamily("Segoe MDL2 Assets"), FontSize = 16,
            VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0)
        };
        icon.SetResourceReference(TextBlock.ForegroundProperty, "Accent");

        var texts = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        texts.Children.Add(new TextBlock { Text = title, FontWeight = FontWeights.SemiBold, FontSize = 13 });
        var sub = new TextBlock { Text = shown, FontSize = 11 };
        sub.SetResourceReference(TextBlock.ForegroundProperty, "Sub");
        texts.Children.Add(sub);

        var arrow = new TextBlock
        {
            Text = "\uE8A7", FontFamily = new FontFamily("Segoe MDL2 Assets"), FontSize = 12,
            VerticalAlignment = VerticalAlignment.Center
        };
        arrow.SetResourceReference(TextBlock.ForegroundProperty, "Sub");

        var row = new DockPanel();
        DockPanel.SetDock(icon, Dock.Left);
        DockPanel.SetDock(arrow, Dock.Right);
        row.Children.Add(icon);
        row.Children.Add(arrow);
        row.Children.Add(texts);

        var b = new Border
        {
            CornerRadius = new CornerRadius(10), BorderThickness = new Thickness(1), Padding = new Thickness(12, 8, 12, 8),
            Margin = new Thickness(0, 0, 0, 6), Child = row, Cursor = Cursors.Hand, ToolTip = url
        };
        b.SetResourceReference(Border.BackgroundProperty, "Card");
        b.SetResourceReference(Border.BorderBrushProperty, "Stroke");
        b.MouseEnter += (_, _) => b.SetResourceReference(Border.BackgroundProperty, "CardHover");
        b.MouseLeave += (_, _) => b.SetResourceReference(Border.BackgroundProperty, "Card");
        b.MouseLeftButtonUp += (_, _) =>
        {
            try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch { }
        };
        b.MouseLeftButtonDown += (_, e) => e.Handled = true; // don't start dragging the window
        return b;
    }

    static ControlTemplate CloseTemplate()
    {
        var bd = new FrameworkElementFactory(typeof(Border), "bd");
        bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(8));
        bd.SetValue(Border.BackgroundProperty, Brushes.Transparent);
        var cp = new FrameworkElementFactory(typeof(ContentPresenter));
        cp.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Center);
        cp.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
        bd.AppendChild(cp);
        var t = new ControlTemplate(typeof(Button)) { VisualTree = bd };
        var hover = new Trigger { Property = IsMouseOverProperty, Value = true };
        hover.Setters.Add(new Setter(Border.BackgroundProperty, new DynamicResourceExtension("NavHover"), "bd"));
        t.Triggers.Add(hover);
        return t;
    }
}
