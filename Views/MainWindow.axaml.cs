using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using PiClock.Audio;
using PiClock.Controls;
using PiClock.Lights;
using PiClock.Logging;
using PiClock.Remote;
using PiClock.ViewModels;

namespace PiClock.Views;

public partial class MainWindow : Window, IRemoteControlled
{
    // ── Gesture tracking (one finger at a time) ──
    private Point? _gestureStart;
    private DateTime _gestureStartTime;
    private int _gesturePointerId;
    private bool _gestureSpoiled;    // another finger (or a palm) touched during the gesture

    // A gesture whose release never arrived is forgotten after this long
    private const double StaleGestureSeconds = 10;

    // ── Transition animation ──
    private enum Phase { None, ModeOut, ModeIn, BusEnter, BusExit }

    private Phase _phase = Phase.None;
    private readonly TranslateTransform _clockSlide = new();
    private readonly TranslateTransform _busSlide = new();
    private DispatcherTimer? _transTimer;
    private DispatcherTimer? _autoDismissTimer;
    private double _progress;
    private double _swipeDir;       // -1 = left, +1 = right

    private const double FrameMs   = 16;    // ~60 fps
    private const double OutMs     = 180;   // snappy slide-out
    private const double InMs      = 250;   // smooth slide-in
    private const double BusMs     = 400;   // bus enter/exit

    // ── Song picker: a tap shows one button per scene ──
    private SongPicker _picker = null!;
    private TouchRipples _ripples = null!;   // a ripple under every finger, acted on or not
    private DispatcherTimer? _pickerTimer;
    private const double PickerSeconds = 15;   // closes by itself if nothing is picked

    // ── Audio playback (mpv / Soloist → PipeWire → Bluetooth speaker or wired output) ──
    private readonly SongLibrary _library;
    private readonly SpeakerHooks _speaker;
    private bool _starting;          // waiting for the song-start hook; taps do nothing meanwhile
    private bool _speakerClaimed;    // song-start was called for the song on screen
    private readonly PlayLimiter _limiter;
    private double _songDuration   = 39;   // overridden by ffprobe at runtime
    private Process? _audioProcess;

    // ── Spotify songs (only when songs.json lists some), played by Spotify Soloist ──
    private readonly SpotifyPlayer? _spotify;
    /// <summary>Scene length while Spotify has not said how long a song without "end" is.</summary>
    private const double UnknownSpotifyLength = 180;

    // ── The scene on screen (bus, rainbow, …) and the song it belongs to ──
    private SongScene? _scene;
    private Song? _sceneSong;
    private DateTime _sceneStartedAt;

    // ── Hue lights follow the bus (only when assets/hue.json exists) ──
    private readonly HueLights? _hue;

    // ── The Christmas tree plays along (only when assets/tree.json exists) ──
    private readonly TreeLights? _tree;

    // ── Nap (too many plays in a row) ──
    private DispatcherTimer? _napTimer;
    private DateTime _lastClipAt = DateTime.MinValue;
    private DateTime _lastTapAt  = DateTime.MinValue;

    // ── Every touch and what came of it, in logs/taps-YYYY-MM-DD.csv ──
    private readonly TapLog _tapLog = new(Path.Combine(AppContext.BaseDirectory, "logs"));

    // ── While the TV is on, taps leave the clock alone (speaker.tvState in songs.json) ──
    private readonly TvWatcher _tv;
    // "Play over the TV", switched on from the remote: taps and songs work as if the TV were
    // off. Switches itself off when the TV does (or the clock restarts).
    private bool _tvOverride;
    private bool TvBlocks => _tv.IsOn && !_tvOverride;

    // ── Songs can be played from another service on the Pi ("remote" in songs.json) ──
    private readonly RemoteServer? _remote;
    private string? _sceneName;      // the scene asked for last, e.g. "bus"

