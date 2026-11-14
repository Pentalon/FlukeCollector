using FlukeCollector.Device;
using FlukeCollector.Resources;

namespace FlukeCollector.Menus;

/// <summary>
/// The softkeys F1..F5 of the measurement functions, shown while no menu is
/// open, in the arrangement of the 8846A. Most of them are switches. Their
/// state is not kept here: it comes with the settings the session reads from
/// the meter, so a label is shown inverse only when the meter says the
/// switch is on. The only state of this class is the sub page that is open
/// (FILTER of the ac functions, APERTURE of frequency and period).
/// </summary>
/// <remarks>
/// D FLTR is shown but cannot be used. The digital filter of the meter only
/// works while the meter triggers itself without end. Tested on the meter:
/// entering remote operation sets one trigger per measurement and switches
/// the filter off, and FILT:DIG ON is not accepted in that state. The
/// program reads every value with a trigger of its own (READ?), so the
/// filter is not available to it.
/// </remarks>
internal sealed class FunctionKeys
{
    /// <summary>A softkey that asks for a number: what the entry window shows, and the commands for the entered value.</summary>
    internal sealed record NumberEntry(string Title, string Label, double Current, double Minimum, double Maximum, int Decimals, double Increment, bool Known, Func<double, IReadOnlyList<string>> Commands)
    {
        /// <summary>
        /// Commands for the value entered. None when it is the value the
        /// window started with: no change, no command. That only holds when
        /// the start value came from the meter (Known), not for a default.
        /// </summary>
        public IReadOnlyList<string> CommandsFor(double entered) =>
            Known && Math.Abs(entered - Math.Round(Current, Decimals)) < Math.Pow(10, -Decimals) / 2 ? Array.Empty<string>() : Commands(entered);
    }

    // Filter choices of the ac functions in Hz, in the order of the keys F1..F3.
    private static readonly int[] AcFilters = { 3, 20, 200 };
    private static readonly string[] AcFilterLabels = { "3HZ SLOW", "20HZ", "200HZ" };

    // Gate times of frequency and period in seconds, in the order of the keys F1..F3.
    private static readonly double[] Apertures = { 0.01, 0.1, 1 };
    private static readonly string[] ApertureLabels = { "0.01 SEC", "0.1 SEC", "1 SEC" };

    // The sub page is open, for this function: FILTER in the ac functions,
    // APERTURE in frequency and period. Empty: the keys of the function itself.
    private string _pageFor = string.Empty;

    /// <summary>Path of the open sub page for the display, e.g. "ACV > FILTER". Empty when none is open.</summary>
    public string Title(Reading meter) =>
        !PageOpen(meter) ? string.Empty
        : $"{ReadingFormatter.DisplayName(meter.Function)} > {(MeterFunctions.HasAperture(meter.Function) ? "APERTURE" : "FILTER")}";

