using System.IO;
using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using RubyPdfPlayer.Audio;
using RubyPdfPlayer.Core.Exercises;
using RubyPdfPlayer.Core.Interfaces;
using RubyPdfPlayer.Core.Settings;
using RubyPdfPlayer.LLM.Client;
using RubyPdfPlayer.UI.Services;
using RubyPdfPlayer.UI.ViewModels;
using Serilog;

namespace RubyPdfPlayer.UI;

/// <summary>
/// Interaction logic for App.xaml
/// </summary>
public partial class App : Application
{
    private readonly JsonSettingsStore _settingsStore = new(new WindowsSecretProtector());

    // The installer looks for this name, and asks the user to close the application first.
    private readonly Mutex _isRunning = new(initiallyOwned: false, "PdfFilesPlayer");

    private ServiceProvider? _services;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        AppSettings settings;
        try
        {
            settings = _settingsStore.Load();
        }
        catch (SettingsException ex)
        {
            MessageBox.Show(
                $"{ex.Message}\n\nFile: {ex.FilePath}\n\nFix or delete the file, then start the application again.",
                AppInfo.Name,
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            Shutdown(1);
            return;
        }

        _services = CreateServices(settings);
        if (_settingsStore.EncryptionError is { } error)
        {
            _services.GetRequiredService<ILogger<App>>().LogError(error, "The API keys in the settings file can't be encrypted");
        }

        _services.GetRequiredService<IThemeService>().Apply(settings.Theme);
        MainWindow = _services.GetRequiredService<MainWindow>();
        MainWindow.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _services?.Dispose();
        _isRunning.Dispose();
        base.OnExit(e);
    }

    /// <summary>The only place where the application's services are put together.</summary>
    private ServiceProvider CreateServices(AppSettings settings)
    {
        var services = new ServiceCollection();

        // One log file per day; the last 14 are kept.
        services.AddLogging(logging => logging.AddSerilog(
            new LoggerConfiguration()
                .WriteTo.File(
                    Path.Combine(AppFolders.LogsFolder, "log-.txt"),
                    rollingInterval: RollingInterval.Day,
                    retainedFileCountLimit: 14)
                .CreateLogger(),
            dispose: true));

        services.AddSingleton<ISettingsStore>(_settingsStore);
        services.AddSingleton(settings);
        services.AddSingleton<IExerciseStore>(_ => new JsonExerciseStore());
        services.AddLlmClient();
        services.AddAudio();
        services.AddSingleton<IDialogService, DialogService>();
        services.AddSingleton<IThemeService, FluentThemeService>();
        services.AddSingleton<ISettingsDialog, SettingsDialog>();
        services.AddTransient<SettingsViewModel>();
        services.AddSingleton<Func<SettingsViewModel>>(provider => provider.GetRequiredService<SettingsViewModel>);
        services.AddSingleton<IAudioPlayer, WindowsAudio>();
        services.AddSingleton<IMp3Writer, WindowsAudio>();
        services.AddSingleton<IRecycleBin, RecycleBin>();
        services.AddSingleton<IFileExplorer, FileExplorer>();
        services.AddSingleton(new AudioFolder(AppFolders.AudioFolder));
        services.AddSingleton<AudioViewModel>();
        services.AddSingleton<MainViewModel>();
        services.AddSingleton<MainWindow>();

        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true });
    }
}
