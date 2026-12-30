using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Windows.Graphics.Imaging;

namespace Starward.Features.Screenshot;

/// <summary>Screenshot file utilities using Linux-safe .NET streams and Uno imaging APIs.</summary>
internal static class ScreenshotHelper
{
    public static bool IsSupportedExtension(string file) => Path.GetExtension(file).ToLowerInvariant() is
        ".jpg" or ".png" or ".webp" or ".heic" or ".avif" or ".jxl";

    public static List<string> WatcherFilters { get; } = new() { "*.jpg", "*.png", "*.webp", "*.heic", "*.avif", "*.jxl" };

    public static async Task WaitForFileReleaseAsync(string filePath, CancellationToken cancellation = default)
    {
        for (int attempt = 0; attempt < 30; attempt++)
        {
            try
            {
                using var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.None);
                return;
            }
            catch (IOException) when (attempt < 29)
            {
                await Task.Delay(100, cancellation);
            }
        }
        throw new TimeoutException($"Screenshot file remained unavailable for 3 seconds: {filePath}");
    }

    public static async Task<string> ConvertToJpgAsync(string filePath)
    {
        if (Path.GetExtension(filePath).Equals(".jpg", StringComparison.OrdinalIgnoreCase)) return filePath;

        string cacheDirectory = Path.Combine(AppConfig.CacheFolder, "cache");
        Directory.CreateDirectory(cacheDirectory);
        string outputPath = Path.Combine(cacheDirectory, Path.GetFileNameWithoutExtension(filePath) + ".jpg");

        using FileStream source = File.OpenRead(filePath);
        BitmapDecoder decoder = await BitmapDecoder.CreateAsync(source.AsRandomAccessStream());
        using SoftwareBitmap bitmap = await decoder.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Ignore);
        using var outputStream = new MemoryStream();
        var randomAccessStream = outputStream.AsRandomAccessStream();
        BitmapEncoder encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.JpegEncoderId, randomAccessStream);
        encoder.SetSoftwareBitmap(bitmap);
        await encoder.FlushAsync();
        await File.WriteAllBytesAsync(outputPath, outputStream.ToArray());
        return outputPath;
    }
}
