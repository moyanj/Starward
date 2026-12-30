using Uno.UI.Hosting;

namespace UnoProbe;

internal static class Program
{
    [STAThread]
    public static void Main()
    {
        var host = UnoPlatformHostBuilder.Create()
            .App(() => new App())
            .UseX11()
            .Build();
        host.Run();
    }
}
