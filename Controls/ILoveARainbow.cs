using Avalonia;
using Avalonia.Media;
using PiClock.Lights;

namespace PiClock.Controls;

/// <summary>
/// The rainbow scene: the bus's sunny backdrop (no road), with a rainbow that paints itself
/// in band by band, ripples and shimmers for the song, and is wiped away again so the last
/// band disappears as the music stops. Smiling clouds sit on its feet and flowers sway in
/// the grass. It follows the song from the <see cref="Cues"/> table: each colour's band pops
/// wide and glows as its name is sung, hearts pop up through "I love a rainbow" with the
/// whole arc swelling on "rainbow", a ripple runs through it on the "oh"s, and in the middle
/// grey clouds and rain come, the colours flash and the sun comes back out.
/// </summary>
public class ILoveARainbow : SongScene
{
    private enum Kind { Colour, Love, Oh, Clouds, Rain, Flash, Sun }

    /// <summary>Band = the colour (Colour) or the word number in the phrase, 0-3 (Love).</summary>
    private readonly record struct Cue(double At, Kind Kind, int Band = 0);

    // ══════════════════════════════════════════════════════════════
    //  Timing, from notes taken while listening (seconds from the start of the song). The
    //  notes' timer started about TapDelay late, so it is added to every time. To nudge one
    //  moment, change its time; to shift them all, change TapDelay.
    // ══════════════════════════════════════════════════════════════

    private const double TapDelay = 0.3;

    private static Cue[] Colours(params double[] at) =>
        at.Select((t, i) => new Cue(t + TapDelay, Kind.Colour, i)).ToArray();

    private static Cue[] Love(params double[] at) =>
        at.Select((t, i) => new Cue(t + TapDelay, Kind.Love, i)).ToArray();

    private static Cue One(double at, Kind kind) => new(at + TapDelay, kind);

    private static readonly Cue[] Cues =
    [
        .. Colours(6.7, 8.2, 9.6, 11.1, 12.8, 14.2, 16.6),
        .. Colours(19.2, 20.6, 22.1, 23.6, 25.3, 26.8, 29.0),
        .. Love(30.5, 30.8, 31.1, 31.5), .. Love(33.5, 33.8, 34.2, 34.6), .. Love(36.6, 37.0, 37.4, 37.8),
        One(39.6, Kind.Oh),

        .. Colours(44.2, 45.8, 47.2, 48.8, 50.4, 51.9, 54.1),
        .. Love(55.6, 55.9, 56.2, 56.6), .. Love(58.5, 58.9, 59.4, 59.8), .. Love(61.7, 62.1, 62.9, 63.2),
        One(64.7, Kind.Oh),

        // The middle: clouds, rain, colour, colour, sunlight
        One(70.2, Kind.Clouds), One(71.9, Kind.Rain),
        One(75.3, Kind.Flash), One(76.8, Kind.Flash), One(78.6, Kind.Sun),

        .. Love(93.3, 93.6, 93.9, 94.3), .. Love(96.2, 96.5, 96.9, 97.3), .. Love(99.3, 99.7, 100.1, 100.5),
        One(102.3, Kind.Oh),
        .. Love(106.0, 106.3, 106.8, 107.2), .. Love(108.9, 109.2, 109.6, 109.9), .. Love(111.9, 112.3, 112.6, 113.0),
        One(114.9, Kind.Oh),
    ];

    private static readonly IBrush LoveFill   = new SolidColorBrush(Color.Parse("#FF4F8B"));
    private static readonly IBrush CloudyFill = new SolidColorBrush(Color.Parse("#7B8794"));
    private static readonly IBrush RainyFill  = new SolidColorBrush(Color.Parse("#2F80ED"));
    private static readonly IBrush SunnyFill  = new SolidColorBrush(Color.Parse("#FFC93C"));
    private static readonly IBrush DarkText   = new SolidColorBrush(Color.Parse("#333333"));
    private static readonly IBrush StormCloud = new SolidColorBrush(Color.FromArgb(235, 120, 128, 140));
    private static readonly IBrush StormSky   = new SolidColorBrush(Color.FromArgb(150, 80, 90, 105));
    private static readonly IBrush RainFill   = new SolidColorBrush(Color.FromArgb(210, 200, 225, 255));
    private static readonly IBrush GlowFill   = new SolidColorBrush(Color.FromArgb(150, 255, 255, 255));

