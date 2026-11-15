using System.Globalization;
using FlukeCollector.Device;
using FlukeCollector.Resources;

namespace FlukeCollector.Menus;

/// <summary>
/// The softkey menu behind MEAS SETUP, in the arrangement of the 8846A:
/// RESOLUTN, TRIGGER, TEMP UNITS, dBm REF, and behind MORE: BEEP ON,
/// CONTIN OHMS, HIGH INPUT Z. The class only knows the
/// menu: it gets functions to send a command, to ask the meter and to ask
/// the user for a number, and it reports changes with an event.
/// The active setting is never assumed. After every key press the meter is
/// asked, and the menu shows what it answers.
/// </summary>
internal sealed class MeasSetupMenu
{
    private enum Page
    {
        Closed,
        Top,
        Resolution,
        Trigger,
        TempUnit,
        DbmRef,
        More,
    }

    /// <summary>Longest trigger delay the menu accepts, in seconds.</summary>
    /// <remarks>
    /// The meter allows up to 3600 s. The program waits a limited time for a
    /// reading and treats a longer wait as a missing reading, so the delay
    /// has to stay well below that time.
    /// </remarks>
    public const double MaxDelaySeconds = 3;

    // Integration times in power line cycles, as offered by the meter.
    private static readonly double[] NplcValues = { 0.02, 0.2, 1, 10, 100 };

    private static readonly string[] NplcLabels =
    {
        "4 DIGIT\n.02 PLC", "5 DIGIT\n.2 PLC", "5 DIGIT\n1 PLC", "6 DIGIT\n10 PLC", "6 DIGIT\n100 PLC",
    };

    // Resolution of the ac functions and capacitance: the keys F1, F3, F5 and
    // their level 0..2. Capacitance has no LOW, F1 is empty there.
    private static readonly string[] ResolutionLabels = { "LOW", "MEDIUM", "HIGH" };

    private const string TempUnits = "CFK";

    // Reference impedances for dBm in Ohm.
    private static readonly int[] DbmValues =
    {
        2, 4, 8, 16, 50, 75, 93, 110, 124, 125, 135, 150, 250, 300, 500, 600, 800, 900, 1000, 1200, 8000,
    };

    /// <summary>Number of impedances shown at once (F2..F4). F1 and F5 scroll.</summary>
    private const int DbmVisible = 3;

    private readonly Func<string, Task<string?>> _query;
    private readonly Action<string> _send;
    private readonly Func<double, double?> _askDelay;
    private readonly Func<int, int, int?> _askSamples;

    private Page _page = Page.Closed;

    // Counts the page changes. An answer that arrives for an earlier page is dropped.
    private int _epoch;

    // The meter has reported the setting of the current page.
    private bool _answered;
    private int _selected = -1;
    private bool _external;
    private int _samples = 1;
    private bool _autoDelay;
    private double _delay;
    private int _dbmStart;

    // Page MORE: state of the two switches, null when the meter did not answer.
    private bool? _beeper;
    private bool? _highInputZ;

    /// <param name="query">Asks the meter. Null when it does not answer.</param>
    /// <param name="send">Sends a command that has no answer.</param>
    /// <param name="askDelay">Asks the user for a trigger delay in seconds, starting from the given value. Null when cancelled.</param>
    /// <param name="askSamples">Asks the user for the samples per trigger, starting from the first value, up to the second. Null when cancelled.</param>
    public MeasSetupMenu(Func<string, Task<string?>> query, Action<string> send, Func<double, double?> askDelay, Func<int, int, int?> askSamples)
    {
        _query = query;
        _send = send;
        _askDelay = askDelay;
        _askSamples = askSamples;
    }

    /// <summary>Labels, title or open state changed.</summary>
    public event Action? Changed;

    /// <summary>The meter did not answer the query for the setting of the opened page.</summary>
    public event Action? NotAnswered;

    public bool IsOpen => _page != Page.Closed;

    /// <summary>Measurement function the menu was opened for.</summary>
    public string Function { get; private set; } = string.Empty;

