using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using System;
using System.ComponentModel;
using System.Diagnostics;
using Windows.Graphics;
using Windows.System;


namespace Starward.Features.Background;

[INotifyPropertyChanged]
public sealed partial class BackgroundViewWindow : WindowBase
{


    public BackgroundViewWindow()
    {
        this.InitializeComponent();
        InitializeWindow();
        WeakReferenceMessenger.Default.Register<AccentColorChangedMessage>(this, OnAccentColorChanged);
    }



    private void InitializeWindow()
    {
        Title = "Starward - Background Viewer";
        AppWindow.TitleBar.ExtendsContentIntoTitleBar = true;
        AppWindow.TitleBar.IconShowOptions = IconShowOptions.ShowIconAndSystemMenu;
        SystemBackdrop = new DesktopAcrylicBackdrop();
        Content.KeyDown += Content_KeyDown;
        Closed += BackgroundViewWindow_Closed;
        AdaptTitleBarButtonColorToActuallTheme();
        SetIcon();
        if (AppWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.IsMaximizable = false;
            presenter.IsResizable = false;
        }
    }



    public override void CenterInScreen(int? width = null, int? height = null)
    {
        // Positioning is owned by the Linux compositor; request only the desired size.
        base.CenterInScreen(width, height);
    }



    public override void Show()
    {
        var window = AppWindow.GetFromWindowId(MainWindowId);
        if (window is null)
        {
            CenterInScreen(1200, 676);
        }
        else
        {
            AppWindow.Resize(window.Size);
        }
        base.Show();
    }



    private void OnAccentColorChanged(object _, AccentColorChangedMessage __)
    {
        FrameworkElement ele = (FrameworkElement)Content;
        ele.RequestedTheme = ele.ActualTheme switch
        {
            ElementTheme.Light => ElementTheme.Dark,
            ElementTheme.Dark => ElementTheme.Light,
            _ => ElementTheme.Default,
        };
        ele.RequestedTheme = ElementTheme.Default;
    }



    private void Content_KeyDown(object sender, Microsoft.UI.Xaml.Input.KeyRoutedEventArgs e)
    {
        if (e.Key is VirtualKey.Escape)
        {
            Close();
        }
    }


    private void BackgroundViewWindow_Closed(object sender, WindowEventArgs args)
    {
        try
        {
            WeakReferenceMessenger.Default.UnregisterAll(this);
            Content.KeyDown -= Content_KeyDown;
            Closed -= BackgroundViewWindow_Closed;
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex);
        }
    }



}
