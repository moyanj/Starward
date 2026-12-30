using Starward.Core;
using System.Collections.Concurrent;
using System.Diagnostics;

namespace Starward.Features.Overlay;

/// <summary>Tracks launched game processes without Windows foreground hooks or GameInput.</summary>
internal static class RunningGameService
{
    private static readonly ConcurrentDictionary<int, RunningGame> RunningGames = new();
    private static readonly Timer ExitPoll = new(CheckGameExit, null, Timeout.Infinite, Timeout.Infinite);

    public static void AddRuninngGame(GameBiz gameBiz, Process process)
    {
        ArgumentNullException.ThrowIfNull(process);
        if (process.HasExited)
        {
            return;
        }

        RunningGames.TryAdd(process.Id, new RunningGame(gameBiz, process));
        ExitPoll.Change(TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(2));
    }

    /// <summary>Returns null until a Linux compositor-specific foreground-window backend is available.</summary>
    public static RunningGame? GetLatestActiveGame() => null;

    public static int GetRunningGameCount()
    {
        CheckGameExit(null);
        return RunningGames.Count;
    }

    /// <summary>Overlay activation needs a compositor integration and is not emulated with a fake window.</summary>
    public static bool OpenOverlayWindow() => false;

    private static void CheckGameExit(object? state)
    {
        foreach ((int pid, RunningGame game) in RunningGames)
        {
            try
            {
                if (game.Process.HasExited)
                {
                    RunningGames.TryRemove(pid, out _);
                }
            }
            catch (InvalidOperationException)
            {
                RunningGames.TryRemove(pid, out _);
            }
        }

        if (RunningGames.IsEmpty)
        {
            ExitPoll.Change(Timeout.Infinite, Timeout.Infinite);
        }
    }
}
