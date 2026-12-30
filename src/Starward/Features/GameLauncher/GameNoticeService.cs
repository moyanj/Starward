using Microsoft.Extensions.Logging;
using Microsoft.Win32;
using Starward.Core;
using Starward.Core.GameNotice;
using Starward.Features.GameRecord;
using System.Globalization;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Starward.Features.GameLauncher;

internal class GameNoticeService
{


    private readonly ILogger<GameNoticeService> _logger;


    private readonly GameNoticeClient _gameNoticeClient;



    public GameNoticeService(ILogger<GameNoticeService> logger, GameNoticeClient gameNoticeClient)
    {
        _logger = logger;
        _gameNoticeClient = gameNoticeClient;
    }




    public string GetGameNoticeUrl(GameBiz biz)
    {
        long uid = GetLastUid(biz);
        return GameNoticeClient.GetGameNoticeUrl(biz, uid, CultureInfo.CurrentUICulture.Name);
    }




    public async Task<bool> IsNoticeAlertAsync(GameBiz gameBiz, CancellationToken cancellationToken = default)
    {
        long uid = GetLastUid(gameBiz);
        if (uid is 0)
        {
            return false;
        }
        return await _gameNoticeClient.IsNoticeAlertAsync(gameBiz, uid, CultureInfo.CurrentUICulture.Name, cancellationToken);
    }




    private long GetLastUid(GameBiz gameBiz)
    {
        var role = GameRecordRoleService.GetLastSelectGameRecordRoleOrTheFirstOne(gameBiz);
        if (role is not null)
        {
            if (!OperatingSystem.IsWindows())
            {
                // Persist the role-derived UID so notice lookup still works when the
                // role database is temporarily unavailable on a later Linux launch.
                AppConfig.SetValue(role.Uid, "GameNoticeLastUid", gameBiz.ToString());
            }
            return role.Uid;
        }
        return GetUidFromRegistry(gameBiz);
    }




    private static long GetUidFromRegistry(GameBiz gameBiz)
    {
        if (!OperatingSystem.IsWindows())
        {
            // Linux has no game registry hive; keep the same per-game fallback in Starward's SQLite settings.
            return AppConfig.GetValue<long>(0, "GameNoticeLastUid", gameBiz.ToString());
        }

        string key = gameBiz.GetGameRegistryKey();
        if (gameBiz.Game is GameBiz.bh3)
        {
            if (Registry.GetValue(key, "GENERAL_DATA_V2_LastLoginUserId_h47158221", null) is int uid)
            {
                return uid;
            }
        }
        else if (gameBiz.Game is GameBiz.hk4e)
        {
            if (Registry.GetValue(key, "__LastUid___h2153286551", null) is byte[] bytes)
            {
                string str = Encoding.UTF8.GetString(bytes).Trim();
                if (long.TryParse(str, out long uid))
                {
                    return uid;
                }
            }
        }
        else if (gameBiz.Game is GameBiz.hkrpg)
        {
            if (Registry.GetValue(key, "App_LastUserID_h2841727341", null) is int uid)
            {
                return uid;
            }
        }
        return 0;
    }





}
