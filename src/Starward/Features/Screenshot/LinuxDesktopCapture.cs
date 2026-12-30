using System.Diagnostics;

namespace Starward.Features.Screenshot;

internal static class LinuxDesktopCapture
{
    public static Task CaptureToPngAsync(string outputPath, CancellationToken cancellationToken = default)
    {
        return CaptureToPngAsync(
            outputPath,
            Environment.GetEnvironmentVariable("WAYLAND_DISPLAY"),
            Environment.GetEnvironmentVariable("DISPLAY"),
            cancellationToken);
    }


    internal static Task CaptureToPngAsync(
        string outputPath,
        string? waylandDisplay,
        string? xDisplay,
        CancellationToken cancellationToken = default)
    {
        string? executable = null;
        string[] arguments = [];

        if (!string.IsNullOrWhiteSpace(waylandDisplay))
        {
            executable = FindExecutable("grim");
            if (executable is not null)
            {
                arguments = ["-"];
            }
        }

        if (executable is null && !string.IsNullOrWhiteSpace(xDisplay))
        {
            executable = FindExecutable("import");
            if (executable is not null)
            {
                arguments = ["-window", "root", "png:-"];
            }
        }

        if (executable is null)
        {
            throw new InvalidOperationException("No supported Linux screenshot command is available. Install grim for Wayland or ImageMagick import for X11.");
        }

        return CaptureToPngAsync(executable, arguments, outputPath, cancellationToken);
    }


    internal static async Task CaptureToPngAsync(
        string executable,
        IReadOnlyList<string> arguments,
        string outputPath,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(executable);
        ArgumentException.ThrowIfNullOrWhiteSpace(outputPath);
        string fullOutputPath = Path.GetFullPath(outputPath);
        string outputDirectory = Path.GetDirectoryName(fullOutputPath)!;
        Directory.CreateDirectory(outputDirectory);
        string temporaryPath = Path.Combine(outputDirectory, $".{Path.GetFileName(fullOutputPath)}.{Guid.NewGuid():N}.tmp");

        try
        {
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
                throw new InvalidOperationException($"Could not start screenshot command: {executable}");
            }

            Task<string> errorTask = process.StandardError.ReadToEndAsync(cancellationToken);
            try
            {
                await using (FileStream output = new(temporaryPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    await process.StandardOutput.BaseStream.CopyToAsync(output, cancellationToken);
                    await output.FlushAsync(cancellationToken);
                }
                await process.WaitForExitAsync(cancellationToken);
            }
            catch (OperationCanceledException)
            {
                if (!process.HasExited)
                {
                    process.Kill(entireProcessTree: true);
                }
                await process.WaitForExitAsync();
                throw;
            }

            string error = await errorTask;
            if (process.ExitCode != 0)
            {
                throw new InvalidOperationException($"Screenshot command failed with exit code {process.ExitCode}: {error.Trim()}");
            }
            if (!File.Exists(temporaryPath) || new FileInfo(temporaryPath).Length == 0)
            {
                throw new InvalidDataException("Screenshot command returned no image data.");
            }

            File.Move(temporaryPath, fullOutputPath, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporaryPath))
            {
                File.Delete(temporaryPath);
            }
        }
    }


    public static async Task CopyFileToClipboardAsync(string filePath, CancellationToken cancellationToken = default)
    {
        string fullPath = Path.GetFullPath(filePath);
        string extension = Path.GetExtension(fullPath).ToLowerInvariant();
        string mimeType = extension switch
        {
            ".png" => "image/png",
            ".avif" => "image/avif",
            ".jxl" => "image/jxl",
            _ => throw new NotSupportedException($"Unsupported clipboard image type: {extension}"),
        };

        string? waylandDisplay = Environment.GetEnvironmentVariable("WAYLAND_DISPLAY");
        string? xDisplay = Environment.GetEnvironmentVariable("DISPLAY");
        string? executable = null;
        bool useStandardInput = false;
        string[] arguments = [];
        if (!string.IsNullOrWhiteSpace(waylandDisplay))
        {
            executable = FindExecutable("wl-copy");
            if (executable is not null)
            {
                arguments = ["--type", mimeType];
                useStandardInput = true;
            }
        }
        if (executable is null && !string.IsNullOrWhiteSpace(xDisplay))
        {
            executable = FindExecutable("xclip");
            if (executable is not null)
            {
                arguments = ["-selection", "clipboard", "-t", mimeType, "-i", fullPath];
            }
        }
        if (executable is null)
        {
            throw new InvalidOperationException("No clipboard command is available. Install wl-clipboard for Wayland or xclip for X11.");
        }

        using Process process = new()
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = executable,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardError = useStandardInput,
                RedirectStandardInput = useStandardInput,
            },
        };
        foreach (string argument in arguments)
        {
            process.StartInfo.ArgumentList.Add(argument);
        }
        if (!process.Start())
        {
            throw new InvalidOperationException($"Could not start clipboard command: {executable}");
        }

        if (useStandardInput)
        {
            Task<string> errorTask = process.StandardError.ReadToEndAsync(cancellationToken);
            await using FileStream input = File.OpenRead(fullPath);
            await input.CopyToAsync(process.StandardInput.BaseStream, cancellationToken);
            process.StandardInput.Close();
            await process.WaitForExitAsync(cancellationToken);
            string error = await errorTask;
            if (process.ExitCode != 0)
            {
                throw new InvalidOperationException($"Clipboard command failed with exit code {process.ExitCode}: {error.Trim()}");
            }
            return;
        }

        try
        {
            await process.WaitForExitAsync(cancellationToken).WaitAsync(TimeSpan.FromSeconds(1), cancellationToken);
        }
        catch (TimeoutException)
        {
            return;
        }
        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException($"Clipboard command failed with exit code {process.ExitCode}.");
        }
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
}
