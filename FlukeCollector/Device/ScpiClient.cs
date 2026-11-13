using System.Net.Sockets;
using System.Text;

namespace FlukeCollector.Device;

/// <summary>
/// SCPI over a raw TCP socket (8846A: port 3490). Every command ends with LF,
/// every answer is one line.
/// Connection problems surface as IOException, SocketException or TimeoutException.
/// </summary>
internal sealed class ScpiClient : IDisposable
{
    private readonly TcpClient _tcp;
    private readonly NetworkStream _stream;
    private readonly byte[] _buffer = new byte[1024];
    private readonly StringBuilder _pending = new();
    private readonly ScpiTrace? _trace;

    private ScpiClient(TcpClient tcp, ScpiTrace? trace)
    {
        _tcp = tcp;
        _trace = trace;
        _stream = tcp.GetStream();
    }

    public static async Task<ScpiClient> ConnectAsync(string host, int port, TimeSpan timeout, CancellationToken ct, ScpiTrace? trace = null)
    {
        var tcp = new TcpClient { NoDelay = true };
        try
        {
            using var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeoutSource.CancelAfter(timeout);
            try
            {
                await tcp.ConnectAsync(host, port, timeoutSource.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                throw new TimeoutException($"No answer from {host}:{port}.");
            }

            trace?.Event($"connected to {host}:{port}");
            return new ScpiClient(tcp, trace);
        }
        catch
        {
            tcp.Dispose();
            throw;
        }
    }

    /// <summary>Sends a command that has no answer.</summary>
    public async Task WriteAsync(string command, CancellationToken ct)
    {
        _trace?.Sent(command);
        byte[] bytes = Encoding.ASCII.GetBytes(command + "\n");
        await _stream.WriteAsync(bytes, ct).ConfigureAwait(false);
    }

    /// <summary>Sends a query and returns the answer line without line end.</summary>
    public async Task<string> QueryAsync(string command, TimeSpan timeout, CancellationToken ct)
    {
        await WriteAsync(command, ct).ConfigureAwait(false);
        return await ReadLineAsync(command, timeout, ct).ConfigureAwait(false);
    }

    /// <summary>
    /// Brings commands and answers back in step after a query was not answered
    /// in time: clears the error state, asks *IDN? and discards every line up
    /// to that answer. A late answer to the failed query is dropped this way
    /// and cannot be mistaken for the answer to a later query.
    /// </summary>
    public async Task ResyncAsync(TimeSpan timeout, CancellationToken ct)
    {
        await WriteAsync("*CLS", ct).ConfigureAwait(false);
        await WriteAsync("*IDN?", ct).ConfigureAwait(false);

        // The *IDN? answer contains commas, a reading or a state does not.
        while (true)
        {
            string line = await ReadLineAsync("*IDN?", timeout, ct).ConfigureAwait(false);
            if (line.Contains(','))
            {
                return;
            }
        }
    }

    /// <summary>
    /// Returns the meter to local operation (front panel keys work again) and
    /// ends the connection in an orderly way. Never throws.
    /// </summary>
    /// <remarks>
    /// Closing the socket right after sending SYST:LOC is not enough: if an
    /// answer of the meter is still unread, Windows resets the connection and
    /// the meter may drop the command. So SYST:LOC is followed by *IDN?, and
    /// the socket is closed only after that answer has arrived. Then the meter
    /// has processed SYST:LOC for sure.
    /// </remarks>
    /// <param name="settings">Commands sent first, to leave the meter with the wanted settings.</param>
    public async Task ReleaseAsync(TimeSpan timeout, IReadOnlyList<string>? settings = null)
    {
        try
        {
            using var timeoutSource = new CancellationTokenSource(timeout);
            foreach (string command in settings ?? Array.Empty<string>())
            {
                await WriteAsync(command, timeoutSource.Token).ConfigureAwait(false);
            }

            await WriteAsync("SYST:LOC", timeoutSource.Token).ConfigureAwait(false);
            await WriteAsync("*IDN?", timeoutSource.Token).ConfigureAwait(false);

            // The *IDN? answer contains commas, a late reading does not.
            while (true)
            {
                string line = await ReadLineAsync("*IDN?", timeout, timeoutSource.Token).ConfigureAwait(false);
                if (line.Contains(','))
                {
                    break;
                }
            }

            // Announce the end and give the meter a moment to close its side.
            _tcp.Client.Shutdown(SocketShutdown.Send);
            using var closeSource = new CancellationTokenSource(TimeSpan.FromMilliseconds(300));
            while (await _stream.ReadAsync(_buffer, closeSource.Token).ConfigureAwait(false) > 0)
            {
            }
        }
        catch (Exception ex) when (ex is IOException or SocketException or OperationCanceledException or ObjectDisposedException or TimeoutException)
        {
            // The connection is already gone. Nothing more to do.
        }
    }

    private async Task<string> ReadLineAsync(string command, TimeSpan timeout, CancellationToken ct)
    {
        using var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeoutSource.CancelAfter(timeout);

        while (true)
        {
            string text = _pending.ToString();
            int end = text.IndexOf('\n');
            if (end >= 0)
            {
                _pending.Remove(0, end + 1);
                string line = text[..end].Trim();
                _trace?.Received(line);
                return line;
            }

            int count;
            try
            {
                count = await _stream.ReadAsync(_buffer, timeoutSource.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                _trace?.Event($"timeout, no answer to {command}");
                throw new TimeoutException($"No answer to {command}.");
            }

            if (count == 0)
            {
                _trace?.Event("connection closed by the instrument");
                throw new IOException("Connection closed by the instrument.");
            }

            _pending.Append(Encoding.ASCII.GetString(_buffer, 0, count));
        }
    }

    public void Dispose()
    {
        _stream.Dispose();
        _tcp.Dispose();
    }
}
