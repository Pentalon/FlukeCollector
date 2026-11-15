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

    // Queries for an on/off setting the meter did not answer.
    private readonly HashSet<string> _noSwitchQuery = new();

    // The meter did not answer the query for the trigger delay.
    private bool _noDelayQuery;

    // Trigger settings as chosen in the program: external trigger on or off,
    // and the samples per trigger. They are taken over from the meter at the
    // first connection and from then on belong to the program. The meter
    // itself always runs with one sample per trigger, and with the external
    // trigger only while the program waits for one: the program takes the
    // samples one by one, so each reading arrives when it is measured.
    private bool _triggerKnown;
    private volatile bool _external;
    private volatile int _samples = 1;

    // Trigger source the meter is set to at the moment.
    private bool _meterExternal;

    // Set while a measurement runs that a new command may interrupt: the
    // meter waits for an external trigger or takes a long series of samples.
    private TaskCompletionSource? _wake;

    // READ? was sent and not answered yet. On that connection the meter
    // answers nothing else until the measurement is done.
    private bool _readPending;

    // TRIG was pressed: 1 until the loop has started the measurements for it.
    private int _triggerRequested;

    /// <summary>Connection attempts after a connection was closed on purpose, before that counts as a failure.</summary>
    private const int ReopenAttempts = 4;

    /// <summary>A measurement that takes longer than this is interrupted for a new command.</summary>
    private const double LongBlockSeconds = 2;

    // The meter did not answer the query for the second measurement, or for its value.
    private bool _noSecondaryQuery;
    private bool _noSecondaryValue;

    // The meter did not answer the query for its error queue.
    private bool _noErrorQuery;
    private volatile bool _reportErrors;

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
    /// The readings of one trigger, in the order they were taken. Without
    /// external trigger that is every single reading. With it, the samples of
    /// one trigger, raised when the last of them has arrived.
    /// <see cref="ReadingReceived"/> was raised for each of them before, at
    /// the time it was measured.
    /// </summary>
    public event Action<IReadOnlyList<Reading>>? BlockReceived;

    /// <summary>
    /// The settings of the meter were read (function, range, zero, trigger).
    /// They come as a reading without value (NaN). Raised after every command,
    /// before the next measurement starts. With an external trigger this is
    /// the only news until a trigger arrives.
    /// </summary>
    public event Action<Reading>? StatusReceived;

    /// <summary>
    /// The meter rejected a command: an entry of its error queue, as code and
    /// text, e.g. "-113 Undefined header". The meter beeps for each of them.
    /// The queue is read after every command the program sends.
    /// </summary>
    public event Action<string>? ErrorReported;

    /// <summary>
    /// Debug: read the error queue of the meter after every command and
    /// report the entries with ErrorReported. Can be changed while connected.
    /// </summary>
    public bool ReportErrors
    {
        get => _reportErrors;
        set => _reportErrors = value;
    }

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
        _triggerKnown = false;
        Interlocked.Exchange(ref _triggerRequested, 0);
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
        if (SetTriggerSetting(command))
        {
            return;
        }

        _commands.Enqueue(new Pending(command, null));
        Volatile.Read(ref _wake)?.TrySetResult();
    }

    /// <summary>
    /// Trigger source and samples per trigger are settings of the program,
    /// not sent to the meter as they are (see the fields). Returns true when
    /// the command was one of these and is done.
    /// </summary>
    private bool SetTriggerSetting(string command)
    {
        string text = command.Trim().ToUpperInvariant();
        if (text.StartsWith("TRIG:SOUR ", StringComparison.Ordinal))
        {
            bool external = text.EndsWith("EXT", StringComparison.Ordinal);
            if (external != _external)
            {
                _external = external;

                // The loop may be waiting for a trigger: it has to notice.
                Volatile.Read(ref _wake)?.TrySetResult();
            }

            return true;
        }

        if (text.StartsWith("SAMP:COUN ", StringComparison.Ordinal))
        {
            if (int.TryParse(text["SAMP:COUN ".Length..], NumberStyles.Integer, CultureInfo.InvariantCulture, out int samples))
            {
                _samples = Math.Clamp(samples, 1, MeterFunctions.MaxSamples);
            }

            return true;
        }

        return false;
    }

    /// <summary>Answer to a query for one of the trigger settings of the program, or null for any other query.</summary>
    private string? GetTriggerSetting(string command) => command.Trim().ToUpperInvariant() switch
    {
        "TRIG:SOUR?" => _external ? "EXT" : "IMM",
        "SAMP:COUN?" => _samples.ToString(CultureInfo.InvariantCulture),
        _ => null,
    };

    /// <summary>
    /// The TRIG key: takes one measurement now while the meter waits for an
    /// external trigger. Without external trigger it does nothing, the meter
    /// measures continuously then.
    /// </summary>
    /// <remarks>
    /// The meter has no command that acts like its TRIG key. So the loop ends
    /// the wait and takes the samples with the immediate trigger, then waits
    /// for the external one again. The trigger jack keeps working, except
    /// while these samples are taken.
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

        if (GetTriggerSetting(command) is { } setting)
        {
            return Task.FromResult<string?>(setting);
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

                    // After an interrupted or missing measurement it is the same meter as before.
                    bool sameMeter = keepCommands || _awaitingReading;
                    string function = string.Empty;
                    for (int attempt = 1; client is null; attempt++)
                    {
                        ScpiClient? opened = null;
                        try
                        {
                            opened = await ScpiClient.ConnectAsync(host, port, ConnectTimeout, soft, _trace).ConfigureAwait(false);
                            function = await InitializeAsync(opened, keepCommands, sameMeter, hard).ConfigureAwait(false);
                            client = opened;
                        }
                        catch (Exception ex) when (sameMeter && attempt < ReopenAttempts && ex is IOException or SocketException or TimeoutException)
                        {
                            // The connection was closed on purpose a moment ago. The
                            // meter may not be ready for the next one yet: try again
                            // before this counts as a lost connection.
                            opened?.Dispose();
                            _trace?.Event($"attempt {attempt} failed: {ex.Message}");
                            await Task.Delay(RetryReadingDelay, soft).ConfigureAwait(false);
                        }
                        catch
                        {
                            opened?.Dispose();
                            throw;
                        }
                    }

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
                    // waited for a trigger or took a long measurement. Closing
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
        // The meter goes on by itself with the trigger settings chosen in the program.
        string[] settings = _triggerKnown
            ? new[] { $"SAMP:COUN {_samples.ToString(CultureInfo.InvariantCulture)}", _external ? "TRIG:SOUR EXT" : "TRIG:SOUR IMM" }
            : Array.Empty<string>();

        if (!_readPending)
        {
            await client.ReleaseAsync(ReleaseTimeout, settings).ConfigureAwait(false);
            return;
        }

        client.Dispose();
        for (int attempt = 1; attempt <= ReopenAttempts; attempt++)
        {
            try
            {
                // The meter may not accept a new connection right after the old one was closed.
                await Task.Delay(RetryReadingDelay).ConfigureAwait(false);
                using ScpiClient fresh = await ScpiClient.ConnectAsync(host, port, ConnectTimeout, CancellationToken.None, _trace).ConfigureAwait(false);
                await fresh.ReleaseAsync(ReleaseTimeout, settings).ConfigureAwait(false);
                return;
            }
            catch (Exception ex) when (ex is IOException or SocketException or TimeoutException)
            {
                _trace?.Event($"release attempt {attempt} failed: {ex.Message}");
            }
        }

        // The meter is not reachable. Nothing more to do.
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
            _noDelayQuery = false;
            _noRangeQuery.Clear();
            _noZeroQuery.Clear();
            _noNplcQuery.Clear();
            _noSwitchQuery.Clear();
            _noSecondaryQuery = false;
            _noSecondaryValue = false;
            _noErrorQuery = false;
            _noTempUnitQuery = false;
        }

        // Over LAN the meter does not switch to remote by itself.
        // Without this, READ? fails with +550 "Command not allowed in local".
        await client.WriteAsync("SYST:REM", ct).ConfigureAwait(false);
        await client.WriteAsync("*CLS", ct).ConfigureAwait(false);
        InstrumentId = await client.QueryAsync("*IDN?", QueryTimeout, ct).ConfigureAwait(false);

        await SetUpTriggerAsync(client, ct).ConfigureAwait(false);
        return await QueryFunctionAsync(client, ct).ConfigureAwait(false);
    }

    /// <summary>
    /// At the first connection the trigger source and the samples per trigger
    /// set on the meter become the settings of the program. Then, and at every
    /// later connection, the meter is set to one trigger per READ? and one
    /// sample per trigger, with the trigger source the program wants.
    /// </summary>
    private async Task SetUpTriggerAsync(ScpiClient client, CancellationToken ct)
    {
        if (!_triggerKnown)
        {
            try
            {
                string source = (await client.QueryAsync("TRIG:SOUR?", RangeTimeout, ct).ConfigureAwait(false)).Trim('"', ' ').ToUpperInvariant();
                string count = await client.QueryAsync("SAMP:COUN?", RangeTimeout, ct).ConfigureAwait(false);
                double samples = double.Parse(count, NumberStyles.Float, CultureInfo.InvariantCulture);
                _external = source.StartsWith("EXT", StringComparison.Ordinal);
                _samples = (int)Math.Clamp(Math.Round(samples), 1, MeterFunctions.MaxSamples);
            }
            catch (Exception ex) when (ex is TimeoutException or FormatException)
            {
                // Unknown: start with what always works.
                await client.ResyncAsync(QueryTimeout, ct).ConfigureAwait(false);
                _external = false;
                _samples = 1;
            }

            _triggerKnown = true;
        }

        await client.WriteAsync("TRIG:COUN 1", ct).ConfigureAwait(false);
        await client.WriteAsync("SAMP:COUN 1", ct).ConfigureAwait(false);
        _meterExternal = _external;
        await client.WriteAsync(_meterExternal ? "TRIG:SOUR EXT" : "TRIG:SOUR IMM", ct).ConfigureAwait(false);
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

    /// <summary>Reads continuously. Returns when a stop is requested, between two measurements.</summary>
    private async Task PollAsync(ScpiClient client, string function, CancellationToken soft, CancellationToken ct)
    {
        var clock = Stopwatch.StartNew();
        double range = double.NaN;
        bool autoRange = true;
        bool zero = false;
        string math = string.Empty;
        double acFilter = double.NaN;
        double aperture = double.NaN;
        int? displayResolution = null;
        bool? rtd385 = null;
        double rtdR0 = double.NaN;
        double rtdAlpha = double.NaN;
        double diodeVolts = double.NaN;
        double diodeAmps = double.NaN;
        char tempUnit = 'C';
        double nplc = double.NaN;
        bool? analogFilter = null;
        string? secondary = null;
        double delay = 0;
        bool shownExternal = _external;

        // Samples still to take for the trigger in progress, and the readings it has given so far.
        int samplesLeft = 0;
        var packet = new List<Reading>();
        long rangeCheckedAt = 0;
        bool refresh = true; // function and range have to be read from the meter

        while (!soft.IsCancellationRequested)
        {
            long started = clock.ElapsedMilliseconds;
            bool commandSent = false;

            while (_commands.TryDequeue(out Pending pending))
            {
                if (pending.Answer is null)
                {
                    await client.WriteAsync(pending.Command, ct).ConfigureAwait(false);
                    commandSent = true;
                    refresh = true; // a command may have changed function or range
                    if (pending.Command.StartsWith("CONF", StringComparison.OrdinalIgnoreCase))
                    {
                        // CONFigure also presets the trigger system of the meter.
                        // Bring it back to what the program works with.
                        await SetUpTriggerAsync(client, ct).ConfigureAwait(false);
                    }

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

            if (commandSent && _reportErrors)
            {
                // Did the meter take the commands? A rejected one only shows
                // as a beep and an entry in the error queue.
                await ReportErrorsAsync(client, ct).ConfigureAwait(false);
            }

            if (refresh)
            {
                function = await QueryFunctionAsync(client, ct).ConfigureAwait(false);
                math = await QueryMathAsync(client, function, ct).ConfigureAwait(false);
                zero = math == "NULL";
                acFilter = await QueryAcFilterAsync(client, function, ct).ConfigureAwait(false);
                aperture = await QueryApertureAsync(client, function, ct).ConfigureAwait(false);
                (rtd385, rtdR0, rtdAlpha) = await QueryRtdAsync(client, function, ct).ConfigureAwait(false);
                (diodeVolts, diodeAmps) = await QueryDiodeAsync(client, function, ct).ConfigureAwait(false);
                tempUnit = await QueryTempUnitAsync(client, function, ct).ConfigureAwait(false);
                nplc = await QueryNplcAsync(client, function, ct).ConfigureAwait(false);

                string? filters = MeterFunctions.FilterPrefix(function);
                analogFilter = filters is null ? null : await QuerySwitchAsync(client, MeterFunctions.AnalogFilterQuery(filters), ct).ConfigureAwait(false);
                secondary = await QuerySecondaryAsync(client, ct).ConfigureAwait(false);
                delay = await QueryDelayAsync(client, ct).ConfigureAwait(false);
            }

            bool external = _external;
            bool statusDue = refresh || external != shownExternal;
            shownExternal = external;
            if (!external)
            {
                // External trigger was switched off: the trigger in progress ends here.
                samplesLeft = 0;
                packet.Clear();
            }

            // With autoranging the meter changes the range by itself, so it is
            // asked again once per second.
            if (refresh || (autoRange && started - rangeCheckedAt >= RangePollMs))
            {
                (range, autoRange) = await QueryRangeAsync(client, function, ct).ConfigureAwait(false);

                // Asked together with the range: the level follows from both.
                displayResolution = await QueryDisplayResolutionAsync(client, function, range, ct).ConfigureAwait(false);
                rangeCheckedAt = started;
                refresh = false;
            }

            if (statusDue)
            {
                StatusReceived?.Invoke(new Reading(DateTime.Now, double.NaN, function, range, autoRange, zero, tempUnit, nplc, external, false, analogFilter, secondary, double.NaN, math, acFilter, diodeVolts, diodeAmps, aperture, rtd385, rtdR0, rtdAlpha, displayResolution));
            }

            // What starts this measurement? With external trigger and no trigger
            // in progress the meter waits for the pulse at the jack, unless
            // TRIG was pressed. The further samples of a trigger, and all
            // readings without external trigger, start at once.
            bool keyPressed = Interlocked.Exchange(ref _triggerRequested, 0) == 1;
            bool first = external && samplesLeft == 0;
            bool waiting = first && !keyPressed;
            if (_meterExternal != waiting)
            {
                _meterExternal = waiting;
                await client.WriteAsync(waiting ? "TRIG:SOUR EXT" : "TRIG:SOUR IMM", ct).ConfigureAwait(false);
            }

            // Waiting for a trigger has no time limit. A long measurement gets
            // the time it needs. Both can be interrupted by a command.
            double sampleSeconds = MeterFunctions.SampleSeconds(nplc, delay);
            TimeSpan timeout = waiting
                ? Timeout.InfiniteTimeSpan
                : TimeSpan.FromSeconds(Math.Max(ReadTimeout.TotalSeconds, sampleSeconds * 1.5 + 2));
            string answer = await ReadAsync(client, timeout, waiting || sampleSeconds > LongBlockSeconds, external, soft, ct).ConfigureAwait(false);

            double value = ParseReading(answer);
            _awaitingReading = false;
            if (State != MeterState.Connected)
            {
                SetState(MeterState.Connected, InstrumentId);
            }

            // READ? gives the main value only. The value of the second
            // measurement that was taken with it is fetched separately.
            double secondaryValue = string.IsNullOrEmpty(secondary)
                ? double.NaN
                : await QuerySecondaryValueAsync(client, ct).ConfigureAwait(false);

            var reading = new Reading(DateTime.Now, value, function, range, autoRange, zero, tempUnit, nplc, external, first, analogFilter, secondary, secondaryValue, math, acFilter, diodeVolts, diodeAmps, aperture, rtd385, rtdR0, rtdAlpha, displayResolution);
            ReadingReceived?.Invoke(reading);

            if (!external)
            {
                BlockReceived?.Invoke(new[] { reading });
            }
            else
            {
                samplesLeft = first ? _samples - 1 : samplesLeft - 1;
                packet.Add(reading);
                if (samplesLeft <= 0)
                {
                    samplesLeft = 0;
                    BlockReceived?.Invoke(packet.ToArray());
                    packet.Clear();
                }
            }

            if (samplesLeft > 0)
            {
                continue; // the samples of one trigger follow each other without a pause
            }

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
    /// <param name="external">Trigger setting of the program this measurement was started for.</param>
    private async Task<string> ReadAsync(ScpiClient client, TimeSpan timeout, bool interruptible, bool external, CancellationToken soft, CancellationToken ct)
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
                if (!_commands.IsEmpty || Volatile.Read(ref _triggerRequested) == 1 || _external != external)
                {
                    // Queued, TRIG pressed or the trigger setting changed just before the measurement started.
                    wake.TrySetResult();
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
    private async Task<string> QueryMathAsync(ScpiClient client, string function, CancellationToken ct)
    {
        if (_noZeroQuery.Contains(function))
        {
            return string.Empty;
        }

        try
        {
            string state = await client.QueryAsync("CALC:STAT?", RangeTimeout, ct).ConfigureAwait(false);
            if (state.Trim() is not ("1" or "ON"))
            {
                return string.Empty;
            }

            // The math register holds zero (NULL), dB, dBm, min/max or a limit test.
            return MeterFunctions.ParseMath(await client.QueryAsync("CALC:FUNC?", RangeTimeout, ct).ConfigureAwait(false));
        }
        catch (TimeoutException)
        {
            _noZeroQuery.Add(function);
            await client.ResyncAsync(QueryTimeout, ct).ConfigureAwait(false);
            return string.Empty;
        }
    }

    /// <summary>
    /// Reads the error queue of the meter until it is empty and reports every
    /// entry. Reading an entry removes it from the queue.
    /// </summary>
    private async Task ReportErrorsAsync(ScpiClient client, CancellationToken ct)
    {
        const int MostEntries = 10; // the queue of the meter is not longer than that by much
        for (int i = 0; i < MostEntries && !_noErrorQuery; i++)
        {
            string answer;
            try
            {
                answer = await client.QueryAsync("SYST:ERR?", RangeTimeout, ct).ConfigureAwait(false);
            }
            catch (TimeoutException)
            {
                _noErrorQuery = true;
                await client.ResyncAsync(QueryTimeout, ct).ConfigureAwait(false);
                return;
            }

            // Answer: +0,"No error" or e.g. -113,"Undefined header"
            int comma = answer.IndexOf(',');
            string code = (comma >= 0 ? answer[..comma] : answer).Trim();
            if (!int.TryParse(code, NumberStyles.Integer, CultureInfo.InvariantCulture, out int number) || number == 0)
            {
                return;
            }

            string text = comma >= 0 ? answer[(comma + 1)..].Trim('"', ' ') : string.Empty;
            ErrorReported?.Invoke($"{number} {text}".TrimEnd());
        }
    }

    /// <summary>Voltage and current of the diode test. NaN in other functions and when the meter does not answer.</summary>
    private async Task<(double Volts, double Amps)> QueryDiodeAsync(ScpiClient client, string function, CancellationToken ct)
    {
        if (function != "DIOD" || _noSwitchQuery.Contains(MeterFunctions.ConfigurationQuery))
        {
            return (double.NaN, double.NaN);
        }

        try
        {
            string answer = await client.QueryAsync(MeterFunctions.ConfigurationQuery, RangeTimeout, ct).ConfigureAwait(false);
            return MeterFunctions.TryParseDiode(answer, out double volts, out double amps) ? (volts, amps) : (double.NaN, double.NaN);
        }
        catch (TimeoutException)
        {
            _noSwitchQuery.Add(MeterFunctions.ConfigurationQuery);
            await client.ResyncAsync(QueryTimeout, ct).ConfigureAwait(false);
            return (double.NaN, double.NaN);
        }
    }

    /// <summary>
    /// Temperature: type, R0 and alpha of the RTD. Null and NaN in other
    /// functions and for what the meter does not answer.
    /// </summary>
    private async Task<(bool? Is385, double R0, double Alpha)> QueryRtdAsync(ScpiClient client, string function, CancellationToken ct)
    {
        if (!MeterFunctions.IsTemperature(function))
        {
            return (null, double.NaN, double.NaN);
        }

        bool? is385 = null;
        string typeQuery = MeterFunctions.RtdTypeQuery(function);
        if (!_noSwitchQuery.Contains(typeQuery))
        {
            try
            {
                is385 = MeterFunctions.ParseRtd385(await client.QueryAsync(typeQuery, RangeTimeout, ct).ConfigureAwait(false));
            }
            catch (TimeoutException)
            {
                _noSwitchQuery.Add(typeQuery);
                await client.ResyncAsync(QueryTimeout, ct).ConfigureAwait(false);
            }
        }

        double r0 = await QueryNumberAsync(client, MeterFunctions.RtdR0Query(function), ct).ConfigureAwait(false);
        double alpha = await QueryNumberAsync(client, MeterFunctions.RtdAlphaQuery(function), ct).ConfigureAwait(false);
        return (is385, r0, alpha);
    }

    /// <summary>A setting that is a number. NaN when the meter does not answer; it is not asked again then.</summary>
    private async Task<double> QueryNumberAsync(ScpiClient client, string query, CancellationToken ct)
    {
        if (_noSwitchQuery.Contains(query))
        {
            return double.NaN;
        }

        try
        {
            string answer = await client.QueryAsync(query, RangeTimeout, ct).ConfigureAwait(false);
            return double.Parse(answer, NumberStyles.Float, CultureInfo.InvariantCulture);
        }
        catch (Exception ex) when (ex is TimeoutException or FormatException)
        {
            _noSwitchQuery.Add(query);
            if (ex is TimeoutException)
            {
                await client.ResyncAsync(QueryTimeout, ct).ConfigureAwait(false);
            }

            return double.NaN;
        }
    }

    /// <summary>
    /// Digits an ac function or capacitance displays: 0 = LOW, 1 = MEDIUM, 2 = HIGH. Null
    /// for other functions and when the meter does not answer.
    /// </summary>
    private async Task<int?> QueryDisplayResolutionAsync(ScpiClient client, string function, double range, CancellationToken ct)
    {
        if (!MeterFunctions.HasDisplayResolution(function))
        {
            return null;
        }

        double resolution = await QueryNumberAsync(client, MeterFunctions.ResolutionQuery(function), ct).ConfigureAwait(false);
        return MeterFunctions.ResolutionLevel(function, resolution, range);
    }

    /// <summary>Gate time of frequency or period in seconds. NaN for other functions and when the meter does not answer.</summary>
    private async Task<double> QueryApertureAsync(ScpiClient client, string function, CancellationToken ct)
    {
        if (!MeterFunctions.HasAperture(function))
        {
            return double.NaN;
        }

        string query = MeterFunctions.ApertureQuery(function);
        if (_noSwitchQuery.Contains(query))
        {
            return double.NaN;
        }

        try
        {
            string answer = await client.QueryAsync(query, RangeTimeout, ct).ConfigureAwait(false);
            return double.Parse(answer, NumberStyles.Float, CultureInfo.InvariantCulture);
        }
        catch (Exception ex) when (ex is TimeoutException or FormatException)
        {
            _noSwitchQuery.Add(query);
            await client.ResyncAsync(QueryTimeout, ct).ConfigureAwait(false);
            return double.NaN;
        }
    }

    /// <summary>Filter of an ac function in Hz. NaN for other functions and when the meter does not answer.</summary>
    private async Task<double> QueryAcFilterAsync(ScpiClient client, string function, CancellationToken ct)
    {
        if (!MeterFunctions.HasAcFilter(function) || _noSwitchQuery.Contains(MeterFunctions.AcFilterQuery))
        {
            return double.NaN;
        }

        try
        {
            string answer = await client.QueryAsync(MeterFunctions.AcFilterQuery, RangeTimeout, ct).ConfigureAwait(false);
            return double.Parse(answer, NumberStyles.Float, CultureInfo.InvariantCulture);
        }
        catch (Exception ex) when (ex is TimeoutException or FormatException)
        {
            _noSwitchQuery.Add(MeterFunctions.AcFilterQuery);
            await client.ResyncAsync(QueryTimeout, ct).ConfigureAwait(false);
            return double.NaN;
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
    /// Function of the second measurement: empty while it is off, null when
    /// the meter does not answer. Asked after every command, because a change
    /// of the function can switch it off.
    /// </summary>
    private async Task<string?> QuerySecondaryAsync(ScpiClient client, CancellationToken ct)
    {
        if (_noSecondaryQuery)
        {
            return null;
        }

        try
        {
            return MeterFunctions.ParseSecondary(await client.QueryAsync(MeterFunctions.SecondaryQuery, RangeTimeout, ct).ConfigureAwait(false));
        }
        catch (TimeoutException)
        {
            _noSecondaryQuery = true;
            await client.ResyncAsync(QueryTimeout, ct).ConfigureAwait(false);
            return null;
        }
    }

    /// <summary>Value of the second measurement for the reading just taken. NaN when the meter gives none.</summary>
    private async Task<double> QuerySecondaryValueAsync(ScpiClient client, CancellationToken ct)
    {
        if (_noSecondaryValue)
        {
            return double.NaN;
        }

        try
        {
            return ParseReading(await client.QueryAsync(MeterFunctions.SecondaryValueQuery, RangeTimeout, ct).ConfigureAwait(false));
        }
        catch (FormatException)
        {
            return double.NaN;
        }
        catch (TimeoutException)
        {
            _noSecondaryValue = true;
            await client.ResyncAsync(QueryTimeout, ct).ConfigureAwait(false);
            return double.NaN;
        }
    }

    /// <summary>
    /// State of an on/off setting. Null when the meter does not answer the
    /// query: it does not know it in this form. It is not asked again then.
    /// </summary>
    private async Task<bool?> QuerySwitchAsync(ScpiClient client, string query, CancellationToken ct)
    {
        if (_noSwitchQuery.Contains(query))
        {
            return null;
        }

        try
        {
            string answer = await client.QueryAsync(query, RangeTimeout, ct).ConfigureAwait(false);
            return answer.Trim() is "1" or "ON";
        }
        catch (TimeoutException)
        {
            _noSwitchQuery.Add(query);
            await client.ResyncAsync(QueryTimeout, ct).ConfigureAwait(false);
            return null;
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
