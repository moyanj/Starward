using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Grpc.AspNetCore.Server;
using Microsoft.Extensions.DependencyInjection;
using Starward.Features.GameInstall;
using Starward.GameInstall;
using System.Diagnostics;
using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;

namespace Starward.Features.RPC;

/// <summary>Starts the Linux game-install gRPC server on a private Unix-domain socket.</summary>
internal static class RpcRunner
{
    public static async Task RunAsync(string[] args)
    {
        if (args.Length < 6 || args[0] != "rpc" || args[1] != RpcService.StartupMagic ||
            !int.TryParse(args[2], out int parentPid) || string.IsNullOrWhiteSpace(args[3]) ||
            string.IsNullOrWhiteSpace(args[4]) || string.IsNullOrWhiteSpace(args[5]))
        {
            throw new ArgumentException("Invalid Linux RPC startup arguments.");
        }

        string socketPath = args[4];
        string dataRoot = args[5];
        string authorization = args[3];
        if (Path.GetFullPath(socketPath) != socketPath || socketPath.Length > 100)
        {
            throw new ArgumentException("Invalid or too-long Unix socket path.");
        }

        try
        {
            using Process parent = Process.GetProcessById(parentPid);
            if (parent.HasExited) return;
        }
        catch (ArgumentException)
        {
            return;
        }

        AppConfig.UserDataFolder = dataRoot;
        Features.Database.DatabaseService.SetDatabase(dataRoot);
        GameFileDatabase.SetDatabase(dataRoot);
        Directory.CreateDirectory(Path.GetDirectoryName(socketPath)!);

        if (File.Exists(socketPath))
        {
            using var probe = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
            try
            {
                await probe.ConnectAsync(new UnixDomainSocketEndPoint(socketPath));
                return;
            }
            catch (SocketException)
            {
                File.Delete(socketPath);
            }
        }

        var builder = WebApplication.CreateBuilder(args: []);
        builder.WebHost.ConfigureKestrel(options => options.ListenUnixSocket(socketPath, listen => listen.Protocols = HttpProtocols.Http2));
        builder.Services.AddGrpc(options =>
        {
            options.EnableDetailedErrors = true;
            options.ResponseCompressionLevel = CompressionLevel.NoCompression;
        });
        builder.Services.AddHttpClient();
        builder.Services.AddStarwardGameInstall();

        var app = builder.Build();
        app.Use(async (context, next) =>
        {
            if (!string.Equals(context.Request.Headers.Authorization.ToString(), authorization, StringComparison.Ordinal))
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return;
            }
            await next(context);
        });
        app.MapGrpcService<GameInstallController>();

        using Process owner = Process.GetProcessById(parentPid);
        owner.EnableRaisingEvents = true;
        owner.Exited += (_, _) => _ = app.StopAsync();
        try
        {
            await app.RunAsync();
        }
        finally
        {
            if (File.Exists(socketPath)) File.Delete(socketPath);
        }
    }
}
