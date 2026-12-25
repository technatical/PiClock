using Avalonia;
using Avalonia.Media;
using PiClock.Lights;

namespace PiClock.Controls;

/// <summary>
/// The "Up and Down" scene (Ms. Rachel): a big beach ball on the sunny backdrop does what
/// the song says. It floats up and drops down, rolls side to side, turns around, squats
/// down low and bounces, each at the moment it is sung (the <see cref="Cues"/> table),
/// then bounces away off the right edge as the music stops.
/// </summary>
public class UpAndDown : SongScene
{
    private static readonly IBrush[] WedgeFill =
        new[] { "#E53935", "#FDD835", "#1E88E5", "#FFFFFF", "#43A047", "#FB8C00" }
            .Select(c => (IBrush)new SolidColorBrush(Color.Parse(c))).ToArray();

    private static readonly IBrush CapFill    = Brushes.White;
    private static readonly IBrush ShineFill  = new SolidColorBrush(Color.FromArgb(110, 255, 255, 255));
    private static readonly IBrush ShadowFill = new SolidColorBrush(Color.FromArgb(90, 0, 0, 0));
    private static readonly IBrush PuffFill   = new SolidColorBrush(Color.FromArgb(200, 255, 255, 255));
    private static readonly IPen   OutlinePen = new Pen(new SolidColorBrush(Color.FromArgb(70, 0, 0, 0)), 2);

    public override IReadOnlyList<string>? LightColors { get; } =
        ["#E53935", "#FDD835", "#1E88E5", "#43A047", "#FB8C00"];

    private enum Move { Hello, Up, Down, Low, Sway, Turn, Bounce, Bye }

    private enum Word { Hello, Up, Down, Low, Sway, Turn, Bye }

    private static readonly string[] Words =
        ["Up and Down!", "Up!", "Down!", "Down low!", "Side to side!", "Turn around!", "Bye bye!"];

    private static readonly IBrush[] WordFill =
        new[] { "#43A047", "#1E88E5", "#FB8C00", "#E53935", "#8E24AA", "#00897B", "#43A047" }
            .Select(c => (IBrush)new SolidColorBrush(Color.Parse(c))).ToArray();

    // ══════════════════════════════════════════════════════════════
    //  Timing, from notes taken while listening (seconds from the start of the song).
    //  Each move lasts until the next cue. To nudge one, change its time.
    // ══════════════════════════════════════════════════════════════

    private const double Bar = 4 * 60 / 139.0;   // the song is about 139 beats a minute
    private const double OutroSeconds = 2.5;     // ball bounces away at the very end
    private const double BlendSeconds = 0.25;    // each move eases in from where the last one left the ball

    /// <summary>A = for Up, the height to rise from (0 = grass, 1 = top); for Bounce, the
    /// seconds per hop. B = for Up, the height to rise to.</summary>
    private readonly record struct Cue(double At, Move Move, double A = 0, double B = 1);

    // A bounce cue starts half a hop before the first sung "up", so the ball is at the
    // top on each "up" and lands on each "down".
    private static readonly Cue[] Cues =
    [
        new(0.0,  Move.Hello),

        // First chorus
        new(4.5,  Move.Up),                      // up
        new(7.2,  Move.Down),                    // down
        new(11.1, Move.Up, 0, 0.55),             // up,
        new(12.3, Move.Up, 0.55, 1),             //   up,
        new(14.0, Move.Down),                    //   down
        new(17.7, Move.Sway),                    // side to side
        new(22.0, Move.Turn),                    // turn around
        new(24.4 - Bar / 2, Move.Bounce, Bar),   // up and down, bouncing

        // Second chorus
        new(31.1, Move.Up, 0, 0.55),             // reach up,
        new(32.7, Move.Up, 0.55, 1),             //   up,
        new(34.0, Move.Down),                    //   down,
        new(36.5, Move.Low),                     //   stay down low
        new(37.9, Move.Up, 0, 0.55),             // reach up,
        new(39.5, Move.Up, 0.55, 1),             //   up,
        new(41.1, Move.Down),                    //   down,
        new(43.2, Move.Low),                     //   stay down low
        new(45.1, Move.Sway),                    // side to side
        new(49.3, Move.Turn),                    // turn around
        new(51.9 - Bar / 2, Move.Bounce, Bar),   // up and down, bouncing (on through the middle)

        // Last time round, then bouncing to the end
        new(72.6, Move.Sway),                    // side to side
        new(76.7, Move.Turn),                    // turn around
        new(79.3 - 0.65, Move.Bounce, 1.3),      // up and down, bouncing, a bit quicker
    ];

