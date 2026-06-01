using System.Text;

namespace QuizBee.Web.Services;

public interface IImageStorage
{
    Task<string?> SaveQuestionImageAsync(IFormFile? image, CancellationToken cancellationToken = default);
    void DeleteQuestionImage(string? relativePath);
}

public sealed class ImageStorage(IWebHostEnvironment environment) : IImageStorage
{
    private const long MaxFileSize = 5 * 1024 * 1024;
    private static readonly Dictionary<string, string> AllowedTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        [".jpg"] = "image/jpeg",
        [".jpeg"] = "image/jpeg",
        [".png"] = "image/png",
        [".webp"] = "image/webp",
        [".gif"] = "image/gif"
    };

    public async Task<string?> SaveQuestionImageAsync(IFormFile? image, CancellationToken cancellationToken = default)
    {
        if (image is null || image.Length == 0) return null;
        if (image.Length > MaxFileSize) throw new InvalidOperationException("Image must be 5 MB or smaller.");
        var extension = Path.GetExtension(image.FileName).ToLowerInvariant();
        if (!AllowedTypes.TryGetValue(extension, out var expectedContentType) ||
            !string.Equals(image.ContentType, expectedContentType, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Use a JPG, PNG, WEBP, or GIF image.");
        if (!await HasValidSignatureAsync(image, extension, cancellationToken))
            throw new InvalidOperationException("The uploaded file content does not match its image type.");

        var directory = Path.Combine(environment.WebRootPath, "uploads", "questions");
        Directory.CreateDirectory(directory);
        var fileName = $"{Guid.NewGuid():N}{extension}";
        await using var stream = File.Create(Path.Combine(directory, fileName));
        await image.CopyToAsync(stream, cancellationToken);
        return $"/uploads/questions/{fileName}";
    }

    public void DeleteQuestionImage(string? relativePath)
    {
        if (string.IsNullOrWhiteSpace(relativePath)) return;
        var fileName = Path.GetFileName(relativePath);
        var fullPath = Path.Combine(environment.WebRootPath, "uploads", "questions", fileName);
        if (File.Exists(fullPath)) File.Delete(fullPath);
    }

    private static async Task<bool> HasValidSignatureAsync(IFormFile image, string extension, CancellationToken cancellationToken)
    {
        var header = new byte[12];
        await using var stream = image.OpenReadStream();
        var bytesRead = await stream.ReadAsync(header, cancellationToken);
        if (bytesRead < 4) return false;
        return extension switch
        {
            ".jpg" or ".jpeg" => header[0] == 0xff && header[1] == 0xd8 && header[2] == 0xff,
            ".png" => bytesRead >= 8 && header[..8].SequenceEqual(new byte[] { 0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a }),
            ".gif" => Encoding.ASCII.GetString(header, 0, 4) == "GIF8",
            ".webp" => bytesRead >= 12 && Encoding.ASCII.GetString(header, 0, 4) == "RIFF" && Encoding.ASCII.GetString(header, 8, 4) == "WEBP",
            _ => false
        };
    }
}
