using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;

namespace FastStrap;

/// Shown once, the first time FastStrap starts: pick a language (English is pre-selected).
/// It can be changed any time later under Settings > Appearance.
public sealed class LanguageWindow : Window
{
    readonly Settings _s;
    string _code;
    readonly TextBlock _title, _sub;
    readonly Button _continue;

    public LanguageWindow(Settings s)
    {
        _s = s;
        _code = Array.Exists(Loc.Languages, l => l.Code == s.Language) ? s.Language : "en";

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

        var logo = new Image
        {
            Source = new BitmapImage(new Uri("pack://application:,,,/FastStrap.png")),
            Width = 64, Height = 64, Margin = new Thickness(0, 0, 0, 12),
            HorizontalAlignment = HorizontalAlignment.Center
        };
        RenderOptions.SetBitmapScalingMode(logo, BitmapScalingMode.HighQuality);

        _title = new TextBlock { FontSize = 22, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center };
        _sub = new TextBlock
        {
            FontSize = 12, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 6, 0, 18), MaxWidth = 280
        };
        _sub.SetResourceReference(TextBlock.ForegroundProperty, "Sub");

        // one big button per language, in its own name
        var list = new StackPanel();
        foreach (var lang in Loc.Languages)
        {
            var rb = new RadioButton
            {
                Content = lang.Name, GroupName = "firstLanguage", IsChecked = lang.Code == _code,
                Margin = new Thickness(0, 0, 0, 6), HorizontalContentAlignment = HorizontalAlignment.Left,
                Padding = new Thickness(16, 10, 16, 10), FocusVisualStyle = null
            };
            rb.SetResourceReference(StyleProperty, "Seg");
            rb.HorizontalAlignment = HorizontalAlignment.Stretch;
            rb.Margin = new Thickness(0, 0, 0, 6);
            rb.Checked += (_, _) => { _code = lang.Code; Loc.Load(_code); Relabel(); };
            list.Children.Add(rb);
        }

        _continue = new Button { Margin = new Thickness(0, 12, 0, 0), HorizontalAlignment = HorizontalAlignment.Stretch, IsDefault = true };
        _continue.SetResourceReference(StyleProperty, "AccentBtn");
        _continue.Margin = new Thickness(0, 12, 0, 0);
        _continue.Click += (_, _) => Finish();

        var body = new StackPanel { Margin = new Thickness(30, 28, 30, 26), Width = 290 };
        body.Children.Add(logo);
        body.Children.Add(_title);
        body.Children.Add(_sub);
        body.Children.Add(list);
        body.Children.Add(_continue);

        var card = new Border
        {
            CornerRadius = new CornerRadius(14), BorderThickness = new Thickness(1), Child = body,
            Margin = new Thickness(24),
            Effect = new DropShadowEffect { BlurRadius = 28, ShadowDepth = 6, Opacity = 0.45, Color = Colors.Black, Direction = 270 }
        };
        card.SetResourceReference(Border.BackgroundProperty, "Bg");
        card.SetResourceReference(Border.BorderBrushProperty, "Stroke");
        card.MouseLeftButtonDown += (_, e) => { if (e.ButtonState == MouseButtonState.Pressed) DragMove(); };
        Content = card;

        Loc.Load(_code);
        Relabel();

        Opacity = 0;
        Loaded += (_, _) => BeginAnimation(OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(200)));
        // closed another way (Alt+F4): keep the current choice so it isn't asked again
        Closing += (_, _) => Save();
    }

    void Relabel()
    {
        _title.Text = T("Choose your language");
        _sub.Text = T("You can change this later in Settings > Appearance.");
        _continue.Content = T("Continue");
    }

    bool _saved;
    void Save()
    {
        if (_saved) return;
        _saved = true;
        _s.Language = _code;
        _s.LanguageChosen = true;
        _s.Save();
        Loc.Load(_code);
    }

    void Finish()
    {
        Save();
        Close();
    }
}
