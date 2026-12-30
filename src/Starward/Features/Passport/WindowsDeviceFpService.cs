using Starward.Core;
using Starward.Core.DeviceFp;
using System.Globalization;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace Starward.Features.Passport;

/// <summary>Uses Linux system identity and procfs/sysfs data for the upstream device-fingerprint API.</summary>
internal sealed class WindowsDeviceFpService
{
    private const string DeviceIdKey = "LinuxDeviceFpDeviceId";
    private const string SeedIdKey = "LinuxDeviceFpSeedId";
    private const string SeedTimeKey = "LinuxDeviceFpSeedTime";
    private const string DeviceFpKey = "LinuxDeviceFpValue";
    private readonly DeviceFpClient _client;

    public WindowsDeviceFpService(DeviceFpClient client) => _client = client;

    /// <summary>Returns the stable Linux device identity shared by Passport requests.</summary>
    public string GetDeviceId() => ReadOrCreate(DeviceIdKey, GenerateDeviceId);

    /// <summary>Returns the persisted fingerprint or a protocol-compatible temporary value.</summary>
    public string GetDeviceFp() => AppConfig.GetValue<string>(null, DeviceFpKey) ?? RandomNumberGenerator.GetString("0123456789", 10);

    public async Task InitializeDeviceFpAsync(ServerRegion region, CancellationToken cancellationToken = default)
    {
        if (!string.IsNullOrWhiteSpace(AppConfig.GetValue<string>(null, DeviceFpKey)))
            return;

        DeviceExtListResult extList = await _client.GetExtListAsync(region, DevicePlatform.PC, cancellationToken).ConfigureAwait(false);
        var request = CreateRequest(extList);
        request.AppName = region switch
        {
            ServerRegion.miHoYo => "HYP_cn",
            ServerRegion.HoYoverse => "HYP_global",
            _ => throw new NotSupportedException($"Region '{region}' is not supported.")
        };
        DeviceFpResult result = await _client.GetDeviceFpAsync(region, request, cancellationToken).ConfigureAwait(false);
        if (!string.IsNullOrWhiteSpace(result.DeviceFp))
            AppConfig.SetValue(result.DeviceFp, DeviceFpKey);
    }

    public DeviceFpRequest CreateRequest(DeviceExtListResult extList)
    {
        string seedId = ReadOrCreate(SeedIdKey, () => RandomNumberGenerator.GetHexString(16, true));
        string seedTime = ReadOrCreate(SeedTimeKey, () => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds().ToString(CultureInfo.InvariantCulture));
        string deviceId = GetDeviceId();
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (string name in extList.ExtList ?? [])
        {
            values[name] = name switch
            {
                "osVersion" => ReadOsPrettyName(),
                "cpuName" => ReadCpuName(),
                "cpuCores" => Environment.ProcessorCount.ToString(CultureInfo.InvariantCulture),
                "cpuFrequency" => "unknown",
                "cpuType" => RuntimeInformation.ProcessArchitecture.ToString(),
                "deviceModel" => ReadProductName(),
                "deviceName" or "systemName" => Environment.MachineName,
                "deviceType" => "Desktop",
                "deviceUID" => deviceId,
                "gpuName" => ReadGpuName(),
                "gpuVendor" => "unknown",
                "gpuVendorID" or "gpuID" or "gpuMemory" or "gpuVersion" => "unknown",
                "gpuAPI" => "Vulkan/OpenGL",
                "isGpuMultiTread" => "false",
                "memorySize" or "ramCapacity" => ReadMemoryMiB(available: false),
                "ramRemain" => ReadMemoryMiB(available: true),
                "romCapacity" => ReadRootStorageMiB(available: false),
                "romRemain" => ReadRootStorageMiB(available: true),
                "screenSize" => "unknown",
                "addressMAC" => ReadMacAddress(),
                "packageVersion" => AppConfig.AppVersion,
                _ => "unknown"
            };
        }

        return new DeviceFpRequest
        {
            DeviceId = deviceId,
            SeedId = seedId,
            SeedTime = seedTime,
            Platform = "3",
            DeviceFp = GetDeviceFp(),
            AppName = "HYP",
            ExtFields = System.Text.Json.JsonSerializer.Serialize(values)
        };
    }

