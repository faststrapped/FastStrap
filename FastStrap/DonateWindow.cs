using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;

namespace FastStrap;

public sealed class DonateWindow : Window
{
    const string RobuxUrl = "https://www.roblox.com/games/115879016719411/Baseplate#!/store";
    const string PayPalUrl = "https://paypal.me/faststrap";

    public DonateWindow()
    {
        Title = T("Donate");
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

        var heart = new TextBlock
        {
            Text = "\uEB52", FontFamily = new FontFamily("Segoe MDL2 Assets"), FontSize = 40,
            HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 4, 0, 10)
        };
        heart.SetResourceReference(TextBlock.ForegroundProperty, "Accent");

        var title = new TextBlock
        {
            Text = T("Support FastStrap"), FontSize = 22, FontWeight = FontWeights.SemiBold,
            HorizontalAlignment = HorizontalAlignment.Center
        };

        var text = new TextBlock
        {
            Text = T("FastStrap is free. If you like it, a donation helps keep it going. Thank you!"),
            TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 10, 0, 0), MaxWidth = 280, FontSize = 13
        };
        text.SetResourceReference(TextBlock.ForegroundProperty, "Sub");

        var links = new StackPanel { Margin = new Thickness(0, 16, 0, 0) };
        links.Children.Add(AboutWindow.LinkRow("\uE7FC", T("Donate Robux"), T("Buy a game pass on Roblox"), RobuxUrl));
        links.Children.Add(AboutWindow.LinkRow("\uE8C7", T("Donate with PayPal"), "paypal.me/faststrap", PayPalUrl));

        var body = new StackPanel { Margin = new Thickness(26, 26, 26, 18), Width = 290 };
        body.Children.Add(heart);
        body.Children.Add(title);
        body.Children.Add(text);
        body.Children.Add(links);

        var close = new Button
        {
            Content = new TextBlock { Text = "\uE711", FontFamily = new FontFamily("Segoe MDL2 Assets"), FontSize = 11 },
            Width = 28, Height = 28, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, 8, 8, 0), ToolTip = T("Close"), Cursor = Cursors.Hand,
            Template = AboutWindow.CloseTemplate()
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
            Margin = new Thickness(24),
            Effect = new DropShadowEffect { BlurRadius = 28, ShadowDepth = 6, Opacity = 0.45, Color = Colors.Black, Direction = 270 }
        };
        card.SetResourceReference(Border.BackgroundProperty, "SolidBg");
        card.SetResourceReference(Border.BorderBrushProperty, "Stroke");
        card.MouseLeftButtonDown += (_, e) => { if (e.ButtonState == MouseButtonState.Pressed) DragMove(); };
        Content = card;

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
        Deactivated += (_, _) => FadeClose();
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
}
