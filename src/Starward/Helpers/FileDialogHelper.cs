using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Windows.Storage.Pickers;

namespace Starward.Helpers;

internal static class FileDialogHelper
{
    public static async Task<string?> PickSingleFileAsync(XamlRoot xamlRoot, params (string Name, string Extension)[] fileTypeFilter)
    {
        string? nativeResult = await TryRunNativePickerAsync(LinuxFileDialogMode.OpenFile, null, fileTypeFilter);
        if (nativeResult is not null)
        {
            return nativeResult;
        }
        if (ShouldUseNativePicker())
        {
            return null;
        }

        var picker = new FileOpenPicker { SuggestedStartLocation = PickerLocationId.ComputerFolder };
        AddExtensions(picker.FileTypeFilter, fileTypeFilter);
        var file = await picker.PickSingleFileAsync();
        return file?.Path;
    }

    public static async Task<List<string>> PickMultipleFilesAsync(XamlRoot xamlRoot, params (string Name, string Extension)[] fileTypeFilter)
    {
        string? nativeResult = await TryRunNativePickerAsync(LinuxFileDialogMode.OpenFiles, null, fileTypeFilter);
        if (nativeResult is not null)
        {
            return nativeResult.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
        }
        if (ShouldUseNativePicker())
        {
            return [];
        }

        var picker = new FileOpenPicker { SuggestedStartLocation = PickerLocationId.ComputerFolder };
        AddExtensions(picker.FileTypeFilter, fileTypeFilter);
        var files = await picker.PickMultipleFilesAsync();
        return files.Select(file => file.Path).ToList();
    }

    public static async Task<string?> OpenSaveFileDialogAsync(XamlRoot xamlRoot, string? fileName = null, params (string Name, string Extension)[] fileTypeFilter)
    {
        string? nativeResult = await TryRunNativePickerAsync(LinuxFileDialogMode.SaveFile, fileName, fileTypeFilter);
        if (nativeResult is not null)
        {
            return nativeResult;
        }
        if (ShouldUseNativePicker())
        {
            return null;
        }

        var picker = new FileSavePicker { SuggestedStartLocation = PickerLocationId.ComputerFolder };
        if (!string.IsNullOrWhiteSpace(fileName)) picker.SuggestedFileName = fileName;
        foreach ((string name, string extension) in fileTypeFilter)
        {
            picker.FileTypeChoices.Add(name, new List<string> { extension });
        }
        if (picker.FileTypeChoices.Count == 0) picker.FileTypeChoices.Add("File", new List<string> { ".*" });
        var file = await picker.PickSaveFileAsync();
        return file?.Path;
    }

    public static async Task<string?> PickFolderAsync(XamlRoot xamlRoot)
    {
        string? nativeResult = await TryRunNativePickerAsync(LinuxFileDialogMode.Folder, null, []);
        if (nativeResult is not null)
        {
            return nativeResult;
        }
        if (ShouldUseNativePicker())
        {
            return null;
        }

        var picker = new FolderPicker { SuggestedStartLocation = PickerLocationId.ComputerFolder };
        picker.FileTypeFilter.Add("*");
        var folder = await picker.PickSingleFolderAsync();
        return folder?.Path;
    }

    public static async Task OpenPathAsync(string path, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        if (!File.Exists(path) && !Directory.Exists(path))
            throw new FileNotFoundException("The requested file or directory does not exist.", path);

        var startInfo = new ProcessStartInfo("xdg-open") { UseShellExecute = false };
        startInfo.ArgumentList.Add(path);
        using Process process = Process.Start(startInfo)
            ?? throw new InvalidOperationException("Could not start xdg-open.");
        await process.WaitForExitAsync(cancellationToken);
        if (process.ExitCode != 0)
            throw new InvalidOperationException($"xdg-open exited with code {process.ExitCode}.");
    }

    private static async Task<string?> TryRunNativePickerAsync(
        LinuxFileDialogMode mode,
        string? suggestedPath,
        (string Name, string Extension)[] fileTypeFilter)
    {
        if (!ShouldUseNativePicker())
        {
            return null;
        }

        string? executable = FindExecutable("kdialog");
        string[] arguments;
        if (executable is not null)
        {
            arguments = LinuxFileDialogCommand.BuildKDialogArguments(mode, suggestedPath, fileTypeFilter);
        }
        else
        {
            executable = FindExecutable("zenity");
            if (executable is null)
            {
                return null;
            }
            arguments = LinuxFileDialogCommand.BuildZenityArguments(mode, suggestedPath, fileTypeFilter);
        }

        using Process process = new()
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = executable,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            },
        };
        foreach (string argument in arguments)
        {
            process.StartInfo.ArgumentList.Add(argument);
        }

        if (!process.Start())
        {
            throw new InvalidOperationException($"Could not start Linux file picker: {executable}");
        }
        Task<string> outputTask = process.StandardOutput.ReadToEndAsync();
        Task<string> errorTask = process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();
        string output = await outputTask;
        string error = await errorTask;
        return LinuxFileDialogCommand.ParseResult(process.ExitCode, output, error);
    }

    private static bool ShouldUseNativePicker()
    {
        return !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("DISPLAY"))
            && string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("WAYLAND_DISPLAY"));
    }

    private static string? FindExecutable(string name)
    {
        string? path = Environment.GetEnvironmentVariable("PATH");
        if (string.IsNullOrWhiteSpace(path))
        {
            return null;
        }
        foreach (string directory in path.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            string candidate = Path.Combine(directory, name);
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }
        return null;
    }

    private static void AddExtensions(IList<string> target, IEnumerable<(string Name, string Extension)> fileTypeFilter)
    {
        foreach (var (_, extension) in fileTypeFilter)
        {
            target.Add(extension);
        }
        if (target.Count == 0) target.Add("*");
    }
}
