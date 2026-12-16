using Microsoft.Extensions.DependencyInjection;
using RubyPdfPlayer.Core.Exercises;
using RubyPdfPlayer.Core.Interfaces;
using RubyPdfPlayer.Core.Settings;
using RubyPdfPlayer.LLM.Client.Recognition;

namespace RubyPdfPlayer.LLM.Client.Tests;

[TestFixture]
public class LlmClientServiceCollectionExtensionsTests
{
    private static readonly ServiceProviderOptions Validate = new() { ValidateOnBuild = true };

    [Test]
    public void AddLlmClient_WithSharedServices_ResolvesRecognitionService()
    {
        using var services = new ServiceCollection()
            .AddSingleton(AppSettings.CreateDefault())
            .AddSingleton<IExerciseStore>(new JsonExerciseStore(Path.GetTempPath()))
            .AddLlmClient()
            .BuildServiceProvider(Validate);

        Assert.That(services.GetRequiredService<PdfRecognitionService>(), Is.Not.Null);
    }

    [Test]
    public void AddLlmClient_WithoutSharedServices_FailsOnBuild()
    {
        var services = new ServiceCollection().AddLlmClient();

        Assert.Throws<AggregateException>(() => services.BuildServiceProvider(Validate));
    }
}
