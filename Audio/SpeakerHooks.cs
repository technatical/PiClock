using System.Net.Http;
using System.Text.Json;

namespace PiClock.Audio;

/// <summary>Where the music goes, from songs.json ("speaker" section).</summary>
public sealed class SpeakerSettings
{
    /// <summary>Bluetooth speaker to (re)connect before each play, e.g. "B8:5F:98:E4:FD:B1".
    /// Empty when the music goes to a wired output instead.</summary>
    public string Bluetooth { get; set; } = "";
    /// <summary>Optional URL POSTed before a song starts, e.g. to switch an amplifier to the
    /// Pi's input. A JSON reply of { "play": false } means "not now": the scene plays
    /// without music. Anything else (or no reply in time) plays as usual.</summary>
    public string SongStart { get; set; } = "";
    /// <summary>Optional URL POSTed when a song ends, so the amplifier can be put back.</summary>
    public string SongEnd { get; set; } = "";
    /// <summary>How long to wait for the song-start reply (it may include warming the amplifier up).</summary>
    public double WaitSeconds { get; set; } = 6;
    /// <summary>Scene length for a silent Spotify song whose length is unknown (no "end").</summary>
    public double SilentSceneSeconds { get; set; } = 60;
    /// <summary>Optional URL read every <see cref="TvPollSeconds"/> to see whether the TV is on
    /// (PiRemote's /api/state: { "tv": { "power": "on" } }). While it is, taps on the clock do
    /// nothing; a grown-up hold still opens the picker. Empty: never blocked.</summary>
    public string TvState { get; set; } = "";
    public double TvPollSeconds { get; set; } = 5;
    /// <summary>Weekly windows when the TV is ignored and taps play songs as usual, e.g.
    /// { "day": "Thursday", "from": "08:00", "to": "17:00" }. Times are the Pi's local time.</summary>
    public List<TvIgnoreWindow> TvIgnore { get; set; } = [];
}

/// <summary>One weekly window when the TV doesn't block the clock: <see cref="Day"/> from
/// <see cref="From"/> up to (not including) <see cref="To"/>.</summary>
public sealed class TvIgnoreWindow
{
    /// <summary>"Thursday", or its first three letters ("Thu").</summary>
    public string Day { get; set; } = "";
    /// <summary>24-hour "HH:mm".</summary>
    public string From { get; set; } = "";
    public string To { get; set; } = "";

    public bool Contains(DateTime now) =>
        TryParseDay(Day, out var day) && now.DayOfWeek == day
        && TimeOnly.TryParse(From, out var from) && TimeOnly.TryParse(To, out var to)
        && TimeOnly.FromDateTime(now) is var t && t >= from && t < to;

    public bool IsValid => TryParseDay(Day, out _) && TimeOnly.TryParse(From, out var f)
                           && TimeOnly.TryParse(To, out var t) && f < t;

    public override string ToString() => $"{Day} {From}-{To}";

    private static bool TryParseDay(string s, out DayOfWeek day)
    {
        s = s.Trim();
        foreach (var d in Enum.GetValues<DayOfWeek>())
        {
            var name = d.ToString();
            if (s.Equals(name, StringComparison.OrdinalIgnoreCase)
                || (s.Length >= 3 && name.StartsWith(s, StringComparison.OrdinalIgnoreCase)))
            {
                day = d;
                return true;
            }
        }
        day = default;
        return false;
    }
}

/// <summary>
/// Calls the song-start / song-end URLs from <see cref="SpeakerSettings"/>. PiClock knows
/// nothing about what is behind them; on the Pi it is a home-automation service that switches
/// the soundbar to the Pi's input when the TV is off. Failures are logged and never stop a song.
/// </summary>
public sealed class SpeakerHooks : IDisposable
{
    private readonly SpeakerSettings _cfg;
    private readonly HttpClient _http = new();

    public SpeakerHooks(SpeakerSettings cfg) => _cfg = cfg;

    public bool HasHooks => _cfg.SongStart.Length > 0;

    /// <summary>Asks whether music may play now. True when there is no hook, or the hook
    /// fails or does not answer in time, so a broken hook never silences the clock.
    /// <paramref name="overrideTv"/> adds overrideTv=true: a grown-up said to play over the TV.</summary>
    public async Task<bool> SongStartAsync(bool overrideTv = false)
    {
        if (!HasHooks) return true;
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(_cfg.WaitSeconds));
            string url = _cfg.SongStart;
            if (overrideTv) url += (url.Contains('?') ? "&" : "?") + "overrideTv=true";
            using var resp = await _http.PostAsync(url, null, timeout.Token);
            string body = await resp.Content.ReadAsStringAsync(timeout.Token);
            if (!resp.IsSuccessStatusCode)
            {
                Console.Error.WriteLine($"speaker: song-start answered {(int)resp.StatusCode}; playing anyway");
                return true;
            }
            using var doc = JsonDocument.Parse(body.Length > 0 ? body : "{}");
            return !(doc.RootElement.ValueKind == JsonValueKind.Object
                     && doc.RootElement.TryGetProperty("play", out var play)
                     && play.ValueKind == JsonValueKind.False);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or UriFormatException or InvalidOperationException)
        {
            Console.Error.WriteLine($"speaker: song-start failed ({ex.Message}); playing anyway");
            return true;
        }
    }

    /// <summary>Tells the hook the song is over. Fire and forget.</summary>
    public void SongEnd()
    {
        if (_cfg.SongEnd.Length == 0) return;
        _ = Task.Run(async () =>
        {
            try
            {
                using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
                using var resp = await _http.PostAsync(_cfg.SongEnd, null, timeout.Token);
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or UriFormatException or InvalidOperationException)
            {
                Console.Error.WriteLine($"speaker: song-end failed ({ex.Message})");
            }
        });
    }

    public void Dispose() => _http.Dispose();
}
