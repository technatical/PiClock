using System.Globalization;
using System.Text;

namespace PiClock.Logging;

/// <summary>
/// Writes every touch, and what the clock did with it, to logs/taps-YYYY-MM-DD.csv next to
/// the app (one file per day, kept for <see cref="KeepDays"/> days). Song starts and ends go
/// in too, so tapping can be lined up with what was on screen. Logging never throws: if the
/// file can't be written, the clock carries on.
/// </summary>
public sealed class TapLog
{
    private const int KeepDays = 30;
    private const string Header =
        "time,event,pointer,type,x,y,held_ms,moved_px,since_last_tap_ms,song_s,state,result";

    private readonly string _folder;
    private bool _broken;

    public TapLog(string folder)
    {
        _folder = folder;
        try
        {
            Directory.CreateDirectory(folder);
            PruneOld();
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"tap log: {ex.Message}; not logging taps");
            _broken = true;
        }
    }

    /// <summary>A finger (or the mouse) lifted, or a second finger landed.</summary>
    public void Touch(string evt, int pointer, string type, double x, double y, double heldMs,
                      double movedPx, double? sinceLastTapMs, double? songSeconds,
                      string state, string result) =>
        Write(evt, pointer.ToString(CultureInfo.InvariantCulture), type, N(x), N(y), N(heldMs),
              N(movedPx), N(sinceLastTapMs), N(songSeconds, "0.0"), state, result);

    /// <summary>Something that wasn't a touch: a song starting or ending.</summary>
    public void Event(string evt, string state, string result) =>
        Write(evt, "", "", "", "", "", "", "", "", state, result);

    private void Write(params string[] fields)
    {
        if (_broken) return;
        try
        {
            var now = DateTime.Now;
            var path = Path.Combine(_folder, $"taps-{now:yyyy-MM-dd}.csv");
            var line = new StringBuilder(now.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture));
            foreach (var f in fields) line.Append(',').Append(Csv(f));
            line.Append('\n');

            if (!File.Exists(path)) File.WriteAllText(path, Header + "\n");
            File.AppendAllText(path, line.ToString());
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"tap log: {ex.Message}; not logging taps");
            _broken = true;
        }
    }

    private void PruneOld()
    {
        var cutoff = DateTime.Now.AddDays(-KeepDays);
        foreach (var file in Directory.GetFiles(_folder, "taps-*.csv"))
            if (File.GetLastWriteTime(file) < cutoff) File.Delete(file);
    }

    private static string N(double? v, string format = "0") =>
        v is { } d ? d.ToString(format, CultureInfo.InvariantCulture) : "";

    private static string Csv(string s) =>
        s.IndexOfAny([',', '"', '\n']) >= 0 ? $"\"{s.Replace("\"", "\"\"")}\"" : s;
}
