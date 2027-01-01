using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;

namespace FastStrap;

public sealed class UpdateWindow : Window
{
    readonly Updater.Release _rel;
    readonly TextBlock _title, _status;
    readonly Border _track, _fill;
    readonly Button _continue;
    double _percent;

    public bool Updated { get; private set; }

    public UpdateWindow(Updater.Release rel)
    {
        _rel = rel;
        Title = "FastStrap";
        try { Icon = new System.Windows.Media.Imaging.BitmapImage(new Uri("pack://application:,,,/FastStrap.ico")); } catch { }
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
            Source = new System.Windows.Media.Imaging.BitmapImage(new Uri("pack://application:,,,/FastStrap.png")),
            Width = 56, Height = 56, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 4, 0, 16)
        };
        RenderOptions.SetBitmapScalingMode(logo, BitmapScalingMode.HighQuality);

        _title = new TextBlock
        {
            Text = F("Updating to version {0}", rel.Version.ToString(3)),
            FontSize = 20, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center, TextAlignment = TextAlignment.Center
        };

        var versions = new TextBlock
        {
            Text = F("Version {0} → {1}", Updater.CurrentVersionText, rel.Version.ToString(3)),
            FontSize = 12, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 4, 0, 22)
        };
        versions.SetResourceReference(TextBlock.ForegroundProperty, "Sub");

        _fill = new Border { CornerRadius = new CornerRadius(3), HorizontalAlignment = HorizontalAlignment.Left, Width = 0 };
        _fill.SetResourceReference(Border.BackgroundProperty, "Accent");
        _track = new Border { Height = 6, CornerRadius = new CornerRadius(3), Child = _fill };
        _track.SetResourceReference(Border.BackgroundProperty, "Control");
        _track.SizeChanged += (_, _) => ShowPercent();

        _status = new TextBlock
        {
            Text = T("Starting download…"), FontSize = 12, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap,
            HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 10, 0, 0)
        };
        _status.SetResourceReference(TextBlock.ForegroundProperty, "Sub");

        _continue = new Button
        {
            Content = T("Continue without updating"), Style = (Style)FindResource("Btn"),
            HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 16, 0, 0), Visibility = Visibility.Collapsed
        };
        _continue.Click += (_, _) => Close();

        var body = new StackPanel { Width = 340, Margin = new Thickness(30, 28, 30, 26) };
        body.Children.Add(logo);
        body.Children.Add(_title);
        body.Children.Add(versions);
        body.Children.Add(_track);
        body.Children.Add(_status);
        body.Children.Add(_continue);

        var card = new Border
        {
            CornerRadius = new CornerRadius(14), BorderThickness = new Thickness(1), Child = body, Margin = new Thickness(24),
            Effect = new DropShadowEffect { BlurRadius = 28, ShadowDepth = 6, Opacity = 0.45, Color = Colors.Black, Direction = 270 }
        };
        card.SetResourceReference(Border.BackgroundProperty, "SolidBg");
        card.SetResourceReference(Border.BorderBrushProperty, "Stroke");
        card.MouseLeftButtonDown += (_, e) => { if (e.ButtonState == MouseButtonState.Pressed) DragMove(); };
        Content = card;

        Opacity = 0;
        Loaded += async (_, _) =>
        {
            BeginAnimation(OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(180)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
            await RunAsync();
        };
    }

    void ShowPercent() => _fill.Width = Math.Max(0, _track.ActualWidth * _percent / 100);

    async Task RunAsync()
    {
        var progress = new Progress<double>(p =>
        {
            _percent = Math.Clamp(p, 0, 100);
            ShowPercent();
            _status.Text = F("Downloading… {0}%", (int)_percent);
        });

        var err = await Updater.InstallAsync(_rel, progress, Array.Empty<string>());
        if (err == "")
        {
            _percent = 100; ShowPercent();
            _status.Text = T("Done. Restarting FastStrap…");
            Updated = true;
            await Task.Delay(700);
            Close();
            return;
        }

        _title.Text = T("Couldn't update FastStrap");
        _track.Visibility = Visibility.Collapsed;
        _status.Text = err;
        _continue.Visibility = Visibility.Visible;
    }
}
