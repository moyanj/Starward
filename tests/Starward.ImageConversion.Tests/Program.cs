using ImageMagick;
using Starward.Features.Codec;

string testRoot = Path.Combine(Path.GetTempPath(), $"starward-image-convert-{Guid.NewGuid():N}");
Directory.CreateDirectory(testRoot);

try
{
    string sourcePath = Path.Combine(testRoot, "source.png");
    using (var source = new MagickImage(MagickColors.Crimson, 2, 2))
    {
        source.Write(sourcePath);
    }

    foreach (string extension in new[] { ".jpg", ".png", ".avif", ".jxl" })
    {
        string outputPath = Path.Combine(testRoot, $"output{extension}");
        await ImageBatchConverter.ConvertAsync(sourcePath, outputPath, extension, 82);
        if (!File.Exists(outputPath) || new FileInfo(outputPath).Length == 0)
        {
            throw new InvalidOperationException($"Conversion to {extension} did not produce an output file.");
        }

        using var output = new MagickImage(outputPath);
        if (output.Width != 2 || output.Height != 2)
        {
            throw new InvalidOperationException($"Conversion to {extension} changed image dimensions.");
        }
    }

    LinuxImageDocument document = await LinuxImageDocument.LoadAsync(sourcePath);
    if (document.Width != 2 || document.Height != 2 || document.PngBytes.Length == 0 || string.IsNullOrWhiteSpace(document.SourceFormat))
    {
        throw new InvalidOperationException("Linux image document did not preserve decoded image dimensions and metadata.");
    }

    string documentOutput = Path.Combine(testRoot, "document.avif");
    await LinuxImageDocument.SaveAsync(document, documentOutput, ".avif", 88);
    using (var reloadedDocumentOutput = new MagickImage(documentOutput))
    {
        if (reloadedDocumentOutput.Width != document.Width || reloadedDocumentOutput.Height != document.Height)
        {
            throw new InvalidOperationException("Linux image document export changed image dimensions.");
        }
    }

    using var cancellation = new CancellationTokenSource();
    cancellation.Cancel();
    try
    {
        await ImageBatchConverter.ConvertAsync(sourcePath, Path.Combine(testRoot, "cancelled.jpg"), ".jpg", 80, cancellation.Token);
        throw new InvalidOperationException("Pre-cancelled conversion unexpectedly completed.");
    }
    catch (OperationCanceledException)
    {
    }

    Console.WriteLine("PASS: Linux Magick.NET backend converted PNG to JPEG, PNG, AVIF and JPEG XL; image document decode/export preserved dimensions and metadata; cancellation honored.");
}
finally
{
    Directory.Delete(testRoot, recursive: true);
}
