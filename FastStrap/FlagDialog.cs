using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace FastStrap;

public sealed class FlagDialog : Window
{
    public List<KeyValuePair<string, string>> Result { get; } = new();

    readonly TextBox _name, _value, _json;
    readonly StackPanel _single, _bulk;
    readonly TextBlock _error;
    readonly RadioButton _tabSingle;

    public FlagDialog()
    {
        Width = 560; SizeToContent = SizeToContent.Height;
        WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent;
        ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; WindowStartupLocation = WindowStartupLocation.CenterOwner;
        FontFamily = new FontFamily("Segoe UI"); FontSize = 14;
        SetResourceReference(TextElement.ForegroundProperty, "Fg");

        var title = new TextBlock { Text = T("Add FastFlag"), FontSize = 20, FontWeight = FontWeights.SemiBold };

        _tabSingle = Tab(T("Add one"), true);
        var tabBulk = Tab(T("Paste JSON"), false);
        var tabs = new UniformGrid { Columns = 2, Margin = new Thickness(0, 16, 0, 14) };
        tabs.Children.Add(_tabSingle); tabs.Children.Add(tabBulk);

        _name = Input(false); _value = Input(false);
        _single = new StackPanel();
        _single.Children.Add(Label(T("Name")));
        _single.Children.Add(_name);
        _single.Children.Add(Label(T("Value")));
        _single.Children.Add(_value);
        _single.Children.Add(new TextBlock
        {
            Text = T("Example: FIntDebugForceMSAASamples with the value 4."),
            FontSize = 12, Margin = new Thickness(0, 8, 0, 0)
        });
        ((TextBlock)_single.Children[^1]).SetResourceReference(TextBlock.ForegroundProperty, "Sub");

        _json = Input(true);
        _json.Height = 170;
        _json.Text = "{\n  \"FIntDebugForceMSAASamples\": 4\n}";
        var fromFile = new Button { Content = T("Import from file…"), Style = (Style)Application.Current.FindResource("Btn"), Margin = new Thickness(0, 10, 0, 0), HorizontalAlignment = HorizontalAlignment.Stretch };
        fromFile.Click += (_, _) =>
        {
            var dlg = new Microsoft.Win32.OpenFileDialog { Filter = T("FastFlag files") + " (*.json;*.txt)|*.json;*.txt|" + T("All files") + " (*.*)|*.*" };
            if (dlg.ShowDialog(this) != true) return;
            try { _json.Text = File.ReadAllText(dlg.FileName); } catch (Exception e) { _error!.Text = e.Message; }
        };
        _bulk = new StackPanel { Visibility = Visibility.Collapsed };
        _bulk.Children.Add(Label(T("Paste a JSON list of flags, or one name=value per line")));
        _bulk.Children.Add(_json);
        _bulk.Children.Add(fromFile);

        _tabSingle.Checked += (_, _) => { _single.Visibility = Visibility.Visible; _bulk.Visibility = Visibility.Collapsed; };
        tabBulk.Checked += (_, _) => { _single.Visibility = Visibility.Collapsed; _bulk.Visibility = Visibility.Visible; };

        _error = new TextBlock { Foreground = new SolidColorBrush(Color.FromRgb(0xFF, 0x7A, 0x6B)), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 10, 0, 0) };

        var body = new StackPanel { Margin = new Thickness(24, 22, 24, 22) };
        body.Children.Add(title); body.Children.Add(tabs); body.Children.Add(_single); body.Children.Add(_bulk); body.Children.Add(_error);

        var ok = new Button { Content = T("Add"), Style = (Style)Application.Current.FindResource("AccentBtn"), MinWidth = 100, IsDefault = true };
        var cancel = new Button { Content = T("Cancel"), Style = (Style)Application.Current.FindResource("Btn"), MinWidth = 100, IsCancel = true };
        ok.Click += (_, _) => Confirm();
        cancel.Click += (_, _) => Close();
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        buttons.Children.Add(cancel); buttons.Children.Add(ok);
        var footer = new Border { CornerRadius = new CornerRadius(0, 0, 8, 8), Padding = new Thickness(24, 16, 24, 16), Child = buttons };
        footer.SetResourceReference(Border.BackgroundProperty, "Footer");

