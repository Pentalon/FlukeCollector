using FlukeCollector.Logging;

namespace FlukeCollector.Plotting;

/// <summary>
/// One curve of the Analyze window. There are four channels, CH1 to CH4, in
/// one plot with a common Y axis. CH1 is the channel of the logging; a saved
/// CSV file can be loaded into any channel. The time of a channel counts from
/// its first row, so every curve starts at 0 and curves recorded at different
/// times lie on top of each other.
/// This class holds the data only. Drawing is done by the window.
/// </summary>
internal sealed class PlotChannel
{
    /// <summary>A run of consecutive readings. Rows without a value start a new one, which shows as a gap.</summary>
    internal sealed class Run
    {
        /// <summary>Seconds since the start of the channel, without the offset.</summary>
        public readonly List<double> Seconds = new();

        public readonly List<double> Values = new();

        /// <summary>The line drawn for this run. Owned by the window; null until drawn.</summary>
        public object? Line;

        /// <summary>The run received points since it was drawn.</summary>
        public bool Dirty;
    }

    /// <summary>Number of channels.</summary>
    public const int Count = 4;

    private readonly List<Run> _runs = new();
    private readonly List<double> _times = new();
    private readonly List<LogRow> _rows = new();
    private bool _gap = true;

    public PlotChannel(int index) => Index = index;

    /// <summary>0 for CH1 .. 3 for CH4.</summary>
    public int Index { get; }

    public string Name => $"CH{Index + 1}";

    /// <summary>Name of the file the data comes from. Empty while the channel holds nothing.</summary>
    public string Source { get; set; } = string.Empty;

    /// <summary>Lines of the file that could not be read.</summary>
    public int Skipped { get; set; }

    /// <summary>
    /// Shift of the curve along the time axis in seconds, to lay events of
    /// two recordings on top of each other. Positive moves it to the right.
    /// </summary>
    public double Offset { get; set; }

    /// <summary>False while the curve is hidden. The channel keeps its data.</summary>
    public bool Visible { get; set; } = true;

    /// <summary>Time of the first row: the zero of the time axis for this channel.</summary>
    public DateTime? Start { get; private set; }

    public IReadOnlyList<Run> Runs => _runs;

    /// <summary>Function and base unit of the readings, e.g. DCV and V. Empty while there are none.</summary>
    public string Function { get; private set; } = string.Empty;

    public string Unit { get; private set; } = string.Empty;

    /// <summary>Range of the readings.</summary>
    public double MinY { get; private set; } = double.PositiveInfinity;

    public double MaxY { get; private set; } = double.NegativeInfinity;

    /// <summary>Number of rows that carry a value.</summary>
    public int PointCount => _times.Count;

    public bool HasData => _times.Count > 0;

    /// <summary>Seconds from the first row to the last reading. 0 while the channel is empty.</summary>
    public double Duration => _times.Count == 0 ? 0 : _times[^1];

    // Interval found last, and the number of readings it was taken from.
    private double _interval;
    private int _intervalCount;

    /// <summary>
    /// Usual time between two readings in seconds: the median of all the
    /// distances, so a few gaps or late readings do not change it. 0 while
    /// the channel has fewer than two readings.
    /// </summary>
    public double Interval
    {
        get
        {
            // Taken again when readings were added. A running logging adds
            // them one at a time: then every twentieth part is enough, the
            // interval of a recording does not move.
            int count = _times.Count;
            if (count != _intervalCount
                && (count < 200 || count < _intervalCount || count - _intervalCount >= _intervalCount / 20))
            {
                _interval = MedianDistance(_times);
                _intervalCount = count;
            }

            return _interval;
        }
    }

    private static double MedianDistance(List<double> times)
    {
        if (times.Count < 2)
        {
            return 0;
        }

        var distances = new double[times.Count - 1];
        for (int i = 0; i < distances.Length; i++)
        {
            distances[i] = times[i + 1] - times[i];
        }

        Array.Sort(distances);
        int middle = distances.Length / 2;
        return distances.Length % 2 == 1 ? distances[middle] : (distances[middle - 1] + distances[middle]) / 2;
    }

