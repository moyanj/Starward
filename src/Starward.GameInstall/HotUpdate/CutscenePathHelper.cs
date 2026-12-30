namespace Starward.GameInstall.HotUpdate;

public static class CutscenePathHelper
{
    private static readonly string[] AllowedPathPrefixes =
    [
        "GenshinImpact_Data/StreamingAssets/VideoAssets/StandaloneWindows64/",
        "YuanShen_Data/StreamingAssets/VideoAssets/StandaloneWindows64/",
    ];

    public static bool TryResolve(string installPath, string relativePath, out string normalizedRelativePath, out string fullPath)
    {
        normalizedRelativePath = string.Empty;
        fullPath = string.Empty;
        if (string.IsNullOrWhiteSpace(installPath) || string.IsNullOrWhiteSpace(relativePath))
        {
            return false;
        }

        string normalizedInput = relativePath.Replace('\\', '/');
        if (Path.IsPathRooted(normalizedInput)
            || normalizedInput.Split('/').Any(static segment => segment is "" or "." or "..")
            || !AllowedPathPrefixes.Any(prefix => normalizedInput.StartsWith(prefix, StringComparison.Ordinal)))
        {
            return false;
        }

        string root = Path.GetFullPath(installPath);
        string candidate = Path.GetFullPath(Path.Combine(root, normalizedInput.Replace('/', Path.DirectorySeparatorChar)));
        string rootWithSeparator = root.EndsWith(Path.DirectorySeparatorChar)
            ? root
            : root + Path.DirectorySeparatorChar;
        StringComparison pathComparison = StringComparison.Ordinal;
        if (!candidate.StartsWith(rootWithSeparator, pathComparison)
            || !ResolvesWithinInstallRoot(root, normalizedInput, pathComparison))
        {
            return false;
        }

        normalizedRelativePath = Path.GetRelativePath(root, candidate).Replace(Path.DirectorySeparatorChar, '/');
        fullPath = candidate;
        return true;
    }

    private static bool ResolvesWithinInstallRoot(string root, string relativePath, StringComparison pathComparison)
    {
        string resolvedRoot = ResolveExistingPathComponents(root);
        string currentPath = resolvedRoot;
        foreach (string segment in relativePath.Split('/'))
        {
            currentPath = Path.Combine(currentPath, segment);
            FileSystemInfo entry = Directory.Exists(currentPath)
                ? new DirectoryInfo(currentPath)
                : new FileInfo(currentPath);
            if (entry.LinkTarget is not null)
            {
                FileSystemInfo? target = entry.ResolveLinkTarget(true);
                if (target is null)
                {
                    return false;
                }
                currentPath = Path.GetFullPath(target.FullName);
            }

            string relativeTarget = Path.GetRelativePath(resolvedRoot, currentPath);
            if (Path.IsPathRooted(relativeTarget)
                || relativeTarget == ".."
                || relativeTarget.StartsWith($"..{Path.DirectorySeparatorChar}", pathComparison))
            {
                return false;
            }
        }
        return true;
    }

    private static string ResolveExistingPathComponents(string path)
    {
        string fullPath = Path.GetFullPath(path);
        string currentPath = Path.GetPathRoot(fullPath)!;
        foreach (string segment in fullPath[currentPath.Length..].Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries))
        {
            string candidate = Path.Combine(currentPath, segment);
            FileSystemInfo entry = Directory.Exists(candidate)
                ? new DirectoryInfo(candidate)
                : new FileInfo(candidate);
            if (entry.LinkTarget is not null)
            {
                FileSystemInfo? target = entry.ResolveLinkTarget(true);
                if (target is null)
                {
                    throw new IOException($"Could not resolve symbolic link: {candidate}");
                }
                currentPath = Path.GetFullPath(target.FullName);
            }
            else
            {
                currentPath = candidate;
            }
        }
        return currentPath;
    }
}