    public MainWindow()
    {
        InitializeComponent();

        _library = new SongLibrary(Path.Combine(AppContext.BaseDirectory, "assets"));
        _limiter = new PlayLimiter(_library.Limit);
        _speaker = new SpeakerHooks(_library.Speaker);
        _tv = new TvWatcher(_library.Speaker);
        _tv.Changed += on => Dispatcher.UIThread.Post(() =>
            _tapLog.Event(on ? "tv-on" : "tv-off", on ? "tv on" : "clock",
                          _tv.IsIgnoredNow(DateTime.Now) ? "tvIgnore window" : ""));
        _tv.TurnedOff += () => Dispatcher.UIThread.Post(() => SetTvOverride(false, "TV turned off"));
        _hue =HueLights.Load(Path.Combine(AppContext.BaseDirectory, "assets"));
        _tree = TreeLights.Load(Path.Combine(AppContext.BaseDirectory, "assets"));
        if (_library.SpotifyCount > 0)
            _spotify = new SpotifyPlayer(_library.Spotify);

        // Always hide the cursor — this is a clock, not a desktop app
        Cursor = new Cursor(StandardCursorType.None);

        // Launch in kiosk mode when --kiosk is passed (intended for the Pi)
        var args = Environment.GetCommandLineArgs();
        if (args.Contains("--kiosk"))
        {
            WindowState = WindowState.FullScreen;
            SystemDecorations = SystemDecorations.None;
        }

        // Attach transition transforms (separate from anti-burn-in shift)
        this.FindControl<Panel>("ClockPanel")!.RenderTransform = _clockSlide;
        this.FindControl<Control>("SceneOverlay")!.RenderTransform = _busSlide;
        _picker = this.FindControl<SongPicker>("Picker")!;
        _ripples = this.FindControl<TouchRipples>("Ripples")!;
        _remote = RemoteServer.Start(_library.Remote, this);
    }

    // ════════════════════════════════════════════════════
    //  Touch / mouse gestures
    // ════════════════════════════════════════════════════

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        var now = DateTime.UtcNow;

        // Every finger gets a ripple straight away, even ones the rules below ignore, so the
        // screen always answers a touch.
        _ripples.Touch(e.GetPosition(this));

        // A second finger while one is already down spoils the gesture: palms, two hands
        // and pinches are never a tap, a pick or a grown-up hold.
        if (_gestureStart != null && e.Pointer.Id != _gesturePointerId
            && (now - _gestureStartTime).TotalSeconds < StaleGestureSeconds)
        {
            _gestureSpoiled = true;
            var p = e.GetPosition(this);
            LogTouch("press", e.Pointer, p, 0, 0, now, "extra finger: spoils the touch");
            return;
        }

        _gestureStart = e.GetPosition(this);
        _gestureStartTime = now;
        _gesturePointerId = e.Pointer.Id;
        _gestureSpoiled = false;
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        if (e.Pointer.Id == _gesturePointerId) _gestureStart = null;
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (_gestureStart is not { } start || e.Pointer.Id != _gesturePointerId) return;

        var now = DateTime.UtcNow;
        var end = e.GetPosition(this);
        double dx = end.X - start.X;           // positive = rightward
        double dy = start.Y - end.Y;           // positive = upward
        double absDx = Math.Abs(dx);
        double absDy = Math.Abs(dy);
        double ms = (now - _gestureStartTime).TotalMilliseconds;
        _gestureStart = null;