    // ══════════════════════════════════════════════════════════════
    //  The Christmas tree: as bright as the ball is high. It leans between white and colour
    //  side to side, glows white as the ball turns round, and swaps colour on every hop.
    // ══════════════════════════════════════════════════════════════

    public override IReadOnlyList<TreeCue>? TreeCues { get; } = MakeTreeCues();

    private static TreeCue[] MakeTreeCues()
    {
        const int grass = 40, low = 28;
        const double tail = 300;   // how long the last bouncing goes on; the song ends well before

        var tree = new List<TreeCue>();
        for (int i = 0; i < Cues.Length; i++)
        {
            var (at, move, a, b) = Cues[i];
            double end = i + 1 < Cues.Length ? Cues[i + 1].At : tail, d = end - at;
            switch (move)
            {
                case Move.Hello:
                    tree.Add(new(at, White: 0, Peak: 55, Rest: grass, RiseMs: 1500, FallMs: 1500));
                    break;
                case Move.Up:
                    int height = (int)(grass + (100 - grass) * b);
                    tree.Add(new(at, White: 0, Peak: height, Rest: height, RiseMs: (int)(Math.Min(d * 0.85, 1.4) * 1000), FallMs: 0));
                    break;
                case Move.Down:
                    tree.Add(new(at, White: 0, Peak: grass, Rest: grass, RiseMs: 500, FallMs: 0));
                    break;
                case Move.Low:
                    tree.Add(new(at, White: 0, Peak: low, Rest: low, RiseMs: 300, FallMs: 0));
                    break;
                case Move.Sway:
                    // The ball is furthest over a quarter and three quarters through each sway
                    double sway = d / Math.Max(1, Math.Round(d / 3.6));
                    tree.Add(new(at, White: 100, Peak: 75, Rest: 75, RiseMs: (int)(sway * 250), FallMs: 0));
                    tree.AddRange(Every(sway / 2, at + sway / 4, end, (t, n) =>
                        new(t, White: n % 2 == 0 ? 0 : 100, Peak: 75, Rest: 75, RiseMs: (int)(sway * 500), FallMs: 0)));
                    break;
                case Move.Turn:
                    tree.Add(new(at, White: 100, Peak: 90, Rest: 60, RiseMs: 700, FallMs: 700, Twinkle: 20));
                    break;
                case Move.Bounce:
                    // a = seconds per hop, the top halfway through
                    tree.AddRange(Every(a, at, end, (t, n) =>
                        new(t, White: n % 2 * 100, Peak: 100, Rest: grass, RiseMs: (int)(a * 480), FallMs: (int)(a * 480))));
                    break;
            }
        }
        return tree.ToArray();
    }

    private const double Rebound = 0.5;          // each bounce reaches this fraction of the last one's speed
    private const double DropSeconds = 1.4;      // a drop from the top, bounces and all

    /// <summary>Where the ball is and how it looks. Lift is in px above resting on the
    /// grass; Sx/Sy stretch it about the point where it touches the ground (a negative Sx
    /// is the ball turned round, seen from behind); Impact is the landing puff, 1 at
    /// touchdown fading to 0.</summary>
    private readonly record struct Ball(double X, double Lift, double Sx, double Sy, double Spin, Word Word, double Impact);

