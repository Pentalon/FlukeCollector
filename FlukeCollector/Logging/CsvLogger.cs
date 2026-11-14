using System.Diagnostics;
using System.Globalization;
using System.Text;
using FlukeCollector.Device;

namespace FlukeCollector.Logging;

/// <summary>One row of the CSV file, kept in memory for the plot.</summary>
/// <param name="Value">Null for rows without a reading (connection lost, overload).</param>
/// <param name="Function">Name as written to the file, e.g. DCV.</param>
/// <param name="Unit">Base unit of the value, e.g. V.</param>
internal readonly record struct LogRow(DateTime Timestamp, double? Value, string Function, string Unit, string Remark);

/// <summary>
/// Writes one row per interval to a CSV file. The display keeps running at
/// full speed; the logger only picks the current reading at each tick.
/// With several samples per trigger it picks the latest trigger and writes
/// one row for each of its samples.
/// Columns: timestamp;value;function;remark - semicolon and decimal comma,
/// so the file opens directly in a German Excel.
/// </summary>
internal sealed class CsvLogger
{
    public const string Header = "timestamp;value;function;remark";
    public const string RemarkConnectionLost = "connection lost";
    public const string RemarkReconnected = "reconnected";
    public const string RemarkNoReading = "no reading";
    public const string RemarkResumed = "resumed";
    public const string RemarkNotConnected = "not connected";
    public const string RemarkOverload = "overload";
    public const string RemarkUnderload = "underload";

    /// <summary>On the first reading an external trigger (or the TRIG key) started.</summary>
    public const string RemarkExtTrigger = "ext trigger";

    /// <summary>Debug line of the reading list when saved: followed by number and text of the error.</summary>
    public const string RemarkMeterError = "meter error";

    /// <summary>On every row while the zero function of the meter is on: the values are relative.</summary>
    public const string RemarkZeroOn = ReadingFormatter.RemarkZero;

    private static readonly NumberFormatInfo DecimalComma = new() { NumberDecimalSeparator = "," };

    private readonly MeterSession _session;
    private readonly object _sync = new();
    // The readings of the latest trigger (one, or several samples).
    private IReadOnlyList<Reading>? _latest;
    private CancellationTokenSource? _stop;
    private Task? _loop;
    private string? _error;
    private volatile bool _running;
    private string _resumeRemark = RemarkReconnected;
    // "zero on", "db on" or "dbm on" while the math function of the meter changes what the values are.
    private string _mathRemark = string.Empty;

    // "unit F" or "unit K" while temperatures are not logged in degrees C, otherwise empty.
    private string _unitRemark = string.Empty;
    private readonly List<LogRow> _rows = new();
    private int _sessionId;

    public CsvLogger(MeterSession session)
    {
        _session = session;
        _session.BlockReceived += OnBlockReceived;
        _session.StateChanged += OnStateChanged;
    }

    /// <summary>A row was written or the logging ended. Raised on a background thread.</summary>
    public event Action? Changed;

    public bool IsRunning => _running;

    /// <summary>File of the running or of the last logging.</summary>
    public string? FilePath { get; private set; }

    /// <summary>Changes with every start. Tells the plot that a new file began.</summary>
    public int SessionId => Volatile.Read(ref _sessionId);

    /// <summary>Rows of the current file from the given index on (copy).</summary>
    public IReadOnlyList<LogRow> GetRowsFrom(int index)
    {
        lock (_rows)
        {
            return index >= _rows.Count ? Array.Empty<LogRow>() : _rows.GetRange(index, _rows.Count - index);
        }
    }

    /// <summary>Rows written to the current file, without the header.</summary>
    public int RowCount { get; private set; }

    public TimeSpan Interval { get; private set; }

    /// <summary>File name for a logging started at the given time, e.g. 20261110-135030.csv.</summary>
    public static string FileNameFor(DateTime start) =>
        start.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + ".csv";

    /// <summary>
    /// Starts a new file in the folder. The folder is created when missing.
    /// Throws IOException or UnauthorizedAccessException when that fails.
    /// </summary>
    public void Start(string folder, TimeSpan interval)
    {
        if (IsRunning)
        {
            return;
        }

        Directory.CreateDirectory(folder);
        string path = Path.Combine(folder, FileNameFor(DateTime.Now));

        // FileShare.Read: the file can be opened in a viewer while logging runs.
        var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read);
        var writer = new StreamWriter(stream, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
        writer.WriteLine(Header);
        writer.Flush();

        lock (_rows)
        {
            _rows.Clear();
        }

        Interlocked.Increment(ref _sessionId);
        FilePath = path;
        RowCount = 0;
        Interval = interval;
        _error = null;
        _mathRemark = string.Empty;
        _unitRemark = string.Empty;
        _stop = new CancellationTokenSource();
        CancellationToken ct = _stop.Token;
        _running = true;
        _loop = Task.Run(() => RunAsync(writer, interval, ct));
    }

    public async Task StopAsync()
    {
        Task? loop = _loop;
        if (loop is null)
        {
            return;
        }

        _stop?.Cancel();
        await loop.ConfigureAwait(false);
        _stop?.Dispose();
        _stop = null;
        _loop = null;
    }

    /// <summary>Returns the error that ended the logging, once.</summary>
    public string? TakeError() => Interlocked.Exchange(ref _error, null);

    private void OnBlockReceived(IReadOnlyList<Reading> block)
    {
        lock (_sync)
        {
            _latest = block;
        }
    }

