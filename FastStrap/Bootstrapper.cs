using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;

namespace FastStrap;

/// Progress for the Roblox download. Percent is 0..100; bytes are 0 when unknown.
public record InstallProgress(string Message, double Percent, long BytesDone = 0, long BytesTotal = 0);

public static class Bootstrapper
{
    static readonly HttpClient Http = new();

    public static readonly string Root = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FastStrap");
    public static string VersionsDir => Path.Combine(Root, "Versions");

    // package zip -> folder inside the version directory
    static readonly Dictionary<string, string> Map = new()
    {
        ["RobloxApp.zip"] = "", ["shaders.zip"] = "shaders", ["ssl.zip"] = "ssl",
        ["WebView2.zip"] = "", ["WebView2RuntimeInstaller.zip"] = "WebView2RuntimeInstaller",
        ["content-avatar.zip"] = @"content\avatar", ["content-configs.zip"] = @"content\configs",
        ["content-fonts.zip"] = @"content\fonts", ["content-sky.zip"] = @"content\sky",
        ["content-sounds.zip"] = @"content\sounds", ["content-textures2.zip"] = @"content\textures",
        ["content-models.zip"] = @"content\models",
        ["content-textures3.zip"] = @"PlatformContent\pc\textures",
        ["content-terrain.zip"] = @"PlatformContent\pc\terrain",
        ["content-platform-fonts.zip"] = @"PlatformContent\pc\fonts",
        ["extracontent-luapackages.zip"] = @"ExtraContent\LuaPackages",
        ["extracontent-translations.zip"] = @"ExtraContent\translations",
        ["extracontent-models.zip"] = @"ExtraContent\models",
        ["extracontent-textures.zip"] = @"ExtraContent\textures",
        ["extracontent-places.zip"] = @"ExtraContent\places",
    };

    public static async Task<string> GetLatestVersionAsync()
    {
        var json = await Http.GetStringAsync(
            "https://clientsettingscdn.roblox.com/v2/client-version/WindowsPlayer");
        using var doc = JsonDocument.Parse(json);
        return doc.RootElement.GetProperty("clientVersionUpload").GetString()!;
    }

    public static async Task<string> EnsureInstalledAsync(string version, IProgress<InstallProgress> progress)
    {
        var dir = Path.Combine(VersionsDir, version);
        var exe = Path.Combine(dir, "RobloxPlayerBeta.exe");
        if (File.Exists(exe) && File.Exists(Path.Combine(dir, ".faststrap-ok"))) return dir;

        Directory.CreateDirectory(dir);
        progress.Report(new(T("Getting the file list…"), 0));
        var manifest = await Http.GetStringAsync($"https://setup.rbxcdn.com/{version}-rbxPkgManifest.txt");
        var lines = manifest.Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0).ToArray();

        // format: "v0", then groups of 4 lines: name, md5, packed size, unpacked size
        var pkgs = new List<(string name, string md5, long size)>();
        for (int i = 1; i + 3 < lines.Length; i += 4)
            if (lines[i].EndsWith(".zip") && Map.ContainsKey(lines[i]))
                pkgs.Add((lines[i], lines[i + 1], long.TryParse(lines[i + 2], out var sz) ? sz : 0));

        long total = pkgs.Sum(p => p.size);
        long done = 0;
        var clock = Stopwatch.StartNew();
        long lastReport = -1000;

        double Pct(long bytes, int index) =>
            total > 0 ? bytes * 100.0 / total : index * 100.0 / Math.Max(1, pkgs.Count);

        for (int i = 0; i < pkgs.Count; i++)
        {
            var (name, md5, size) = pkgs[i];
            var label = F("Downloading Roblox ({0} of {1})", i + 1, pkgs.Count);
            progress.Report(new(label, Pct(done, i), done, total));

            int idx = i;
            var bytes = await DownloadAsync($"https://setup.rbxcdn.com/{version}-{name}", got =>
            {
                // don't flood the UI: about 12 updates a second is plenty
                if (clock.ElapsedMilliseconds - lastReport < 80) return;
                lastReport = clock.ElapsedMilliseconds;
                progress.Report(new(label, Pct(done + got, idx), done + got, total));
            });
            done += size > 0 ? size : bytes.Length;

            progress.Report(new(F("Unpacking {0}", name), Pct(done, i + 1), done, total));
            var target = Path.Combine(dir, Map[name]);
            // checksum + unzip off the UI thread, so the window keeps animating
            await Task.Run(() =>
            {
                var got = Convert.ToHexString(MD5.HashData(bytes)).ToLowerInvariant();
                if (got != md5.ToLowerInvariant())
                    throw new InvalidDataException($"Checksum mismatch for {name}");
                Directory.CreateDirectory(target);
                using var ms = new MemoryStream(bytes);
                using var zip = new ZipArchive(ms);
                ExtractSafe(zip, target);
            });
        }

