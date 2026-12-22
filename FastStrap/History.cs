using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace FastStrap;

/// Recently played games, read from Roblox's own log files on this PC (the "! Joining game"
/// line) and kept in a small file in FastStrap's folder. Nothing is sent anywhere.
public static class History
{
    public record Entry(long PlaceId, DateTime LastPlayedUtc);

    sealed class Store
    {
        public List<Entry> Games { get; set; } = new();
        public DateTime ScannedUntilUtc { get; set; } = DateTime.MinValue;
    }

    static readonly Regex Joining = new(@"! Joining game '[0-9a-fA-F\-]{36}' place (\d+)");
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

    /// Reads any new Roblox logs (in the background), then returns the most recent games.
    public static Task<List<Entry>> RefreshAsync(int count) => Task.Run(() =>
    {
        lock (Gate)
        {
            var store = Load();
            var seen = store.Games.ToDictionary(g => g.PlaceId, g => g.LastPlayedUtc);
            var newest = store.ScannedUntilUtc;
            try
            {
                if (Directory.Exists(LogDir))
                {
                    var files = new DirectoryInfo(LogDir).GetFiles("*.log")
                        .Where(f => f.LastWriteTimeUtc > store.ScannedUntilUtc)
                        .OrderByDescending(f => f.LastWriteTimeUtc).Take(40).ToList();
                    var players = files.Where(f => f.Name.Contains("Player", StringComparison.OrdinalIgnoreCase)).ToList();
                    if (players.Count > 0) files = players;

                    foreach (var f in files)
                    {
                        ScanFile(f, seen);
                        if (f.LastWriteTimeUtc > newest) newest = f.LastWriteTimeUtc;
                    }
                }
            }
            catch { }

            // a log Roblox is still writing gets read again next time; duplicates just merge
            if (newest > store.ScannedUntilUtc) store.ScannedUntilUtc = newest.AddSeconds(-5);
            store.Games = seen.Select(kv => new Entry(kv.Key, kv.Value))
                              .OrderByDescending(e => e.LastPlayedUtc).Take(200).ToList();
            Save(store);
            return store.Games.Take(count).ToList();
        }
    });

    static void ScanFile(FileInfo f, Dictionary<long, DateTime> seen)
    {
        try
        {
            using var fs = new FileStream(f.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var sr = new StreamReader(fs);
            string? line;
            while ((line = sr.ReadLine()) != null)
            {
                if (!line.Contains("! Joining game", StringComparison.Ordinal)) continue;
                var m = Joining.Match(line);
                if (!m.Success || !long.TryParse(m.Groups[1].Value, out var place)) continue;
                var when = f.LastWriteTimeUtc;
                var s = Stamp.Match(line);
                if (s.Success && DateTime.TryParse(s.Groups[1].Value, CultureInfo.InvariantCulture,
                        DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var t))
                    when = t;
                if (!seen.TryGetValue(place, out var old) || when > old) seen[place] = when;
            }
        }
        catch { /* locked or unreadable: try again next time */ }
    }

    /// Forgets the list. Logs already read are not read again, so old games don't come back.
    public static void Clear()
    {
        lock (Gate) Save(new Store { ScannedUntilUtc = DateTime.UtcNow });
    }
}
