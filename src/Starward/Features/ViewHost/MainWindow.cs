using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Starward.Features.GameLauncher;
using System;
using Windows.Graphics;
using Windows.System;

namespace Starward.Features.ViewHost;

[INotifyPropertyChanged]
public sealed partial class MainWindow : WindowBase
{
    public static new MainWindow? Current { get; private set; }

    public MainWindow()
    {
        Current = this;
        MainWindowId = AppWindow.Id;
        InitializeComponent();
        Title = "Starward";
        AppWindow.TitleBar.ExtendsContentIntoTitleBar = true;
        AppWindow.TitleBar.PreferredHeightOption = TitleBarHeightOption.Tall;
        AppWindow.Resize(new SizeInt32 { Width = 1200, Height = 676 });
        AdaptTitleBarButtonColorToActuallTheme();
        Content.KeyDown += Content_KeyDown;
        AppWindow.Closing += AppWindow_Closing;
        WeakReferenceMessenger.Default.Register<GameStartedMessage>(this, OnGameStarted);
        Activate();
    }

    public override void Hide()
    {
        base.Hide();
        WeakReferenceMessenger.Default.Send(new MainWindowStateChangedMessage
        {
            Hide = true,
            CurrentTime = DateTimeOffset.Now,
        });
    }

    private void Content_KeyDown(object sender, Microsoft.UI.Xaml.Input.KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Escape)
        {
            Hide();
        }
    }

    private void OnGameStarted(object _, GameStartedMessage __)
    {
        switch (AppConfig.StartGameAction)
        {
            case StartGameAction.Hide:
                Hide();
                break;
            case StartGameAction.Minimize:
                Minimize();
                break;
        }
    }

    private void AppWindow_Closing(AppWindow sender, AppWindowClosingEventArgs args)
    {
        if (AppConfig.CloseWindowOption == MainWindowCloseOption.Hide)
        {
            args.Cancel = true;
            Hide();
        }
    }
}
