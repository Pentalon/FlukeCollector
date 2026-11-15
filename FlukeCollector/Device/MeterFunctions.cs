using System.Globalization;

namespace FlukeCollector.Device;

/// <summary>
/// What the program knows about the measurement functions of the 8846A:
/// which key selects which function, and which ranges a function has.
/// Function names are the short forms the meter reports with FUNC?.
/// </summary>
internal static class MeterFunctions
{
    // Ranges in base units (V, A, Ohm, F), from the data sheet of the 8846A.
    // A value the meter does not have is harmless: it takes the next range
    // that covers the value.
    private static readonly double[] Volts = { 0.1, 1, 10, 100, 1000 };
    private static readonly double[] Amps = { 1e-4, 1e-3, 1e-2, 0.1, 0.4, 1, 3, 10 };
    private static readonly double[] Ohms = { 10, 100, 1e3, 1e4, 1e5, 1e6, 1e7, 1e8, 1e9 };
    private static readonly double[] Farads = { 1e-9, 1e-8, 1e-7, 1e-6, 1e-5, 1e-4, 1e-3, 1e-2, 0.1 };

    /// <summary>
    /// SCPI path for the range commands of a function, e.g. VOLT:DC for
    /// VOLT:DC:RANG. Null for functions without a selectable range.
    /// </summary>
    public static string? RangePrefix(string function) => function switch
    {
        "VOLT" or "VOLT:DC" or "VOLT:RAT" or "VOLT:DC:RAT" => "VOLT:DC",
        "VOLT:AC" => "VOLT:AC",
        "CURR" or "CURR:DC" => "CURR:DC",
        "CURR:AC" => "CURR:AC",
        "RES" => "RES",
        "FRES" => "FRES",
        "CAP" => "CAP",
        _ => null,
    };

    private static double[] Ranges(string function) => function switch
    {
        "VOLT" or "VOLT:DC" or "VOLT:AC" => Volts,
        "CURR" or "CURR:DC" or "CURR:AC" => Amps,
        "RES" or "FRES" => Ohms,
        "CAP" => Farads,
        _ => Array.Empty<double>(),
    };

    /// <summary>Next range above or below the current one. Null at the end of the list or when unknown.</summary>
    public static double? NextRange(string function, double current, bool up)
    {
        if (double.IsNaN(current))
        {
            return null;
        }

        double[] ranges = Ranges(function);
        if (up)
        {
            foreach (double range in ranges)
            {
                if (range > current * 1.001)
                {
                    return range;
                }
            }
        }
        else
        {
            for (int i = ranges.Length - 1; i >= 0; i--)
            {
                if (ranges[i] < current * 0.999)
                {
                    return ranges[i];
                }
            }
        }

        return null;
    }

    /// <summary>Command that selects a fixed range.</summary>
    public static string? RangeCommand(string function, double range)
    {
        string? prefix = RangePrefix(function);
        return prefix is null ? null : $"{prefix}:RANG {range.ToString("G6", CultureInfo.InvariantCulture)}";
    }

    /// <summary>Command that switches autoranging on.</summary>
    public static string? AutoRangeCommand(string function)
    {
        string? prefix = RangePrefix(function);
        return prefix is null ? null : $"{prefix}:RANG:AUTO ON";
    }

    /// <summary>
    /// Function a front panel key selects. Keys with two functions switch to
    /// the second one when the first is already active.
    /// </summary>
    public static string? ForKey(string key, string current) => key switch
    {
        "DCV" => "VOLT:DC",
        "ACV" => "VOLT:AC",
        "DCI" => "CURR:DC",
        "ACI" => "CURR:AC",
        "Ω" => current == "RES" ? "FRES" : "RES",
        "CONT\nDIODE" => current == "CONT" ? "DIOD" : "CONT",
        "FREQ\nPERIOD" => current == "FREQ" ? "PER" : "FREQ",
        "CAP" => "CAP",
        "TEMP" => current is "TEMP" or "TEMP:RTD" ? "TEMP:FRTD" : "TEMP:RTD",
        _ => null,
    };

