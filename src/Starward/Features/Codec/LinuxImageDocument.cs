using ImageMagick;

namespace Starward.Features.Codec;

/// <summary>Decoded, orientation-corrected image data for Linux UI rendering and export.</summary>
internal sealed record LinuxImageDocument(
    byte[] PngBytes,
    uint Width,
    uint Height,
    string SourceFormat,
    uint BitDepth,
    bool HasAlpha,
    string ColorSpace)
{
    public static Task<LinuxImageDocument> LoadAsync(string path, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        if (!File.Exists(path))
        {
            throw new FileNotFoundException("The image file does not exist.", path);
        }

        return Task.Run(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            using var image = new MagickImage(path);
            image.AutoOrient();
            var document = new LinuxImageDocument(
                EncodePng(image),
                image.Width,
                image.Height,
                image.Format.ToString(),
                image.Depth,
                image.HasAlpha,
                image.ColorSpace.ToString());
            cancellationToken.ThrowIfCancellationRequested();
            return document;
        }, cancellationToken);
    }

    public static async Task SaveAsync(
        LinuxImageDocument document,
        string outputPath,
        string extension,
        int quality,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentException.ThrowIfNullOrWhiteSpace(outputPath);
        MagickFormat format = extension.ToLowerInvariant() switch
        {
            ".jpg" or ".jpeg" => MagickFormat.Jpeg,
            ".png" => MagickFormat.Png,
            ".avif" => MagickFormat.Avif,
            ".jxl" => MagickFormat.Jxl,
            _ => throw new NotSupportedException($"Unsupported image output format: {extension}"),
        };

        string fullOutputPath = Path.GetFullPath(outputPath);
        string outputDirectory = Path.GetDirectoryName(fullOutputPath)!;
        Directory.CreateDirectory(outputDirectory);
        string temporaryPath = Path.Combine(outputDirectory, $".{Path.GetFileName(fullOutputPath)}.{Guid.NewGuid():N}.tmp{extension}");

        try
        {
            await Task.Run(() =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                using var image = new MagickImage(document.PngBytes);
                image.Quality = (uint)Math.Clamp(quality, 0, 100);
                image.Format = format;
                image.Write(temporaryPath);
                cancellationToken.ThrowIfCancellationRequested();
            }, cancellationToken).ConfigureAwait(false);
            File.Move(temporaryPath, fullOutputPath, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporaryPath))
            {
                File.Delete(temporaryPath);
            }
        }
    }

    private static byte[] EncodePng(IMagickImage<byte> image)
    {
        using var stream = new MemoryStream();
        image.Write(stream, MagickFormat.Png);
        return stream.ToArray();
    }
}
