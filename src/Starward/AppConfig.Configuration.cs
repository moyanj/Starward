using Starward.Helpers;
using Starward.Setup.Core;
using System.Globalization;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;

namespace Starward;

public static partial class AppConfig
{
    private static string _userDataFolder = string.Empty;

    public static string AppVersion { get; } = typeof(AppConfig).Assembly.GetName().Version?.ToString() ?? "0.0.0";
    public static string StarwardExecutePath => Environment.ProcessPath ?? Path.Combine(AppContext.BaseDirectory, "Starward.Linux");
    public static string? StarwardPortableLauncherExecutePath => StarwardExecutePath;
    public static InstallType InstallType { get; set; } = InstallType.Portable;
    public static bool IsPortable => InstallType is InstallType.Portable;
    public static string CacheFolder { get; private set; } = Path.Combine(ResolveXdgDirectory("XDG_CACHE_HOME", ".cache"), "starward");
    public static string ConfigPath { get; private set; } = Path.Combine(ResolveXdgDirectory("XDG_CONFIG_HOME", ".config"), "starward", "config.ini");
    public static string LogFile { get; private set; } = string.Empty;
    public static bool IsAdmin { get; private set; }
    public static bool IsAppInRemovableStorage { get; private set; }
    public static bool IsWidgetProviderProcess { get; set; }
    public static string? Language { get; set; }
    public static string UserDataFolder
    {
        get => _userDataFolder;
        set
        {
            _userDataFolder = value;
            Features.Database.DatabaseService.SetDatabase(value);
            GameInstall.GameFileDatabase.SetDatabase(value);
        }
    }

    public static void InitializeLinux(XdgDataRoot paths)
    {
        CacheFolder = paths.Cache;
        FileCache.Initialize(Path.Combine(CacheFolder, "images"));
        LogFile = Path.Combine(paths.Logs, $"Starward_{DateTime.Now:yyMMdd}.log");
        IsAdmin = GetEffectiveUserId() == 0;
        IsAppInRemovableStorage = DriveHelper.IsDeviceRemovableOrOnUSB(AppContext.BaseDirectory);
    }

    public static string? GetConfiguredLanguage()
    {
        if (!File.Exists(ConfigPath)) return null;
        foreach (string line in File.ReadLines(ConfigPath))
        {
            if (line.StartsWith("Language=", StringComparison.OrdinalIgnoreCase))
            {
                string value = line["Language=".Length..].Trim();
                return value.Length == 0 ? null : value;
            }
        }
        return null;
    }

    public static void SetLanguage(string? language)
    {
        if (string.IsNullOrWhiteSpace(language))
        {
            CultureInfo.CurrentUICulture = CultureInfo.InstalledUICulture;
            CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.InstalledUICulture;
            Language = null;
            return;
        }
        CultureInfo culture = CultureInfo.GetCultureInfo(language);
        CultureInfo.CurrentUICulture = culture;
        CultureInfo.DefaultThreadCurrentUICulture = culture;
        Language = culture.Name;
    }

    public static void LoadConfiguration()
    {
        try
        {
            SetLanguage(GetConfiguredLanguage());
        }
        catch (CultureNotFoundException)
        {
            SetLanguage(null);
        }
    }

    public static void SaveConfiguration()
    {
        string? directory = Path.GetDirectoryName(ConfigPath);
        if (string.IsNullOrWhiteSpace(directory)) throw new InvalidOperationException("The Linux configuration path has no parent directory.");
        Directory.CreateDirectory(directory);
        string temporary = ConfigPath + ".tmp";
        string content = $"Language={Language ?? string.Empty}{Environment.NewLine}UserDataFolder={UserDataFolder}{Environment.NewLine}";
        File.WriteAllText(temporary, content, new UTF8Encoding(false));
        File.Move(temporary, ConfigPath, true);
    }

