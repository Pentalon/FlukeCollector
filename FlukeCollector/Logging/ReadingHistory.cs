using FlukeCollector.Device;

namespace FlukeCollector.Logging;

/// <summary>One line of the reading list: time, value with unit, remark.</summary>
/// <param name="Value">Empty for lines without a value (interruption, overload, underload).</param>
/// <param name="Remark">Same wording as the remark column of the CSV file.</param>
/// <param name="Number">The value in the base unit as the meter reported it, for saving. Null for lines without a value.</param>
/// <param name="Function">Name of the function as written to a CSV file, e.g. DCV.</param>
/// <param name="Debug">A debug line: the remark is an entry of the error queue of the meter, e.g. -113 Undefined header.</param>
/// <param name="Continued">This line carries on the text of the line above, which was too long for one line. Not saved.</param>
/// <param name="Full">First line of a text spread over several lines: the whole text, for saving.</param>
internal readonly record struct HistoryRow(DateTime Time, string Value, string Remark, double? Number = null, string Function = "", bool Debug = false, bool Continued = false, string Full = "");

/// <summary>
/// The last readings for the list in the main window, independent of the
/// logging: every reading the program receives, with the remarks the CSV
/// file would carry. Holds a limited number of lines; the oldest drop out.
/// Not thread-safe: used from the UI thread only.
/// </summary>
internal sealed class ReadingHistory
{
    public const int DefaultCapacity = 500;
    public const int MinCapacity = 100;
    public const int MaxCapacity = 10000;

    /// <summary>Characters the list shows after the time in a line without value.</summary>
    public const int TextChars = 23;

    // Ring buffer: the oldest line is at _start.
    private HistoryRow[] _rows;
    private int _start;

    // The connection or the measurement is interrupted. The first reading
    // afterwards carries _resumeRemark.
    private bool _interrupted;
    private string _resumeRemark = CsvLogger.RemarkReconnected;

    // Remark of the interruption line written last, so it is not repeated
    // with every retry.
    private string _lastEvent = string.Empty;

    // Function of the last reading, for lines without a value.
    private string _function = string.Empty;

    public ReadingHistory(int capacity)
    {
        _rows = new HistoryRow[Math.Clamp(capacity, MinCapacity, MaxCapacity)];
    }

    /// <summary>A line was added. The argument is the number of lines that dropped out at the old end (0 or 1).</summary>
    public event Action<int>? Added;

    /// <summary>The list was shortened or emptied as a whole.</summary>
    public event Action? Reset;

    public int Count { get; private set; }

    /// <summary>Line by age: 0 is the oldest.</summary>
    public HistoryRow this[int index] => _rows[(_start + index) % _rows.Length];

    /// <summary>Number of lines kept. A smaller number drops the oldest lines.</summary>
    public int Capacity
    {
        get => _rows.Length;
        set
        {
            int capacity = Math.Clamp(value, MinCapacity, MaxCapacity);
            if (capacity == _rows.Length)
            {
                return;
            }

            int keep = Math.Min(Count, capacity);
            var rows = new HistoryRow[capacity];
            for (int i = 0; i < keep; i++)
            {
                rows[i] = this[Count - keep + i];
            }

            _rows = rows;
            _start = 0;
            Count = keep;
            Reset?.Invoke();
        }
    }

    /// <summary>A reading arrived.</summary>
    public void Add(Reading reading)
    {
        string remark = _interrupted ? _resumeRemark : string.Empty;
        _interrupted = false;
        _lastEvent = string.Empty;

        if (reading.Triggered)
        {
            remark = Join(remark, CsvLogger.RemarkExtTrigger);
        }

        string value = string.Empty;
        if (!reading.HasValue)
        {
            remark = Join(remark, reading.IsOverload ? CsvLogger.RemarkOverload : CsvLogger.RemarkUnderload);
        }
        else
        {
            (string number, string unit) = ReadingFormatter.Format(reading);
            value = unit.Length > 0 ? $"{number} {ShortUnit(unit)}" : number;
        }

        if (ReadingFormatter.MathRemark(reading) is { Length: > 0 } math)
        {
            remark = Join(remark, math);
        }

        if (MeterFunctions.IsTemperature(reading.Function) && reading.TempUnit is 'F' or 'K')
        {
            remark = Join(remark, reading.TempUnit == 'F' ? ReadingFormatter.RemarkUnitF : ReadingFormatter.RemarkUnitK);
        }

        _function = ReadingFormatter.FunctionName(reading.Function);
        Append(new HistoryRow(reading.Timestamp, value, remark, reading.HasValue ? reading.Value : null, _function));
    }

