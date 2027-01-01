using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace FastStrap;

public static class Mods
{
    public record Choice(string Id, string Name);

    public static readonly Choice[] Sounds =
    {
        new("boom", "Boom"), new("impact", "Impact"), new("shatter", "Shatter"),
        new("game-over", "Game Over"), new("flatline", "Flatline"), new("swoosh-hit", "Swoosh Hit"),
        new("firework", "Firework"), new("power-down", "Power Down"), new("glitch", "Glitch"),
        new("laser", "Laser"), new("bass-drop", "Bass Drop"), new("vanish", "Vanish"),
    };

    public static readonly Choice[] Cursors =
    {
        new("soft", "Soft"), new("midnight", "Midnight"), new("glass", "Glass"), new("tri-white", "Clean"), new("tri-black", "Clean Dark"), new("tri-blue", "FastStrap"),
        new("rose", "Rose"), new("crimson", "Crimson"), new("violet", "Violet"), new("gold", "Gold"), new("frost", "Frost"), new("outline", "Outline"),
    };

    const string Online = "https://raw.githubusercontent.com/faststrapped/FastStrap/HEAD/Mods/";
    static readonly string[] DeathRels =
    {
        @"content\sounds\oof.ogg",
        @"content\sounds\ouch.ogg",
    };
    static readonly string[] CursorRels =
    {
        @"content\textures\Cursors\KeyboardMouse\ArrowCursor.png",
        @"content\textures\Cursors\KeyboardMouse\ArrowFarCursor.png",
    };
    const string ShiftLockRel = @"content\textures\MouseLockedCursor.png";
    const string FontsRel = @"content\fonts";
    const string FamiliesRel = @"content\fonts\families";