    // Fixed raindrop positions: x as a share of the width, a phase, a speed factor
    private static readonly (double X, double Phase, double Speed)[] Drops =
        Enumerable.Range(0, 70).Select(i => new Random(31 + i))
            .Select(r => (r.NextDouble(), r.NextDouble(), 0.8 + r.NextDouble() * 0.5)).ToArray();

    private double Seconds => Tick * TickMs / 1000.0;

    /// <summary>The latest cue reached (-1 before the first) and seconds since it.</summary>
    private (int Index, double Age) Latest()
    {
        double t = Seconds;
        int k = -1;
        while (k + 1 < Cues.Length && Cues[k + 1].At <= t) k++;
        return (k, k < 0 ? t : t - Cues[k].At);
    }

    /// <summary>Seconds since the most recent cue of this kind (and, if given, band), or
    /// infinity if there hasn't been one.</summary>
    private double Since(Kind kind, int band = -1)
    {
        double t = Seconds;
        for (int k = Cues.Length - 1; k >= 0; k--)
            if (Cues[k].At <= t && Cues[k].Kind == kind && (band < 0 || Cues[k].Band == band))
                return t - Cues[k].At;
        return double.PositiveInfinity;
    }

    private static double At(Kind kind) => Cues.First(c => c.Kind == kind).At;

    private static readonly Color[] Bands =
    [
        Color.Parse("#FF3B30"),   // red (outside)
        Color.Parse("#FF9500"),   // orange
        Color.Parse("#FFD60A"),   // yellow
        Color.Parse("#34C759"),   // green
        Color.Parse("#0A84FF"),   // blue
        Color.Parse("#5856D6"),   // indigo
        Color.Parse("#AF52DE"),   // violet (inside)
    ];

    private static readonly string[] BandNames =
        ["Red!", "Orange!", "Yellow!", "Green!", "Blue!", "Indigo!", "Violet!"];

    private static readonly IBrush[] BandFill = Bands.Select(c => (IBrush)new SolidColorBrush(c)).ToArray();

    // Dark text where white would vanish into the band colour
    private static readonly IBrush[] LabelText = Bands.Select(c =>
        (IBrush)(c.R * 0.299 + c.G * 0.587 + c.B * 0.114 > 150 ? new SolidColorBrush(Color.Parse("#333333")) : Brushes.White)).ToArray();

    private static readonly IBrush FaceFill    = new SolidColorBrush(Color.Parse("#555555"));
    private static readonly IBrush CheekFill   = new SolidColorBrush(Color.FromArgb(110, 255, 120, 150));
    private static readonly IBrush StemFill    = new SolidColorBrush(Color.Parse("#2E7D32"));
    private static readonly IBrush CenterFill  = new SolidColorBrush(Color.Parse("#FFE44D"));
    private static readonly IBrush ShineFill   = new SolidColorBrush(Color.FromArgb(110, 255, 255, 255));
    private static readonly IBrush SparkleFill = new SolidColorBrush(Color.FromArgb(240, 255, 255, 255));

    public override IReadOnlyList<string>? LightColors { get; } =
        ["#FF3B30", "#FF9500", "#FFD60A", "#34C759", "#0A84FF", "#5856D6", "#AF52DE"];

    // ══════════════════════════════════════════════════════════════
    //  The Christmas tree, on the same cues: the multicolour lights swell with each colour
    //  and through "I love a rainbow", the "oh"s turn white, the clouds dim it, the rain is
    //  a faint white shimmer, "colour, colour" bursts through and the sun fills it up.
    // ══════════════════════════════════════════════════════════════

    public override IReadOnlyList<TreeCue>? TreeCues { get; } = MakeTreeCues();

