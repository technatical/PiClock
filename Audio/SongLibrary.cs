using System.Text.Json;
using System.Text.Json.Serialization;
using PiClock.Remote;

namespace PiClock.Audio;

/// <summary>One playable song: absolute path plus per-song trim and fade settings (seconds).
/// End = 0 means play to the end of the file. A Spotify song has no path but a track id
/// (fade and gain do not apply to it). Animation names the scene that plays with it.</summary>
public sealed record Song(string Path, double Start, double FadeIn, double Gain = 0,
                          double End = 0, double FadeOut = 0,
                          string? SpotifyTrack = null, string Animation = "bus");

/// <summary>Play-limit settings from songs.json ("limit" section).</summary>
public sealed class LimitConfig
{
    /// <summary>How many plays trigger the nap.</summary>
    public int Plays { get; set; } = 3;
    /// <summary>The plays must all start within this many minutes.</summary>
    public double SpanMinutes { get; set; } = 5;
    /// <summary>How long the bus naps once triggered.</summary>
    public double CooldownMinutes { get; set; } = 10;
    /// <summary>Clip played when the bus is tapped during a nap (file name in assets).</summary>
    public string? ComeBackLater { get; set; } = "come-back-soon.mp3";
    /// <summary>Gain in dB applied to that clip (positive = louder).</summary>
    public double ComeBackLaterGain { get; set; }
    /// <summary>Minimum seconds between plays of that clip, so tap-spamming doesn't stutter it.</summary>
    public double ClipEverySeconds { get; set; } = 20;
    /// <summary>During a song or the nap, a tap only counts after this many quiet seconds
    /// since the previous tap, so a flurry of taps can't dismiss the song. On the plain
    /// clock the first tap always opens the picker.</summary>
    public double TapDebounceSeconds { get; set; } = 2;
    /// <summary>A tap can't end a song until it has played this many seconds.</summary>
    public double SongGraceSeconds { get; set; } = 15;
    /// <summary>Holding one finger still this long ends the nap and clears the play count.
    /// Long enough that a toddler resting a hand on the screen doesn't do it by accident.</summary>
    public double GrownUpHoldSeconds { get; set; } = 3;
}

/// <summary>
/// Loads assets/songs.json and hands out a song per play for the scene picked on screen
/// (random among that scene's songs, never the same one twice in a row). If the file is
/// missing, every MP3 in the assets folder is a bus song with no offset.
/// </summary>
public sealed class SongLibrary
{
    private sealed class SongEntry
    {
        public string File { get; set; } = "";
        /// <summary>Spotify song link (Share > Copy Song Link) or spotify:track: URI, in place of File.</summary>
        public string Spotify { get; set; } = "";
        /// <summary>Scene to show: "bus" (default), "rainbow", "spider", "head" or "ball".</summary>
        public string Animation { get; set; } = "bus";
        public double Start { get; set; }
        public double FadeIn { get; set; }
        /// <summary>Gain in dB (positive = louder). Peaks are not limited, so keep it modest.</summary>
        public double Gain { get; set; }
        /// <summary>Seconds (from the start of the file) to stop at; 0 = end of file.
        /// Use it to trim a silent or fading tail so the bus and the music end together.</summary>
        public double End { get; set; }
        /// <summary>Seconds of fade-out ending at End.</summary>
        public double FadeOut { get; set; }
    }

