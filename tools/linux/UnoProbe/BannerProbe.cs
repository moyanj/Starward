using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Starward.Core.HoYoPlay;
using System.Collections.Generic;
using System.Windows.Input;

namespace Starward.Controls
{
    // 只验证随包图片、圆角和拉伸。不是 ImageEx 缓存，不接受文件或网络地址。
    public sealed class CachedImage : Border
    {
        private readonly Image image = new();

        private string? currentSource;

        public CachedImage()
        {
            Child = image;
            image.ImageOpened += (_, _) => Console.WriteLine($"Banner probe image decoded: {currentSource}");
            image.ImageFailed += (_, args) => Console.Error.WriteLine($"Banner probe image failed: {args.ErrorMessage}");
        }

        public Stretch Stretch { get => image.Stretch; set => image.Stretch = value; }

        public static readonly DependencyProperty SourceProperty = DependencyProperty.Register(
            nameof(Source), typeof(string), typeof(CachedImage), new PropertyMetadata(null, OnSourceChanged));

        public string? Source
        {
            get => (string?)GetValue(SourceProperty);
            set => SetValue(SourceProperty, value);
        }

        private static void OnSourceChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
        {
            var cachedImage = (CachedImage)sender;
            var target = cachedImage.image;
            if (args.NewValue is not string { Length: > 0 } path)
            {
                cachedImage.currentSource = null;
                target.Source = null;
                return;
            }
            if (!Uri.TryCreate(path, UriKind.Absolute, out var uri) || uri.Scheme != "ms-appx" ||
                uri.Host.Length != 0 || !uri.AbsolutePath.StartsWith("/Assets/Image/", StringComparison.Ordinal))
            {
                throw new InvalidOperationException("Only bundled probe images are allowed.");
            }
            cachedImage.currentSource = uri.AbsoluteUri;
            target.Source = new BitmapImage(uri);
            Console.WriteLine($"Banner probe image source changed: {uri.AbsoluteUri}");
        }
    }
}

namespace Starward.Helpers
{
    // 保留 XAML 附加属性的类型；不模拟平台鼠标指针行为。
    public static class PointerCursor
    {
        public static readonly DependencyProperty CursorShapeProperty = DependencyProperty.RegisterAttached(
            "CursorShape", typeof(InputSystemCursorShape), typeof(PointerCursor), new PropertyMetadata(InputSystemCursorShape.Arrow));

        public static void SetCursorShape(UIElement element, InputSystemCursorShape value) => element.SetValue(CursorShapeProperty, value);
        public static InputSystemCursorShape GetCursorShape(UIElement element) =>
            (InputSystemCursorShape)element.GetValue(CursorShapeProperty);
    }
}

namespace Starward.Features.GameLauncher
{
    // 只验证原版 XAML 的动态集合绑定、FlipView 选择和包内图片解码；不调用原有网络服务。
    [INotifyPropertyChanged]
    public sealed partial class GameBannerAndPost : UserControl
    {
        private DispatcherQueueTimer? refreshTimer;
        private int refreshStep;

        public GameId? CurrentGameId { get; set; }
        public List<GameBanner>? Banners { get; set => SetProperty(ref field, value); }
        public List<GamePostGroup>? PostGroups { get; set => SetProperty(ref field, value); }
        public bool IsGameNoticesAlert => true;
        public ICommand OpenGameNoticeWindowCommand { get; } = new RelayCommand(() => Console.WriteLine("Offline: notices"));

        public GameBannerAndPost()
        {
            var english = Lang.Culture.Name == "en-US";
            Banners =
            [
                CreateBanner("probe-banner-sr", "ms-appx:///Assets/Image/icon_sr.jpg"),
#if !MAINVIEW_PROBE
                CreateBanner("probe-banner-ys", "ms-appx:///Assets/Image/icon_ys.jpg"),
#endif
            ];
            // 不设置 NavigateUri，防止 Hyperlink 在探针中唤起外部浏览器。
            PostGroups =
            [
                new GamePostGroup
                {
                    Header = english ? "Announcements" : "公告",
                    List = [new GamePost
                    {
                        Id = "probe-post",
                        Type = GamePostType.POST_TYPE_ANNOUNCE,
                        Title = english ? "Offline UI probe · announcement" : "离线界面探针 · 公告",
                        Date = "12/26",
                    }],
                },
#if !MAINVIEW_PROBE
                new GamePostGroup
                {
                    Header = english ? "Activities" : "活动",
                    List = [new GamePost
                    {
                        Id = "probe-activity",
                        Type = GamePostType.POST_TYPE_ACTIVITY,
                        Title = english ? "Offline UI probe · activity" : "离线界面探针 · 活动",
                        Date = "12/25",
                    }],
                },
#endif
            ];
            InitializeComponent();
            Opacity = 1;
            IsHitTestVisible = true;
        }

        private static GameBanner CreateBanner(string id, string imageUrl) => new()
        {
            Id = id,
            Image = new GameImage { Url = imageUrl },
        };

        public static string AddOne(int number) => (number + 1).ToString(System.Globalization.CultureInfo.InvariantCulture);

        private void Grid_BannerContainer_PointerEntered(object sender, PointerRoutedEventArgs args) =>
            Border_PipsPager.Visibility = Visibility.Visible;
        private void Grid_BannerContainer_PointerExited(object sender, PointerRoutedEventArgs args) =>
            Border_PipsPager.Visibility = Visibility.Collapsed;
        private void FlipView_Banner_Loaded(object sender, RoutedEventArgs args)
        {
            Console.WriteLine($"Banner probe loaded: banners={FlipView_Banner.Items.Count}, groups={PostGroups.Count}");
#if !MAINVIEW_PROBE
            refreshTimer = DispatcherQueue.CreateTimer();
            refreshTimer.Interval = TimeSpan.FromSeconds(1);
            refreshTimer.Tick += RefreshTimer_Tick;
            refreshTimer.Start();
#endif
        }

        private void RefreshTimer_Tick(DispatcherQueueTimer sender, object args)
        {
            switch (refreshStep++)
            {
                case 0:
                    FlipView_Banner.SelectedIndex = 1;
                    Console.WriteLine($"Banner probe selection changed: selected={FlipView_Banner.SelectedIndex}");
                    break;
                case 1:
                    try
                    {
                        Banners = [CreateBanner("probe-banner-refreshed", "ms-appx:///Assets/Image/icon_zzz.jpg")];
                        PostGroups =
                        [
                            new GamePostGroup
                            {
                                Header = Lang.Culture.Name == "en-US" ? "Updated" : "已更新",
                                List = [new GamePost
                                {
                                    Id = "probe-post-refreshed",
                                    Type = GamePostType.POST_TYPE_ANNOUNCE,
                                    Title = Lang.Culture.Name == "en-US" ? "Refreshed announcement" : "刷新后的公告",
                                    Date = "12/26",
                                }],
                            },
                        ];
                        Console.WriteLine($"Banner probe refresh applied: banners={Banners?.Count}, groups={PostGroups?.Count}");
                    }
                    catch (Exception ex)
                    {
                        Console.Error.WriteLine($"Banner probe refresh failed: {ex}");
                    }
                    break;
                default:
                    Banners = [];
                    PostGroups = [];
                    Console.WriteLine($"Banner probe empty content applied: banners={Banners.Count}, groups={PostGroups.Count}");
                    sender.Stop();
                    sender.Tick -= RefreshTimer_Tick;
                    refreshTimer = null;
                    break;
            }
        }
        private void Image_Banner_Tapped(object sender, TappedRoutedEventArgs args) =>
            Console.WriteLine("Offline: banner tapped");
    }
}
