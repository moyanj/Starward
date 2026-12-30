using System.Runtime.InteropServices;

namespace Starward.GameInstall;

/// <summary>跨平台的文件系统操作；Linux 文件标识由设备号与 inode 组成。</summary>
public static class FileSystemAdapter
{
    public readonly record struct FileIdentity(long Low, long High);

    public static bool SupportsHardLinks(string path)
    {
        return OperatingSystem.IsLinux();
    }

    public static bool CreateHardLink(string linkPath, string existingPath)
    {
        try
        {
            return OperatingSystem.IsLinux() && Link(existingPath, linkPath) == 0;
        }
        catch { return false; }
    }

    /// <summary>Gets a stable volume and 128-bit file identity without exposing platform-native handle types.</summary>
    public static bool TryGetFileIdentity(string path, out ulong volumeId, out long fileIdLow, out long fileIdHigh)
    {
        fileIdLow = 0;
        fileIdHigh = 0;
        if (!TryGetFileIdentity(path, out volumeId, out FileIdentity fileId))
        {
            return false;
        }

        fileIdLow = fileId.Low;
        fileIdHigh = fileId.High;
        return true;
    }

    public static bool TryGetFileIdentity(string path, out ulong volumeId, out FileIdentity fileId)
    {
        volumeId = 0;
        fileId = default;
        try
        {
            if (!OperatingSystem.IsLinux())
            {
                return false;
            }

            LinuxStatx stat = default;
            if (Statx(-100, Path.GetFullPath(path), 0, 0x000007FF, ref stat) != 0) return false;
            volumeId = ((ulong)stat.DeviceMajor << 32) | stat.DeviceMinor;
            fileId = new FileIdentity(unchecked((long)stat.Inode), unchecked((long)volumeId));
            return true;
        }
        catch { return false; }
    }

    // Linux statx's stable ABI offsets for ino and stx_dev_{major,minor}.
    [StructLayout(LayoutKind.Explicit, Size = 256)]
    private struct LinuxStatx
    {
        [FieldOffset(32)] public ulong Inode;
        [FieldOffset(136)] public uint DeviceMajor;
        [FieldOffset(140)] public uint DeviceMinor;
    }

    [DllImport("libc", EntryPoint = "link", SetLastError = true)]
    private static extern int Link(string existingPath, string linkPath);

    [DllImport("libc", EntryPoint = "statx", SetLastError = true)]
    private static extern int Statx(int directoryFd, string path, int flags, uint mask, ref LinuxStatx statx);
}
