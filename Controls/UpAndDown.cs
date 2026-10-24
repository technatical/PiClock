using Avalonia;
using Avalonia.Media;

namespace PiClock.Controls;

/// <summary>
/// The "Up and Down" scene (Rachel Rambach): a big beach ball on the sunny backdrop rolls
/// in, then floats up into the sky ("Up!") and drops back down with a few bounces
/// ("Down!"), over and over. Whole up-and-down rounds are fitted to the song so the last
/// one lands before the ball bounces away off the right edge as the music ends.
/// </summary>
public class UpAndDown : SongScene
{
    private static readonly IBrush[] WedgeFill =
        new[] { "#E53935", "#FDD835", "#1E88E5", "#FFFFFF", "#43A047", "#FB8C00" }
            .Select(c => (IBrush)new SolidColorBrush(Color.Parse(c))).ToArray();

    private static readonly IBrush UpFill     = new SolidColorBrush(Color.Parse("#1E88E5"));
    private static readonly IBrush DownFill   = new SolidColorBrush(Color.Parse("#FB8C00"));
    private static readonly IBrush HelloFill  = new SolidColorBrush(Color.Parse("#43A047"));
    private static readonly IBrush CapFill    = Brushes.White;
    private static readonly IBrush ShineFill  = new SolidColorBrush(Color.FromArgb(110, 255, 255, 255));
    private static readonly IBrush ShadowFill = new SolidColorBrush(Color.FromArgb(90, 0, 0, 0));
    private static readonly IBrush PuffFill   = new SolidColorBrush(Color.FromArgb(200, 255, 255, 255));
    private static readonly IPen   OutlinePen = new Pen(new SolidColorBrush(Color.FromArgb(70, 0, 0, 0)), 2);

    public override IReadOnlyList<string>? LightColors { get; } =
        ["#E53935", "#FDD835", "#1E88E5", "#43A047", "#FB8C00"];

    // ── Timing ──
    private const double IntroSeconds = 2.0, OutroSeconds = 2.5;
    private const double RoundSeconds = 4.0;    // one up-and-down, stretched to fit the song

    // Within a round (fractions of it): float up, hover, then drop and bounce
    private const double RiseEnd = 0.42, HoverEnd = 0.52;
    private const double Bounce = 0.5;          // each bounce reaches this fraction of the last one's speed

    private enum Word { Hello, Up, Down, Bye }
    private static readonly string[] Words = ["Up and Down!", "Up!", "Down!", "Bye bye!"];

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
        var (x, lift, squash, spin, word, impact) = BallAt(t, SongDuration, w, r, maxLift);

        // Shadow on the grass: smaller and fainter the higher the ball goes
        double k = 1 - lift / maxLift * 0.7;
        using (context.PushOpacity(0.4 + 0.6 * k))
            context.DrawEllipse(ShadowFill, null, new Point(x, ground + 4 * s), r * 0.9 * k, r * 0.18 * k);

        if (impact > 0)
            DrawPuffs(context, x, ground, r, s, impact);

        DrawBall(context, new Point(x, ground - r - lift), r, squash, spin);

