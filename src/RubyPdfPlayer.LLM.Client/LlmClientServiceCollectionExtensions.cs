using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using RubyPdfPlayer.Core.Interfaces;
using RubyPdfPlayer.LLM.Client.Pdf;
using RubyPdfPlayer.LLM.Client.Prompts;
using RubyPdfPlayer.LLM.Client.Providers;
using RubyPdfPlayer.LLM.Client.Recognition;

namespace RubyPdfPlayer.LLM.Client;

/// <summary>Registers this project's services for dependency injection.</summary>
public static class LlmClientServiceCollectionExtensions
{
    /// <summary>
    /// Adds <see cref="PdfRecognitionService"/> and everything it needs from this project.
    /// The application registers the shared services itself: <see cref="Core.Settings.AppSettings"/>
    /// and <see cref="IExerciseStore"/>.
    /// </summary>
    public static IServiceCollection AddLlmClient(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<IPdfInspector, PdfInspector>();
        services.AddSingleton<IPromptStore>(_ => new JsonPromptStore());
        services.AddSingleton<ILlmProviderFactory>(provider =>
            new LlmProviderFactory(provider.GetService<ILoggerFactory>() ?? NullLoggerFactory.Instance));
        services.AddSingleton<PdfRecognitionService>();
        services.AddSingleton<ILlmKeyChecker>(provider => new LlmKeyChecker(
            provider.GetRequiredService<ILlmProviderFactory>(),
            provider.GetRequiredService<TimeProvider>(),
            provider.GetService<ILogger<LlmKeyChecker>>() ?? NullLogger<LlmKeyChecker>.Instance));
        return services;
    }
}
