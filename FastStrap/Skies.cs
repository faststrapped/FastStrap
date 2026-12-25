using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace FastStrap;

public static class Skies
{
    public record Sky(string Id, string Name);

    const string Online = "https://raw.githubusercontent.com/faststrapped/FastStrap/HEAD/Skies/";
    static readonly string[] SkyPaths = { @"content\sky", @"PlatformContent\pc\textures\sky" };
    static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(30) };
    static readonly string[] Faces = { "bk", "dn", "ft", "lf", "rt", "up" };
    static readonly string[] ImageExt = { ".png", ".jpg", ".jpeg", ".bmp" };

    static string Folder => Path.Combine(Bootstrapper.Root, "Skies");
    static string MineDir => Path.Combine(Folder, "mine");
    static string BuiltInDir(string id) => Path.Combine(Folder, "faststrap", id);
    static string Backups => Path.Combine(Bootstrapper.Root, "SkyOriginal");

    public static readonly Sky[] BuiltIn =
    {
        new("sunset-glow", "Sunset Glow"), new("midnight-stars", "Midnight Stars"), new("aurora", "Aurora"),
        new("cotton-candy", "Cotton Candy"), new("deep-space", "Deep Space"), new("clear-day", "Clear Day"),
        new("golden-hour", "Golden Hour"), new("storm", "Storm"), new("blood-moon", "Blood Moon"),
        new("ocean-dusk", "Ocean Dusk"), new("synthwave", "Synthwave"), new("arctic", "Arctic"),
        new("galaxy", "Galaxy"), new("lavender", "Lavender"), new("toxic", "Toxic"),
    };

    public static async Task<List<Sky>> ExtraOnlineAsync()
    {
        try
        {
            var json = await Http.GetStringAsync(Online + "skies.json");
            using var doc = JsonDocument.Parse(json);
            return doc.RootElement.GetProperty("skies").EnumerateArray()
                .Select(e => new Sky(e.GetProperty("id").GetString() ?? "", e.GetProperty("name").GetString() ?? ""))
                .Where(s => s.Id != "" && BuiltIn.All(b => b.Id != s.Id)).ToList();
        }
        catch { return new(); }
    }

    public static Uri ThumbUri(string id) => new(Online + id + "/thumb.jpg");

    public static string[] Mine() =>
        Directory.Exists(MineDir) ? Directory.GetDirectories(MineDir).Select(Path.GetFileName).OfType<string>().OrderBy(n => n).ToArray() : Array.Empty<string>();

    public static string? MinePreview(string name)
    {
        var dir = Path.Combine(MineDir, name);
        return ImageExt.Select(e => Path.Combine(dir, "ft" + e)).FirstOrDefault(File.Exists);
    }

    static string? FaceOf(string fileName)
    {
        var n = Path.GetFileNameWithoutExtension(fileName).ToLowerInvariant();
        (string face, string[] words)[] map =
        {
            ("bk", new[] { "bk", "back" }), ("dn", new[] { "dn", "down", "bottom" }), ("ft", new[] { "ft", "front" }),
            ("lf", new[] { "lf", "left" }), ("rt", new[] { "rt", "right" }), ("up", new[] { "up", "top" }),
        };
        foreach (var (face, words) in map)
            foreach (var w in words)
                if (n == w || n.EndsWith("_" + w) || n.EndsWith("-" + w) || n.EndsWith(" " + w) || n.EndsWith(w) && w.Length > 2)
                    return face;
        return null;
    }

    public static (string? name, string? error) Import(string folder)
    {
        try
        {
            var files = Directory.GetFiles(folder);
            var tex = files.Where(f => f.EndsWith(".tex", StringComparison.OrdinalIgnoreCase)).ToArray();
            var images = files.Where(f => ImageExt.Contains(Path.GetExtension(f).ToLowerInvariant()))
                .Select(f => (file: f, face: FaceOf(f))).Where(x => x.face != null).GroupBy(x => x.face).Select(g => g.First()).ToArray();

            if (tex.Length == 0 && images.Length < 6)
                return (null, T("That folder needs 6 sky pictures (named back, down, front, left, right and up) or Roblox sky files (.tex)."));

            var baseName = Path.GetFileName(folder.TrimEnd('\\', '/'));
            if (string.IsNullOrWhiteSpace(baseName)) baseName = "My sky";
            var name = baseName; int n = 2;
            while (Directory.Exists(Path.Combine(MineDir, name))) name = $"{baseName} {n++}";
            var dest = Path.Combine(MineDir, name);
            Directory.CreateDirectory(dest);

            if (tex.Length > 0)
                foreach (var f in tex) File.Copy(f, Path.Combine(dest, Path.GetFileName(f)));
            else
                foreach (var (file, face) in images) File.Copy(file, Path.Combine(dest, face + Path.GetExtension(file).ToLowerInvariant()));
            return (name, null);
        }
        catch (Exception e) { return (null, e.Message); }
    }

    public static void Delete(string name)
    {
        try { Directory.Delete(Path.Combine(MineDir, name), true); } catch { }
    }

    public static async Task<string?> PrepareAsync(string choice)
    {
        if (!choice.StartsWith("fs:")) return null;
        var id = choice[3..];
        var dir = BuiltInDir(id);
        if (Faces.All(f => File.Exists(Path.Combine(dir, f + ".png")))) return null;
        try
        {
            Directory.CreateDirectory(dir);
            foreach (var f in Faces)
            {
                var bytes = await Http.GetByteArrayAsync(Online + id + "/" + f + ".png");
                await File.WriteAllBytesAsync(Path.Combine(dir, f + ".png"), bytes);
            }
            return null;
        }
        catch (Exception e)
        {
            try { Directory.Delete(dir, true); } catch { }
            return e.Message;
        }
    }

    static string? SourceDir(string choice)
    {
        if (choice.StartsWith("fs:")) return BuiltInDir(choice[3..]);
        if (choice.StartsWith("my:")) return Path.Combine(MineDir, choice[3..]);
        return null;
    }

    static List<string> SkyFolders(string versionDir)
    {
        var found = new List<string>();
        foreach (var p in SkyPaths)
        {
            var dir = Path.Combine(versionDir, p);
            if (Directory.Exists(dir) && Directory.GetFiles(dir).Any(f => Path.GetFileNameWithoutExtension(f).EndsWith("_bk", StringComparison.OrdinalIgnoreCase)))
                found.Add(dir);
        }
        try
        {
            foreach (var f in Directory.GetFiles(versionDir, "sky512_bk.*", SearchOption.AllDirectories))
            {
                var dir = Path.GetDirectoryName(f)!;
                if (!found.Contains(dir, StringComparer.OrdinalIgnoreCase)) found.Add(dir);
            }
        }
        catch { }
        return found;
    }

    public static string? Apply(string versionDir, string choice)
    {
        try
        {
            var targets = SkyFolders(versionDir);
            var root = Path.Combine(Backups, Path.GetFileName(versionDir));
            var src = SourceDir(choice);
            bool on = src != null && Directory.Exists(src) && Directory.GetFiles(src).Length > 0;
            if (targets.Count == 0) { CleanBackups(); return on ? T("Couldn't find Roblox's sky files. Try again after Roblox updates.") : null; }

            foreach (var target in targets)
            {
                var rel = Path.GetRelativePath(versionDir, target).Replace('\\', '_').Replace('/', '_');
                var backup = Path.Combine(root, rel);

                if (Directory.Exists(backup))
                {
                    foreach (var f in Directory.GetFiles(target)) File.Delete(f);
                    foreach (var f in Directory.GetFiles(backup)) File.Copy(f, Path.Combine(target, Path.GetFileName(f)), true);
                    if (!on) Directory.Delete(backup, true);
                }
                if (!on) continue;

                if (!Directory.Exists(backup))
                {
                    Directory.CreateDirectory(backup);
                    foreach (var f in Directory.GetFiles(target)) File.Copy(f, Path.Combine(backup, Path.GetFileName(f)), true);
                }

                var texFiles = Directory.GetFiles(src!, "*.tex");
                if (texFiles.Length > 0)
                {
                    foreach (var f in texFiles)
                    {
                        var dest = Path.Combine(target, Path.GetFileName(f));
                        if (!File.Exists(dest))
                        {
                            var face = FaceOf(f);
                            dest = face == null ? dest : TargetFor(target, face) ?? dest;
                        }
                        File.Copy(f, dest, true);
                    }
                    continue;
                }

                foreach (var face in Faces)
                {
                    var image = ImageExt.Select(e => Path.Combine(src!, face + e)).FirstOrDefault(File.Exists);
                    var dest = TargetFor(target, face);
                    if (image == null || dest == null) continue;
                    var err = WriteLike(image, Path.Combine(backup, Path.GetFileName(dest)), dest);
                    if (err != null)
                    {
                        foreach (var f in Directory.GetFiles(backup)) File.Copy(f, Path.Combine(target, Path.GetFileName(f)), true);
                        return err;
                    }
                }
            }
            if (!on && Directory.Exists(root) && !Directory.EnumerateFileSystemEntries(root).Any()) Directory.Delete(root, true);
            CleanBackups();
            return null;
        }
        catch (Exception e) { return e.Message; }
    }

    static string? TargetFor(string target, string face) =>
        Directory.GetFiles(target).FirstOrDefault(f => Path.GetFileNameWithoutExtension(f).EndsWith("_" + face, StringComparison.OrdinalIgnoreCase));

    static void CleanBackups()
    {
        if (!Directory.Exists(Backups)) return;
        foreach (var old in Directory.GetDirectories(Backups))
            if (!Directory.Exists(Path.Combine(Bootstrapper.VersionsDir, Path.GetFileName(old))))
                try { Directory.Delete(old, true); } catch { }
    }

    static string? WriteLike(string image, string original, string dest)
    {
        var head = new byte[64];
        using (var fs = File.OpenRead(original)) fs.Read(head, 0, head.Length);

        bool dds = head[0] == 'D' && head[1] == 'D' && head[2] == 'S' && head[3] == ' ';
        bool ktx = head[0] == 0xAB && head[1] == 'K' && head[2] == 'T' && head[3] == 'X' && head[5] == '1' && head[6] == '1';
        if (!dds && !ktx) return T("This Roblox version uses a sky format FastStrap can't write yet. Your own .tex sky files still work.");

        int w = dds ? BitConverter.ToInt32(head, 16) : BitConverter.ToInt32(head, 36);
        int h = dds ? BitConverter.ToInt32(head, 12) : BitConverter.ToInt32(head, 40);
        if (w <= 0 || h <= 0 || w > 4096 || h > 4096) { w = 512; h = 512; }

        var px = LoadBgra(image, w, h);
        using var o = new BinaryWriter(File.Create(dest));
        if (dds)
        {
            o.Write(0x20534444u);
            o.Write(124u); o.Write(0x100Fu); o.Write((uint)h); o.Write((uint)w); o.Write((uint)(w * 4));
            o.Write(0u); o.Write(0u);
            for (int i = 0; i < 11; i++) o.Write(0u);
            o.Write(32u); o.Write(0x41u); o.Write(0u); o.Write(32u);
            o.Write(0x00FF0000u); o.Write(0x0000FF00u); o.Write(0x000000FFu); o.Write(0xFF000000u);
            o.Write(0x1000u); o.Write(0u); o.Write(0u); o.Write(0u); o.Write(0u);
            o.Write(px);
        }
        else
        {
            o.Write(new byte[] { 0xAB, 0x4B, 0x54, 0x58, 0x20, 0x31, 0x31, 0xBB, 0x0D, 0x0A, 0x1A, 0x0A });
            o.Write(0x04030201u); o.Write(0x1401u); o.Write(1u); o.Write(0x1908u); o.Write(0x8058u); o.Write(0x1908u);
            o.Write((uint)w); o.Write((uint)h); o.Write(0u); o.Write(0u); o.Write(1u); o.Write(1u); o.Write(0u);
            o.Write((uint)px.Length);
            for (int i = 0; i < px.Length; i += 4) { (px[i], px[i + 2]) = (px[i + 2], px[i]); }
            o.Write(px);
        }
        return null;
    }

    static byte[] LoadBgra(string path, int w, int h)
    {
        using var fs = File.OpenRead(path);
        var dec = BitmapDecoder.Create(fs, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
        BitmapSource src = dec.Frames[0];
        if (src.PixelWidth != w || src.PixelHeight != h)
            src = new TransformedBitmap(src, new ScaleTransform((double)w / src.PixelWidth, (double)h / src.PixelHeight));
        src = new FormatConvertedBitmap(src, PixelFormats.Bgra32, null, 0);
        var px = new byte[w * h * 4];
        src.CopyPixels(px, w * 4, 0);
        return px;
    }
}