        DrawLabel(context, w, h * 0.04, s, word);
    }

    /// <summary>The ball at time t: centre x, height above resting (px), squash (0 = round),
    /// spin angle, the word to show, and the landing puff (1 at touchdown, fading to 0).</summary>
    private static (double X, double Lift, double Squash, double Spin, Word Word, double Impact)
        BallAt(double t, double length, double w, double r, double maxLift)
    {
        double cx = w / 2;
        double singing = Math.Max(RoundSeconds, length - IntroSeconds - OutroSeconds);
        int rounds = Math.Max(1, (int)Math.Round(singing / RoundSeconds));
        double period = singing / rounds;

        // Roll in from the left, slowing to a stop in the middle
        if (t < IntroSeconds)
        {
            double e = EaseOut(t / IntroSeconds);
            double x = -r + (cx + r) * e;
            return (x, 0, 0, (x - cx) / r, Word.Hello, 0);
        }

        // Bounce away off the right edge
        double u = t - IntroSeconds;
        if (u >= singing)
        {
            double o = u - singing;
            double x = cx + o * w * 0.35;
            double hopT = o % 0.6 / 0.6;
            double lift = Math.Sin(hopT * Math.PI) * maxLift * 0.18;
            return (x, lift, 0, (x - cx) / r, Word.Bye, 0);
        }

        double f = u % period / period;

        if (f < RiseEnd)
        {
            // Float up, easing in and out, with a gentle turn
            double p = f / RiseEnd;
            double e = p * p * (3 - 2 * p);
            return (cx, e * maxLift, 0, e * Math.PI * 0.6, Word.Up, 0);
        }

        if (f < HoverEnd)
        {
            // Hang at the top, wobbling a little
            double p = (f - RiseEnd) / (HoverEnd - RiseEnd);
            double wobble = Math.Sin(p * Math.PI * 2) * maxLift * 0.03;
            return (cx, maxLift + wobble, 0, Math.PI * 0.6 + Math.Sin(p * Math.PI) * 0.15, Word.Up, 0);
        }

        // Drop under gravity with two smaller bounces, then rest. The first fall takes T0;
        // a bounce at speed fraction e takes 2e·T0, so the whole drop is T0·(1 + 2e + 2e²).
        double dropSpan = (1 - HoverEnd) * 0.92;
        double tau = (f - HoverEnd) / dropSpan;              // 0..1 over the drop (beyond = resting)
        double t0 = 1 / (1 + 2 * Bounce + 2 * Bounce * Bounce);
        double g = 2 / (t0 * t0);                            // fall from height 1 in time t0
        double liftN, sinceImpact;
        if (tau < t0)
        {
            liftN = 1 - 0.5 * g * tau * tau;
            sinceImpact = -1;
        }
        else
        {
            double start = t0, v = g * t0;
            liftN = 0;
            sinceImpact = tau - t0;
            for (int b = 1; b <= 2; b++)
            {
                v *= Bounce;
                double span = 2 * v / g;
                if (tau < start + span)
                {
                    double q = tau - start;
                    liftN = v * q - 0.5 * g * q * q;
                    sinceImpact = q;
                    break;
                }
                start += span;
                sinceImpact = tau - start;
            }
        }

        // Squash for a moment on each touchdown, hardest on the first
        double squash = 0;
        double puff = 0;
        if (sinceImpact >= 0)
        {
            double firstHit = Math.Clamp(1 - (tau - t0) / 0.25, 0, 1);
            double near = Math.Clamp(1 - Math.Min(sinceImpact, ImpactGap(tau, t0, g)) / 0.04, 0, 1);
            squash = near * (0.12 + 0.18 * firstHit);
            puff = Math.Clamp(1 - (tau - t0) / 0.35, 0, 1);
        }

        // Ends a full turn round, so the next rise starts where this drop left off
        double spin = Math.PI * 0.6 + Math.Min(tau, 1) * Math.PI * 1.4;
        return (cx, Math.Max(0, liftN) * maxLift, squash, spin, Word.Down, puff);
    }

    /// <summary>Time (drop fraction) to the next touchdown, so the squash starts just before
    /// the ball lands as well as just after.</summary>
    private static double ImpactGap(double tau, double t0, double g)
    {
        double start = t0, v = g * t0;
        for (int b = 1; b <= 2; b++)
        {
            v *= Bounce;
            start += 2 * v / g;
            if (tau < start) return start - tau;
        }
        return double.MaxValue;
    }

    /// <summary>A beach ball: six coloured wedges, a white cap, a shine. Squash flattens it
    /// against the ground (it keeps touching the same spot).</summary>
    internal static void DrawBall(DrawingContext ctx, Point c, double r, double squash, double spin)
    {
        double sx = 1 + squash, sy = 1 - squash;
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
            ctx.DrawEllipse(ShineFill, null, new Point(c.X - r * 0.38, c.Y - r * 0.42), r * 0.28, r * 0.17);
        }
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
        var fill = word switch { Word.Up => UpFill, Word.Down => DownFill, _ => HelloFill };

        double pad = 14 * s;
        ctx.DrawRectangle(fill, new Pen(Brushes.White, 3 * s),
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
        DrawBall(ctx, new Point(c.X, c.Y + r * 0.5 - br - lift), br, squash, t * 2.5);
    }
}