    private static TreeCue[] MakeTreeCues()
    {
        var tree = new List<TreeCue> { new(0, White: 0, Peak: 45, Rest: 45, RiseMs: 1500, FallMs: 0) };
        for (int i = 0; i < Cues.Length; i++)
        {
            var (at, kind, band) = Cues[i];
            switch (kind)
            {
                case Kind.Colour:
                    tree.Add(new(at, White: 0, Peak: 100, Rest: 45, RiseMs: 150, FallMs: 900));
                    break;
                // The words come too fast for a pulse each: one swell that lands on "rainbow"
                case Kind.Love when band == 0:
                    int untilRainbow = (int)((Cues[i + 3].At - at) * 1000);
                    tree.Add(new(at, White: 0, Peak: 75, Rest: 75, RiseMs: untilRainbow, FallMs: 0));
                    break;
                case Kind.Love when band == 3:
                    tree.Add(new(at, White: 0, Peak: 100, Rest: 50, RiseMs: 150, FallMs: 1400));
                    break;
                case Kind.Oh:
                    tree.Add(new(at, White: 100, Peak: 90, Rest: 60, RiseMs: 700, FallMs: 2500, Twinkle: 15));
                    break;
                case Kind.Clouds:
                    tree.Add(new(at, White: 0, Peak: 40, Rest: 40, RiseMs: 1200, FallMs: 0));
                    break;
                case Kind.Rain:
                    tree.Add(new(at, White: 100, Peak: 50, Rest: 50, RiseMs: 800, FallMs: 0, Twinkle: 40));
                    break;
                case Kind.Flash:
                    tree.Add(new(at, White: 0, Peak: 100, Rest: 35, RiseMs: 120, FallMs: 900));
                    break;
                case Kind.Sun:
                    tree.Add(new(at, White: 0, Peak: 100, Rest: 85, RiseMs: 1500, FallMs: 3000, Twinkle: 10));
                    break;
            }
        }
        return tree.ToArray();
    }

    // ══════════════════════════════════════════════════════════════
    //  The Hue lights: the room turns each colour as it is sung, and every light takes a
    //  different one for "I love a rainbow" and "colour, colour". Dim grey and blue for the
    //  clouds and rain, gold for the sun.
    // ══════════════════════════════════════════════════════════════

    /// <summary>The bands' colours, stronger than on screen: the screen shades look pale
    /// coming out of a bulb.</summary>
    private static readonly string[] BulbColors =
        ["#FF0000", "#FF6A00", "#FFD000", "#00FF20", "#0030FF", "#4B00FF", "#C000FF"];

    public override IReadOnlyList<HueCue>? HueCues { get; } = MakeHueCues();

    private static HueCue[] MakeHueCues()
    {
        var hue = new List<HueCue> { new(0, null) };
        foreach (var (at, kind, band) in Cues)
        {
            HueCue? cue = kind switch
            {
                Kind.Colour              => new HueCue(at, BulbColors[band]),
                Kind.Love when band == 0 => new HueCue(at, null),
                Kind.Clouds              => new HueCue(at, "#9FB4D0", Brightness: 45, FadeMs: 1200),
                Kind.Rain                => new HueCue(at, "#2F60FF", Brightness: 35, FadeMs: 800),
                Kind.Flash               => new HueCue(at, null),
                Kind.Sun                 => new HueCue(at, "#FFC020", FadeMs: 1200),
                _ => null
            };
            if (cue is { } c) hue.Add(c);
        }
        return hue.ToArray();
    }

    // ── Paint-in before the first colour is sung; wipe-away over the last ~5 s, but not
    //    before the last "oh" has had a moment (unless the song is shorter than the notes) ──
    private int EnterTicks     => Math.Min(300, TotalTicks / 8);             // ~6 s paint-in
    private int LastCueTick    => (int)(Cues[^1].At * 1000 / TickMs);
    private int ExitStartTick  => Math.Max(EnterTicks + 50,
        Math.Max(TotalTicks - 250, Math.Min(LastCueTick + 125, TotalTicks - 100)));