    /// <summary>
    /// Debug: the meter reported an error after a command. Gives a line of
    /// its own without value, e.g. -113 Undefined header.
    /// </summary>
    public void AddDebug(DateTime time, string error)
    {
        string text = error.Replace(';', ',');
        List<string> lines = Wrap(text, TextChars);
        Append(new HistoryRow(time, string.Empty, lines[0], null, _function, Debug: true, Full: text));
        for (int i = 1; i < lines.Count; i++)
        {
            Append(new HistoryRow(time, string.Empty, lines[i], null, _function, Debug: true, Continued: true));
        }
    }

    /// <summary>Breaks a text into lines of at most width characters, at a blank where there is one.</summary>
    internal static List<string> Wrap(string text, int width)
    {
        var lines = new List<string>();
        string rest = text.Trim();
        while (rest.Length > width)
        {
            int cut = rest.LastIndexOf(' ', width); // a blank right after the last character still fits
            if (cut <= 0)
            {
                cut = width; // one long word: cut it
            }

            lines.Add(rest[..cut].TrimEnd());
            rest = rest[cut..].TrimStart();
        }

        if (rest.Length > 0 || lines.Count == 0)
        {
            lines.Add(rest);
        }

        return lines;
    }

    /// <summary>Empties the list.</summary>
    public void Clear()
    {
        _start = 0;
        Count = 0;
        Reset?.Invoke();
    }

    /// <summary>
    /// Writes the list to a file in the format of the logging files
    /// (timestamp;value;function;remark), so it can be opened like one.
    /// Throws IOException or UnauthorizedAccessException when that fails.
    /// </summary>
    public void Save(string path)
    {
        using var writer = new StreamWriter(path, append: false, new System.Text.UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
        writer.WriteLine(CsvLogger.Header);
        for (int i = 0; i < Count; i++)
        {
            HistoryRow row = this[i];
            if (row.Continued)
            {
                continue; // its text is saved with the first line
            }

            string remark = row.Debug ? $"{CsvLogger.RemarkMeterError} {row.Full}" : row.Remark;
            writer.WriteLine(CsvLogger.FormatRow(row.Time, row.Number, row.Function, remark));
        }
    }

    /// <summary>
    /// The state of the connection changed. An interruption gives one line
    /// without value; it is not repeated while the same interruption lasts.
    /// </summary>
    public void AddState(MeterState state, DateTime time)
    {
        string? remark = state switch
        {
            MeterState.NoReading => CsvLogger.RemarkNoReading,
            MeterState.ConnectionLost or MeterState.NoConnection => CsvLogger.RemarkConnectionLost,
            MeterState.Disconnected => Count > 0 ? CsvLogger.RemarkNotConnected : null, // not before the first connection
            _ => null,
        };
        if (remark is null)
        {
            return;
        }

        // Like the CSV file: after a real interruption of the connection the
        // first reading says "reconnected", after missing readings only "resumed".
        if (!_interrupted || state != MeterState.NoReading)
        {
            _resumeRemark = state == MeterState.NoReading ? CsvLogger.RemarkResumed : CsvLogger.RemarkReconnected;
        }

        _interrupted = true;
        if (remark == _lastEvent)
        {
            return;
        }

        _lastEvent = remark;
        Append(new HistoryRow(time, string.Empty, remark, null, _function));
    }

    private void Append(HistoryRow row)
    {
        int dropped = 0;
        if (Count == _rows.Length)
        {
            _rows[_start] = row;
            _start = (_start + 1) % _rows.Length;
            dropped = 1;
        }
        else
        {
            _rows[(_start + Count) % _rows.Length] = row;
            Count++;
        }

        Added?.Invoke(dropped);
    }

    private static string Join(string remark, string more) =>
        remark.Length == 0 ? more : remark + ", " + more;

    /// <summary>"mV DC" becomes "mV": the list is narrow, and the function stands in the display.</summary>
    private static string ShortUnit(string unit) =>
        unit.EndsWith(" DC", StringComparison.Ordinal) || unit.EndsWith(" AC", StringComparison.Ordinal) ? unit[..^3] : unit;
}
