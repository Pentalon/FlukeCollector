using System.Globalization;

namespace FlukeCollector.Plotting;

/// <summary>
/// Time axis of the Analyze window: time since the start of a recording.
/// The plot library has a ready axis for dates that picks sensible steps
/// (seconds, minutes, hours). It is used here with a fixed day as zero, and
/// its labels are written as elapsed time instead of a time of day.
/// </summary>
internal static class PlotTime
{
    /// <summary>The zero of the time axis as a date. Midnight, so the steps of the axis fall on round times.</summary>
    public static readonly DateTime Epoch = new(2000, 1, 1);

    // The axis counts in days (OLE automation date). Plain arithmetic: a
    // position far outside any date, as can happen when zooming far out,
    // must not raise an error.
    private static readonly double EpochDays = Epoch.ToOADate();

    /// <summary>Position on the axis for a number of seconds since the start.</summary>
    public static double ToAxis(double seconds) => EpochDays + seconds / 86400d;

    /// <summary>Seconds since the start for a position on the axis.</summary>
    public static double FromAxis(double position) => (position - EpochDays) * 86400d;

    /// <summary>Seconds since the start for a date of the axis.</summary>
    public static double Seconds(DateTime axisTime) => (axisTime - Epoch).TotalSeconds;

    /// <summary>
    /// Time between two readings as text: 0.25 s, 2 s, 90 s, 5 min, 1 h.
    /// Minutes and hours only when they come out whole.
    /// </summary>
    public static string FormatInterval(double seconds)
    {
        double rounded = Math.Round(seconds, 2, MidpointRounding.AwayFromZero);
        (double value, string unit) = rounded switch
        {
            >= 3600 when rounded % 3600 == 0 => (rounded / 3600, "h"),
            >= 60 when rounded % 60 == 0 => (rounded / 60, "min"),
            _ => (rounded, "s"),
        };
        return string.Create(CultureInfo.InvariantCulture, $"{value:0.##} {unit}");
    }

    /// <summary>
    /// Elapsed time as text: 0:00:05, 1:23:45, 2d 03:00:00, with a minus sign
    /// before the start. With fractions: 0:00:05.25.
    /// </summary>
    public static string Format(double seconds, bool fractions)
    {
        string sign = seconds < 0 ? "-" : string.Empty;

        // Rounded first, so that 59.999 s does not show as 0:00:60.
        double rounded = Math.Round(Math.Abs(seconds), fractions ? 2 : 0, MidpointRounding.AwayFromZero);
        long whole = (long)Math.Floor(rounded);
        long days = whole / 86400;
        long hours = whole % 86400 / 3600;
        long minutes = whole % 3600 / 60;
        long secs = whole % 60;

        string text = days > 0
            ? string.Create(CultureInfo.InvariantCulture, $"{days}d {hours:00}:{minutes:00}:{secs:00}")
            : string.Create(CultureInfo.InvariantCulture, $"{hours}:{minutes:00}:{secs:00}");
        if (fractions)
        {
            int hundredths = (int)Math.Round((rounded - whole) * 100, MidpointRounding.AwayFromZero);
            text += string.Create(CultureInfo.InvariantCulture, $".{Math.Min(hundredths, 99):00}");
        }

        // No "-0:00:00" for a time that rounds to zero.
        return rounded == 0 ? text : sign + text;
    }
}