    /// <summary>Labels for the function the meter is in. Empty when the function has no softkeys here yet.</summary>
    public SoftkeyLabel[] Labels(Reading meter)
    {
        if (PageOpen(meter))
        {
            var labels = new SoftkeyLabel[5];
            Array.Fill(labels, SoftkeyLabel.None);
            if (MeterFunctions.HasAperture(meter.Function))
            {
                for (int i = 0; i < Apertures.Length; i++)
                {
                    labels[i] = new SoftkeyLabel(ApertureLabels[i], Math.Abs(meter.Aperture - Apertures[i]) < Apertures[i] * 0.1, !double.IsNaN(meter.Aperture));
                }

                return labels;
            }

            for (int i = 0; i < AcFilters.Length; i++)
            {
                labels[i] = new SoftkeyLabel(AcFilterLabels[i], Math.Abs(meter.AcFilter - AcFilters[i]) < 0.5, !double.IsNaN(meter.AcFilter));
            }

            return labels;
        }

        // 2ND MEAS: on while the meter names a second measurement. Locked for
        // functions whose second measurements are not set up here yet.
        SoftkeyLabel secondary = MeterFunctions.HasSecondary(meter.Function)
            ? new SoftkeyLabel("2ND MEAS", !string.IsNullOrEmpty(meter.Secondary), meter.Secondary is not null)
            : new SoftkeyLabel("2ND MEAS", false, false, UiText.TipSecondPending);
        SoftkeyLabel digitalFilter = new("D FLTR", false, false, UiText.TipDigitalFilter);

        if (IsDcVolts(meter.Function))
        {
            // DC volts: RATIO, -, D FLTR, A FLTR, 2ND MEAS
            return new[]
            {
                new SoftkeyLabel("RATIO", MeterFunctions.IsRatio(meter.Function)),
                SoftkeyLabel.None,
                digitalFilter,
                Switch("A FLTR", meter.AnalogFilter),
                secondary,
            };
        }

        // The current functions: which input is in use shows in the range the meter reports.
        bool rangeKnown = !double.IsNaN(meter.Range);
        bool tenAmps = rangeKnown && meter.Range > MeterFunctions.LargestMilliampRange * 1.01;
        SoftkeyLabel milliamps = new("mA", rangeKnown && !tenAmps);
        SoftkeyLabel amps = new("10A", tenAmps);

        if (IsDcCurrent(meter.Function))
        {
            // DC current: mA, 10A, D FLTR, A FLTR, 2ND MEAS
            return new[] { milliamps, amps, digitalFilter, Switch("A FLTR", meter.AnalogFilter), secondary };
        }

        if (meter.Function == "CURR:AC")
        {
            // AC current: mA, 10A, -, FILTER (sub page), 2ND MEAS
            return new[] { milliamps, amps, SoftkeyLabel.None, new SoftkeyLabel("FILTER"), secondary };
        }

        if (meter.Function == "VOLT:AC")
        {
            // AC volts: dB, dBm, -, FILTER (sub page), 2ND MEAS
            return new[]
            {
                new SoftkeyLabel("dB", meter.MathFunction == "DB"),
                new SoftkeyLabel("dBm", meter.MathFunction == "DBM"),
                SoftkeyLabel.None,
                new SoftkeyLabel("FILTER"),
                secondary,
            };
        }

        if (MeterFunctions.IsTemperature(meter.Function))
        {
            // Temperature: 4WIRE, RTD 385, R0, ALPHA, 2ND MEAS (the resistance
            // of the RTD). R0 and ALPHA ask for a value. RTD 385 is on while
            // the meter uses the standard type, and sets it again.
            return new[]
            {
                new SoftkeyLabel("4WIRE", meter.Function == "TEMP:FRTD"),
                Switch("RTD 385", meter.Rtd385),
                new SoftkeyLabel("R0"),
                new SoftkeyLabel("ALPHA"),
                secondary,
            };
        }

        if (MeterFunctions.HasAperture(meter.Function))
        {
            // Frequency: APERTURE (sub page), -, -, -, 2ND MEAS (the period).
            // Period: APERTURE only, the meter has no second measurement there.
            return new[]
            {
                new SoftkeyLabel("APERTURE"),
                SoftkeyLabel.None,
                SoftkeyLabel.None,
                SoftkeyLabel.None,
                meter.Function == "FREQ" ? secondary : SoftkeyLabel.None,
            };
        }

        if (meter.Function == "DIOD")
        {
            // Diode test: 5V, 10V, -, 1mA, 0.1mA. Largest voltage and test
            // current, as the meter reports them. Continuity has no softkeys.
            bool known = !double.IsNaN(meter.DiodeVolts) && !double.IsNaN(meter.DiodeAmps);
            bool highVoltage = meter.DiodeVolts > 7.5;
            bool lowCurrent = meter.DiodeAmps < 0.0005;
            return new[]
            {
                new SoftkeyLabel("5V", known && !highVoltage, known),
                new SoftkeyLabel("10V", known && highVoltage, known),
                SoftkeyLabel.None,
                new SoftkeyLabel("1mA", known && !lowCurrent, known),
                new SoftkeyLabel("0.1mA", known && lowCurrent, known),
            };
        }

        if (meter.Function is "RES" or "FRES")
        {
            // Resistance: 2W 2X4W, 4WIRE, D FLTR, A FLTR, -. The first one
            // measures through the two input terminals: two-wire with normal
            // leads, four-wire with the 2x4 leads of the meter. 4WIRE uses the
            // separate sense terminals.
            return new[]
            {
                new SoftkeyLabel("2W 2X4W", meter.Function == "RES"),
                new SoftkeyLabel("4WIRE", meter.Function == "FRES"),
                digitalFilter,
                Switch("A FLTR", meter.AnalogFilter),
                SoftkeyLabel.None,
            };
        }

        return Array.Empty<SoftkeyLabel>();
    }

