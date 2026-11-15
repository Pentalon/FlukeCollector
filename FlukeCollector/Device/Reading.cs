namespace FlukeCollector.Device;

/// <summary>One measurement of the meter.</summary>
/// <param name="Timestamp">Local time when the answer arrived.</param>
/// <param name="Value">Value in the base unit (V, A, Ohm, Hz, s, F, temperature in <paramref name="TempUnit"/>).</param>
/// <param name="Function">Measurement function as reported by FUNC?, e.g. VOLT or VOLT:AC.</param>
/// <param name="Range">Range in the base unit, NaN when the function has none or it is unknown.</param>
/// <param name="AutoRange">True when the meter selects the range itself.</param>
/// <param name="Zero">True while the zero (null) function of the meter is on: values are relative.</param>
/// <param name="TempUnit">Unit of a temperature value as set on the meter: C, F or K.</param>
/// <param name="Nplc">Integration time in power line cycles, NaN when the function has none or it is unknown. It sets the number of digits the meter shows.</param>
/// <param name="ExternalTrigger">True when the meter measures on an external trigger instead of continuously.</param>
/// <param name="Triggered">True for the reading an external trigger (or the TRIG key) started: the first of its samples.</param>
/// <param name="Secondary">Function of the second measurement (2ND MEAS) as the meter names it, e.g. VOLT:AC. Empty when it is off, null when the meter did not report it.</param>
/// <param name="SecondaryValue">Value of the second measurement, taken with this reading. NaN when there is none.</param>
/// <param name="MathFunction">Math function that is switched on: NULL (zero), DB or DBM. Empty when none is on. With DB and DBM the value is in dB or dBm.</param>
/// <param name="AcFilter">Filter of an ac function in Hz (3, 20 or 200). NaN when the function has none or the meter did not report it.</param>
/// <param name="DiodeVolts">Diode test: the largest voltage the meter applies (5 or 10 V). NaN in other functions or when unknown.</param>
/// <param name="DiodeAmps">Diode test: the test current in A (0.001 or 0.0001). NaN like <paramref name="DiodeVolts"/>.</param>
/// <param name="Aperture">Gate time of frequency and period in seconds (0.01, 0.1 or 1). NaN in other functions or when the meter did not report it.</param>
/// <param name="Rtd385">Temperature: true while the meter uses the standard RTD type PT100 385, false for a custom type. Null in other functions or when the meter did not report it.</param>
/// <param name="RtdR0">Temperature: resistance of the RTD at 0 °C in Ohm. NaN in other functions or when unknown.</param>
/// <param name="RtdAlpha">Temperature: alpha of the RTD, e.g. 0.00385055. NaN like <paramref name="RtdR0"/>.</param>
/// <param name="DisplayResolution">AC volts, AC current and capacitance: digits the meter displays, 0 = LOW, 1 = MEDIUM, 2 = HIGH (capacitance has MEDIUM and HIGH only). Null in other functions or when unknown.</param>
/// <param name="AnalogFilter">State of the analog filter of the function. Null when the function has none or the meter did not report it.</param>
internal readonly record struct Reading(DateTime Timestamp, double Value, string Function, double Range = double.NaN, bool AutoRange = true, bool Zero = false, char TempUnit = 'C', double Nplc = double.NaN, bool ExternalTrigger = false, bool Triggered = false, bool? AnalogFilter = null, string? Secondary = null, double SecondaryValue = double.NaN, string MathFunction = "", double AcFilter = double.NaN, double DiodeVolts = double.NaN, double DiodeAmps = double.NaN, double Aperture = double.NaN, bool? Rtd385 = null, double RtdR0 = double.NaN, double RtdAlpha = double.NaN, int? DisplayResolution = null)
{
    /// <summary>The meter reports 9.9E+37 for an overload.</summary>
    public bool IsOverload => Math.Abs(Value) >= 9.0e37;

    /// <summary>
    /// The meter reports -9.9E-37 for an underload: no signal it can measure,
    /// seen in frequency without a signal at the input (2026-11-14).
    /// </summary>
    public bool IsUnderload => Math.Abs(Value) is >= 9.0e-37 and <= 1.0e-36;

    /// <summary>False for an overload or underload: the number is a mark of the meter, not a measurement.</summary>
    public bool HasValue => !IsOverload && !IsUnderload;
}

internal enum MeterState
{
    /// <summary>Not connected and not trying to connect.</summary>
    Disconnected,

    /// <summary>First connection attempt is running.</summary>
    Connecting,

    Connected,

    /// <summary>Never reached the meter so far. Retries run automatically.</summary>
    NoConnection,

    /// <summary>Was connected, connection broke. Retries run automatically.</summary>
    ConnectionLost,

    /// <summary>
    /// A measurement did not deliver a reading in time, typically with an
    /// open input and autoranging. The measurement is started again. If the
    /// meter turns out to be unreachable, the state becomes ConnectionLost.
    /// </summary>
    NoReading,
}