    public override void Render(DrawingContext context)
    {
        if (!IsPlaying) return;

        var sz = Bounds.Size;
        if (sz.Width <= 0 || sz.Height <= 0) return;

        double w = sz.Width, h = sz.Height;
        double s = Math.Min(w / 1280.0, h / 800.0);    // uniform scale

        double grassTop = h * 0.80;
        DrawBackdrop(context, w, h, grassTop, s);

        double r = 95 * s;
        double ground = h * 0.90;                 // where the bottom of the ball rests
        double top = h * 0.20 + r;                // centre height at the top of the float
        double maxLift = ground - r - top;

        double t = Tick * TickMs / 1000.0;
        var b = BallAt(t, SongDuration, w, r, maxLift);

        // Shadow on the grass: smaller and fainter the higher the ball goes
        double k = 1 - Math.Clamp(b.Lift / maxLift, 0, 1) * 0.7;
        using (context.PushOpacity(0.4 + 0.6 * k))
            context.DrawEllipse(ShadowFill, null, new Point(b.X, ground + 4 * s), r * 0.9 * k, r * 0.18 * k);

        if (b.Impact > 0)
            DrawPuffs(context, b.X, ground, r, s, b.Impact);

        DrawBall(context, new Point(b.X, ground - r - b.Lift), r, b.Sx, b.Sy, b.Spin);

        DrawLabel(context, w, h * 0.04, s, b.Word);
    }

    /// <summary>The ball at time t into a song of the given length.</summary>
    private static Ball BallAt(double t, double length, double w, double r, double maxLift)
    {
        double cx = w / 2;
        double drift = t * 0.6;                    // a slow turn all the time, so it never looks frozen
        double byeAt = Math.Max(Cues[1].At, length - OutroSeconds);

        // Bounce away off the right edge
        if (t >= byeAt)
        {
            double o = t - byeAt;
            double x = cx + o * w * 0.35;
            double hop = o % (Bar / 2) / (Bar / 2);
            return new(x, Math.Sin(hop * Math.PI) * maxLift * 0.18, 1, 1, drift + (x - cx) / r, Word.Bye, 0);
        }

        int i = Cues.Length - 1;
        while (i > 0 && Cues[i].At > t) i--;
        double End(int k) => k + 1 < Cues.Length ? Math.Min(Cues[k + 1].At, byeAt) : byeAt;

        var cue = Cues[i];
        double e = t - cue.At;
        var now = Do(cue, e, End(i) - cue.At, cx, r, maxLift, drift);
        if (i == 0 || e >= BlendSeconds) return now;

        // Ease in from where the previous move left the ball
        var prev = Cues[i - 1];
        double prevLen = cue.At - prev.At;
        var was = Do(prev, prevLen, prevLen, cx, r, maxLift, drift);
        double f = e / BlendSeconds;
        f = f * f * (3 - 2 * f);
        double Mix(double a, double b) => a + (b - a) * f;
        return now with
        {
            X = Mix(was.X, now.X), Lift = Mix(was.Lift, now.Lift),
            Sx = Mix(was.Sx, now.Sx), Sy = Mix(was.Sy, now.Sy), Spin = Mix(was.Spin, now.Spin)
        };
    }

