using Starward.Core.HoYoPlay;
using System.Diagnostics;
using System.Text.RegularExpressions;

namespace Starward.Helpers;

/// <summary>Reads display adapters and their bound driver versions from Linux sysfs.</summary>
public static class GPUInfoHelper
{
    private static readonly Regex CardDirectory = new("^card[0-9]+$", RegexOptions.CultureInvariant);

    public static List<GPUInfo> GetGPUInfos()
    {
        List<GPUInfo> infos = [];
        const string drmPath = "/sys/class/drm";
        if (!Directory.Exists(drmPath)) return infos;

        foreach (string cardPath in Directory.EnumerateDirectories(drmPath))
        {
            string card = Path.GetFileName(cardPath);
            if (!CardDirectory.IsMatch(card)) continue;
            string devicePath = Path.Combine(cardPath, "device");
            try
            {
                string vendor = ReadTrimmed(Path.Combine(devicePath, "vendor"));
                string device = ReadTrimmed(Path.Combine(devicePath, "device"));
                string driver = new DirectoryInfo(Path.Combine(devicePath, "driver")).LinkTarget is string link
                    ? Path.GetFileName(link)
                    : string.Empty;
                if (vendor.Length == 0 && device.Length == 0) continue;

                string versionPath = Path.Combine("/sys/module", driver, "version");
                string version = driver.Length == 0 ? string.Empty : ReadTrimmed(versionPath);
                infos.Add(new GPUInfo
                {
                    Name = $"{vendor} {device} ({card})".Trim(),
                    DriverVersion = version.Length > 0 ? version : driver,
                });
            }
            catch (IOException ex)
            {
                Debug.WriteLine($"Unable to read Linux GPU details for {card}: {ex.Message}");
            }
            catch (UnauthorizedAccessException ex)
            {
                Debug.WriteLine($"Unable to read Linux GPU details for {card}: {ex.Message}");
            }
        }
        return infos;
    }

    private static string ReadTrimmed(string path)
    {
        return File.Exists(path) ? File.ReadAllText(path).Trim() : string.Empty;
    }
}
