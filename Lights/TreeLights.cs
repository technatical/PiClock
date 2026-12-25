using System.Diagnostics;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace PiClock.Lights;

/// <summary>One moment of a song on the Christmas tree: the whole tree goes to
/// <paramref name="Peak"/> over <paramref name="RiseMs"/>, then settles to
/// <paramref name="Rest"/> over <paramref name="FallMs"/> and stays there until the next cue.</summary>
/// <param name="At">Seconds from the start of the song.</param>
/// <param name="White">0 = the multicolour lights, 100 = the white ones, between = both.</param>
/// <param name="Peak">Brightness, % of the tree's own brightness setting.</param>
/// <param name="Rest">Brightness afterwards, %.</param>
/// <param name="Twinkle">Depth of a gentle shimmer, %.</param>
public readonly record struct TreeCue(
    double At, int White, int Peak, int Rest, int RiseMs, int FallMs, int Twinkle = 0);

/// <summary>Settings from assets/tree.json. The file lives on the Pi only: it holds a Home
/// Assistant access token.</summary>
public sealed class TreeConfig
{
    /// <summary>Home Assistant's address, e.g. "http://192.168.1.20:8123".</summary>
    public string HomeAssistant { get; set; } = "";
    /// <summary>A long-lived access token made on the Home Assistant profile page.</summary>
    public string Token { get; set; } = "";
    /// <summary>The tree's ESPHome name, with underscores for dashes.</summary>
    public string Device { get; set; } = "xmas_tree";
    /// <summary>Cues are sent this much early, to make up for the trip through Home Assistant.</summary>
    public double LeadMs { get; set; } = 100;
}

/// <summary>
/// Plays a scene's <see cref="TreeCue"/>s on a Christmas tree run by ESPHome, through Home
/// Assistant (its song_cue and song_end actions). The tree shows them on top of its normal
/// look and goes back by itself if the cues stop, so there is nothing to save or restore here.
/// Everything is best-effort and runs off the UI thread; failures only write to stderr.
/// </summary>
public sealed class TreeLights : IDisposable
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    /// <summary>How long past the next cue the tree waits before it gives up on us.</summary>
    private const double HoldMarginSeconds = 10;
    /// <summary>The same after the last cue, when only the end of the song is left.</summary>
    private const double LastHoldSeconds = 60;
    /// <summary>Failures in a row before the rest of the song's cues are dropped.</summary>
    private const int MaxFailures = 3;

    private readonly TreeConfig _cfg;
    private readonly HttpClient _http;
    private CancellationTokenSource? _cts;
    private Task _run = Task.CompletedTask;

    public TreeLights(TreeConfig cfg)
    {
        _cfg = cfg;
        _http = new HttpClient
        {
            BaseAddress = new Uri(cfg.HomeAssistant.Trim().TrimEnd('/') + "/"),
            Timeout = TimeSpan.FromSeconds(2)
        };
        _http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", cfg.Token.Trim());
    }

    /// <summary>Loads tree.json from the assets folder. Null (no tree) if the file is missing
    /// or incomplete.</summary>
    public static TreeLights? Load(string assetsDir)
    {
        var path = Path.Combine(assetsDir, "tree.json");
        if (!File.Exists(path)) return null;
        try
        {
            var cfg = JsonSerializer.Deserialize<TreeConfig>(File.ReadAllText(path), JsonOptions);
            if (cfg is null || string.IsNullOrWhiteSpace(cfg.HomeAssistant)
                || string.IsNullOrWhiteSpace(cfg.Token) || string.IsNullOrWhiteSpace(cfg.Device))
            {
                Console.Error.WriteLine("tree.json: homeAssistant, token and device are all required; tree disabled");
                return null;
            }
            return new TreeLights(cfg);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"tree.json: {ex.Message}; tree disabled");
            return null;
        }
    }

    /// <summary>A song has just started. Null or empty cues leave the tree alone.</summary>
    public void SongStarted(IReadOnlyList<TreeCue>? cues)
    {
        SongEnded();
        if (cues is not { Count: > 0 }) return;

        var clock = Stopwatch.StartNew();
        var previous = _run;
        var cts = _cts = new CancellationTokenSource();
        _run = Task.Run(() => RunAsync(cues, clock, previous, cts.Token));
    }

    /// <summary>The song is over: the tree fades back to its normal look.</summary>
    public void SongEnded()
    {
        _cts?.Cancel();
        _cts = null;
    }

    /// <summary>Ends the song and waits (bounded) for the tree to be told, for shutdown.</summary>
    public void EndNow(TimeSpan timeout)
    {
        SongEnded();
        try { _run.Wait(timeout); } catch { }
    }

    public void Dispose() => _http.Dispose();

    private async Task RunAsync(IReadOnlyList<TreeCue> cues, Stopwatch clock, Task previous, CancellationToken ct)
    {
        await previous;   // so the last song's "end" can't arrive after this song's first cue

        bool sent = false;
        int failures = 0;
        try
        {
            for (int i = 0; i < cues.Count && failures < MaxFailures; i++)
            {
                double now = clock.Elapsed.TotalSeconds + _cfg.LeadMs / 1000;
                if (i + 1 < cues.Count && cues[i + 1].At <= now) continue;   // running late: skip to the latest

                var wait = TimeSpan.FromSeconds(cues[i].At - now);
                if (wait > TimeSpan.Zero) await Task.Delay(wait, ct);
                ct.ThrowIfCancellationRequested();

                var cue = cues[i];
                double hold = i + 1 < cues.Count ? cues[i + 1].At - cue.At + HoldMarginSeconds : LastHoldSeconds;
                sent = true;
                // Not cancelled mid-request: it could still reach the tree, after the "end".
                bool ok = await CallAsync("song_cue", new
                {
                    white = cue.White,
                    peak = cue.Peak,
                    rest = cue.Rest,
                    rise_ms = cue.RiseMs,
                    fall_ms = cue.FallMs,
                    twinkle = cue.Twinkle,
                    hold_s = (int)Math.Ceiling(hold)
                }, log: failures == 0);
                failures = ok ? 0 : failures + 1;
            }
            if (failures >= MaxFailures)
                Console.Error.WriteLine("tree: not answering; leaving it alone for the rest of the song");
            else
                await Task.Delay(Timeout.Infinite, ct);   // the last cue stays until the song ends
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { Console.Error.WriteLine($"tree: {ex.Message}"); }

        if (sent) await CallAsync("song_end", new { }, log: failures == 0);
    }

    /// <summary>Calls one of the tree's actions. False (and a line on stderr) if it failed.</summary>
    private async Task<bool> CallAsync(string action, object data, bool log)
    {
        try
        {
            using var resp = await _http.PostAsJsonAsync($"api/services/esphome/{_cfg.Device.Trim()}_{action}", data);
            if (resp.IsSuccessStatusCode) return true;
            if (log)
                Console.Error.WriteLine($"tree: {action}: Home Assistant answered {(int)resp.StatusCode}"
                    + ((int)resp.StatusCode == 401 ? " (check the token in tree.json)" : ""));
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            if (log) Console.Error.WriteLine($"tree: {action}: {ex.Message}");
        }
        return false;
    }
}
