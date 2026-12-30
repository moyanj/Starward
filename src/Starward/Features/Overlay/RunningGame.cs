using Starward.Core;
using System.Diagnostics;

namespace Starward.Features.Overlay;

/// <summary>Linux process identity for a game launched by Starward.</summary>
public sealed class RunningGame
{
    public GameBiz GameBiz { get; }

    public Process Process { get; }

    public int Pid { get; }

    public string Name { get; }

    /// <summary>Linux does not expose a Win32-style HWND; zero means no native window handle is available.</summary>
    public nint WindowHandle => 0;

    public RunningGame(GameBiz gameBiz, Process process)
    {
        ArgumentNullException.ThrowIfNull(process);
        GameBiz = gameBiz;
        Process = process;
        Pid = process.Id;
        Name = process.ProcessName;
    }
}