    private sealed class LibraryFile
    {
        public List<SongEntry> Songs { get; set; } = [];
        public LimitConfig? Limit { get; set; }
        public SpotifySettings? Spotify { get; set; }
        public SpeakerSettings? Speaker { get; set; }
        public RemoteSettings? Remote { get; set; }
    }

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        NumberHandling = JsonNumberHandling.AllowReadingFromString
    };

    private readonly List<Song> _songs = [];        // local and Spotify, in songs.json order
    private readonly Random _rng = new();
    private readonly Dictionary<string, Song> _last = [];

    public LimitConfig Limit { get; } = new();
    public SpotifySettings Spotify { get; } = new();
    public SpeakerSettings Speaker { get; } = new();
    public RemoteSettings Remote { get; } = new();
    public string? ComeBackLaterPath { get; }
    public int Count => _songs.Count;
    public int SpotifyCount => _songs.Count(x => x.SpotifyTrack != null);

    /// <summary>Each scene that has at least one song, in the order songs.json first names it.
    /// The bus is always first, even with no bus song found: it then drives silently.</summary>
    public IReadOnlyList<string> Scenes =>
        _songs.Select(x => x.Animation).Prepend("bus").Distinct().ToList();

    public SongLibrary(string assetsDir)
    {
        var jsonPath = Path.Combine(assetsDir, "songs.json");
        LibraryFile? lib = null;
        try
        {
            if (File.Exists(jsonPath))
                lib = JsonSerializer.Deserialize<LibraryFile>(File.ReadAllText(jsonPath), JsonOptions);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"songs.json: {ex.Message}");
        }

        if (lib?.Limit != null) Limit = lib.Limit;
        if (lib?.Spotify != null) Spotify = lib.Spotify;
        if (lib?.Speaker != null) Speaker = lib.Speaker;
        if (lib?.Remote != null) Remote = lib.Remote;

        if (!string.IsNullOrWhiteSpace(Limit.ComeBackLater))
        {
            var clip = Path.Combine(assetsDir, Limit.ComeBackLater);
            if (File.Exists(clip)) ComeBackLaterPath = clip;
            else Console.Error.WriteLine($"songs.json: come-back clip not found: {clip}");
        }

        foreach (var e in lib?.Songs ?? [])
        {
            string animation = string.IsNullOrWhiteSpace(e.Animation) ? "bus" : e.Animation.Trim().ToLowerInvariant();
            if (!string.IsNullOrWhiteSpace(e.Spotify))
            {
                if (SpotifyTrackId(e.Spotify) is not { } track)
                {
                    Console.Error.WriteLine($"songs.json: not a Spotify song link, skipping: {e.Spotify}");
                    continue;
                }
                double spEnd = e.End > e.Start ? e.End : 0;
                _songs.Add(new Song("", Math.Max(0, e.Start), 0, 0, spEnd, 0, track, animation));
                continue;
            }
            if (string.IsNullOrWhiteSpace(e.File)) continue;
            var path = Path.Combine(assetsDir, e.File);
            if (!File.Exists(path))
            {
                Console.Error.WriteLine($"songs.json: song not found, skipping: {path}");
                continue;
            }
            double end = e.End > e.Start ? e.End : 0;
            _songs.Add(new Song(path, Math.Max(0, e.Start), Math.Max(0, e.FadeIn), e.Gain,
                                end, end > 0 ? Math.Max(0, e.FadeOut) : 0, null, animation));
        }

        // No local songs listed (or none usable): every MP3 in the folder is a bus song
        if (!_songs.Any(x => x.SpotifyTrack == null) && Directory.Exists(assetsDir))
        {
            foreach (var mp3 in Directory.EnumerateFiles(assetsDir, "*.mp3").OrderBy(p => p))
            {
                if (string.Equals(mp3, ComeBackLaterPath, StringComparison.OrdinalIgnoreCase)) continue;
                _songs.Add(new Song(mp3, 0, 0));
            }
        }
    }

    /// <summary>Random song for the scene, avoiding an immediate repeat when there is a
    /// choice. Null if no song has that scene.</summary>
    public Song? Pick(string animation)
    {
        var songs = _songs.Where(x => x.Animation == animation).ToList();
        if (songs.Count == 0) return null;

        _last.TryGetValue(animation, out var last);
        Song pick;
        do pick = songs[_rng.Next(songs.Count)];
        while (songs.Count > 1 && pick == last);
        return _last[animation] = pick;
    }

    /// <summary>The 22-character track id from https://open.spotify.com/track/ID?si=…
    /// (also with an /intl-xx/ segment) or spotify:track:ID. Null if it is neither.</summary>
    internal static string? SpotifyTrackId(string link)
    {
        link = link.Trim();
        string? id = null;
        if (link.StartsWith("spotify:track:", StringComparison.OrdinalIgnoreCase))
            id = link["spotify:track:".Length..];
        else if (Uri.TryCreate(link, UriKind.Absolute, out var uri)
                 && uri.Host.EndsWith("spotify.com", StringComparison.OrdinalIgnoreCase))
        {
            var parts = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
            int t = Array.IndexOf(parts, "track");
            if (t >= 0 && t + 1 < parts.Length) id = parts[t + 1];
        }
        return id is { Length: 22 } && id.All(char.IsAsciiLetterOrDigit) ? id : null;
    }
}
