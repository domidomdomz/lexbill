using System.Text;
using LexBill.Api.Common.Storage;

namespace LexBill.UnitTests.Storage;

public sealed class FileSignatureValidatorTests
{
    [Fact]
    public void Validate_accepts_jpeg_magic_bytes()
    {
        byte[] jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10];
        var result = FileSignatureValidator.Validate(jpeg, jpeg.Length);

        Assert.True(result.IsSuccess);
        Assert.Equal("image/jpeg", result.Value!.ContentType);
        Assert.Equal(".jpg", result.Value.Extension);
    }

    [Fact]
    public void Validate_accepts_png_magic_bytes()
    {
        byte[] png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00];
        var result = FileSignatureValidator.Validate(png, png.Length);

        Assert.True(result.IsSuccess);
        Assert.Equal("image/png", result.Value!.ContentType);
        Assert.Equal(".png", result.Value.Extension);
    }

    [Fact]
    public void Validate_accepts_webp_magic_bytes()
    {
        byte[] webp = [0x52, 0x49, 0x46, 0x46, 0x24, 0x00, 0x00, 0x00, 0x57, 0x45, 0x42, 0x50];
        var result = FileSignatureValidator.Validate(webp, webp.Length);

        Assert.True(result.IsSuccess);
        Assert.Equal("image/webp", result.Value!.ContentType);
        Assert.Equal(".webp", result.Value.Extension);
    }

    [Fact]
    public void Validate_accepts_pdf_magic_bytes()
    {
        var pdf = Encoding.ASCII.GetBytes("%PDF-1.7\n%...");
        var result = FileSignatureValidator.Validate(pdf, pdf.Length);

        Assert.True(result.IsSuccess);
        Assert.Equal("application/pdf", result.Value!.ContentType);
        Assert.Equal(".pdf", result.Value.Extension);
    }

    [Fact]
    public void Validate_rejects_spoofed_text_or_html_file()
    {
        var html = Encoding.UTF8.GetBytes("<html><body>not a receipt</body></html>");
        var result = FileSignatureValidator.Validate(html, html.Length);

        Assert.False(result.IsSuccess);
        Assert.Equal(400, result.Error!.StatusCode);
    }

    [Fact]
    public void Validate_rejects_empty_file()
    {
        var result = FileSignatureValidator.Validate([], 0);

        Assert.False(result.IsSuccess);
        Assert.Equal(400, result.Error!.StatusCode);
    }

    [Fact]
    public void Validate_rejects_file_exceeding_5mb_and_accepts_exact_5mb()
    {
        byte[] jpeg = [0xFF, 0xD8, 0xFF, 0xE0];

        var atLimit = FileSignatureValidator.Validate(jpeg, FileSignatureValidator.MaxFileSizeBytes);
        Assert.True(atLimit.IsSuccess);

        var overLimit = FileSignatureValidator.Validate(jpeg, FileSignatureValidator.MaxFileSizeBytes + 1);
        Assert.False(overLimit.IsSuccess);
        Assert.Equal(400, overLimit.Error!.StatusCode);
    }
}
