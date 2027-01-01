using System;
using System.IO;
using System.Linq;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace FastStrap;

public static class RobloxSettingsFile
{
    static string RobloxDir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Roblox");

    public static string FilePath
    {
        get
        {
            try
            {
                var newest = Directory.Exists(RobloxDir)
                    ? Directory.GetFiles(RobloxDir, "GlobalBasicSettings_*.xml")
                        .Where(f => !Path.GetFileName(f).Contains("Studio", StringComparison.OrdinalIgnoreCase))
                        .Select(f => (file: f, n: int.TryParse(Path.GetFileNameWithoutExtension(f).Split('_').Last(), out var v) ? v : -1))
                        .Where(x => x.n >= 0).OrderByDescending(x => x.n).Select(x => x.file).FirstOrDefault()
                    : null;
                if (newest != null) return newest;
            }
            catch { }
            return Path.Combine(RobloxDir, "GlobalBasicSettings_13.xml");
        }
    }

    static bool RobloxRunning() =>
        System.Diagnostics.Process.GetProcessesByName("RobloxPlayerBeta").Length > 0;

    public static string Apply(Settings s)
    {
        if (s.FpsCap <= 0 && s.QualityLevel <= 0) return "";
        var path = FilePath;
        // Roblox writes this file itself the first time it runs. Never make one up: a file Roblox
        // doesn't like makes it reset every setting it has.
        if (!File.Exists(path)) return "";
        // Roblox rewrites the file when it closes, so changes made while it's open would be lost.
        if (RobloxRunning()) return "";
        try
        {
            var bytes = File.ReadAllBytes(path);
            bool bom = bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF;
            var text = new UTF8Encoding(false).GetString(bytes, bom ? 3 : 0, bytes.Length - (bom ? 3 : 0));
            var original = text;

            if (!text.Contains("UserGameSettings") || !text.Contains("<Properties>"))
                return T("Couldn't find the settings section in Roblox's settings file.");

            if (s.FpsCap > 0) text = SetValue(text, "int", "FramerateCap", s.FpsCap.ToString(CultureInfo.InvariantCulture));
            if (s.QualityLevel > 0) text = SetValue(text, "token", "SavedQualityLevel", s.QualityLevel.ToString(CultureInfo.InvariantCulture));
            if (text == original) return "";

            var backup = path + ".faststrap-backup";
            if (!File.Exists(backup)) File.Copy(path, backup);

            var attrs = File.GetAttributes(path);
            bool readOnly = attrs.HasFlag(FileAttributes.ReadOnly);
            if (readOnly) File.SetAttributes(path, attrs & ~FileAttributes.ReadOnly);

            var body = new UTF8Encoding(false).GetBytes(text);
            var output = bom ? new byte[] { 0xEF, 0xBB, 0xBF }.Concat(body).ToArray() : body;
            var temp = path + ".faststrap-tmp";
            File.WriteAllBytes(temp, output);
            File.Move(temp, path, overwrite: true);

            if (readOnly) File.SetAttributes(path, File.GetAttributes(path) | FileAttributes.ReadOnly);
            return "";
        }
        catch (Exception ex) { return T("Couldn't update Roblox's settings file:") + " " + ex.Message; }
    }

    // Changes only the value between the tags, so the rest of Roblox's file stays byte for byte the same.
    static string SetValue(string text, string type, string name, string value)
    {
        var tag = new Regex($@"(<{type}\s+name=""{Regex.Escape(name)}""\s*>)([^<]*)(</{type}>)");
        if (tag.IsMatch(text)) return tag.Replace(text, m => m.Groups[1].Value + value + m.Groups[3].Value, 1);

        var props = new Regex(@"(<Item\s+class=""UserGameSettings""[^>]*>\s*<Properties>)(\r?\n)([ \t]*)");
        var m = props.Match(text);
        if (!m.Success) return text;
        var line = $"<{type} name=\"{name}\">{value}</{type}>";
        return text[..m.Index] + m.Groups[1].Value + m.Groups[2].Value + m.Groups[3].Value + line + m.Groups[2].Value + m.Groups[3].Value + text[(m.Index + m.Length)..];
    }
}