    /// <summary>Fraction of the enter time each band takes; the rest staggers their starts.</summary>
    private const double BandShare = 0.55;

    // Fixed sparkle positions around the arc: angle along it (0 = left foot, π = right foot)
    // and distance out from the centre as a multiple of the outer radius.
    private static readonly (double Angle, double Dist, double Phase)[] Sparkles = MakeSparkles();

    private static (double, double, double)[] MakeSparkles()
    {
        var rng = new Random(7);
        return Enumerable.Range(0, 16)
            .Select(i => (0.15 + i * (Math.PI - 0.3) / 15,
                          i % 2 == 0 ? 1.08 + rng.NextDouble() * 0.1 : 0.42 + rng.NextDouble() * 0.08,
                          rng.NextDouble() * Math.PI * 2))
            .ToArray();
    }

    public override void Render(DrawingContext context)
    {
        if (!IsPlaying) return;

        var sz = Bounds.Size;
        if (sz.Width <= 0 || sz.Height <= 0) return;

        double w = sz.Width, h = sz.Height;
        double s = Math.Min(w / 1280.0, h / 800.0);    // uniform scale

        double grassTop = h * 0.78;
        double cx = w / 2;
        double cy = grassTop + 12 * s;                    // feet just into the grass
        double outer = Math.Min(w * 0.40, cy - h * 0.15);
        double band = outer * 0.075;

        var (cue, age) = Latest();
        var kind = cue < 0 ? (Kind?)null : Cues[cue].Kind;

        // 1) Sky, sun, drifting clouds, grass; in the middle of the song, a storm
        DrawBackdrop(context, w, h, grassTop, s);
        double storm = Storm(), rain = Rain();
        if (storm > 0.01)
        {
            using (context.PushOpacity(storm))
                context.DrawRectangle(StormSky, null, new Rect(0, 0, w, grassTop));
            DrawStormClouds(context, w, h, s, storm);
        }

        // On "sunlight" the sun swells and glows for a while
        double sunAge = Since(Kind.Sun);
        if (sunAge < 6)
        {
            double k = Math.Sin(Math.Min(1, sunAge / 0.6) * Math.PI / 2) * Math.Clamp((6 - sunAge) / 2, 0, 1);
            DrawSun(context, w * 0.85, h * 0.13, 55 * s * (1 + 0.35 * k + 0.04 * k * Math.Sin(Tick * 0.15)), s);
        }

        // 2) The rainbow, outside band first
        int featured = kind == Kind.Colour ? Cues[cue].Band : -1;
        double feature = featured < 0 ? 0 : 1 - 0.45 * EaseOut((age - 0.5) / 0.6);   // 1 → 0.55
        double pop = PopAll();
        double ohAge = Since(Kind.Oh);
        double ripple = ohAge < 5 ? Math.Clamp(1 - ohAge / 5, 0, 1) : 0;

        for (int i = 0; i < Bands.Length; i++)
        {
            var (a0, a1) = BandSpan(i);
            if (a1 - a0 < 0.002) continue;

            // Each band breathes in and out a little, a ripple running from red to violet;
            // a bigger, faster ripple after an "oh"
            double r = outer - band * (i + 0.5) + Math.Sin(Tick * 0.05 - i * 0.6) * 3 * s
                     + Math.Sin(Tick * 0.3 - i * 0.9) * 9 * s * ripple;

            // The band being sung pops wide with a glow behind it; the others dim
            double grow = pop + BandFlash(i);
            double dim = 1;
            if (featured >= 0)
            {
                if (i == featured)
                {
                    double burst = age < 0.15 ? age / 0.15 : 1;
                    grow += (0.5 + 0.5 * (1 - Math.Min(1, age / 0.6))) * burst * 1.1 * feature
                          + 0.06 * Math.Sin(Tick * 0.25);
                    DrawArc(context, new Pen(GlowFill, band * (1.12 + grow) * 1.6) { LineCap = PenLineCap.Round },
                            cx, cy, r, a0, a1);
                }
                else
                    dim = 1 - 0.4 * Math.Min(1, age / 0.15) * feature;
            }

            using (context.PushOpacity(dim))
                DrawArc(context, new Pen(BandFill[i], band * (1.12 + grow)), cx, cy, r, a0, a1);

            // A white shimmer glides along each band, a step behind the band outside it
            double shine = Wrap(Tick * 0.022 - i * 0.18, Math.PI + 0.8, -0.8);
            double s0 = Math.Max(a0, shine - 0.12), s1 = Math.Min(a1, shine + 0.12);
            if (s1 > s0)
                DrawArc(context, new Pen(ShineFill, band * 0.45) { LineCap = PenLineCap.Round },
                        cx, cy, r, s0, s1);
        }

        // Sparkles burst from the top of the band as its colour is sung
        if (featured >= 0 && age < 0.8)
        {
            double r = outer - band * (featured + 0.5);
            for (int k = 0; k < 6; k++)
            {
                double a = Math.PI / 2 + (k - 2.5) * 0.12;
                double d = r + (k % 2 == 0 ? 1 : -1) * band * (1 + age * 4);
                DrawSparkle(context, cx - d * Math.Cos(a), cy - d * Math.Sin(a), (12 - age * 12) * s);
            }
        }

        // Rain falls in front of the rainbow
        if (rain > 0.01) DrawRain(context, w, grassTop, s, rain);

        // Hearts pop up on each word of "I love a rainbow"
        DrawHearts(context, cx, cy, outer, s);

        // 3) Twinkling sparkles around the finished part of the arc
        var (redFrom, redTo) = BandSpan(0);
        foreach (var (angle, dist, phase) in Sparkles)
        {
            if (angle < redFrom || angle > redTo) continue;
            double twinkle = Math.Sin(Tick * 0.12 + phase);
            if (twinkle < 0) continue;
            double r = outer * dist;
            DrawSparkle(context, cx - r * Math.Cos(angle), cy - r * Math.Sin(angle), (5 + 9 * twinkle) * s);
        }

        // 4) Smiling clouds on the rainbow's feet
        double feetR = outer - band * 3.5;
        double cloudScale = s * 2.4 * CloudGrow();
        if (cloudScale > 0.05)
        {
            double bob = Math.Sin(Tick * 0.06) * 5 * s;
            DrawFootCloud(context, cx - feetR, cy - 30 * s + bob, cloudScale, false);
            DrawFootCloud(context, cx + feetR, cy - 30 * s - bob, cloudScale, true);
        }

        // 5) Flowers swaying in the grass
        for (int i = 0; i < 9; i++)
        {
            double fx = w * (0.05 + i * 0.1125);
            double fy = grassTop + (h - grassTop) * (i % 2 == 0 ? 0.45 : 0.7);
            DrawFlower(context, fx, fy, s, i);
        }

        // 6) What's being sung, at the top, popping on each new word
        if (kind is { } k2 && Tick < ExitStartTick)
        {
            double labelPop = 1 + 0.35 * Math.Max(0, 1 - age / 0.3);
            switch (k2)
            {
                case Kind.Colour:
                    DrawLabel(context, w, h * 0.04, s, BandNames[featured], BandFill[featured], LabelText[featured], labelPop);
                    break;
                case Kind.Love:
                    DrawLabel(context, w, h * 0.04, s, "I love a rainbow!", LoveFill, Brushes.White, labelPop);
                    break;
                case Kind.Oh:
                    DrawLabel(context, w, h * 0.04, s, "♥", LoveFill, Brushes.White, labelPop);
                    break;
                case Kind.Clouds:
                    DrawLabel(context, w, h * 0.04, s, "Clouds!", CloudyFill, Brushes.White, labelPop);
                    break;
                case Kind.Rain:
                    DrawLabel(context, w, h * 0.04, s, "Rain!", RainyFill, Brushes.White, labelPop);
                    break;
                case Kind.Flash:
                {
                    int b = (int)(Seconds * 3) % Bands.Length;
                    DrawLabel(context, w, h * 0.04, s, "Colors!", BandFill[b], LabelText[b], labelPop);
                    break;
                }
                case Kind.Sun:
                    DrawLabel(context, w, h * 0.04, s, "Sunshine!", SunnyFill, DarkText, labelPop);
                    break;
            }
        }
    }

