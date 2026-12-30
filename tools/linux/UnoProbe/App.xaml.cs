using CommunityToolkit.Mvvm.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Starward.Features.GameInstall;
using Starward.Features.GameLauncher;
using Starward.GameInstall;

namespace UnoProbe;

public sealed partial class App : Application
{
    private Window? window;

    public App() => InitializeComponent();

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        Lang.Culture = System.Globalization.CultureInfo.GetCultureInfo(
            Environment.GetEnvironmentVariable("PROBE_LANGUAGE") ?? "zh-CN");
#if WEBVIEW_PROBE
        if (Environment.GetEnvironmentVariable("PROBE_PAGE") == "WebView")
        {
            WebViewProbe.Launch();
            return;
        }
#endif
#if MAINVIEW_PROBE
        if (Environment.GetEnvironmentVariable("PROBE_PAGE") == "MainView")
        {
            var view = new Starward.Features.ViewHost.MainView();
            window = new Window
            {
                Title = "Starward Linux · original MainView XAML probe",
                Content = view,
            };
            window.Activate();
            return;
        }
#endif
#if BANNER_PROBE
        if (Environment.GetEnvironmentVariable("PROBE_PAGE") == "Banner")
        {
            var banner = new GameBannerAndPost();
            window = new Window
            {
                Title = "Starward Linux · original banner XAML probe",
                Content = new Grid { Children = { banner } },
            };
            window.Activate();
            return;
        }
#endif
        var sample = new StartGameButton
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            GameState = GameState.StartGame,
            RunningGameProcessInfo = "Starward UI probe",
        };
        // 只切换展示状态，命令不连接游戏、安装服务或用户配置。
        sample.GameCommand = new RelayCommand(() =>
        {
            sample.GameState = GameState.GameIsRunning;
            Console.WriteLine($"Game command: {sample.StartGameButtonText}");
        });
        static GameInstallProgress Progress(GameInstallOperation operation, RunnerState state) =>
            new()
            {
                Operation = operation,
                State = state,
                Step = RunnerStep.Downloading,
                PercentProgress = 0.42,
                ProgressDisplay = ProgressDisplay.Progress | ProgressDisplay.NetworkBytes | ProgressDisplay.NetworkSpeed,
                NetworkTotalBytes = 1000000000,
                NetworkFinishedBytes = 420000000,
                NetworkDownloadSpeed = 10000000,
                RemainTimeSeconds = 58,
            };
        sample.SettingCommand = new RelayCommand(() =>
        {
            sample.GameState = GameState.Installing;
            sample.UpdateGameInstallTaskState(Progress(GameInstallOperation.Update, RunnerState.Running));
            Console.WriteLine($"Settings command: {sample.ProgressRingValue} {sample.GameActionAccessibilityText}");
        });
        var popup = (Popup)sample.FindName("Popup_GameInfoOrDownloadProgress");
        popup.Opened += (_, _) => Console.WriteLine($"Popup: {sample.GameState}");
        sample.Loaded += (_, _) => Console.WriteLine($"StartGameButton loaded: {sample.StartGameButtonText}");
        var predownload = new PreDownloadButton
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 440, 0),
        };
        predownload.PredownloadCommand = new RelayCommand(() =>
        {
            var next = predownload.State == RunnerState.Running ? RunnerState.Paused : RunnerState.Running;
            predownload.UpdateGameInstallTaskState(Progress(GameInstallOperation.Predownload, next));
            Console.WriteLine($"Predownload: {predownload.State} {predownload.ButtonText}");
        });
        var progressPopup = (Popup)predownload.FindName("Popup_DownloadProgress");
        progressPopup.Opened += (_, _) => Console.WriteLine($"Predownload popup: {predownload.State}");
        window = new Window
        {
            Title = "Starward Linux · GameLauncher",
            Content = new Grid { Children = { predownload, sample } },
        };
        window.Activate();
    }
}
