using ImageMagick;

namespace Starward.Features.Codec;

/// <summary>Cross-platform codec backend for the original screenshot batch-convert window.</summary>
internal static class ImageBatchConverter
{
    public static async Task ConvertAsync(
        string sourcePath,
        string outputPath,
        string outputExtension,
        int quality,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourcePath);
        ArgumentException.ThrowIfNullOrWhiteSpace(outputPath);
        if (!File.Exists(sourcePath))
        {
            throw new FileNotFoundException("The source image does not exist.", sourcePath);
        }

        MagickFormat format = outputExtension.ToLowerInvariant() switch
        {
            ".jpg" or ".jpeg" => MagickFormat.Jpeg,
            ".png" => MagickFormat.Png,
            ".avif" => MagickFormat.Avif,
            ".jxl" => MagickFormat.Jxl,
            _ => throw new NotSupportedException($"Unsupported image output format: {outputExtension}"),
        };

        string outputDirectory = Path.GetDirectoryName(Path.GetFullPath(outputPath))!;
        Directory.CreateDirectory(outputDirectory);
        string temporaryPath = Path.Combine(
            outputDirectory,
            $".{Path.GetFileNameWithoutExtension(outputPath)}.{Guid.NewGuid():N}{Path.GetExtension(outputPath)}");

        try
        {
            await Task.Run(() =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                using var image = new MagickImage(sourcePath);
                image.Quality = (uint)Math.Clamp(quality, 0, 100);
                image.Format = format;
                image.Write(temporaryPath);
                cancellationToken.ThrowIfCancellationRequested();
            }, cancellationToken).ConfigureAwait(false);

            File.Move(temporaryPath, outputPath, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporaryPath))
            {
                File.Delete(temporaryPath);
            }
        }
    }
}
