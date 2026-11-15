using System.Globalization;

namespace FlukeCollector.Device;

/// <summary>Turns a reading into the text for the display.</summary>
internal static class ReadingFormatter
{
    public const string Overload = "OVERLOAD";

    public const string Underload = "UNDERLOAD";

    /// <summary>Shown in continuity and diode test when nothing conducts.</summary>
    public const string Open = "OPEN";

    /// <summary>Number of significant digits, like the 6 1/2 digit display.</summary>
    private const int Digits = 7;

    /// <summary>Digits the meter leaves out in capacitance: it shows four, e.g. 0.229 mF.</summary>
    private const int CapacitanceDropped = 3;

    public static (string Value, string Unit) Format(Reading reading)
    {
        (string unit, bool scalable) = UnitFor(reading.Function);
        if (MeterFunctions.IsTemperature(reading.Function))
        {
            unit = TemperatureUnit(reading.TempUnit);
        }

        if (DecibelUnit(reading.MathFunction) is { } decibel)
        {
            // With dB or dBm on the meter reports decibels, whatever the function.
            return (reading.IsOverload ? Overload : reading.IsUnderload ? Underload : reading.Value.ToString("0.000", CultureInfo.InvariantCulture), decibel);
        }

        if (reading.IsUnderload)
        {
            return (Underload, unit);
        }

        if (reading.IsOverload)
        {
            // In continuity and diode test an overload simply means an open circuit.
            return (reading.Function is "CONT" or "DIOD" ? Open : Overload, unit);
        }

        if (MeterFunctions.IsTemperature(reading.Function))
        {
            // Like the meter: 3 decimals with HIGH, 2 with MEDIUM, 1 with LOW.
            int places = 3 - DroppedDigits(reading.Nplc);
            return (reading.Value.ToString("F" + places.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture), unit);
        }

        // Like the meter: a short integration time shows fewer digits, and
        // capacitance has four digits in every range (0.229 mF in the 1 mF range).
        // The ac functions and capacitance show the digits chosen with LOW,
        // MEDIUM, HIGH: one digit less per level below HIGH.
        int dropped = reading.Function == "CAP" ? CapacitanceDropped
            : reading.DisplayResolution is null ? DroppedDigits(reading.Nplc)
            : 0;
        if (reading.DisplayResolution is { } level)
        {
            dropped += 2 - Math.Clamp(level, 0, 2);
        }

        if (!scalable)
        {
            return (FormatNumber(reading.Value, Digits - dropped), unit);
        }

        // Like the meter: prefix and number of decimals follow the range.
        if (!double.IsNaN(reading.Range) && reading.Range > 0)
        {
            (double rangeFactor, string rangePrefix) = RangeScale(reading.Range, BaseUnit(reading.Function));
            double scaledRange = reading.Range * rangeFactor;
            int decimals = Math.Clamp(6 - (int)Math.Floor(Math.Log10(scaledRange) + 1e-9) - dropped, 0, 6);
            string text = (reading.Value * rangeFactor).ToString("F" + decimals, CultureInfo.InvariantCulture);
            return (text, rangePrefix + unit);
        }

        // No range known (frequency, period): prefix by magnitude.
        (double factor, string prefix) = PrefixFor(reading.Value);

        return (FormatNumber(reading.Value * factor, Digits - dropped), prefix + unit);
    }

    /// <summary>
    /// Digits the meter leaves out at the given integration time, compared
    /// with the full 6 1/2 digits. Menu of the 8846A: 0.02 PLC = 4 1/2 digits,
    /// 0.2 and 1 PLC = 5 1/2 digits, 10 and 100 PLC = 6 1/2 digits.
    /// </summary>
    public static int DroppedDigits(double nplc) => nplc switch
    {
        < 0.1 => 2,
        < 5 => 1,
        _ => 0, // also when unknown (NaN)
    };

    /// <summary>
    /// Engineering prefix for a magnitude: factor to multiply with, and the
    /// prefix for the unit. 0.0000032 gives (1e6, "\u00B5"), i.e. 3.2 micro.
    /// </summary>
    public static (double Factor, string Prefix) PrefixFor(double magnitude)
    {
        double abs = Math.Abs(magnitude);
        if (abs == 0 || double.IsNaN(abs) || double.IsInfinity(abs))
        {
            return (1d, string.Empty);
        }

        return abs switch
        {
            >= 1e9 => (1e-9, "G"),
            >= 1e6 => (1e-6, "M"),
            >= 1e3 => (1e-3, "k"),
            >= 1 => (1d, string.Empty),
            >= 1e-3 => (1e3, "m"),
            >= 1e-6 => (1e6, "\u00B5"),
            >= 1e-9 => (1e9, "n"),
            _ => (1e12, "p"),
        };
    }

