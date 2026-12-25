using System.Net.Http;
using System.Text.Json;

namespace PiClock.Audio;

/// <summary>
/// Keeps track of whether the TV is on by reading <see cref="SpeakerSettings.TvState"/> in the
/// background, so a tap never waits on the network. Expects PiRemote's /api/state shape:
/// { "tv": { "power": "on" } }. When the URL is empty, fails or doesn't answer, the TV counts
/// as off, so a broken service never locks the clock.
/// </summary>
public sealed class TvWatcher : IDisposable
{
    private readonly SpeakerSettings _cfg;
    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(4) };
    private readonly CancellationTokenSource _stop = new();
    private volatile bool _isOn;
    private string? _lastError;

    /// <summary>Raised on the polling thread when the TV turns on or off.</summary>
    public event Action<bool>? Changed;

    /// <summary>Raised on the polling thread when the TV itself was on and has now said "off"
    /// twice running. Unlike <see cref="Changed"/>, a tvIgnore window or a failed check
    /// doesn't raise it.</summary>
    public event Action? TurnedOff;

    public TvWatcher(SpeakerSettings cfg)
    {
        _cfg = cfg;
        foreach (var w in cfg.TvIgnore.Where(w => !w.IsValid))
            Console.Error.WriteLine($"tv: ignoring tvIgnore window \"{w}\" (needs a day and from < to, HH:mm)");
        if (cfg.TvState.Length > 0) _ = Task.Run(PollAsync);
    }

    /// <summary>True while the TV is on, outside the tvIgnore windows.</summary>
    public bool IsOn => _isOn;

    /// <summary>True during one of the weekly tvIgnore windows.</summary>
    public bool IsIgnoredNow(DateTime now) => _cfg.TvIgnore.Any(w => w.Contains(now));

    private async Task PollAsync()
    {
        bool wasOn = false;
        int offReads = 0;
        var every = TimeSpan.FromSeconds(Math.Max(1, _cfg.TvPollSeconds));
        while (!_stop.IsCancellationRequested)
        {
            // During a tvIgnore window the TV counts as off (and isn't even asked).
            bool? read = IsIgnoredNow(DateTime.Now) ? null : await ReadAsync();
            bool on = read == true;
            if (on)
            {
                wasOn = true;
                offReads = 0;
            }
            else if (read == false && wasOn && ++offReads >= 2)
            {
                wasOn = false;
                offReads = 0;
                TurnedOff?.Invoke();
            }
            if (on != _isOn)
            {
                _isOn = on;
                Changed?.Invoke(on);
            }
            try { await Task.Delay(every, _stop.Token); }
            catch (OperationCanceledException) { return; }
        }
    }

    /// <summary>Whether the TV is on; null when the check failed or made no sense.</summary>
    private async Task<bool?> ReadAsync()
    {
        try
        {
            using var doc = JsonDocument.Parse(await _http.GetStringAsync(_cfg.TvState, _stop.Token));
            _lastError = null;
            return doc.RootElement.ValueKind == JsonValueKind.Object
                && doc.RootElement.TryGetProperty("tv", out var tv)
                && tv.ValueKind == JsonValueKind.Object
                && tv.TryGetProperty("power", out var power)
                && power.ValueKind == JsonValueKind.String
                    ? power.GetString() == "on"
                    : null;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException
                                      or UriFormatException or InvalidOperationException)
        {
            // Say so once per kind of failure, not every few seconds
            if (_lastError != ex.Message && !_stop.IsCancellationRequested)
                Console.Error.WriteLine($"tv: state check failed ({ex.Message}); treating the TV as off");
            _lastError = ex.Message;
            return null;
        }
    }

    public void Dispose()
    {
        _stop.Cancel();
        _http.Dispose();
    }
}
