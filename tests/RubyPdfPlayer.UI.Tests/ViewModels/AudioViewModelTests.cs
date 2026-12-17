using System.IO;
using RubyPdfPlayer.Audio.Speech;
using RubyPdfPlayer.Audio.Voices;
using RubyPdfPlayer.Core.Exercises;
using RubyPdfPlayer.UI.Services;
using RubyPdfPlayer.UI.ViewModels;

namespace RubyPdfPlayer.UI.Tests.ViewModels;

[TestFixture]
public class AudioViewModelTests
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(10);

    private string _tempDir = null!;
    private MainViewModelTests.FakeDialogs _dialogs = null!;
    private AudioFixture _audio = null!;
    private AudioViewModel _viewModel = null!;
    private ExerciseDocument _exercise = null!;

    [SetUp]
    public void SetUp()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "RubyPdfPlayerTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
        _dialogs = new MainViewModelTests.FakeDialogs();
        _audio = new AudioFixture(_tempDir, new JsonExerciseStore(Path.Combine(_tempDir, "exercises")), _dialogs);
        _viewModel = _audio.ViewModel;
        _exercise = new ExerciseDocument
        {
            SourcePdf = "Lektion5.pdf",
            Language = ExerciseLanguage.De,
            Speakers = [new("N", "Narrator", Gender.Unknown), new("S1", "Anna", Gender.Female), new("S2", "Tom", Gender.Male)],
            Segments = [new("N", "Im Café"), new("S1", "Guten Tag. Wie geht es dir?"), new("S2", "Gut.")],
        };
    }

    [TearDown]
    public void TearDown() => Directory.Delete(_tempDir, recursive: true);

    [Test]
    public void Open_ShowsOneRowPerSpeakerWithoutNarrator()
    {
        _viewModel.Open(_exercise);

        Assert.Multiple(() =>
        {
            Assert.That(_viewModel.IsOpen, Is.True);
            Assert.That(_viewModel.Speakers.Select(s => s.Name), Is.EqualTo(new[] { "Anna", "Tom" }));
            Assert.That(_viewModel.Speakers.Select(s => s.Voice!.Gender), Is.EqualTo(new[] { Gender.Female, Gender.Male }));
            Assert.That(_viewModel.HasNarrator, Is.True);
            Assert.That(_viewModel.Speed, Is.EqualTo(1.0));
            Assert.That(_viewModel.SecondsBetweenSentences, Is.EqualTo(3));
            Assert.That(Directory.Exists(Path.Combine(_tempDir, "exercises")), Is.False, "opening saves nothing");
        });
    }

    [Test]
    public void IncludeNarrator_ShowsItsRow()
    {
        _viewModel.Open(_exercise);

        _viewModel.IncludeNarrator = true;
        Assert.That(_viewModel.Speakers.Select(s => s.Name), Is.EqualTo(new[] { "Narrator", "Anna", "Tom" }));

        _viewModel.IncludeNarrator = false;
        Assert.That(_viewModel.Speakers, Has.Count.EqualTo(2));
    }

    [Test]
    public void ChoosingATakenVoice_SwapsBothRows()
    {
        _viewModel.Open(_exercise);
        var (anna, tom) = (_viewModel.Speakers[0], _viewModel.Speakers[1]);
        var (annasVoice, tomsVoice) = (anna.Voice, tom.Voice);

        anna.Voice = tomsVoice;

        Assert.That((anna.Voice, tom.Voice), Is.EqualTo((tomsVoice, annasVoice)));
    }

    [Test]
    public void Choices_AreSavedAndComeBack()
    {
        _viewModel.Open(_exercise);
        _viewModel.Speed = 0.7999999;
        _viewModel.SecondsBetweenSentences = 7;
        _viewModel.IncludeNarrator = true;
        _viewModel.Speakers[1].Voice = VoiceCatalog.All.Single(v => v.Name == "Zephyr");

        _viewModel.Close();
        Assert.That(_viewModel.IsOpen, Is.False);
        _viewModel.Open(_exercise);

        Assert.Multiple(() =>
        {
            Assert.That(_viewModel.Speed, Is.EqualTo(0.8));
            Assert.That(_viewModel.SecondsBetweenSentences, Is.EqualTo(7));
            Assert.That(_viewModel.IncludeNarrator, Is.True);
            Assert.That(_viewModel.Speakers[1].Voice!.Name, Is.EqualTo("Zephyr"));
        });
    }

    [Test]
    public async Task Listen_PlaysAllSentencesWithoutAFile()
    {
        _viewModel.Open(_exercise);
        _viewModel.SecondsBetweenSentences = 0;
        var (anna, tom) = (_viewModel.Speakers[0].Voice!.Name, _viewModel.Speakers[1].Voice!.Name);

        await _viewModel.ListenCommand.ExecuteAsync(null).WaitAsync(Limit);

        Assert.Multiple(() =>
        {
            Assert.That(_audio.Player.Played, Is.EqualTo(new[] { $"{anna}: Guten Tag.|{anna}: Wie geht es dir?|{tom}: Gut.|" }));
            Assert.That(_audio.Writer.Written, Is.Empty);
            Assert.That(_viewModel.IsWorking, Is.False);
            Assert.That(_audio.LastMessage, Is.EqualTo((MessageKind.Info, string.Empty)));
        });
    }

    [Test]
    public async Task Stop_StopsTheSound()
    {
        _audio.Player.PlaysUntilStopped = true;
        _viewModel.Open(_exercise);

        var listening = _viewModel.ListenCommand.ExecuteAsync(null);
        await _audio.Player.Started.WaitAsync(Limit);
        Assert.That(_viewModel.IsWorking, Is.True);
        Assert.That(_viewModel.SaveAudioCommand.CanExecute(null), Is.False);

        _viewModel.StopCommand.Execute(null);
        await listening.WaitAsync(Limit);

        Assert.That(_audio.Player.Stopped, Is.EqualTo(1));
        Assert.That(_viewModel.IsWorking, Is.False);
        Assert.That(_audio.LastMessage.Kind, Is.EqualTo(MessageKind.Info));
    }

    [Test]
    public async Task Sample_StopsTheAudioAndPlaysTheFirstSentence()
    {
        _audio.Player.PlaysUntilStopped = true;
        _viewModel.Open(_exercise);
        _ = _viewModel.ListenCommand.ExecuteAsync(null);
        await _audio.Player.Started.WaitAsync(Limit);
        var row = _viewModel.Speakers[0];

        var sample = _viewModel.PlaySampleCommand.ExecuteAsync(row);
        await _audio.Player.Started.WaitAsync(Limit);

        Assert.That(_audio.Player.Stopped, Is.EqualTo(1), "the whole audio has stopped first");
        Assert.That(_audio.Player.Played[1], Is.EqualTo($"{row.Voice!.Name}: Guten Tag.|"));
        Assert.That(_viewModel.IsWorking, Is.True);

        _viewModel.StopCommand.Execute(null);
        await sample.WaitAsync(Limit);
    }

    [Test]
    public async Task OpeningAnotherExercise_StopsTheSound()
    {
        _audio.Player.PlaysUntilStopped = true;
        _viewModel.Open(_exercise);
        var listening = _viewModel.ListenCommand.ExecuteAsync(null);
        await _audio.Player.Started.WaitAsync(Limit);

        _viewModel.Open(_exercise);
        await listening.WaitAsync(Limit);

        Assert.That(_audio.Player.Stopped, Is.EqualTo(1));
        Assert.That(_viewModel.IsWorking, Is.False);
    }

    [Test]
    public async Task Save_AfterListening_NeedsNoNewSentence()
    {
        _viewModel.Open(_exercise);
        await _viewModel.ListenCommand.ExecuteAsync(null).WaitAsync(Limit);

        await _viewModel.SaveAudioCommand.ExecuteAsync(null).WaitAsync(Limit);

        Assert.Multiple(() =>
        {
            Assert.That(_audio.Writer.Written, Is.EqualTo(new[] { Path.Combine(_audio.Folder, "Lektion5.de.mp3") }));
            Assert.That(_audio.Synthesizer.Requests, Has.Count.EqualTo(3));
            Assert.That(_audio.LastMessage.Kind, Is.EqualTo(MessageKind.Success));
            Assert.That(_audio.LastMessage.Text, Does.Contain("Lektion5.de.mp3"));
            Assert.That(_viewModel.IsSaving, Is.False);
        });
    }

    [TestCase(true, 1)]
    [TestCase(false, 0)]
    public async Task Save_FileExists_Asks(bool answer, int written)
    {
        Directory.CreateDirectory(_audio.Folder);
        File.WriteAllText(Path.Combine(_audio.Folder, "Lektion5.de.mp3"), "old");
        _dialogs.Answer = answer;
        _viewModel.Open(_exercise);

        await _viewModel.SaveAudioCommand.ExecuteAsync(null).WaitAsync(Limit);

        Assert.That(_dialogs.Question, Does.Contain("Lektion5.de.mp3 already exists"));
        Assert.That(_audio.Writer.Written, Has.Count.EqualTo(written));
    }

    [Test]
    public async Task Save_WhileSaving_SamplesAreLocked()
    {
        _audio.Writer.Wait = new TaskCompletionSource();
        _viewModel.Open(_exercise);

        var saving = _viewModel.SaveAudioCommand.ExecuteAsync(null);
        Assert.That(_viewModel.PlaySampleCommand.CanExecute(_viewModel.Speakers[0]), Is.False);
        Assert.That(_viewModel.StopCommand.CanExecute(null), Is.True);

        _viewModel.StopCommand.Execute(null);
        await saving.WaitAsync(Limit);

        Assert.That(_audio.Writer.Written, Is.Empty);
        Assert.That(_viewModel.PlaySampleCommand.CanExecute(_viewModel.Speakers[0]), Is.True);
    }

    [Test]
    public async Task Failures_AreShown()
    {
        _viewModel.Open(_exercise);

        _audio.Synthesizer.Error = new SpeechException("Quota exceeded.");
        await _viewModel.ListenCommand.ExecuteAsync(null).WaitAsync(Limit);
        Assert.That(_audio.LastMessage, Is.EqualTo((MessageKind.Error, "Quota exceeded.")));

        _audio.Synthesizer.Error = null;
        _audio.Player.Error = new AudioOutputException("No sound device.");
        await _viewModel.ListenCommand.ExecuteAsync(null).WaitAsync(Limit);
        Assert.That(_audio.LastMessage, Is.EqualTo((MessageKind.Error, "No sound device.")));

        _audio.Writer.Error = new IOException("The disk is full.");
        await _viewModel.SaveAudioCommand.ExecuteAsync(null).WaitAsync(Limit);
        Assert.That(_audio.LastMessage.Text, Does.Contain("The disk is full."));
        Assert.That(_viewModel.IsWorking, Is.False);
    }

    [Test]
    public void Open_TooManySpeakers_StaysClosed()
    {
        _exercise.Speakers = [.. Enumerable.Range(1, 31).Select(i => new Speaker($"S{i}", "x", Gender.Unknown))];

        _viewModel.Open(_exercise);

        Assert.That(_viewModel.IsOpen, Is.False);
        Assert.That(_audio.LastMessage.Kind, Is.EqualTo(MessageKind.Error));
    }
}