    static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(30) };
    static readonly System.Threading.SemaphoreSlim Gate = new(1, 1);

    static string Folder => Path.Combine(Bootstrapper.Root, "Mods");
    static string Backups => Path.Combine(Bootstrapper.Root, "ModOriginal");
    public static string MySound => Path.Combine(Folder, "my-death.ogg");
    public static string MyCursor => Path.Combine(Folder, "my-cursor.png");
    public static string? MyFont => Directory.Exists(Folder) ? Directory.GetFiles(Folder, "my-font.*").FirstOrDefault() : null;
    public static string? MyFontName => File.Exists(Path.Combine(Folder, "my-font.txt")) ? File.ReadAllText(Path.Combine(Folder, "my-font.txt")) : null;
    public static string SoundFile(string id) => Path.Combine(Folder, "sounds", id + ".ogg");

    public static bool AnyOn(Settings s) => s.DeathSound != "" || s.CursorStyle != "" || (s.CustomFont && MyFont != null);
    static bool HasBackups => Directory.Exists(Backups) && Directory.EnumerateDirectories(Backups).Any();

    public static string? ImportSound(string file)
    {
        try
        {
            var head = new byte[4];
            using (var fs = File.OpenRead(file)) fs.Read(head, 0, 4);
            if (head[0] != 'O' || head[1] != 'g' || head[2] != 'g' || head[3] != 'S')
                return T("Roblox only plays .ogg sounds. Convert your sound to .ogg first (free online converters work).");
            Directory.CreateDirectory(Folder);
            File.Copy(file, MySound, true);
            return null;
        }
        catch (Exception e) { return e.Message; }
    }

    public static string? ImportCursor(string file)
    {
        try
        {
            using var fs = File.OpenRead(file);
            var dec = BitmapDecoder.Create(fs, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
            BitmapSource src = dec.Frames[0];
            double scale = Math.Min(48.0 / src.PixelWidth, 48.0 / src.PixelHeight);
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                double w = src.PixelWidth * scale, h = src.PixelHeight * scale;
                dc.DrawImage(src, new Rect(32 - w / 2, 32 - h / 2, w, h));
            }
            Save(dv, MyCursor);
            return null;
        }
        catch (Exception e) { return e.Message; }
    }

    public static string? ImportFont(string file)
    {
        try
        {
            var ext = Path.GetExtension(file).ToLowerInvariant();
            if (ext != ".ttf" && ext != ".otf") return T("Pick a .ttf or .otf font file.");
            Directory.CreateDirectory(Folder);
            foreach (var old in Directory.GetFiles(Folder, "my-font.*")) File.Delete(old);
            File.Copy(file, Path.Combine(Folder, "my-font" + ext), true);
            File.WriteAllText(Path.Combine(Folder, "my-font.txt"), Path.GetFileNameWithoutExtension(file));
            return null;
        }
        catch (Exception e) { return e.Message; }
    }

    public static void RemoveFont()
    {
        try { foreach (var f in Directory.GetFiles(Folder, "my-font.*")) File.Delete(f); } catch { }
    }

    public static async Task<string?> DownloadSoundAsync(string id)
    {
        var path = SoundFile(id);
        if (File.Exists(path) && SoundArt.Ogg.ContainsKey(id)) File.Delete(path);
        if (File.Exists(path)) return null;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            var bytes = SoundArt.Ogg.TryGetValue(id, out var b64) ? Convert.FromBase64String(b64) : await Http.GetByteArrayAsync(Online + "sounds/" + id + ".ogg");
            await File.WriteAllBytesAsync(path, bytes);
            return null;
        }
        catch (Exception e) { return e.Message; }
    }

    public static string PreviewFile(string id) => Path.Combine(Folder, "sounds", id + ".wav");

    public static async Task<string?> DownloadPreviewAsync(string id)
    {
        var path = PreviewFile(id);
        if (File.Exists(path) && SoundArt.Wav.ContainsKey(id)) File.Delete(path);
        if (File.Exists(path)) return null;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            var bytes = SoundArt.Wav.TryGetValue(id, out var b64) ? Convert.FromBase64String(b64) : await Http.GetByteArrayAsync(Online + "sounds/" + id + ".wav");
            await File.WriteAllBytesAsync(path, bytes);
            return null;
        }
        catch (Exception e) { return e.Message; }
    }

    public static byte[]? CursorPng(string id) =>
        CursorArt.Png.TryGetValue(id, out var b64) ? Convert.FromBase64String(b64) : null;

    public const int MinCursorSize = 50, MaxCursorSize = 200;

    public static byte[] ResizeCursor(byte[] png, int percent)
    {
        percent = Math.Clamp(percent, MinCursorSize, MaxCursorSize);
        if (percent == 100) return png;
        var src = new BitmapImage();
        src.BeginInit(); src.StreamSource = new MemoryStream(png); src.CacheOption = BitmapCacheOption.OnLoad; src.EndInit();
        src.Freeze();
        double size = 64 * percent / 100.0;
        int canvas = (int)Math.Max(64, Math.Round(size));
        double off = (canvas - size) / 2;
        var dv = new DrawingVisual();
        RenderOptions.SetBitmapScalingMode(dv, BitmapScalingMode.HighQuality);
        using (var dc = dv.RenderOpen()) dc.DrawImage(src, new Rect(off, off, size, size));
        var rtb = new RenderTargetBitmap(canvas, canvas, 96, 96, PixelFormats.Pbgra32);
        rtb.Render(dv);
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(rtb));
        using var ms = new MemoryStream();
        enc.Save(ms);
        return ms.ToArray();
    }

    public static BitmapSource? CursorImage(string id)
    {
        var bytes = CursorPng(id);
        if (bytes == null) return null;
        var bmp = new BitmapImage();
        bmp.BeginInit(); bmp.StreamSource = new MemoryStream(bytes); bmp.CacheOption = BitmapCacheOption.OnLoad; bmp.EndInit();
        bmp.Freeze();
        return bmp;
    }

    static void Save(Visual v, string path)
    {
        var bmp = new RenderTargetBitmap(64, 64, 96, 96, PixelFormats.Pbgra32);
        bmp.Render(v);
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(bmp));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        using var fs = File.Create(path);
        enc.Save(fs);
    }

    static byte[] Png(BitmapSource src)
    {
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(src));
        using var ms = new MemoryStream();
        enc.Save(ms);
        return ms.ToArray();
    }

    public static async Task<string?> SyncAsync(Settings s)
    {
        await Gate.WaitAsync();
        try
        {
            if (System.Diagnostics.Process.GetProcessesByName("RobloxPlayerBeta").Length > 0) return null;
            if (!AnyOn(s) && !HasBackups) return null;
            if (s.DeathSound.StartsWith("fs:"))
            {
                var err = await DownloadSoundAsync(s.DeathSound[3..]);
                if (err != null) return err;
            }
            var snapshot = (s.DeathSound, s.CursorStyle, s.CursorSize, s.CustomFont);
            var done = new TaskCompletionSource<string?>();
            var worker = new System.Threading.Thread(() =>
            {
                try { done.SetResult(ApplyEverywhere(snapshot.DeathSound, snapshot.CursorStyle, snapshot.CursorSize, snapshot.CustomFont)); }
                catch (Exception e) { done.SetResult(e.Message); }
            });
            worker.SetApartmentState(System.Threading.ApartmentState.STA);
            worker.IsBackground = true;
            worker.Start();
            return await done.Task;
        }
        finally { Gate.Release(); }
    }

    static string? ApplyEverywhere(string death, string cursor, int cursorSize, bool font)
    {
        string? firstError = null;
        int done = 0;
        foreach (var dir in Skies.RobloxInstalls())
        {
            string? err = null;
            for (int attempt = 0; attempt < 4; attempt++)
            {
                err = Apply(dir, death, cursor, cursorSize, font);
                if (err == null) break;
                System.Threading.Thread.Sleep(400);
            }
            if (err == null) done++; else firstError ??= err;
        }
        var live = Skies.RobloxInstalls().Select(Skies.BackupKey).ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (Directory.Exists(Backups))
            foreach (var old in Directory.GetDirectories(Backups))
                if (!live.Contains(Path.GetFileName(old))) try { Directory.Delete(old, true); } catch { }
        return done > 0 ? null : firstError;
    }

    static string? Apply(string versionDir, string death, string cursor, int cursorSize, bool font)
    {
        try
        {
            var root = Path.Combine(Backups, Skies.BackupKey(versionDir));
            var manifestPath = Path.Combine(root, "manifest.txt");
            var manifest = File.Exists(manifestPath)
                ? File.ReadAllLines(manifestPath).Select(l => l.Split('|')).Where(p => p.Length == 2).ToDictionary(p => p[0], p => p[1] == "1", StringComparer.OrdinalIgnoreCase)
                : new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);

            string Original(string rel)
            {
                var backup = Path.Combine(root, "files", rel);
                return manifest.TryGetValue(rel, out var added) && !added && File.Exists(backup) ? backup : Path.Combine(versionDir, rel);
            }

            var want = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);

            byte[]? deathOgg = null;
            if (death.StartsWith("fs:") && File.Exists(SoundFile(death[3..]))) deathOgg = File.ReadAllBytes(SoundFile(death[3..]));
            else if (death == "my" && File.Exists(MySound)) deathOgg = File.ReadAllBytes(MySound);
            if (deathOgg != null)
            {
                var found = DeathRels.Where(r => File.Exists(Path.Combine(versionDir, r)) || manifest.ContainsKey(r)).ToList();
                if (found.Count == 0) found.AddRange(DeathRels);
                foreach (var rel in found) want[rel] = deathOgg;
            }

            byte[]? cursorPng = null;
            if (cursor.StartsWith("fs:")) cursorPng = CursorPng(cursor[3..]);
            else if (cursor == "my" && File.Exists(MyCursor)) cursorPng = File.ReadAllBytes(MyCursor);
            if (cursorPng != null)
            {
                cursorPng = ResizeCursor(cursorPng, cursorSize);
                foreach (var rel in CursorRels) want[rel] = cursorPng;
                if (File.Exists(Path.Combine(versionDir, ShiftLockRel)) || manifest.ContainsKey(ShiftLockRel)) want[ShiftLockRel] = cursorPng;
            }

            var fontFile = font ? MyFont : null;
            if (fontFile != null && Directory.Exists(Path.Combine(versionDir, FamiliesRel)))
            {
                var name = "FastStrapFont" + Path.GetExtension(fontFile).ToLowerInvariant();
                want[Path.Combine(FontsRel, name)] = File.ReadAllBytes(fontFile);
                foreach (var json in Directory.GetFiles(Path.Combine(versionDir, FamiliesRel), "*.json"))
                {
                    var rel = Path.GetRelativePath(versionDir, json);
                    var node = JsonNode.Parse(File.ReadAllText(Original(rel)));
                    if (node?["faces"] is not JsonArray faces) continue;
                    foreach (var face in faces)
                        if (face is JsonObject o && o.ContainsKey("assetId")) o["assetId"] = "rbxasset://fonts/" + name;
                    want[rel] = System.Text.Encoding.UTF8.GetBytes(node.ToJsonString());
                }
            }

            foreach (var rel in manifest.Keys.Where(k => !want.ContainsKey(k)).ToList())
            {
                var target = Path.Combine(versionDir, rel);
                var backup = Path.Combine(root, "files", rel);
                if (manifest[rel]) { try { File.Delete(target); } catch { } }
                else if (File.Exists(backup)) { File.Copy(backup, target, true); File.Delete(backup); }
                manifest.Remove(rel);
            }

            foreach (var (rel, bytes) in want)
            {
                var target = Path.Combine(versionDir, rel);
                if (!manifest.ContainsKey(rel))
                {
                    bool exists = File.Exists(target);
                    if (exists)
                    {
                        var backup = Path.Combine(root, "files", rel);
                        Directory.CreateDirectory(Path.GetDirectoryName(backup)!);
                        File.Copy(target, backup, true);
                    }
                    manifest[rel] = !exists;
                }
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                File.WriteAllBytes(target, bytes);
            }

            if (manifest.Count == 0) { if (Directory.Exists(root)) Directory.Delete(root, true); }
            else
            {
                Directory.CreateDirectory(root);
                File.WriteAllLines(manifestPath, manifest.Select(kv => kv.Key + "|" + (kv.Value ? "1" : "0")));
            }
            return null;
        }
        catch (Exception e) { return e.Message; }
    }
}
