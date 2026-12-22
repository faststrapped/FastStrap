using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace FastStrap;

/// Game names, pictures and public server lists from Roblox's public web APIs, plus the
/// official join link. Read-only: nothing here signs in or changes anything on Roblox.
public static class RobloxGames
{
    public record Game(long PlaceId, long UniverseId, string Name, string Creator, string? IconUrl);
    public record Server(string Id, int Playing, int MaxPlayers, double Fps, int Ping);

    static readonly HttpClient Http = MakeHttp();
    static HttpClient MakeHttp()
    {
        var h = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
        h.DefaultRequestHeaders.UserAgent.ParseAdd("FastStrap/" + Updater.CurrentVersionText);
        return h;
    }

    static readonly ConcurrentDictionary<long, Game> Cache = new();

    /// Roblox's official deep link: starts the game, or a specific server when jobId is given.
    public static string JoinUri(long placeId, string? jobId = null) =>
        $"roblox://experiences/start?placeId={placeId}" + (jobId != null ? $"&gameInstanceId={jobId}" : "");

    /// Accepts a place ID ("920587237") or a game link ("roblox.com/games/920587237/Adopt-Me", "...?placeId=920587237").
    public static long? ParsePlaceId(string? input)
    {
        if (string.IsNullOrWhiteSpace(input)) return null;
        input = input.Trim();
        if (long.TryParse(input, out var id) && id > 0) return id;
        var m = Regex.Match(input, @"(?:/games/|placeId=)(\d{3,})", RegexOptions.IgnoreCase);
        return m.Success && long.TryParse(m.Groups[1].Value, out id) ? id : null;
    }

    /// Name, creator and icon for a place. Cached for the session; null if Roblox can't be reached.
    public static async Task<Game?> GetAsync(long placeId)
    {
        if (Cache.TryGetValue(placeId, out var cached)) return cached;
        try
        {
            using var u = JsonDocument.Parse(await Http.GetStringAsync($"https://apis.roblox.com/universes/v1/places/{placeId}/universe"));
            if (u.RootElement.GetProperty("universeId").ValueKind != JsonValueKind.Number) return null;
            var universe = u.RootElement.GetProperty("universeId").GetInt64();

            using var g = JsonDocument.Parse(await Http.GetStringAsync($"https://games.roblox.com/v1/games?universeIds={universe}"));
            var data = g.RootElement.GetProperty("data");
            if (data.GetArrayLength() == 0) return null;
            var d = data[0];
            var name = d.GetProperty("name").GetString() ?? "Roblox";
            var creator = d.TryGetProperty("creator", out var c) && c.TryGetProperty("name", out var cn) ? cn.GetString() ?? "" : "";

            string? icon = null;
            try
            {
                using var t = JsonDocument.Parse(await Http.GetStringAsync(
                    $"https://thumbnails.roblox.com/v1/games/icons?universeIds={universe}&returnPolicy=PlaceHolder&size=150x150&format=Png&isCircular=false"));
                icon = t.RootElement.GetProperty("data")[0].GetProperty("imageUrl").GetString();
            }
            catch { }

            var game = new Game(placeId, universe, name, creator, icon);
            Cache[placeId] = game;
            return game;
        }
        catch { return null; }
    }

    public class RateLimitedException : Exception { }

    /// Public servers (not full), up to `pages` x 100, busiest first as Roblox returns them.
    public static async Task<List<Server>> ServersAsync(long placeId, int pages = 3)
    {
        var list = new List<Server>();
        string? cursor = null;
        for (int p = 0; p < pages; p++)
        {
            var url = $"https://games.roblox.com/v1/games/{placeId}/servers/Public?sortOrder=Desc&excludeFullGames=true&limit=100"
                      + (cursor != null ? "&cursor=" + Uri.EscapeDataString(cursor) : "");
            using var resp = await Http.GetAsync(url);
            if (resp.StatusCode == (HttpStatusCode)429)
            {
                if (list.Count > 0) break;          // keep what we already have
                throw new RateLimitedException();
            }
            resp.EnsureSuccessStatusCode();
            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync());
            foreach (var s in doc.RootElement.GetProperty("data").EnumerateArray())
            {
                var id = s.TryGetProperty("id", out var i) ? i.GetString() : null;
                if (id == null) continue;
                list.Add(new Server(
                    id,
                    s.TryGetProperty("playing", out var pl) && pl.ValueKind == JsonValueKind.Number ? pl.GetInt32() : 0,
                    s.TryGetProperty("maxPlayers", out var mp) && mp.ValueKind == JsonValueKind.Number ? mp.GetInt32() : 0,
                    s.TryGetProperty("fps", out var f) && f.ValueKind == JsonValueKind.Number ? f.GetDouble() : 0,
                    s.TryGetProperty("ping", out var pg) && pg.ValueKind == JsonValueKind.Number ? pg.GetInt32() : 0));
            }
            cursor = doc.RootElement.TryGetProperty("nextPageCursor", out var nc) && nc.ValueKind == JsonValueKind.String ? nc.GetString() : null;
            if (cursor == null) break;
        }
        return list;
    }
}