    private static string ReadOrCreate(string key, Func<string> create)
    {
        string? value = AppConfig.GetValue<string>(null, key);
        if (!string.IsNullOrWhiteSpace(value))
            return value;
        value = create();
        AppConfig.SetValue(value, key);
        return value;
    }

    private static string GenerateDeviceId()
    {
        string machineId = File.Exists("/etc/machine-id") ? File.ReadAllText("/etc/machine-id").Trim() : string.Empty;
        if (string.IsNullOrWhiteSpace(machineId))
            machineId = Environment.MachineName;
        return Convert.ToHexString(SHA1.HashData(Encoding.UTF8.GetBytes(machineId))).ToLowerInvariant();
    }

    private static string ReadOsPrettyName()
    {
        try
        {
            foreach (string line in File.ReadLines("/etc/os-release"))
                if (line.StartsWith("PRETTY_NAME=", StringComparison.Ordinal))
                    return line[12..].Trim('"', '\'');
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        return $"Linux {Environment.OSVersion.Version}";
    }

    private static string ReadProductName()
    {
        foreach (string path in new[] { "/sys/class/dmi/id/product_name", "/sys/class/dmi/id/board_name" })
        {
            try
            {
                string value = File.ReadAllText(path).Trim();
                if (!string.IsNullOrWhiteSpace(value)) return value;
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
        return "unknown";
    }

    private static string ReadCpuName()
    {
        try
        {
            foreach (string line in File.ReadLines("/proc/cpuinfo"))
            {
                if (line.StartsWith("model name", StringComparison.OrdinalIgnoreCase) || line.StartsWith("Hardware", StringComparison.OrdinalIgnoreCase))
                    return line[(line.IndexOf(':') + 1)..].Trim();
            }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        return "unknown";
    }

    private static string ReadGpuName()
    {
        try
        {
            string[] devices = Directory.GetDirectories("/sys/class/drm", "card*", SearchOption.TopDirectoryOnly);
            foreach (string device in devices)
            {
                string vendorPath = Path.Combine(device, "device", "vendor");
                string name = File.Exists(vendorPath) ? File.ReadAllText(vendorPath).Trim() : string.Empty;
                if (!string.IsNullOrWhiteSpace(name)) return name;
            }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        return "unknown";
    }

    private static string ReadMemoryMiB(bool available)
    {
        try
        {
            foreach (string line in File.ReadLines("/proc/meminfo"))
            {
                string key = available ? "MemAvailable:" : "MemTotal:";
                if (line.StartsWith(key, StringComparison.Ordinal))
                    return (long.Parse(line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)[1], CultureInfo.InvariantCulture) / 1024).ToString(CultureInfo.InvariantCulture);
            }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        catch (FormatException) { }
        return "unknown";
    }

    private static string ReadRootStorageMiB(bool available)
    {
        try
        {
            var drive = new DriveInfo(Path.GetPathRoot(AppContext.BaseDirectory)!);
            return ((available ? drive.AvailableFreeSpace : drive.TotalSize) / (1024 * 1024)).ToString(CultureInfo.InvariantCulture);
        }
        catch (IOException) { return "unknown"; }
        catch (UnauthorizedAccessException) { return "unknown"; }
    }

    private static string ReadMacAddress()
    {
        foreach (NetworkInterface network in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (network.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel) continue;
            byte[] address = network.GetPhysicalAddress().GetAddressBytes();
            if (address.Length == 6) return Convert.ToHexString(address);
        }
        return "FFFFFFFFFFFF";
    }
}
