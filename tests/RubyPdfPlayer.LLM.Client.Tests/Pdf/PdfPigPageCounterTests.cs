using RubyPdfPlayer.Core.Validation;
using RubyPdfPlayer.LLM.Client.Pdf;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Writer;

namespace RubyPdfPlayer.LLM.Client.Tests.Pdf;

[TestFixture]
public class PdfPigPageCounterTests
{
    private string _tempDir = null!;

    [SetUp]
    public void SetUp()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "RubyPdfPlayerTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
    }

    [TearDown]
    public void TearDown()
    {
        Directory.Delete(_tempDir, recursive: true);
    }

    [TestCase(1)]
    [TestCase(3)]
    [TestCase(4)]
    public void GetPageCount_ReturnsNumberOfPages(int pages)
    {
        var path = CreatePdf(pages);

        Assert.That(new PdfPigPageCounter().GetPageCount(path), Is.EqualTo(pages));
    }

    [Test]
    public void CheckPdf_ThreePages_IsValid()
    {
        var result = InputLimitsValidator.CheckPdf(CreatePdf(3), new PdfPigPageCounter());

        Assert.That(result.IsValid, Is.True);
    }

    [Test]
    public void CheckPdf_FourPages_IsTooManyPages()
    {
        var result = InputLimitsValidator.CheckPdf(CreatePdf(4), new PdfPigPageCounter());

        Assert.That(result.Violation, Is.EqualTo(LimitViolation.TooManyPages));
    }

    [Test]
    public void GetPageCount_MissingFile_ThrowsFileNotFound()
    {
        var path = Path.Combine(_tempDir, "missing.pdf");

        Assert.Throws<FileNotFoundException>(() => new PdfPigPageCounter().GetPageCount(path));
    }

    [Test]
    public void GetPageCount_NotAPdf_ThrowsInvalidData()
    {
        var path = Path.Combine(_tempDir, "not-a-pdf.pdf");
        File.WriteAllText(path, "This is plain text, not a PDF.");

        Assert.Throws<InvalidDataException>(() => new PdfPigPageCounter().GetPageCount(path));
    }

    private string CreatePdf(int pages)
    {
        var builder = new PdfDocumentBuilder();
        for (var i = 0; i < pages; i++)
        {
            builder.AddPage(PageSize.A4);
        }

        var path = Path.Combine(_tempDir, $"{pages}-pages.pdf");
        File.WriteAllBytes(path, builder.Build());
        return path;
    }
}
