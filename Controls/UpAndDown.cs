using Avalonia;
using Avalonia.Media;

namespace PiClock.Controls;

/// <summary>
/// The "Up and Down" scene (Ms. Rachel): a big beach ball on the sunny backdrop does what
/// the song says. It floats up and drops down, rolls side to side, turns around, squats
/// down low and bounces, in the song's order and on its beat. The moves come from the
/// <see cref="Timeline"/> table, then the ball bounces until the end and away off the
/// right edge as the music stops.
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

    private enum Move { Hello, UpDown, ReachUp, DropDown, Low, Sway, Turn, Bounce, Bye }

    private static readonly string[] Words =
        ["Up and Down!", "Up!", "Up!", "Down!", "Down low!", "Side to side!", "Turn around!", "Up and down!", "Bye bye!"];

    private static readonly IBrush[] WordFill =
        new[] { "#43A047", "#1E88E5", "#1E88E5", "#FB8C00", "#E53935", "#8E24AA", "#00897B", "#43A047", "#43A047" }
            .Select(c => (IBrush)new SolidColorBrush(Color.Parse(c))).ToArray();

    // ══════════════════════════════════════════════════════════════
    //  Timing. The song is about 139 beats a minute. The section times are estimates
    //  (from the lyrics, not measured against the recording): if the words on screen run
    //  early or late, change IntroSeconds; if one section drifts, change its bar counts.
    // ══════════════════════════════════════════════════════════════

    private const double Bpm = 139;
    private const double Beat = 60 / Bpm, Bar = 4 * Beat;
    private const double IntroSeconds = 5.0;     // ball rolls in while the intro plays
    private const double OutroSeconds = 2.5;     // ball bounces away at the very end

    private readonly record struct Step(Move Move, double Bars);

    /// <summary>The moves after the intro, in order. Whatever time is left after them is
    /// bouncing (the song ends on a long run of up-and-down), then the bounce away.</summary>
    private static readonly Step[] Timeline =
    [
        // First chorus: up and down twice, side to side, turn around, bounce
        new(Move.UpDown, 2), new(Move.UpDown, 2),
        new(Move.Sway, 2), new(Move.Turn, 2),
        new(Move.Bounce, 4),

        // Second chorus: reach up, drop down, stay down low (twice), side to side, turn
        // around, bounce, side to side, turn around
        new(Move.ReachUp, 1), new(Move.DropDown, 1), new(Move.Low, 2),
        new(Move.ReachUp, 1), new(Move.DropDown, 1), new(Move.Low, 2),
        new(Move.Sway, 2), new(Move.Turn, 2),
        new(Move.Bounce, 4),
        new(Move.Sway, 2), new(Move.Turn, 2),
    ];

    // Within an up-and-down (fractions of it): float up, hover, then drop and bounce
    private const double RiseEnd = 0.42, HoverEnd = 0.52;
    private const double Rebound = 0.5;          // each bounce reaches this fraction of the last one's speed

    /// <summary>Where the ball is and how it looks. Lift is in px above resting on the
    /// grass; Sx/Sy stretch it about the point where it touches the ground (a negative Sx
    /// is the ball turned round, seen from behind); Impact is the landing puff, 1 at
    /// touchdown fading to 0.</summary>
    private readonly record struct Ball(double X, double Lift, double Sx, double Sy, double Spin, Move Word, double Impact);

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
        double k = 1 - b.Lift / maxLift * 0.7;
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
        double byeAt = Math.Max(IntroSeconds, length - OutroSeconds);

        // Bounce away off the right edge
        if (t >= byeAt)
        {
            double o = t - byeAt;
            double x = cx + o * w * 0.35;
            double hop = o % (2 * Beat) / (2 * Beat);
            return new(x, Math.Sin(hop * Math.PI) * maxLift * 0.18, 1, 1, drift + (x - cx) / r, Move.Bye, 0);
        }

        // Roll in from the left, slowing to a stop in the middle
        if (t < IntroSeconds)
        {
            double x = -r + (cx + r) * EaseOut(t / Math.Min(IntroSeconds, 3));
            return new(x, 0, 1, 1, drift + (x - cx) / r, Move.Hello, 0);
        }

        // Find the step we're in; after the table it's bouncing until the bounce away
        double at = IntroSeconds;
        foreach (var step in Timeline)
        {
            double d = step.Bars * Bar;
            if (t < at + d && at < byeAt)
                return Do(step.Move, (t - at) / d, Math.Round(step.Bars * 2), cx, r, maxLift, drift);
            at += d;
        }

        double left = byeAt - at;
        double hops = Math.Max(1, Math.Round(left / (2 * Beat)));
        return Do(Move.Bounce, (t - at) / left, hops, cx, r, maxLift, drift);
    }

    /// <summary>One move, p = 0..1 through it. Each starts and ends with the ball resting in
    /// the middle (except reach up, which ends at the top for the drop that follows) and
    /// with its own extra spin a whole number of turns, so moves join up smoothly.</summary>
    private static Ball Do(Move move, double p, double hops, double cx, double r, double maxLift, double drift)
    {
        switch (move)
        {
            case Move.UpDown:
            {
                if (p < RiseEnd)
                {
                    double e = Smooth(p / RiseEnd);
                    return new(cx, e * maxLift, 1, 1, drift + e * Math.PI * 0.6, Move.ReachUp, 0);
                }
                if (p < HoverEnd)
                {
                    double q = (p - RiseEnd) / (HoverEnd - RiseEnd);
                    double wobble = Math.Sin(q * Math.PI * 2) * maxLift * 0.03;
                    return new(cx, maxLift + wobble, 1, 1, drift + Math.PI * 0.6, Move.ReachUp, 0);
                }
                double tau = (p - HoverEnd) / ((1 - HoverEnd) * 0.92);
                var (lift, squash, puff) = Drop(tau);
                return new(cx, lift * maxLift, 1 + squash, 1 - squash,
                    drift + Math.PI * 0.6 + Math.Min(tau, 1) * Math.PI * 1.4, Move.DropDown, puff);
            }

            case Move.ReachUp:
            {
                double e = Smooth(Math.Min(1, p / 0.8));
                double wobble = p > 0.8 ? Math.Sin((p - 0.8) / 0.2 * Math.PI) * maxLift * 0.03 : 0;
                return new(cx, e * maxLift + wobble, 1, 1, drift + e * Math.PI, Move.ReachUp, 0);
            }

            case Move.DropDown:
            {
                double tau = p / 0.92;
                var (lift, squash, puff) = Drop(tau);
                return new(cx, lift * maxLift, 1 + squash, 1 - squash,
                    drift + Math.PI + Math.Min(tau, 1) * Math.PI, Move.DropDown, puff);
            }

            case Move.Low:
            {
                // Squat flat against the grass, breathing a little, then pop back round
                double k = Math.Min(Smooth(Math.Min(1, p / 0.15)), Smooth(Math.Min(1, (1 - p) / 0.15)));
                double squash = k * (0.3 + 0.03 * Math.Sin(p * Math.PI * 8));
                return new(cx, 0, 1 + squash, 1 - squash, drift, Move.Low, 0);
            }

            case Move.Sway:
            {
                // Roll left and right, twice each way, turning as it rolls
                double x = cx + Math.Sin(p * Math.PI * 4) * r * 2.4;
                return new(x, 0, 1, 1, drift + (x - cx) / r, Move.Sway, 0);
            }

            case Move.Turn:
            {
                // A little hop while it turns round twice: squeezed to a sliver side-on,
                // seen from behind (mirrored) halfway round
                double e = Smooth(p);
                double c = Math.Cos(e * Math.PI * 4);
                double sx = Math.Sign(c) * Math.Max(Math.Abs(c), 0.08);
                return new(cx, Math.Sin(p * Math.PI) * maxLift * 0.25, sx, 1, drift, Move.Turn, 0);
            }

            case Move.Bounce:
            {
                // Quick hops, one every two beats, squashing on each landing
                double q = p * hops % 1;
                double lift = 4 * q * (1 - q) * maxLift * 0.32;
                double near = Math.Max(0, 1 - Math.Min(q, 1 - q) / 0.07);
                double squash = near * 0.18;
                double puff = q < 0.3 ? (1 - q / 0.3) * 0.6 : 0;
                return new(cx, lift, 1 + squash, 1 - squash, drift, Move.Bounce, puff);
            }

            default:
                return new(cx, 0, 1, 1, drift, move, 0);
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

    private void DrawLabel(DrawingContext ctx, double w, double y, double s, Move word)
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
