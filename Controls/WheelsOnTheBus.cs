using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using PiClock.Lights;

namespace PiClock.Controls;

/// <summary>
/// A colorful "Wheels on the Bus" animation — triggered by a tap.
/// A bright school bus drives in and parks, then acts out each verse as it is sung (the
/// <see cref="Cues"/> table): wheels spinning, people bouncing, the driver waving everyone
/// back, the baby crying, the mommy shushing, the horn beeping. On "all through the town"
/// it drives off, timed so only the back bumper is still on screen when the song ends.
/// Tap to dismiss early.
/// </summary>
public class WheelsOnTheBus : SongScene
{
    private enum Verse { Wheels, People, Driver, Babies, Mommies, Horn, Tag }

    private static readonly string[] Lyrics =
    [
        "The wheels on the bus go round and round!",
        "The people on the bus go up and down!",
        "The driver on the bus says move on back!",
        "The babies on the bus go wah, wah, wah!",
        "The mommies on the bus go shh, shh, shh!",
        "The horn on the bus goes beep, beep, beep!",
        "All through the town!"
    ];

    // ══════════════════════════════════════════════════════════════
    //  Timing, from notes taken while listening to wheels-on-the-bus.mp3. The times are
    //  from the start of the file; songs.json starts playing it at SongStart, so the scene
    //  subtracts that. If "start" changes in songs.json, change SongStart to match.
    // ══════════════════════════════════════════════════════════════

    private const double SongStart = 6.5;

    private static readonly double[] Cues =
    [
        11.6,   // the wheels on the bus
        22.6,   // the people
        32.9,   // the driver
        43.7,   // the babies
        54.3,   // the mommies
        65.3,   // the horn
        75.9,   // all through the town (x3): drive off
    ];

    // ══════════════════════════════════════════════════════════════
    //  The Christmas tree, verse by verse, at the same pace as the drawing: it goes round
    //  from colour to white with the wheels, up and down with the people, glows on each
    //  "move on back", cries with the babies, hushes for the mommies, beeps with the horn
    //  and lights right up to drive off through the town.
    // ══════════════════════════════════════════════════════════════

    public override IReadOnlyList<TreeCue>? TreeCues { get; } = MakeTreeCues();

    private static TreeCue[] MakeTreeCues()
    {
        static double At(Verse v) => Cues[(int)v] - SongStart;
        static IEnumerable<TreeCue> During(Verse v, double seconds, Func<double, int, TreeCue> cue) =>
            Every(seconds, At(v), At(v + 1), cue);

        return
        [
            new(0, White: 0, Peak: 60, Rest: 60, RiseMs: 2000, FallMs: 0),
            .. During(Verse.Wheels, 2, (t, n) =>
                new(t, White: n % 2 == 0 ? 100 : 0, Peak: 80, Rest: 80, RiseMs: 1900, FallMs: 0)),
            .. During(Verse.People, 1.05, (t, _) =>
                new(t, White: 0, Peak: 100, Rest: 45, RiseMs: 450, FallMs: 500)),
            .. During(Verse.Driver, 2.6, (t, _) =>
                new(t, White: 50, Peak: 100, Rest: 55, RiseMs: 250, FallMs: 1500)),
            .. During(Verse.Babies, 0.7, (t, _) =>
                new(t, White: 0, Peak: 90, Rest: 50, RiseMs: 120, FallMs: 450)),
            new(At(Verse.Mommies), White: 100, Peak: 40, Rest: 40, RiseMs: 1500, FallMs: 0, Twinkle: 15),
            .. During(Verse.Horn, 0.8, (t, n) =>
                new(t, White: n % 2 * 100, Peak: 100, Rest: 45, RiseMs: 100, FallMs: 450)),
            new(At(Verse.Tag), White: 0, Peak: 100, Rest: 85, RiseMs: 600, FallMs: 3000, Twinkle: 15),
        ];
    }

    private double Seconds => Tick * TickMs / 1000.0;

    /// <summary>The verse being sung (the wheels through the intro, before any singing).</summary>
    private Verse Current
    {
        get
        {
            double t = Seconds + SongStart;
            int v = 0;
            while (v + 1 < Cues.Length && Cues[v + 1] <= t) v++;
            return (Verse)v;
        }
    }

