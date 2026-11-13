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
    private static readonly TimeSpan GracefulStopTimeout = TimeSpan.FromSeconds(6);

    /// <summary>Upper limit of about 4 readings per second.</summary>
    private const int MinPeriodMs = 250;

    private const int RangePollMs = 1000;
    private static readonly TimeSpan RangeTimeout = TimeSpan.FromMilliseconds(1500);

    // Functions whose range query the meter did not answer.
    private readonly HashSet<string> _noRangeQuery = new();

    // Functions in which the meter did not answer the query for the zero state.
    private readonly HashSet<string> _noZeroQuery = new();

    // Functions in which the meter did not answer the query for the integration time.
    private readonly HashSet<string> _noNplcQuery = new();

    // The meter did not answer the query for the temperature unit.
    private bool _noTempUnitQuery;

    private ScpiTrace? _trace;

    // A measurement got no answer. Until a reading arrives the state stays
    // NoReading across the reconnects that restart the measurement.
    private bool _awaitingReading;

    private static readonly TimeSpan RetryReadingDelay = TimeSpan.FromMilliseconds(300);

    // A command for the meter. With Answer it is a query whose answer goes
    // back to the caller, without it a command that has no answer.
    private readonly record struct Pending(string Command, TaskCompletionSource<string?>? Answer);

    private readonly ConcurrentQueue<Pending> _commands = new();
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
        _awaitingReading = false;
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
    public void Enqueue(string command) => _commands.Enqueue(new Pending(command, null));

    /// <summary>
    /// Queues a query. It is sent between two readings. The result is the
    /// answer line, or null when the meter did not answer (it does not know
    /// the command) or the connection is not up.
    /// </summary>
    public Task<string?> QueryAsync(string command)
    {
        if (State != MeterState.Connected)
        {
            return Task.FromResult<string?>(null);
        }

        var answer = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        _commands.Enqueue(new Pending(command, answer));
        if (!IsActive)
        {
            DropPending(); // the loop ended in the meantime
        }

        return answer.Task;
    }

    /// <summary>Empties the queue. Waiting queries end without an answer.</summary>
    private void DropPending()
    {
        while (_commands.TryDequeue(out Pending pending))
        {
            pending.Answer?.TrySetResult(null);
        }
    }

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
                    if (!_awaitingReading)
                    {
                        SetState(MeterState.Connected, InstrumentId);
                    }

                    await PollAsync(client, function, soft, hard).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (soft.IsCancellationRequested)
                {
                    // Stop requested.
                }
                catch (MissingReadingException ex)
                {
                    // The meter answered everything except the measurement. With
                    // an open input and autoranging it waits for a valid reading
                    // and answers nothing else meanwhile. Closing the connection
                    // ends that measurement on the meter. The new connection
                    // shows whether the meter is still there: if so, the state
                    // stays NoReading until a reading arrives.
                    _awaitingReading = true;
                    SetState(MeterState.NoReading, ex.Message);
                }
                catch (Exception ex) when (ex is IOException or SocketException or TimeoutException or FormatException)
                {
                    _awaitingReading = false;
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

                    // Nobody answers the waiting queries of this connection any more.
                    DropPending();
                }

                try
                {
                    await Task.Delay(_awaitingReading ? RetryReadingDelay : ReconnectDelay, soft).ConfigureAwait(false);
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
            DropPending();
            _trace?.Dispose();
            _trace = null;
        }
    }

    /// <summary>Remote mode, identification, one reading per READ?. Returns the active function.</summary>
    private async Task<string> InitializeAsync(ScpiClient client, CancellationToken ct)
    {
        // Commands queued for an earlier connection are obsolete.
        DropPending();
        _noRangeQuery.Clear();
        _noZeroQuery.Clear();
        _noNplcQuery.Clear();
        _noTempUnitQuery = false;

        // Over LAN the meter does not switch to remote by itself.
        // Without this, READ? fails with +550 "Command not allowed in local".
        await client.WriteAsync("SYST:REM", ct).ConfigureAwait(false);
        await client.WriteAsync("*CLS", ct).ConfigureAwait(false);
        InstrumentId = await client.QueryAsync("*IDN?", QueryTimeout, ct).ConfigureAwait(false);
        await ConfigureTriggerAsync(client, ct).ConfigureAwait(false);
        return await QueryFunctionAsync(client, ct).ConfigureAwait(false);
    }

    /// <summary>The meter did not answer READ? in time.</summary>
    private sealed class MissingReadingException(string message) : Exception(message);

    /// <summary>
    /// Value of a READ? answer. Normally that is one number. After an overload
    /// with autoranging the 8846A was seen to answer with a list: one 9.9E+37
    /// per failed attempt, then the valid reading. The last entry counts.
    /// </summary>
    internal static double ParseReading(string answer)
    {
        int comma = answer.LastIndexOf(',');
        string last = comma >= 0 ? answer[(comma + 1)..] : answer;
        return double.Parse(last.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture);
    }

    /// <summary>One reading per READ?, started immediately.</summary>
    private static async Task ConfigureTriggerAsync(ScpiClient client, CancellationToken ct)
    {
        await client.WriteAsync("TRIG:SOUR IMM", ct).ConfigureAwait(false);
        await client.WriteAsync("TRIG:COUN 1", ct).ConfigureAwait(false);
        await client.WriteAsync("SAMP:COUN 1", ct).ConfigureAwait(false);
    }

    /// <summary>Reads continuously. Returns when a stop is requested, between two measurements.</summary>
    private async Task PollAsync(ScpiClient client, string function, CancellationToken soft, CancellationToken ct)
    {
        var clock = Stopwatch.StartNew();
        double range = double.NaN;
        bool autoRange = true;
        bool zero = false;
        char tempUnit = 'C';
        double nplc = double.NaN;
        long rangeCheckedAt = 0;
        bool refresh = true; // function and range have to be read from the meter

        while (!soft.IsCancellationRequested)
        {
            long started = clock.ElapsedMilliseconds;

            while (_commands.TryDequeue(out Pending pending))
            {
                if (pending.Answer is null)
                {
                    await client.WriteAsync(pending.Command, ct).ConfigureAwait(false);
                    refresh = true; // a command may have changed function or range
                    continue;
                }

                try
                {
                    pending.Answer.TrySetResult(await QuerySettingAsync(client, pending.Command, ct).ConfigureAwait(false));
                }
                finally
                {
                    pending.Answer.TrySetResult(null); // the connection failed meanwhile
                }
            }

            if (refresh)
            {
                function = await QueryFunctionAsync(client, ct).ConfigureAwait(false);
                zero = await QueryZeroAsync(client, function, ct).ConfigureAwait(false);
                tempUnit = await QueryTempUnitAsync(client, function, ct).ConfigureAwait(false);
                nplc = await QueryNplcAsync(client, function, ct).ConfigureAwait(false);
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
                throw new MissingReadingException(ex.Message);
            }

            double value = ParseReading(answer);
            _awaitingReading = false;
            if (State != MeterState.Connected)
            {
                SetState(MeterState.Connected, InstrumentId);
            }

            ReadingReceived?.Invoke(new Reading(DateTime.Now, value, function, range, autoRange, zero, tempUnit, nplc));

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

    /// <summary>
    /// A query for a setting of the meter, asked for by a menu. Null when the
    /// meter does not answer: it does not know the command in this form.
    /// </summary>
    private static async Task<string?> QuerySettingAsync(ScpiClient client, string command, CancellationToken ct)
    {
        try
        {
            return await client.QueryAsync(command, RangeTimeout, ct).ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            await client.ResyncAsync(QueryTimeout, ct).ConfigureAwait(false);
            return null;
        }
    }

    /// <summary>
    /// Unit in which the meter reports temperatures: C, F or K. Asked after
    /// every command, like the zero state. C when the meter does not answer.
    /// </summary>
    private async Task<char> QueryTempUnitAsync(ScpiClient client, string function, CancellationToken ct)
    {
        if (_noTempUnitQuery || !MeterFunctions.IsTemperature(function))
        {
            return 'C';
        }

        try
        {
            string answer = await client.QueryAsync(MeterFunctions.TempUnitQuery, RangeTimeout, ct).ConfigureAwait(false);
            return MeterFunctions.ParseTempUnit(answer);
        }
        catch (TimeoutException)
        {
            _noTempUnitQuery = true;
            await client.ResyncAsync(QueryTimeout, ct).ConfigureAwait(false);
            return 'C';
        }
    }

    /// <summary>
    /// Integration time of the active function in power line cycles. Asked
    /// after every command. NaN for functions without it and when the meter
    /// does not answer; then the display shows all digits.
    /// </summary>
    private async Task<double> QueryNplcAsync(ScpiClient client, string function, CancellationToken ct)
    {
        string? prefix = MeterFunctions.NplcPrefix(function);
        if (prefix is null || _noNplcQuery.Contains(function))
        {
            return double.NaN;
        }

        try
        {
            string answer = await client.QueryAsync($"{prefix}:NPLC?", RangeTimeout, ct).ConfigureAwait(false);
            return double.Parse(answer, NumberStyles.Float, CultureInfo.InvariantCulture);
        }
        catch (Exception ex) when (ex is TimeoutException or FormatException)
        {
            _noNplcQuery.Add(function);
            await client.ResyncAsync(QueryTimeout, ct).ConfigureAwait(false);
            return double.NaN;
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
