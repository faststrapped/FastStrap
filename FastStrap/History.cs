using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace FastStrap;

public static class History
{
    public record Entry(long PlaceId, DateTime LastPlayedUtc);
    public record Play(long PlaceId, DateTime StartUtc, int Seconds);

    sealed class Store
    {
        public List<Entry> Games { get; set; } = new();
        public DateTime ScannedUntilUtc { get; set; } = DateTime.MinValue;
        public List<Play> Sessions { get; set; } = new();
        public bool PlaytimeBackfilled { get; set; }
    }

    static readonly Regex Joining = new(@"! Joining game '[0-9a-fA-F\-]{36}' place (\d+)");
    static readonly string[] LeaveMarkers = { "Time to disconnect replication data", "leaveUGCGameInternal", "! Disconnect" };
    static readonly Regex Stamp = new(@"^(\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}(?:\.\d+)?Z)");
    static readonly object Gate = new();

    static string FilePath => Path.Combine(Bootstrapper.Root, "history.json");
    static string LogDir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Roblox", "logs");

    static Store Load()
    {
        try { return JsonSerializer.Deserialize<Store>(File.ReadAllText(FilePath)) ?? new(); }
        catch { return new(); }
    }

    static void Save(Store s)
    {
        try
        {
            Directory.CreateDirectory(Bootstrapper.Root);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(s));
        }
        catch { }
    }

    public static Task<List<Entry>> RefreshAsync(int count) => Task.Run(() =>
    {
        lock (Gate)
        {
            var store = Load();
            var seen = store.Games.ToDictionary(g => g.PlaceId, g => g.LastPlayedUtc);
            var plays = new Dictionary<(long, long), Play>();
            foreach (var p in store.Sessions) plays[(p.PlaceId, p.StartUtc.Ticks)] = p;
            var newest = store.ScannedUntilUtc;
            try
            {
                if (Directory.Exists(LogDir))
                {
                    var files = new DirectoryInfo(LogDir).GetFiles("*.log")
                        .Where(f => !store.PlaytimeBackfilled || f.LastWriteTimeUtc > store.ScannedUntilUtc)
                        .OrderByDescending(f => f.LastWriteTimeUtc).Take(store.PlaytimeBackfilled ? 40 : 400).ToList();
                    var players = files.Where(f => f.Name.Contains("Player", StringComparison.OrdinalIgnoreCase)).ToList();
                    if (players.Count > 0) files = players;

                    foreach (var f in files)
                    {
                        ScanFile(f, seen, plays);
                        if (f.LastWriteTimeUtc > newest) newest = f.LastWriteTimeUtc;
                    }
                }
            }
            catch { }

            if (newest > store.ScannedUntilUtc) store.ScannedUntilUtc = newest.AddSeconds(-5);
            store.PlaytimeBackfilled = true;
            store.Sessions = plays.Values.OrderByDescending(p => p.StartUtc).Take(5000).ToList();
            store.Games = seen.Select(kv => new Entry(kv.Key, kv.Value))
                              .OrderByDescending(e => e.LastPlayedUtc).Take(200).ToList();
            Save(store);
            return store.Games.Take(count).ToList();
        }
    });

    static void ScanFile(FileInfo f, Dictionary<long, DateTime> seen, Dictionary<(long, long), Play> plays)
    {
        try
        {
            using var fs = new FileStream(f.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var sr = new StreamReader(fs);
            string? line;
            long openPlace = 0;
            DateTime openStart = default, last = default;

            void Close(DateTime end)
            {
                if (openPlace == 0) return;
                int secs = (int)Math.Clamp((end - openStart).TotalSeconds, 0, 12 * 3600);
                var key = (openPlace, openStart.Ticks);
                if (secs > 0 && (!plays.TryGetValue(key, out var old) || old.Seconds < secs))
                    plays[key] = new Play(openPlace, openStart, secs);
                openPlace = 0;
            }

            while ((line = sr.ReadLine()) != null)
            {
                var when = TimeOf(line);
                if (when != null) last = when.Value;

                if (line.Contains("! Joining game", StringComparison.Ordinal))
                {
                    var m = Joining.Match(line);
                    if (!m.Success || !long.TryParse(m.Groups[1].Value, out var place)) continue;
                    var t = when ?? f.LastWriteTimeUtc;
                    if (!seen.TryGetValue(place, out var old) || t > old) seen[place] = t;
                    Close(t);
                    openPlace = place; openStart = t;
                }
                else if (openPlace != 0 && when != null)
                {
                    foreach (var marker in LeaveMarkers)
                        if (line.Contains(marker, StringComparison.Ordinal)) { Close(when.Value); break; }
                }
            }
            Close(last > openStart ? last : f.LastWriteTimeUtc);
        }
        catch { }
    }

    static DateTime? TimeOf(string line)
    {
        if (line.Length < 20 || line[4] != '-') return null;
        var s = Stamp.Match(line);
        if (s.Success && DateTime.TryParse(s.Groups[1].Value, CultureInfo.InvariantCulture,
                DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var t))
            return t;
        return null;
    }

    public static async Task<List<Play>> PlaytimeAsync()
    {
        await RefreshAsync(0);
        lock (Gate) return Load().Sessions;
    }

    public static Task CleanOldLogsAsync() => Task.Run(async () =>
    {
        await RefreshAsync(0);
        try
        {
            if (!Directory.Exists(LogDir)) return;
            var cutoff = DateTime.UtcNow.AddDays(-7);
            foreach (var f in new DirectoryInfo(LogDir).GetFiles("*.log"))
                if (f.LastWriteTimeUtc < cutoff)
                    try { f.Delete(); } catch { }
        }
        catch { }
    });

    public static void Clear()
    {
        lock (Gate)
        {
            var old = Load();
            Save(new Store { ScannedUntilUtc = DateTime.UtcNow, Sessions = old.Sessions, PlaytimeBackfilled = old.PlaytimeBackfilled });
        }
    }
}
