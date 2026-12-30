using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Starward.Features.Codec;
using Starward.Helpers;
using System.Collections.ObjectModel;
using Windows.ApplicationModel.DataTransfer;
using Windows.Foundation;
using Windows.Storage;
using Windows.Storage.Streams;
using Windows.System;
using Microsoft.UI.Xaml.Media.Imaging;

namespace Starward.Features.Screenshot;

/// <summary>
/// Linux implementation of the upstream image viewer. The original XAML and its
/// navigation/gallery/edit workflow are retained; Magick.NET supplies decoded
/// pixels because Win2D swap chains and Windows HDR display APIs are unavailable.
/// </summary>
[INotifyPropertyChanged]
public sealed partial class ImageViewWindow2 : Window
{
    private LinuxImageDocument? _document;
    private IRandomAccessStream? _imageStream;
    private CancellationTokenSource? _loadCancellation;
    private string? _currentFilePath;
    private Point _pointerStart;
    private bool _isPanning;

    public static new ImageViewWindow2? Current { get; private set; }

    public string CurrentFilePath
    {
        get => _currentFilePath ?? string.Empty;
        private set
        {
            if (SetProperty(ref _currentFilePath, value))
            {
                CurrentFileName = Path.GetFileName(value);
            }
        }
    }

    public string CurrentFileName { get; private set => SetProperty(ref field, value); } = string.Empty;
    public string CurrentPixelSizeText { get; private set => SetProperty(ref field, value); } = "-";
    public string CurrentFileSizeText { get; private set => SetProperty(ref field, value); } = "-";
    public ScreenshotItem? CurrentScreenshot { get; set => SetProperty(ref field, value); }
    public ObservableCollection<ScreenshotItem>? ScreenshotCollection { get; set => SetProperty(ref field, value); }
    public bool IsHDRImage { get; private set => SetProperty(ref field, value); }
    public float MaxCLL { get; private set => SetProperty(ref field, value); }
    public string ImageInformationText { get; private set => SetProperty(ref field, value); } = "-";
    public string MonitorInformationText { get; private set => SetProperty(ref field, value); } = "Linux compositor-managed SDR display; HDR and ICC transforms are not exposed by Uno.";
    public int DisplayMode { get; set => SetProperty(ref field, value); }
    public float SDRLuminance { get; set => SetProperty(ref field, value); } = 300;
    public double UIScale => Content?.XamlRoot?.RasterizationScale ?? 1d;

    public ImageViewWindow2()
    {
        Current = this;
        InitializeComponent();
        Title = "Starward — Image Viewer";
        AppWindow.TitleBar.ExtendsContentIntoTitleBar = true;
        AppWindow.TitleBar.PreferredHeightOption = TitleBarHeightOption.Tall;
        AppWindow.Resize(new Windows.Graphics.SizeInt32 { Width = 1080, Height = 720 });
        AppWindow.Closing += (_, _) => CancelImageLoad();
    }

    public async Task ShowWindowAsync(Microsoft.UI.WindowId windowId, ScreenshotItem screenshotItem, ObservableCollection<ScreenshotItem>? collection)
    {
        ArgumentNullException.ThrowIfNull(screenshotItem);
        ScreenshotCollection = collection;
        CurrentScreenshot = screenshotItem;
        AppWindow.Show();
        Activate();
        await LoadImageAsync(screenshotItem.FilePath);
    }

    public async Task ShowWindowAsync(Microsoft.UI.WindowId windowId, string file, bool showGallary)
    {
        if (showGallary && Directory.Exists(Path.GetDirectoryName(file)))
        {
            string directory = Path.GetDirectoryName(file)!;
            ScreenshotCollection = new ObservableCollection<ScreenshotItem>(
                Directory.EnumerateFiles(directory)
                    .Where(ScreenshotHelper.IsSupportedExtension)
                    .Select(path => new ScreenshotItem(path))
                    .OrderByDescending(item => item.CreationTime));
            CurrentScreenshot = ScreenshotCollection.FirstOrDefault(item => item.FilePath == file);
        }
        AppWindow.Show();
        Activate();
        await LoadImageAsync(file);
    }

    public void ShowWindow(Microsoft.UI.WindowId windowId)
    {
        AppWindow.Show();
        Activate();
    }

