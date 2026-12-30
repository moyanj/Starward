using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using System;
using System.Runtime.InteropServices;
using Windows.Graphics;
using Windows.UI;

namespace Starward.Features;

/// <summary>
/// Cross-platform Uno window behavior shared by upstream feature windows.
/// Native placement, decorations and focus are left to the desktop compositor.
/// </summary>
public abstract partial class WindowBase : Window
{
    public static Microsoft.UI.WindowId MainWindowId { get; protected set; }

    /// <summary>Uno desktop currently reports logical coordinates; compositor scaling is applied by the platform.</summary>
    public double UIScale => 1d;

    protected WindowBase()
    {
    }

    public virtual void Show()
    {
        Activate();
    }

    public virtual void Hide() => AppWindow.Hide();

    public virtual void Minimize()
    {
        if (AppWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.Minimize();
        }
    }

    public virtual void CenterInScreen(int? width = null, int? height = null)
    {
        SizeInt32 currentSize = AppWindow.Size;
        int targetWidth = width is > 0 ? width.Value : currentSize.Width;
        int targetHeight = height is > 0 ? height.Value : currentSize.Height;
        if (!X11WindowPlacement.TryGetScreenSize(out int screenWidth, out int screenHeight))
        {
            AppWindow.Resize(new SizeInt32 { Width = targetWidth, Height = targetHeight });
            return;
        }

        int x = (screenWidth - targetWidth) / 2;
        int y = (screenHeight - targetHeight) / 2;
        AppWindow.Move(new PointInt32 { X = x, Y = y });
        AppWindow.Resize(new SizeInt32 { Width = targetWidth, Height = targetHeight });
    }

    public void SetIcon(string? iconPath = null)
    {
        if (!string.IsNullOrWhiteSpace(iconPath))
        {
            AppWindow.SetIcon(iconPath);
        }
    }

    public void SetDragRectangles(params RectInt32[] rectangles)
    {
        if (AppWindow.TitleBar.ExtendsContentIntoTitleBar)
        {
            AppWindow.TitleBar.SetDragRectangles(rectangles);
        }
    }

    public void AdaptTitleBarButtonColorToActuallTheme()
    {
        if (Content is not FrameworkElement element || !AppWindow.TitleBar.ExtendsContentIntoTitleBar)
        {
            return;
        }

        Color transparent = Color.FromArgb(0, 0, 0, 0);
        AppWindow.TitleBar.ButtonBackgroundColor = transparent;
        AppWindow.TitleBar.ButtonInactiveBackgroundColor = transparent;
        if (element.ActualTheme == ElementTheme.Light)
        {
            AppWindow.TitleBar.ButtonForegroundColor = Color.FromArgb(255, 0, 0, 0);
        }
        else if (element.ActualTheme == ElementTheme.Dark)
        {
            AppWindow.TitleBar.ButtonForegroundColor = Color.FromArgb(255, 255, 255, 255);
        }
    }

    public virtual void ChangeAccentColor(Color? backColor = null, Color? foreColor = null)
    {
        if (Content is not FrameworkElement element)
        {
            return;
        }

        element.RequestedTheme = element.ActualTheme == ElementTheme.Dark ? ElementTheme.Light : ElementTheme.Dark;
        element.RequestedTheme = ElementTheme.Default;
    }

    protected static bool ShouldAppsUseDarkMode() => Application.Current.RequestedTheme == ApplicationTheme.Dark;

    protected static bool ShouldSystemUseDarkMode() => Application.Current.RequestedTheme == ApplicationTheme.Dark;
}