    /// <summary>One move, e seconds into it, d seconds long.</summary>
    private static Ball Do(Cue cue, double e, double d, double cx, double r, double maxLift, double drift)
    {
        switch (cue.Move)
        {
            case Move.Hello:
            {
                // Roll in from the left, slowing to a stop in the middle
                double x = -r * 2 + (cx + r * 2) * EaseOut(e / Math.Min(d, 3));
                return new(x, 0, 1, 1, drift + (x - cx) / r, Word.Hello, 0);
            }

            case Move.Up:
            {
                // Float up, then hang there wobbling a little
                double rise = Math.Min(d * 0.85, 1.4);
                double p = Smooth(Math.Min(1, e / rise));
                double wobble = e > rise ? Math.Sin((e - rise) * 4) * maxLift * 0.025 : 0;
                double lift = cue.A + (cue.B - cue.A) * p;
                return new(cx, lift * maxLift + wobble, 1, 1, drift + lift * Math.PI, Word.Up, 0);
            }

            case Move.Down:
            {
                var (lift, squash, puff) = Drop(e / Math.Min(DropSeconds, d));
                return new(cx, lift * maxLift, 1 + squash, 1 - squash,
                    drift + (2 - lift) * Math.PI, Word.Down, puff);
            }

            case Move.Low:
            {
                // Squat flat against the grass, breathing a little, then pop back round
                double ramp = Math.Min(0.25, d / 3);
                double k = Smooth(Math.Clamp(Math.Min(e, d - e) / ramp, 0, 1));
                double squash = k * (0.3 + 0.03 * Math.Sin(e * 9));
                return new(cx, 0, 1 + squash, 1 - squash, drift, Word.Low, 0);
            }

            case Move.Sway:
            {
                // Roll one way and the other (whole leans, about 1.8 s each), turning as it rolls
                double cycles = Math.Max(1, Math.Round(d / 3.6));
                double x = cx + Math.Sin(e / d * Math.PI * 2 * cycles) * r * 2.4;
                return new(x, 0, 1, 1, drift + (x - cx) / r, Word.Sway, 0);
            }

            case Move.Turn:
            {
                // A little hop while it turns round twice: squeezed to a sliver side-on,
                // seen from behind (mirrored) halfway round
                double p = Math.Min(1, e / Math.Min(d, 2.2));
                double c = Math.Cos(Smooth(p) * Math.PI * 4);
                double sx = Math.Sign(c) * Math.Max(Math.Abs(c), 0.08);
                return new(cx, Math.Sin(p * Math.PI) * maxLift * 0.25, sx, 1, drift, Word.Turn, 0);
            }

            case Move.Bounce:
            {
                // Hops of A seconds, squashing on each landing: "Up!" around the top of
                // each hop (the sung "up"), "Down!" around each landing
                double q = e / cue.A % 1;
                double lift = 4 * q * (1 - q) * maxLift * 0.45;
                double near = Math.Max(0, 1 - Math.Min(q, 1 - q) / 0.07);
                double squash = near * 0.18;
                double puff = q < 0.3 ? (1 - q / 0.3) * 0.6 : 0;
                return new(cx, lift, 1 + squash, 1 - squash, drift, q is >= 0.25 and < 0.75 ? Word.Up : Word.Down, puff);
            }

            default:
                return new(cx, 0, 1, 1, drift, Word.Hello, 0);
        }
    }

    /// <summary>A drop from the top under gravity with two smaller bounces, tau = 0..1
    /// (resting after 1). Returns the height (1 = top), the squash and the landing puff.
    /// The first fall takes T0; a bounce at speed fraction e takes 2e·T0, so the whole
    /// drop is T0·(1 + 2e + 2e²).</summary>
    private static (double Lift, double Squash, double Puff) Drop(double tau)
    {
        double t0 = 1 / (1 + 2 * Rebound + 2 * Rebound * Rebound);
        double g = 2 / (t0 * t0);                            // fall from height 1 in time t0

        if (tau < t0)
            return (1 - 0.5 * g * tau * tau, 0, 0);

        // Find the bounce we're in, and how far we are from the touchdowns either side
        double start = t0, v = g * t0, lift = 0, sinceLanding = tau - t0, toLanding = double.MaxValue;
        for (int b = 1; b <= 2; b++)
        {
            v *= Rebound;
            double span = 2 * v / g;
            if (tau < start + span)
            {
                double q = tau - start;
                lift = v * q - 0.5 * g * q * q;
                sinceLanding = q;
                toLanding = start + span - tau;
                break;
            }
            start += span;
            sinceLanding = tau - start;
        }

        // Squash for a moment on each touchdown, hardest on the first
        double firstHit = Math.Clamp(1 - (tau - t0) / 0.25, 0, 1);
        double near = Math.Clamp(1 - Math.Min(sinceLanding, toLanding) / 0.04, 0, 1);
        double squash = near * (0.12 + 0.18 * firstHit);
        double puff = Math.Clamp(1 - (tau - t0) / 0.35, 0, 1);
        return (Math.Max(0, lift), squash, puff);
    }

    private static double Smooth(double p) => p * p * (3 - 2 * p);

