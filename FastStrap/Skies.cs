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
    const string SkyVersion = "4";
    static string BuiltInDir(string id) => Path.Combine(Folder, "faststrap-v" + SkyVersion, id);
    static string Backups => Path.Combine(Bootstrapper.Root, "SkyOriginal");

    public static readonly Sky[] BuiltIn =
    {
        new("fireworks", "Fireworks"), new("first-sunrise", "First Sunrise"), new("earthrise", "Earthrise"),
        new("rainbow-day", "Rainbow Day"), new("thunder-night", "Thunder Night"), new("emerald-nebula", "Emerald Nebula"),
        new("golden-nebula", "Golden Nebula"), new("frozen-dawn", "Frozen Dawn"), new("cloud-kingdom", "Cloud Kingdom"),
        new("midnight-snowfall", "Midnight Snowfall"),
        new("sunset-glow", "Sunset Glow"), new("midnight-stars", "Midnight Stars"), new("aurora", "Aurora"),
        new("cotton-candy", "Cotton Candy"), new("deep-space", "Deep Space"), new("clear-day", "Clear Day"),
        new("golden-hour", "Golden Hour"), new("storm", "Storm"), new("blood-moon", "Blood Moon"),
        new("ocean-dusk", "Ocean Dusk"), new("synthwave", "Synthwave"), new("arctic", "Arctic"),
        new("galaxy", "Galaxy"), new("lavender", "Lavender"), new("toxic", "Toxic"),
        new("starfield", "Starfield"), new("deep-void", "Deep Void"), new("moonlit-night", "Moonlit Night"),
        new("eclipse", "Eclipse"), new("ringed-planet", "Ringed Planet"), new("two-moons", "Two Moons"),
        new("purple-nebula", "Purple Nebula"), new("crimson-nebula", "Crimson Nebula"), new("ice-nebula", "Ice Nebula"),
        new("pink-sunset", "Pink Sunset"), new("twilight", "Twilight"), new("overcast", "Overcast"),
        new("desert-haze", "Desert Haze"), new("hellfire", "Hellfire"), new("neon-night", "Neon Night"),
        new("sakura-dawn", "Sakura Dawn"), new("snowy-night", "Snowy Night"),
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

    public static (string? name, string? error) ImportFile(string file)
    {
        try
        {
            var ext = Path.GetExtension(file).ToLowerInvariant();
            if (ext == ".zip")
            {
                var temp = Path.Combine(Path.GetTempPath(), "FastStrapSky_" + Guid.NewGuid().ToString("N"));
                System.IO.Compression.ZipFile.ExtractToDirectory(file, temp);
                try
                {
                    var dir = Directory.GetFiles(temp, "*.*", SearchOption.AllDirectories)
                        .Where(f => f.EndsWith(".tex", StringComparison.OrdinalIgnoreCase) || FaceOf(f) != null && ImageExt.Contains(Path.GetExtension(f).ToLowerInvariant()))
                        .Select(Path.GetDirectoryName).GroupBy(d => d).OrderByDescending(g => g.Count()).Select(g => g.Key).FirstOrDefault();
                    if (dir == null) return (null, T("That zip doesn't contain a sky."));
                    var named = Path.Combine(Path.GetTempPath(), "FastStrapSky_" + Guid.NewGuid().ToString("N"), Path.GetFileNameWithoutExtension(file));
                    Directory.CreateDirectory(Path.GetDirectoryName(named)!);
                    Directory.Move(dir!, named);
                    return Import(named);
                }
                finally { try { Directory.Delete(temp, true); } catch { } }
            }
            if (ext == ".tex") return Import(Path.GetDirectoryName(file)!);
            if (!ImageExt.Contains(ext)) return (null, T("Pick a 360° picture (PNG or JPG) or a sky pack (.zip)."));

            var folder = Path.GetDirectoryName(file)!;
            if (FaceOf(file) != null && Directory.GetFiles(folder).Count(f => FaceOf(f) != null && ImageExt.Contains(Path.GetExtension(f).ToLowerInvariant())) >= 6)
                return Import(folder);

            return ImportPanorama(file);
        }
        catch (Exception e) { return (null, e.Message); }
    }

    static (string? name, string? error) ImportPanorama(string file)
    {
        var (src, sw, sh) = LoadNative(file);
        if (sw < 256 || sh < 128) return (null, T("That picture is too small for a sky."));

        var baseName = Path.GetFileNameWithoutExtension(file);
        var name = baseName; int n = 2;
        while (Directory.Exists(Path.Combine(MineDir, name))) name = $"{baseName} {n++}";
        var dest = Path.Combine(MineDir, name);
        Directory.CreateDirectory(dest);

        const int N = 1024;
        foreach (var face in Faces)
        {
            var px = new byte[N * N * 4];
            for (int row = 0; row < N; row++)
            {
                double v = 1 - (row + 0.5) / N * 2;
                for (int col = 0; col < N; col++)
                {
                    double u = (col + 0.5) / N * 2 - 1;
                    double x, y, z;
                    switch (face)
                    {
                        case "ft": x = u; y = v; z = -1; break;
                        case "bk": x = -u; y = v; z = 1; break;
                        case "lf": x = 1; y = v; z = u; break;
                        case "rt": x = -1; y = v; z = -u; break;
                        case "up": x = v; y = 1; z = -u; break;
                        default: x = v; y = -1; z = u; break;
                    }
                    double len = Math.Sqrt(x * x + y * y + z * z);
                    double lon = Math.Atan2(x / len, -z / len), lat = Math.Asin(y / len);
                    double fx = (lon / (2 * Math.PI) + 0.5) * sw - 0.5, fy = (0.5 - lat / Math.PI) * sh - 0.5;
                    Sample(src, sw, sh, fx, fy, px, (row * N + col) * 4);
                }
            }
            var bmp = BitmapSource.Create(N, N, 96, 96, PixelFormats.Bgra32, null, px, N * 4);
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(bmp));
            using var fs = File.Create(Path.Combine(dest, face + ".png"));
            enc.Save(fs);
        }
        return (name, null);
    }

    static void Sample(byte[] src, int w, int h, double fx, double fy, byte[] dst, int at)
    {
        int x0 = (int)Math.Floor(fx), y0 = (int)Math.Floor(fy);
        double ax = fx - x0, ay = fy - y0;
        int Wrap(int x) => ((x % w) + w) % w;
        int Clamp(int y) => Math.Clamp(y, 0, h - 1);
        int i00 = (Clamp(y0) * w + Wrap(x0)) * 4, i10 = (Clamp(y0) * w + Wrap(x0 + 1)) * 4;
        int i01 = (Clamp(y0 + 1) * w + Wrap(x0)) * 4, i11 = (Clamp(y0 + 1) * w + Wrap(x0 + 1)) * 4;
        for (int c = 0; c < 3; c++)
        {
            double top = src[i00 + c] * (1 - ax) + src[i10 + c] * ax;
            double bottom = src[i01 + c] * (1 - ax) + src[i11 + c] * ax;
            dst[at + c] = (byte)Math.Clamp(top * (1 - ay) + bottom * ay + 0.5, 0, 255);
        }
        dst[at + 3] = 255;
    }

    static (byte[] px, int w, int h) LoadNative(string path)
    {
        using var fs = File.OpenRead(path);
        var dec = BitmapDecoder.Create(fs, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
        BitmapSource src = dec.Frames[0];
        if (src.PixelWidth > 8192)
            src = new TransformedBitmap(src, new ScaleTransform(8192.0 / src.PixelWidth, 8192.0 / src.PixelWidth));
        src = new FormatConvertedBitmap(src, PixelFormats.Bgra32, null, 0);
        int w = src.PixelWidth, h = src.PixelHeight;
        var px = new byte[w * h * 4];
        src.CopyPixels(px, w * 4, 0);
        return (px, w, h);
    }

    public static void Delete(string name)
    {
        try { Directory.Delete(Path.Combine(MineDir, name), true); } catch { }
    }

    static readonly System.Threading.SemaphoreSlim Gate = new(1, 1);

    public static async Task<string?> SyncAsync(string choice)
    {
        await Gate.WaitAsync();
        try { return await SyncCore(choice); }
        finally { Gate.Release(); }
    }

    static async Task<string?> SyncCore(string choice)
    {
        if (System.Diagnostics.Process.GetProcessesByName("RobloxPlayerBeta").Length > 0) return null;
        if (choice == "" && !HasBackups) return null;
        var err = await PrepareAsync(choice);
        if (err != null) return err;
        var done = new TaskCompletionSource<string?>();
        var worker = new System.Threading.Thread(() =>
        {
            try { done.SetResult(ApplyEverywhere(choice)); }
            catch (Exception e) { done.SetResult(e.Message); }
        });
        worker.SetApartmentState(System.Threading.ApartmentState.STA);
        worker.IsBackground = true;
        worker.Start();
        return await done.Task;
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
                var bytes = await Http.GetByteArrayAsync(Online + id + "/" + f + ".png?v=" + SkyVersion);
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

    static void Restore(string backup, string target)
    {
        var originals = Directory.GetFiles(backup).Select(Path.GetFileName).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var f in Directory.GetFiles(backup)) File.Copy(f, Path.Combine(target, Path.GetFileName(f)), true);
        foreach (var f in Directory.GetFiles(target))
            if (!originals.Contains(Path.GetFileName(f))) try { File.Delete(f); } catch { }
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

    internal static string BackupKey(string versionDir)
    {
        var name = Path.GetFileName(versionDir);
        return versionDir.StartsWith(Bootstrapper.VersionsDir, StringComparison.OrdinalIgnoreCase) ? name : "roblox-" + name;
    }

    internal static IEnumerable<string> RobloxInstalls()
    {
        var roots = new List<string> { Bootstrapper.VersionsDir };
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        roots.Add(Path.Combine(local, "Roblox", "Versions"));
        foreach (var pf in new[] { Environment.SpecialFolder.ProgramFilesX86, Environment.SpecialFolder.ProgramFiles })
        {
            var p = Environment.GetFolderPath(pf);
            if (p.Length > 0) roots.Add(Path.Combine(p, "Roblox", "Versions"));
        }
        foreach (var root in roots.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (!Directory.Exists(root)) continue;
            string[] dirs;
            try { dirs = Directory.GetDirectories(root); } catch { continue; }
            foreach (var d in dirs)
                if (File.Exists(Path.Combine(d, "RobloxPlayerBeta.exe"))) yield return d;
        }
    }

    public static bool HasBackups => Directory.Exists(Backups) && Directory.EnumerateDirectories(Backups).Any();

    public static string? ApplyEverywhere(string choice)
    {
        string? firstError = null;
        int done = 0;
        foreach (var dir in RobloxInstalls())
        {
            string? err = null;
            for (int attempt = 0; attempt < 4; attempt++)
            {
                err = Apply(dir, choice);
                if (err == null) break;
                System.Threading.Thread.Sleep(400);
            }
            if (err == null) done++;
            else { Log($"{dir}: {err}"); firstError ??= err; }
        }
        Log($"applied to {done} Roblox install(s)");
        return done > 0 ? null : firstError;
    }

    public static string? Apply(string versionDir, string choice)
    {
        try
        {
            var targets = SkyFolders(versionDir);
            Log($"apply '{choice}' to {Path.GetFileName(versionDir)}: {targets.Count} sky folder(s): {string.Join(", ", targets.Select(t => Path.GetRelativePath(versionDir, t)))}");
            var root = Path.Combine(Backups, BackupKey(versionDir));
            var src = SourceDir(choice);
            bool on = src != null && Directory.Exists(src) && Directory.GetFiles(src).Length > 0;
            if (targets.Count == 0) { CleanBackups(); return on ? T("Couldn't find Roblox's sky files. Try again after Roblox updates.") : null; }

            foreach (var target in targets)
            {
                var rel = Path.GetRelativePath(versionDir, target).Replace('\\', '_').Replace('/', '_');
                var backup = Path.Combine(root, rel);

                if (Directory.Exists(backup))
                {
                    Restore(backup, target);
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
                    if (err != null) { Restore(backup, target); return err; }
                }
            }
            if (!on && Directory.Exists(root) && !Directory.EnumerateFileSystemEntries(root).Any()) Directory.Delete(root, true);
            CleanBackups();
            Log(on ? "done" : "restored original sky");
            return null;
        }
        catch (Exception e) { Log("error: " + e); return e.Message; }
    }

    static string? TargetFor(string target, string face)
    {
        var matches = Directory.GetFiles(target)
            .Where(f => Path.GetFileNameWithoutExtension(f).EndsWith("_" + face, StringComparison.OrdinalIgnoreCase)).ToArray();
        return matches.FirstOrDefault(f => Path.GetFileName(f).StartsWith("sky", StringComparison.OrdinalIgnoreCase))
            ?? matches.FirstOrDefault(f => !Path.GetFileName(f).StartsWith("indoor", StringComparison.OrdinalIgnoreCase));
    }

    static void CleanBackups()
    {
        if (!Directory.Exists(Backups)) return;
        var live = RobloxInstalls().Select(BackupKey).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var old in Directory.GetDirectories(Backups))
            if (!live.Contains(Path.GetFileName(old)))
                try { Directory.Delete(old, true); } catch { }
    }

    static string LogFile => Path.Combine(Bootstrapper.Root, "sky-log.txt");

    static void Log(string line)
    {
        try { File.AppendAllText(LogFile, DateTime.Now.ToString("HH:mm:ss ") + line + Environment.NewLine); } catch { }
    }

    static string? WriteLike(string image, string original, string dest)
    {
        var orig = File.ReadAllBytes(original);
        bool dds = orig.Length > 128 && orig[0] == 'D' && orig[1] == 'D' && orig[2] == 'S' && orig[3] == ' ';
        bool ktx = orig.Length > 64 && orig[0] == 0xAB && orig[1] == 'K' && orig[2] == 'T' && orig[3] == 'X' && orig[5] == '1' && orig[6] == '1';
        if (!dds && !ktx) { Log("unknown format in " + original); return T("This Roblox version uses a sky format FastStrap can't write yet. Your own .tex sky files still work."); }

        if (dds)
        {
            int h = BitConverter.ToInt32(orig, 12), w = BitConverter.ToInt32(orig, 16);
            int mips = Math.Max(1, BitConverter.ToInt32(orig, 28));
            var fourcc = System.Text.Encoding.ASCII.GetString(orig, 84, 4);
            Log($"{Path.GetFileName(dest)}: original {w}x{h} {fourcc} mips={mips} size={orig.Length}");
            if (w <= 0 || h <= 0 || w > 4096 || h > 4096) { w = 1024; h = 1024; }

            if (fourcc == "DXT1" || fourcc == "DXT5")
            {
                var px = LoadBgra(image, w, h);
                using var ms = new MemoryStream();
                ms.Write(orig, 0, 128);
                int lw = w, lh = h;
                for (int m = 0; m < mips; m++)
                {
                    Compress(px, lw, lh, fourcc == "DXT5", ms);
                    if (lw == 1 && lh == 1) break;
                    (px, lw, lh) = Half(px, lw, lh);
                }
                File.WriteAllBytes(dest, ms.ToArray());
                Log($"{Path.GetFileName(dest)}: wrote {ms.Length} bytes");
                return null;
            }
            var raw = LoadBgra(image, w, h);
            using (var o = new BinaryWriter(File.Create(dest)))
            {
                o.Write(0x20534444u);
                o.Write(124u); o.Write(0x100Fu); o.Write((uint)h); o.Write((uint)w); o.Write((uint)(w * 4));
                o.Write(0u); o.Write(0u);
                for (int i = 0; i < 11; i++) o.Write(0u);
                o.Write(32u); o.Write(0x41u); o.Write(0u); o.Write(32u);
                o.Write(0x00FF0000u); o.Write(0x0000FF00u); o.Write(0x000000FFu); o.Write(0xFF000000u);
                o.Write(0x1000u); o.Write(0u); o.Write(0u); o.Write(0u); o.Write(0u);
                o.Write(raw);
            }
            Log($"{Path.GetFileName(dest)}: wrote uncompressed");
            return null;
        }

        {
            int w = BitConverter.ToInt32(orig, 36), h = BitConverter.ToInt32(orig, 40);
            if (w <= 0 || h <= 0 || w > 4096 || h > 4096) { w = 1024; h = 1024; }
            var px = LoadBgra(image, w, h);
            using var o = new BinaryWriter(File.Create(dest));
            o.Write(new byte[] { 0xAB, 0x4B, 0x54, 0x58, 0x20, 0x31, 0x31, 0xBB, 0x0D, 0x0A, 0x1A, 0x0A });
            o.Write(0x04030201u); o.Write(0x1401u); o.Write(1u); o.Write(0x1908u); o.Write(0x8058u); o.Write(0x1908u);
            o.Write((uint)w); o.Write((uint)h); o.Write(0u); o.Write(0u); o.Write(1u); o.Write(1u); o.Write(0u);
            o.Write((uint)px.Length);
            for (int i = 0; i < px.Length; i += 4) { (px[i], px[i + 2]) = (px[i + 2], px[i]); }
            o.Write(px);
            Log($"{Path.GetFileName(dest)}: wrote ktx {w}x{h}");
            return null;
        }
    }

    static (byte[], int, int) Half(byte[] px, int w, int h)
    {
        int nw = Math.Max(1, w / 2), nh = Math.Max(1, h / 2);
        var o = new byte[nw * nh * 4];
        for (int y = 0; y < nh; y++)
            for (int x = 0; x < nw; x++)
                for (int c = 0; c < 4; c++)
                {
                    int x0 = Math.Min(w - 1, x * 2), x1 = Math.Min(w - 1, x * 2 + 1), y0 = Math.Min(h - 1, y * 2), y1 = Math.Min(h - 1, y * 2 + 1);
                    int sum = px[(y0 * w + x0) * 4 + c] + px[(y0 * w + x1) * 4 + c] + px[(y1 * w + x0) * 4 + c] + px[(y1 * w + x1) * 4 + c];
                    o[(y * nw + x) * 4 + c] = (byte)((sum + 2) / 4);
                }
        return (o, nw, nh);
    }

    static ushort To565(int r, int g, int b) => (ushort)(((r * 31 + 127) / 255) << 11 | ((g * 63 + 127) / 255) << 5 | ((b * 31 + 127) / 255));

    static (int r, int g, int b) From565(ushort c)
    {
        int r = (c >> 11) & 31, g = (c >> 5) & 63, b = c & 31;
        return ((r << 3) | (r >> 2), (g << 2) | (g >> 4), (b << 3) | (b >> 2));
    }

    static void Compress(byte[] px, int w, int h, bool dxt5, Stream o)
    {
        var block = new int[16 * 3];
        for (int by = 0; by < h; by += 4)
            for (int bx = 0; bx < w; bx += 4)
            {
                int minR = 255, minG = 255, minB = 255, maxR = 0, maxG = 0, maxB = 0;
                for (int i = 0; i < 16; i++)
                {
                    int x = Math.Min(w - 1, bx + (i & 3)), y = Math.Min(h - 1, by + (i >> 2));
                    int k = (y * w + x) * 4;
                    int b = px[k], g = px[k + 1], r = px[k + 2];
                    block[i * 3] = r; block[i * 3 + 1] = g; block[i * 3 + 2] = b;
                    minR = Math.Min(minR, r); minG = Math.Min(minG, g); minB = Math.Min(minB, b);
                    maxR = Math.Max(maxR, r); maxG = Math.Max(maxG, g); maxB = Math.Max(maxB, b);
                }
                int insR = (maxR - minR) >> 4, insG = (maxG - minG) >> 4, insB = (maxB - minB) >> 4;
                ushort c0 = To565(Math.Min(255, maxR - insR), Math.Min(255, maxG - insG), Math.Min(255, maxB - insB));
                ushort c1 = To565(Math.Max(0, minR + insR), Math.Max(0, minG + insG), Math.Max(0, minB + insB));
                if (c0 < c1) (c0, c1) = (c1, c0);

                var (r0, g0, b0) = From565(c0); var (r1, g1, b1) = From565(c1);
                var pal = new (int r, int g, int b)[4];
                pal[0] = (r0, g0, b0); pal[1] = (r1, g1, b1);
                if (c0 > c1)
                {
                    pal[2] = ((2 * r0 + r1) / 3, (2 * g0 + g1) / 3, (2 * b0 + b1) / 3);
                    pal[3] = ((r0 + 2 * r1) / 3, (g0 + 2 * g1) / 3, (b0 + 2 * b1) / 3);
                }
                else { pal[2] = ((r0 + r1) / 2, (g0 + g1) / 2, (b0 + b1) / 2); pal[3] = pal[2]; }

                uint idx = 0;
                for (int i = 0; i < 16; i++)
                {
                    int best = 0, bestD = int.MaxValue;
                    for (int p = 0; p < 4; p++)
                    {
                        int dr = block[i * 3] - pal[p].r, dg = block[i * 3 + 1] - pal[p].g, db = block[i * 3 + 2] - pal[p].b;
                        int d = dr * dr * 3 + dg * dg * 4 + db * db * 2;
                        if (d < bestD) { bestD = d; best = p; }
                    }
                    idx |= (uint)best << (i * 2);
                }
                if (dxt5) { o.WriteByte(255); o.WriteByte(255); for (int i = 0; i < 6; i++) o.WriteByte(0); }
                o.WriteByte((byte)c0); o.WriteByte((byte)(c0 >> 8));
                o.WriteByte((byte)c1); o.WriteByte((byte)(c1 >> 8));
                o.WriteByte((byte)idx); o.WriteByte((byte)(idx >> 8)); o.WriteByte((byte)(idx >> 16)); o.WriteByte((byte)(idx >> 24));
            }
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
