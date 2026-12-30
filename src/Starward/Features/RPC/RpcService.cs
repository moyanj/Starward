using Grpc.Core;
using Grpc.Net.Client;
using Starward.GameInstall;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Net.Http;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace Starward.Features.RPC;

/// <summary>Linux gRPC client using a per-user Unix-domain socket instead of a Windows named pipe.</summary>
internal static class RpcService
{
    public const string StartupMagic = "zb8L3ShgFjeyDxeA";

    public static string PipeName => SocketPath;

    public static string Authorization { get; } = RandomNumberGenerator.GetHexString(16);

    private static string RuntimeDirectory
    {
        get
        {
            string? xdg = Environment.GetEnvironmentVariable("XDG_RUNTIME_DIR");
            if (!string.IsNullOrWhiteSpace(xdg) && Directory.Exists(xdg))
            {
                return xdg;
            }

            string path = Path.Combine(Path.GetTempPath(), $"starward-{GetUserId()}");
            Directory.CreateDirectory(path);
            if (!OperatingSystem.IsWindows())
            {
                File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            }
            return path;
        }
    }

    private static string SocketPath => Path.Combine(RuntimeDirectory, $"starward-rpc-{GetUserId()}-{AppConfig.AppVersion}.sock");

    private static uint GetUserId() => OperatingSystem.IsLinux() ? getuid() : (uint)Environment.UserName.GetHashCode(StringComparison.Ordinal);

    public static bool CheckRpcServerRunning()
    {
        try
        {
            using Socket socket = new(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
            socket.Connect(new UnixDomainSocketEndPoint(SocketPath));
            return true;
        }
        catch (SocketException)
        {
            return false;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    public static async Task<bool> EnsureRpcServerRunningAsync()
    {
        if (CheckRpcServerRunning())
        {
            return true;
        }

        string executable = Environment.ProcessPath ?? throw new InvalidOperationException("Cannot resolve the Starward.Linux executable path.");
        _ = Process.Start(new ProcessStartInfo(executable)
        {
            UseShellExecute = false,
            ArgumentList = { "rpc", StartupMagic, Environment.ProcessId.ToString(), Authorization, SocketPath, AppConfig.UserDataFolder },
            CreateNoWindow = true,
        }) ?? throw new InvalidOperationException("Could not start the Linux game-install RPC process.");

        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        while (!timeout.IsCancellationRequested)
        {
            if (CheckRpcServerRunning()) return true;
            await Task.Delay(100, timeout.Token).ConfigureAwait(false);
        }

        throw new TimeoutException("The Linux game-install RPC server did not create its Unix socket within 10 seconds.");
    }

    private static GrpcChannel CreateChannel()
    {
        string socketPath = SocketPath;
        var handler = new SocketsHttpHandler
        {
            ConnectCallback = async (_, cancellationToken) =>
            {
                var socket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
                try
                {
                    await socket.ConnectAsync(new UnixDomainSocketEndPoint(socketPath), cancellationToken).ConfigureAwait(false);
                    return new NetworkStream(socket, ownsSocket: true);
                }
                catch
                {
                    socket.Dispose();
                    throw;
                }
            },
            UseProxy = false,
        };
        var httpClient = new HttpClient(handler, disposeHandler: true);
        httpClient.DefaultRequestHeaders.Add("Authorization", Authorization);
        return GrpcChannel.ForAddress("http://localhost", new GrpcChannelOptions { HttpClient = httpClient });
    }

    public static T CreateRpcClient<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] T>() where T : ClientBase<T>
        => (T)Activator.CreateInstance(typeof(T), CreateChannel())!;

    [DllImport("libc", EntryPoint = "getuid")]
    private static extern uint getuid();
}