    /// <summary>
    /// SCPI path for the integration time (NPLC) of a function. Null for
    /// functions that are not measured with an integration time in power line cycles.
    /// </summary>
    public static string? NplcPrefix(string function) => function switch
    {
        "VOLT" or "VOLT:DC" or "VOLT:RAT" or "VOLT:DC:RAT" => "VOLT:DC",
        "CURR" or "CURR:DC" => "CURR:DC",
        "RES" => "RES",
        "FRES" => "FRES",
        "TEMP" or "TEMP:RTD" => "TEMP:RTD", // TEMP:NPLC without RTD is a syntax error on the meter
        "TEMP:FRTD" => "TEMP:FRTD",
        _ => null,
    };

    /// <summary>
    /// Temperature: the meter offers LOW, MEDIUM, HIGH (1, 2, 3 decimals)
    /// instead of the five integration times. Over the interface that is the
    /// integration time: readings come with 2 decimals at 1 PLC and with 3
    /// at 10 PLC. Integration times of the three levels, 0 = LOW.
    /// </summary>
    public static readonly double[] TemperatureNplc = { 0.02, 1, 10 };

    /// <summary>Level 0 = LOW, 1 = MEDIUM, 2 = HIGH for the integration time of the temperature function.</summary>
    public static int TemperatureLevel(double nplc) => nplc < 0.1 ? 0 : nplc < 5 ? 1 : 2;

    /// <summary>DC voltage ratio: volts at the input divided by volts at the sense terminals. The meter may name it short or long.</summary>
    public static bool IsRatio(string function) => function is "VOLT:RAT" or "VOLT:DC:RAT";

    /// <summary>
    /// SCPI path of the analog filter of a function. Only the dc functions
    /// have one, the same ones that have an integration time. Null for the others.
    /// </summary>
    public static string? FilterPrefix(string function) => IsTemperature(function) ? null : NplcPrefix(function);

    /// <summary>Analog filter (A FLTR) of a dc function on or off.</summary>
    public static string AnalogFilterCommand(string prefix, bool on) => $"{prefix}:FILT {(on ? "ON" : "OFF")}";

    public static string AnalogFilterQuery(string prefix) => $"{prefix}:FILT?";

    public const string SecondaryQuery = "FUNC2?";

    /// <summary>Query for the value of the second measurement that belongs to the last reading.</summary>
    public const string SecondaryValueQuery = "FETC2?";

    /// <summary>Switches the second measurement to the given function, or off with null.</summary>
    public static string SecondaryCommand(string? function) => $"FUNC2 \"{function ?? "NONE"}\"";

    /// <summary>
    /// Function from the answer to FUNC2?. The meter answers "NONe" while
    /// the second measurement is off: that gives an empty string.
    /// </summary>
    public static string ParseSecondary(string answer)
    {
        string text = answer.Trim('"', ' ').ToUpperInvariant();
        return text == "NONE" ? string.Empty : text;
    }

    /// <summary>
    /// The second measurements 2ND MEAS steps through for a function, in the
    /// order of the meter. DC volts: the ac voltage riding on it. AC volts:
    /// the dc voltage below it, then the frequency. DC current: the ac
    /// current riding on it, the dc voltage, then the power (volts times
    /// amps). AC current: the dc current below it, then the frequency. The
    /// names for dc current were read from the meter with FUNC2?.
    /// </summary>
    private static string[] SecondaryCycle(string function) => function switch
    {
        "VOLT" or "VOLT:DC" or "VOLT:RAT" or "VOLT:DC:RAT" => new[] { "VOLT:AC" },
        "VOLT:AC" => new[] { "VOLT:DC", "FREQ" },
        "CURR" or "CURR:DC" => new[] { "CURR:AC", "VOLT:DC", "POW" },
        "CURR:AC" => new[] { "CURR:DC", "FREQ" },
        "TEMP" or "TEMP:RTD" => new[] { "RES" }, // temperature shows the resistance of the RTD
        "TEMP:FRTD" => new[] { "FRES" },
        "FREQ" => new[] { "PER" }, // period has no second measurement: the meter answers 223 Function/2nd func mismatch
        _ => Array.Empty<string>(),
    };

