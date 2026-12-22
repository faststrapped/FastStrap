using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace FastStrap;

/// Follows which game you're in by reading Roblox's own log file (the same way Bloxstrap
/// does it), for Discord Rich Presence and the server location popup. Read-only: nothing
/// is added to or changed in Roblox.
public static class GameWatcher
{
    static readonly Regex Joining = new(@"! Joining game '([0-9a-fA-F\-]{36})' place ([0-9]+) at ([0-9\.]+)");
    static readonly Regex Udmux = new(@"UDMUX Address = ([0-9\.]+), Port = [0-9]+ \| RCC Server Address = ([0-9\.]+)");
    static readonly Regex Joined = new(@"serverId: ([0-9\.]+)\|[0-9]+");
    static readonly string[] LeftMarkers = { "Time to disconnect replication data", "leaveUGCGameInternal" };

    static readonly HttpClient Http = MakeHttp();
    static HttpClient MakeHttp()
    {
        var h = new HttpClient { Timeout = TimeSpan.FromSeconds(8) };
        h.DefaultRequestHeaders.UserAgent.ParseAdd("FastStrap/" + Updater.CurrentVersionText);
        return h;
    }

    static Settings? _s;
    static DispatcherTimer? _timer;
    static TaskCompletionSource? _done;
    static DiscordRpc? _rpc;
    static DateTime _since;
    static string? _log;
    static long _pos;
    static string _partial = "";
    static int _ticks, _gone;
    static bool _seen, _busy;

    // current game
    static string? _placeId, _ip;
    static DateTime _joinSeen, _joinedAt;
    static bool _pending;

    public static Task Session => _done?.Task ?? Task.CompletedTask;

    static bool Wanted(Settings s) => (s.DiscordPresence && DiscordRpc.Available) || s.ShowServerLocation;

    /// Call on the UI thread when Roblox starts. "since" = when Roblox was started.
    public static void Start(Settings s, DateTime since)
    {
        _s = s;
        if (!Wanted(s) || _timer != null) return;
        _since = since.AddSeconds(-5);
        _log = null; _pos = 0; _partial = "";
        _ticks = 0; _gone = 0; _seen = false; _pending = false; _placeId = null;
        _done = new TaskCompletionSource();
        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _timer.Tick += async (_, _) => await TickAsync();
        _timer.Start();
    }

    /// For when settings are saved while Roblox is already open.
    public static void StartForRunning(Settings s)
    {
        var ps = Process.GetProcessesByName("RobloxPlayerBeta");
        try
        {
            if (ps.Length == 0) { _s = s; return; }
            var started = ps.Select(p => { try { return p.StartTime; } catch { return DateTime.Now; } }).Min();
            Start(s, started);
        }
        finally { foreach (var p in ps) p.Dispose(); }
    }

    static async Task TickAsync()
    {
        if (_busy) return;
        _busy = true;
        try
        {
            _ticks++;
            var ps = Process.GetProcessesByName("RobloxPlayerBeta");
            bool running = ps.Length > 0;
            foreach (var p in ps) p.Dispose();

            if (!running)
            {
                if (_seen ? ++_gone >= 3 : _ticks > 60) await StopAsync();
                return;
            }
            _seen = true; _gone = 0;

            _log ??= FindLog();
            if (_log == null) return;

            bool joinedNow = false, leftNow = false;
            foreach (var line in ReadNewLines())
            {
                var m = Joining.Match(line);
                if (m.Success)
                {
                    _placeId = m.Groups[2].Value;
                    _ip = m.Groups[3].Value;
                    _joinSeen = DateTime.Now;
                    _pending = true;
                    leftNow = false;
                    continue;
                }
                m = Udmux.Match(line);
                if (m.Success) { _ip = m.Groups[1].Value; continue; } // the public address, better for location
                if (_pending && Joined.IsMatch(line)) { joinedNow = true; continue; }
                if (LeftMarkers.Any(line.Contains)) { leftNow = true; _pending = false; joinedNow = false; }
            }

            // in case Roblox changes its "joined" line: treat 10 s after joining as joined
            if (_pending && !joinedNow && (DateTime.Now - _joinSeen).TotalSeconds > 10) joinedNow = true;

            if (joinedNow) { _pending = false; await OnJoinedAsync(); }
            else if (leftNow) await OnLeftAsync();
        }
        catch { }
        finally { _busy = false; }
    }

