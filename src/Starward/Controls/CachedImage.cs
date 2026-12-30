using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.Extensions.Logging;
using Starward.Helpers;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Windows.Storage.Streams;

namespace Starward.Controls;

/// <summary>
/// Uno-native image surface used by the shared Starward XAML. It keeps the shared Source,
/// CornerRadius, Stretch and thumbnail XAML contract without depending on WinUI-only ImageEx.
/// </summary>
public sealed partial class CachedImage : Border
{
    private readonly Image _image;
    private readonly ILogger<CachedImage> _logger = AppConfig.GetLogger<CachedImage>();
    private CancellationTokenSource? _sourceLoadCancellationTokenSource;
    private Uri? _cachedSourceUri;
    private ImageSource? _cachedImageSource;
    private bool _isLoaded;

    public CachedImage()
    {
        _image = new Image { Stretch = Stretch.UniformToFill };
        _image.ImageFailed += Image_ImageFailed;
        Child = _image;
        Loaded += (_, _) =>
        {
            _isLoaded = true;
            _ = LoadSourceAsync(Source);
        };
        Unloaded += (_, _) =>
        {
            _isLoaded = false;
            _sourceLoadCancellationTokenSource?.Cancel();
        };
    }

    public static readonly DependencyProperty SourceProperty = DependencyProperty.Register(
        nameof(Source), typeof(object), typeof(CachedImage), new PropertyMetadata(null, OnSourceChanged));

    public object? Source
    {
        get => GetValue(SourceProperty);
        set => SetValue(SourceProperty, value);
    }

    public static readonly DependencyProperty StretchProperty = DependencyProperty.Register(
        nameof(Stretch), typeof(Stretch), typeof(CachedImage), new PropertyMetadata(Stretch.UniformToFill, OnStretchChanged));

    public Stretch Stretch
    {
        get => (Stretch)GetValue(StretchProperty);
        set => SetValue(StretchProperty, value);
    }

    public static readonly DependencyProperty IsThumbnailProperty = DependencyProperty.Register(
        nameof(IsThumbnail), typeof(bool), typeof(CachedImage), new PropertyMetadata(false));

    public bool IsThumbnail
    {
        get => (bool)GetValue(IsThumbnailProperty);
        set => SetValue(IsThumbnailProperty, value);
    }

    public static readonly DependencyProperty PngThumbnailProperty = DependencyProperty.Register(
        nameof(PngThumbnail), typeof(bool), typeof(CachedImage), new PropertyMetadata(false));

    public bool PngThumbnail
    {
        get => (bool)GetValue(PngThumbnailProperty);
        set => SetValue(PngThumbnailProperty, value);
    }

    private static void OnSourceChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        var control = (CachedImage)sender;
        if (control._isLoaded)
        {
            _ = control.LoadSourceAsync(args.NewValue);
        }
    }

    private static void OnStretchChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        ((CachedImage)sender)._image.Stretch = (Stretch)args.NewValue;
    }

    private void Image_ImageFailed(object sender, ExceptionRoutedEventArgs args)
    {
        _logger.LogWarning(
            "Cached image failed to open from {ImageSource}: {ErrorMessage}", Source, args.ErrorMessage);
        if (_cachedSourceUri is not null && ReferenceEquals(_image.Source, _cachedImageSource))
        {
            _ = FileCache.DeleteCacheFile(_cachedSourceUri.ToString());
            _cachedSourceUri = null;
            _cachedImageSource = null;
        }
    }

    private async Task LoadSourceAsync(object? source)
    {
        var sourceLoadCancellationTokenSource = new CancellationTokenSource();
        CancellationTokenSource? previousSourceLoadCancellationTokenSource = _sourceLoadCancellationTokenSource;
        _sourceLoadCancellationTokenSource = sourceLoadCancellationTokenSource;
        CancellationToken cancellationToken = sourceLoadCancellationTokenSource.Token;
        previousSourceLoadCancellationTokenSource?.Cancel();

        try
        {
            ImageSource? imageSource;
            Uri? cachedSourceUri = null;
            bool preserveCurrentImage = false;
            if (source is ImageSource existingImageSource)
            {
                imageSource = existingImageSource;
            }
            else
            {
                Uri? sourceUri = source switch
                {
                    Uri uri => uri,
                    string text when Uri.TryCreate(text, UriKind.Absolute, out Uri? absolute) => absolute,
                    string text when !string.IsNullOrWhiteSpace(text) && File.Exists(text) => new Uri(Path.GetFullPath(text)),
                    _ => null,
                };

                if (sourceUri is null)
                {
                    imageSource = null;
                }
                else if (sourceUri.Scheme == Uri.UriSchemeHttp || sourceUri.Scheme == Uri.UriSchemeHttps)
                {
                    cachedSourceUri = sourceUri;
                    string? cachedFile = await FileCache.GetFromCacheAsync(sourceUri.ToString(), cancellationToken: cancellationToken);
                    cancellationToken.ThrowIfCancellationRequested();
                    if (cachedFile is null)
                    {
                        imageSource = null;
                        preserveCurrentImage = true;
                    }
                    else
                    {
                        imageSource = await LoadBitmapAsync(cachedFile, cancellationToken);
                    }
                }
                else if (sourceUri.IsFile)
                {
                    imageSource = await LoadBitmapAsync(sourceUri.LocalPath, cancellationToken);
                }
                else
                {
                    imageSource = new BitmapImage(sourceUri);
                }
            }

            if (_isLoaded && !cancellationToken.IsCancellationRequested && !preserveCurrentImage)
            {
                _cachedSourceUri = cachedSourceUri;
                _cachedImageSource = cachedSourceUri is null ? null : imageSource;
                _image.Source = imageSource;
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Load cached image from {ImageSource}", source);
        }
        finally
        {
            if (ReferenceEquals(_sourceLoadCancellationTokenSource, sourceLoadCancellationTokenSource))
            {
                _sourceLoadCancellationTokenSource = null;
            }
            sourceLoadCancellationTokenSource.Dispose();
        }
    }

    private static async Task<BitmapImage> LoadBitmapAsync(string path, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using FileStream stream = new(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        var bitmap = new BitmapImage();
        await bitmap.SetSourceAsync(stream.AsRandomAccessStream());
        cancellationToken.ThrowIfCancellationRequested();
        return bitmap;
    }
}
