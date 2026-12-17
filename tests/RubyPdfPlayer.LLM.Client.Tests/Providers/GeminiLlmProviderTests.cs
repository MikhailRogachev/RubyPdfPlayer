using System.Net;
using System.Net.Sockets;
using Microsoft.Extensions.Logging;
using RubyPdfPlayer.LLM.Client.Providers;

namespace RubyPdfPlayer.LLM.Client.Tests.Providers;

/// <summary>Uses Google's real SDK with a fake server on this PC. Never calls the real API.</summary>
[TestFixture]
public class GeminiLlmProviderTests
{
    private const string FirstPart = """{"candidates": [{"content": {"role": "model", "parts": [{"text": "{\"a\""}]}}]}""";
    private const string LastPart = """{"candidates": [{"content": {"role": "model", "parts": [{"text": ": 1}"}]}, "finishReason": "STOP"}]}""";

    private static readonly LlmRequest Request = new("gemini-test", "secret-key", [1, 2, 3], "system prompt", "user prompt", 1234);

    private FakeGeminiServer _server = null!;
    private ListLogger _logger = null!;

    [SetUp]
    public void SetUp()
    {
        _server = new FakeGeminiServer();
        _logger = new ListLogger();
    }

    [TearDown]
    public void TearDown() => _server.Dispose();

    [Test]
    public async Task Answer_IsJoinedFromAllParts()
    {
        _server.Streams(FirstPart, LastPart);

        var response = await CreateProvider().RecognizeAsync(Request);

        Assert.Multiple(() =>
        {
            Assert.That(response.Json, Is.EqualTo("""{"a": 1}"""));
            Assert.That(_server.Requests, Has.Count.EqualTo(1));
            Assert.That(_server.Requests[0], Does.Contain("gemini-test:streamGenerateContent"));
            Assert.That(_server.Requests[0], Does.Match("\"thinkingLevel\": *\"MEDIUM\"").IgnoreCase);
            Assert.That(_server.Requests[0], Does.Match("\"maxOutputTokens\": *1234"));
            Assert.That(_logger.Messages, Is.Empty);
        });
    }

    [Test]
    public async Task Busy_TriesAgain()
    {
        _server.Fails(503, "high demand").Fails(503, "high demand").Streams(FirstPart, LastPart);

        var response = await CreateProvider().RecognizeAsync(Request);

        Assert.Multiple(() =>
        {
            Assert.That(response.Json, Is.EqualTo("""{"a": 1}"""));
            Assert.That(_logger.Messages, Has.Count.EqualTo(2));
            Assert.That(_logger.Messages[0], Does.Contain("busy").And.Contain("Retry 1 of 2"));
            Assert.That(_logger.Messages, Has.None.Contain("secret-key"));
        });
    }

    [Test]
    public void AlwaysBusy_StopsAfterTwoRetries()
    {
        _server.Fails(503, "high demand").Fails(503, "high demand").Fails(503, "high demand").Streams(LastPart);

        var error = Assert.ThrowsAsync<LlmApiException>(() => CreateProvider().RecognizeAsync(Request));

        Assert.That(error!.Message, Does.Contain("Gemini is busy").And.Contain("another model"));
        Assert.That(_server.Requests, Has.Count.EqualTo(3));
    }

    [Test]
    public async Task ConnectionClosed_WithoutAnswerOrInTheMiddle_TriesAgainFromTheStart()
    {
        _server.Closes().StreamsAndCloses(FirstPart).Streams(FirstPart, LastPart);

        var response = await CreateProvider().RecognizeAsync(Request);

        Assert.That(response.Json, Is.EqualTo("""{"a": 1}"""), "the half answer is not used");
        Assert.That(_server.Requests, Has.Count.EqualTo(3));
    }

    [Test]
    public void ConnectionAlwaysClosed_MentionsTheVpn()
    {
        _server.Closes().Closes().StreamsAndCloses(FirstPart);

        var error = Assert.ThrowsAsync<LlmApiException>(() => CreateProvider().RecognizeAsync(Request));

        Assert.That(error!.Message, Does.Contain("was closed after").And.Contain("VPN"));
    }

    [Test]
    public void AnswerWithoutFinishReason_IsNeverUsed()
    {
        _server.Streams(FirstPart).Streams(FirstPart).Streams(FirstPart);

        Assert.ThrowsAsync<LlmApiException>(() => CreateProvider().RecognizeAsync(Request));
    }

    [TestCase(400, "API key not valid.")]
    [TestCase(404, "The model is not found.")]
    [TestCase(429, "You exceeded your quota.")]
    public void OtherErrors_AreReportedAtOnce(int status, string message)
    {
        _server.Fails(status, message).Streams(LastPart);

        var error = Assert.ThrowsAsync<LlmApiException>(() => CreateProvider().RecognizeAsync(Request));

        Assert.That(error!.Message, Does.Contain(message));
        Assert.That(_server.Requests, Has.Count.EqualTo(1));
    }

    [Test]
    public void NoConnection_IsReportedAtOnce()
    {
        // Nobody listens on this port any more.
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var url = $"http://127.0.0.1:{((IPEndPoint)listener.LocalEndpoint).Port}";
        listener.Stop();

        var error = Assert.ThrowsAsync<LlmApiException>(
            () => new GeminiLlmProvider(_logger, url, TimeSpan.Zero).RecognizeAsync(Request));

        Assert.That(error!.Message, Does.Contain("can't be reached"));
        Assert.That(_logger.Messages, Is.Empty);
    }

    [Test]
    public async Task Declined_IsRefused()
    {
        _server.Streams("""{"promptFeedback": {"blockReason": "SAFETY"}}""");

        var response = await CreateProvider().RecognizeAsync(Request);

        Assert.That(response.RefusalReason, Does.Contain("SAFETY"));
    }

    [Test]
    public void CutOff_TellsToIncreaseTheLimit()
    {
        _server.Streams(LastPart.Replace("STOP", "MAX_TOKENS"));

        var error = Assert.ThrowsAsync<LlmApiException>(() => CreateProvider().RecognizeAsync(Request));

        Assert.That(error!.Message, Does.Contain("1234 tokens"));
    }

    [Test]
    public async Task Cancel_StopsTheWaitForTheRetry()
    {
        _server.Fails(503, "high demand");
        using var cancellation = new CancellationTokenSource();
        _logger.Logged = cancellation.Cancel;

        var running = new GeminiLlmProvider(_logger, _server.Url, TimeSpan.FromMinutes(5)).RecognizeAsync(Request, cancellation.Token);
        await Task.WhenAny(running, Task.Delay(TimeSpan.FromSeconds(30)));

        Assert.That(running.IsCanceled, Is.True);
    }

    private GeminiLlmProvider CreateProvider() => new(_logger, _server.Url, TimeSpan.Zero);

    private sealed class ListLogger : ILogger<GeminiLlmProvider>
    {
        public List<string> Messages { get; } = [];

        public Action? Logged { get; set; }

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            Messages.Add(formatter(state, exception));
            Logged?.Invoke();
        }
    }
}
