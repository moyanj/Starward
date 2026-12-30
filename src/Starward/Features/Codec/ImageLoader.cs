using System.IO;
using System.Threading.Tasks;
using Windows.Graphics.Imaging;

namespace Starward.Features.Codec;

/// <summary>Linux-compatible image metadata loader used by the upstream screenshot list.</summary>
internal static class ImageLoader
{
    public static async Task<(uint Width, uint Height)> GetImagePixelSizeAsync(string filePath)
    {
        using FileStream stream = File.OpenRead(filePath);
        BitmapDecoder decoder = await BitmapDecoder.CreateAsync(stream.AsRandomAccessStream());
        return (decoder.PixelWidth, decoder.PixelHeight);
    }
}