    /// <summary>True when the second measurements of the function are known here, so 2ND MEAS can be used.</summary>
    public static bool HasSecondary(string function) => SecondaryCycle(function).Length > 0;

    /// <summary>
    /// Largest range of the mA input in A. The current functions have two
    /// inputs: mA for the ranges up to this one, 10A for the ranges above.
    /// The meter has no command to choose the input. It follows from the
    /// range, so the softkeys mA and 10A set a range of their input.
    /// </summary>
    public const double LargestMilliampRange = 0.4;

    /// <summary>Largest range of the 10A input in A.</summary>
    public const double LargestAmpRange = 10;

    /// <summary>
    /// Commands that move a current function to the mA or the 10A input: the
    /// largest range of that input, and autoranging again when it was on.
    /// </summary>
    public static IReadOnlyList<string> CurrentInputCommands(string function, bool tenAmps, bool autoRange)
    {
        var commands = new List<string>();
        if (RangeCommand(function, tenAmps ? LargestAmpRange : LargestMilliampRange) is { } range)
        {
            commands.Add(range);
            if (autoRange && AutoRangeCommand(function) is { } auto)
            {
                commands.Add(auto);
            }
        }

        return commands;
    }

    /// <summary>
    /// What the next press of 2ND MEAS selects: the function after the
    /// current one, the first when it is off, null (off) after the last.
    /// </summary>
    public static string? NextSecondary(string function, string? current)
    {
        string[] cycle = SecondaryCycle(function);
        if (string.IsNullOrEmpty(current))
        {
            return cycle.Length > 0 ? cycle[0] : null;
        }

        // The meter may name the dc functions short (VOLT for VOLT:DC).
        string now = current is "VOLT" ? "VOLT:DC" : current is "CURR" ? "CURR:DC" : current;
        int index = Array.IndexOf(cycle, now);
        return index >= 0 && index + 1 < cycle.Length ? cycle[index + 1] : null;
    }

    /// <summary>Most samples per trigger the meter accepts.</summary>
    public const int MaxSamples = 50000;

    /// <summary>
    /// Estimated time for one sample in seconds: trigger delay plus
    /// integration time. Assumes 50 Hz mains and autozero (two integrations
    /// per sample). Functions without integration time (AC, frequency,
    /// capacitance ...) are taken as half a second.
    /// </summary>
    public static double SampleSeconds(double nplc, double delay) =>
        Math.Max(0, delay) + (double.IsNaN(nplc) ? 0.5 : 0.04 * nplc + 0.01);

    public static bool IsTemperature(string function) => function.StartsWith("TEMP", StringComparison.Ordinal);

    public const string TempUnitQuery = "UNIT:TEMP?";

    /// <summary>Command that sets the unit for temperatures: C, F or K.</summary>
    public static string TempUnitCommand(char unit) => $"UNIT:TEMP {unit}";

    /// <summary>Unit from the answer to UNIT:TEMP?. The meter may answer short (F) or long (FAR).</summary>
    public static char ParseTempUnit(string answer)
    {
        string text = answer.Trim('"', ' ').ToUpperInvariant();
        return text.Length > 0 && text[0] is 'F' or 'K' ? text[0] : 'C';
    }

    /// <summary>Commands that switch the zero (null) function on: the next reading becomes the reference.</summary>
    public static readonly string[] ZeroOnCommands = { "CALC:FUNC NULL", "CALC:STAT ON" };

    public const string ZeroOffCommand = "CALC:STAT OFF";