    /// <summary>
    /// Step for setting the offset exactly: the interval of the channel.
    /// 1 when the channel has fewer than two readings.
    /// </summary>
    public double Step => Interval >= 0.01 ? Interval : 1;

    /// <summary>What the channel measures, for messages: DCV [V].</summary>
    public string Quantity => QuantityOf(Function, Unit);

    public static string QuantityOf(string function, string unit) =>
        unit.Length > 0 ? $"{function} [{unit}]" : function;

    /// <summary>Seconds since the start of the channel of the point with this number, without the offset.</summary>
    public double SecondsAt(int point) => _times[point];

    public LogRow RowAt(int point) => _rows[point];

    /// <summary>
    /// Marks all runs for drawing again, after the offset changed.
    /// </summary>
    public void Touch()
    {
        foreach (Run run in _runs)
        {
            run.Dirty = true;
        }
    }

    /// <summary>
    /// Empties the channel. The lines of its runs have to be taken out of the
    /// plot before, see <see cref="Runs"/>. The offset goes back to 0 and the
    /// channel is visible again: both were set for the recording that is leaving.
    /// </summary>
    public void Clear()
    {
        Offset = 0;
        Visible = true;
        _runs.Clear();
        _times.Clear();
        _rows.Clear();
        _gap = true;
        _interval = 0;
        _intervalCount = 0;
        Source = string.Empty;
        Skipped = 0;
        Start = null;
        Function = string.Empty;
        Unit = string.Empty;
        MinY = double.PositiveInfinity;
        MaxY = double.NegativeInfinity;
    }

    /// <summary>Appends rows in time order. Runs that received points are marked dirty.</summary>
    public void Add(IReadOnlyList<LogRow> rows)
    {
        foreach (LogRow row in rows)
        {
            // The first row sets the zero, also when it carries no value.
            Start ??= row.Timestamp;

            if (row.Value is not { } value)
            {
                _gap = true; // connection lost or overload: break the line here
                continue;
            }

            if (_gap || _runs.Count == 0)
            {
                _runs.Add(new Run());
                _gap = false;
            }

            double seconds = (row.Timestamp - Start.Value).TotalSeconds;
            Run run = _runs[^1];
            run.Seconds.Add(seconds);
            run.Values.Add(value);
            run.Dirty = true;
            _times.Add(seconds);
            _rows.Add(row);
            MinY = Math.Min(MinY, value);
            MaxY = Math.Max(MaxY, value);
            Function = row.Function;
            Unit = row.Unit;
        }
    }

    /// <summary>
    /// Number of the point nearest in time to a position on the time axis
    /// (seconds since start, with the offset). -1 when the channel is empty.
    /// </summary>
    public int Nearest(double axisSeconds)
    {
        if (_times.Count == 0)
        {
            return -1;
        }

        double seconds = axisSeconds - Offset;
        int index = _times.BinarySearch(seconds);
        if (index >= 0)
        {
            return index;
        }

        index = ~index; // first point later than the position
        if (index >= _times.Count)
        {
            return _times.Count - 1;
        }

        if (index > 0 && seconds - _times[index - 1] < _times[index] - seconds)
        {
            index--;
        }

        return index;
    }

    /// <summary>
    /// The first of the other channels that holds readings of another
    /// quantity than the given one. Null when all agree: only readings of
    /// the same quantity share a Y axis.
    /// </summary>
    public static PlotChannel? FirstOther(IEnumerable<PlotChannel> channels, PlotChannel except, string function, string unit)
    {
        foreach (PlotChannel channel in channels)
        {
            if (channel != except && channel.HasData && (channel.Function != function || channel.Unit != unit))
            {
                return channel;
            }
        }

        return null;
    }
}
