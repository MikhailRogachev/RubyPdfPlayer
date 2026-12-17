using CommunityToolkit.Mvvm.ComponentModel;
using RubyPdfPlayer.Audio.Voices;
using RubyPdfPlayer.Core.Exercises;

namespace RubyPdfPlayer.UI.ViewModels;

/// <summary>One speaker in the Audio column, with the voice the user can change.</summary>
public sealed partial class SpeakerVoice : ObservableObject
{
    private readonly Action<SpeakerVoice> _voiceChanged;
    private bool _updating;

    public SpeakerVoice(Speaker speaker, string voiceName, Action<SpeakerVoice> voiceChanged)
    {
        Speaker = speaker;
        _voiceChanged = voiceChanged;
        Update(voiceName);
    }

    public Speaker Speaker { get; }

    public string Name => string.IsNullOrWhiteSpace(Speaker.Name) ? Speaker.Id : Speaker.Name;

    [ObservableProperty]
    public partial Voice? Voice { get; set; }

    /// <summary>Shows a voice that was not chosen in this row, e.g. after a swap.</summary>
    public void Update(string voiceName)
    {
        _updating = true;
        Voice = VoiceCatalog.All.Single(voice => voice.Name == voiceName);
        _updating = false;
    }

    partial void OnVoiceChanged(Voice? value)
    {
        if (!_updating && value is not null)
        {
            _voiceChanged(this);
        }
    }
}