    /// <summary>A beach ball: six coloured wedges, a white cap, a shine. sx/sy stretch it
    /// about the bottom, where it touches the ground.</summary>
    internal static void DrawBall(DrawingContext ctx, Point c, double r, double sx, double sy, double spin)
    {
        var bottom = new Point(c.X, c.Y + r);
        var m = Matrix.CreateTranslation(-bottom.X, -bottom.Y)
              * Matrix.CreateScale(sx, sy)
              * Matrix.CreateTranslation(bottom.X, bottom.Y);

        using (ctx.PushTransform(m))
        {
            for (int i = 0; i < WedgeFill.Length; i++)
            {
                double a0 = spin + i * Math.PI * 2 / WedgeFill.Length;
                double a1 = a0 + Math.PI * 2 / WedgeFill.Length;
                var geo = new StreamGeometry();
                using (var g = geo.Open())
                {
                    g.BeginFigure(c, true);
                    g.LineTo(new Point(c.X + Math.Cos(a0) * r, c.Y + Math.Sin(a0) * r));
                    g.ArcTo(new Point(c.X + Math.Cos(a1) * r, c.Y + Math.Sin(a1) * r),
                        new Size(r, r), 0, false, SweepDirection.Clockwise);
                    g.EndFigure(true);
                }
                ctx.DrawGeometry(WedgeFill[i], null, geo);
            }

            ctx.DrawEllipse(null, OutlinePen, c, r, r);
            ctx.DrawEllipse(CapFill, null, c, r * 0.18, r * 0.18);
        }

        // The shine stays put (top left) whichever way the ball faces
        double w = Math.Abs(sx);
        ctx.DrawEllipse(ShineFill, null,
            new Point(c.X - r * 0.38 * w, bottom.Y - (r + r * 0.42) * sy), r * 0.28 * w, r * 0.17 * sy);
    }

    /// <summary>Little white dust puffs spreading out either side of a landing.</summary>
    private static void DrawPuffs(DrawingContext ctx, double x, double ground, double r, double s, double k)
    {
        double spread = (1 - k) * r * 1.1;
        double pr = (8 + 10 * k) * s;
        using (ctx.PushOpacity(k))
        {
            for (int side = -1; side <= 1; side += 2)
            {
                ctx.DrawEllipse(PuffFill, null, new Point(x + side * (r * 0.7 + spread), ground - pr * 0.6), pr, pr * 0.8);
                ctx.DrawEllipse(PuffFill, null, new Point(x + side * (r * 0.9 + spread * 1.4), ground - pr * 1.6), pr * 0.7, pr * 0.6);
            }
        }
    }

    private void DrawLabel(DrawingContext ctx, double w, double y, double s, Word word)
    {
        string text = $"♪  {Words[(int)word]}  ♪";
        double bounce = Math.Sin(Tick * 0.06) * 4 * s;
        double fontSize = Math.Max(28, 40 * s);
        var typeface = new Typeface("Inter", FontStyle.Normal, FontWeight.ExtraBold);

        var fmt = new FormattedText(text,
            System.Globalization.CultureInfo.CurrentCulture,
            FlowDirection.LeftToRight, typeface, fontSize, Brushes.White);

        double tx = (w - fmt.Width) / 2;
        double ty = y + bounce;

        double pad = 14 * s;
        ctx.DrawRectangle(WordFill[(int)word], new Pen(Brushes.White, 3 * s),
            new RoundedRect(
                new Rect(tx - pad, ty - pad * 0.4, fmt.Width + pad * 2, fmt.Height + pad * 0.8),
                pad));

        ctx.DrawText(fmt, new Point(tx, ty));
    }

    /// <summary>The picker button: a beach ball bouncing on a strip of grass.</summary>
    internal static void DrawIcon(DrawingContext ctx, Point c, double r, double t)
    {
        ctx.DrawRectangle(GrassFill, null, new Rect(c.X - r, c.Y + r * 0.5, r * 2, r));

        double br = r * 0.3;
        double p = t * 1.4 % 1;
        double lift = 4 * p * (1 - p) * r * 0.75;          // parabola: up and down
        double squash = p < 0.06 || p > 0.94 ? 0.15 : 0;
        double k = 1 - lift / (r * 0.75) * 0.6;
        ctx.DrawEllipse(ShadowFill, null, new Point(c.X, c.Y + r * 0.52), br * 0.9 * k, br * 0.2 * k);
        DrawBall(ctx, new Point(c.X, c.Y + r * 0.5 - br - lift), br, 1 + squash, 1 - squash, t * 2.5);
    }
}
