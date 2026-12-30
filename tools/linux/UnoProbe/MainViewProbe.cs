using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Starward.Core;
using Starward.Core.HoYoPlay;
using Starward.Features.GameLauncher;
using Starward.Features.GameSelector;
using Starward.Features.Passport;
using System.Windows.Input;

namespace Starward
{
    // 仅供 GameSwitcher.xaml 的 CanReorderItems 绑定使用，固定禁用拖动排序。
    internal static class AppConfig
    {
        public static bool IsAdmin => true;
    }
}

namespace Starward.Features.ViewHost
{
    // 这里只负责框架导航和展示模型。不能引用原版 AppConfig、数据库和账号服务。
    [INotifyPropertyChanged]
    public sealed partial class MainView : UserControl
    {
        public GameId CurrentGameId { get; private set => SetProperty(ref field, value); } = GameId.FromGameBiz(GameBiz.hkrpg_cn)!;
        public LauncherConfigModel CurrentLauncherConfig { get; } = new();
        public PassportUserInfoModel? CurrentPassportUser { get; set; }
        public List<PassportUserInfoModel> PassportUsers { get; } = [new()
        {
            Aid = 100000001,
            Nickname = Lang.Culture.Name == "en-US" ? "Offline probe user" : "离线探针用户",
            AvatarUrl = "ms-appx:///Assets/Image/icon_hoyoplay.png",
        }];

        public bool AuthLoginGameByPassportAccount
        {
            get;
            set
            {
                field = value;
                Console.WriteLine($"Offline toggle: {value}");
            }
        }

        public ICommand ShowLauncherConfigViewCommand { get; } = new RelayCommand(() => Console.WriteLine("Offline: launcher settings"));
        public ICommand HypLoginCommand { get; } = new RelayCommand(() => Console.WriteLine("Offline: login blocked"));
        public ICommand HypLogoutCommand { get; } = new RelayCommand(() => Console.WriteLine("Offline: logout blocked"));

        public MainView()
        {
            CurrentPassportUser = PassportUsers[0];
            InitializeComponent();
            Button_HypLogout.Visibility = Visibility.Visible;
            var account = (Button)((Border)MainView_NavigationView.PaneFooter).Child;
            account.Flyout.Opened += (_, _) => Console.WriteLine("Offline: account opened");
            account.Flyout.Closed += (_, _) => Console.WriteLine("Offline: account closed");
            Loaded += (_, _) => Console.WriteLine($"MainView probe loaded: passportUsers={PassportUsers.Count}, icons={GameSwitcher.PinnedGameIcons.Count}");
            NavigateToLauncher();
        }

        private void NavigateToLauncher()
        {
            if (!MainView_Frame.Navigate(typeof(GameLauncherPage), CurrentGameId))
            {
                throw new InvalidOperationException("Offline launcher navigation failed.");
            }
        }

        private void NavigationView_ItemInvoked(NavigationView sender, NavigationViewItemInvokedEventArgs args) =>
            Console.WriteLine($"Offline navigation: {args.InvokedItemContainer?.Tag}");

        private void Button_HypLogout_Click(object sender, RoutedEventArgs args) => HypLogoutCommand.Execute(null);

        private void GameSwitcher_CurrentGameChanged(object? sender, PinnedGameIcon icon)
        {
            CurrentGameId = icon.GameId;
            NavigateToLauncher();
        }

        private void GameSwitcher_SizeChanged(object sender, SizeChangedEventArgs args) =>
            GameSwitcher.MaxWidth = Math.Max(0, ActualWidth - GameSwitcher.Margin.Left - GameSwitcher.Margin.Right);
    }
}

namespace Starward.Features.GameSelector
{
    // 上游 LauncherConfigModel.GetAll() 还会读取自定义配置；这里仅提供内存图标需要的字段。
    public sealed class LauncherConfigModel
    {
        public string Id => "offline";
        public string Name => "Offline";
        public string? SmallIcon => null;
        public bool CanLogin => true;
    }

    public sealed partial class GameSwitcher : UserControl
    {
        public List<PinnedGameIcon> PinnedGameIcons { get; } = [CreateIcon(GameBiz.hkrpg_cn), CreateIcon(GameBiz.hk4e_cn)];
        public event EventHandler<PinnedGameIcon>? CurrentGameChanged;

        public GameSwitcher()
        {
            PinnedGameIcons[0].IsSelected = true;
            InitializeComponent();
        }

        private static PinnedGameIcon CreateIcon(GameBiz biz)
        {
            var id = GameId.FromGameBiz(biz)!;
            return new PinnedGameIcon(new LauncherConfigModel(), new GameInfo
            {
                Id = id.Id, GameBiz = biz, Display = new GameInfoDisplay { Name = biz.Value },
            });
        }

        private void Grid_GameIcon_Tapped(object sender, TappedRoutedEventArgs args)
        {
            var selected = (PinnedGameIcon)((Grid)sender).DataContext;
            if (selected.IsSelected) return;
            foreach (var icon in PinnedGameIcons) icon.IsSelected = icon == selected;
            CurrentGameChanged?.Invoke(this, selected);
        }

        private void Grid_GameIcon_PointerEntered(object sender, PointerRoutedEventArgs args) =>
            ((PinnedGameIcon)((Grid)sender).DataContext).MaskOpacity = 0;

        private void Grid_GameIcon_PointerExited(object sender, PointerRoutedEventArgs args)
        {
            var icon = (PinnedGameIcon)((Grid)sender).DataContext;
            icon.MaskOpacity = icon.IsSelected ? 0 : 1;
        }
    }

    public sealed class LauncherConfigView : UserControl
    {
        public GameId? CurrentGameId { get; set; }
    }
}

namespace Starward.Features.Background
{
    // 隔离 Win2D、视频和网络缓存；只用包内同一张图观察前景控件的布局。
    public sealed class AppBackground : Border
    {
        public GameId? CurrentGameId { get; set; }

        public AppBackground()
        {
            var image = new Image { Stretch = Stretch.UniformToFill };
            image.ImageOpened += (_, _) => Console.WriteLine("Offline: background opened");
            image.ImageFailed += (_, args) => Console.Error.WriteLine($"Background failed: {args.ErrorMessage}");
            // Uno 6/X11 在查找图片缩放资源时依赖已挂载的 XamlRoot，构造阶段还没有宿主。
            image.Loaded += (_, _) => image.Source = new BitmapImage(new Uri("ms-appx:///Assets/Image/UI_CutScene_1130320101A.png"));
            Child = image;
        }
    }
}
