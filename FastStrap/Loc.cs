global using static FastStrap.Loc;

using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text.Json;
using System.Windows.Markup;

namespace FastStrap;

public static class Loc
{
    public record Language(string Code, string Name);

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
        catch { }
    }

    public static string T(string english) =>
        english != null && _map.TryGetValue(english, out var t) && !string.IsNullOrEmpty(t) ? t : english ?? "";

    public static string F(string english, params object?[] args)
    {
        try { return string.Format(T(english), args); }
        catch (FormatException) { return string.Format(english, args); }
    }
}

public sealed class TrExtension : MarkupExtension
{
    public TrExtension() => Text = "";
    public TrExtension(string text) => Text = text;
    public string Text { get; set; }
    public override object ProvideValue(IServiceProvider serviceProvider) => Loc.T(Text);
}
