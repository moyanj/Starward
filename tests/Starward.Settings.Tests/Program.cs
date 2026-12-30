using Dapper;
using Starward;
using Starward.Features.Database;
using Starward.Features.Passport;
using Starward.Features.Overlay;
using Starward.Features.GameSetting;
using Starward.Features.GameAccount;
using Starward.Core;
using Starward.Core.DeviceFp;
using Starward.GameInstall;
using System.Diagnostics;
using System.Globalization;

string? previousXdgCacheHome = Environment.GetEnvironmentVariable("XDG_CACHE_HOME");
string? previousXdgConfigHome = Environment.GetEnvironmentVariable("XDG_CONFIG_HOME");
string? previousXdgDataHome = Environment.GetEnvironmentVariable("XDG_DATA_HOME");
if (OperatingSystem.IsLinux())
{
    Environment.SetEnvironmentVariable("XDG_CACHE_HOME", "");
    Environment.SetEnvironmentVariable("XDG_CONFIG_HOME", "");
    Environment.SetEnvironmentVariable("XDG_DATA_HOME", "relative-starward-xdg-data");
}

string root = Path.Combine(Path.GetTempPath(), "starward-settings-test-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(root);
string configDirectory = Path.Combine(root, "config");
Directory.CreateDirectory(configDirectory);
string configPath = Path.Combine(configDirectory, "config.ini");
string configuredRelativeDataFolder = Path.Combine("..", "custom-data");
await File.WriteAllTextAsync(configPath, $"Language=ja-JP{Environment.NewLine}UserDataFolder={configuredRelativeDataFolder}{Environment.NewLine}");
try
{
    if (OperatingSystem.IsLinux())
    {
        string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        string expectedCache = Path.GetFullPath(Path.Combine(home, ".cache", "starward"));
        string expectedConfig = Path.GetFullPath(Path.Combine(home, ".config", "starward", "config.ini"));
        string expectedDataHome = Path.GetFullPath(Path.Combine(home, ".local", "share"));
        if (AppConfig.CacheFolder != expectedCache || AppConfig.ConfigPath != expectedConfig ||
            AppConfig.ResolveXdgDirectory("XDG_DATA_HOME", Path.Combine(".local", "share")) != expectedDataHome)
            throw new InvalidOperationException("Empty or relative XDG base-directory variables should use their standard home-directory fallbacks.");
    }

    string configuredDataFolder = Path.GetFullPath(Path.Combine(configDirectory, configuredRelativeDataFolder));
    if (AppConfig.GetConfiguredUserDataFolder(configPath) != configuredDataFolder ||
        AppConfig.ResolveUserDataRoot(null, AppConfig.GetConfiguredUserDataFolder(configPath)) != configuredDataFolder ||
        AppConfig.ResolveUserDataRoot(root, configuredDataFolder) != Path.GetFullPath(root))
        throw new InvalidOperationException("Configured user data directory or explicit command-line override was not resolved correctly.");

    AppConfig.UserDataFolder = root;
    DatabaseService.SetDatabase(root);

    AppConfig.SetLanguage("en-US");
    if (AppConfig.Language != "en-US" || CultureInfo.CurrentUICulture.Name != "en-US" ||
        CultureInfo.DefaultThreadCurrentUICulture?.Name != "en-US")
        throw new InvalidOperationException("Explicit application language was not applied to UI culture.");
    AppConfig.SetLanguage(null);
    if (AppConfig.Language is not null || CultureInfo.CurrentUICulture.Name != CultureInfo.InstalledUICulture.Name ||
        CultureInfo.DefaultThreadCurrentUICulture?.Name != CultureInfo.InstalledUICulture.Name)
        throw new InvalidOperationException("Following the system language did not restore the installed UI culture.");

    bool defaultPreview = AppConfig.EnablePreviewRelease;
    AppConfig.EnablePreviewRelease = !defaultPreview;
    if (AppConfig.EnablePreviewRelease != !defaultPreview)
        throw new InvalidOperationException("Boolean setting round-trip failed.");

    const string expectedVersion = "11.0.42-preview.3";
    AppConfig.IgnoreVersion = expectedVersion;
    if (AppConfig.IgnoreVersion != expectedVersion)
        throw new InvalidOperationException("String setting round-trip failed.");

    const string gameId = "hk4e_global";
    const string specificVersion = "9.9.1";
    AppConfig.SetValue(specificVersion, "RuntimeTest", gameId);
    if (AppConfig.GetValue<string>(null, "RuntimeTest", gameId) != specificVersion)
        throw new InvalidOperationException("Per-game setting round-trip failed.");

    AppConfig.ClearCache();
    if (AppConfig.EnablePreviewRelease != !defaultPreview || AppConfig.IgnoreVersion != expectedVersion ||
        AppConfig.GetValue<string>(null, "RuntimeTest", gameId) != specificVersion)
        throw new InvalidOperationException("Settings did not persist after cache reset.");

    var deviceFp = new WindowsDeviceFpService(new DeviceFpClient());
    var request = deviceFp.CreateRequest(new DeviceExtListResult
    {
        ExtList = ["deviceUID", "cpuCores", "osVersion", "addressMAC", "unknownField"],
    });
    var repeatedRequest = deviceFp.CreateRequest(new DeviceExtListResult { ExtList = ["deviceUID"] });
    if (request.Platform != "3" || request.DeviceId != repeatedRequest.DeviceId || request.SeedId != repeatedRequest.SeedId ||
        request.SeedTime != repeatedRequest.SeedTime || request.ExtFields.Contains("unknownField", StringComparison.Ordinal) is false ||
        request.DeviceFp.Length != 10 || request.DeviceFp.Any(character => !char.IsAsciiDigit(character)) ||
        deviceFp.GetDeviceId() != request.DeviceId || deviceFp.GetDeviceFp().Length != 10)
        throw new InvalidOperationException("Linux device fingerprint request identity or ext fields were invalid.");

    if (OperatingSystem.IsLinux())
    {
        /*
        var expectedResolution = new GraphicsSettings_PCResolution_h431323223
        {
            Width = 1920,
            Height = 1080,
            IsFullScreen = false,
        };
        GameSettingService.SetGameResolutionSetting(new GameBiz(GameBiz.hk4e_global), expectedResolution);
        var restoredResolution = GameSettingService.GetGameResolutionSetting(new GameBiz(GameBiz.hk4e_global));
        if (restoredResolution?.Width != 1920 || restoredResolution.Height != 1080 || restoredResolution.IsFullScreen)
            throw new InvalidOperationException("Linux game-setting JSON resolution round-trip failed.");
        */

        var gameBiz = new GameBiz(GameBiz.hk4e_global);
        try
        {
            GameSettingService.GetGameResolutionSetting(gameBiz);
            throw new InvalidOperationException("Linux game-registry reads should report unsupported.");
        }
        catch (PlatformNotSupportedException)
        {
        }
        try
        {
            GameSettingService.SetGameResolutionSetting(gameBiz, new GraphicsSettings_PCResolution_h431323223
            {
                Width = 1920,
                Height = 1080,
                IsFullScreen = false,
            });
            throw new InvalidOperationException("Linux game-registry writes should report unsupported.");
        }
        catch (PlatformNotSupportedException)
        {
        }
        if (Directory.Exists(Path.Combine(root, "GameSettings")))
            throw new InvalidOperationException("Unsupported Linux game settings must not create a JSON fallback.");

        var gameAccountService = new GameAccountService(Microsoft.Extensions.Logging.Abstractions.NullLogger<GameAccountService>.Instance);
        if (gameAccountService.GetGameAccountFromRegistry(gameBiz) is not null)
            throw new InvalidOperationException("Linux game-account registry reads should not return an account.");
        try
        {
            gameAccountService.ChangeGameAccount(new GameAccount { GameBiz = gameBiz, Value = [] });
            throw new InvalidOperationException("Linux game-account registry writes should report unsupported.");
        }
        catch (PlatformNotSupportedException)
        {
        }

        string hardLinkDirectory = Path.Combine(root, "hard-links");
        Directory.CreateDirectory(hardLinkDirectory);
        string firstPath = Path.Combine(hardLinkDirectory, "first.bin");
        string secondPath = Path.Combine(hardLinkDirectory, "second.bin");
        await File.WriteAllBytesAsync(firstPath, [1, 2, 3, 4]);
        if (!FileSystemAdapter.CreateHardLink(secondPath, firstPath) ||
            !FileSystemAdapter.TryGetFileIdentity(firstPath, out ulong firstVolume, out long firstLow, out long firstHigh) ||
            !FileSystemAdapter.TryGetFileIdentity(secondPath, out ulong secondVolume, out long secondLow, out long secondHigh) ||
            firstVolume == 0 || firstVolume != secondVolume || firstLow != secondLow || firstHigh != secondHigh)
            throw new InvalidOperationException("Linux hard-link file identity was not stable across aliases.");
    }

    using (Process gameProcess = Process.Start(new ProcessStartInfo("sleep", "0.2") { UseShellExecute = false })
        ?? throw new InvalidOperationException("Could not start the process-lifecycle test child."))
    {
        RunningGameService.AddRuninngGame(new GameBiz(GameBiz.hk4e_global), gameProcess);
        if (RunningGameService.GetRunningGameCount() != 1)
            throw new InvalidOperationException("Linux running-game service did not register a live process.");

        await gameProcess.WaitForExitAsync();
        if (RunningGameService.GetRunningGameCount() != 0)
            throw new InvalidOperationException("Linux running-game service retained an exited process.");
    }

    using var connection = DatabaseService.CreateConnection();
    int schemaVersion = connection.QuerySingle<int>("PRAGMA USER_VERSION;");
    int settingCount = connection.QuerySingle<int>("SELECT COUNT(*) FROM Setting;");
    if (schemaVersion != 24 || settingCount != 6)
        throw new InvalidOperationException($"Unexpected database verification: schema={schemaVersion}, settings={settingCount}.");

    Console.WriteLine($"PASS: upstream AppConfig SQLite settings, Linux device-fingerprint request, game-process lifecycle, unsupported game-registry access without JSON fallback, schema={schemaVersion}, rows={settingCount}, stable identity, ext fields, and global/per-game settings round-trip.");
}
finally
{
    AppConfig.ClearCache();
    AppConfig.UserDataFolder = string.Empty;
    Directory.Delete(root, recursive: true);
    Environment.SetEnvironmentVariable("XDG_CACHE_HOME", previousXdgCacheHome);
    Environment.SetEnvironmentVariable("XDG_CONFIG_HOME", previousXdgConfigHome);
    Environment.SetEnvironmentVariable("XDG_DATA_HOME", previousXdgDataHome);
}
