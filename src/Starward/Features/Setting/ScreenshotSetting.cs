using CommunityToolkit.Mvvm.Input;
using Microsoft.UI.Xaml;
using Starward.Helpers;
using Starward.Features.Codec;
using Starward.Features.Screenshot;
using System.Diagnostics;
using System.IO;
using System;
using System.Threading.Tasks;

namespace Starward.Features.Setting;

/// <summary>
/// Linux screenshot preferences and test capture through the active desktop backend.
/// </summary>
public sealed partial class ScreenshotSetting : PageBase
{
    public ScreenshotSetting()
    {
        InitializeComponent();
        ScreenshotFolder = Directory.Exists(AppConfig.ScreenshotFolder)
            ? AppConfig.ScreenshotFolder!
            : Path.Combine(AppConfig.UserDataFolder, "Screenshots");
        Directory.CreateDirectory(ScreenshotFolder);
    }

    public string ScreenshotFolder { get; set => SetProperty(ref field, value); }

    public int ScreenshotForamt
    {
        get; set
        {
            if (SetProperty(ref field, value))
            {
                OnPropertyChanged(nameof(ScreenshotQualityVisibility));
                AppConfig.ScreenCaptureSavedFormat = value;
            }
        }
    } = AppConfig.ScreenCaptureSavedFormat;

    public int ScreenshotQuality
    {
        get; set
        {
            if (SetProperty(ref field, value))
            {
                AppConfig.ScreenCaptureEncodeQuality = value;
            }
        }
    } = AppConfig.ScreenCaptureEncodeQuality;

    public Visibility ScreenshotQualityVisibility => ScreenshotForamt > 0 ? Visibility.Visible : Visibility.Collapsed;

    public bool AutoConvertScreenshotToSDR
    {
        get; set
        {
            if (SetProperty(ref field, value)) AppConfig.AutoConvertScreenshotToSDR = value;
        }
    } = AppConfig.AutoConvertScreenshotToSDR;

    public bool AutoCopyScreenshotToClipboard
    {
        get; set
        {
            if (SetProperty(ref field, value)) AppConfig.AutoCopyScreenshotToClipboard = value;
        }
    } = AppConfig.AutoCopyScreenshotToClipboard;

    public bool EnableScreenshotColorManagement
    {
        get; set
        {
            if (SetProperty(ref field, value)) AppConfig.EnableScreenshotColorManagement = value;
        }
    } = AppConfig.EnableScreenshotColorManagement;

    [RelayCommand]
    private async Task ChangeScreenshotFolderAsync()
    {
        string? folder = await FileDialogHelper.PickFolderAsync(XamlRoot);
        if (folder is not null && Directory.Exists(folder))
        {
            ScreenshotFolder = folder;
            AppConfig.ScreenshotFolder = folder;
        }
    }

    [RelayCommand]
    private async Task OpenScreenshotFolderAsync()
    {
        Directory.CreateDirectory(ScreenshotFolder);
        try
        {
            using Process process = new()
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = "xdg-open",
                    UseShellExecute = false,
                    CreateNoWindow = true,
                }
            };
            process.StartInfo.ArgumentList.Add(ScreenshotFolder);
            if (!process.Start())
            {
                TextBlock_CaptureError.Text = "Unable to open the screenshot folder with xdg-open.";
                TextBlock_CaptureError.Visibility = Visibility.Visible;
            }
        }
        catch (Exception ex)
        {
            TextBlock_CaptureError.Text = $"Unable to open the screenshot folder: {ex.Message}";
            TextBlock_CaptureError.Visibility = Visibility.Visible;
        }
        await Task.CompletedTask;
    }

    [RelayCommand]
    private async Task TestCaptureAsync()
    {
        string outputDirectory = Path.Combine(ScreenshotFolder, "Starward");
        Directory.CreateDirectory(outputDirectory);
        string extension = ScreenshotForamt switch
        {
            1 => ".avif",
            2 => ".jxl",
            _ => ".png",
        };
        string outputPath = Path.Combine(outputDirectory, $"Starward_{DateTimeOffset.Now:yyyyMMdd_HHmmssff}{extension}");
        string? temporaryPngPath = null;
        try
        {
            if (extension == ".png")
            {
                await LinuxDesktopCapture.CaptureToPngAsync(outputPath);
            }
            else
            {
                temporaryPngPath = Path.Combine(outputDirectory, $".capture-{Guid.NewGuid():N}.png");
                await LinuxDesktopCapture.CaptureToPngAsync(temporaryPngPath);
                int quality = ScreenshotQuality switch
                {
                    0 => 80,
                    1 => 90,
                    2 => 100,
                    _ => 90,
                };
                await ImageBatchConverter.ConvertAsync(temporaryPngPath, outputPath, extension, quality);
            }

            if (AutoCopyScreenshotToClipboard)
            {
                await LinuxDesktopCapture.CopyFileToClipboardAsync(outputPath);
            }

            TextBlock_CaptureError.Text = $"Test screenshot saved: {outputPath}";
            TextBlock_CaptureError.Visibility = Visibility.Visible;
            InAppToast.MainWindow?.Success("Test screenshot saved", outputPath);
        }
        catch (Exception ex)
        {
            TextBlock_CaptureError.Text = $"Test screenshot failed: {ex.Message}";
            TextBlock_CaptureError.Visibility = Visibility.Visible;
        }
        finally
        {
            if (temporaryPngPath is not null && File.Exists(temporaryPngPath))
            {
                File.Delete(temporaryPngPath);
            }
        }
    }
}
