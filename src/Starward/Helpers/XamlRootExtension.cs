using Microsoft.UI.Xaml;
using Microsoft.UI.Windowing;
using Starward.Features.ViewHost;
using Windows.Foundation;
using Windows.Graphics;

namespace Starward.Helpers;

internal static class XamlRootExtension
{
    public static void SetWindowDragRectangles(this XamlRoot xamlRoot, params RectInt32[] rectangles)
    {
        if (MainWindow.Current is { } window) window.SetDragRectangles(rectangles);
    }

    public static void SetWindowDragRectangles(this XamlRoot xamlRoot, params Rect[] rectangles)
    {
        if (MainWindow.Current is not { } window) return;
        window.SetDragRectangles(rectangles.Select(rectangle => new RectInt32
        {
            X = (int)Math.Round(rectangle.X * xamlRoot.RasterizationScale),
            Y = (int)Math.Round(rectangle.Y * xamlRoot.RasterizationScale),
            Width = (int)Math.Round(rectangle.Width * xamlRoot.RasterizationScale),
            Height = (int)Math.Round(rectangle.Height * xamlRoot.RasterizationScale),
        }).ToArray());
    }

    public static double GetUIScaleFactor(this XamlRoot xamlRoot) => xamlRoot.RasterizationScale;

    public static AppWindow GetAppWindow(this XamlRoot xamlRoot)
    {
        return MainWindow.Current?.AppWindow
            ?? throw new InvalidOperationException("The XamlRoot is not attached to the active Starward Linux window.");
    }

    public static nint GetWindowHandle(this XamlRoot xamlRoot)
    {
        throw new PlatformNotSupportedException("Linux windows do not expose a Win32 HWND.");
    }
}
