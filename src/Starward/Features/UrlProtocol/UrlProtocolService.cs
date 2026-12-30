using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.Logging;
using Starward.Core;
using Starward.Core.HoYoPlay;
using Starward.Features.GameLauncher;
using Starward.Features.Passport;
using Starward.Features.PlayTime;
using System.Web;

namespace Starward.Features.UrlProtocol;

/// <summary>Dispatches desktop URI activations to the existing Starward workflows.</summary>
internal static class UrlProtocolService
{
    public static async Task<bool> HandleUrlProtocolAsync(string url)
    {
        ILogger logger = AppConfig.GetLogger<App>();
        try
        {
            if (!Uri.TryCreate(url, UriKind.Absolute, out Uri? uri))
            {
                return false;
            }

            if (uri.Scheme.Equals("starward-hyp-login", StringComparison.OrdinalIgnoreCase))
            {
                if (uri.Host.Equals("thirdLogin", StringComparison.OrdinalIgnoreCase))
                {
                    WeakReferenceMessenger.Default.Send(new HypThirdPartyLoginMessage(url));
                    return true;
                }
                return false;
            }

            if (!uri.Scheme.Equals("starward", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            var query = HttpUtility.ParseQueryString(uri.Query);
            if (uri.Host.Equals("startgame", StringComparison.OrdinalIgnoreCase))
            {
                if (!GameBiz.TryParse(uri.AbsolutePath.Trim('/'), out GameBiz biz)
                    || GameId.FromGameBiz(biz) is not GameId gameId)
                {
                    throw new ArgumentException($"Cannot parse the game_biz \"{uri.AbsolutePath.Trim('/')}\".");
                }
                await AppConfig.GetService<GameLauncherService>().StartGameAsync(gameId, query["install_path"]);
                return true;
            }

            if (uri.Host.Equals("playtime", StringComparison.OrdinalIgnoreCase))
            {
                if (!GameBiz.TryParse(uri.AbsolutePath.Trim('/'), out GameBiz biz)
                    || GameId.FromGameBiz(biz) is not GameId gameId)
                {
                    throw new ArgumentException($"Cannot parse the game_biz \"{uri.AbsolutePath.Trim('/')}\".");
                }
                PlayTimeRecordService service = AppConfig.GetService<PlayTimeRecordService>();
                if (int.TryParse(query["pid"], out int pid))
                {
                    await service.StartProcessToLogAsync(gameId, pid);
                }
                else
                {
                    await service.StartProcessToLogAsync(gameId);
                }
                return true;
            }
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Handle URL protocol {Url}", url);
            return true;
        }
        return false;
    }
}