    /// <summary>Switches off whichever math function is on (zero, dB, dBm).</summary>
    public const string MathOffCommand = "CALC:STAT OFF";

    /// <summary>
    /// Commands that switch dB or dBm on. dB shows the change against the
    /// first reading taken after switching on, dBm the power into the
    /// reference impedance set under MEAS SETUP.
    /// </summary>
    public static string[] DecibelOnCommands(bool dbm) => new[] { dbm ? "CALC:FUNC DBM" : "CALC:FUNC DB", "CALC:STAT ON" };

    /// <summary>
    /// Math function from the answer to CALC:FUNC?: NULL, DB, DBM or another
    /// one the meter knows (e.g. the limit test), in capitals.
    /// </summary>
    public static string ParseMath(string answer) => answer.Trim('"', ' ').ToUpperInvariant();

    /// <summary>Query for the configuration of the active function. In the diode test it carries voltage and current.</summary>
    public const string ConfigurationQuery = "CONF?";

    /// <summary>
    /// Sets test current and voltage of the diode test. The meter takes both
    /// in one command, as switches: low current on means 0.1 mA instead of
    /// 1 mA, high voltage on means 10 V instead of 5 V (tested on the meter).
    /// </summary>
    public static string DiodeCommand(bool lowCurrent, bool highVoltage) =>
        $"CONF:DIOD {(lowCurrent ? "ON" : "OFF")},{(highVoltage ? "ON" : "OFF")}";