    /// <summary>
    /// Prefix for a range. Voltages are never shown in kV: the 1000 V range
    /// reads 1000.000 V on the meter.
    /// </summary>
    private static (double Factor, string Prefix) RangeScale(double range, string baseUnit)
    {
        (double factor, string prefix) = PrefixFor(range);
        return baseUnit == "V" && factor < 1 ? (1d, string.Empty) : (factor, prefix);
    }

    /// <summary>Range for the display, e.g. "AUTO 100 mV" or "MAN 10 V". Empty when unknown.</summary>
    public static string RangeLabel(Reading reading)
    {
        if (double.IsNaN(reading.Range) || reading.Range <= 0)
        {
            return string.Empty;
        }

        // A ratio has no unit, but its range is the one of the dc volts at the input.
        string baseUnit = MeterFunctions.IsRatio(reading.Function) ? "V" : BaseUnit(reading.Function);
        (double factor, string prefix) = RangeScale(reading.Range, baseUnit);
        string number = (reading.Range * factor).ToString("0.###", CultureInfo.InvariantCulture);
        return $"{(reading.AutoRange ? "AUTO" : "MAN")} {number} {prefix}{baseUnit}";
    }

    /// <summary>True for base units that take a prefix (V, A, Ohm, Hz, s, F). Not for degrees C.</summary>
    public static bool TakesPrefix(string baseUnit) =>
        baseUnit is "V" or "A" or "\u03A9" or "Hz" or "s" or "F";

    /// <summary>
    /// Value with unit and prefix instead of an exponent, e.g. "3.02 \u00B5V".
    /// Up to 7 significant digits, trailing zeros are left out.
    /// </summary>
    public static string FormatScaled(double value, string baseUnit, IFormatProvider provider)
    {
        (double factor, string prefix) = TakesPrefix(baseUnit) ? PrefixFor(value) : (1d, string.Empty);
        double scaled = value * factor;
        double abs = Math.Abs(scaled);
        int integerDigits = abs < 1 ? 1 : (int)Math.Floor(Math.Log10(abs)) + 1;
        int decimals = Math.Clamp(Digits - integerDigits, 0, Digits - 1);
        string pattern = decimals == 0 ? "0" : "0." + new string('#', decimals);
        string number = scaled.ToString(pattern, provider);
        string unit = prefix + baseUnit;
        return unit.Length > 0 ? $"{number} {unit}" : number;
    }

    /// <summary>Unit of a function as reported by FUNC?, and whether a prefix (m, k ...) makes sense.</summary>
    public static (string Unit, bool Scalable) UnitFor(string function) => function switch
    {
        "VOLT" or "VOLT:DC" => ("V DC", true),
        "VOLT:AC" => ("V AC", true),
        "CURR" or "CURR:DC" => ("A DC", true),
        "CURR:AC" => ("A AC", true),
        "RES" or "FRES" or "CONT" => ("Ω", true),
        "FREQ" => ("Hz", true),
        "PER" => ("s", true),
        "CAP" => ("F", true),
        "DIOD" => ("V", true),
        "POW" => ("VA", true), // second measurement of dc current: volts times amps
        "TEMP" or "TEMP:RTD" or "TEMP:FRTD" => ("°C", false),
        _ => (string.Empty, false),
    };

    /// <summary>
    /// Readable name of a function for the CSV file. The meter itself reports
    /// SCPI names (FUNC? gives VOLT, VOLT:AC, CURR ...). Unknown names are passed on unchanged.
    /// </summary>
    public static string FunctionName(string function) => function switch
    {
        "VOLT" or "VOLT:DC" => "DCV",
        "VOLT:AC" => "ACV",
        "CURR" or "CURR:DC" => "DCI",
        "CURR:AC" => "ACI",
        "RES" => "OHM2W",
        "FRES" => "OHM4W",
        "FREQ" => "FREQ",
        "PER" => "PERIOD",
        "CAP" => "CAP",
        "TEMP" or "TEMP:RTD" => "TEMP2W",
        "TEMP:FRTD" => "TEMP4W",
        "CONT" => "CONT",
        "DIOD" => "DIODE",
        "VOLT:RAT" or "VOLT:DC:RAT" => "DCVRATIO",
        _ => function,
    };

    /// <summary>
    /// Name of a function for the display, e.g. DIODE or \u03A9 4W. Tells apart
    /// the functions that share one key (2-wire / 4-wire, continuity / diode,
    /// frequency / period).
    /// </summary>
    public static string DisplayName(string function) => function switch
    {
        "VOLT" or "VOLT:DC" => "DCV",
        "VOLT:RAT" or "VOLT:DC:RAT" => "DCV RATIO",
        "VOLT:AC" => "ACV",
        "CURR" or "CURR:DC" => "DCI",
        "CURR:AC" => "ACI",
        "RES" => "\u03A9 2W",
        "FRES" => "\u03A9 4W",
        "CONT" => "CONT",
        "DIOD" => "DIODE",
        "FREQ" => "FREQ",
        "PER" => "PERIOD",
        "CAP" => "CAP",
        "TEMP" or "TEMP:RTD" => "TEMP 2W",
        "TEMP:FRTD" => "TEMP 4W",
        _ => function,
    };