    /// <summary>How grey it is: clouds roll in on "clouds", clear on "sunlight".</summary>
    private double Storm()
    {
        double t = Seconds, on = At(Kind.Clouds), off = At(Kind.Sun);
        if (t < on) return 0;
        return t < off ? EaseOut((t - on) / 1.2) : 1 - EaseOut((t - off) / 1.5);
    }

    /// <summary>How hard it rains: from "rain" until "sunlight".</summary>
    private double Rain()
    {
        double t = Seconds, on = At(Kind.Rain), off = At(Kind.Sun);
        if (t < on) return 0;
        return t < off ? Math.Clamp((t - on) / 0.6, 0, 1) : Math.Clamp(1 - (t - off) / 0.8, 0, 1);
    }

    /// <summary>The whole arc swells on "rainbow" (the last word of the phrase) and settles.</summary>
    private double PopAll()
    {
        double a = Since(Kind.Love, 3);
        return a < 1 ? 0.45 * (1 - a) * (1 - a) * Math.Min(1, a / 0.08) : 0;
    }

    /// <summary>Extra width for band i: a flash running red to violet on each "color", and
    /// the bands taking turns to pulse in the sunshine until the next chorus.</summary>
    private double BandFlash(int i)
    {
        double f = Since(Kind.Flash);
        double flash = 0;
        if (f < 1.4)
        {
            double u = f * 7 - i;                         // reaches band i at i/7 s
            if (u is > 0 and < 1) flash = Math.Sin(u * Math.PI) * 0.9;
        }

        var (latest, sun) = Latest();
        if (latest >= 0 && Cues[latest].Kind == Kind.Sun && sun > 1)
        {
            double u = (sun - 1) * 2.5 % Bands.Length - i;    // one band every 0.4 s, round and round
            if (u is > 0 and < 1) flash = Math.Max(flash, Math.Sin(u * Math.PI) * 0.5);
        }
        return flash;
    }