    /// <summary>Seconds since the current verse began.</summary>
    private double VerseSeconds => Math.Max(0, Seconds + SongStart - Cues[(int)Current]);

    private int EnterTicks    => Math.Min(100, TotalTicks / 10);            // ~2s or 10%
    private int TagTick       => (int)((Cues[(int)Verse.Tag] - SongStart) * 1000 / TickMs);

    /// <summary>Drives off on "all through the town", or 6 s before the end of a shorter song.</summary>
    private int ExitStartTick => Math.Max(EnterTicks + 50, Math.Min(TagTick, TotalTicks - 300));

    /// <summary>How much of the bus is still on screen when the song ends (back bumper only).</summary>
    private const double VisibleAtEnd = 0.10;

    // ── Static brushes (allocated once) ──
    private static readonly IBrush RoadFill     = new SolidColorBrush(Color.Parse("#555555"));
    private static readonly IBrush DashFill     = new SolidColorBrush(Color.Parse("#EEEE44"));
    private static readonly IBrush BusYellow    = new SolidColorBrush(Color.Parse("#FFD700"));
    private static readonly IBrush BusTrimFill  = new SolidColorBrush(Color.Parse("#DAA520"));
    private static readonly IBrush WindowFill   = new SolidColorBrush(Color.Parse("#87CEEB"));
    private static readonly IBrush TireFill     = new SolidColorBrush(Color.Parse("#333333"));
    private static readonly IBrush HubFill      = new SolidColorBrush(Color.Parse("#999999"));
    private static readonly IBrush DoorFill     = new SolidColorBrush(Color.Parse("#CC4444"));
    private static readonly IBrush SkinFill     = new SolidColorBrush(Color.Parse("#FFDBAC"));
    private static readonly IBrush StopRedFill  = new SolidColorBrush(Color.Parse("#CC0000"));
    private static readonly IBrush TailLightFill = new SolidColorBrush(Color.Parse("#FF4444"));
    private static readonly IBrush PillFill     = new SolidColorBrush(Color.FromArgb(100, 0, 0, 0));
    private static readonly IBrush ShadowFill   = new SolidColorBrush(Color.FromArgb(100, 0, 0, 0));
    private static readonly IBrush CapFill      = new SolidColorBrush(Color.Parse("#1E4FA8"));
    private static readonly IBrush HairFill     = new SolidColorBrush(Color.Parse("#7A4A2A"));
    private static readonly IBrush BonnetFill   = new SolidColorBrush(Color.Parse("#F8B4D0"));
    private static readonly IBrush MouthFill    = new SolidColorBrush(Color.Parse("#B23A48"));
    private static readonly IBrush TearFill     = new SolidColorBrush(Color.Parse("#4AA3F0"));
    private static readonly IBrush BubbleFill   = Brushes.White;
    private static readonly IBrush BubbleText   = new SolidColorBrush(Color.Parse("#2D2438"));
    private static readonly IBrush BeepText     = new SolidColorBrush(Color.Parse("#E53935"));

    private static readonly IBrush[] ShirtColors =
    [
        new SolidColorBrush(Color.Parse("#FF6B6B")),
        new SolidColorBrush(Color.Parse("#4ECDC4")),
        new SolidColorBrush(Color.Parse("#FFE66D")),
        new SolidColorBrush(Color.Parse("#A8E6CF")),
    ];

    // ══════════════════════════════════════════════════════════════
    //  Main render
    // ══════════════════════════════════════════════════════════════