    private void OnStateChanged(MeterState state, string? text)
    {
        if (state != MeterState.Connected)
        {
            // A reading from before the interruption must not be logged afterwards.
            lock (_sync)
            {
                _latest = null;
            }
        }
    }

    private async Task RunAsync(StreamWriter writer, TimeSpan interval, CancellationToken ct)
    {
        var clock = Stopwatch.StartNew();
        long tick = 0;
        DateTime lastLogged = DateTime.MinValue;
        string function = string.Empty;
        string unit = string.Empty;
        bool interrupted = false;

        try
        {
            while (true)
            {
                WriteRow(writer, ref lastLogged, ref function, ref unit, ref interrupted);

                // Drift-free schedule: tick n is due at n * interval after the start.
                tick++;
                TimeSpan wait = interval * tick - clock.Elapsed;
                if (wait < TimeSpan.Zero)
                {
                    // Late (e.g. PC was asleep): continue with the next tick in the future.
                    tick = (long)(clock.Elapsed / interval) + 1;
                    wait = interval * tick - clock.Elapsed;
                }

                await Task.Delay(wait, ct).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException)
        {
            // Stop requested.
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _error = ex.Message;
        }
        finally
        {
            try
            {
                writer.Dispose();
            }
            catch (IOException)
            {
                // Disk problem while closing. The rows written so far were flushed.
            }

            _running = false;
            Changed?.Invoke();
        }
    }

    private void WriteRow(StreamWriter writer, ref DateTime lastLogged, ref string function, ref string unit, ref bool interrupted)
    {
        MeterState state = _session.State;
        IReadOnlyList<Reading>? latest;
        lock (_sync)
        {
            latest = _latest;
        }

        var rows = new List<LogRow>();
        if (state != MeterState.Connected)
        {
            string remark = state switch
            {
                MeterState.Disconnected => RemarkNotConnected,
                MeterState.NoReading => RemarkNoReading,
                _ => RemarkConnectionLost,
            };

            // After a real interruption of the connection the first row says
            // "reconnected", after missing readings only "resumed".
            if (!interrupted || state != MeterState.NoReading)
            {
                _resumeRemark = state == MeterState.NoReading ? RemarkResumed : RemarkReconnected;
            }

            rows.Add(new LogRow(DateTime.Now, null, function, unit, remark));
            interrupted = true;
        }
        else if (latest is { Count: > 0 } block && block[block.Count - 1].Timestamp > lastLogged)
        {
            Reading first = block[0];
            function = ReadingFormatter.FunctionName(first.Function);
            unit = ReadingFormatter.BaseUnit(first);
            lastLogged = block[block.Count - 1].Timestamp;

            _mathRemark = ReadingFormatter.MathRemark(first);
            _unitRemark = !MeterFunctions.IsTemperature(first.Function) ? string.Empty : first.TempUnit switch
            {
                'F' => ReadingFormatter.RemarkUnitF,
                'K' => ReadingFormatter.RemarkUnitK,
                _ => string.Empty,
            };

            // One row per sample. The note about the end of an interruption
            // belongs to the first of them.
            foreach (Reading reading in block)
            {
                string remark = interrupted ? _resumeRemark : string.Empty;
                interrupted = false;
                if (reading.Triggered)
                {
                    remark = remark.Length == 0 ? RemarkExtTrigger : remark + ", " + RemarkExtTrigger;
                }

                if (!reading.HasValue)
                {
                    string mark = reading.IsOverload ? RemarkOverload : RemarkUnderload;
                    remark = remark.Length == 0 ? mark : remark + ", " + mark;
                    rows.Add(new LogRow(reading.Timestamp, null, function, unit, remark));
                }
                else
                {
                    rows.Add(new LogRow(reading.Timestamp, reading.Value, function, unit, remark));
                }
            }
        }
        else
        {
            // Connected, but no new reading since the last row: the measurement
            // takes longer than the interval, or the meter waits for a trigger.
            // No row for this tick.
            return;
        }

        for (int i = 0; i < rows.Count; i++)
        {
            LogRow row = rows[i];

            // Noted on every row, so it cannot be overlooked in a long file. Rows
            // without a value carry the state of the last reading.
            if (_mathRemark.Length > 0)
            {
                row = row with { Remark = row.Remark.Length == 0 ? _mathRemark : row.Remark + ", " + _mathRemark };
            }

            // The file has no column for the unit: a temperature that is not in
            // degrees C is marked on every row.
            if (_unitRemark.Length > 0)
            {
                row = row with { Remark = row.Remark.Length == 0 ? _unitRemark : row.Remark + ", " + _unitRemark };
            }

            rows[i] = row;
            writer.WriteLine(FormatRow(row.Timestamp, row.Value, row.Function, row.Remark));
        }

        writer.Flush(); // nothing is lost when the program is aborted
        lock (_rows)
        {
            _rows.AddRange(rows);
        }

        RowCount += rows.Count;
        Changed?.Invoke();
    }

    internal static string FormatRow(DateTime timestamp, double? value, string function, string remark)
    {
        string time = timestamp.ToString("yyyy-MM-ddTHH:mm:ss.fff", CultureInfo.InvariantCulture);
        string number = value is { } v ? v.ToString("G9", DecimalComma) : string.Empty;
        return $"{time};{number};{function};{remark}";
    }
}