    static async Task OnJoinedAsync()
    {
        if (_s == null || _placeId == null) return;
        _joinedAt = DateTime.UtcNow;
        var placeId = _placeId;
        var ip = _ip;

        if (_s.DiscordPresence && DiscordRpc.Available)
        {
            _rpc ??= new DiscordRpc();
            var start = new DateTimeOffset(_joinedAt).ToUnixTimeSeconds();
            var activity = new Dictionary<string, object?> { ["timestamps"] = new { start } };
            var game = _s.DiscordShowGame ? await GameInfoAsync(placeId) : null;
            if (game != null)
            {
                activity["details"] = Trim(game.Name);
                activity["state"] = Trim("by " + game.Creator);
                if (game.Icon != null) activity["assets"] = new { large_image = game.Icon, large_text = Trim(game.Name) };
                activity["buttons"] = new[] { new { label = "See game page", url = $"https://www.roblox.com/games/{placeId}" } };
            }
            else activity["details"] = T("Playing Roblox");
            await _rpc.SetActivityAsync(activity);
        }

        if (_s.ShowServerLocation && ip != null && IsPublic(ip))
        {
            var where = await LocationAsync(ip);
            Toast.Show(T("Server location"), where ?? T("Couldn't find where this server is."));
        }
    }

    static async Task OnLeftAsync()
    {
        if (_rpc != null) await _rpc.SetActivityAsync(null);
    }

    static async Task StopAsync()
    {
        _timer?.Stop();
        _timer = null;
        if (_rpc != null)
        {
            await _rpc.SetActivityAsync(null);
            _rpc.Dispose();
            _rpc = null;
        }
        _done?.TrySetResult();
    }

    static string Trim(string s) => s.Length > 120 ? s[..117] + "..." : s;

    // ---- log file

    static string LogDir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Roblox", "logs");

    static string? FindLog()
    {
        if (!Directory.Exists(LogDir)) return null;
        var files = new DirectoryInfo(LogDir).GetFiles("*.log")
            .Where(f => f.LastWriteTime >= _since)
            .OrderByDescending(f => f.CreationTime).ToList();
        return (files.FirstOrDefault(f => f.Name.Contains("Player", StringComparison.OrdinalIgnoreCase)) ?? files.FirstOrDefault())?.FullName;
    }

