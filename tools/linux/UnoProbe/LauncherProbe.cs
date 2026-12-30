using CommunityToolkit.Mvvm.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Starward.Core;
using Starward.Core.HoYoPlay;
using System.Windows.Input;

namespace Starward.Features.GameLauncher
{
    // PageBase.OnNavigatedTo 接收真实 GameId，其他状态只来自内存，不探测安装或进程。
    public sealed partial class GameLauncherPage : PageBase
    {
        public GameState GameState { get; private set => SetProperty(ref field, value); } = GameState.StartGame;
        public string RunningGameInfo => "Offline probe";
        public string? RunningGameTime => null;
        public bool IsPredownloadButtonEnabled => true;
        public bool IsPredownloadFinished => false;
        public bool InstalledLocateGameEnabled => false;
        public bool IsInstallPathRemovableTipEnabled => false;
        public bool IsDX12OptionVisible => false;
        public bool EnableDX12 { get; set; }
        public List<GameServerConfig>? GameServers => null;
        public GameServerConfig? SelectedGameServer { get; set; }
        public ICommand ClickStartGameButtonCommand { get; }
        public ICommand PredownloadCommand { get; } = new RelayCommand(() => Console.WriteLine("Offline: predownload blocked"));
        public ICommand OpenGameLauncherSettingDialogCommand { get; } = new RelayCommand(() => Console.WriteLine("Offline: settings"));

        public GameLauncherPage()
        {
            ClickStartGameButtonCommand = new RelayCommand(() => GameState = GameState.GameIsRunning);
            InitializeComponent();
            Button_StartGame.PropertyChanged += (_, args) =>
            {
                if (args.PropertyName == nameof(StartGameButton.GameState) && Button_StartGame.GameState == GameState.GameIsRunning)
                    Console.WriteLine($"Offline action: {Button_StartGame.StartGameButtonText}");
            };
            Button_StartGame.Loaded += (_, _) =>
                Console.WriteLine($"Launcher loaded: {CurrentGameBiz.Value}, button={Button_StartGame.StartGameButtonText}");
        }

        private void RootGrid_DragLeave(object sender, DragEventArgs args) => args.Handled = true;
        private void RootGrid_DragOver(object sender, DragEventArgs args) => args.Handled = true;
        private void RootGrid_Drop(object sender, DragEventArgs args) => args.Handled = true;
        private void Hyperlink_LocateGame_Click(Hyperlink sender, HyperlinkClickEventArgs args) => Console.WriteLine("Offline: locate blocked");
        private void Hyperlink_DX12Intro_Click(Hyperlink sender, HyperlinkClickEventArgs args) => Console.WriteLine("Offline: external link blocked");
    }
}

namespace Starward.Features.PlayTime
{
    public sealed partial class PlayTimeButton : UserControl
    {
        public GameBiz CurrentGameBiz { get; set; }
        public TimeSpan PlayTimeTotal => new(12, 34, 0);
        public ICommand OpenStatsDialogCommand { get; } = new RelayCommand(() => Console.WriteLine("Offline: stats"));
        public PlayTimeButton() => InitializeComponent();
        public static string TimeSpanToString(TimeSpan time) => $"{(int)time.TotalHours}h {time.Minutes}m";
        private void UserControl_Loaded(object sender, RoutedEventArgs args) =>
            Console.WriteLine($"Offline play time: {TimeSpanToString(PlayTimeTotal)}");
    }
}

// 显式排除这三项业务控件，避免构造过程读取缓存、游戏路径和账号。
namespace Starward.Features.Background
{
    public sealed class BackgroundSwitcher : UserControl
    {
        public GameId? CurrentGameId { get; set; }
        public BackgroundSwitcher() => Visibility = Visibility.Collapsed;
    }
}

namespace Starward.Features.CloudGame
{
    public sealed class CloudGameButton : UserControl
    {
        public GameId? CurrentGameId { get; set; }
    }
}

namespace Starward.Features.GameRecord.DailyNote
{
    public sealed class DailyNoteButton : UserControl
    {
        public GameId? CurrentGameId { get; set; }
        public DailyNoteButton() => Visibility = Visibility.Collapsed;
    }
}