    internal static XdgDataRoot ResolveDataRoot(string? dataDir)
    {
        bool isolated = !string.IsNullOrWhiteSpace(dataDir);
        string root = ResolveUserDataRoot(dataDir, GetConfiguredUserDataFolder(ConfigPath));

        if (Path.GetPathRoot(root) == root)
            throw new ArgumentException("The filesystem root cannot be used as Starward data directory.", nameof(dataDir));

        RejectSymlinkComponents(root);
        if (isolated)
            InitializeIsolatedRoot(root);
        else
            Directory.CreateDirectory(root);

        string cache = Path.Combine(root, "cache");
        string logs = Path.Combine(root, "log");
        Directory.CreateDirectory(cache);
        Directory.CreateDirectory(logs);
        return new XdgDataRoot(root, cache, logs);
    }

    internal static string? GetConfiguredUserDataFolder(string configPath)
    {
        if (!File.Exists(configPath)) return null;
        foreach (string line in File.ReadLines(configPath))
        {
            if (line.StartsWith("UserDataFolder=", StringComparison.OrdinalIgnoreCase))
            {
                string value = line["UserDataFolder=".Length..].Trim();
                if (value.Length == 0) return null;
                string configDirectory = Path.GetDirectoryName(Path.GetFullPath(configPath))!;
                return Path.IsPathFullyQualified(value)
                    ? Path.GetFullPath(value)
                    : Path.GetFullPath(value, configDirectory);
            }
        }
        return null;
    }

    internal static string ResolveUserDataRoot(string? dataDir, string? configuredDataDir)
    {
        if (!string.IsNullOrWhiteSpace(dataDir)) return Path.GetFullPath(dataDir);
        if (!string.IsNullOrWhiteSpace(configuredDataDir)) return Path.GetFullPath(configuredDataDir);
        return Path.Combine(ResolveXdgDirectory("XDG_DATA_HOME", Path.Combine(".local", "share")), "starward");
    }

    private static void InitializeIsolatedRoot(string root)
    {
        const string markerName = ".starward-linux-host-root";
        const string markerValue = "Starward Linux host isolated root";
        bool existed = Directory.Exists(root);
        string markerPath = Path.Combine(root, markerName);
        if (existed && File.Exists(markerPath))
        {
            RejectSymlinkComponents(markerPath);
            if (File.ReadAllText(markerPath).Trim() != markerValue)
                throw new IOException("The data directory ownership marker is invalid.");
        }
        else if (existed && Directory.EnumerateFileSystemEntries(root).Any())
        {
            throw new IOException("Refusing to initialize a non-empty directory not owned by this Linux host.");
        }

        Directory.CreateDirectory(root);
        try
        {
            using var marker = new FileStream(markerPath, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            using var writer = new StreamWriter(marker);
            writer.WriteLine(markerValue);
        }
        catch (IOException) when (File.Exists(markerPath))
        {
            RejectSymlinkComponents(markerPath);
            if (File.ReadAllText(markerPath).Trim() != markerValue)
                throw new IOException("The data directory ownership marker is invalid.");
        }
    }

    private static void RejectSymlinkComponents(string path)
    {
        string full = Path.GetFullPath(path);
        string? current = Path.GetPathRoot(full);
        foreach (string part in full[current!.Length..].Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries))
        {
            current = Path.Combine(current, part);
            FileSystemInfo info = Directory.Exists(current) ? new DirectoryInfo(current) : new FileInfo(current);
            if (info.Exists && (info.Attributes & System.IO.FileAttributes.ReparsePoint) != 0)
                throw new IOException("The data directory cannot contain a symbolic link or reparse point.");
        }
    }

    internal static string ResolveXdgDirectory(string variable, string fallback)
    {
        string? configuredPath = Environment.GetEnvironmentVariable(variable);
        string value = !string.IsNullOrWhiteSpace(configuredPath) && Path.IsPathFullyQualified(configuredPath)
            ? configuredPath
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), fallback);
        return Path.GetFullPath(value);
    }

    private static string ReadMachineId()
    {
        try
        {
            string value = File.ReadAllText("/etc/machine-id").Trim();
            if (value.Length > 0) return value;
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        return Environment.MachineName;
    }

    private static uint GetEffectiveUserId() => geteuid();

    public sealed record XdgDataRoot(string Root, string Cache, string Logs);

    [DllImport("libc", EntryPoint = "geteuid")]
    private static extern uint geteuid();
}
