using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RubyPdfPlayer.Core.Settings;

namespace RubyPdfPlayer.UI.ViewModels;

/// <summary>One API key in the settings window. A saved key is never shown: the user can only replace or remove it.</summary>
public sealed partial class KeyField : ObservableObject
{
    private readonly string _savedKey;
    private readonly Func<string, CancellationToken, Task<KeyCheckResult>> _check;
    private CancellationTokenSource _cancellation = new();

    /// <param name="check">Asks the provider whether a key works.</param>
    public KeyField(string savedKey, Func<string, CancellationToken, Task<KeyCheckResult>> check)
    {
        _savedKey = savedKey;
        _check = check;
        IsChanging = !HasSavedKey;
    }

    public bool HasSavedKey => !string.IsNullOrWhiteSpace(_savedKey);

    /// <summary>Whether the field for a new key is shown instead of the dots.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsDots))]
    [NotifyPropertyChangedFor(nameof(CanKeepSavedKey))]
    [NotifyPropertyChangedFor(nameof(WillBeRemoved))]
    public partial bool IsChanging { get; private set; }

    public bool ShowsDots => !IsChanging;

    public bool CanKeepSavedKey => IsChanging && HasSavedKey;

    /// <summary>An empty field removes the saved key, so the window says so.</summary>
    public bool WillBeRemoved => CanKeepSavedKey && string.IsNullOrWhiteSpace(NewKey);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(WillBeRemoved))]
    public partial string NewKey { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Message { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial MessageKind MessageKind { get; private set; }

    /// <summary>The key to save or check.</summary>
    public string Key => IsChanging ? NewKey.Trim() : _savedKey;

    /// <summary>The result of a check belongs to the key and the model ID it was made with.</summary>
    public void ClearResult()
    {
        _cancellation.Cancel();
        Message = string.Empty;
    }

    partial void OnNewKeyChanged(string value) => ClearResult();

    [RelayCommand]
    private void Change()
    {
        ClearResult();
        IsChanging = true;
    }

    /// <summary>Goes back to the saved key.</summary>
    [RelayCommand]
    private void KeepSavedKey()
    {
        NewKey = string.Empty;
        ClearResult();
        IsChanging = !HasSavedKey;
    }

    [RelayCommand(AllowConcurrentExecutions = true)]
    private async Task CheckAsync()
    {
        _cancellation.Cancel();
        var cancellation = _cancellation = new CancellationTokenSource();
        MessageKind = MessageKind.Info;
        Message = "Checking the key.";

        KeyCheckResult result;
        try
        {
            var key = Key;
            result = await Task.Run(() => _check(key, cancellation.Token), CancellationToken.None);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        // The user changed something in the meantime.
        if (!cancellation.IsCancellationRequested)
        {
            MessageKind = result.Works ? MessageKind.Success : MessageKind.Error;
            Message = result.Message;
        }
    }
}