    public override void Render(DrawingContext context)
    {
        if (!IsPlaying) return;

        var sz = Bounds.Size;
        if (sz.Width <= 0 || sz.Height <= 0) return;

        double w = sz.Width, h = sz.Height;
        double s = Math.Min(w / 1280.0, h / 800.0);    // uniform scale

        // Bus dimensions and travel
        double bw = 480 * s;
        double margin = 100 * s;
        double centerX = (w - bw) / 2;

        // 3-phase travel: enter → park in center → drive off
        double busX;
        if (Tick <= EnterTicks)
        {
            // Drive from off-screen left to center (ease-out: decelerate to stop)
            double t = EaseOut((double)Tick / EnterTicks);
            busX = (-bw - margin) + t * (centerX + bw + margin);
        }
        else if (Tick <= ExitStartTick)
        {
            // Parked in center — the show!
            busX = centerX;
        }
        else
        {
            // Drive off to the right (ease-in: accelerate away). Timed so that when the song
            // ends only the back bumper is still visible; past the end it keeps going.
            double t = EaseIn((double)(Tick - ExitStartTick) / (TotalTicks - ExitStartTick));
            double endX = w - bw * VisibleAtEnd;
            busX = centerX + t * (endX - centerX);
        }

        // Scene regions
        double roadTop  = h * 0.62;
        double roadH    = h * 0.14;
        double grassTop = roadTop + roadH;
        double busH     = 210 * s;
        double busY     = roadTop + roadH * 0.35 - busH;

        // The bus jiggles with each beep of the horn
        var verse = Current;
        if (verse == Verse.Horn)
            busY -= Math.Abs(Math.Sin(VerseSeconds * Math.PI / 0.8)) * 5 * s;

        // 1) Sky, sun with rotating rays, drifting clouds, grass
        DrawBackdrop(context, w, h, grassTop, s);

        // 2) Road with dashed center line
        context.DrawRectangle(RoadFill, null, new Rect(0, roadTop, w, roadH));
        var dashPen = new Pen(DashFill, 4 * s)
        {
            DashStyle = new DashStyle([18, 12], Tick * 0.8 % 30)
        };
        context.DrawLine(dashPen,
            new Point(0, roadTop + roadH / 2),
            new Point(w, roadTop + roadH / 2));

        // 3) Exhaust puffs (drawn before bus so bus body occludes near ones)
        DrawExhaust(context, busX - 10 * s, busY + busH - 40 * s, s);

        // 4) The bus!
        DrawBus(context, busX, busY, bw, busH, s, verse);

        // 5) Speech bubbles for the verse being sung
        DrawVerseBubbles(context, busX, busY, bw, s, verse);

        // 6) Song lyrics at the top
        DrawLyrics(context, w, h * 0.04, s, verse);
    }

    // ══════════════════════════════════════════════════════════════
    //  Scene elements
    // ══════════════════════════════════════════════════════════════

    // Window layout, shared by the bus and the bubbles above it
    private static double WinX(double x, int i, double s) => x + 50 * s + i * (52 + 14) * s + 26 * s;