    private void DrawStormClouds(DrawingContext ctx, double w, double h, double s, double amount)
    {
        double slide = (1 - amount) * w * 0.6;
        DrawGreyCloud(ctx, w * 0.18 - slide, h * 0.10, s * 2.6);
        DrawGreyCloud(ctx, w * 0.50 - slide * 0.5, h * 0.06, s * 2.2);
        DrawGreyCloud(ctx, w * 0.82 + slide, h * 0.12, s * 2.8);
    }

    private static void DrawGreyCloud(DrawingContext ctx, double x, double y, double s)
    {
        double r = 30 * s;
        ctx.DrawEllipse(StormCloud, null, new Point(x, y), r, r * 0.7);
        ctx.DrawEllipse(StormCloud, null, new Point(x - r * 0.75, y + r * 0.25), r * 0.7, r * 0.55);
        ctx.DrawEllipse(StormCloud, null, new Point(x + r * 0.75, y + r * 0.15), r * 0.8, r * 0.55);
    }

    private void DrawRain(DrawingContext ctx, double w, double ground, double s, double amount)
    {
        var pen = new Pen(RainFill, 3 * s) { LineCap = PenLineCap.Round };
        int count = (int)(Drops.Length * amount);
        for (int i = 0; i < count; i++)
        {
            var (fx, phase, speed) = Drops[i];
            double y = Wrap(phase * ground + Tick * 9 * s * speed, ground, 0);
            double x = fx * w - y * 0.12;
            ctx.DrawLine(pen, new Point(x, y), new Point(x - 4 * s, y + 22 * s));
        }
    }

