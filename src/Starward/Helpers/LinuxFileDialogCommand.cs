using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Starward.Helpers;

internal enum LinuxFileDialogMode
{
    OpenFile,
    OpenFiles,
    SaveFile,
    Folder,
}

internal static class LinuxFileDialogCommand
{
    public static string? ParseResult(int exitCode, string output, string error)
    {
        if (exitCode is 1 or 2)
        {
            return null;
        }
        if (exitCode != 0)
        {
            throw new InvalidOperationException($"Linux file picker failed with exit code {exitCode}: {error.Trim()}");
        }

        string selectedPath = output.TrimEnd('\r', '\n');
        return string.IsNullOrWhiteSpace(selectedPath) ? null : selectedPath;
    }

    public static string[] BuildZenityArguments(
        LinuxFileDialogMode mode,
        string? suggestedPath,
        IEnumerable<(string Name, string Extension)> fileTypeFilter)
    {
        List<string> arguments = ["--file-selection"];
        string title = mode switch
        {
            LinuxFileDialogMode.OpenFiles => "Select Files",
            LinuxFileDialogMode.SaveFile => "Save File",
            LinuxFileDialogMode.Folder => "Select Folder",
            _ => "Select File",
        };
        arguments.Add($"--title={title}");

        if (mode == LinuxFileDialogMode.OpenFiles)
        {
            arguments.Add("--multiple");
            arguments.Add("--separator=\n");
        }
        else if (mode == LinuxFileDialogMode.Folder)
        {
            arguments.Add("--directory");
        }
        else if (mode == LinuxFileDialogMode.SaveFile)
        {
            arguments.Add("--save");
            arguments.Add("--confirm-overwrite");
        }

        string initialPath = GetInitialPath(suggestedPath, mode == LinuxFileDialogMode.SaveFile);
        arguments.Add($"--filename={initialPath}");
        foreach ((string name, string extension) in fileTypeFilter)
        {
            string[] patterns = GetPatterns(extension);
            if (patterns.Length > 0)
            {
                arguments.Add($"--file-filter={name} | {string.Join(' ', patterns)}");
            }
        }
        return arguments.ToArray();
    }

    public static string[] BuildKDialogArguments(
        LinuxFileDialogMode mode,
        string? suggestedPath,
        IEnumerable<(string Name, string Extension)> fileTypeFilter)
    {
        List<string> arguments = [];
        string initialPath = GetInitialPath(suggestedPath, mode == LinuxFileDialogMode.SaveFile);
        string filter = string.Join(' ', fileTypeFilter.SelectMany(item => GetPatterns(item.Extension)));
        if (string.IsNullOrWhiteSpace(filter))
        {
            filter = "*";
        }

        switch (mode)
        {
            case LinuxFileDialogMode.OpenFiles:
                arguments.AddRange(["--getopenfilename", initialPath, filter, "--multiple", "--separate-output"]);
                break;
            case LinuxFileDialogMode.SaveFile:
                arguments.AddRange(["--getsavefilename", initialPath, filter]);
                break;
            case LinuxFileDialogMode.Folder:
                arguments.AddRange(["--getexistingdirectory", GetInitialPath(null, false)]);
                break;
            default:
                arguments.AddRange(["--getopenfilename", initialPath, filter]);
                break;
        }
        return arguments.ToArray();
    }

    private static string GetInitialPath(string? suggestedPath, bool saveFile)
    {
        if (string.IsNullOrWhiteSpace(suggestedPath))
        {
            return Path.GetFullPath(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
        }
        if (Path.IsPathRooted(suggestedPath))
        {
            return suggestedPath;
        }

        string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        return saveFile ? Path.Combine(home, suggestedPath) : Path.GetFullPath(home);
    }

    private static string[] GetPatterns(string extension)
    {
        return extension.Split([';', '|', ' '], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(pattern => pattern.StartsWith('*') || pattern == "*"
                ? pattern
                : pattern.StartsWith('.') ? $"*{pattern}" : $"*.{pattern}")
            .ToArray();
    }
}