    /// <summary>
    /// Voltage and current of the diode test from the answer to CONF?, which
    /// the meter gives as "DIOD +5.000000E+00,+1.000000E-03". False for any other answer.
    /// </summary>
    public static bool TryParseDiode(string answer, out double volts, out double amps)
    {
        volts = double.NaN;
        amps = double.NaN;
        string text = answer.Trim('"', ' ');
        if (!text.StartsWith("DIOD", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        string[] parts = text[4..].Split(',');
        return parts.Length == 2
            && double.TryParse(parts[0].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out volts)
            && double.TryParse(parts[1].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out amps);
    }

    /// <summary>The ac functions have a filter that is chosen by the lowest frequency to measure.</summary>
    public static bool HasAcFilter(string function) => function is "VOLT:AC" or "CURR:AC";

    /// <summary>
    /// AC volts, AC current and capacitance have no integration time to
    /// choose. RESOLUTN there (LOW, MEDIUM, HIGH) only sets how many digits
    /// are displayed; capacitance has MEDIUM and HIGH only.
    /// </summary>
    public static bool HasDisplayResolution(string function) => function is "VOLT:AC" or "CURR:AC" or "CAP";

    /// <summary>Coarsest level a function offers: 0 = LOW, for capacitance 1 = MEDIUM. The finest is always 2 = HIGH.</summary>
    public static int LowestResolutionLevel(string function) => function == "CAP" ? 1 : 0;

    // Digits of the finest resolution, as the power of ten between range and
    // resolution: ac 6 (100 mV range: 1E-7), capacitance 3 (1 nF range: 1E-12).
    private static int FinestResolutionDigits(string function) => function == "CAP" ? 3 : 6;

    public static string ResolutionQuery(string function) => $"{function}:RES?";

    /// <summary>
    /// Sets the displayed digits: level 0 = LOW, 1 = MEDIUM, 2 = HIGH. The
    /// meter takes the resolution in the unit of the function: MIN is the
    /// finest, MAX the coarsest the function offers. MEDIUM of the ac
    /// functions lies between them and needs the range.
    /// </summary>
    public static string ResolutionCommand(string function, int level, double range)
    {
        if (level >= 2)
        {
            return $"{function}:RES MIN";
        }

        if (level <= LowestResolutionLevel(function))
        {
            return $"{function}:RES MAX";
        }

        double resolution = range * Math.Pow(10, -(FinestResolutionDigits(function) - 1));
        return $"{function}:RES {resolution.ToString("0.###E+0", CultureInfo.InvariantCulture)}";
    }

    /// <summary>True when the command for this level needs the range (MEDIUM of the ac functions).</summary>
    public static bool ResolutionNeedsRange(string function, int level) =>
        level < 2 && level > LowestResolutionLevel(function);

    /// <summary>Level 0..2 from the resolution and the range the meter reports. Null when one of them is unknown.</summary>
    public static int? ResolutionLevel(string function, double resolution, double range)
    {
        if (!(resolution > 0) || !(range > 0))
        {
            return null;
        }

        double below = FinestResolutionDigits(function) + Math.Log10(resolution / range); // 0 = finest, 1 = one digit less
        int level = below < 0.5 ? 2 : below < 1.5 ? 1 : 0;
        return Math.Max(level, LowestResolutionLevel(function));
    }

    public const string AcFilterQuery = "DET:BAND?";

    /// <summary>Sets the filter of the ac functions: 3, 20 or 200 Hz.</summary>
    public static string AcFilterCommand(int hertz) => $"DET:BAND {hertz}";

    /// <summary>
    /// Start of the commands for the RTD of the temperature function: the
    /// settings exist once for two-wire (RTD) and once for four-wire (FRTD).
    /// </summary>
    public static string RtdPrefix(string function) => function == "TEMP:FRTD" ? "TEMP:FRTD" : "TEMP:RTD";

    public static string RtdTypeQuery(string function) => $"{RtdPrefix(function)}:TYP?";

    public static string RtdR0Query(string function) => $"{RtdPrefix(function)}:R0?";

    public static string RtdAlphaQuery(string function) => $"{RtdPrefix(function)}:ALPH?";

    /// <summary>Standard type PT100 385: R0 = 100 Ohm, alpha = 0.00385055.</summary>
    public static string Rtd385Command(string function) => $"{RtdPrefix(function)}:TYP PT100_385";

    /// <summary>Custom type: the meter calculates with the values set for R0 and alpha.</summary>
    public static string RtdCustomCommand(string function) => $"{RtdPrefix(function)}:TYP CUST1";

    public static string RtdR0Command(string function, double ohms) =>
        $"{RtdPrefix(function)}:R0 {ohms.ToString("0.00", CultureInfo.InvariantCulture)}";

    public static string RtdAlphaCommand(string function, double alpha) =>
        $"{RtdPrefix(function)}:ALPH {alpha.ToString("0.00000000", CultureInfo.InvariantCulture)}";

    /// <summary>Answer to TYP?: 385 or CUSTOM. Null when it is neither.</summary>
    public static bool? ParseRtd385(string answer)
    {
        string text = answer.Trim().Trim('"').ToUpperInvariant();
        return text.Contains("385") ? true : text.Contains("CUST") || text.Contains("392") ? false : null;
    }

    public const double RtdDefaultR0 = 100;
    public const double RtdDefaultAlpha = 0.00385055;

    // Limits for the entry. Alpha from the programmers manual; R0 by the
    // entry field of the meter (0000.00), the meter itself decides.
    public const double RtdMinR0 = 1;
    public const double RtdMaxR0 = 9999.99;
    public const double RtdMinAlpha = 0.00374;
    public const double RtdMaxAlpha = 0.00393;

    /// <summary>Frequency and period have a gate time (aperture): the longer, the more digits.</summary>
    public static bool HasAperture(string function) => function is "FREQ" or "PER";

    public static string ApertureQuery(string function) => $"{function}:APER?";

    /// <summary>Sets the gate time of frequency or period: 0.01, 0.1 or 1 second.</summary>
    public static string ApertureCommand(string function, double seconds) =>
        $"{function}:APER {seconds.ToString("0.##", CultureInfo.InvariantCulture)}";

    /// <summary>Command that selects a function. Other settings of the meter stay as they are.</summary>
    public static string FunctionCommand(string function) => $"FUNC \"{function}\"";
}
