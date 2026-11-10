namespace FlukeCollector.Device;

/// <summary>One measurement of the meter.</summary>
/// <param name="Timestamp">Local time when the answer arrived.</param>
/// <param name="Value">Value in the base unit (V, A, Ohm, Hz, s, F, degrees C).</param>
/// <param name="Function">Measurement function as reported by FUNC?, e.g. VOLT or VOLT:AC.</param>
internal readonly record struct Reading(DateTime Timestamp, double Value, string Function)
{
    /// <summary>The meter reports 9.9E+37 for an overload.</summary>
    public bool IsOverload => Math.Abs(Value) >= 9.0e37;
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
}
