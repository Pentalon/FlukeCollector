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

    // The meter did not answer the query for trigger source and sample count,
    // or for the trigger delay.
    private bool _noTriggerQuery;
    private bool _noDelayQuery;

    // Set while a measurement runs that a new command may interrupt: the
    // meter waits for an external trigger or takes a long series of samples.
    private TaskCompletionSource? _wake;

    // READ? was sent and not answered yet. On that connection the meter
    // answers nothing else until the measurement is done.
    private bool _readPending;

    // TRIG was pressed: 1 until the loop has taken one measurement for it.
    private int _triggerRequested;

    // The loop switched the meter to the immediate trigger for that one
    // measurement and has not switched it back yet. Survives a reconnect.
    private bool _restoreExternal;

    /// <summary>A measurement that takes longer than this is interrupted for a new command.</summary>
    private const double LongBlockSeconds = 2;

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

    /// <summary>
    /// The readings of one trigger, in the order they were taken: one reading,
    /// or several with more than one sample per trigger. Raised after
    /// <see cref="ReadingReceived"/> was raised for each of them.
    /// </summary>
    public event Action<IReadOnlyList<Reading>>? BlockReceived;

    /// <summary>
    /// The settings of the meter were read (function, range, zero, trigger).
    /// They come as a reading without value (NaN). Raised after every command,
    /// before the next measurement starts. With an external trigger this is
    /// the only news until a trigger arrives.
    /// </summary>
    public event Action<Reading>? StatusReceived;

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
    public void Enqueue(string command)
    {
        _commands.Enqueue(new Pending(command, null));
        Volatile.Read(ref _wake)?.TrySetResult();
    }

    /// <summary>
    /// The TRIG key: takes one measurement now while the meter waits for an
    /// external trigger. Without external trigger it does nothing, the meter
    /// measures continuously then.
    /// </summary>
    /// <remarks>
    /// The meter has no command that acts like its TRIG key. So the loop ends
    /// the wait, switches to the immediate trigger for one measurement and
    /// back to the external one. The trigger jack keeps working, except for
    /// the moment of that measurement.
    /// </remarks>
    public void Trigger()
    {
        Interlocked.Exchange(ref _triggerRequested, 1);
        Volatile.Read(ref _wake)?.TrySetResult();
    }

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
        Volatile.Read(ref _wake)?.TrySetResult();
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
        bool restart = false; // the connection was closed on purpose to interrupt a measurement
        try
        {
            while (!soft.IsCancellationRequested)
            {
                bool keepCommands = restart;
                restart = false;
                _readPending = false;
                ScpiClient? client = null;
                try
                {
                    if (firstAttempt)
                    {
                        SetState(MeterState.Connecting, null);
                        firstAttempt = false;
                    }

                    client = await ScpiClient.ConnectAsync(host, port, ConnectTimeout, soft, _trace).ConfigureAwait(false);
                    // After an interrupted or missing measurement it is the same meter as before.
                    string function = await InitializeAsync(client, keepCommands, keepCommands || _awaitingReading, hard).ConfigureAwait(false);
                    everConnected = true;
                    if (!_awaitingReading && State != MeterState.Connected)
                    {
                        SetState(MeterState.Connected, InstrumentId);
                    }

                    await PollAsync(client, function, soft, hard).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (soft.IsCancellationRequested)
                {
                    // Stop requested.
                }
                catch (RestartException)
                {
                    // A command arrived, or a stop was requested, while the meter
                    // waited for a trigger or took a long series of samples. Closing
                    // the connection ends that measurement. The state stays as it
                    // is, and the waiting commands go out on the new connection.
                    restart = true;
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
                            await ReleaseMeterAsync(client, host, port).ConfigureAwait(false);
                        }

                        client.Dispose();
                    }

                    if (!restart)
                    {
                        // Nobody answers the waiting queries of this connection any more.
                        DropPending();
                    }
                }

                try
                {
                    await Task.Delay(restart || _awaitingReading ? RetryReadingDelay : ReconnectDelay, soft).ConfigureAwait(false);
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

    /// <summary>
    /// Returns the meter to local operation. With a measurement in progress
    /// the meter does not answer on this connection, so that is done over a
    /// new one, which also ends the measurement. Never throws.
    /// </summary>
    private async Task ReleaseMeterAsync(ScpiClient client, string host, int port)
    {
        if (!_readPending)
        {
            await client.ReleaseAsync(ReleaseTimeout).ConfigureAwait(false);
            return;
        }

        client.Dispose();
        try
        {
            await Task.Delay(RetryReadingDelay).ConfigureAwait(false);
            using ScpiClient fresh = await ScpiClient.ConnectAsync(host, port, ConnectTimeout, CancellationToken.None, _trace).ConfigureAwait(false);
            await fresh.ReleaseAsync(ReleaseTimeout).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or SocketException or TimeoutException)
        {
            // The meter is not reachable. Nothing more to do.
        }
    }

    /// <summary>Remote mode, identification, one trigger per READ?. Returns the active function.</summary>
    /// <param name="keepCommands">True after a connection was closed on purpose: the waiting commands are for this one.</param>
    /// <param name="sameMeter">True when the meter is known to be the one of the last connection.</param>
    private async Task<string> InitializeAsync(ScpiClient client, bool keepCommands, bool sameMeter, CancellationToken ct)
    {
        if (!keepCommands)
        {
            // Commands queued for an earlier connection are obsolete.
            DropPending();
        }

        if (!sameMeter)
        {
            // What the meter did not answer is asked again: it may be another meter now.
            _noTriggerQuery = false;
            _noDelayQuery = false;
            _noRangeQuery.Clear();
            _noZeroQuery.Clear();
            _noNplcQuery.Clear();
            _noTempUnitQuery = false;
        }

        // Over LAN the meter does not switch to remote by itself.
        // Without this, READ? fails with +550 "Command not allowed in local".
        await client.WriteAsync("SYST:REM", ct).ConfigureAwait(false);
        await client.WriteAsync("*CLS", ct).ConfigureAwait(false);
        InstrumentId = await client.QueryAsync("*IDN?", QueryTimeout, ct).ConfigureAwait(false);

        // One trigger per READ?. Trigger source and samples per trigger stay
        // as set on the meter; the loop reads them and follows.
        await client.WriteAsync("TRIG:COUN 1", ct).ConfigureAwait(false);
        return await QueryFunctionAsync(client, ct).ConfigureAwait(false);
    }

    /// <summary>The connection is closed on purpose to interrupt a running measurement.</summary>
    private sealed class RestartException : Exception;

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

    /// <summary>
    /// Values of a READ? answer. With one sample per trigger that is one
    /// value (see <see cref="ParseReading"/>), otherwise all of the list.
    /// </summary>
    internal static double[] ParseReadings(string answer, int samples)
    {
        if (samples <= 1)
        {
            return new[] { ParseReading(answer) };
        }

        string[] parts = answer.Split(',');
        var values = new double[parts.Length];
        for (int i = 0; i < parts.Length; i++)
        {
            values[i] = double.Parse(parts[i].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture);
        }

        return values;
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
        bool external = false;
        int samples = 1;
        double delay = 0;
        long rangeCheckedAt = 0;
        bool refresh = true; // function and range have to be read from the meter

        while (!soft.IsCancellationRequested)
        {
            long started = clock.ElapsedMilliseconds;

            if (_restoreExternal)
            {
                // A measurement for the TRIG key failed before the meter was
                // switched back. Done before the waiting commands, so a
                // command that changes the trigger source has the last word.
                await client.WriteAsync("TRIG:SOUR EXT", ct).ConfigureAwait(false);
                _restoreExternal = false;
                refresh = true;
            }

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
                (external, samples) = await QueryTriggerAsync(client, ct).ConfigureAwait(false);
                delay = await QueryDelayAsync(client, ct).ConfigureAwait(false);
            }

            bool statusDue = refresh;

            // With autoranging the meter changes the range by itself, so it is
            // asked again once per second.
            if (refresh || (autoRange && started - rangeCheckedAt >= RangePollMs))
            {
                (range, autoRange) = await QueryRangeAsync(client, function, ct).ConfigureAwait(false);
                rangeCheckedAt = started;
                refresh = false;
            }

            if (statusDue)
            {
                StatusReceived?.Invoke(new Reading(DateTime.Now, double.NaN, function, range, autoRange, zero, tempUnit, nplc, external));
            }

            // With an external trigger the wait has no limit. A long series of
            // samples gets the time it needs. Both can be interrupted by a command.
            double sampleSeconds = MeterFunctions.SampleSeconds(nplc, delay);
            double blockSeconds = samples * sampleSeconds;

            // TRIG pressed: one measurement right now instead of waiting for the trigger.
            bool byKey = Interlocked.Exchange(ref _triggerRequested, 0) == 1 && external;
            bool waiting = external && !byKey;
            if (byKey)
            {
                _restoreExternal = true;
                await client.WriteAsync("TRIG:SOUR IMM", ct).ConfigureAwait(false);
            }

            TimeSpan timeout = waiting
                ? Timeout.InfiniteTimeSpan
                : TimeSpan.FromSeconds(Math.Max(ReadTimeout.TotalSeconds, blockSeconds * 1.5 + 2));
            DateTime sent = DateTime.Now;
            string answer = await ReadAsync(client, timeout, waiting || (!byKey && blockSeconds > LongBlockSeconds), soft, ct).ConfigureAwait(false);
            DateTime received = DateTime.Now;

            if (byKey)
            {
                await client.WriteAsync("TRIG:SOUR EXT", ct).ConfigureAwait(false);
                _restoreExternal = false;
            }

            double[] values = ParseReadings(answer, samples);
            _awaitingReading = false;
            if (State != MeterState.Connected)
            {
                SetState(MeterState.Connected, InstrumentId);
            }

            // The samples of one trigger arrive together. Their times are
            // estimated: evenly spread over the measurement, the last one at
            // the arrival. With an external trigger the start is not known,
            // so the spacing comes from the settings.
            TimeSpan step = waiting ? TimeSpan.FromSeconds(sampleSeconds) : (received - sent) / values.Length;
            var block = new Reading[values.Length];
            for (int i = 0; i < values.Length; i++)
            {
                DateTime time = received - step * (values.Length - 1 - i);
                block[i] = new Reading(time, values[i], function, range, autoRange, zero, tempUnit, nplc, external);
                ReadingReceived?.Invoke(block[i]);
            }

            BlockReceived?.Invoke(block);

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
    /// Sends READ? and waits for the answer. An interruptible measurement ends
    /// with a RestartException as soon as a command is queued or a stop is requested.
    /// </summary>
    private async Task<string> ReadAsync(ScpiClient client, TimeSpan timeout, bool interruptible, CancellationToken soft, CancellationToken ct)
    {
        _readPending = true;
        Task<string> read = client.QueryAsync("READ?", timeout, ct);
        if (interruptible)
        {
            var wake = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            Volatile.Write(ref _wake, wake);
            try
            {
                using CancellationTokenRegistration onStop = soft.Register(() => wake.TrySetResult());
                if (!_commands.IsEmpty || Volatile.Read(ref _triggerRequested) == 1)
                {
                    wake.TrySetResult(); // queued, or TRIG pressed, just before the measurement started
                }

                if (await Task.WhenAny(read, wake.Task).ConfigureAwait(false) != read)
                {
                    // The abandoned read fails when the connection is closed. Nobody waits for it.
                    _ = read.ContinueWith(static t => _ = t.Exception, TaskContinuationOptions.OnlyOnFaulted);
                    throw new RestartException();
                }
            }
            finally
            {
                Volatile.Write(ref _wake, null);
            }
        }

        string answer;
        try
        {
            answer = await read.ConfigureAwait(false);
        }
        catch (TimeoutException ex)
        {
            throw new MissingReadingException(ex.Message);
        }

        _readPending = false;
        return answer;
    }

    /// <summary>
    /// Trigger source and samples per trigger as set on the meter. The bus
    /// trigger is of no use here and is replaced by the immediate one. When
    /// the meter does not answer, both are set to what the program can rely
    /// on: immediate trigger, one sample.
    /// </summary>
    private async Task<(bool External, int Samples)> QueryTriggerAsync(ScpiClient client, CancellationToken ct)
    {
        if (_noTriggerQuery)
        {
            return (false, 1);
        }

        try
        {
            string source = (await client.QueryAsync("TRIG:SOUR?", RangeTimeout, ct).ConfigureAwait(false)).Trim('"', ' ').ToUpperInvariant();
            if (source.StartsWith("BUS", StringComparison.Ordinal))
            {
                await client.WriteAsync("TRIG:SOUR IMM", ct).ConfigureAwait(false);
            }

            string count = await client.QueryAsync("SAMP:COUN?", RangeTimeout, ct).ConfigureAwait(false);
            double samples = double.Parse(count, NumberStyles.Float, CultureInfo.InvariantCulture);
            return (source.StartsWith("EXT", StringComparison.Ordinal), (int)Math.Clamp(Math.Round(samples), 1, MeterFunctions.MaxSamples));
        }
        catch (Exception ex) when (ex is TimeoutException or FormatException)
        {
            _noTriggerQuery = true;
            await client.ResyncAsync(QueryTimeout, ct).ConfigureAwait(false);
            await client.WriteAsync("TRIG:SOUR IMM", ct).ConfigureAwait(false);
            await client.WriteAsync("SAMP:COUN 1", ct).ConfigureAwait(false);
            return (false, 1);
        }
    }

    /// <summary>Trigger delay in seconds, for the estimate how long a measurement takes. 0 when unknown.</summary>
    private async Task<double> QueryDelayAsync(ScpiClient client, CancellationToken ct)
    {
        if (_noDelayQuery)
        {
            return 0;
        }

        try
        {
            string answer = await client.QueryAsync("TRIG:DEL?", RangeTimeout, ct).ConfigureAwait(false);
            return Math.Max(0, double.Parse(answer, NumberStyles.Float, CultureInfo.InvariantCulture));
        }
        catch (Exception ex) when (ex is TimeoutException or FormatException)
        {
            _noDelayQuery = true;
            await client.ResyncAsync(QueryTimeout, ct).ConfigureAwait(false);
            return 0;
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
