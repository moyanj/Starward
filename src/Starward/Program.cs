global using Starward.Language;

using Uno.UI.Hosting;
using Starward.Features.RPC;

namespace Starward;

internal static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("WAYLAND_DISPLAY"))
            && !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("DISPLAY")))
        {
            Environment.SetEnvironmentVariable("GDK_BACKEND", "x11");
        }

        if (args.Length > 0 && args[0] == "rpc")
        {
            RpcRunner.RunAsync(args).GetAwaiter().GetResult();
            return;
        }

        var host = UnoPlatformHostBuilder.Create()
            .App(() => new App())
            .UseX11()
            .Build();
        host.Run();
    }
}