    /// <summary>A heart for each word of "I love a rainbow" sung in the last moment, popping up
    /// left to right inside the arc and floating up as it fades; the last one is biggest.</summary>
    private void DrawHearts(DrawingContext ctx, double cx, double cy, double outer, double s)
    {
        double t = Seconds;
        foreach (var c in Cues)
        {
            if (c.Kind != Kind.Love || c.At > t || t - c.At > 1.3) continue;
            double a = t - c.At;
            double pop = a < 0.15 ? a / 0.15 * 1.2 : 1.2 - 0.2 * Math.Min(1, (a - 0.15) / 0.2);
            double fade = Math.Clamp((1.3 - a) / 0.5, 0, 1);
            double size = (c.Band == 3 ? 40 : 26) * s * pop;
            double x = cx + (c.Band - 1.5) * outer * 0.32;
            double y = cy - outer * 0.42 - a * 60 * s;
            using (ctx.PushOpacity(fade))
                DrawHeart(ctx, x, y, size);
        }
    }

    private static void DrawHeart(DrawingContext ctx, double x, double y, double size)
    {
        var geo = new StreamGeometry();
        using (var g = geo.Open())
        {
            g.BeginFigure(new Point(x, y + size * 0.9), true);
            g.CubicBezierTo(new Point(x - size * 1.2, y + size * 0.1), new Point(x - size * 0.7, y - size * 0.9), new Point(x, y - size * 0.3));
            g.CubicBezierTo(new Point(x + size * 0.7, y - size * 0.9), new Point(x + size * 1.2, y + size * 0.1), new Point(x, y + size * 0.9));
            g.EndFigure(true);
        }
        ctx.DrawGeometry(LoveFill, new Pen(Brushes.White, size * 0.08), geo);
    }

    /// <summary>The part of band i that is drawn now, as angles along the arc (0 = left foot,
    /// π = right foot). Bands paint in left to right, red first, and are wiped away the same
    /// way, violet first, so the red band's tail leaves the right foot as the song ends.</summary>
    private (double From, double To) BandSpan(int i)
    {
        double stagger = (1 - BandShare) / (Bands.Length - 1);

        double inT = (double)Tick / Math.Max(1, EnterTicks);
        double grow = EaseOut((inT - i * stagger) / BandShare);

        double outT = (double)(Tick - ExitStartTick) / Math.Max(1, TotalTicks - ExitStartTick);
        int order = Bands.Length - 1 - i;
        double wipe = Tick <= ExitStartTick ? 0 : Math.Clamp(EaseIn((outT - order * stagger) / BandShare), 0, 1);

        return (wipe * Math.PI, grow * Math.PI);
    }

    /// <summary>0 → 1 over the first second, back to 0 over the last second of the wipe.</summary>
    private double CloudGrow()
    {
        double grow = EaseOut(Tick / 50.0);
        double shrink = Math.Clamp((TotalTicks - Tick) / 50.0, 0, 1);
        return Math.Min(grow, shrink);
    }

    /// <summary>Arc of radius r round (cx, cy) over the top, from angle a0 to a1 (0 = left).</summary>
    private static void DrawArc(DrawingContext ctx, Pen pen, double cx, double cy, double r, double a0, double a1)
    {
        Point At(double a) => new(cx - r * Math.Cos(a), cy - r * Math.Sin(a));

        var geo = new StreamGeometry();
        using (var g = geo.Open())
        {
            g.BeginFigure(At(a0), false);
            g.ArcTo(At(a1), new Size(r, r), 0, false, SweepDirection.Clockwise);
            g.EndFigure(false);
        }
        ctx.DrawGeometry(null, pen, geo);
    }

    private static void DrawSparkle(DrawingContext ctx, double x, double y, double r)
    {
        // Four-pointed star: two thin diamonds crossed
        var geo = new StreamGeometry();
        using (var g = geo.Open())
        {
            double t = r * 0.22;
            g.BeginFigure(new Point(x, y - r), true);
            g.LineTo(new Point(x + t, y - t));
            g.LineTo(new Point(x + r, y));
            g.LineTo(new Point(x + t, y + t));
            g.LineTo(new Point(x, y + r));
            g.LineTo(new Point(x - t, y + t));
            g.LineTo(new Point(x - r, y));
            g.LineTo(new Point(x - t, y - t));
            g.EndFigure(true);
        }
        ctx.DrawGeometry(SparkleFill, null, geo);
    }

