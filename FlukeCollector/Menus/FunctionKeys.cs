using FlukeCollector.Device;
using FlukeCollector.Resources;

namespace FlukeCollector.Menus;

/// <summary>
/// The softkeys F1..F5 of the measurement functions, shown while no menu is
/// open, in the arrangement of the 8846A. All of them are switches without a
/// sub menu. Their state is not kept here: it comes with the settings the
/// session reads from the meter, so a label is shown inverse only when the
/// meter says the switch is on.
/// </summary>
/// <remarks>
/// D FLTR is shown but cannot be used. The digital filter of the meter only
/// works while the meter triggers itself without end. Tested on the meter:
/// entering remote operation sets one trigger per measurement and switches
/// the filter off, and FILT:DIG ON is not accepted in that state. The
/// program reads every value with a trigger of its own (READ?), so the
/// filter is not available to it.
/// </remarks>
internal static class FunctionKeys
{
    /// <summary>Labels for the function the meter is in. Empty when the function has no softkeys here yet.</summary>
    public static SoftkeyLabel[] Labels(Reading meter)
    {
        if (!IsDcVolts(meter.Function))
        {
            return Array.Empty<SoftkeyLabel>();
        }

        // DC volts: RATIO, -, D FLTR, A FLTR, 2ND MEAS
        return new[]
        {
            new SoftkeyLabel("RATIO", MeterFunctions.IsRatio(meter.Function)),
            SoftkeyLabel.None,
            new SoftkeyLabel("D FLTR", false, false, UiText.TipDigitalFilter),
            Switch("A FLTR", meter.AnalogFilter),

            // On while the meter names a function for the second measurement.
            new SoftkeyLabel("2ND MEAS", !string.IsNullOrEmpty(meter.Secondary), meter.Secondary is not null),
        };
    }

    /// <summary>Commands for the key F1..F5 (index 0..4). Empty when the key does nothing.</summary>
    public static IReadOnlyList<string> Press(int index, Reading meter)
    {
        SoftkeyLabel[] labels = Labels(meter);
        if (index < 0 || index >= labels.Length || !labels[index].Enabled)
        {
            return Array.Empty<string>();
        }

        return index switch
        {
            // RATIO is a function of its own: dc volts at the input divided by dc volts at the sense terminals.
            0 => new[] { MeterFunctions.FunctionCommand(MeterFunctions.IsRatio(meter.Function) ? "VOLT:DC" : "VOLT:DC:RAT") },
            3 => new[] { MeterFunctions.AnalogFilterCommand("VOLT:DC", meter.AnalogFilter != true) },

            // For dc volts there is one second measurement, so the key switches it on and off.
            4 => new[] { MeterFunctions.SecondaryCommand(string.IsNullOrEmpty(meter.Secondary) ? MeterFunctions.SecondaryFor(meter.Function) : null) },
            _ => Array.Empty<string>(),
        };
    }

    private static bool IsDcVolts(string function) =>
        function is "VOLT" or "VOLT:DC" || MeterFunctions.IsRatio(function);

    /// <summary>A switch: inverse while on, dim while the meter has not reported its state.</summary>
    private static SoftkeyLabel Switch(string text, bool? state) => new(text, state == true, state is not null);
}
