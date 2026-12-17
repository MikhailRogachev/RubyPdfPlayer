using System.Net;
using System.Net.Sockets;
using System.Text;

namespace RubyPdfPlayer.LLM.Client.Tests.Providers;

/// <summary>A small web server on this PC that answers like the Gemini API. Each call gets the next answer.</summary>
internal sealed class FakeGeminiServer : IDisposable
{
    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private readonly Queue<Func<NetworkStream, Task>> _answers = new();

    public FakeGeminiServer()
    {
        _listener.Start();
        _ = ListenAsync();
    }

    public string Url => $"http://127.0.0.1:{((IPEndPoint)_listener.LocalEndpoint).Port}";

    /// <summary>The calls with their headers and body.</summary>
    public List<string> Requests { get; } = [];

    /// <summary>Answers with parts of a stream. Each part is one JSON text.</summary>
    public FakeGeminiServer Streams(params string[] parts)
    {
        _answers.Enqueue(connection => WriteAsync(connection, "200 OK", "text/event-stream", ToEvents(parts)));
        return this;
    }

    /// <summary>Starts the stream, then closes the connection before all of it was sent.</summary>
    public FakeGeminiServer StreamsAndCloses(params string[] parts)
    {
        _answers.Enqueue(connection => WriteAsync(connection, "200 OK", "text/event-stream", ToEvents(parts), missingBytes: 500));
        return this;
    }

    public FakeGeminiServer Returns(string json)
    {
        _answers.Enqueue(connection => WriteAsync(connection, "200 OK", "application/json", json));
        return this;
    }

    public FakeGeminiServer Fails(int status, string message)
    {
        _answers.Enqueue(connection => WriteAsync(connection, $"{status} Error", "application/json",
            $$"""{ "error": { "code": {{status}}, "message": "{{message}}", "status": "ERROR" } }"""));
        return this;
    }

    /// <summary>Closes the connection without any answer.</summary>
    public FakeGeminiServer Closes()
    {
        _answers.Enqueue(_ => Task.CompletedTask);
        return this;
    }

    public void Dispose() => _listener.Dispose();

    private static string ToEvents(string[] parts) => string.Concat(parts.Select(part => $"data: {part}\r\n\r\n"));

    private async Task ListenAsync()
    {
        try
        {
            while (true)
            {
                using var client = await _listener.AcceptTcpClientAsync();
                await using var connection = client.GetStream();
                Requests.Add(await ReadRequestAsync(connection));
                await _answers.Dequeue()(connection);
            }
        }
        catch (Exception ex) when (ex is SocketException or ObjectDisposedException or InvalidOperationException)
        {
            // The test has ended, or called more often than expected: the client sees a closed connection.
        }
    }

    private static async Task<string> ReadRequestAsync(NetworkStream connection)
    {
        var received = new MemoryStream();
        var buffer = new byte[8192];
        while (true)
        {
            var count = await connection.ReadAsync(buffer);
            received.Write(buffer, 0, count);
            var text = Encoding.UTF8.GetString(received.ToArray());
            var end = text.IndexOf("\r\n\r\n", StringComparison.Ordinal);
            if (count == 0 || (end >= 0 && IsComplete(text, end)))
            {
                return text;
            }
        }
    }

    private static bool IsComplete(string text, int headerEnd)
    {
        var body = text[(headerEnd + 4)..];
        var length = text[..headerEnd].Split("\r\n")
            .FirstOrDefault(line => line.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase));
        if (length is null && !text[..headerEnd].Contains("Transfer-Encoding", StringComparison.OrdinalIgnoreCase))
        {
            // A GET request has no body.
            return true;
        }

        return length is null
            ? body.EndsWith("0\r\n\r\n", StringComparison.Ordinal)
            : Encoding.UTF8.GetByteCount(body) >= int.Parse(length.Split(':')[1]);
    }

    private static async Task WriteAsync(
        NetworkStream connection, string status, string contentType, string body, int missingBytes = 0)
    {
        var bytes = Encoding.UTF8.GetBytes(body);
        var header = $"HTTP/1.1 {status}\r\nContent-Type: {contentType}\r\nContent-Length: {bytes.Length + missingBytes}\r\nConnection: close\r\n\r\n";
        await connection.WriteAsync(Encoding.ASCII.GetBytes(header));
        await connection.WriteAsync(bytes);
    }
}
