using RubyPdfPlayer.Audio.Sentences;
using RubyPdfPlayer.Core.Exercises;

namespace RubyPdfPlayer.Audio.Tests.Sentences;

/// <summary>In the test cases, "|" stands between the expected sentences.</summary>
[TestFixture]
public class SentenceSplitterTests
{
    [TestCase("Ja, das ist eine gute Ergänzung.| Dann vergessen wir nichts Wichtiges.")]
    [TestCase("Mein Vorschlag wäre, die Karten online zu kaufen.| Wie findest du das?")]
    [TestCase("Ich fasse kurz zusammen: Wir buchen Tickets früh, achten aufs Budget und planen die Rückfahrt sicher.")]
    [TestCase("Tickets.| Budget.| Treffpunkt.")]
    [TestCase("Konzertbesuch mit Freunden")]
    [TestCase("1. Können wir uns auf … einigen?")]
    [TestCase("2. Mir wäre wichtig, dass …")]
    [TestCase("Ich weiß nicht …| Vielleicht morgen.")]
    [TestCase("Wir treffen uns am 3. Mai in Berlin.| Kommst du?")]
    [TestCase("Das Konzert ist am 17.12. Abends fahren wir zurück.")]
    [TestCase("Das war 2026.| Danach kam nichts mehr.")]
    [TestCase("Wir nehmen z. B. Taxis oder z.B. Busse.| Gut.")]
    [TestCase("Das ist Dr. Weber.| Er ist nett.")]
    [TestCase("Das ist Max.| Und das ist Jan.| Beide kommen mit.")]
    [TestCase("Dann machen wir es so.| Bis morgen!")]
    [TestCase("Tickets, Taxi usw.| Das ist alles.")]
    [TestCase("Er sagte: „Ich komme.“| Dann ging er.")]
    [TestCase("Wirklich?!| Ja!")]
    [TestCase("Das kostet 3.50 Euro.| Gut.")]
    public void Split_German(string marked) => AssertSplit(marked, ExerciseLanguage.De);

    [TestCase("Good morning.| I would like a coffee, please.")]
    [TestCase("Mr. Smith is here.| So am I.| Let's go!")]
    [TestCase("It starts at 8.| Don't be late.")]
    [TestCase("We can use a taxi, e.g. Uber.| OK?")]
    public void Split_English(string marked) => AssertSplit(marked, ExerciseLanguage.En);

    [TestCase("Да, с удовольствием.| Я бы сначала уточнил(а) билеты.")]
    [TestCase("Это т. е. Москва.| Понятно.")]
    [TestCase("Билеты, такси и т. д.| Потом поедем домой.")]
    [TestCase("Это написал А. С. Пушкин.| Красиво.")]
    [TestCase("Это я.| Привет!")]
    [TestCase("Я помог им.| Потом мы ушли.")]
    public void Split_Russian(string marked) => AssertSplit(marked, ExerciseLanguage.Ru);

    [TestCase("")]
    [TestCase("  \n ")]
    [TestCase("…")]
    public void Split_NothingToSay_IsEmpty(string text)
    {
        Assert.That(SentenceSplitter.Split(text, ExerciseLanguage.De), Is.Empty);
    }

    [Test]
    public void Split_LineBreakIsASpace_EmptyLineEndsASentence()
    {
        var sentences = SentenceSplitter.Split("Im Café\r\n\r\nGuten Tag,\r\nAnna.", ExerciseLanguage.De);

        Assert.That(sentences, Is.EqualTo(new[] { "Im Café", "Guten Tag, Anna." }));
    }

    private static void AssertSplit(string marked, ExerciseLanguage language)
    {
        var sentences = SentenceSplitter.Split(marked.Replace("|", string.Empty), language);

        Assert.That(sentences, Is.EqualTo(marked.Split("| ")));
    }
}
