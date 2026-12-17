using Google.Api.Gax.Grpc;
using Google.Cloud.TextToSpeech.V1;
using Grpc.Core;
using Microsoft.Extensions.Logging.Abstractions;
using RubyPdfPlayer.Audio.Speech;
using RubyPdfPlayer.Core.Settings;

namespace RubyPdfPlayer.Audio.Tests.Speech;

[TestFixture]
public class SpeechKeyCheckerTests
{
    [Test]
    public async Task KeyWorks()
    {
        string? usedKey = null;
        var checker = new SpeechKeyChecker(
            key =>
            {
                usedKey = key;
                return new FakeClient();
            },
            TimeProvider.System, NullLogger<SpeechKeyChecker>.Instance);

        Assert.That(await checker.CheckAsync("my-key"), Is.EqualTo(KeyCheckResult.Success));
        Assert.That(usedKey, Is.EqualTo("my-key"));
    }

    [TestCase(StatusCode.InvalidArgument, "doesn't accept this key")]
    [TestCase(StatusCode.PermissionDenied, "The API is not enabled.")]
    [TestCase(StatusCode.Unavailable, "can't be reached")]
    public async Task Failure_IsExplained(StatusCode status, string expected)
    {
        var result = await Create(new FakeClient { Error = new RpcException(new Status(status, "The API is not enabled.")) })
            .CheckAsync("key");

        Assert.That(result.Works, Is.False);
        Assert.That(result.Message, Does.Contain(expected));
    }

    [Test]
    public async Task EmptyKey_AsksNobody()
    {
        var result = await Create(null!).CheckAsync(" ");

        Assert.That(result.Message, Does.Contain("Enter a key"));
    }

    private static SpeechKeyChecker Create(TextToSpeechClient client) =>
        new(_ => client, TimeProvider.System, NullLogger<SpeechKeyChecker>.Instance);

    private sealed class FakeClient : TextToSpeechClient
    {
        public RpcException? Error { get; init; }

        public override Task<ListVoicesResponse> ListVoicesAsync(ListVoicesRequest request, CallSettings? callSettings = null) =>
            Error is null ? Task.FromResult(new ListVoicesResponse()) : Task.FromException<ListVoicesResponse>(Error);
    }
}
