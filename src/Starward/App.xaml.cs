using Dapper;
using Microsoft.Data.Sqlite;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Starward.Features.Database;
using Starward.Features.UrlProtocol;
using Starward.GameInstall;
using System.Diagnostics;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Starward;

/// <summary>Linux application entry built in the renamed upstream Starward project.</summary>
public sealed partial class App : Application
{
    public static new App Current => (App)Application.Current;

    private Window? _window;
    private SingleInstanceHost? _instance;
    private AppConfig.XdgDataRoot? _paths;

    public App() => InitializeComponent();

    protected override async void OnLaunched(LaunchActivatedEventArgs args)
    {
        try
        {
            string[] commandLine = Environment.GetCommandLineArgs().Skip(1).ToArray();
            _paths = AppConfig.ResolveDataRoot(ReadDataDirectory(commandLine));

            DispatcherQueue uiDispatcher = DispatcherQueue.GetForCurrentThread()
                ?? throw new InvalidOperationException("Uno UI DispatcherQueue is unavailable during application startup.");
            InstanceStartResult instance = await SingleInstanceHost.StartAsync(
                _paths,
                commandLine,
                async (request, cancellationToken) =>
                {
                    var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                    if (!uiDispatcher.TryEnqueue(async () =>
                    {
                        try
                        {
                            await HandleActivationArgumentsAsync(request.Arguments);
                            Features.ViewHost.MainWindow.Current?.Show();
                            completion.TrySetResult();
                        }
                        catch (Exception ex)
                        {
                            completion.TrySetException(ex);
                        }
                    }))
                    {
                        throw new InvalidOperationException("无法切换到 UI 线程。");
                    }
                    await completion.Task.WaitAsync(cancellationToken);
                });
            if (instance.Kind == InstanceStartKind.Forwarded)
            {
                Console.WriteLine("Forwarded to existing Starward.Linux instance");
                Exit();
                return;
            }
            _instance = instance.Host;
            AppConfig.InitializeLinux(_paths);
            AppConfig.UserDataFolder = _paths.Root;
            DatabaseService.SetDatabase(_paths.Root);
            GameFileDatabase.SetDatabase(_paths.Root);
            AppConfig.InitializeLinuxServices();

            int databaseVersion;
            int gameFileVersion;
            using (SqliteConnection con = DatabaseService.CreateConnection())
            using (SqliteConnection gameFileCon = GameFileDatabase.CreateConnection())
            {
                databaseVersion = con.ExecuteScalar<int>("PRAGMA user_version;");
                gameFileVersion = gameFileCon.ExecuteScalar<int>("PRAGMA user_version;");
            }

            _window = new Features.ViewHost.MainWindow();
            _window.Closed += async (_, _) => await ShutdownAsync();
            await HandleActivationArgumentsAsync(commandLine);
            // Emit readiness only after the real MainWindow/MainView has been
            // constructed and activation arguments have been processed. This
            // keeps smoke tests from mistaking database initialization for a
            // usable production window.
            Console.WriteLine($"Starward.Linux ready: {_paths.Root}; database schema v{databaseVersion}; game file schema v{gameFileVersion}");
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Starward.Linux startup failed: {ex}");
            ShowStartupError(ex.Message);
        }
    }

    private static async Task HandleActivationArgumentsAsync(IEnumerable<string> arguments)
    {
        foreach (string argument in arguments)
        {
            if (Uri.TryCreate(argument, UriKind.Absolute, out Uri? uri)
                && (uri.Scheme.Equals("starward", StringComparison.OrdinalIgnoreCase)
                    || uri.Scheme.Equals("starward-hyp-login", StringComparison.OrdinalIgnoreCase)))
            {
                await UrlProtocolService.HandleUrlProtocolAsync(argument);
            }
        }
    }

    private static string? ReadDataDirectory(IEnumerable<string> arguments)
    {
        string[] values = arguments.ToArray();
        int index = Array.IndexOf(values, "--data-dir");
        return index >= 0 && index + 1 < values.Length ? values[index + 1] : null;
    }

