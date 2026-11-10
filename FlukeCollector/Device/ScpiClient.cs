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

    private ScpiClient(TcpClient tcp)
    {
        _tcp = tcp;
        _stream = tcp.GetStream();
    }

    public static async Task<ScpiClient> ConnectAsync(string host, int port, TimeSpan timeout, CancellationToken ct)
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

            return new ScpiClient(tcp);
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
        byte[] bytes = Encoding.ASCII.GetBytes(command + "\n");
        await _stream.WriteAsync(bytes, ct).ConfigureAwait(false);
    }

    /// <summary>Sends a query and returns the answer line without line end.</summary>
    public async Task<string> QueryAsync(string command, TimeSpan timeout, CancellationToken ct)
    {
        await WriteAsync(command, ct).ConfigureAwait(false);
        return await ReadLineAsync(command, timeout, ct).ConfigureAwait(false);
    }

    /// <summary>Sends a command and ignores every error. For the clean-up on exit.</summary>
    public async Task TryWriteAsync(string command, TimeSpan timeout)
    {
        try
        {
            using var timeoutSource = new CancellationTokenSource(timeout);
            await WriteAsync(command, timeoutSource.Token).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or SocketException or OperationCanceledException or ObjectDisposedException)
        {
            // The connection is already gone. Nothing to do.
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
                return text[..end].Trim();
            }

            int count;
            try
            {
                count = await _stream.ReadAsync(_buffer, timeoutSource.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                throw new TimeoutException($"No answer to {command}.");
            }

            if (count == 0)
            {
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
