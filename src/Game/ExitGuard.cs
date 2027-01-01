using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace SubnetZero.Game;

/// <summary>
/// Ends the program if the engine does not. Godot 4.8 can wait for ever in WorkerThreadPool::exit_languages_threads when it closes while
/// it still translates shaders, which takes long at the first start. All of its threads sleep then, and the window stays open.
/// </summary>
internal static class ExitGuard
{
    /// <summary>
    /// Closing usually takes well below one second. Only the engine is left then, and while it still builds programs for the graphics card
    /// the window would stand there for all of this time. Nothing is lost: what is missing gets built again at the next start.
    /// </summary>
    private const double Patience = 1.5;

    /// <summary>What the program returns, the same number that the engine would return.</summary>
    public static int Code { get; set; }

    /// <summary>To be called when everything of the game itself is finished: the settings are saved by the menus, the server has stopped.</summary>
    public static void Start()
    {
        int code = Code;
        new Thread(() =>
        {
            Thread.Sleep(TimeSpan.FromSeconds(Patience));
            // Not with the engine, which is half gone.
            Console.Error.WriteLine("The engine did not close by itself.");
            Leave(code);
        }) { IsBackground = true, Name = "Exit guard" }.Start();
    }

    /// <summary>At once, without waiting for any other thread. The usual ways, also those of .NET, would first clean up and could wait as well.</summary>
    private static void Leave(int code)
    {
        if (OperatingSystem.IsWindows())
        {
            TerminateProcess(GetCurrentProcess(), (uint)code);
        }
        else
        {
            ExitNow(code);
        }
    }

    [DllImport("kernel32")]
    private static extern nint GetCurrentProcess();

    [DllImport("kernel32")]
    private static extern int TerminateProcess(nint process, uint code);

    [DllImport("libc", EntryPoint = "_exit")]
    private static extern void ExitNow(int code);
}