    private void DrawBus(DrawingContext ctx, double x, double y, double bw, double bh, double s, Verse verse)
    {
        var trim = new Pen(BusTrimFill, 3 * s);

        // ── Body (yellow, rounded corners) ──
        double cr = 14 * s;
        ctx.DrawRectangle(BusYellow, trim,
            new RoundedRect(new Rect(x, y, bw, bh), cr));

        // ── Bumper strip at bottom ──
        double stripH = 22 * s;
        ctx.DrawRectangle(BusTrimFill, null,
            new RoundedRect(new Rect(x - 8 * s, y + bh - stripH, bw + 16 * s, stripH), 6 * s));

        // ── Front windshield (right side = front of bus) with the driver ──
        double wsW = 60 * s, wsH = 80 * s;
        double wsX = x + bw - 72 * s, wsY = y + 22 * s;
        ctx.DrawRectangle(WindowFill, trim,
            new RoundedRect(new Rect(wsX, wsY, wsW, wsH), 8 * s));
        DrawDriver(ctx, wsX + wsW * 0.5, wsY, wsH, s, verse == Verse.Driver);

        // ── Windshield wiper ──
        double wDeg   = Math.Sin(Tick * 0.06) * 35;
        double wRad   = (-90 + wDeg) * Math.PI / 180;
        double wpx = wsX + wsW * 0.5, wpy = wsY + wsH - 5 * s;
        double wLen = 50 * s;
        ctx.DrawLine(new Pen(TireFill, 3 * s) { LineCap = PenLineCap.Round },
            new Point(wpx, wpy),
            new Point(wpx + Math.Cos(wRad) * wLen, wpy + Math.Sin(wRad) * wLen));

        // ── Side windows: the baby, the mommy, and two more people ──
        double winW = 52 * s, winH = 62 * s, gap = 14 * s;
        double winX0 = x + 50 * s, winY = y + 22 * s;
        for (int i = 0; i < 4; i++)
        {
            double wx = winX0 + i * (winW + gap);
            ctx.DrawRectangle(WindowFill, trim,
                new RoundedRect(new Rect(wx, winY, winW, winH), 5 * s));
            using (ctx.PushClip(new Rect(wx, winY, winW, winH)))
            {
                switch (i)
                {
                    case 0:  DrawBaby(ctx, wx + winW / 2, winY, winH, s, verse); break;
                    case 1:  DrawMommy(ctx, wx + winW / 2, winY, winH, s, verse); break;
                    default: DrawPassenger(ctx, wx + winW / 2, winY, winH, s, i, verse); break;
                }
            }
        }

        // ── Door (near front, after last window): slides open while the driver calls
        //    everyone on, otherwise just now and then ──
        double dw = 38 * s, dh = bh - stripH - 18 * s;
        double dx = winX0 + 4 * (winW + gap) + 10 * s;
        double dy = y + 18 * s;
        double doorOpen = verse == Verse.Driver
            ? Math.Clamp(Math.Min(VerseSeconds, Cues[(int)Verse.Babies] - Cues[(int)Verse.Driver] - VerseSeconds) / 0.6, 0, 1)
            : Math.Max(0, Math.Sin(Tick * 0.03)) * 0.4;
        double offset   = doorOpen * dw * 0.45;

        // Door frame always visible
        ctx.DrawRectangle(null, trim,
            new RoundedRect(new Rect(dx, dy, dw, dh), 4 * s));
        // Sliding door panel
        ctx.DrawRectangle(DoorFill, trim,
            new RoundedRect(new Rect(dx + offset, dy, Math.Max(1, dw - offset), dh), 4 * s));

        // ── Headlights (flashing with the horn) ──
        double lR = 11 * s;
        bool flash = verse == Verse.Horn && VerseSeconds % 0.8 < 0.4;
        ctx.DrawEllipse(flash ? Brushes.White : SunFill, trim,
            new Point(x + bw + 4 * s, y + bh - 48 * s), lR * (flash ? 1.3 : 1), lR * (flash ? 1.3 : 1));
        ctx.DrawEllipse(TailLightFill, trim,
            new Point(x - 4 * s, y + bh - 48 * s), lR * 0.8, lR * 0.8);

        // ── Stop sign (folds out periodically) ──
        if (Math.Sin(Tick * 0.025) > 0.3)
        {
            double sw = 32 * s, sh = 26 * s;
            double sx = x - sw - 6 * s, sy = y + 45 * s;
            ctx.DrawRectangle(StopRedFill, new Pen(Brushes.White, 2 * s),
                new RoundedRect(new Rect(sx, sy, sw, sh), 3 * s));
            var stopTxt = new FormattedText("STOP",
                System.Globalization.CultureInfo.CurrentCulture,
                FlowDirection.LeftToRight,
                new Typeface("Inter", FontStyle.Normal, FontWeight.Bold),
                11 * s, Brushes.White);
            ctx.DrawText(stopTxt, new Point(
                sx + (sw - stopTxt.Width) / 2,
                sy + (sh - stopTxt.Height) / 2));
        }

        // ── Wheels — round and round! ──
        double wheelR = 34 * s;
        double wy = y + bh - 3 * s;
        DrawWheel(ctx, x + 95 * s, wy, wheelR, s, verse);
        DrawWheel(ctx, x + bw - 85 * s, wy, wheelR, s, verse);
    }

    private void DrawWheel(DrawingContext ctx, double cx, double cy, double r, double s, Verse verse)
    {
        // Tire
        ctx.DrawEllipse(TireFill, null, new Point(cx, cy), r, r);

        // Hub cap
        double hr = r * 0.45;
        ctx.DrawEllipse(HubFill, null, new Point(cx, cy), hr, hr);

        // Center bolt
        ctx.DrawEllipse(TireFill, null, new Point(cx, cy), r * 0.12, r * 0.12);

        // Spokes — spin faster during the wheels verse
        double rot = Tick * (verse == Verse.Wheels ? 0.25 : 0.15);
        var spokePen = new Pen(HubFill, 2.5 * s);
        for (int i = 0; i < 5; i++)
        {
            double a = rot + i * 72 * Math.PI / 180;
            ctx.DrawLine(spokePen, new Point(cx, cy),
                new Point(cx + Math.Cos(a) * r * 0.85, cy + Math.Sin(a) * r * 0.85));
        }
    }