    /// <summary>Unit in which the meter reports the values of a function (no prefix).</summary>
    public static string BaseUnit(string function) => function switch
    {
        "VOLT" or "VOLT:DC" or "VOLT:AC" or "DIOD" => "V",
        "CURR" or "CURR:DC" or "CURR:AC" => "A",
        "RES" or "FRES" or "CONT" => "\u03A9",
        "FREQ" => "Hz",
        "PER" => "s",
        "CAP" => "F",
        "TEMP" or "TEMP:RTD" or "TEMP:FRTD" => "\u00B0C",
        _ => string.Empty,
    };

    /// <summary>Unit of a reading without prefix. For temperatures the unit set on the meter.</summary>
    public static string BaseUnit(Reading reading) =>
        DecibelUnit(reading.MathFunction)
        ?? (MeterFunctions.IsTemperature(reading.Function) ? TemperatureUnit(reading.TempUnit) : BaseUnit(reading.Function));

    /// <summary>Unit of the values while the math function dB or dBm is on, otherwise null.</summary>
    public static string? DecibelUnit(string math) => math switch
    {
        "DB" => "dB",
        "DBM" => "dBm",
        _ => null,
    };

    /// <summary>
    /// Remark that says what the values of a row are, when a math function
    /// changes that: "zero on", "db on", "dbm on". Empty otherwise.
    /// </summary>
    public static string MathRemark(Reading reading) => reading.MathFunction switch
    {
        "DB" => RemarkDb,
        "DBM" => RemarkDbm,
        _ => reading.Zero ? RemarkZero : string.Empty,
    };

    /// <summary>On every row while the zero function of the meter is on: the values are relative.</summary>
    public const string RemarkZero = "zero on";

    /// <summary>On every row while dB is on: the values are in dB against the first reading.</summary>
    public const string RemarkDb = "db on";

    /// <summary>On every row while dBm is on: the values are in dBm.</summary>
    public const string RemarkDbm = "dbm on";

    /// <summary>Unit text for the temperature unit of the meter (C, F or K).</summary>
    public static string TemperatureUnit(char unit) => unit switch
    {
        'F' => "\u00B0F",
        'K' => "K",
        _ => "\u00B0C",
    };

    /// <summary>
    /// Base unit of a row read from a CSV file. Temperatures are in degrees C
    /// unless the remark of the row names another unit.
    /// </summary>
    public static string UnitForRow(string name, string remark)
    {
        foreach (string part in remark.Split(','))
        {
            string note = part.Trim();
            if (note == RemarkDb)
            {
                return "dB";
            }

            if (note == RemarkDbm)
            {
                return "dBm";
            }
        }

        if (name is "TEMP2W" or "TEMP4W")
        {
            foreach (string part in remark.Split(','))
            {
                string note = part.Trim();
                if (note == RemarkUnitF)
                {
                    return TemperatureUnit('F');
                }

                if (note == RemarkUnitK)
                {
                    return TemperatureUnit('K');
                }
            }
        }

        return UnitForName(name);
    }

    /// <summary>Remark of a CSV row whose temperature is in degrees F.</summary>
    public const string RemarkUnitF = "unit F";

    /// <summary>Remark of a CSV row whose temperature is in K.</summary>
    public const string RemarkUnitK = "unit K";

    /// <summary>Base unit for a function name as used in the CSV file (DCV, OHM2W ...).</summary>
    public static string UnitForName(string name) => name switch
    {
        "DCV" or "ACV" or "DIODE" => "V",
        "DCI" or "ACI" => "A",
        "OHM2W" or "OHM4W" or "CONT" => "\u03A9",
        "FREQ" => "Hz",
        "PERIOD" => "s",
        "CAP" => "F",
        "TEMP2W" or "TEMP4W" => "\u00B0C",
        _ => string.Empty,
    };

    private static string FormatNumber(double value, int digits = Digits)
    {
        double abs = Math.Abs(value);
        int integerDigits = abs < 1 ? 1 : (int)Math.Floor(Math.Log10(abs)) + 1;
        int decimals = Math.Clamp(digits - integerDigits, 0, digits - 1);
        string text = value.ToString("F" + decimals, CultureInfo.InvariantCulture);

        // Rounding can add a digit (999.99996 -> 1000.0000). Drop one decimal then.
        if (decimals > 0 && text.Count(char.IsDigit) > digits)
        {
            text = value.ToString("F" + (decimals - 1), CultureInfo.InvariantCulture);
        }

        return text;
    }
}