    /// <summary>Path of the open page for the display, e.g. "MEAS > TRIGGER".</summary>
    public string Title => _page switch
    {
        Page.Top => "MEAS",
        Page.Resolution => "MEAS > DIGITS PLC",
        Page.Trigger => "MEAS > TRIGGER"
            + (_answered && _samples > 1 ? $"   {_samples} SAMPLES" : string.Empty)
            + (_answered && !_autoDelay ? $"   DELAY {_delay.ToString("0.######", CultureInfo.InvariantCulture)} s" : string.Empty),
        Page.TempUnit => "MEAS > TEMP UNIT",
        Page.DbmRef => "MEAS > dBm REF",
        Page.More => "MEAS > MORE",
        _ => string.Empty,
    };

    /// <summary>The labels above F1..F5 for the open page.</summary>
    public SoftkeyLabel[] Labels()
    {
        var labels = new SoftkeyLabel[5];
        Array.Fill(labels, SoftkeyLabel.None);

        switch (_page)
        {
            case Page.Top:
                // Frequency and period have no resolution on the meter: F1 is empty there.
                labels[0] = MeterFunctions.HasAperture(Function)
                    ? SoftkeyLabel.None
                    : new SoftkeyLabel("RESOLUTN\n#DIG PLC", false, MeterFunctions.NplcPrefix(Function) is not null || MeterFunctions.HasDisplayResolution(Function));
                labels[1] = new SoftkeyLabel("TRIGGER");
                labels[2] = new SoftkeyLabel("TEMP\nUNITS");
                labels[3] = new SoftkeyLabel("dBm REF");
                labels[4] = new SoftkeyLabel("MORE");
                break;

            case Page.Resolution:
                if (MeterFunctions.HasDisplayResolution(Function))
                {
                    // LOW, MEDIUM, HIGH on F1, F3, F5 like on the meter.
                    for (int level = MeterFunctions.LowestResolutionLevel(Function); level < ResolutionLabels.Length; level++)
                    {
                        labels[level * 2] = new SoftkeyLabel(ResolutionLabels[level], level * 2 == _selected, _answered);
                    }

                    break;
                }

                if (MeterFunctions.IsTemperature(Function))
                {
                    // Temperature: LOW, MEDIUM, HIGH on F1, F2, F3.
                    for (int level = 0; level < ResolutionLabels.Length; level++)
                    {
                        labels[level] = new SoftkeyLabel(ResolutionLabels[level], level == _selected, _answered);
                    }

                    break;
                }

                for (int i = 0; i < NplcLabels.Length; i++)
                {
                    labels[i] = new SoftkeyLabel(NplcLabels[i], i == _selected, _answered);
                }

                break;

            case Page.Trigger:
                // EXT TRIG is a switch of its own, next to the choice between
                // automatic and set delay.
                labels[0] = new SoftkeyLabel("EXT\nTRIG", _answered && _external, _answered);
                labels[1] = new SoftkeyLabel("#\nSAMPLES", _answered && _samples > 1, _answered);
                labels[3] = new SoftkeyLabel("AUTO\nDELAY", _answered && _autoDelay, _answered);
                labels[4] = new SoftkeyLabel("SET\nDELAY", _answered && !_autoDelay, _answered);
                break;

            case Page.TempUnit:
                for (int i = 0; i < TempUnits.Length; i++)
                {
                    labels[i] = new SoftkeyLabel(TempUnits[i].ToString(), i == _selected, _answered);
                }

                break;

            case Page.More:
                // On F3, F4, F5 like on the meter (2026-11-15). Each switch is
                // shown inverse while it is on.
                labels[2] = new SoftkeyLabel("BEEP\nON", _beeper == true, _beeper is not null);

                // The command set of the meter has no command for the continuity
                // threshold. The tooltip says so.
                labels[3] = new SoftkeyLabel("CONTIN\nOHMS", false, false, UiText.TipContinOhms);
                labels[4] = new SoftkeyLabel("HIGH\nINPUT Z", _highInputZ == true, _highInputZ is not null);
                break;

            case Page.DbmRef:
                labels[0] = new SoftkeyLabel("◄", false, _answered && _dbmStart > 0);
                for (int i = 0; i < DbmVisible; i++)
                {
                    int index = _dbmStart + i;
                    labels[i + 1] = new SoftkeyLabel(DbmValues[index].ToString(CultureInfo.InvariantCulture), index == _selected, _answered);
                }

                labels[4] = new SoftkeyLabel("►", false, _answered && _dbmStart + DbmVisible < DbmValues.Length);
                break;
        }

        return labels;
    }

    /// <summary>Opens the first page for the given measurement function.</summary>
    public void Open(string function)
    {
        Function = function;
        Show(Page.Top);
    }

    public void Close()
    {
        if (IsOpen)
        {
            Show(Page.Closed);
        }
    }

    /// <summary>BACK: from a sub page to the first page, from the first page out of the menu.</summary>
    public void Back()
    {
        if (IsOpen)
        {
            Show(_page == Page.Top ? Page.Closed : Page.Top);
        }
    }

    /// <summary>Key F1..F5 (index 0..4) was pressed.</summary>
    public async Task PressAsync(int index)
    {
        if (index < 0 || index > 4 || !Labels()[index].Enabled)
        {
            return;
        }

        switch (_page)
        {
            case Page.Top:
                Page? next = index switch
                {
                    0 => Page.Resolution,
                    1 => Page.Trigger,
                    2 => Page.TempUnit,
                    3 => Page.DbmRef,
                    4 => Page.More,
                    _ => null,
                };
                if (next is { } page)
                {
                    Show(page);
                    await RefreshAsync().ConfigureAwait(true);
                }

                return;

            case Page.Resolution:
                if (MeterFunctions.HasDisplayResolution(Function))
                {
                    // MEDIUM is a value relative to the range, so the range is asked right now.
                    double acRange = double.NaN;
                    if (MeterFunctions.ResolutionNeedsRange(Function, index / 2)
                        && !TryNumber(await _query($"{Function}:RANG?").ConfigureAwait(true), out acRange))
                    {
                        NotAnswered?.Invoke();
                        return;
                    }

                    _send(MeterFunctions.ResolutionCommand(Function, index / 2, acRange));
                    break;
                }

                // Temperature has three levels, each with its integration time.
                double cycles = MeterFunctions.IsTemperature(Function) ? MeterFunctions.TemperatureNplc[index] : NplcValues[index];
                string nplc = cycles.ToString("0.##", CultureInfo.InvariantCulture);
                _send($"{MeterFunctions.NplcPrefix(Function)}:NPLC {nplc}");
                break;

            case Page.Trigger:
                if (index == 0)
                {
                    _send(_external ? "TRIG:SOUR IMM" : "TRIG:SOUR EXT");
                }
                else if (index == 1)
                {
                    if (_askSamples(_samples, MeterFunctions.MaxSamples) is not { } samples)
                    {
                        return; // cancelled
                    }

                    _send($"SAMP:COUN {Math.Clamp(samples, 1, MeterFunctions.MaxSamples).ToString(CultureInfo.InvariantCulture)}");
                }
                else if (index == 3)
                {
                    _send("TRIG:DEL:AUTO ON");
                }
                // Start value: what the meter reports with TRIG:DEL?, also while
                // the delay is automatic. The meter itself shows 0.3 s there.
                else if (_askDelay(_delay) is { } seconds)
                {
                    seconds = Math.Clamp(seconds, 0, MaxDelaySeconds);
                    _send($"TRIG:DEL {seconds.ToString("0.######", CultureInfo.InvariantCulture)}");
                }
                else
                {
                    return; // cancelled
                }

                break;

            case Page.TempUnit:
                _send(MeterFunctions.TempUnitCommand(TempUnits[index]));
                break;

            case Page.More:
                if (index == 2)
                {
                    _send(_beeper == true ? "SYST:BEEP:STAT OFF" : "SYST:BEEP:STAT ON");
                }
                else if (index == 4)
                {
                    _send(_highInputZ == true ? "VOLT:IMP:AUTO OFF" : "VOLT:IMP:AUTO ON");
                }

                break;

            case Page.DbmRef:
                if (index is 0 or 4)
                {
                    _dbmStart = ClampDbmStart(_dbmStart + (index == 0 ? -1 : 1));
                    Changed?.Invoke();
                    return;
                }

                _send($"CALC:DBM:REF {DbmValues[_dbmStart + index - 1].ToString(CultureInfo.InvariantCulture)}");
                break;

            default:
                return;
        }

        // Show what the meter made of the command.
        await RefreshAsync().ConfigureAwait(true);
    }

    private void Show(Page page)
    {
        _page = page;
        _epoch++;
        _answered = false;
        _selected = -1;
        _beeper = null;
        _highInputZ = null;
        Changed?.Invoke();
    }

    /// <summary>Asks the meter for the setting of the open page and shows it.</summary>
    private async Task RefreshAsync()
    {
        int epoch = _epoch;
        bool known = false;
        int selected = -1;

        switch (_page)
        {
            case Page.Resolution:
                if (MeterFunctions.HasDisplayResolution(Function))
                {
                    Task<string?> resolution = _query(MeterFunctions.ResolutionQuery(Function));
                    Task<string?> acRange = _query($"{Function}:RANG?");
                    await Task.WhenAll(resolution, acRange).ConfigureAwait(true);
                    if (TryNumber(resolution.Result, out double volts)
                        && TryNumber(acRange.Result, out double full)
                        && MeterFunctions.ResolutionLevel(Function, volts, full) is { } level)
                    {
                        selected = level * 2;
                        known = true;
                    }

                    break;
                }

                if (TryNumber(await _query($"{MeterFunctions.NplcPrefix(Function)}:NPLC?").ConfigureAwait(true), out double nplc))
                {
                    selected = MeterFunctions.IsTemperature(Function) ? MeterFunctions.TemperatureLevel(nplc) : NearestNplc(nplc);
                    known = true;
                }

                break;

            case Page.Trigger:
                // All queries at once: while the meter waits for a trigger,
                // every new round of queries interrupts that wait.
                Task<string?> source = _query("TRIG:SOUR?");
                Task<string?> count = _query("SAMP:COUN?");
                Task<string?> auto = _query("TRIG:DEL:AUTO?");
                Task<string?> delay = _query("TRIG:DEL?");
                await Task.WhenAll(source, count, auto, delay).ConfigureAwait(true);

                if (epoch == _epoch
                    && source.Result is { } sourceText
                    && auto.Result is { } autoText
                    && TryNumber(count.Result, out double samples)
                    && TryNumber(delay.Result, out double seconds))
                {
                    _external = sourceText.Trim('"', ' ').StartsWith("EXT", StringComparison.OrdinalIgnoreCase);
                    _samples = (int)Math.Clamp(Math.Round(samples), 1, MeterFunctions.MaxSamples);
                    _autoDelay = autoText.Trim() is "1" or "ON";
                    _delay = Math.Max(0, seconds);
                    known = true;
                }

                break;

            case Page.TempUnit:
                if (await _query(MeterFunctions.TempUnitQuery).ConfigureAwait(true) is { } unit)
                {
                    selected = TempUnits.IndexOf(MeterFunctions.ParseTempUnit(unit));
                    known = true;
                }

                break;

            case Page.More:
                Task<string?> beeper = _query("SYST:BEEP:STAT?");
                Task<string?> impedance = _query("VOLT:IMP:AUTO?");
                await Task.WhenAll(beeper, impedance).ConfigureAwait(true);
                if (epoch != _epoch)
                {
                    return;
                }

                // Each switch stands for itself: one that the meter does not answer stays dim.
                _beeper = ParseSwitch(beeper.Result);
                _highInputZ = ParseSwitch(impedance.Result);
                _answered = _beeper is not null || _highInputZ is not null;
                Changed?.Invoke();
                if (_beeper is null || _highInputZ is null)
                {
                    NotAnswered?.Invoke();
                }

                return;

            case Page.DbmRef:
                if (TryNumber(await _query("CALC:DBM:REF?").ConfigureAwait(true), out double ohms))
                {
                    selected = Array.IndexOf(DbmValues, (int)Math.Round(ohms));
                    known = true;
                }

                break;

            default:
                return;
        }

        if (epoch != _epoch)
        {
            return; // the page was left while the meter was asked
        }

        if (known && _page == Page.DbmRef && !_answered && selected >= 0)
        {
            // First answer on this page: bring the active value into view.
            _dbmStart = ClampDbmStart(selected - 1);
        }

        _answered = known;
        _selected = known ? selected : -1;
        Changed?.Invoke();
        if (!known)
        {
            NotAnswered?.Invoke();
        }
    }

    /// <summary>Answer to the query of an on/off setting. Null when there is none.</summary>
    private static bool? ParseSwitch(string? answer) =>
        answer is null ? null : answer.Trim() is "1" or "ON";

    private static int ClampDbmStart(int start) => Math.Clamp(start, 0, DbmValues.Length - DbmVisible);

    private static bool TryNumber(string? text, out double value)
    {
        value = 0;
        return text is not null
            && double.TryParse(text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out value);
    }

    /// <summary>Index of the offered integration time closest to the one the meter reports.</summary>
    private static int NearestNplc(double nplc)
    {
        int best = 0;
        for (int i = 1; i < NplcValues.Length; i++)
        {
            if (Math.Abs(Math.Log10(nplc / NplcValues[i])) < Math.Abs(Math.Log10(nplc / NplcValues[best])))
            {
                best = i;
            }
        }

        return nplc > 0 ? best : -1;
    }
}
