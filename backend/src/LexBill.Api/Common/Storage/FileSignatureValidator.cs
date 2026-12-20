using LexBill.Api.Common.Errors;

namespace LexBill.Api.Common.Storage;

public sealed record ValidatedFile(string ContentType, string Extension, long SizeBytes);

public static class FileSignatureValidator
{
    public const long MaxFileSizeBytes = 5 * 1024 * 1024; // 5 MB

    private static readonly byte[] JpegSignature = [0xFF, 0xD8, 0xFF];
    private static readonly byte[] PngSignature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
    private static readonly byte[] RiffSignature = [0x52, 0x49, 0x46, 0x46]; // "RIFF"
    private static readonly byte[] WebpSignature = [0x57, 0x45, 0x42, 0x50]; // "WEBP"
    private static readonly byte[] PdfSignature = [0x25, 0x50, 0x44, 0x46, 0x2D]; // "%PDF-"

    public static Result<ValidatedFile> Validate(ReadOnlySpan<byte> headerBytes, long totalSizeBytes)
    {
        if (totalSizeBytes <= 0 || headerBytes.Length == 0)
        {
            return Result<ValidatedFile>.Failure(
                DomainError.Validation("File cannot be empty."));
        }

        if (totalSizeBytes > MaxFileSizeBytes)
        {
            return Result<ValidatedFile>.Failure(
                DomainError.Validation($"File exceeds the maximum allowed size of {MaxFileSizeBytes / (1024 * 1024)} MB."));
        }

        if (headerBytes.Length >= JpegSignature.Length &&
            headerBytes[..JpegSignature.Length].SequenceEqual(JpegSignature))
        {
            return Result<ValidatedFile>.Success(new ValidatedFile("image/jpeg", ".jpg", totalSizeBytes));
        }

        if (headerBytes.Length >= PngSignature.Length &&
            headerBytes[..PngSignature.Length].SequenceEqual(PngSignature))
        {
            return Result<ValidatedFile>.Success(new ValidatedFile("image/png", ".png", totalSizeBytes));
        }

        if (headerBytes.Length >= 12 &&
            headerBytes[..4].SequenceEqual(RiffSignature) &&
            headerBytes.Slice(8, 4).SequenceEqual(WebpSignature))
        {
            return Result<ValidatedFile>.Success(new ValidatedFile("image/webp", ".webp", totalSizeBytes));
        }

        if (headerBytes.Length >= PdfSignature.Length &&
            headerBytes[..PdfSignature.Length].SequenceEqual(PdfSignature))
        {
            return Result<ValidatedFile>.Success(new ValidatedFile("application/pdf", ".pdf", totalSizeBytes));
        }

        return Result<ValidatedFile>.Failure(
            DomainError.Validation("Unsupported or spoofed file type. Allowed types: JPEG, PNG, WebP, and PDF."));
    }

    public static async Task<Result<ValidatedFile>> ValidateStreamAsync(
        Stream stream,
        long declaredLength,
        CancellationToken ct = default)
    {
        if (declaredLength <= 0)
        {
            return Result<ValidatedFile>.Failure(DomainError.Validation("File cannot be empty."));
        }

        if (declaredLength > MaxFileSizeBytes)
        {
            return Result<ValidatedFile>.Failure(
                DomainError.Validation($"File exceeds the maximum allowed size of {MaxFileSizeBytes / (1024 * 1024)} MB."));
        }

        if (stream.CanSeek)
        {
            stream.Position = 0;
        }

        var header = new byte[12];
        var bytesRead = 0;
        while (bytesRead < header.Length)
        {
            var read = await stream.ReadAsync(header.AsMemory(bytesRead, header.Length - bytesRead), ct);
            if (read == 0)
            {
                break;
            }

            bytesRead += read;
        }

        if (stream.CanSeek)
        {
            stream.Position = 0;
        }

        return Validate(header.AsSpan(0, bytesRead), declaredLength);
    }
}