    private void ShowStartupError(string message)
    {
        _window = new Window { Title = "Starward · 启动错误", Content = new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(24) } };
        _window.Activate();
    }

    private async Task ShutdownAsync()
    {
        SingleInstanceHost? instance = _instance;
        _instance = null;
        if (instance is not null) await instance.DisposeAsync();
    }

    /// <summary>Releases the current instance lock before starting a replacement process.</summary>
    public async Task RestartAsync(bool useDefaultDataRoot = false)
    {
        SingleInstanceHost? instance = _instance;
        _instance = null;
        if (instance is not null) await instance.DisposeAsync();

        var startInfo = new ProcessStartInfo(AppConfig.StarwardExecutePath)
        {
            UseShellExecute = false,
        };
        if (!useDefaultDataRoot && _paths is not null)
        {
            startInfo.ArgumentList.Add("--data-dir");
            startInfo.ArgumentList.Add(_paths.Root);
        }

        try
        {
            Process.Start(startInfo)?.Dispose();
            Exit();
        }
        catch
        {
            if (_paths is not null)
            {
                InstanceStartResult restored = await SingleInstanceHost.StartAsync(
                    _paths,
                    [],
                    (_, _) => ValueTask.CompletedTask);
                _instance = restored.Host;
            }
            throw;
        }
    }
}

public sealed record ActivationRequest(IReadOnlyList<string> Arguments);

public enum InstanceStartKind
{
    Primary,
    Forwarded,
}

public enum ForwardFailureKind
{
    NoPrimaryInstance,
    IpcError,
}

public sealed class InstanceForwardException(ForwardFailureKind kind, string message, Exception? inner = null)
    : IOException(message, inner)
{
    public ForwardFailureKind Kind { get; } = kind;
}

public sealed class InstanceStartResult(InstanceStartKind kind, SingleInstanceHost? host)
{
    public InstanceStartKind Kind { get; } = kind;
    public SingleInstanceHost? Host { get; } = host;
}

public sealed class SingleInstanceHost : IDisposable, IAsyncDisposable
{
    private const int MaxMessageBytes = 64 * 1024;
    private readonly FileStream lockStream;
    private readonly Socket listener;
    private readonly string socketPath;
    private readonly Func<ActivationRequest, CancellationToken, ValueTask> onActivate;
    private readonly CancellationTokenSource shutdown = new();
    private readonly Task acceptTask;
    private int disposed;

    private SingleInstanceHost(FileStream lockStream, Socket listener, string socketPath,
        Func<ActivationRequest, CancellationToken, ValueTask> onActivate)
    {
        this.lockStream = lockStream;
        this.listener = listener;
        this.socketPath = socketPath;
        this.onActivate = onActivate;
        acceptTask = AcceptLoopAsync();
    }