    /// <summary>
    /// The key F1..F5 (index 0..4) asks for a number: R0 and ALPHA of the
    /// temperature function. Null for all other keys.
    /// </summary>
    public NumberEntry? Entry(int index, Reading meter)
    {
        if (!MeterFunctions.IsTemperature(meter.Function) || PageOpen(meter))
        {
            return null;
        }

        // A value of its own only counts with the custom type.
        string function = meter.Function;
        IReadOnlyList<string> Custom(string command) =>
            meter.Rtd385 == false ? new[] { command } : new[] { MeterFunctions.RtdCustomCommand(function), command };

        return index switch
        {
            2 => new NumberEntry(
                UiText.R0Title,
                string.Format(UiText.LabelR0, MeterFunctions.RtdMinR0, MeterFunctions.RtdMaxR0),
                double.IsNaN(meter.RtdR0) ? MeterFunctions.RtdDefaultR0 : meter.RtdR0,
                MeterFunctions.RtdMinR0, MeterFunctions.RtdMaxR0, 2, 1, !double.IsNaN(meter.RtdR0),
                value => Custom(MeterFunctions.RtdR0Command(function, value))),
            3 => new NumberEntry(
                UiText.AlphaTitle,
                string.Format(UiText.LabelAlpha, MeterFunctions.RtdMinAlpha, MeterFunctions.RtdMaxAlpha),
                double.IsNaN(meter.RtdAlpha) ? MeterFunctions.RtdDefaultAlpha : meter.RtdAlpha,
                MeterFunctions.RtdMinAlpha, MeterFunctions.RtdMaxAlpha, 8, 0.00001, !double.IsNaN(meter.RtdAlpha),
                value => Custom(MeterFunctions.RtdAlphaCommand(function, value))),
            _ => null,
        };
    }

