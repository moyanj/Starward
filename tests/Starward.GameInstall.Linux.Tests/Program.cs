using System.Security.Cryptography;
using System.Reflection;
using Dapper;
using Microsoft.Data.Sqlite;
using Starward.Core;
using Starward.Core.HoYoPlay;
using Starward.GameInstall;
using Starward.GameInstall.HotUpdate;
using Starward.GameInstall.Service;

if (!OperatingSystem.IsLinux()) throw new PlatformNotSupportedException("These tests exercise Linux hard links and statx.");
string root = Path.Combine(Path.GetTempPath(), $"starward-gameinstall-linux-{Guid.NewGuid():N}");
Directory.CreateDirectory(root);
try
{
    GameFileDatabase.SetDatabase(root);
    string source = Path.Combine(root, "source.bin");
    string destination = Path.Combine(root, "install", "target.bin");
    byte[] content = Enumerable.Range(0, 4096).Select(i => (byte)(i % 251)).ToArray();
    await File.WriteAllBytesAsync(source, content);
    string md5 = Convert.ToHexStringLower(MD5.HashData(content));
    using (SqliteConnection connection = GameFileDatabase.CreateConnection())
    {
        connection.Execute("INSERT INTO GameFile(Path, GameId, Size, MD5, LastWriteTime) VALUES(@source, 'fixture', @size, @md5, @time);",
            new { source, size = content.Length, md5, time = File.GetLastWriteTimeUtc(source).ToFileTimeUtc() });
    }

    bool linked = await HardLinkService.TryHardLinkAsync(new GameId("fixture", "hk4e_global"), destination, content.Length, md5);
    Assert(linked, "same-volume Linux hard link is created from verified GameFile index");
    Assert(File.Exists(destination), "target file exists");
    Assert((await File.ReadAllBytesAsync(destination)).SequenceEqual(content), "target content is unchanged");
    bool indexed = false;
    for (int attempt = 0; attempt < 200 && !indexed; attempt++)
    {
        using SqliteConnection connection = GameFileDatabase.CreateConnection();
        indexed = connection.ExecuteScalar<long>("SELECT count(*) FROM GameFile WHERE Path = @destination;", new { destination }) == 1;
        if (!indexed) await Task.Delay(10);
    }
    Assert(indexed, "hard-linked destination is added to the GameFile index");

    string absent = Path.Combine(root, "install", "absent.bin");
    bool absentLinked = await HardLinkService.TryHardLinkAsync(new GameId("fixture", "hk4e_global"), absent, content.Length, "0");
    Assert(!absentLinked && !File.Exists(absent), "missing matching index entry does not create target");

    string cutsceneRoot = Path.Combine(root, "cutscene-install");
    string validCutscenePath = "GenshinImpact_Data/StreamingAssets/VideoAssets/StandaloneWindows64/scene.usm";
    Assert(CutscenePathHelper.TryResolve(cutsceneRoot, validCutscenePath, out string normalizedCutscenePath, out string resolvedCutscenePath),
        "valid relative cutscene path resolves under the install root");
    Assert(normalizedCutscenePath == validCutscenePath && resolvedCutscenePath.StartsWith(Path.GetFullPath(cutsceneRoot) + Path.DirectorySeparatorChar, StringComparison.Ordinal),
        "resolved cutscene path remains inside the install root");
    Assert(CutscenePathHelper.TryResolve(cutsceneRoot, validCutscenePath.Replace('/', '\\'), out string normalizedWindowsPath, out _)
        && normalizedWindowsPath == validCutscenePath, "Windows manifest separators normalize on Linux");
    Assert(!CutscenePathHelper.TryResolve(cutsceneRoot, "GenshinImpact_Data/StreamingAssets/VideoAssets/StandaloneWindows64/../../../../outside.bin", out _, out _),
        "cutscene traversal path is rejected");
    Assert(!CutscenePathHelper.TryResolve(cutsceneRoot, Path.Combine(cutsceneRoot, validCutscenePath), out _, out _),
        "absolute cutscene path is rejected");
    Directory.CreateDirectory(cutsceneRoot);
    string outsideCutsceneRoot = Path.Combine(root, "outside-cutscene");
    Directory.CreateDirectory(outsideCutsceneRoot);
    Directory.CreateSymbolicLink(Path.Combine(cutsceneRoot, "GenshinImpact_Data"), outsideCutsceneRoot);
    Assert(!CutscenePathHelper.TryResolve(cutsceneRoot, validCutscenePath, out _, out _),
        "cutscene paths through an install-root symlink cannot escape to external files");

    string linkedInstallRoot = Path.Combine(root, "linked-cutscene-install");
    Directory.CreateDirectory(linkedInstallRoot);
    string linkedTarget = Path.Combine(linkedInstallRoot, "real", "GenshinImpact_Data");
    Directory.CreateDirectory(Path.Combine(linkedTarget, "StreamingAssets", "VideoAssets", "StandaloneWindows64"));
    Directory.CreateSymbolicLink(Path.Combine(linkedInstallRoot, "GenshinImpact_Data"), linkedTarget);
    Assert(CutscenePathHelper.TryResolve(linkedInstallRoot, validCutscenePath, out _, out _),
        "cutscene paths through an install-root symlink to an in-root target remain valid");

    string deepLinkedInstallRoot = Path.Combine(root, "deep-linked-cutscene-install");
    string deepOutsideRoot = Path.Combine(root, "deep-outside-cutscene");
    Directory.CreateDirectory(Path.Combine(deepLinkedInstallRoot, "GenshinImpact_Data", "StreamingAssets", "VideoAssets"));
    Directory.CreateDirectory(deepOutsideRoot);
    Directory.CreateSymbolicLink(
        Path.Combine(deepLinkedInstallRoot, "GenshinImpact_Data", "StreamingAssets", "VideoAssets", "StandaloneWindows64"),
        deepOutsideRoot);
    Assert(!CutscenePathHelper.TryResolve(deepLinkedInstallRoot, validCutscenePath, out _, out _),
        "deep cutscene symlinks cannot escape the install root");

    string installPath = Path.Combine(root, "genshin-install");
    string persistentPath = Path.Combine(installPath, "GenshinImpact_Data", "Persistent");
    Directory.CreateDirectory(persistentPath);
    await File.WriteAllTextAsync(Path.Combine(persistentPath, "ChannelName"), "OSRELWin");
    await File.WriteAllTextAsync(Path.Combine(persistentPath, "ScriptVersion"), "fixture-version");
    MethodInfo checkVersion = typeof(GenshinHotUpdateService).GetMethod(
        "CheckChannelNameAndScriptVersionAsync",
        BindingFlags.NonPublic | BindingFlags.Static) ?? throw new Exception("FAIL: hot-update version check method was not found");
    Task<bool> versionCheck = (Task<bool>?)checkVersion.Invoke(null,
        [ServerRegion.HoYoverse, installPath, "fixture-version", CancellationToken.None])
        ?? throw new Exception("FAIL: hot-update version check returned no task");
    Assert(await versionCheck, "Linux hot-update version check reads Persistent files using native path separators");

    string streamAssetsPath = Path.Combine(installPath, "GenshinImpact_Data", "StreamingAssets");
    Directory.CreateDirectory(streamAssetsPath);
    byte[] streamingContent = "[]"u8.ToArray();
    await File.WriteAllBytesAsync(Path.Combine(streamAssetsPath, "res_versions_streaming"), streamingContent);
    string expectedHash = Convert.ToHexStringLower(MD5.HashData(streamingContent));
    await File.WriteAllTextAsync(Path.Combine(persistentPath, "base_res_version_hash"), expectedHash);
    MethodInfo checkBaseHash = typeof(GenshinHotUpdateService).GetMethod(
        "CheckBaseResVersionHashAsync",
        BindingFlags.NonPublic | BindingFlags.Static) ?? throw new Exception("FAIL: hot-update base hash check method was not found");
    Task<bool> baseHashCheck = (Task<bool>?)checkBaseHash.Invoke(null,
        [ServerRegion.HoYoverse, installPath, CancellationToken.None])
        ?? throw new Exception("FAIL: hot-update base hash check returned no task");
    Assert(await baseHashCheck, "Linux hot-update hash check reads Persistent and StreamingAssets using native path separators");

    Type downloadPrefType = typeof(GenshinHotUpdateService).Assembly.GetType("Starward.GameInstall.HotUpdate.DownloadPref")
        ?? throw new Exception("FAIL: DownloadPref type was not found");
    object downloadPref = Activator.CreateInstance(downloadPrefType, nonPublic: true)
        ?? throw new Exception("FAIL: DownloadPref could not be created");
    downloadPrefType.GetProperty("ScriptVersion")!.SetValue(downloadPref, "fixture-version");
    downloadPrefType.GetProperty("ResCategoryStatusDict")!.SetValue(downloadPref, new Dictionary<int, int>
    {
        [7] = 1,
        [1_000_007] = 1,
    });
    byte[] encodedPref = (byte[])downloadPrefType.GetMethod("Encode")!.Invoke(downloadPref, null)!;
    await File.WriteAllBytesAsync(Path.Combine(persistentPath, "DownloadPref"), encodedPref);
    await File.WriteAllTextAsync(Path.Combine(streamAssetsPath, "res_versions_streaming"), """
        {"remoteName":"asset.bundle","md5":"00000000000000000000000000000000","hash":"0","fileSize":0,"category":7,"localName":null,"isPatch":false}
        """);
    MethodInfo checkDownloadPref = typeof(GenshinHotUpdateService).GetMethod(
        "CheckDownloadPrefAsync",
        BindingFlags.NonPublic | BindingFlags.Static) ?? throw new Exception("FAIL: hot-update DownloadPref check method was not found");
    Task<bool> downloadPrefCheck = (Task<bool>?)checkDownloadPref.Invoke(null,
        [ServerRegion.HoYoverse, installPath, "fixture-version", CancellationToken.None])
        ?? throw new Exception("FAIL: hot-update DownloadPref check returned no task");
    Assert(await downloadPrefCheck, "Linux hot-update DownloadPref check reads Persistent and StreamingAssets using native path separators");
    Console.WriteLine("PASS: Linux GameFile schema, statx-backed identity refresh, hard-link install, no-match refusal, and Genshin hot-update path checks");
}
finally
{
    Directory.Delete(root, recursive: true);
}

static void Assert(bool condition, string message)
{
    if (!condition) throw new Exception($"FAIL: {message}");
}
