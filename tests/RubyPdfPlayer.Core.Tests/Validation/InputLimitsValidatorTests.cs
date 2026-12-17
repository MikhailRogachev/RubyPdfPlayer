using RubyPdfPlayer.Core.Interfaces;
using RubyPdfPlayer.Core.Settings;
using RubyPdfPlayer.Core.Validation;

namespace RubyPdfPlayer.Core.Tests.Validation;

[TestFixture]
public class InputLimitsValidatorTests
{
    [Test]
    public void Limits_HaveAgreedValues()
    {
        Assert.Multiple(() =>
        {
            Assert.That(InputLimits.MaxPages, Is.EqualTo(3));
            Assert.That(InputLimits.MaxCharacters, Is.EqualTo(10_000));
        });
    }

    [TestCase(0)]
    [TestCase(1)]
    [TestCase(3)]
    public void CheckPageCount_AtOrBelowLimit_IsValid(int pages)
    {
        var result = InputLimitsValidator.CheckPageCount(pages);

        Assert.Multiple(() =>
        {
            Assert.That(result.IsValid, Is.True);
            Assert.That(result.Violation, Is.EqualTo(LimitViolation.None));
            Assert.That(result.Actual, Is.EqualTo(pages));
            Assert.That(result.Limit, Is.EqualTo(InputLimits.MaxPages));
        });
    }

    [TestCase(4)]
    [TestCase(100)]
    public void CheckPageCount_AboveLimit_IsTooManyPages(int pages)
    {
        var result = InputLimitsValidator.CheckPageCount(pages);

        Assert.Multiple(() =>
        {
            Assert.That(result.IsValid, Is.False);
            Assert.That(result.Violation, Is.EqualTo(LimitViolation.TooManyPages));
            Assert.That(result.Actual, Is.EqualTo(pages));
        });
    }

    [Test]
    public void CheckPageCount_Negative_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => InputLimitsValidator.CheckPageCount(-1));
    }

    [Test]
    public void CheckPdf_UsesPdfInspector()
    {
        var inspector = new FakePdfInspector(4);

        var result = InputLimitsValidator.CheckPdf("exercise.pdf", inspector);

        Assert.Multiple(() =>
        {
            Assert.That(inspector.RequestedPath, Is.EqualTo("exercise.pdf"));
            Assert.That(result.Violation, Is.EqualTo(LimitViolation.TooManyPages));
        });
    }

    [TestCase(10_000, LimitViolation.None)]
    [TestCase(10_001, LimitViolation.TooManyCharacters)]
    public void CheckPdf_ChecksCharactersOfWholeDocument(int characters, LimitViolation expected)
    {
        var result = InputLimitsValidator.CheckPdf("exercise.pdf", new FakePdfInspector(3, characters));

        Assert.That(result.Violation, Is.EqualTo(expected));
    }

    [Test]
    public void CheckPdf_TooManyPages_DoesNotReadTheText()
    {
        var inspector = new FakePdfInspector(4, 20_000);

        InputLimitsValidator.CheckPdf("exercise.pdf", inspector);

        Assert.That(inspector.CharactersCounted, Is.False);
    }

    [Test]
    public void CheckPdf_NullInspector_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => InputLimitsValidator.CheckPdf("exercise.pdf", null!));
    }

    [TestCase("")]
    [TestCase(" ")]
    public void CheckPdf_EmptyPath_Throws(string path)
    {
        Assert.Throws<ArgumentException>(() => InputLimitsValidator.CheckPdf(path, new FakePdfInspector(1)));
    }

    [TestCase(0)]
    [TestCase(1)]
    [TestCase(10_000)]
    public void CheckText_AtOrBelowLimit_IsValid(int length)
    {
        var result = InputLimitsValidator.CheckText(new string('a', length));

        Assert.Multiple(() =>
        {
            Assert.That(result.IsValid, Is.True);
            Assert.That(result.Actual, Is.EqualTo(length));
            Assert.That(result.Limit, Is.EqualTo(InputLimits.MaxCharacters));
        });
    }

    [Test]
    public void CheckText_OneOverLimit_IsTooManyCharacters()
    {
        var result = InputLimitsValidator.CheckText(new string('a', 10_001));

        Assert.Multiple(() =>
        {
            Assert.That(result.IsValid, Is.False);
            Assert.That(result.Violation, Is.EqualTo(LimitViolation.TooManyCharacters));
            Assert.That(result.Actual, Is.EqualTo(10_001));
        });
    }

    [Test]
    public void CheckText_CombiningAccent_CountsAsOneCharacter()
    {
        // "ü" written as "u" + combining diaeresis (U+0308): two chars in .NET, one letter for the reader.
        var result = InputLimitsValidator.CheckText("über");

        Assert.That(result.Actual, Is.EqualTo(4));
    }

    [Test]
    public void CheckText_Null_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => InputLimitsValidator.CheckText(null!));
    }

    private sealed class FakePdfInspector(int pages, int characters = 0) : IPdfInspector
    {
        public bool CharactersCounted { get; private set; }

        public int GetCharacterCount(string pdfPath)
        {
            CharactersCounted = true;
            return characters;
        }

        public string? RequestedPath { get; private set; }

        public int GetPageCount(string pdfPath)
        {
            RequestedPath = pdfPath;
            return pages;
        }
    }
}