    static IEnumerable<string> ReadNewLines()
    {
        string text;
        using (var fs = new FileStream(_log!, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
        {
            if (fs.Length < _pos) _pos = 0;
            fs.Seek(_pos, SeekOrigin.Begin);
            using var sr = new StreamReader(fs, Encoding.UTF8);
            text = sr.ReadToEnd();
            _pos = fs.Position;
        }
        if (text.Length == 0) return Array.Empty<string>();
        var lines = (_partial + text).Split('\n');
        _partial = lines[^1]; // last piece may be a half-written line
        return lines[..^1];
    }

    // ---- Roblox game info (public Roblox web APIs)

    record Game(string Name, string Creator, string? Icon);
    static readonly Dictionary<string, Game> GameCache = new();

    static async Task<Game?> GameInfoAsync(string placeId)
    {
        if (GameCache.TryGetValue(placeId, out var cached)) return cached;
        try
        {
            using var u = JsonDocument.Parse(await Http.GetStringAsync($"https://apis.roblox.com/universes/v1/places/{placeId}/universe"));
            var universe = u.RootElement.GetProperty("universeId").GetInt64();

            using var g = JsonDocument.Parse(await Http.GetStringAsync($"https://games.roblox.com/v1/games?universeIds={universe}"));
            var d = g.RootElement.GetProperty("data")[0];
            var name = d.GetProperty("name").GetString() ?? "Roblox";
            var creator = d.GetProperty("creator").GetProperty("name").GetString() ?? "";

            string? icon = null;
            try
            {
                using var t = JsonDocument.Parse(await Http.GetStringAsync(
                    $"https://thumbnails.roblox.com/v1/games/icons?universeIds={universe}&returnPolicy=PlaceHolder&size=512x512&format=Png&isCircular=false"));
                icon = t.RootElement.GetProperty("data")[0].GetProperty("imageUrl").GetString();
            }
            catch { }

            var game = new Game(name, creator, icon);
            GameCache[placeId] = game;
            return game;
        }
        catch { return null; }
    }

    // ---- server location

    static bool IsPublic(string ip)
    {
        if (!IPAddress.TryParse(ip, out var a)) return false;
        var b = a.GetAddressBytes();
        if (b.Length != 4) return false;
        return !(b[0] == 10 || b[0] == 127 || (b[0] == 172 && b[1] >= 16 && b[1] <= 31) ||
                 (b[0] == 192 && b[1] == 168) || (b[0] == 100 && b[1] >= 64 && b[1] <= 127));
    }

    static async Task<string?> LocationAsync(string ip)
    {
        try
        {
            using var doc = JsonDocument.Parse(await Http.GetStringAsync($"https://ipinfo.io/{ip}/json"));
            var r = doc.RootElement;
            string Get(string k) => r.TryGetProperty(k, out var v) ? v.GetString() ?? "" : "";
            var city = Get("city");
            var region = Get("region");
            var cc = Get("country");
            string country = cc;
            try { if (cc.Length == 2) country = new RegionInfo(cc).EnglishName; } catch { }
            var parts = new[] { city, region != city ? region : "", country }.Where(x => x.Length > 0);
            var text = string.Join(", ", parts);
            return text.Length > 0 ? text : null;
        }
        catch { return null; }
    }
}

/// Small popup in the bottom-right corner that fades away by itself. Clicks pass through it,
/// so it never takes focus from the game.
public sealed class Toast : Window
{
    public static void Show(string title, string text) => new Toast(title, text).Show();

    Toast(string title, string text)
    {
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = System.Windows.Media.Brushes.Transparent;
        Topmost = true;
        ShowInTaskbar = false;
        ShowActivated = false;
        Focusable = false;
        ResizeMode = ResizeMode.NoResize;
        SizeToContent = SizeToContent.WidthAndHeight;
        FontFamily = new System.Windows.Media.FontFamily("Segoe UI");
        Opacity = 0;

        var bar = new Border { Width = 3, CornerRadius = new CornerRadius(2), Margin = new Thickness(0, 0, 12, 0) };
        bar.SetResourceReference(Border.BackgroundProperty, "Accent");

        var texts = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        var t1 = new TextBlock { Text = title, FontSize = 12 };
        t1.SetResourceReference(TextBlock.ForegroundProperty, "Sub");
        var t2 = new TextBlock { Text = text, FontSize = 15, MaxWidth = 340, TextWrapping = TextWrapping.Wrap };
        t2.SetResourceReference(TextBlock.ForegroundProperty, "Fg");
        texts.Children.Add(t1);
        texts.Children.Add(t2);

        var row = new DockPanel();
        DockPanel.SetDock(bar, Dock.Left);
        row.Children.Add(bar);
        row.Children.Add(texts);

        var card = new Border
        {
            CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(1),
            Padding = new Thickness(14, 12, 18, 12), Child = row, MinWidth = 240
        };
        card.SetResourceReference(Border.BackgroundProperty, "Card");
        card.SetResourceReference(Border.BorderBrushProperty, "Stroke");
        Content = card;

        SourceInitialized += (_, _) =>
        {
            var h = new WindowInteropHelper(this).Handle;
            SetWindowLong(h, -20, GetWindowLong(h, -20) | 0x20 | 0x80 | 0x08000000); // click-through, no Alt+Tab, no focus
        };
        Loaded += async (_, _) =>
        {
            var area = SystemParameters.WorkArea;
            Left = area.Right - ActualWidth - 16;
            Top = area.Bottom - ActualHeight - 16;
            BeginAnimation(OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(250)));
            await Task.Delay(6000);
            var fade = new DoubleAnimation(0, TimeSpan.FromMilliseconds(400));
            fade.Completed += (_, _) => Close();
            BeginAnimation(OpacityProperty, fade);
        };
    }

    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr hwnd, int index);
    [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr hwnd, int index, int value);
}