    /// <summary>How far a passenger bobs: up and down hard in the people verse.</summary>
    private double Bounce(int i, double s, Verse verse)
    {
        double amp = (verse == Verse.People ? 10 : 4) * s;
        double speed = verse == Verse.People ? 0.12 : 0.08;
        return Math.Sin(Tick * speed + i * 1.5) * amp;
    }

    private static void DrawEyes(DrawingContext ctx, double cx, double hy, double s, bool shut)
    {
        if (shut)
        {
            var lid = new Pen(TireFill, 1.2 * s) { LineCap = PenLineCap.Round };
            ctx.DrawLine(lid, new Point(cx - 4.5 * s, hy - 1 * s), new Point(cx - 1.5 * s, hy - 1 * s));
            ctx.DrawLine(lid, new Point(cx + 1.5 * s, hy - 1 * s), new Point(cx + 4.5 * s, hy - 1 * s));
            return;
        }
        double er = 1.5 * s;
        ctx.DrawEllipse(TireFill, null, new Point(cx - 3 * s, hy - 1 * s), er, er);
        ctx.DrawEllipse(TireFill, null, new Point(cx + 3 * s, hy - 1 * s), er, er);
    }

    private void DrawPassenger(DrawingContext ctx, double cx, double winTop, double winH,
                                double s, int i, Verse verse)
    {
        double headR = 7 * s;
        double hy = winTop + winH * 0.32 + Bounce(i, s, verse);

        ctx.DrawEllipse(SkinFill, null, new Point(cx, hy), headR, headR);
        DrawEyes(ctx, cx, hy, s, false);
        ctx.DrawRectangle(ShirtColors[i % ShirtColors.Length], null,
            new RoundedRect(new Rect(cx - 7 * s, hy + headR, 14 * s, winH * 0.4), 3 * s));
    }

    /// <summary>The baby: small, in a pink bonnet. Cries (mouth open, tears) in its verse,
    /// then sleeps once the mommy has shushed it.</summary>
    private void DrawBaby(DrawingContext ctx, double cx, double winTop, double winH, double s, Verse verse)
    {
        double headR = 6 * s;
        double hy = winTop + winH * 0.45 + Bounce(0, s, verse) * 0.6;
        bool crying = verse == Verse.Babies;
        bool asleep = verse >= Verse.Mommies && verse != Verse.Tag;

        ctx.DrawRectangle(ShirtColors[2], null,
            new RoundedRect(new Rect(cx - 6 * s, hy + headR, 12 * s, winH * 0.35), 3 * s));
        ctx.DrawEllipse(BonnetFill, null, new Point(cx, hy - 1 * s), headR * 1.35, headR * 1.3);
        ctx.DrawEllipse(SkinFill, null, new Point(cx, hy + 1 * s), headR, headR);
        DrawEyes(ctx, cx, hy + 1 * s, s * 0.85, asleep || crying);

        if (crying)
        {
            double open = 0.6 + 0.4 * Math.Abs(Math.Sin(VerseSeconds * Math.PI / 0.7));
            ctx.DrawEllipse(MouthFill, null, new Point(cx, hy + 4.5 * s), 2.2 * s, 2.2 * s * open);
            double drip = VerseSeconds * 1.5 % 1;
            ctx.DrawEllipse(TearFill, null, new Point(cx - 5 * s, hy + 1 * s + drip * 6 * s), 1.2 * s, 1.6 * s);
            ctx.DrawEllipse(TearFill, null, new Point(cx + 5 * s, hy + 1 * s + drip * 6 * s), 1.2 * s, 1.6 * s);
        }
    }

