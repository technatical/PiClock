using System.Diagnostics;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;

namespace PiClock.Controls;

/// <summary>
/// The December clock face: a digital time and the date in the middle of a blue sky, with a
/// snowman and a penguin on either side, a bed of snow and drifting flurries. At night a dark
/// veil turns it into an evening scene, so all that sky doesn't light up the room.
/// Everything is laid out on 1280 × 800 and scaled to fit.
/// </summary>
public class ChristmasFace : Control
{
    public static readonly StyledProperty<bool> IsNightProperty =
        AvaloniaProperty.Register<ChristmasFace, bool>(nameof(IsNight));
    public static readonly StyledProperty<bool> IsPausedProperty =
        AvaloniaProperty.Register<ChristmasFace, bool>(nameof(IsPaused));
    public static readonly StyledProperty<double> ShiftXProperty =
        AvaloniaProperty.Register<ChristmasFace, double>(nameof(ShiftX));
    public static readonly StyledProperty<double> ShiftYProperty =
        AvaloniaProperty.Register<ChristmasFace, double>(nameof(ShiftY));

    public bool IsNight { get => GetValue(IsNightProperty); set => SetValue(IsNightProperty, value); }

    /// <summary>A song scene covers the clock: stop drawing until it has gone.</summary>
    public bool IsPaused { get => GetValue(IsPausedProperty); set => SetValue(IsPausedProperty, value); }

    /// <summary>Anti-burn-in shift for everything that stands still.</summary>
    public double ShiftX { get => GetValue(ShiftXProperty); set => SetValue(ShiftXProperty, value); }
    public double ShiftY { get => GetValue(ShiftYProperty); set => SetValue(ShiftYProperty, value); }

    /// <summary>Where the time comes from; tests set their own.</summary>
    public Func<DateTime> Now { get; set; } = () => DateTime.Now;

    private const double W = 1280, H = 800;
    // It's up all month, so it draws at an easy pace, not at the song scenes' 50 fps
    private const double FrameMs = 50;

    private readonly DispatcherTimer _timer;
    private readonly Stopwatch _clock = Stopwatch.StartNew();

    // ── Colours ──
    private static IBrush Fill(string color) => new SolidColorBrush(Color.Parse(color)).ToImmutable();

    private static readonly IBrush Sky = new LinearGradientBrush
    {
        StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
        EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
        GradientStops = { new GradientStop(Color.Parse("#2478C8"), 0), new GradientStop(Color.Parse("#8CCBF2"), 1) }
    }.ToImmutable();
    private static readonly IBrush Veil      = Fill("#B0060F2A");
    private static readonly IBrush NightDim  = Fill("#B3000000");   // 70%, like the other faces at night
    private static readonly IBrush FarSnow   = Fill("#D3E9F8");
    private static readonly IBrush NearSnow  = Fill("#F7FCFF");
    private static readonly IBrush SnowShade = Fill("#C9E0F0");
    private static readonly IBrush TreeGreen = Fill("#2F7D5B");
    private static readonly IBrush White     = Fill("#FFFFFF");
    private static readonly IBrush Flake     = Fill("#A8E6F4FF");   // icier than the digits, so the time stands out
    private static readonly IBrush Coal      = Fill("#26303A");
    private static readonly IBrush Feathers  = Fill("#24364B");
    private static readonly IBrush Orange    = Fill("#FF9A2E");
    private static readonly IBrush Pink      = Fill("#88FF9BA8");
    private static readonly IBrush Red       = Fill("#D9303E");
    private static readonly IBrush Green     = Fill("#2C9A55");
    private static readonly IBrush Wood      = Fill("#7A5230");
    private static readonly IBrush TextShade = Fill("#A00B2F5C");

    private static readonly Geometry FarHills  = Shape("M-20,610 C180,540 330,560 520,600 C720,640 900,550 1300,585 L1300,820 L-20,820 Z");
    private static readonly Geometry SnowBed   = Shape("M-20,668 C140,628 300,640 470,672 C640,702 800,690 940,660 C1080,632 1200,640 1300,660 L1300,820 L-20,820 Z");
    private static readonly Geometry Pine      = Shape("M0,-120 L26,-76 L14,-76 L36,-38 L20,-38 L46,0 L-46,0 L-20,-38 L-36,-38 L-14,-76 L-26,-76 Z");
    private static readonly Geometry PineSnow  = Shape("M0,-120 L17,-91 Q8,-84 0,-92 Q-8,-84 -17,-91 Z");
    private static readonly Geometry Carrot    = Shape("M0,-6 L40,3 L0,8 Z");
    private static readonly Geometry HatCone   = Shape("M-37,0 Q-30,-52 12,-68 Q30,-64 46,-34 Q26,-44 24,-36 Q34,-18 37,0 Z");
    private static readonly Geometry Beak      = Shape("M-12,0 Q0,-9 12,0 Q0,13 -12,0 Z");
    private static readonly Geometry[] Digits  = Enumerable.Range(0, 10).Select(DigitShape).ToArray();