        var stack = new StackPanel();
        stack.Children.Add(body); stack.Children.Add(footer);
        var card = new Border
        {
            CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(1), Margin = new Thickness(12), Child = stack,
            Effect = new DropShadowEffect { BlurRadius = 24, ShadowDepth = 4, Opacity = 0.45, Color = Colors.Black }
        };
        card.SetResourceReference(Border.BackgroundProperty, "Menu");
        card.SetResourceReference(Border.BorderBrushProperty, "Stroke");
        Content = card;

        MouseLeftButtonDown += (_, e) => { if (e.ButtonState == MouseButtonState.Pressed && e.OriginalSource is not TextBox) try { DragMove(); } catch { } };
        Loaded += (_, _) => _name.Focus();
    }

    static RadioButton Tab(string text, bool on)
    {
        var rb = new RadioButton { Content = text, GroupName = "flagtab", IsChecked = on, Style = (Style)Application.Current.FindResource("Seg"), Margin = new Thickness(2, 0, 2, 0), HorizontalContentAlignment = HorizontalAlignment.Center };
        return rb;
    }

    static TextBlock Label(string text) => new() { Text = text, FontSize = 13, Margin = new Thickness(0, 10, 0, 6) };

    static TextBox Input(bool multi)
    {
        var tb = new TextBox
        {
            Style = (Style)Application.Current.FindResource("Input"), FontFamily = new FontFamily("Consolas"),
            Height = 34, VerticalContentAlignment = VerticalAlignment.Center, Padding = new Thickness(10, 0, 10, 0)
        };
        if (multi)
        {
            tb.AcceptsReturn = true; tb.TextWrapping = TextWrapping.NoWrap; tb.VerticalContentAlignment = VerticalAlignment.Top;
            tb.Padding = new Thickness(10, 8, 10, 8);
            tb.VerticalScrollBarVisibility = ScrollBarVisibility.Auto; tb.HorizontalScrollBarVisibility = ScrollBarVisibility.Auto;
        }
        return tb;
    }

    void Confirm()
    {
        _error.Text = "";
        Result.Clear();
        if (_tabSingle.IsChecked == true)
        {
            var name = _name.Text.Trim().Trim('"');
            var value = _value.Text.Trim().Trim('"');
            if (name.Length == 0 || name.Any(char.IsWhiteSpace)) { _error.Text = T("Enter a flag name without spaces."); return; }
            if (value.Length == 0) { _error.Text = T("Enter a value."); return; }
            Result.Add(new(name, Settings.NormalizeFlagValue(value)));
        }
        else
        {
            var parsed = Parse(_json.Text, out var err);
            if (err != null) { _error.Text = err; return; }
            if (parsed.Count == 0) { _error.Text = T("No flags found."); return; }
            Result.AddRange(parsed);
        }
        DialogResult = true;
    }

    public static List<KeyValuePair<string, string>> Parse(string text, out string? error)
    {
        error = null;
        var list = new List<KeyValuePair<string, string>>();
        var trimmed = text.Trim();
        if (trimmed.StartsWith("{"))
        {
            try
            {
                using var doc = JsonDocument.Parse(trimmed, new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip });
                foreach (var p in doc.RootElement.EnumerateObject())
                {
                    var v = p.Value.ValueKind switch
                    {
                        JsonValueKind.True => "True",
                        JsonValueKind.False => "False",
                        JsonValueKind.String => p.Value.GetString() ?? "",
                        _ => p.Value.GetRawText(),
                    };
                    list.Add(new(p.Name, Settings.NormalizeFlagValue(v)));
                }
            }
            catch (JsonException e) { error = F("That JSON isn't valid: {0}", e.Message.Split('.')[0]); }
            return list;
        }
        foreach (var kv in Settings.ParseFlags(text, out _, true)) list.Add(kv);
        return list;
    }
}
