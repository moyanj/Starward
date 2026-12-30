using System.IO;

namespace Starward.Helpers;

/// <summary>Linux filesystem and block-device queries used by the upstream installer UI.</summary>
internal static class DriveHelper
{
    public static bool IsDeviceRemovableOrOnUSB(string path)
    {
        string? device = FindMountedDevice(path);
        if (device is null) return false;

        string sysfsDevice = Path.GetFullPath(Path.Combine("/sys/dev/block", device));
        string removable = Path.Combine(sysfsDevice, "removable");
        try
        {
            if (File.ReadAllText(removable).Trim() == "1") return true;
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }

        return sysfsDevice.Contains("/usb", StringComparison.OrdinalIgnoreCase);
    }

    public static bool? IsDeviceSeekPenalty(string path)
    {
        string? device = FindMountedDevice(path);
        if (device is null) return null;

        try
        {
            DirectoryInfo? directory = new(Path.GetFullPath(Path.Combine("/sys/dev/block", device)));
            while (directory is not null && directory.FullName != "/sys")
            {
                string rotational = Path.Combine(directory.FullName, "queue", "rotational");
                if (File.Exists(rotational)) return File.ReadAllText(rotational).Trim() == "1";
                directory = directory.Parent;
            }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        return null;
    }

    public static DriveType GetDriveType(string path) => new DriveInfo(path).DriveType;

    public static long GetDriveAvailableSpace(string path)
    {
        var drive = new DriveInfo(path);
        if (!drive.IsReady) throw new DriveNotFoundException($"The filesystem containing '{path}' is not ready.");
        return drive.AvailableFreeSpace;
    }

    public static string? GetDriveFormat(string path)
    {
        var drive = new DriveInfo(path);
        return drive.IsReady ? drive.DriveFormat : null;
    }

    private static string? FindMountedDevice(string path)
    {
        string fullPath = Path.GetFullPath(path);
        string? bestMount = null;
        string? bestDevice = null;

        foreach (string line in File.ReadLines("/proc/self/mountinfo"))
        {
            string[] sides = line.Split(" - ", 2, StringSplitOptions.None);
            if (sides.Length != 2) continue;
            string[] fields = sides[0].Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (fields.Length < 5) continue;
            string mountPoint = DecodeMountField(fields[4]);
            if (!IsPathWithinMount(fullPath, mountPoint) || (bestMount is not null && mountPoint.Length <= bestMount.Length)) continue;

            string deviceId = fields[2];
            string sysfsLink = Path.Combine("/sys/dev/block", deviceId);
            if (!Directory.Exists(sysfsLink)) continue;
            bestMount = mountPoint;
            bestDevice = deviceId;
        }

        return bestDevice;
    }

    private static bool IsPathWithinMount(string path, string mountPoint)
    {
        if (mountPoint == "/") return path.StartsWith("/", StringComparison.Ordinal);
        return path.Equals(mountPoint, StringComparison.Ordinal) || path.StartsWith(mountPoint + Path.DirectorySeparatorChar, StringComparison.Ordinal);
    }

    private static string DecodeMountField(string value) => value.Replace("\\040", " ", StringComparison.Ordinal)
        .Replace("\\011", "\t", StringComparison.Ordinal)
        .Replace("\\134", "\\", StringComparison.Ordinal);
}
