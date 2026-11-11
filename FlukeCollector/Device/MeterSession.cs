using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Net.Sockets;

namespace FlukeCollector.Device;

/// <summary>
/// Owns the connection to the meter. One background loop does everything on
/// the socket: connect, initialize, read continuously, send queued commands,
/// reconnect after a failure.
/// The events are raised on a background thread.
/// </summary>
internal sealed class MeterSession
{
    private static readonly TimeSpan ConnectTimeout = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan QueryTimeout = TimeSpan.FromSeconds(3);
    /// <summary>How long a measurement may take before it counts as failed.</summary>
    public TimeSpan ReadTimeout { get; set; } = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan ReleaseTimeout = TimeSpan.FromMilliseconds(1500);

    /// <summary>How long a stop waits for a running measurement before it aborts it.</summary>
    private static readonly TimeSpan GracefulStopTimeout = TimeSpan.FromSeconds(4);

    /// <summary>Upper limit of about 4 readings per second.</summary>
    private const int MinPeriodMs = 250;

    private const int RangePollMs = 1000;
    private static readonly TimeSpan RangeTimeout = TimeSpan.FromMilliseconds(1500);

    // Functions whose range query the meter did not answer.
    private readonly HashSet<string> _noRangeQuery = new();

    // Functions in which the meter did not answer the query for the zero state.
    private readonly HashSet<string> _noZeroQuery = new();

    private ScpiTrace? _trace;

    private readonly ConcurrentQueue<string> _commands = new();
    // Soft stop: finish the running measurement, then leave. Hard stop: abort socket I/O.
    private CancellationTokenSource? _softStop;
    private CancellationTokenSource? _hardStop;
    private Task? _loop;

    /// <summary>Pause between two connection attempts.</summary>
    public TimeSpan ReconnectDelay { get; set; } = TimeSpan.FromSeconds(3);

    /// <summary>
    /// File for the diagnostic trace of all commands and answers, or null for
    /// none. Takes effect at the next <see cref="Start"/>.
    /// </summary>
    public string? TracePath { get; set; }

    /// <summary>State changed. The text is the *IDN? answer (Connected) or the error message.</summary>
    public event Action<MeterState, string?>? StateChanged;

    public event Action<Reading>? ReadingReceived;

    public MeterState State { get; private set; } = MeterState.Disconnected;

    /// <summary>Answer to *IDN? while connected, otherwise null.</summary>
    public string? InstrumentId { get; private set; }

    /// <summary>True while the loop runs, also during reconnect attempts.</summary>
    public bool IsActive => _loop is { IsCompleted: false };

    public void Start(string host, int port)
    {
        if (IsActive)
        {
            return;
        }

        _trace = TracePath is null ? null : ScpiTrace.Create(TracePath);
        _softStop = new CancellationTokenSource();
        _hardStop = new CancellationTokenSource();
        CancellationToken soft = _softStop.Token;
        CancellationToken hard = _hardStop.Token;
        _loop = Task.Run(() => RunAsync(host, port, soft, hard));
    }

    /// <summary>Stops the loop, returns the meter to local operation and closes the socket.</summary>
    public async Task StopAsync()
    {
        Task? loop = _loop;
        if (loop is null)
        {
            return;
        }

        _softStop?.Cancel();
        Task finished = await Task.WhenAny(loop, Task.Delay(GracefulStopTimeout)).ConfigureAwait(false);
        if (finished != loop)
        {
            // A very slow measurement is still running. Abort it.
            _hardStop?.Cancel();
        }

        await loop.ConfigureAwait(false);
        _softStop?.Dispose();
        _hardStop?.Dispose();
        _softStop = null;
        _hardStop = null;
        _loop = null;
    }

    /// <summary>Queues a command without answer. It is sent between two readings.</summary>
    public void Enqueue(string command) => _commands.Enqueue(command);