    /// <summary>
    /// Key F1..F5 (index 0..4) was pressed. Returns the commands for the
    /// meter; empty when the key only opens a page or does nothing.
    /// </summary>
    public IReadOnlyList<string> Press(int index, Reading meter)
    {
        SoftkeyLabel[] labels = Labels(meter);
        if (index < 0 || index >= labels.Length || !labels[index].Enabled)
        {
            return Array.Empty<string>();
        }

        if (PageOpen(meter))
        {
            return new[]
            {
                MeterFunctions.HasAperture(meter.Function)
                    ? MeterFunctions.ApertureCommand(meter.Function, Apertures[index])
                    : MeterFunctions.AcFilterCommand(AcFilters[index]),
            };
        }

        if (meter.Function == "DIOD")
        {
            // Voltage and current go to the meter in one command: the key
            // changes its half, the other half stays as the meter reported it.
            bool highVoltage = index switch { 0 => false, 1 => true, _ => meter.DiodeVolts > 7.5 };
            bool lowCurrent = index switch { 3 => false, 4 => true, _ => meter.DiodeAmps < 0.0005 };
            return new[] { MeterFunctions.DiodeCommand(lowCurrent, highVoltage) };
        }

        if (index == 4)
        {
            // 2ND MEAS steps through the second measurements of the function, then off.
            return new[] { MeterFunctions.SecondaryCommand(MeterFunctions.NextSecondary(meter.Function, meter.Secondary)) };
        }

        if (MeterFunctions.IsTemperature(meter.Function))
        {
            return index switch
            {
                0 => new[] { MeterFunctions.FunctionCommand(meter.Function == "TEMP:FRTD" ? "TEMP:RTD" : "TEMP:FRTD") },
                1 => new[] { MeterFunctions.Rtd385Command(meter.Function) },
                _ => Array.Empty<string>(), // R0 and ALPHA ask for a value: see Entry
            };
        }

        if (MeterFunctions.HasAperture(meter.Function))
        {
            if (index == 0)
            {
                _pageFor = meter.Function;
            }

            return Array.Empty<string>();
        }

        if (IsDcCurrent(meter.Function))
        {
            return index switch
            {
                0 => MeterFunctions.CurrentInputCommands(meter.Function, tenAmps: false, meter.AutoRange),
                1 => MeterFunctions.CurrentInputCommands(meter.Function, tenAmps: true, meter.AutoRange),
                3 => new[] { MeterFunctions.AnalogFilterCommand("CURR:DC", meter.AnalogFilter != true) },
                _ => Array.Empty<string>(),
            };
        }

        if (meter.Function is "RES" or "FRES")
        {
            return index switch
            {
                0 when meter.Function != "RES" => new[] { MeterFunctions.FunctionCommand("RES") },
                1 when meter.Function != "FRES" => new[] { MeterFunctions.FunctionCommand("FRES") },
                3 => new[] { MeterFunctions.AnalogFilterCommand(meter.Function, meter.AnalogFilter != true) },
                _ => Array.Empty<string>(),
            };
        }

        if (meter.Function == "CURR:AC")
        {
            if (index == 3)
            {
                _pageFor = meter.Function;
                return Array.Empty<string>();
            }

            return index is 0 or 1
                ? MeterFunctions.CurrentInputCommands(meter.Function, tenAmps: index == 1, meter.AutoRange)
                : Array.Empty<string>();
        }

        if (IsDcVolts(meter.Function))
        {
            return index switch
            {
                // RATIO is a function of its own: dc volts at the input divided by dc volts at the sense terminals.
                0 => new[] { MeterFunctions.FunctionCommand(MeterFunctions.IsRatio(meter.Function) ? "VOLT:DC" : "VOLT:DC:RAT") },
                3 => new[] { MeterFunctions.AnalogFilterCommand("VOLT:DC", meter.AnalogFilter != true) },
                _ => Array.Empty<string>(),
            };
        }

        switch (index)
        {
            case 0:
                return meter.MathFunction == "DB" ? new[] { MeterFunctions.MathOffCommand } : MeterFunctions.DecibelOnCommands(dbm: false);
            case 1:
                return meter.MathFunction == "DBM" ? new[] { MeterFunctions.MathOffCommand } : MeterFunctions.DecibelOnCommands(dbm: true);
            case 3:
                _pageFor = meter.Function;
                return Array.Empty<string>();
            default:
                return Array.Empty<string>();
        }
    }

    /// <summary>BACK: leaves the open sub page. False when none was open.</summary>
    public bool Back()
    {
        if (_pageFor.Length == 0)
        {
            return false;
        }

        _pageFor = string.Empty;
        return true;
    }

    /// <summary>Closes an open sub page, e.g. when a menu takes over the softkeys.</summary>
    public void Reset() => _pageFor = string.Empty;

    // The page belongs to the function it was opened in: a change of the function closes it.
    private bool PageOpen(Reading meter)
    {
        if (_pageFor.Length > 0 && _pageFor != meter.Function)
        {
            _pageFor = string.Empty;
        }

        return _pageFor.Length > 0;
    }

    private static bool IsDcCurrent(string function) => function is "CURR" or "CURR:DC";

    private static bool IsDcVolts(string function) =>
        function is "VOLT" or "VOLT:DC" || MeterFunctions.IsRatio(function);

    /// <summary>A switch: inverse while on, dim while the meter has not reported its state.</summary>
    private static SoftkeyLabel Switch(string text, bool? state) => new(text, state == true, state is not null);
}
