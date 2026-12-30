using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Starward.Core.Gacha.Genshin;
using Starward.Core.Gacha.StarRail;
using Starward.Core.Gacha.ZZZ;
using Starward.Core.DeviceFp;
using Starward.Core.GameNotice;
using Starward.Core.GameRecord.BH3;
using Starward.Core.GameRecord.Genshin;
using Starward.Core.GameRecord.Planet;
using Starward.Core.GameRecord.StarRail;
using Starward.Core.GameRecord.ZZZ;
using Starward.Core.HoYoPlay;
using Starward.Core.Passport;
using Starward.Core.SelfQuery;
using Starward.Features.GameInstall;
using Starward.Features.GameLauncher;
using Starward.Features.GameRecord;
using Starward.Features.GameRecord.BH3;
using Starward.Features.GameRecord.Genshin;
using Starward.Features.GameRecord.Planet;
using Starward.Features.GameRecord.StarRail;
using Starward.Features.GameRecord.ZZZ;
using Starward.Features.Gacha;
using Starward.Features.Gacha.UIGF;
using Starward.Features.Background;
using Starward.Features.Passport;
using Starward.Features.PlayTime;
using Starward.Features.SelfQuery;
using Starward.Features.Update;
using Starward.GameInstall;
using Starward.GameInstall.HotUpdate;
using Starward.Setup.Core;
using ZiggyCreatures.Caching.Fusion;

namespace Starward;

/// <summary>Linux service graph for the upstream UI; Windows-only registrations stay excluded.</summary>
public static partial class AppConfig
{
    private static readonly object ServiceProviderLock = new();
    private static IServiceProvider? _serviceProvider;

    public static void InitializeLinuxServices()
    {
        if (_serviceProvider is not null) return;

        lock (ServiceProviderLock)
        {
            if (_serviceProvider is not null) return;

            var services = new ServiceCollection();
            services.AddLogging(logging => logging.AddConsole());
            services.AddHttpClient().ConfigureHttpClientDefaults(builder =>
                builder.ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
                {
                    AutomaticDecompression = DecompressionMethods.All,
                    EnableMultipleHttp2Connections = true,
                    EnableMultipleHttp3Connections = true,
                    PooledConnectionLifetime = TimeSpan.FromMinutes(10),
                }));
            services.AddTransient<HttpClient>(provider => provider.GetRequiredService<IHttpClientFactory>().CreateClient());
            services.AddMemoryCache();
            services.AddFusionCache();

            services.AddSingleton<DeviceFpClient>();
            services.AddSingleton<WindowsDeviceFpService>();
            services.AddSingleton<PassportClient>();
            services.AddSingleton<PassportService>();
            services.AddSingleton<HoYoPlayClient>();
            services.AddSingleton<HoYoPlayService>();
            services.AddSingleton<GameNoticeClient>();
             services.AddSingleton<GameNoticeService>();
             services.AddSingleton<GameLauncherService>();
             services.AddSingleton<PlayTimeRecordService>();
             services.AddSingleton<PlayTimeStatsService>();
             services.AddSingleton<GameInstallService>();
             services.AddSingleton<GameConfigService>();
             services.AddSingleton<GameResourceService>();
             services.AddSingleton<GameRecordRoleService>();
             services.AddSingleton<GameRecordBH3Service>();
             services.AddSingleton<GameRecordGenshinService>();
             services.AddSingleton<GameRecordStarRailService>();
             services.AddSingleton<GameRecordZZZService>();
             services.AddSingleton<GameRecordPlanetService>();
             services.AddSingleton<GenshinGachaService>();
             services.AddSingleton<StarRailGachaService>();
             services.AddSingleton<ZZZGachaService>();
             services.AddSingleton<UIGFGachaService>();
             services.AddSingleton<GenshinBeyondGachaClient>();
             services.AddSingleton<GenshinBeyondGachaService>();
             services.AddSingleton<SelfQueryService>();
             services.AddSingleton<GenshinGachaClient>();
             services.AddSingleton<StarRailGachaClient>();
             services.AddSingleton<ZZZGachaClient>();
             services.AddSingleton<HyperionBH3Client>();
             services.AddSingleton<HoyolabBH3Client>();
             services.AddSingleton<HyperionGenshinClient>();
             services.AddSingleton<HoyolabGenshinClient>();
             services.AddSingleton<HyperionStarRailClient>();
             services.AddSingleton<HoyolabStarRailClient>();
             services.AddSingleton<HyperionZZZClient>();
             services.AddSingleton<HoyolabZZZClient>();
             services.AddSingleton<HyperionPlanetClient>();
             services.AddSingleton<HoyolabPlanetClient>();
             services.AddSingleton<BackgroundService>();
            services.AddHttpClient<ReleaseClient>();
            services.AddSingleton<SetupService>();
            services.AddTransient<UpdateService>();
             services.AddHttpClient<LogUploadClient>();
             services.AddSingleton<GenshinDispatchClient>();
             services.AddSingleton<GenshinHotUpdateService>();

            _serviceProvider = services.BuildServiceProvider(validateScopes: true);
        }
    }

    public static T GetService<T>() where T : class
    {
        InitializeLinuxServices();
        return _serviceProvider!.GetRequiredService<T>();
    }

    public static ILogger<T> GetLogger<T>() where T : class
    {
        InitializeLinuxServices();
        return _serviceProvider!.GetRequiredService<ILogger<T>>();
    }
}