    private async Task RunAsync(string host, int port, CancellationToken soft, CancellationToken hard)
    {
        bool everConnected = false;
        bool firstAttempt = true;
        try
        {
            while (!soft.IsCancellationRequested)
            {
                ScpiClient? client = null;
                try
                {
                    if (firstAttempt)
                    {
                        SetState(MeterState.Connecting, null);
                        firstAttempt = false;
                    }

                    client = await ScpiClient.ConnectAsync(host, port, ConnectTimeout, soft, _trace).ConfigureAwait(false);
                    string function = await InitializeAsync(client, hard).ConfigureAwait(false);
                    everConnected = true;
                    SetState(MeterState.Connected, InstrumentId);
                    await PollAsync(client, function, soft, hard).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (soft.IsCancellationRequested)
                {
                    // Stop requested.
                }
                catch (Exception ex) when (ex is IOException or SocketException or TimeoutException or FormatException)
                {
                    InstrumentId = null;
                    SetState(everConnected ? MeterState.ConnectionLost : MeterState.NoConnection, ex.Message);
                }
                finally
                {
                    if (client is not null)
                    {
                        if (soft.IsCancellationRequested)
                        {
                            // Give the front panel keys back.
                            await client.ReleaseAsync(ReleaseTimeout).ConfigureAwait(false);
                        }

                        client.Dispose();
                    }
                }

                try
                {
                    await Task.Delay(ReconnectDelay, soft).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    // Stop requested.
                }
            }
        }
        finally
        {
            InstrumentId = null;
            SetState(MeterState.Disconnected, null);
            _trace?.Dispose();
            _trace = null;
        }
    }

    /// <summary>Remote mode, identification, one reading per READ?. Returns the active function.</summary>
    private async Task<string> InitializeAsync(ScpiClient client, CancellationToken ct)
    {
        // Commands queued for an earlier connection are obsolete.
        _commands.Clear();
        _noRangeQuery.Clear();
        _noZeroQuery.Clear();

        // Over LAN the meter does not switch to remote by itself.
        // Without this, READ? fails with +550 "Command not allowed in local".
        await client.WriteAsync("SYST:REM", ct).ConfigureAwait(false);
        await client.WriteAsync("*CLS", ct).ConfigureAwait(false);
        InstrumentId = await client.QueryAsync("*IDN?", QueryTimeout, ct).ConfigureAwait(false);
        await ConfigureTriggerAsync(client, ct).ConfigureAwait(false);
        return await QueryFunctionAsync(client, ct).ConfigureAwait(false);
    }

    /// <summary>One reading per READ?, started immediately.</summary>
    private static async Task ConfigureTriggerAsync(ScpiClient client, CancellationToken ct)
    {
        await client.WriteAsync("TRIG:SOUR IMM", ct).ConfigureAwait(false);
        await client.WriteAsync("TRIG:COUN 1", ct).ConfigureAwait(false);
        await client.WriteAsync("SAMP:COUN 1", ct).ConfigureAwait(false);
    }

    // Asked after a measurement without answer. The answers go to the trace.
    private static readonly string[] DiagnosticQueries =
    {
        "TRIG:SOUR?", "TRIG:DEL?", "TRIG:COUN?", "SAMP:COUN?", "*STB?",
    };

    /// <summary>
    /// A measurement did not deliver a reading, while the meter may well be
    /// reachable. Records what the meter says about it, then brings commands
    /// and answers back in step and sets the trigger up again.
    /// Throws TimeoutException when the meter does not answer at all: then the
    /// connection really is gone.
    /// </summary>
    private async Task RecoverFromMissingReadingAsync(ScpiClient client, CancellationToken ct)
    {
        try
        {
            // Error queue first, *CLS in the resync would empty it.
            for (int i = 0; i < 5; i++)
            {
                string error = await client.QueryAsync("SYST:ERR?", RangeTimeout, ct).ConfigureAwait(false);
                if (error.TrimStart('+').StartsWith('0'))
                {
                    break;
                }
            }

            foreach (string query in DiagnosticQueries)
            {
                await client.QueryAsync(query, RangeTimeout, ct).ConfigureAwait(false);
            }
        }
        catch (TimeoutException)
        {
            // Diagnostics are a bonus. The resync decides whether the meter is there.
        }

        await client.ResyncAsync(QueryTimeout, ct).ConfigureAwait(false);
        await ConfigureTriggerAsync(client, ct).ConfigureAwait(false);
    }

    /// <summary>Reads continuously. Returns when a stop is requested, between two measurements.</summary>
    private async Task PollAsync(ScpiClient client, string function, CancellationToken soft, CancellationToken ct)
    {
        var clock = Stopwatch.StartNew();
        double range = double.NaN;
        bool autoRange = true;
        bool zero = false;
        long rangeCheckedAt = 0;
        bool refresh = true; // function and range have to be read from the meter

        while (!soft.IsCancellationRequested)
        {
            long started = clock.ElapsedMilliseconds;

            while (_commands.TryDequeue(out string? command))
            {
                await client.WriteAsync(command, ct).ConfigureAwait(false);
                refresh = true; // a command may have changed function or range
            }

            if (refresh)
            {
                function = await QueryFunctionAsync(client, ct).ConfigureAwait(false);
                zero = await QueryZeroAsync(client, function, ct).ConfigureAwait(false);
            }

            // With autoranging the meter changes the range by itself, so it is
            // asked again once per second.
            if (refresh || (autoRange && started - rangeCheckedAt >= RangePollMs))
            {
                (range, autoRange) = await QueryRangeAsync(client, function, ct).ConfigureAwait(false);
                rangeCheckedAt = started;
                refresh = false;
            }

            string answer;
            try
            {
                answer = await client.QueryAsync("READ?", ReadTimeout, ct).ConfigureAwait(false);
            }
            catch (TimeoutException ex)
            {
                // No reading, but that alone does not mean the connection is
                // lost: keep it and try the measurement again.
                SetState(MeterState.NoReading, ex.Message);
                await RecoverFromMissingReadingAsync(client, ct).ConfigureAwait(false);
                refresh = true;
                continue;
            }

            double value = double.Parse(answer, NumberStyles.Float, CultureInfo.InvariantCulture);
            if (State != MeterState.Connected)
            {
                SetState(MeterState.Connected, InstrumentId);
            }

            ReadingReceived?.Invoke(new Reading(DateTime.Now, value, function, range, autoRange, zero));

            int rest = MinPeriodMs - (int)(clock.ElapsedMilliseconds - started);
            if (rest > 0)
            {
                try
                {
                    await Task.Delay(rest, soft).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    return;
                }
            }
        }
    }

    /// <summary>
    /// Range and autorange state of the active function. If the meter does not
    /// answer the query for a function, it is not asked again for it, and the
    /// display falls back to choosing the unit prefix by magnitude.
    /// </summary>
    private async Task<(double Range, bool Auto)> QueryRangeAsync(ScpiClient client, string function, CancellationToken ct)
    {
        string? prefix = MeterFunctions.RangePrefix(function);
        if (prefix is null || _noRangeQuery.Contains(function))
        {
            return (double.NaN, true);
        }

        try
        {
            string rangeText = await client.QueryAsync($"{prefix}:RANG?", RangeTimeout, ct).ConfigureAwait(false);
            string autoText = await client.QueryAsync($"{prefix}:RANG:AUTO?", RangeTimeout, ct).ConfigureAwait(false);
            double range = double.Parse(rangeText, NumberStyles.Float, CultureInfo.InvariantCulture);
            return (range, autoText.Trim() is "1" or "ON");
        }
        catch (Exception ex) when (ex is TimeoutException or FormatException)
        {
            _noRangeQuery.Add(function);
            await client.ResyncAsync(QueryTimeout, ct).ConfigureAwait(false);
            return (double.NaN, true);
        }
    }

    /// <summary>
    /// True when the zero (null) function of the meter is on. Asked after every
    /// command, because changing the function may switch it off.
    /// </summary>
    private async Task<bool> QueryZeroAsync(ScpiClient client, string function, CancellationToken ct)
    {
        if (_noZeroQuery.Contains(function))
        {
            return false;
        }

        try
        {
            string state = await client.QueryAsync("CALC:STAT?", RangeTimeout, ct).ConfigureAwait(false);
            if (state.Trim() is not ("1" or "ON"))
            {
                return false;
            }

            // The math register may also hold dB, min/max or a limit test.
            string math = await client.QueryAsync("CALC:FUNC?", RangeTimeout, ct).ConfigureAwait(false);
            return math.Trim('"', ' ').StartsWith("NULL", StringComparison.OrdinalIgnoreCase);
        }
        catch (TimeoutException)
        {
            _noZeroQuery.Add(function);
            await client.ResyncAsync(QueryTimeout, ct).ConfigureAwait(false);
            return false;
        }
    }

    private static async Task<string> QueryFunctionAsync(ScpiClient client, CancellationToken ct)
    {
        // The answer is quoted, e.g. "VOLT".
        string answer = await client.QueryAsync("FUNC?", QueryTimeout, ct).ConfigureAwait(false);
        return answer.Trim('"', ' ').ToUpperInvariant();
    }

    private void SetState(MeterState state, string? text)
    {
        State = state;
        _trace?.Event($"state {state}{(text is null ? string.Empty : ": " + text)}");
        StateChanged?.Invoke(state, text);
    }
}