    private void DrawFootCloud(DrawingContext ctx, double x, double y, double s, bool right)
    {
        DrawCloud(ctx, x, y, s);

        // Face: eyes that blink now and then, rosy cheeks, a smile
        double er = 2.6 * s;
        bool blink = (Tick + (right ? 90 : 0)) % 220 < 8;
        double ex = 7 * s, ey = y - 2 * s;
        if (blink)
        {
            var lid = new Pen(FaceFill, 1.2 * s);
            ctx.DrawLine(lid, new Point(x - ex - er, ey), new Point(x - ex + er, ey));
            ctx.DrawLine(lid, new Point(x + ex - er, ey), new Point(x + ex + er, ey));
        }
        else
        {
            ctx.DrawEllipse(FaceFill, null, new Point(x - ex, ey), er, er);
            ctx.DrawEllipse(FaceFill, null, new Point(x + ex, ey), er, er);
        }
        ctx.DrawEllipse(CheekFill, null, new Point(x - ex * 1.9, y + 4 * s), 4 * s, 2.6 * s);
        ctx.DrawEllipse(CheekFill, null, new Point(x + ex * 1.9, y + 4 * s), 4 * s, 2.6 * s);

        var smile = new StreamGeometry();
        using (var g = smile.Open())
        {
            g.BeginFigure(new Point(x - 6 * s, y + 4 * s), false);
            g.ArcTo(new Point(x + 6 * s, y + 4 * s), new Size(7 * s, 6 * s), 0, false, SweepDirection.CounterClockwise);
            g.EndFigure(false);
        }
        ctx.DrawGeometry(null, new Pen(FaceFill, 1.4 * s) { LineCap = PenLineCap.Round }, smile);
    }

    private void DrawFlower(DrawingContext ctx, double x, double y, double s, int i)
    {
        double sway = Math.Sin(Tick * 0.05 + i * 0.9) * 0.18;     // radians
        double stem = 34 * s;
        double hx = x + Math.Sin(sway) * stem, hy = y - Math.Cos(sway) * stem;

        ctx.DrawLine(new Pen(StemFill, 3 * s), new Point(x, y), new Point(hx, hy));

        double pr = 6.5 * s;
        var petal = BandFill[i % BandFill.Length];
        for (int k = 0; k < 5; k++)
        {
            double a = k * 72 * Math.PI / 180 + sway;
            ctx.DrawEllipse(petal, null, new Point(hx + Math.Cos(a) * pr, hy + Math.Sin(a) * pr), pr * 0.8, pr * 0.8);
        }
        ctx.DrawEllipse(CenterFill, null, new Point(hx, hy), pr * 0.6, pr * 0.6);
    }

    /// <summary>The word at the top in a pill of the given colour, scaled by pop about its centre.</summary>
    private void DrawLabel(DrawingContext ctx, double w, double y, double s, string word,
                           IBrush fill, IBrush textFill, double pop)
    {
        string text = $"♪  {word}  ♪";
        double bounce = Math.Sin(Tick * 0.06) * 4 * s;
        double fontSize = Math.Max(28, 40 * s);
        var typeface = new Typeface("Inter", FontStyle.Normal, FontWeight.ExtraBold);

        var fmt = new FormattedText(text,
            System.Globalization.CultureInfo.CurrentCulture,
            FlowDirection.LeftToRight, typeface, fontSize, textFill);

        double tx = (w - fmt.Width) / 2;
        double ty = y + bounce;

        double pad = 14 * s;
        var box = new Rect(tx - pad, ty - pad * 0.4, fmt.Width + pad * 2, fmt.Height + pad * 0.8);
        var c = box.Center;
        using (ctx.PushTransform(Matrix.CreateTranslation(-c.X, -c.Y) * Matrix.CreateScale(pop, pop) * Matrix.CreateTranslation(c.X, c.Y)))
        {
            ctx.DrawRectangle(fill, new Pen(Brushes.White, 3 * s), new RoundedRect(box, pad));
            ctx.DrawText(fmt, new Point(tx, ty));
        }
    }
}
