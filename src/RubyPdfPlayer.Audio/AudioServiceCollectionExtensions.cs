using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using RubyPdfPlayer.Audio.Settings;
using RubyPdfPlayer.Audio.Speech;
using RubyPdfPlayer.Core.Settings;

namespace RubyPdfPlayer.Audio;

/// <summary>Registers this project's services for dependency injection.</summary>
public static class AudioServiceCollectionExtensions
{
    /// <summary>
    /// Adds <see cref="AudioService"/> and everything it needs from this project. The application registers the shared
    /// services itself: <see cref="AppSettings"/>, <see cref="Core.Interfaces.IExerciseStore"/> and logging.
    /// </summary>
    public static IServiceCollection AddAudio(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<ISpeechSynthesizer>(
            provider => new GoogleSpeechSynthesizer(provider.GetRequiredService<AppSettings>()));
        services.AddSingleton<ISpeechKeyChecker>(provider => new SpeechKeyChecker(
            GoogleSpeechSynthesizer.CreateClient,
            provider.GetRequiredService<TimeProvider>(),
            provider.GetRequiredService<ILogger<SpeechKeyChecker>>()));
        services.AddSingleton(_ => new SentenceCache());
        services.AddSingleton<IAudioSettingsStore, JsonAudioSettingsStore>();
        services.AddSingleton<AudioService>();
        return services;
    }
}
