using System.Globalization;
using FlukeCollector.Device;

namespace FlukeCollector.Logging;

/// <summary>Reads a CSV file written by the logger back in, for the plot.</summary>
internal static class CsvReader
{
    /// <param name="Rows">All rows that could be read, in file order.</param>
    /// <param name="Skipped">Number of lines that were not understood.</param>
    internal readonly record struct Result(List<LogRow> Rows, int Skipped);

    private static readonly string[] TimeFormats =
    {
        "yyyy-MM-ddTHH:mm:ss.fff",
        "yyyy-MM-ddTHH:mm:ss",
    };

    /// <summary>
    /// Reads the file. Throws IOException or UnauthorizedAccessException when
    /// it cannot be opened. Also accepts the files of the earlier Python
    /// logger (three columns, function as reported by the meter).
    /// </summary>
    public static Result Read(string path)
    {
        var rows = new List<LogRow>();
        int skipped = 0;

        // ReadWrite sharing: the file may be the one the logger is writing right now.
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var reader = new StreamReader(stream);
        bool first = true;
        while (reader.ReadLine() is { } line)
        {
            if (line.Length == 0)
            {
                continue;
            }

            if (first)
            {
                first = false;
                if (line.StartsWith("timestamp", StringComparison.OrdinalIgnoreCase))
                {
                    continue; // header
                }
            }

            if (TryParse(line, out LogRow row))
            {
                rows.Add(row);
            }
            else
            {
                skipped++;
            }
        }

        return new Result(rows, skipped);
    }

    internal static bool TryParse(string line, out LogRow row)
    {
        row = default;
        string[] parts = line.Split(';');
        if (parts.Length < 2)
        {
            return false;
        }

        string timeText = parts[0].Trim();
        if (!DateTime.TryParseExact(timeText, TimeFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime time)
            && !DateTime.TryParse(timeText, CultureInfo.InvariantCulture, DateTimeStyles.None, out time))
        {
            return false;
        }

        double? value = null;
        string valueText = parts[1].Trim();
        if (valueText.Length > 0)
        {
            // The logger writes a decimal comma. A decimal point is accepted too.
            if (!double.TryParse(valueText.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out double number))
            {
                return false;
            }

            value = number;
        }

        string function = parts.Length > 2 ? parts[2].Trim().Trim('"') : string.Empty;
        function = ReadingFormatter.FunctionName(function.ToUpperInvariant());
        string remark = parts.Length > 3 ? parts[3].Trim() : string.Empty;
        row = new LogRow(time, value, function, ReadingFormatter.UnitForRow(function, remark), remark);
        return true;
    }
}