        // State and timings are logged as they were before this touch changed them
        var result = HandleRelease(end, absDx, absDy, ms, now, out var state, out var sinceLastTap, out var songSeconds);
        _tapLog.Touch("release", e.Pointer.Id, PointerKind(e.Pointer), end.X, end.Y, ms,
                      Math.Sqrt(dx * dx + dy * dy), sinceLastTap, songSeconds, state, result);
    }

    /// <summary>Acts on a lifted finger and says what was done with it, for the tap log.</summary>
    private string HandleRelease(Point end, double absDx, double absDy, double ms, DateTime now,
                                 out string state, out double? sinceLastTap, out double? songSeconds)
    {
        sinceLastTap = _lastTapAt == DateTime.MinValue ? null : (now - _lastTapAt).TotalMilliseconds;
        bool playing = DataContext is ClockViewModel { IsAnimationPlaying: true };
        songSeconds = playing ? (now - _sceneStartedAt).TotalSeconds : null;
        state = _starting ? "starting"
              : _picker.IsOpen ? "picker"
              : _phase != Phase.None ? "moving"
              : playing ? "song"
              : TvBlocks ? "tv on"
              : _limiter.IsLocked(DateTime.Now) ? "nap"
              : "clock";

        if (_gestureSpoiled)
        {
            // Still counts as tapping for the debounce, but does nothing
            _lastTapAt = now;
            return "ignored: more than one finger";
        }

        if (DataContext is not ClockViewModel vm) return "ignored: no clock";

        // Swipe gestures disabled for now (toddler mode 😄)
        // To restore (swipe up/down = bus, left/right = cycle clock mode), pass dx/dy in and add:
        //
        // if (dy > 80 && absDy > absDx * 1.5 && ms < 800
        //     && _phase == Phase.None && !vm.IsAnimationPlaying)
        // { BeginBusEnter(); return "swipe: bus"; }
        //
        // if (dy < -80 && absDy > absDx * 1.5 && ms < 800
        //     && vm.IsAnimationPlaying && _phase == Phase.None)
        // { BeginBusExit(); return "swipe: ended song"; }
        //
        // if (absDx > 80 && absDx > absDy * 1.5 && ms < 800
        //     && _phase == Phase.None && !vm.IsAnimationPlaying)
        // { BeginModeSlide(dx < 0 ? -1 : 1); return "swipe: mode"; }
        if (absDx >= 30 || absDy >= 30) return "ignored: swipe";

        // ── Tap → song picker, or dismiss the song (kid-friendly mode) ──

        // A song is about to start (the speaker can take a few seconds). The tap still
        // counts for the debounce, or the first tap once the bus arrives would end it.
        if (_starting)
        {
            _lastTapAt = now;
            return "ignored: song starting";
        }

        // Picker up: a tap on a button plays that scene's song. Taps elsewhere, and
        // taps before the buttons have bounced in, are ignored.
        if (_picker.IsOpen)
        {
            if (_picker.IsChosen)
            {
                _lastTapAt = now;
                return "ignored: song starting";
            }
            if (!_picker.IsReady) return "ignored: buttons not ready";
            if (_picker.ButtonAt(end) is not { } scene) return "ignored: missed the buttons";
            _lastTapAt = now;
            _ripples.Burst(end);
            // The picker stays up, showing the chosen button, until the song is ready
            _pickerTimer?.Stop();
            _picker.Choose(scene);
            StartSong(scene, _tvOverride);
            return $"picked {scene}";
        }

        // Long, still, one-finger hold: a grown-up ending the nap early (or clearing
        // the play count). While the TV is on it also opens the picker, which taps can't.
        // Shorter holds fall through and count as a tap.
        if (ms >= _library.Limit.GrownUpHoldSeconds * 1000)
        {
            _lastTapAt = now;
            ResetNap();
            if (_tv.IsOn && !vm.IsAnimationPlaying && _phase == Phase.None)
            {
                OpenPicker(end);
                return "grown-up hold: TV on, opened picker";
            }
            return "grown-up hold: nap reset";
        }

        // TV on: the clock stays a clock (the ripples still answer the touch), unless "play
        // over the TV" is on. A song a grown-up started anyway can still be tapped away below.
        if (TvBlocks && !vm.IsAnimationPlaying)
        {
            _lastTapAt = now;
            return "ignored: TV on";
        }

        // Rolling debounce: every tap resets the clock, only a tap after a quiet
        // spell is acted on. Mashing the screen can't cut the song short. On the plain
        // clock it doesn't apply: the first tap always opens the picker.
        bool tooSoon = (now - _lastTapAt).TotalSeconds < _library.Limit.TapDebounceSeconds;
        _lastTapAt = now;
        if (_phase != Phase.None) return "ignored: animating";

        if (vm.IsAnimationPlaying)
        {
            if (tooSoon) return "ignored: debounce";

            // Grace period: a song can't be tapped away in its first moments
            if ((now - _sceneStartedAt).TotalSeconds < _library.Limit.SongGraceSeconds)
                return "ignored: song grace period";
            _ripples.Burst(end);
            BeginBusExit();
            return "ended song";
        }
        if (_limiter.IsLocked(DateTime.Now))
        {
            if (tooSoon) return "ignored: debounce";
            PlayComeBackLater();
            return "nap: come-back clip";
        }
        OpenPicker(end);
        return "opened picker";
    }

    private void LogTouch(string evt, IPointer pointer, Point p, double heldMs, double movedPx,
                          DateTime now, string result) =>
        _tapLog.Touch(evt, pointer.Id, PointerKind(pointer), p.X, p.Y, heldMs, movedPx,
                      _lastTapAt == DateTime.MinValue ? null : (now - _lastTapAt).TotalMilliseconds,
                      null, "", result);

    private static string PointerKind(IPointer pointer) => pointer.Type switch
    {
        PointerType.Touch => "touch",
        PointerType.Mouse => "mouse",
        PointerType.Pen => "pen",
        _ => pointer.Type.ToString().ToLowerInvariant(),
    };

    // ════════════════════════════════════════════════════
    //  Mode slide (swipe left / right)
    // ════════════════════════════════════════════════════

    private void BeginModeSlide(double direction)
    {
        _swipeDir = direction;
        _progress = 0;
        _phase = Phase.ModeOut;
        StartTimer();
    }

    // ════════════════════════════════════════════════════
    //  Song picker
    // ════════════════════════════════════════════════════

    /// <summary>Shows a button per scene (up to five). With only one scene there is
    /// nothing to choose, so its song starts straight away. <paramref name="origin"/> is the
    /// tap that opened it: the screen dims in a circle spreading from there.</summary>
    private void OpenPicker(Point? origin = null)
    {
        var scenes = _library.Scenes.Take(5).ToList();
        if (scenes.Count <= 1)
        {
            StartSong(scenes.FirstOrDefault() ?? "bus");
            return;
        }

        _picker.Open(scenes, origin);
        _pickerTimer?.Stop();
        _pickerTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(PickerSeconds) };
        _pickerTimer.Tick += (_, _) => ClosePicker();
        _pickerTimer.Start();
    }

    private void ClosePicker()
    {
        _pickerTimer?.Stop();
        _pickerTimer = null;
        _picker.Close();
    }

    // ════════════════════════════════════════════════════
    //  Bus enter / exit
    // ════════════════════════════════════════════════════

    /// <summary>Asks the speaker hook (if any) whether music may play, then starts the scene,
    /// with its song or silently. Without a hook the answer is always yes, at once.
    /// <paramref name="overTv"/>: ask for the speaker even while the TV is on.</summary>
    private async void StartSong(string scene, bool overTv = false)
    {
        if (_starting) return;
        _starting = true;
        _sceneName = scene;
        bool withMusic = await _speaker.SongStartAsync(overTv);
        _starting = false;

        // Something else started in the meantime (a key press): give the speaker back.
        // Otherwise the chosen button stays up until the scene has slid in under it.
        if (_phase != Phase.None || DataContext is ClockViewModel { IsAnimationPlaying: true })
        {
            if (_picker.IsChosen) ClosePicker();
            if (_speaker.HasHooks) _speaker.SongEnd();
            return;
        }

        _speakerClaimed = _speaker.HasHooks;
        BeginBusEnter(scene, withMusic);
    }

    /// <summary>Starts a song for the scene ("bus", "rainbow", "spider", …) and the scene.
    /// Without music (the speaker is busy) the scene plays on its own.</summary>
    private void BeginBusEnter(string scene, bool withMusic = true)
    {
        var song = _library.Pick(scene);

        if (song is null)
            _songDuration = 39;
        else if (song.SpotifyTrack != null && !withMusic && song.End <= 0)
            _songDuration = _library.Speaker.SilentSceneSeconds;   // Soloist won't tell us the length
        else if (song.SpotifyTrack != null)
            _songDuration = song.End > 0 ? Math.Max(5, song.End - song.Start) : UnknownSpotifyLength;
        else
        {
            double end = ProbeAudioDuration(song.Path);
            if (song.End > 0) end = Math.Min(end, song.End);
            _songDuration = Math.Max(5, end - song.Start);
        }

        // Start the song's scene and tell it how long the song is — it adapts all timing
        if (_scene != null) _scene.IsPlaying = false;
        _scene = SceneFor(song?.Animation);
        _sceneSong = song;
        _sceneStartedAt = DateTime.UtcNow;
        _tapLog.Event("song-start", "song",
            $"{scene}, {_songDuration:0}s{(withMusic ? "" : ", no music")}");
        _scene.SongDuration = _songDuration;
        _scene.IsPlaying = true;
        _tree?.SongStarted(_scene.TreeCues);

        if (DataContext is ClockViewModel vm)
            vm.StartBusAnimation();

        if (!withMusic)
            StopAudio();
        else if (song?.SpotifyTrack != null && _spotify != null)
        {
            StopAudio();
            Task.Run(EnsureBluetoothConnected);
            _spotify.Play(song, length => Dispatcher.UIThread.Post(() => SongLengthKnown(song, length)));
        }
        else if (song != null) StartAudio(song);
        _hue?.BusArrived(_scene.LightColors, _scene.HueCues);
        _limiter.RecordPlayStart(DateTime.Now);
        _busSlide.Y = Bounds.Height;
        _progress = 0;
        _phase = Phase.BusEnter;
        StartTimer();
    }

    private void BeginBusExit()
    {
        _tapLog.Event("song-end", "song",
            $"after {(DateTime.UtcNow - _sceneStartedAt).TotalSeconds:0}s of {_songDuration:0}s");
        _autoDismissTimer?.Stop();
        _autoDismissTimer = null;
        StopAudio();
        if (_speakerClaimed)
        {
            _speakerClaimed = false;
            _speaker.SongEnd();
        }
        _hue?.BusLeft();
        _tree?.SongEnded();
        _progress = 0;
        _phase = Phase.BusExit;
        StartTimer();
    }

    // ════════════════════════════════════════════════════
    //  Animation driver
    // ════════════════════════════════════════════════════

    private void StartTimer()
    {
        _transTimer?.Stop();
        _transTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(FrameMs) };
        _transTimer.Tick += Tick;
        _transTimer.Start();
    }

    private void StopTimer()
    {
        _transTimer?.Stop();
        _transTimer = null;
        _phase = Phase.None;
    }

    private void Tick(object? sender, EventArgs e)
    {
        double w = Bounds.Width;
        double h = Bounds.Height;

        switch (_phase)
        {
            // ── Clock slides out in swipe direction ──
            case Phase.ModeOut:
            {
                _progress += FrameMs / OutMs;
                double t = Ease(Math.Min(_progress, 1));
                _clockSlide.X = _swipeDir * t * w;

                if (_progress >= 1)
                {
                    // Content is off-screen — switch the mode
                    if (DataContext is ClockViewModel vm)
                    {
                        if (_swipeDir < 0) vm.NextMode();
                        else vm.PreviousMode();
                    }

                    // Reposition on the opposite side for slide-in
                    _clockSlide.X = -_swipeDir * w;
                    _progress = 0;
                    _phase = Phase.ModeIn;
                }
                break;
            }

            // ── New mode slides in from opposite side ──
            case Phase.ModeIn:
            {
                _progress += FrameMs / InMs;
                double t = Ease(Math.Min(_progress, 1));
                _clockSlide.X = -_swipeDir * (1 - t) * w;

                if (_progress >= 1)
                {
                    _clockSlide.X = 0;
                    StopTimer();
                }
                break;
            }

            // ── Clock slides up, bus slides up from below ──
            case Phase.BusEnter:
            {
                _progress += FrameMs / BusMs;
                double t = Ease(Math.Min(_progress, 1));
                _clockSlide.Y = -t * h;
                _busSlide.Y = (1 - t) * h;

                if (_progress >= 1)
                {
                    _clockSlide.Y = -h;
                    _busSlide.Y = 0;
                    StopTimer();
                    if (_picker.IsChosen) ClosePicker();   // the picked button held on until now

                    // Auto-dismiss when the song ends
                    _autoDismissTimer = new DispatcherTimer
                    {
                        Interval = TimeSpan.FromSeconds(_songDuration)
                    };
                    _autoDismissTimer.Tick += (_, _) => BeginBusExit();
                    _autoDismissTimer.Start();
                }
                break;
            }

            // ── Bus slides down, clock slides back down ──
            case Phase.BusExit:
            {
                _progress += FrameMs / BusMs;
                double t = Ease(Math.Min(_progress, 1));
                _clockSlide.Y = -(1 - t) * h;
                _busSlide.Y = t * h;

                if (_progress >= 1)
                {
                    _clockSlide.Y = 0;
                    _busSlide.Y = h;

                    if (DataContext is ClockViewModel vm)
                        vm.StopBusAnimation();
                    if (_scene != null) _scene.IsPlaying = false;
                    _sceneSong = null;

                    StopTimer();

                    // Third play in a short span? The bus takes a nap.
                    if (_limiter.CheckAfterPlay(DateTime.Now))
                        BeginNap();
                }
                break;
            }
        }
    }

    /// <summary>The scene named in songs.json ("bus" when missing or unknown).</summary>
    private SongScene SceneFor(string? animation) =>
        animation switch
        {
            "rainbow" => this.FindControl<SongScene>("RainbowScene")!,
            "spider"  => this.FindControl<SongScene>("SpiderScene")!,
            "head"    => this.FindControl<SongScene>("HeadScene")!,
            "ball"    => this.FindControl<SongScene>("BallScene")!,
            _         => this.FindControl<SongScene>("BusScene")!
        };

    /// <summary>Spotify has said how long the playing song is: stretch or shorten the scene
    /// and its auto-dismiss to match, if that song is still on screen.</summary>
    private void SongLengthKnown(Song song, double length)
    {
        if (song != _sceneSong || _scene == null || _phase == Phase.BusExit) return;

        _songDuration = length;
        _scene.SongDuration = length;

        if (_autoDismissTimer != null)
        {
            _autoDismissTimer.Stop();
            double left = length - (DateTime.UtcNow - _sceneStartedAt).TotalSeconds;
            _autoDismissTimer.Interval = TimeSpan.FromSeconds(Math.Max(0.5, left));
            _autoDismissTimer.Start();
        }
    }

    // ════════════════════════════════════════════════════
    //  Audio playback (mpv → Bluetooth Echo Studio)
    // ════════════════════════════════════════════════════

    /// <summary>Probe audio duration via ffprobe. Falls back to 39s.</summary>
    private static double ProbeAudioDuration(string path)
    {
        if (!File.Exists(path)) return 39;
        try
        {
            var proc = Process.Start(new ProcessStartInfo("ffprobe",
                $"-v quiet -show_entries format=duration -of default=noprint_wrappers=1:nokey=1 \"{path}\"")
            {
                UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardOutput = true
            });
            if (proc == null) return 39;
            string output = proc.StandardOutput.ReadToEnd();
            proc.WaitForExit(5000);
            return double.TryParse(output.Trim(),
                System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture,
                out double dur) ? dur : 39;
        }
        catch { return 39; }
    }

    private void StartAudio(Song song)
    {
        try
        {
            StopAudio();

            // Reconnect Bluetooth if idle-disconnected, off the UI thread
            Task.Run(EnsureBluetoothConnected);

            if (!File.Exists(song.Path)) return;

            // Use wrapper script to guarantee PipeWire environment from systemd service.
            // The wrapper passes every argument through to mpv.
            var scriptPath = Path.Combine(AppContext.BaseDirectory, "play-audio.sh");
            bool useScript = File.Exists(scriptPath) && !OperatingSystem.IsWindows();

            var psi = new ProcessStartInfo(useScript ? scriptPath : "mpv")
            {
                UseShellExecute = false, CreateNoWindow = true
            };
            psi.Environment["XDG_RUNTIME_DIR"] = "/run/user/1000";

            if (!useScript)
            {
                psi.ArgumentList.Add("--no-video");
                psi.ArgumentList.Add("--no-terminal");
            }

            var inv = System.Globalization.CultureInfo.InvariantCulture;
            string startArg = song.Start.ToString("0.###", inv);
            if (song.Start > 0)
                psi.ArgumentList.Add($"--start={startArg}");
            if (song.End > 0)
                psi.ArgumentList.Add($"--end={song.End.ToString("0.###", inv)}");

            // afade runs on the file's own clock, so the fade must start at the offset,
            // not at zero, or it is already finished by the time playback begins.
            var filters = new List<string>();
            if (song.FadeIn > 0)
                filters.Add($"afade=t=in:st={startArg}:d={song.FadeIn.ToString("0.###", inv)}");
            if (song.End > 0 && song.FadeOut > 0)
                filters.Add($"afade=t=out:st={(song.End - song.FadeOut).ToString("0.###", inv)}:d={song.FadeOut.ToString("0.###", inv)}");
            if (Math.Abs(song.Gain) > 0.01)
                filters.Add($"volume={song.Gain.ToString("0.#", inv)}dB");
            if (filters.Count > 0)
                psi.ArgumentList.Add($"--af=lavfi=[{string.Join(",", filters)}]");

            psi.ArgumentList.Add(song.Path);
            _audioProcess = Process.Start(psi);
        }
        catch { /* Audio is best-effort — don't crash the clock */ }
    }

    /// <summary>Connects the Bluetooth speaker from songs.json (if one is set) only if
    /// bluetoothctl says it is not already connected, so the journal stays free of
    /// "already connected" complaints on every play.</summary>
    private void EnsureBluetoothConnected()
    {
        string mac = _library.Speaker.Bluetooth.Trim();
        if (mac.Length == 0) return;
        try
        {
            using var info = Process.Start(new ProcessStartInfo("bluetoothctl", $"info {mac}")
            {
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true
            });
            if (info == null) return;
            string status = info.StandardOutput.ReadToEnd();
            info.WaitForExit(3000);
            if (status.Contains("Connected: yes")) return;

            using var connect = Process.Start(new ProcessStartInfo("bluetoothctl", $"connect {mac}")
            {
                UseShellExecute = false, CreateNoWindow = true
            });
            connect?.WaitForExit(10000);
        }
        catch { /* best effort */ }
    }

    // ════════════════════════════════════════════════════
    //  Nap: three plays in five minutes → ten minute cooldown
    // ════════════════════════════════════════════════════

    private void BeginNap()
    {
        _tapLog.Event("nap-start", "nap", "");
        var nap = this.FindControl<NapCountdown>("NapOverlay");
        if (nap == null) return;

        UpdateNap(nap);
        nap.IsActive = true;

        _napTimer?.Stop();
        _napTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _napTimer.Tick += (_, _) =>
        {
            if (_limiter.IsLocked(DateTime.Now)) UpdateNap(nap);
            else EndNap();
        };
        _napTimer.Start();
    }

    private void UpdateNap(NapCountdown nap)
    {
        var now = DateTime.Now;
        var left = _limiter.Remaining(now);
        nap.Fraction = _limiter.RemainingFraction(now);
        nap.RemainingText = $"{(int)left.TotalMinutes}:{left.Seconds:00}";
    }

    /// <summary>Long press: end the nap now if there is one, and forget recent plays so the
    /// next ones don't bring it straight back.</summary>
    private void ResetNap()
    {
        if (_napTimer != null) EndNap();
        else _limiter.ClearLock();
    }

    private void EndNap()
    {
        _tapLog.Event("nap-end", "nap", "");
        _napTimer?.Stop();
        _napTimer = null;
        _limiter.ClearLock();

        var nap = this.FindControl<NapCountdown>("NapOverlay");
        if (nap != null) nap.IsActive = false;
    }

    /// <summary>Tapped during the nap: play the "come back soon" clip, but not more than
    /// once every few seconds so a determined tapper doesn't get a stuttering loop. The
    /// speaker hook is asked first like for a song (and told straight away that it's over;
    /// the hook waits a while before putting the speaker back, so the clip still plays).</summary>
    private async void PlayComeBackLater()
    {
        var now = DateTime.Now;
        if ((now - _lastClipAt).TotalSeconds < _library.Limit.ClipEverySeconds) return;
        if (_library.ComeBackLaterPath is not { } clip) return;
        _lastClipAt = now;

        if (_starting) return;
        _starting = true;
        bool withMusic = await _speaker.SongStartAsync(_tvOverride);
        _starting = false;

        if (withMusic && DataContext is ClockViewModel { IsAnimationPlaying: false })
            StartAudio(new Song(clip, 0, 0, _library.Limit.ComeBackLaterGain));
        if (_speaker.HasHooks) _speaker.SongEnd();
    }

    private void StopAudio()
    {
        try
        {
            if (_audioProcess is { HasExited: false })
            {
                _audioProcess.Kill();
                _audioProcess.Dispose();
            }
            _audioProcess = null;
        }
        catch { }
        _spotify?.Stop();
    }

    /// <summary>Closed mid-song (Escape, or the service stopping): don't leave the room yellow.</summary>
    protected override void OnClosed(EventArgs e)
    {
        _remote?.Dispose();
        StopAudio();
        _spotify?.StopNow(TimeSpan.FromSeconds(3));
        _spotify?.Dispose();
        _hue?.RestoreNow(TimeSpan.FromSeconds(3));
        _hue?.Dispose();
        _tree?.EndNow(TimeSpan.FromSeconds(3));
        _tree?.Dispose();
        _speaker.Dispose();
        _tv.Dispose();
        base.OnClosed(e);
    }

    /// <summary>Ease-out cubic — fast start, smooth deceleration.</summary>
    private static double Ease(double t) =>
        1 - Math.Pow(1 - Math.Clamp(t, 0, 1), 3);

    // ════════════════════════════════════════════════════
    //  Remote control (RemoteServer calls these off the UI thread)
    // ════════════════════════════════════════════════════

    Task<ClockStatus> IRemoteControlled.StatusAsync() => OnUi(() =>
    {
        bool playing = DataContext is ClockViewModel { IsAnimationPlaying: true };
        bool napping = _limiter.IsLocked(DateTime.Now);
        string state = _starting ? "starting"
                     : _phase != Phase.None ? "moving"
                     : playing ? "song"
                     : _picker.IsOpen ? "picker"
                     : napping ? "nap"
                     : "clock";
        return new ClockStatus(state, _library.Scenes,
            playing || _starting ? _sceneName : null,
            playing ? Math.Round((DateTime.UtcNow - _sceneStartedAt).TotalSeconds, 1) : null,
            playing ? Math.Round(_songDuration, 1) : null,
            _tv.IsOn, _tvOverride, napping, Math.Ceiling(_limiter.Remaining(DateTime.Now).TotalSeconds));
    });

    /// <summary>Plays a scene's song as if its button had been tapped. The TV and the nap
    /// block it like they block a tap, unless overridden; overriding the nap ends it.</summary>
    Task<RemoteResult> IRemoteControlled.PlayAsync(string scene, bool overrideTv, bool overrideNap) => OnUi(() =>
    {
        var result = Play();
        _tapLog.Event("remote", "play", $"{scene}{(overrideTv ? " +tv" : "")}{(overrideNap ? " +nap" : "")}: {(result.Ok ? "ok" : result.Reason)}");
        return result;

        RemoteResult Play()
        {
            if (!_library.Scenes.Contains(scene))
                return new(false, "scene", "The clock has no such song");
            if (_starting || _phase != Phase.None || DataContext is not ClockViewModel { IsAnimationPlaying: false })
                return new(false, "busy", "A song is already on");
            if (TvBlocks && !overrideTv)
                return new(false, "tv", "The TV is on");
            if (_limiter.IsLocked(DateTime.Now))
            {
                if (!overrideNap) return new(false, "nap", "The bus is napping");
                ResetNap();
            }
            if (_picker.IsOpen) ClosePicker();
            StartSong(scene, overrideTv || _tvOverride);
            return new(true);
        }
    });

    /// <summary>Ends the song on screen, even in its first seconds.</summary>
    Task<RemoteResult> IRemoteControlled.StopAsync() => OnUi(() =>
    {
        if (_phase != Phase.None || DataContext is not ClockViewModel { IsAnimationPlaying: true })
            return new RemoteResult(false, "idle", "No song to stop");
        _tapLog.Event("remote", "stop", "ended song");
        BeginBusExit();
        return new RemoteResult(true);
    });

    /// <summary>Ends the nap and forgets recent plays, like a grown-up hold.</summary>
    Task<RemoteResult> IRemoteControlled.EndNapAsync() => OnUi(() =>
    {
        ResetNap();
        return new RemoteResult(true);
    });

    /// <summary>Turns "play over the TV" on or off for taps and songs alike.</summary>
    Task<RemoteResult> IRemoteControlled.SetTvOverrideAsync(bool on) => OnUi(() =>
    {
        SetTvOverride(on, "remote");
        return new RemoteResult(true);
    });

    private void SetTvOverride(bool on, string why)
    {
        if (_tvOverride == on) return;
        _tvOverride = on;
        _tapLog.Event("tv-override", on ? "on" : "off", why);
    }

    private static Task<T> OnUi<T>(Func<T> f) => Dispatcher.UIThread.InvokeAsync(f).GetTask();

    // ════════════════════════════════════════════════════
    //  Keyboard shortcuts
    // ════════════════════════════════════════════════════

    protected override void OnKeyDown(KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.Escape:
                Close();
                break;

            case Key.F11:
                if (WindowState == WindowState.FullScreen)
                {
                    WindowState = WindowState.Normal;
                    SystemDecorations = SystemDecorations.Full;
                    Cursor = Cursor.Default;
                }
                else
                {
                    WindowState = WindowState.FullScreen;
                    SystemDecorations = SystemDecorations.None;
                    Cursor = new Cursor(StandardCursorType.None);
                }
                break;

            // B = song picker / dismiss the song (like a tap, without the nap)
            case Key.B:
                if (_picker.IsOpen)
                    ClosePicker();
                else if (DataContext is ClockViewModel bvm && _phase == Phase.None)
                {
                    if (bvm.IsAnimationPlaying) BeginBusExit();
                    else OpenPicker();
                }
                break;

            // 1-5 = play the scene on that picker button straight away
            case Key.D1 or Key.D2 or Key.D3 or Key.D4 or Key.D5
              or Key.NumPad1 or Key.NumPad2 or Key.NumPad3 or Key.NumPad4 or Key.NumPad5:
            {
                int n = e.Key switch
                {
                    Key.D1 or Key.NumPad1 => 0,
                    Key.D2 or Key.NumPad2 => 1,
                    Key.D3 or Key.NumPad3 => 2,
                    Key.D4 or Key.NumPad4 => 3,
                    _                     => 4
                };
                var scenes = _library.Scenes;
                if (n < scenes.Count && _phase == Phase.None
                    && DataContext is ClockViewModel nvm && !nvm.IsAnimationPlaying)
                {
                    ClosePicker();
                    StartSong(scenes[n], _tvOverride);
                }
                break;
            }

            // X = preview the Christmas face, or leave it (it comes by itself in December)
            case Key.X:
                if (_phase == Phase.None && DataContext is ClockViewModel { IsAnimationPlaying: false } xvm)
                    xvm.ToggleChristmas();
                break;

            // R = end the nap early (same as a long press)
            case Key.R:
                ResetNap();
                break;

            // Up / Down arrows = song picker / dismiss (matches swipe gestures)
            case Key.Up:
                if (_phase == Phase.None && DataContext is ClockViewModel uvm
                    && !uvm.IsAnimationPlaying && !_picker.IsOpen)
                    OpenPicker();
                break;

            case Key.Down:
                if (_phase == Phase.None && DataContext is ClockViewModel dvm
                    && dvm.IsAnimationPlaying)
                    BeginBusExit();
                break;

            // Left / Right arrows = cycle clock mode
            case Key.Left:
                if (_phase == Phase.None && DataContext is ClockViewModel lvm
                    && !lvm.IsAnimationPlaying)
                    BeginModeSlide(-1);
                break;

            case Key.Right:
                if (_phase == Phase.None && DataContext is ClockViewModel rvm
                    && !rvm.IsAnimationPlaying)
                    BeginModeSlide(1);
                break;
        }

        base.OnKeyDown(e);
    }
}