    public static Visibility ObjectToVisibility(object? value) => value is null ? Visibility.Collapsed : Visibility.Visible;
    public static Visibility ObjectToVisibilityReversed(bool? value) => value is true ? Visibility.Collapsed : Visibility.Visible;
    public static bool ObjectToBool(object? value) => value is not null;
    public static string AddOne(int value) => (value + 1).ToString();

    private async Task LoadImageAsync(string path)
    {
        CancelImageLoad();
        _loadCancellation = new CancellationTokenSource();
        CancellationToken token = _loadCancellation.Token;
        CurrentFilePath = path;
        CurrentScreenshot ??= new ScreenshotItem(path);
        StackPanel_NoImage.Visibility = Visibility.Collapsed;
        StackPanel_DisplayImageError.Visibility = Visibility.Collapsed;
        InfoBar_Tips.IsOpen = false;
        try
        {
            LinuxImageDocument document = await LinuxImageDocument.LoadAsync(path, token);
            token.ThrowIfCancellationRequested();
            _imageStream?.Dispose();
            _imageStream = new MemoryStream(document.PngBytes).AsRandomAccessStream();
            var bitmap = new BitmapImage();
            await bitmap.SetSourceAsync(_imageStream);
            token.ThrowIfCancellationRequested();
            CanvasSwapChainPanel_Image.Source = bitmap;
            CanvasSwapChainPanel_Image.Width = document.Width;
            CanvasSwapChainPanel_Image.Height = document.Height;
            ScrollViewer_Image.ChangeView(null, null, 1f, true);
            _document = document;
            CurrentPixelSizeText = $"{document.Width} × {document.Height}";
            CurrentFileSizeText = FormatBytes(new FileInfo(path).Length);
            ImageInformationText = $"{document.Width} × {document.Height}; {document.BitDepth}-bit; {document.SourceFormat}; {document.ColorSpace}; alpha: {(document.HasAlpha ? "yes" : "no")}";
            IsHDRImage = false;
            MaxCLL = 0;
            Button_EditImage.IsEnabled = false;
            Segmented_DisplayMode.IsEnabled = false;
            Slider_SDRLuminance.IsEnabled = false;
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            StackPanel_DisplayImageError.Visibility = Visibility.Visible;
            InfoBar_Tips.Title = ex.Message;
            InfoBar_Tips.Severity = InfoBarSeverity.Error;
            InfoBar_Tips.IsOpen = true;
        }
    }

    private void CancelImageLoad()
    {
        _loadCancellation?.Cancel();
        _loadCancellation?.Dispose();
        _loadCancellation = null;
        _imageStream?.Dispose();
        _imageStream = null;
    }

    private async void RootGrid_Loaded(object sender, RoutedEventArgs e)
    {
        if (CurrentScreenshot is not null)
        {
            await LoadImageAsync(CurrentScreenshot.FilePath);
        }
    }

    private void RootGrid_Unloaded(object sender, RoutedEventArgs e) => CancelImageLoad();
    private void Grid_SizeChanged(object sender, SizeChangedEventArgs e) { }

