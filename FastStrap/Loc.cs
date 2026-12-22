global using static FastStrap.Loc;

using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text.Json;
using System.Windows.Markup;

namespace FastStrap;

/// Translations. English is built in: every English sentence is its own key, and anything
/// a language file doesn't translate simply stays English (so nothing can ever go blank).
///
/// To add a language: put a file Languages/<code>.json next to the others, with
/// { "English text": "Translated text", ... }, and add it to Languages below.
public static class Loc
{
    public record Language(string Code, string Name);

    /// Shown in Settings > Appearance, in each language's own name. English first = the default.
    public static readonly Language[] Languages =
    {
        new("en", "English"),
        new("de", "Deutsch"),
        new("es", "Español"),
        new("fr", "Français"),
        new("pt-BR", "Português (Brasil)"),
    };

    static Dictionary<string, string> _map = new();

    public static string CurrentLanguage { get; private set; } = "en";

    /// Loads a language (falls back to English if the code is unknown or its file can't be read).
    public static void Load(string? code)
    {
        _map = new();
        CurrentLanguage = "en";
        if (string.IsNullOrWhiteSpace(code) || code == "en") return;
        try
        {
            using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream($"lang.{code}.json");
            if (s == null) return;
            var map = JsonSerializer.Deserialize<Dictionary<string, string>>(s);
            if (map == null) return;
            _map = map;
            CurrentLanguage = code;
        }
        catch { /* bad file: stay English */ }
    }

    /// Translate a piece of English text.
    public static string T(string english) =>
        english != null && _map.TryGetValue(english, out var t) && !string.IsNullOrEmpty(t) ? t : english ?? "";

    /// Translate text with placeholders, e.g. F("Downloading Roblox ({0} of {1})", 3, 18).
    public static string F(string english, params object?[] args)
    {
        try { return string.Format(T(english), args); }
        catch (FormatException) { return string.Format(english, args); } // a translation with broken {0}s
    }
}

/// XAML: Text="{l:Tr 'Launch Roblox'}"
public sealed class TrExtension : MarkupExtension
{
    public TrExtension() => Text = "";
    public TrExtension(string text) => Text = text;
    public string Text { get; set; }
    public override object ProvideValue(IServiceProvider serviceProvider) => Loc.T(Text);
}