        File.WriteAllText(Path.Combine(dir, "AppSettings.xml"),
            "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<Settings>\n\t<ContentFolder>content</ContentFolder>\n\t<BaseUrl>http://www.roblox.com</BaseUrl>\n</Settings>\n");
        File.WriteAllText(Path.Combine(dir, ".faststrap-ok"), version);
        progress.Report(new("Done", 100, total, total));
        return dir;
    }

    static async Task<byte[]> DownloadAsync(string url, Action<long> onBytes)
    {
        using var resp = await Http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead);
        resp.EnsureSuccessStatusCode();
        await using var stream = await resp.Content.ReadAsStreamAsync();
        using var ms = new MemoryStream(resp.Content.Headers.ContentLength is long len and < int.MaxValue ? (int)len : 0);
        var buf = new byte[81920];
        long got = 0;
        int n;
        while ((n = await stream.ReadAsync(buf)) > 0)
        {
            ms.Write(buf, 0, n);
            got += n;
            onBytes(got);
        }
        return ms.ToArray();
    }

    // Roblox zips use backslashes / leading slashes in entry names, which
    // ZipFile.ExtractToDirectory rejects. Normalise each path, then extract,
    // while still refusing anything that would land outside the target folder.
    static void ExtractSafe(ZipArchive zip, string target)
    {
        var root = Path.GetFullPath(target).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        foreach (var entry in zip.Entries)
        {
            var name = entry.FullName.Replace('\\', '/').TrimStart('/');
            if (name.Length == 0) continue;

            var dest = Path.GetFullPath(Path.Combine(target, name.Replace('/', Path.DirectorySeparatorChar)));
            if (!dest.StartsWith(root, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException($"Blocked unsafe path in package: {entry.FullName}");

            if (name.EndsWith("/"))
            {
                Directory.CreateDirectory(dest);
                continue;
            }
            Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
            entry.ExtractToFile(dest, overwrite: true);
        }
    }

    public static string? NewestInstalled()
    {
        if (!Directory.Exists(VersionsDir)) return null;
        return Directory.GetDirectories(VersionsDir)
            .Where(d => File.Exists(Path.Combine(d, ".faststrap-ok")))
            .OrderByDescending(d => Directory.GetCreationTimeUtc(d))
            .FirstOrDefault();
    }

    public static void WipeVersions()
    {
        try { if (Directory.Exists(VersionsDir)) Directory.Delete(VersionsDir, true); } catch { }
    }

    public static void CleanOldVersions(string keep)
    {
        if (!Directory.Exists(VersionsDir)) return;
        foreach (var d in Directory.GetDirectories(VersionsDir))
            if (Path.GetFileName(d) != keep)
                try { Directory.Delete(d, true); } catch { /* in use */ }
    }

    /// If FastStrap was moved, Roblox links would still point at the old location.
    /// Only touches links that already point at a FastStrap exe.
    public static void RefreshProtocolPath()
    {
        try
        {
            var self = Environment.ProcessPath!;
            foreach (var proto in new[] { "roblox-player", "roblox" })
            {
                using var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey($@"Software\Classes\{proto}\shell\open\command", true);
                var cur = k?.GetValue("") as string;
                if (k != null && cur != null &&
                    cur.Contains("faststrap", StringComparison.OrdinalIgnoreCase) &&
                    !cur.Contains(self, StringComparison.OrdinalIgnoreCase))
                    k.SetValue("", $"\"{self}\" \"%1\"");
            }
        }
        catch { }
    }

    public static void RegisterProtocols()
    {
        var self = Environment.ProcessPath!;
        foreach (var proto in new[] { "roblox-player", "roblox" })
        {
            using var k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey($@"Software\Classes\{proto}");
            k.SetValue("", $"URL: {proto} Protocol");
            k.SetValue("URL Protocol", "");
            using var cmd = k.CreateSubKey(@"shell\open\command");
            cmd.SetValue("", $"\"{self}\" \"%1\"");
        }
    }
}