    private void RootGrid_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        switch (e.Key)
        {
            case VirtualKey.Escape:
                Close();
                e.Handled = true;
                break;
            case VirtualKey.Left:
                ShowPreviousImage();
                break;
            case VirtualKey.Right:
                ShowNextImage();
                break;
        }
    }

    private void Button_EditImage_Click(object sender, RoutedEventArgs e)
    {
        if (_document is not null)
        {
            Grid_EditImage.Visibility = Grid_EditImage.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;
        }
    }

    private async void MenuFlyoutItem_OpenNewFile_Click(object sender, RoutedEventArgs e)
    {
        if (Content?.XamlRoot is null) return;
        List<string> files = await FileDialogHelper.PickMultipleFilesAsync(Content.XamlRoot, ("Images", "*.png;*.jpg;*.jpeg;*.webp;*.avif;*.jxl;*.bmp;*.gif"));
        if (files.Count == 0) return;
        ScreenshotCollection = new ObservableCollection<ScreenshotItem>(files.Select(path => new ScreenshotItem(path)));
        CurrentScreenshot = ScreenshotCollection[0];
        await LoadImageAsync(files[0]);
    }

    private async void MenuFlyoutItem_OpenInExplorer_Click(object sender, RoutedEventArgs e)
    {
        string? directory = Path.GetDirectoryName(CurrentFilePath);
        if (!string.IsNullOrWhiteSpace(directory)) await LaunchDesktopHandlerAsync(directory);
    }

    private async void MenuFlyoutItem_OpenWithDefault_Click(object sender, RoutedEventArgs e) => await LaunchDesktopHandlerAsync(CurrentFilePath);
    private async void MenuFlyoutItem_OpenWith_Click(object sender, RoutedEventArgs e) => await LaunchDesktopHandlerAsync(CurrentFilePath);

    private async void MenuFlyoutItem_CopyFile_Click(object sender, RoutedEventArgs e)
    {
        if (File.Exists(CurrentFilePath))
        {
            IStorageFile file = await StorageFile.GetFileFromPathAsync(CurrentFilePath);
            ClipboardHelper.SetStorageItems(DataPackageOperation.Copy, file);
        }
    }

    private void MenuFlyoutItem_CopyPath_Click(object sender, RoutedEventArgs e) => ClipboardHelper.SetText(CurrentFilePath);

    private async void MenuFlyoutItem_CopyImage_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            IStorageFile file = await StorageFile.GetFileFromPathAsync(CurrentFilePath);
            ClipboardHelper.SetBitmap(file);
        }
        catch (Exception ex)
        {
            InfoBar_Tips.Title = $"Clipboard image transfer is unavailable: {ex.Message}";
            InfoBar_Tips.Severity = InfoBarSeverity.Warning;
            InfoBar_Tips.IsOpen = true;
        }
    }

    private async void Button_DeleteImage_Click(object sender, RoutedEventArgs e)
    {
        if (!File.Exists(CurrentFilePath)) return;
        File.Delete(CurrentFilePath);
        string? next = ScreenshotCollection?.FirstOrDefault(item => item.FilePath != CurrentFilePath && File.Exists(item.FilePath))?.FilePath;
        ScreenshotCollection?.Remove(ScreenshotCollection.FirstOrDefault(item => item.FilePath == CurrentFilePath)!);
        if (next is null)
        {
            CurrentScreenshot = null;
            CurrentFilePath = string.Empty;
            CanvasSwapChainPanel_Image.Source = null;
            StackPanel_NoImage.Visibility = Visibility.Visible;
        }
        else
        {
            CurrentScreenshot = ScreenshotCollection?.FirstOrDefault(item => item.FilePath == next);
            await LoadImageAsync(next);
        }
    }

    private void Button_OpenFullScreen_Click(object sender, RoutedEventArgs e) => AppWindow.SetPresenter(AppWindowPresenterKind.FullScreen);
    private void Button_CloseFullScreen_Click(object sender, RoutedEventArgs e) => AppWindow.SetPresenter(AppWindowPresenterKind.Overlapped);
    private void Button_Minimize_Click(object sender, RoutedEventArgs e) { if (AppWindow.Presenter is OverlappedPresenter p) p.Minimize(); }
    private void Button_CloseWindow_Click(object sender, RoutedEventArgs e) => Close();
    private void Button_PreviousImage_Click(object sender, RoutedEventArgs e) => ShowPreviousImage();
    private void Button_NextImage_Click(object sender, RoutedEventArgs e) => ShowNextImage();
    private void Button_ZoomToFitFactor_Click(object sender, RoutedEventArgs e) => ScrollViewer_Image.ChangeView(null, null, 1f, false);
    private void Button_ZoomOut_Click(object sender, RoutedEventArgs e) => ScrollViewer_Image.ChangeView(null, null, Math.Max(0.1f, ScrollViewer_Image.ZoomFactor / 1.2f), false);
    private void Button_ZoomIn_Click(object sender, RoutedEventArgs e) => ScrollViewer_Image.ChangeView(null, null, Math.Min(5f, ScrollViewer_Image.ZoomFactor * 1.2f), false);
    private void Button_CloseEditGrid_Click(object sender, RoutedEventArgs e) => Grid_EditImage.Visibility = Visibility.Collapsed;

    private async void Button_ExportImage_Click(object sender, RoutedEventArgs e)
    {
        if (_document is null || Content?.XamlRoot is null) return;
        string extension = Path.GetExtension(CurrentFilePath).ToLowerInvariant();
        if (extension is not (".jpg" or ".jpeg" or ".png" or ".avif" or ".jxl")) extension = ".png";
        string? outputPath = await FileDialogHelper.OpenSaveFileDialogAsync(Content.XamlRoot, Path.GetFileNameWithoutExtension(CurrentFilePath), ("Image", $"*{extension}"));
        if (string.IsNullOrWhiteSpace(outputPath)) return;
        await LinuxImageDocument.SaveAsync(_document, outputPath, Path.GetExtension(outputPath), 90);
    }

    private void ScrollViewer_Image_DoubleTapped(object sender, DoubleTappedRoutedEventArgs e)
    {
        ScrollViewer_Image.ChangeView(null, null, ScrollViewer_Image.ZoomFactor > 1.01f ? 1f : 2f, false);
    }

    private void ScrollViewer_Image_DragOver(object sender, DragEventArgs e) => e.AcceptedOperation = DataPackageOperation.Copy;

    private async void ScrollViewer_Image_Drop(object sender, DragEventArgs e)
    {
        if (!e.DataView.Contains(StandardDataFormats.StorageItems)) return;
        IReadOnlyList<IStorageItem> items = await e.DataView.GetStorageItemsAsync();
        string? path = items.OfType<IStorageFile>().FirstOrDefault(file => ScreenshotHelper.IsSupportedExtension(file.FileType))?.Path;
        if (path is not null) await LoadImageAsync(path);
    }

    private void ScrollViewer_Image_PointerPressed(object sender, PointerRoutedEventArgs e)
    {
        _pointerStart = e.GetCurrentPoint(ScrollViewer_Image).Position;
        _isPanning = e.GetCurrentPoint(ScrollViewer_Image).Properties.IsLeftButtonPressed && ScrollViewer_Image.ZoomFactor > 1.01f;
        if (_isPanning) ScrollViewer_Image.CapturePointer(e.Pointer);
    }

    private void ScrollViewer_Image_PointerMoved(object sender, PointerRoutedEventArgs e)
    {
        if (!_isPanning) return;
        Point point = e.GetCurrentPoint(ScrollViewer_Image).Position;
        ScrollViewer_Image.ChangeView(ScrollViewer_Image.HorizontalOffset - (point.X - _pointerStart.X), ScrollViewer_Image.VerticalOffset - (point.Y - _pointerStart.Y), null, true);
        _pointerStart = point;
    }

    private void ScrollViewer_Image_PointerReleased(object sender, PointerRoutedEventArgs e)
    {
        _isPanning = false;
        ScrollViewer_Image.ReleasePointerCapture(e.Pointer);
    }

    private void ScrollViewer_Image_PointerWheelChanged(object sender, PointerRoutedEventArgs e)
    {
        if (ScreenshotCollection is null) return;
        if (e.GetCurrentPoint(ScrollViewer_Image).Properties.MouseWheelDelta < 0) ShowNextImage(); else ShowPreviousImage();
    }

    private void GridView_ImageCollection_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (GridView_ImageCollection.SelectedItem is ScreenshotItem item && item.FilePath != CurrentFilePath)
        {
            CurrentScreenshot = item;
            _ = LoadImageAsync(item.FilePath);
        }
    }

    private void Slider_ZoomFactor_ManipulationDelta(object sender, ManipulationDeltaRoutedEventArgs e)
    {
        if (sender is Slider slider) ScrollViewer_Image.ChangeView(null, null, (float)slider.Value, true);
    }

    private void ShowPreviousImage()
    {
        if (ScreenshotCollection is null || ScreenshotCollection.Count == 0) return;
        int index = ScreenshotCollection.IndexOf(CurrentScreenshot!);
        if (index > 0) GridView_ImageCollection.SelectedIndex = index - 1;
    }

    private void ShowNextImage()
    {
        if (ScreenshotCollection is null || ScreenshotCollection.Count == 0) return;
        int index = ScreenshotCollection.IndexOf(CurrentScreenshot!);
        if (index + 1 < ScreenshotCollection.Count) GridView_ImageCollection.SelectedIndex = index + 1;
    }

    private async Task LaunchDesktopHandlerAsync(string path)
    {
        try
        {
            await FileDialogHelper.OpenPathAsync(path);
        }
        catch (Exception ex)
        {
            InfoBar_Tips.Title = $"Could not open the selected path: {ex.Message}";
            InfoBar_Tips.Severity = InfoBarSeverity.Error;
            InfoBar_Tips.IsOpen = true;
        }
    }


    private static string FormatBytes(long value)
    {
        string[] units = ["B", "KB", "MB", "GB"];
        double size = value;
        int index = 0;
        while (size >= 1024 && index < units.Length - 1) { size /= 1024; index++; }
        return $"{size:0.##} {units[index]}";
    }
}