    /// <summary>The mommy: hair in a bun. Holds a finger to her lips in her verse.</summary>
    private void DrawMommy(DrawingContext ctx, double cx, double winTop, double winH, double s, Verse verse)
    {
        double headR = 7 * s;
        double hy = winTop + winH * 0.32 + Bounce(1, s, verse);

        ctx.DrawRectangle(ShirtColors[0], null,
            new RoundedRect(new Rect(cx - 7 * s, hy + headR, 14 * s, winH * 0.4), 3 * s));
        ctx.DrawEllipse(HairFill, null, new Point(cx, hy - 1 * s), headR * 1.15, headR * 1.1);
        ctx.DrawEllipse(HairFill, null, new Point(cx, hy - headR * 1.15), headR * 0.5, headR * 0.45);
        ctx.DrawEllipse(SkinFill, null, new Point(cx, hy + 1 * s), headR * 0.92, headR * 0.92);
        DrawEyes(ctx, cx, hy + 1 * s, s, false);

        if (verse == Verse.Mommies)
        {
            // Finger up to the lips: shh!
            var arm = new Pen(SkinFill, 2.4 * s) { LineCap = PenLineCap.Round };
            ctx.DrawLine(arm, new Point(cx - 6 * s, hy + headR + 10 * s), new Point(cx, hy + 6 * s));
            ctx.DrawLine(arm, new Point(cx, hy + 6 * s), new Point(cx, hy + 2.5 * s));
        }
    }

    /// <summary>The driver, in a blue cap behind the windshield. In the driver verse they
    /// wave everyone toward the back of the bus (to the left).</summary>
    private void DrawDriver(DrawingContext ctx, double cx, double winTop, double winH, double s, bool waving)
    {
        double headR = 9 * s;
        double hy = winTop + winH * 0.38;

        ctx.DrawRectangle(CapFill, null,
            new RoundedRect(new Rect(cx - 11 * s, hy + headR, 22 * s, winH * 0.4), 4 * s));
        ctx.DrawEllipse(SkinFill, null, new Point(cx, hy), headR, headR);
        ctx.DrawRectangle(CapFill, null, new RoundedRect(new Rect(cx - headR, hy - headR - 1 * s, headR * 2, headR * 0.8), 4 * s));
        ctx.DrawRectangle(CapFill, null, new Rect(cx - headR - 4 * s, hy - headR * 0.35, headR + 4 * s, 2.5 * s));
        DrawEyes(ctx, cx, hy + 1 * s, s, false);

        if (waving)
        {
            // Arm up, hand sweeping back and forth toward the back of the bus
            double a = (-150 + Math.Sin(VerseSeconds * Math.PI * 2 / 0.9) * 25) * Math.PI / 180;
            var sh = new Point(cx - 8 * s, hy + headR + 6 * s);
            var hand = new Point(sh.X + Math.Cos(a) * 18 * s, sh.Y + Math.Sin(a) * 18 * s);
            ctx.DrawLine(new Pen(CapFill, 5 * s) { LineCap = PenLineCap.Round }, sh, hand);
            ctx.DrawEllipse(SkinFill, null, hand, 3.5 * s, 3.5 * s);
        }
    }

    /// <summary>Speech bubbles popping up for the verse: "Move on back!", "Wah!", "Shh!",
    /// "BEEP!". Each pops in, then fades before the next.</summary>
    private void DrawVerseBubbles(DrawingContext ctx, double x, double y, double bw, double s, Verse verse)
    {
        double e = VerseSeconds;
        switch (verse)
        {
            case Verse.Driver:
            {
                double k = e % 2.6 / 2.6;
                if (k < 0.75) DrawBubble(ctx, x + bw - 60 * s, y - 40 * s, "Move on back!", 26 * s, k / 0.75, s, BubbleText);
                break;
            }
            case Verse.Babies:
            {
                int n = (int)(e / 0.7);
                double k = e % 0.7 / 0.7;
                DrawBubble(ctx, WinX(x, 0, s) + (n % 3 - 1) * 26 * s, y - 34 * s - n % 3 * 8 * s, "Wah!", 26 * s, k, s, BubbleText);
                break;
            }
            case Verse.Mommies:
            {
                int n = (int)(e / 0.9);
                double k = e % 0.9 / 0.9;
                DrawBubble(ctx, WinX(x, 1, s) + (n % 2 * 2 - 1) * 14 * s, y - 34 * s, "Shh!", 26 * s, k, s, BubbleText);
                break;
            }
            case Verse.Horn:
            {
                int n = (int)(e / 0.8);
                double k = e % 0.8 / 0.8;
                DrawBubble(ctx, x + bw + 40 * s, y + 40 * s - n % 3 * 30 * s, "BEEP!", 30 * s, k, s, BeepText);
                break;
            }
        }
    }