    // ── Flurries: x, start height, speed, size, sway ──
    private readonly (double X, double Y, double Speed, double R, double Sway, double Phase)[] _flakes;

    private readonly Dictionary<(string, double), FormattedText> _texts = [];

    static ChristmasFace()
    {
        AffectsRender<ChristmasFace>(IsNightProperty, ShiftXProperty, ShiftYProperty);
    }

    public ChristmasFace()
    {
        IsHitTestVisible = false;
        ClipToBounds = true;

        var rng = new Random(25);
        _flakes = Enumerable.Range(0, 80).Select(_ =>
        {
            double near = rng.NextDouble();   // near flakes are bigger and fall faster
            return (rng.NextDouble() * W, rng.NextDouble() * (H + 40), 26 + near * 48,
                    4 + near * 6.5, 8 + rng.NextDouble() * 20, rng.NextDouble() * Math.Tau);
        }).ToArray();

        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(FrameMs) };
        _timer.Tick += (_, _) => InvalidateVisual();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        UpdateTimer(true);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        UpdateTimer(false);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IsVisibleProperty || change.Property == IsPausedProperty)
            UpdateTimer(VisualRoot != null);
    }

    private void UpdateTimer(bool attached)
    {
        if (attached && IsVisible && !IsPaused) _timer.Start();
        else _timer.Stop();
    }

    // ══════════════════════════════════════════════════════════════
    //  Drawing
    // ══════════════════════════════════════════════════════════════

    public override void Render(DrawingContext ctx)
    {
        double t = _clock.Elapsed.TotalSeconds;
        using var _ = ctx.PushTransform(Matrix.CreateScale(Bounds.Width / W, Bounds.Height / H));

        ctx.DrawRectangle(Sky, null, new Rect(0, 0, W, H));

        // The scene overlaps the edges, so the shift never uncovers a gap
        using (ctx.PushTransform(Matrix.CreateTranslation(ShiftX, ShiftY)))
        {
            ctx.DrawGeometry(FarSnow, null, FarHills);
            DrawPine(ctx, 446, 620, 0.62);
            DrawPine(ctx, 496, 624, 0.42);
            DrawPine(ctx, 806, 618, 0.46);
            DrawPine(ctx, 856, 612, 0.66);
            ctx.DrawGeometry(NearSnow, null, SnowBed);

            // Behind the characters, so the flakes don't blot out their faces
            foreach (var f in _flakes)
            {
                double y = (f.Y + t * f.Speed) % (H + 40) - 20;
                double x = f.X + Math.Sin(t * 0.7 + f.Phase) * f.Sway;
                ctx.DrawEllipse(Flake, null, new Point(x, y), f.R, f.R);
            }

            DrawSnowman(ctx, 148, 720, 1.0, 1, t, Red, Green);
            DrawPenguin(ctx, 322, 738, 0.95, t, 0, Green);
            DrawPenguin(ctx, 958, 738, 0.95, t, 2.1, Red);
            DrawSnowman(ctx, 1132, 720, 1.0, -1, t + 4.5, Green, Red);
        }

        if (IsNight) ctx.DrawRectangle(Veil, null, new Rect(0, 0, W, H));

        // Last, so no flake or veil makes the time harder to read
        using (ctx.PushTransform(Matrix.CreateTranslation(ShiftX, ShiftY)))
            DrawTimeAndDate(ctx, Now());

        // Dimmed here and not with Opacity, which would let overlapping shapes show through
        if (IsNight) ctx.DrawRectangle(NightDim, null, new Rect(0, 0, W, H));
    }

    private void DrawTimeAndDate(DrawingContext ctx, DateTime now)
    {
        const double height = 230, scale = height / 180, digitW = 100 * scale, gap = 38, colonW = 34, top = 84;
        int hour = now.Hour % 12 == 0 ? 12 : now.Hour % 12;
        int[] hourDigits = hour >= 10 ? [hour / 10, hour % 10] : [hour];

        var ampm = Text(now.Hour >= 12 ? "PM" : "AM", 50);
        double width = (hourDigits.Length + 2) * (digitW + gap) + colonW + gap + ampm.White.Width;
        double x = (W - width) / 2;

        foreach (int d in hourDigits) Digit(d);
        if (now.Millisecond < 500)
        {
            foreach (double y in new[] { top + height / 3, top + height * 2 / 3 })
            {
                ctx.DrawRectangle(TextShade, null, new Rect(x + colonW / 2 - 9, y - 9, 28, 28), 6, 6);
                ctx.DrawRectangle(White, null, new Rect(x + colonW / 2 - 14, y - 14, 28, 28), 6, 6);
            }
        }
        x += colonW + gap;
        Digit(now.Minute / 10);
        Digit(now.Minute % 10);
        DrawText(ctx, ampm, x, top + height - ampm.White.Height + 10);

        var day = Text(now.ToString("dddd", CultureInfo.CurrentCulture).ToUpper(), 66);
        var date = Text(now.ToString("MMMM d", CultureInfo.CurrentCulture).ToUpper(), 66);
        DrawText(ctx, day, (W - day.White.Width) / 2, 350);
        DrawText(ctx, date, (W - date.White.Width) / 2, 424);

        void Digit(int d)
        {
            foreach (var (brush, off) in new[] { (TextShade, 5.0), (White, 0.0) })
                using (ctx.PushTransform(Matrix.CreateScale(scale, scale) * Matrix.CreateTranslation(x + off, top + off)))
                    ctx.DrawGeometry(brush, null, Digits[d]);
            x += digitW + gap;
        }
    }

    private (FormattedText White, FormattedText Shade) Text(string s, double size)
    {
        return (Get(White, size), Get(TextShade, -size));   // the shade is kept under -size

        FormattedText Get(IBrush brush, double key)
        {
            if (_texts.TryGetValue((s, key), out var text)) return text;
            if (_texts.Count > 20) _texts.Clear();
            return _texts[(s, key)] = new FormattedText(s, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
                new Typeface("Inter", FontStyle.Normal, FontWeight.ExtraBold), size, brush);
        }
    }

    private static void DrawText(DrawingContext ctx, (FormattedText White, FormattedText Shade) text, double x, double y)
    {
        ctx.DrawText(text.Shade, new Point(x + 3, y + 3));
        ctx.DrawText(text.White, new Point(x, y));
    }

    private static void DrawPine(DrawingContext ctx, double x, double y, double s)
    {
        using var _ = ctx.PushTransform(Matrix.CreateScale(s, s) * Matrix.CreateTranslation(x, y));
        ctx.DrawRectangle(Wood, null, new Rect(-6, -2, 12, 18));
        ctx.DrawGeometry(TreeGreen, null, Pine);
        ctx.DrawGeometry(White, null, PineSnow);
    }

    /// <summary>A snowman standing at (x, y), looking towards <paramref name="dir"/> (1 = right).
    /// Every nine seconds it waves the arm on its outer side.</summary>
    private static void DrawSnowman(DrawingContext ctx, double x, double y, double s, int dir, double t,
                                    IBrush hat, IBrush scarf)
    {
        using var _ = ctx.PushTransform(Matrix.CreateScale(s * dir, s) * Matrix.CreateTranslation(x, y));
        var arm = new Pen(Wood, 7, lineCap: PenLineCap.Round);
        var twig = new Pen(Wood, 5, lineCap: PenLineCap.Round);
        var outline = new Pen(SnowShade, 3);

        ctx.DrawEllipse(SnowShade, null, new Point(0, 4), 104, 16);

        double phase = t % 9;
        double wave = phase < 2.4 ? Math.Sin(phase * Math.PI / 2.4) * (0.5 + 0.35 * Math.Sin(phase * 11)) : 0;
        Arm(-52, -158, Math.PI + 0.35 + wave);
        Arm(52, -158, -0.3);

        ctx.DrawEllipse(White, outline, new Point(0, -66), 88, 70);
        ctx.DrawEllipse(White, outline, new Point(0, -160), 64, 55);
        ctx.DrawEllipse(White, outline, new Point(0, -243), 49, 46);

        foreach (double by in new[] { -168.0, -142, -100, -70 })
            ctx.DrawEllipse(Coal, null, new Point(6, by), 6, 6);

        // Scarf, with its tail hanging down
        using (ctx.PushTransform(Matrix.CreateRotation(-0.12) * Matrix.CreateTranslation(-26, -200)))
            ctx.DrawRectangle(scarf, null, new Rect(-11, 0, 24, 62), 5, 5);
        ctx.DrawRectangle(scarf, null, new Rect(-46, -211, 92, 22), 11, 11);

        // Face; it blinks now and then
        double eye = t % 5.3 < 0.16 ? 1 : 7;
        ctx.DrawEllipse(Coal, null, new Point(-8, -254), 6, eye);
        ctx.DrawEllipse(Coal, null, new Point(24, -254), 6, eye);
        ctx.DrawEllipse(Pink, null, new Point(-24, -236), 9, 6);
        for (int i = 0; i < 5; i++)
        {
            double a = 0.5 + i * 0.53;
            ctx.DrawEllipse(Coal, null, new Point(8 + Math.Cos(a) * 22, -236 + Math.Sin(a) * 17), 3, 3);
        }
        using (ctx.PushTransform(Matrix.CreateTranslation(9, -243)))
            ctx.DrawGeometry(Orange, null, Carrot);

        // Santa hat
        using (ctx.PushTransform(Matrix.CreateTranslation(0, -280)))
        {
            ctx.DrawGeometry(hat, null, HatCone);
            ctx.DrawRectangle(White, outline, new Rect(-44, -9, 88, 19), 9, 9);
            ctx.DrawEllipse(White, outline, new Point(45, -31), 11, 11);
        }

        void Arm(double ax, double ay, double angle)
        {
            using var __ = ctx.PushTransform(Matrix.CreateRotation(angle) * Matrix.CreateTranslation(ax, ay));
            ctx.DrawLine(arm, new Point(0, 0), new Point(66, 0));
            ctx.DrawLine(twig, new Point(48, 0), new Point(66, -14));
            ctx.DrawLine(twig, new Point(48, 0), new Point(64, 15));
        }
    }

    /// <summary>A penguin standing at (x, y): it rocks from foot to foot for a while, flippers
    /// out, then stands still and looks about.</summary>
    private static void DrawPenguin(DrawingContext ctx, double x, double y, double s, double t, double offset, IBrush scarf)
    {
        double phase = (t + offset) % 8;
        double lively = phase < 4 ? Math.Sin(phase * Math.PI / 4) : 0;
        double rock = Math.Sin(phase * Math.PI * 2) * 0.09 * lively;
        double look = lively > 0 ? 0 : Math.Sin((phase - 4) * Math.PI / 2) * 5;

        using var _ = ctx.PushTransform(Matrix.CreateScale(s, s) * Matrix.CreateTranslation(x, y));
        ctx.DrawEllipse(SnowShade, null, new Point(0, 3), 62, 10);
        ctx.DrawEllipse(Orange, null, new Point(-25, -4 - Math.Max(0, rock) * 90), 23, 9);
        ctx.DrawEllipse(Orange, null, new Point(25, -4 - Math.Max(0, -rock) * 90), 23, 9);

        using var __ = ctx.PushTransform(Matrix.CreateRotation(rock));
        foreach (int side in new[] { -1, 1 })
            using (ctx.PushTransform(Matrix.CreateRotation(-side * (0.22 + lively * 0.55)) * Matrix.CreateTranslation(side * 48, -104)))
                ctx.DrawEllipse(Feathers, null, new Point(0, 30), 13, 38);

        ctx.DrawEllipse(Feathers, null, new Point(0, -74), 58, 70);
        ctx.DrawEllipse(White, null, new Point(0, -64), 41, 56);
        ctx.DrawEllipse(Feathers, null, new Point(0, -152), 44, 41);
        ctx.DrawEllipse(White, null, new Point(-14 + look, -148), 19, 23);
        ctx.DrawEllipse(White, null, new Point(14 + look, -148), 19, 23);

        double eye = (t + offset) % 4.7 < 0.16 ? 1 : 6;
        ctx.DrawEllipse(Coal, null, new Point(-13 + look * 1.5, -154), 5, eye);
        ctx.DrawEllipse(Coal, null, new Point(13 + look * 1.5, -154), 5, eye);
        ctx.DrawEllipse(Pink, null, new Point(-25 + look, -139), 7, 5);
        ctx.DrawEllipse(Pink, null, new Point(25 + look, -139), 7, 5);
        using (ctx.PushTransform(Matrix.CreateTranslation(look * 1.5, -140)))
            ctx.DrawGeometry(Orange, null, Beak);

        ctx.DrawRectangle(scarf, null, new Rect(14, -112, 20, 46), 5, 5);
        ctx.DrawRectangle(scarf, null, new Rect(-43, -121, 86, 19), 9, 9);
    }

    private static Geometry Shape(string path) => StreamGeometry.Parse(path);

    private static Geometry DigitShape(int digit)
    {
        var geo = new StreamGeometry();
        using var g = geo.Open();
        for (int i = 0; i < 7; i++)
        {
            if (!SevenSegmentDigit.SegmentMap[digit][i]) continue;
            var pts = SevenSegmentDigit.SegmentPolygons[i];
            g.BeginFigure(pts[0], true);
            foreach (var p in pts.Skip(1)) g.LineTo(p);
            g.EndFigure(true);
        }
        return geo;
    }
}
