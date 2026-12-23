using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Threading;
using SubnetZero.Core;
using SubnetZero.ModApi;
using SubnetZero.Net;

namespace SubnetZero.DedicatedServer;

/// <summary>Server without graphics for a computer of its own. Settings come from a file, commands from the console.</summary>
internal static class Program
{
    private const int Good = 0;
    private const int Failed = 1;

    /// <summary>Wrong settings. Starting again without a change makes no sense.</summary>
    private const int BadSettings = 2;

    private const int InputPauseMilliseconds = 200;

    private static int Main(string[] args)
    {
        try
        {
            StartOptions options = StartOptions.Parse(args);
            if (options.Help)
            {
                Console.WriteLine(Texts.Usage);
                return Good;
            }

            return options.Init is string file ? WriteExample(file) : Start(options);
        }
        catch (ConfigException exception)
        {
            Console.Error.WriteLine(Texts.InvalidSettings);
            foreach (string problem in exception.Problems)
            {
                Console.Error.WriteLine($"  {problem}");
            }

            return BadSettings;
        }
        catch (ModException exception)
        {
            Console.Error.WriteLine(Texts.CannotStart(exception.Message));
            return BadSettings;
        }
    }

    private static int WriteExample(string file)
    {
        ModContent? content = null;
        try
        {
            content = ModFolders.Load(new ServerConfig(), []);
        }
        catch (ModException exception)
        {
            // The file is still useful without the lists of maps and rules.
            Console.Error.WriteLine(Texts.Warning(exception.Message));
        }

        string text = ExampleConfig.Create(content).ReplaceLineEndings();
        try
        {
            using var writer = new StreamWriter(new FileStream(file, FileMode.CreateNew));
            writer.Write(text);
        }
        catch (IOException) when (File.Exists(file))
        {
            Console.Error.WriteLine(Texts.InitExists(file));
            return BadSettings;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
        {
            Console.Error.WriteLine(Texts.InitFailed(file, exception.Message));
            return Failed;
        }

        Console.WriteLine(Texts.InitDone(file));
        return Good;
    }

    private static int Start(StartOptions options)
    {
        (ServerConfig config, ModContent content, IReadOnlyList<string> warnings) = options.Load();
        ServerLog log;
        try
        {
            log = new ServerLog(Console.WriteLine, config.LogFile, (long)config.LogMegabytes << 20, config.LogFiles);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new ConfigException([Texts.LogUnusable(config.LogFile, exception.Message)]);
        }

        using (log)
        {
            foreach (string line in warnings.Select(Texts.Warning).Concat(content.Conflicts.Select(Texts.Conflict)))
            {
                log.Write(line);
            }

            string[] trusted = config.TrustedMods.Select(checksum => checksum.ToUpperInvariant()).ToArray();
            foreach (CSharpMod library in content.CSharpMods.Where(library => !trusted.Contains(library.Sha256)))
            {
                log.Write(Texts.Untrusted(library.ModId, library.Version, library.Sha256));
            }

            try
            {
                using ServerHost host = ServerHost.Start(config.Game, content, config.Port, log.Write, trusted);
                Introduce(host, config, options, log);
                return Run(host, config, content, options, log);
            }
            catch (Exception exception) when (exception is SocketException or ModException or ArgumentOutOfRangeException)
            {
                log.Write(Texts.CannotStart(exception.Message));
                return exception is ModException ? BadSettings : Failed;
            }
        }
    }

    private static void Introduce(ServerHost host, ServerConfig config, StartOptions options, ServerLog log)
    {
        log.Write(Texts.Started(host.Settings.ServerName));
        log.Write(options.ConfigFile is string file ? Texts.UsesConfig(Path.GetFullPath(file)) : Texts.NoConfig);
        if (config.Port != 0 && config.Port != host.Port)
        {
            log.Write(Texts.OtherPort(config.Port, host.Port));
        }

        foreach (LocalNetwork network in LanGuard.ReadLocalNetworks())
        {
            log.Write(Texts.JoinAt(network.Address.ToString(), host.Port));
        }

        if (!host.IsDiscoverable)
        {
            log.Write(Texts.NotDiscoverable(Protocol.DiscoveryPort));
        }

        if (host.Settings.MaxPlayers > GameSettings.RecommendedPlayersWithoutDedicatedServer)
        {
            log.Write(Texts.ManyPlayers);
        }
    }

    private static int Run(ServerHost host, ServerConfig config, ModContent content, StartOptions options, ServerLog log)
    {
        using var stop = new ManualResetEventSlim();
        using var finished = new ManualResetEventSlim();
        var console = new AdminConsole(host, config, content, options, log, stop.Set);
        void OnStop(PosixSignalContext signal)
        {
            signal.Cancel = true;
            stop.Set();
            if (OperatingSystem.IsWindows())
            {
                // Windows ends the program as soon as this returns, for example when the window is closed.
                finished.Wait(TimeSpan.FromSeconds(4));
            }
        }

        using PosixSignalRegistration interrupt = PosixSignalRegistration.Create(PosixSignal.SIGINT, OnStop);
        using PosixSignalRegistration terminate = PosixSignalRegistration.Create(PosixSignal.SIGTERM, OnStop);
        using PosixSignalRegistration hangUp = PosixSignalRegistration.Create(PosixSignal.SIGHUP, signal =>
        {
            // The usual sign for services to read their settings again. With a terminal it means that the window was closed.
            if (!OperatingSystem.IsWindows() && Console.IsInputRedirected)
            {
                signal.Cancel = true;
                console.Execute("reload", log.Write);
            }
            else
            {
                OnStop(signal);
            }
        });

        if (!Console.IsInputRedirected)
        {
            Console.WriteLine(Texts.Interactive);
        }

        new Thread(() => ReadCommands(console)) { Name = "Console", IsBackground = true }.Start();
        var watcher = new ServerWatcher(host, log);
        DateTime end = options.Seconds is double seconds ? DateTime.UtcNow.AddSeconds(seconds) : DateTime.MaxValue;
        try
        {
            while (host.Error is null && DateTime.UtcNow < end && !stop.Wait(TimeSpan.FromMilliseconds(Math.Clamp((end - DateTime.UtcNow).TotalMilliseconds, 0, 1000))))
            {
                watcher.Look();
            }
        }
        catch (ObjectDisposedException)
        {
            // The reason is in host.Error.
        }

        log.Write(host.Error is null ? Texts.Stopping : Texts.Crashed(host.Error.ToString()));
        log.Write(Texts.TickLine(host.Status, host.Settings.TickRate));
        // Says goodbye to the players.
        host.Dispose();
        log.Write(Texts.Stopped);
        finished.Set();
        return host.Error is null ? Good : Failed;
    }

    /// <summary>Ends quietly if there is no input, for example as a service. The server goes on.</summary>
    private static void ReadCommands(AdminConsole console)
    {
        while (true)
        {
            try
            {
                if (Console.ReadLine() is not string line)
                {
                    return;
                }

                console.Execute(line, Console.WriteLine);
            }
            catch (IOException)
            {
                // A pipe from systemd reports an error when it is only empty. The next command may come at any time.
                Thread.Sleep(InputPauseMilliseconds);
            }
        }
    }
}