    /// <summary>A white rounded bubble with a little tail, centred on (cx, cy). k = 0..1
    /// through its life: pops in with an overshoot, fades out at the end.</summary>
    private static void DrawBubble(DrawingContext ctx, double cx, double cy, string text,
                                   double fontSize, double k, double s, IBrush textFill)
    {
        double pop = k < 0.2 ? Math.Sin(k / 0.2 * Math.PI * 0.6) / Math.Sin(Math.PI * 0.6) : 1;
        double fade = k > 0.8 ? 1 - (k - 0.8) / 0.2 : 1;
        if (pop <= 0.01 || fade <= 0.01) return;

        var fmt = new FormattedText(text,
            System.Globalization.CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
            new Typeface("Inter", FontStyle.Normal, FontWeight.ExtraBold), fontSize, textFill);

        var scale = Matrix.CreateTranslation(-cx, -cy) * Matrix.CreateScale(pop, pop) * Matrix.CreateTranslation(cx, cy);
        using (ctx.PushOpacity(fade))
        using (ctx.PushTransform(scale))
        {
            double pw = fmt.Width + 24 * s, ph = fmt.Height + 12 * s;
            var box = new Rect(cx - pw / 2, cy - ph / 2, pw, ph);
            var tail = new StreamGeometry();
            using (var g = tail.Open())
            {
                g.BeginFigure(new Point(cx - 8 * s, box.Bottom - 2 * s), true);
                g.LineTo(new Point(cx, box.Bottom + 12 * s));
                g.LineTo(new Point(cx + 8 * s, box.Bottom - 2 * s));
                g.EndFigure(true);
            }
            var edge = new Pen(BubbleText, 2.5 * s);
            ctx.DrawGeometry(BubbleFill, edge, tail);
            ctx.DrawRectangle(BubbleFill, edge, new RoundedRect(box, ph / 2));
            ctx.DrawRectangle(BubbleFill, null, new Rect(cx - 6 * s, box.Bottom - 4 * s, 12 * s, 5 * s));
            ctx.DrawText(fmt, new Point(cx - fmt.Width / 2, cy - fmt.Height / 2));
        }
    }

    private void DrawExhaust(DrawingContext ctx, double x, double y, double s)
    {
        for (int i = 0; i < 4; i++)
        {
            double age = (Tick * 0.5 + i * 8) % 40;
            double px = x - age * 2 * s - i * 15 * s;
            double py = y - Math.Sin(age * 0.3) * 8 * s;
            double pr = (4 + age * 0.3) * s;
            byte alpha = (byte)Math.Clamp(180 - age * 4, 20, 180);
            ctx.DrawEllipse(
                new SolidColorBrush(Color.FromArgb(alpha, 180, 180, 180)),
                null, new Point(px, py), pr, pr * 0.8);
        }
    }

    private void DrawLyrics(DrawingContext ctx, double w, double y, double s, Verse verse)
    {
        string text = $"♪  {Lyrics[(int)verse]}  ♪";
        double bounce = Math.Sin(Tick * 0.06) * 4 * s;
        double fontSize = Math.Max(28, 36 * s);
        var typeface = new Typeface("Inter", FontStyle.Normal, FontWeight.ExtraBold);

        var fmt = new FormattedText(text,
            System.Globalization.CultureInfo.CurrentCulture,
            FlowDirection.LeftToRight, typeface, fontSize, Brushes.White);

        double tx = (w - fmt.Width) / 2;
        double ty = y + bounce;

        // Semi-transparent pill behind text for readability over clouds
        double pad = 14 * s;
        ctx.DrawRectangle(PillFill, null,
            new RoundedRect(
                new Rect(tx - pad, ty - pad * 0.4, fmt.Width + pad * 2, fmt.Height + pad * 0.8),
                pad));

        // Drop shadow
        var shadow = new FormattedText(text,
            System.Globalization.CultureInfo.CurrentCulture,
            FlowDirection.LeftToRight, typeface, fontSize, ShadowFill);
        ctx.DrawText(shadow, new Point(tx + 2 * s, ty + 2 * s));

        // Main text
        ctx.DrawText(fmt, new Point(tx, ty));
    }
}
