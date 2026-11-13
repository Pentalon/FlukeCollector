using System.Globalization;
using FlukeCollector.Device;

namespace FlukeCollector.Menus;

/// <summary>
/// The softkey menu behind MEAS SETUP, in the arrangement of the 8846A:
/// RESOLUTN, TRIGGER, TEMP UNITS, dBm REF, MORE. The class only knows the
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

    private Page _page = Page.Closed;

    // Counts the page changes. An answer that arrives for an earlier page is dropped.
    private int _epoch;

    // The meter has reported the setting of the current page.
    private bool _answered;
    private int _selected = -1;
    private bool _autoDelay;
    private double _delay;
    private int _dbmStart;

    /// <param name="query">Asks the meter. Null when it does not answer.</param>
    /// <param name="send">Sends a command that has no answer.</param>
    /// <param name="askDelay">Asks the user for a trigger delay in seconds, starting from the given value. Null when cancelled.</param>
    public MeasSetupMenu(Func<string, Task<string?>> query, Action<string> send, Func<double, double?> askDelay)
    {
        _query = query;
        _send = send;
        _askDelay = askDelay;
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
        Page.Trigger => _answered && !_autoDelay
            ? $"MEAS > TRIGGER   DELAY {_delay.ToString("0.######", CultureInfo.InvariantCulture)} s"
            : "MEAS > TRIGGER",
        Page.TempUnit => "MEAS > TEMP UNIT",
        Page.DbmRef => "MEAS > dBm REF",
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
                labels[0] = new SoftkeyLabel("RESOLUTN\n#DIG PLC", false, MeterFunctions.NplcPrefix(Function) is not null);
                labels[1] = new SoftkeyLabel("TRIGGER");
                labels[2] = new SoftkeyLabel("TEMP\nUNITS");
                labels[3] = new SoftkeyLabel("dBm REF");
                labels[4] = new SoftkeyLabel("MORE", false, false); // second page of the meter, not known yet
                break;

            case Page.Resolution:
                for (int i = 0; i < NplcLabels.Length; i++)
                {
                    labels[i] = new SoftkeyLabel(NplcLabels[i], i == _selected, _answered);
                }

                break;

            case Page.Trigger:
                // The program triggers every measurement itself, one reading
                // per trigger. External trigger and sample count would stop that.
                labels[0] = new SoftkeyLabel("EXT\nTRIG", false, false);
                labels[1] = new SoftkeyLabel("#\nSAMPLES", false, false);
                labels[3] = new SoftkeyLabel("AUTO\nDELAY", _answered && _autoDelay, _answered);
                labels[4] = new SoftkeyLabel("SET\nDELAY", _answered && !_autoDelay, _answered);
                break;

            case Page.TempUnit:
                for (int i = 0; i < TempUnits.Length; i++)
                {
                    labels[i] = new SoftkeyLabel(TempUnits[i].ToString(), i == _selected, _answered);
                }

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
                    _ => null,
                };
                if (next is { } page)
                {
                    Show(page);
                    await RefreshAsync().ConfigureAwait(true);
                }

                return;

            case Page.Resolution:
                string nplc = NplcValues[index].ToString("0.##", CultureInfo.InvariantCulture);
                _send($"{MeterFunctions.NplcPrefix(Function)}:NPLC {nplc}");
                break;

            case Page.Trigger:
                if (index == 3)
                {
                    _send("TRIG:DEL:AUTO ON");
                }
                else if (_askDelay(_autoDelay ? 0 : _delay) is { } seconds)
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
                if (TryNumber(await _query($"{MeterFunctions.NplcPrefix(Function)}:NPLC?").ConfigureAwait(true), out double nplc))
                {
                    selected = NearestNplc(nplc);
                    known = true;
                }

                break;

            case Page.Trigger:
                string? auto = await _query("TRIG:DEL:AUTO?").ConfigureAwait(true);
                if (auto is null || epoch != _epoch)
                {
                    break;
                }

                bool isAuto = auto.Trim() is "1" or "ON";
                double delay = 0;
                if (!isAuto && !TryNumber(await _query("TRIG:DEL?").ConfigureAwait(true), out delay))
                {
                    break;
                }

                if (epoch == _epoch)
                {
                    _autoDelay = isAuto;
                    _delay = delay;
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