    public static async ValueTask<InstanceStartResult> StartAsync(
        AppConfig.XdgDataRoot paths,
        string[] forwardedArguments,
        Func<ActivationRequest, CancellationToken, ValueTask> onActivate,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(paths);
        ArgumentNullException.ThrowIfNull(forwardedArguments);
        ArgumentNullException.ThrowIfNull(onActivate);
        string lockPath = Path.Combine(paths.Root, ".instance.lock");
        RejectLink(lockPath);
        FileStream? lockStream = null;
        try
        {
            lockStream = new FileStream(lockPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        }
        catch (IOException)
        {
            return new(InstanceStartKind.Forwarded, await ForwardAsync(paths.Root, forwardedArguments, cancellationToken).ConfigureAwait(false));
        }

        try
        {
            string socketPath = GetSocketPath(paths.Root);
            string socketDirectory = Path.GetDirectoryName(socketPath)!;
            Directory.CreateDirectory(socketDirectory);
            RejectLink(socketDirectory);
            File.SetUnixFileMode(socketDirectory, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            if (File.Exists(socketPath))
            {
                var stale = new FileInfo(socketPath);
                if ((stale.Attributes & System.IO.FileAttributes.ReparsePoint) != 0)
                    throw new IOException("The IPC socket path cannot be a symbolic link.");
                File.Delete(socketPath);
            }

            var listener = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
            try
            {
                listener.Bind(new UnixDomainSocketEndPoint(socketPath));
                File.SetUnixFileMode(socketPath, UnixFileMode.UserRead | UnixFileMode.UserWrite);
                listener.Listen(16);
                return new(InstanceStartKind.Primary, new SingleInstanceHost(lockStream, listener, socketPath, onActivate));
            }
            catch
            {
                listener.Dispose();
                throw;
            }
        }
        catch
        {
            await lockStream.DisposeAsync().ConfigureAwait(false);
            throw;
        }
    }

    private static async ValueTask<SingleInstanceHost?> ForwardAsync(string root, string[] arguments, CancellationToken cancellationToken)
    {
        string path = GetSocketPath(root);
        var client = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
        try
        {
            await client.ConnectAsync(new UnixDomainSocketEndPoint(path), cancellationToken).ConfigureAwait(false);
            byte[] payload = JsonSerializer.SerializeToUtf8Bytes(arguments);
            if (payload.Length > MaxMessageBytes)
                throw new InstanceForwardException(ForwardFailureKind.IpcError, "Activation arguments exceed the IPC message limit.");
            await using var stream = new NetworkStream(client, ownsSocket: true);
            await stream.WriteAsync(BitConverter.GetBytes(payload.Length), cancellationToken).ConfigureAwait(false);
            await stream.WriteAsync(payload, cancellationToken).ConfigureAwait(false);
            byte[] response = new byte[1];
            int read = await stream.ReadAsync(response, cancellationToken).ConfigureAwait(false);
            if (read != 1 || response[0] != 1)
                throw new InstanceForwardException(ForwardFailureKind.IpcError, "The primary instance did not acknowledge activation.");
            return null;
        }
        catch (InstanceForwardException) { throw; }
        catch (SocketException ex) when (ex.SocketErrorCode is SocketError.ConnectionRefused or SocketError.AddressNotAvailable or SocketError.HostNotFound)
        {
            throw new InstanceForwardException(ForwardFailureKind.NoPrimaryInstance, "No primary instance is listening for activation.", ex);
        }
        catch (Exception ex) when (ex is SocketException or IOException)
        {
            throw new InstanceForwardException(ForwardFailureKind.IpcError, "Unable to forward activation to the primary instance.", ex);
        }
        finally
        {
            client.Dispose();
        }
    }

    private async Task AcceptLoopAsync()
    {
        while (!shutdown.IsCancellationRequested)
        {
            Socket connection;
            try { connection = await listener.AcceptAsync(shutdown.Token).ConfigureAwait(false); }
            catch (OperationCanceledException) when (shutdown.IsCancellationRequested) { break; }
            catch (ObjectDisposedException) when (shutdown.IsCancellationRequested) { break; }

            await using var stream = new NetworkStream(connection, ownsSocket: true);
            try
            {
                byte[] lengthBytes = new byte[sizeof(int)];
                await ReadExactlyAsync(stream, lengthBytes, shutdown.Token).ConfigureAwait(false);
                int length = BitConverter.ToInt32(lengthBytes);
                if (length < 2 || length > MaxMessageBytes) throw new InvalidDataException("Invalid activation message size.");
                byte[] payload = new byte[length];
                await ReadExactlyAsync(stream, payload, shutdown.Token).ConfigureAwait(false);
                string[]? arguments = JsonSerializer.Deserialize<string[]>(payload);
                if (arguments is null || arguments.Any(x => x is null)) throw new InvalidDataException("Invalid activation payload.");
                await onActivate(new ActivationRequest(arguments), shutdown.Token).ConfigureAwait(false);
                await stream.WriteAsync(new byte[] { 1 }, shutdown.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (shutdown.IsCancellationRequested) { break; }
            catch (Exception)
            {
                try { await stream.WriteAsync(new byte[] { 0 }, shutdown.Token).ConfigureAwait(false); } catch (IOException) { }
            }
        }
    }

    private static async Task ReadExactlyAsync(Stream stream, Memory<byte> destination, CancellationToken cancellationToken)
    {
        int offset = 0;
        while (offset < destination.Length)
        {
            int count = await stream.ReadAsync(destination[offset..], cancellationToken).ConfigureAwait(false);
            if (count == 0) throw new EndOfStreamException();
            offset += count;
        }
    }

    private static string GetSocketPath(string root)
    {
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(Path.GetFullPath(root)));
        string name = Convert.ToHexString(hash.AsSpan(0, 12)).ToLowerInvariant();
        string? runtimeRoot = Environment.GetEnvironmentVariable("XDG_RUNTIME_DIR");
        if (string.IsNullOrWhiteSpace(runtimeRoot)) runtimeRoot = Path.Combine(Path.GetTempPath(), $"starward-{geteuid()}");
        return Path.Combine(runtimeRoot, "starward-ipc", name + ".sock");
    }

    private static void RejectLink(string path)
    {
        FileSystemInfo info = Directory.Exists(path) ? new DirectoryInfo(path) : new FileInfo(path);
        if (info.Exists && (info.Attributes & System.IO.FileAttributes.ReparsePoint) != 0)
            throw new IOException("The single-instance path cannot be a symbolic link.");
    }

    [System.Runtime.InteropServices.DllImport("libc", EntryPoint = "geteuid")]
    private static extern uint geteuid();

    public void Dispose() => DisposeAsync().AsTask().GetAwaiter().GetResult();

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref disposed, 1) != 0) return;
        shutdown.Cancel();
        listener.Dispose();
        try { await acceptTask.ConfigureAwait(false); } catch (OperationCanceledException) { }
        try { File.Delete(socketPath); } catch (FileNotFoundException) { }
        await lockStream.DisposeAsync().ConfigureAwait(false);
        shutdown.Dispose();
    }
}
