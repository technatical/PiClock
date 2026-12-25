using System.Net;
using System.Text.Json;

namespace PiClock.Remote;

/// <summary>Settings from songs.json ("remote" section).</summary>
public sealed class RemoteSettings
{
    /// <summary>Address the remote-control API listens on, e.g. "http://127.0.0.1:8091/".
    /// There is no login, so keep it on 127.0.0.1 and let a service on the same machine do
    /// the talking. Empty: no API.</summary>
    public string Listen { get; set; } = "";
}

/// <summary>What the clock is doing, for a remote to show.</summary>
/// <param name="State">"clock", "picker", "starting", "moving", "song" or "nap".</param>
/// <param name="Scenes">The scenes that can be played, in the picker's order.</param>
/// <param name="Scene">The scene on screen, if any.</param>
/// <param name="TvOverride">"Play over the TV" is on: the TV doesn't block taps or songs.</param>
public sealed record ClockStatus(
    string State, IReadOnlyList<string> Scenes, string? Scene, double? SongSeconds,
    double? SongLength, bool TvOn, bool TvOverride, bool Napping, double NapSeconds);

/// <summary>Whether a request was carried out, and if not, why.
/// <paramref name="Reason"/> is a code ("tv", "nap", "busy", "scene", "idle").</summary>
public sealed record RemoteResult(bool Ok, string? Reason = null, string? Error = null);

/// <summary>What the remote can ask of the clock. Called off the UI thread.</summary>
public interface IRemoteControlled
{
    Task<ClockStatus> StatusAsync();
    Task<RemoteResult> PlayAsync(string scene, bool overrideTv, bool overrideNap);
    Task<RemoteResult> StopAsync();
    Task<RemoteResult> EndNapAsync();
    Task<RemoteResult> SetTvOverrideAsync(bool on);
}

/// <summary>
/// A small HTTP API so another service can play a song without touching the screen:
/// GET /state, POST /play?scene=bus[&amp;overrideTv=true][&amp;overrideNap=true], POST /stop,
/// POST /end-nap and POST /tv-override?on=true|false. A request the clock turns down answers 409 with the reason. If the port
/// can't be opened the clock carries on without it.
/// </summary>
public sealed class RemoteServer : IDisposable
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly HttpListener _listener = new();
    private readonly IRemoteControlled _clock;

    private RemoteServer(IRemoteControlled clock) => _clock = clock;

    /// <summary>Starts listening. Null when no address is set or it can't be used.</summary>
    public static RemoteServer? Start(RemoteSettings cfg, IRemoteControlled clock)
    {
        if (string.IsNullOrWhiteSpace(cfg.Listen)) return null;
        var server = new RemoteServer(clock);
        try
        {
            server._listener.Prefixes.Add(cfg.Listen.Trim().TrimEnd('/') + "/");
            server._listener.Start();
        }
        catch (Exception ex) when (ex is HttpListenerException or ArgumentException
                                      or System.Net.Sockets.SocketException)
        {
            Console.Error.WriteLine($"remote: can't listen on {cfg.Listen} ({ex.Message}); no remote control");
            server.Dispose();
            return null;
        }
        _ = Task.Run(server.ListenAsync);
        return server;
    }

    public void Dispose() => _listener.Close();

    private async Task ListenAsync()
    {
        while (_listener.IsListening)
        {
            HttpListenerContext ctx;
            try { ctx = await _listener.GetContextAsync(); }
            catch (Exception ex) when (ex is HttpListenerException or ObjectDisposedException or InvalidOperationException) { return; }
            _ = HandleAsync(ctx);
        }
    }

    private async Task HandleAsync(HttpListenerContext ctx)
    {
        try
        {
            var q = ctx.Request.QueryString;
            string route = $"{ctx.Request.HttpMethod} {ctx.Request.Url?.AbsolutePath.TrimEnd('/')}";
            object? body = route switch
            {
                "GET /state"    => await _clock.StatusAsync(),
                "POST /play"    => await _clock.PlayAsync(q["scene"] ?? "", q["overrideTv"] == "true", q["overrideNap"] == "true"),
                "POST /stop"    => await _clock.StopAsync(),
                "POST /end-nap" => await _clock.EndNapAsync(),
                "POST /tv-override" => await _clock.SetTvOverrideAsync(q["on"] == "true"),
                _ => null
            };
            ctx.Response.StatusCode = body switch
            {
                null => 404,
                RemoteResult { Ok: false } => 409,
                _ => 200
            };
            ctx.Response.ContentType = "application/json";
            var bytes = JsonSerializer.SerializeToUtf8Bytes(body ?? new RemoteResult(false, "route", "No such command"), JsonOptions);
            await ctx.Response.OutputStream.WriteAsync(bytes);
            ctx.Response.Close();
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"remote: {ex.Message}");
            try { ctx.Response.Abort(); } catch { }
        }
    }
}
