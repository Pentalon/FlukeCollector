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
            Switch("D FLTR", meter.DigitalFilter),
            Switch("A FLTR", meter.AnalogFilter),

            // How the meter reports a second measurement over the interface is not known yet.
            new SoftkeyLabel("2ND MEAS", false, false, UiText.TipSecondMeas),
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
            2 => new[] { MeterFunctions.DigitalFilterCommand("VOLT:DC", meter.DigitalFilter != true) },
            3 => new[] { MeterFunctions.AnalogFilterCommand("VOLT:DC", meter.AnalogFilter != true) },
            _ => Array.Empty<string>(),
        };
    }

    private static bool IsDcVolts(string function) =>
        function is "VOLT" or "VOLT:DC" || MeterFunctions.IsRatio(function);

    /// <summary>A switch: inverse while on, dim while the meter has not reported its state.</summary>
    private static SoftkeyLabel Switch(string text, bool? state) => new(text, state == true, state is not null);
}
