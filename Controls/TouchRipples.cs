using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;

namespace PiClock.Controls;

/// <summary>
/// Draws a colored ripple wherever a finger lands, the moment it lands, whether or not the
/// touch ends up doing anything. Every touch gets the next rainbow color, so mashing the
/// screen paints it with rings instead of seeming to do nothing. A <see cref="Burst"/> is a
/// bigger ring for a touch that did something (picked a song, ended one).
/// The control only draws; the window passes the touches in.
/// </summary>
public class TouchRipples : Control
{
    private static readonly Color[] Rainbow =
        new[] { "#FF3B30", "#FF9500", "#FFD60A", "#34C759", "#0A84FF", "#5856D6", "#AF52DE" }
            .Select(Color.Parse).ToArray();

    /// <summary>Lifetimes, and the most ripples alive at once (keeps the Pi's frame time flat).</summary>
    private const double TouchSeconds = 0.55, BurstSeconds = 0.7;
    private const int MaxRipples = 16;

    private readonly record struct Ripple(Point At, double Born, Color Color, bool IsBurst);

    private readonly List<Ripple> _ripples = new();
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly DispatcherTimer _timer;
    private int _nextColor;

    public TouchRipples()
    {
        IsHitTestVisible = false;
        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(16) };
        _timer.Tick += (_, _) =>
        {
            double now = _clock.Elapsed.TotalSeconds;
            _ripples.RemoveAll(r => now - r.Born > (r.IsBurst ? BurstSeconds : TouchSeconds));
            if (_ripples.Count == 0) _timer.Stop();
            InvalidateVisual();
        };
    }

    /// <summary>A finger came down at <paramref name="p"/> (window coordinates).</summary>
    public void Touch(Point p) => Add(p, false);

    /// <summary>A touch that did something: a larger, slower ring.</summary>
    public void Burst(Point p) => Add(p, true);

    private void Add(Point p, bool burst)
    {
        if (_ripples.Count >= MaxRipples) _ripples.RemoveAt(0);
        var color = Rainbow[_nextColor++ % Rainbow.Length];
        _ripples.Add(new Ripple(p, _clock.Elapsed.TotalSeconds, color, burst));
        if (!_timer.IsEnabled) _timer.Start();
        InvalidateVisual();
    }

    public override void Render(DrawingContext ctx)
    {
        if (_ripples.Count == 0) return;
        double now = _clock.Elapsed.TotalSeconds;
        double unit = Math.Min(Bounds.Width, Bounds.Height);
        if (unit <= 0) return;

        foreach (var r in _ripples)
        {
            double life = r.IsBurst ? BurstSeconds : TouchSeconds;
            double t = Math.Clamp((now - r.Born) / life, 0, 1);
            double grow = 1 - Math.Pow(1 - t, 3);                  // ease-out: quick pop, slow finish
            double fade = 1 - t;
            double maxR = unit * (r.IsBurst ? 0.22 : 0.11);
            double radius = maxR * (0.25 + 0.75 * grow);

            // Soft glow under the finger, then the ring that spreads out from it
            var glow = new SolidColorBrush(r.Color, 0.35 * fade * fade);
            ctx.DrawEllipse(glow, null, r.At, radius * 0.8, radius * 0.8);

            double width = unit * (r.IsBurst ? 0.018 : 0.012) * (0.4 + 0.6 * fade);
            var ring = new Pen(new SolidColorBrush(r.Color, 0.9 * fade), width);
            ctx.DrawEllipse(null, ring, r.At, radius, radius);
        }
    }
}
