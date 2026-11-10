using System.Globalization;
using System.Text;

namespace FlukeCollector.Device;

/// <summary>
/// Diagnostic record of everything exchanged with the meter, one line per
/// command (&gt;), answer (&lt;) or event (#), with a timestamp.
/// Used to find out how the real meter behaves. Never throws.
/// </summary>
internal sealed class ScpiTrace : IDisposable
{
    public const string FileName = "scpi-trace.log";

    private readonly object _sync = new();
    private StreamWriter? _writer;

    private ScpiTrace(StreamWriter writer) => _writer = writer;

    /// <summary>Starts a new trace file, replacing an old one. Null when the file cannot be written.</summary>
    public static ScpiTrace? Create(string path)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            var stream = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.Read);
            return new ScpiTrace(new StreamWriter(stream, new UTF8Encoding(false)) { AutoFlush = true });
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException)
        {
            return null;
        }
    }

    public void Sent(string command) => Write('>', command);

    public void Received(string answer) => Write('<', answer);

    public void Event(string text) => Write('#', text);

    private void Write(char kind, string text)
    {
        lock (_sync)
        {
            if (_writer is null)
            {
                return;
            }

            try
            {
                string time = DateTime.Now.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture);
                _writer.WriteLine($"{time} {kind} {text}");
            }
            catch (IOException)
            {
                // Disk problem: stop tracing, the measurement goes on.
                _writer = null;
            }
        }
    }

    public void Dispose()
    {
        lock (_sync)
        {
            try
            {
                _writer?.Dispose();
            }
            catch (IOException)
            {
                // Nothing to do.
            }

            _writer = null;
        }
    }
}
