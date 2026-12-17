using System.Text;
using RubyPdfPlayer.Core.Validation;
using RubyPdfPlayer.LLM.Client.Pdf;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Fonts.Standard14Fonts;
using UglyToad.PdfPig.Writer;

namespace RubyPdfPlayer.LLM.Client.Tests.Pdf;

[TestFixture]
public class PdfInspectorTests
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

        Assert.That(new PdfInspector().GetPageCount(path), Is.EqualTo(pages));
    }

    [Test]
    public void CheckPdf_ThreePages_IsValid()
    {
        var result = InputLimitsValidator.CheckPdf(CreatePdf(3), new PdfInspector());

        Assert.That(result.IsValid, Is.True);
    }

    [Test]
    public void CheckPdf_FourPages_IsTooManyPages()
    {
        var result = InputLimitsValidator.CheckPdf(CreatePdf(4), new PdfInspector());

        Assert.That(result.Violation, Is.EqualTo(LimitViolation.TooManyPages));
    }

    [Test]
    public void GetPageCount_MissingFile_ThrowsFileNotFound()
    {
        var path = Path.Combine(_tempDir, "missing.pdf");

        Assert.Throws<FileNotFoundException>(() => new PdfInspector().GetPageCount(path));
    }

    [Test]
    public void GetPageCount_NotAPdf_ThrowsInvalidData()
    {
        var path = Path.Combine(_tempDir, "not-a-pdf.pdf");
        File.WriteAllText(path, "This is plain text, not a PDF.");

        Assert.Throws<InvalidDataException>(() => new PdfInspector().GetPageCount(path));
    }

    [Test]
    public void GetCharacterCount_CountsAllPages()
    {
        var builder = new PdfDocumentBuilder();
        var font = builder.AddStandard14Font(Standard14Font.Helvetica);
        builder.AddPage(PageSize.A4).AddText("Guten Tag", 12, new PdfPoint(50, 700), font);
        builder.AddPage(PageSize.A4).AddText("Hello", 12, new PdfPoint(50, 700), font);
        var path = Path.Combine(_tempDir, "text.pdf");
        File.WriteAllBytes(path, builder.Build());

        Assert.That(new PdfInspector().GetCharacterCount(path), Is.EqualTo("Guten Tag".Length + "Hello".Length));
    }

    [Test]
    public void GetCharacterCount_PdfWithoutText_IsZero()
    {
        Assert.That(new PdfInspector().GetCharacterCount(CreatePdf(1)), Is.Zero);
    }

    [Test]
    public void GetPageCount_LockedFile_ThrowsIOException()
    {
        var path = CreatePdf(1);
        using var locked = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);

        Assert.Throws<IOException>(() => new PdfInspector().GetPageCount(path));
    }

    // Made with qpdf (RC4, 128 bit): a one-page PDF that needs the password "secret" to open.
    private const string NeedsPasswordPdf = "JVBERi0xLjcKJb/3ov4KMSAwIG9iago8PCAvUGFnZXMgMiAwIFIgL1R5cGUgL0NhdGFsb2cgPj4KZW5kb2JqCjIgMCBvYmoKPDwgL0NvdW50IDEgL0tpZHMgWyAzIDAgUiBdIC9UeXBlIC9QYWdlcyA+PgplbmRvYmoKMyAwIG9iago8PCAvTWVkaWFCb3ggWyAwIDAgNTk1IDg0MiBdIC9QYXJlbnQgMiAwIFIgL1R5cGUgL1BhZ2UgPj4KZW5kb2JqCjQgMCBvYmoKPDwgL0ZpbHRlciAvU3RhbmRhcmQgL0xlbmd0aCAxMjggL08gPDBkYjU4NTVmYzUzMjY1NjllNzY1OTA2Y2FmNjRlNDQyOWE0YzIwZDZlOTk2ZmRlZjk2M2U5YjUwODBmOWUwODM+IC9QIC00IC9SIDMgL1UgPGZiYTI2M2QyNzBlMzI3ZDg5NjE4OGI5NGI2ZWM1YzY5MDEyMjQ1NmE5MWJhZTUxMzQyNzNhNmRiMTM0Yzg3YzQ+IC9WIDIgPj4KZW5kb2JqCnhyZWYKMCA1CjAwMDAwMDAwMDAgNjU1MzUgZiAKMDAwMDAwMDAxNSAwMDAwMCBuIAowMDAwMDAwMDY0IDAwMDAwIG4gCjAwMDAwMDAxMjMgMDAwMDAgbiAKMDAwMDAwMDE5NiAwMDAwMCBuIAp0cmFpbGVyIDw8IC9Sb290IDEgMCBSIC9TaXplIDUgL0lEIFs8YTQ1YmExYWExNWQ1Y2YzYmMyMzFlNmUxYjY5MjNlMDE+PGE0NWJhMWFhMTVkNWNmM2JjMjMxZTZlMWI2OTIzZTAxPl0gL0VuY3J5cHQgNCAwIFIgPj4Kc3RhcnR4cmVmCjQwMwolJUVPRgo=";

    // The same PDF, which opens without a password but has an owner password that restricts it.
    private const string RestrictedPdf = "JVBERi0xLjcKJb/3ov4KMSAwIG9iago8PCAvUGFnZXMgMiAwIFIgL1R5cGUgL0NhdGFsb2cgPj4KZW5kb2JqCjIgMCBvYmoKPDwgL0NvdW50IDEgL0tpZHMgWyAzIDAgUiBdIC9UeXBlIC9QYWdlcyA+PgplbmRvYmoKMyAwIG9iago8PCAvTWVkaWFCb3ggWyAwIDAgNTk1IDg0MiBdIC9QYXJlbnQgMiAwIFIgL1R5cGUgL1BhZ2UgPj4KZW5kb2JqCjQgMCBvYmoKPDwgL0ZpbHRlciAvU3RhbmRhcmQgL0xlbmd0aCAxMjggL08gPDU2NmZhODczZWUzM2M3OTdjZDNiOTA0ZmRhZGY4MTRhZmEzNGRmOWEzOGY2ZWQ0MWI5ODRlMmM2ZGEyYWE2ZjU+IC9QIC0yMDU2IC9SIDMgL1UgPDliN2U2MDA3MDFkODcyN2MxYzUzYTVjOTFiYjcyZDUzMDEyMjQ1NmE5MWJhZTUxMzQyNzNhNmRiMTM0Yzg3YzQ+IC9WIDIgPj4KZW5kb2JqCnhyZWYKMCA1CjAwMDAwMDAwMDAgNjU1MzUgZiAKMDAwMDAwMDAxNSAwMDAwMCBuIAowMDAwMDAwMDY0IDAwMDAwIG4gCjAwMDAwMDAxMjMgMDAwMDAgbiAKMDAwMDAwMDE5NiAwMDAwMCBuIAp0cmFpbGVyIDw8IC9Sb290IDEgMCBSIC9TaXplIDUgL0lEIFs8MDUyYjJiYzhmZTI0MDA4YzM4MjFlZDM5ZmU3NWY0NjQ+PDA1MmIyYmM4ZmUyNDAwOGMzODIxZWQzOWZlNzVmNDY0Pl0gL0VuY3J5cHQgNCAwIFIgPj4Kc3RhcnR4cmVmCjQwNgolJUVPRgo=";

    [TestCase(NeedsPasswordPdf, TestName = "GetPageCount_PdfNeedsPassword_ThrowsPasswordProtected")]
    [TestCase(RestrictedPdf, TestName = "GetPageCount_PdfWithOwnerPassword_ThrowsPasswordProtected")]
    public void GetPageCount_EncryptedPdf_ThrowsPasswordProtected(string base64)
    {
        var path = Path.Combine(_tempDir, "encrypted.pdf");
        File.WriteAllBytes(path, Convert.FromBase64String(base64));

        var ex = Assert.Throws<UnsupportedPdfException>(() => new PdfInspector().GetPageCount(path));

        Assert.That(ex!.Reason, Is.EqualTo(UnsupportedPdfReason.PasswordProtected));
    }

    [TestCase("<< /Fields [4 0 R] >>", TestName = "GetPageCount_FormInCatalog_ThrowsHasFormElements")]
    [TestCase("5 0 R", TestName = "GetPageCount_FormByReference_ThrowsHasFormElements")]
    [TestCase("<< /Fields [] /XFA (x) >>", TestName = "GetPageCount_XfaForm_ThrowsHasFormElements")]
    public void GetPageCount_PdfWithForm_ThrowsHasFormElements(string acroForm)
    {
        var path = CreatePdfWithAcroForm(acroForm);

        var ex = Assert.Throws<UnsupportedPdfException>(() => new PdfInspector().GetPageCount(path));

        Assert.That(ex!.Reason, Is.EqualTo(UnsupportedPdfReason.HasFormElements));
    }

    [Test]
    public void GetPageCount_EmptyForm_IsAccepted()
    {
        var path = CreatePdfWithAcroForm("<< /Fields [] >>");

        Assert.That(new PdfInspector().GetPageCount(path), Is.EqualTo(1));
    }

    /// <summary>Writes a one-page PDF by hand, because PdfPig can't create forms.</summary>
    private string CreatePdfWithAcroForm(string acroForm)
    {
        string[] objects =
        [
            $"<< /Type /Catalog /Pages 2 0 R /AcroForm {acroForm} >>",
            "<< /Type /Pages /Kids [3 0 R] /Count 1 >>",
            "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 595 842] /Annots [4 0 R] >>",
            "<< /Type /Annot /Subtype /Widget /FT /Tx /T (name) /Rect [50 700 250 720] /P 3 0 R >>",
            "<< /Fields 6 0 R >>",
            "[4 0 R]",
        ];

        var pdf = new StringBuilder("%PDF-1.7\n");
        var xref = new StringBuilder($"xref\n0 {objects.Length + 1}\n0000000000 65535 f \n");
        for (var i = 0; i < objects.Length; i++)
        {
            xref.Append($"{pdf.Length:D10} 00000 n \n");
            pdf.Append($"{i + 1} 0 obj\n{objects[i]}\nendobj\n");
        }

        var xrefStart = pdf.Length;
        pdf.Append(xref).Append($"trailer\n<< /Size {objects.Length + 1} /Root 1 0 R >>\nstartxref\n{xrefStart}\n%%EOF");

        var path = Path.Combine(_tempDir, "form.pdf");
        File.WriteAllText(path, pdf.ToString(), Encoding.ASCII);
        return path;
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
