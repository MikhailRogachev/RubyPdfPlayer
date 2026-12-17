using Microsoft.Extensions.Logging.Abstractions;
using RubyPdfPlayer.Core.Settings;
using RubyPdfPlayer.LLM.Client.Providers;

namespace RubyPdfPlayer.LLM.Client.Tests.Providers;

/// <summary>Uses the real SDKs with a fake server on this PC. Never calls a real API.</summary>
[TestFixture]
public class LlmKeyCheckerTests
{
    private static readonly LlmModel Claude = new("claude-test", "Claude", LlmProvider.Anthropic);
    private static readonly LlmModel Gemini = new("gemini-test", "Gemini", LlmProvider.Google);

    private FakeGeminiServer _server = null!;

    [SetUp]
    public void SetUp() => _server = new FakeGeminiServer();

    [TearDown]
    public void TearDown() => _server.Dispose();

    [Test]
    public async Task Gemini_KeyWorks()
    {
        _server.Returns("""{ "name": "models/gemini-test" }""");

        var result = await CreateChecker().CheckAsync(Gemini, "secret-key");

        Assert.That(result, Is.EqualTo(KeyCheckResult.Success), result.Message);
        Assert.That(_server.Requests[0], Does.StartWith("GET ").And.Contain("models/gemini-test").And.Not.Contain("generate"));
    }

    [Test]
    public async Task Claude_KeyWorks()
    {
        _server.Returns("""{ "id": "claude-test", "type": "model", "display_name": "Claude", "created_at": "2026-01-01T00:00:00Z" }""");

        var result = await CreateChecker().CheckAsync(Claude, "secret-key");

        Assert.That(result, Is.EqualTo(KeyCheckResult.Success), result.Message);
        Assert.That(_server.Requests[0], Does.StartWith("GET ").And.Contain("/v1/models/claude-test"));
    }

    [TestCase(LlmProvider.Google, 400, "Google doesn't accept this key")]
    [TestCase(LlmProvider.Google, 403, "Google doesn't accept this key")]
    [TestCase(LlmProvider.Google, 404, "no model \"gemini-test\"")]
    [TestCase(LlmProvider.Google, 503, "error 503")]
    [TestCase(LlmProvider.Anthropic, 401, "Anthropic doesn't accept this key")]
    [TestCase(LlmProvider.Anthropic, 404, "no model \"claude-test\"")]
    [TestCase(LlmProvider.Anthropic, 529, "error 529")]
    public async Task Failure_IsExplained(LlmProvider provider, int status, string expected)
    {
        _server.Fails(status, "reason");

        var result = await CreateChecker().CheckAsync(provider == LlmProvider.Google ? Gemini : Claude, "secret-key");

        Assert.That(result.Works, Is.False);
        Assert.That(result.Message, Does.Contain(expected).And.Not.Contain("secret-key"));
    }

    [TestCase(LlmProvider.Google)]
    [TestCase(LlmProvider.Anthropic)]
    public async Task NoConnection_IsExplained(LlmProvider provider)
    {
        _server.Dispose();

        var result = await CreateChecker().CheckAsync(provider == LlmProvider.Google ? Gemini : Claude, "key");

        Assert.That(result.Message, Does.Contain("can't be reached"));
    }

    [TestCase("", "id", "key first")]
    [TestCase("key", "", "model ID first")]
    public async Task MissingKeyOrId_AsksNobody(string key, string id, string expected)
    {
        var result = await CreateChecker().CheckAsync(Gemini with { Id = id }, key);

        Assert.That(result.Message, Does.Contain(expected));
        Assert.That(_server.Requests, Is.Empty);
    }

    private string _url = string.Empty;

    private LlmKeyChecker CreateChecker()
    {
        try
        {
            _url = _server.Url;
        }
        catch (Exception ex) when (ex is ObjectDisposedException or NullReferenceException)
        {
            // The server is stopped: nobody listens on port 1.
            _url = "http://127.0.0.1:1";
        }

        return new LlmKeyChecker(
            new LlmProviderFactory(new AnthropicLlmProvider(_url), new GeminiLlmProvider(null, _url)),
            TimeProvider.System, NullLogger<LlmKeyChecker>.Instance);
    }
}
