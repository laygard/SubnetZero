using System;
using System.IO;
using System.Linq;
using System.Net.Sockets;
using System.Text.Json;
using System.Threading;
using SubnetZero.Core;
using SubnetZero.ModApi;
using SubnetZero.Net;

namespace SubnetZero.DedicatedServer;

/// <summary>
/// Minimal server without graphics. Used by automatic tests for now;
/// comfortable administration follows in a later phase.
/// </summary>
internal static class Program
{
    private static readonly JsonSerializerOptions m_JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    private static int Main(string[] args)
    {
        GameSettings settings;
        int port;
        double? seconds;
        try
        {
            string? file = Option(args, "--config");
            settings = file is null
                ? new GameSettings()
                : JsonSerializer.Deserialize<GameSettings>(File.ReadAllText(file), m_JsonOptions) ?? new GameSettings();
            settings = settings with
            {
                ServerName = Option(args, "--name") ?? settings.ServerName,
                Password = Option(args, "--password") ?? settings.Password,
                ModeId = Option(args, "--mode") ?? settings.ModeId,
                MapId = Option(args, "--map") ?? settings.MapId,
                Bots = int.Parse(Option(args, "--bots") ?? settings.Bots.ToString()),
                MaxPlayers = int.Parse(Option(args, "--players") ?? settings.MaxPlayers.ToString()),
            };
            port = int.Parse(Option(args, "--port") ?? Protocol.DefaultGamePort.ToString());
            seconds = Option(args, "--seconds") is string text ? double.Parse(text) : null;
        }
        catch (Exception exception) when (exception is FormatException or OverflowException or JsonException or IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"Invalid settings: {exception.Message}");
            Console.Error.WriteLine("Usage: subnetzero-server [--config file.json] [--name text] [--password text] [--players n] [--bots n] [--mode id] [--map id] [--mods a,b] [--mods-folder path] [--csharp-mods-folder path] [--trust checksum,...] [--port n] [--seconds n]");
            return 2;
        }

        ServerHost host;
        try
        {
            string folder = Option(args, "--mods-folder") ?? ModContent.FindModsFolder(AppContext.BaseDirectory)
                ?? throw new ModException("The folder 'mods' with the base game is missing.");
            string code = Option(args, "--csharp-mods-folder") ?? Path.Combine(Path.GetDirectoryName(Path.GetFullPath(folder))!, "csharp_mods");
            string[] trusted = List(args, "--trust").Select(checksum => checksum.ToUpperInvariant()).ToArray();
            ModContent content = ModContent.LoadFolders([folder, Path.Combine(folder, "examples")], List(args, "--mods"), [code]);
            foreach (CSharpMod library in content.CSharpMods.Where(library => !trusted.Contains(library.Sha256)))
            {
                Console.Error.WriteLine($"  {library.ModId} {library.Version} contains C# code with full access to this computer.");
                Console.Error.WriteLine($"  If you trust exactly this file, add: --trust {library.Sha256}");
            }

            foreach (string conflict in content.Conflicts)
            {
                Console.WriteLine($"  Conflict: {conflict}");
            }

            host = ServerHost.Start(settings, content, port, Console.WriteLine, trusted);
        }
        catch (Exception exception) when (exception is SocketException or ModException or ArgumentOutOfRangeException)
        {
            Console.Error.WriteLine($"Could not start: {exception.Message}");
            return 1;
        }

        using (host)
        {
            Console.WriteLine($"SubnetZero {Protocol.GameVersion} server \"{host.Settings.ServerName}\", LAN only");
            foreach (LocalNetwork network in LanGuard.ReadLocalNetworks())
            {
                Console.WriteLine($"  join at {network.Address}:{host.Port}");
            }

            if (!host.IsDiscoverable)
            {
                Console.WriteLine($"  Warning: search port {Protocol.DiscoveryPort} is in use, players must enter the address.");
            }

            if (host.Settings.MaxPlayers > GameSettings.RecommendedPlayersWithoutDedicatedServer)
            {
                Console.WriteLine("  More than 32 players: use a wired connection and watch the tick time.");
            }

            Console.WriteLine("Press Ctrl+C to stop.");
            using var stop = new ManualResetEventSlim();
            Console.CancelKeyPress += (_, arguments) =>
            {
                arguments.Cancel = true;
                stop.Set();
            };

            DateTime end = seconds is null ? DateTime.MaxValue : DateTime.UtcNow.AddSeconds(seconds.Value);
            while (host.Error is null && DateTime.UtcNow < end && !stop.Wait(TimeSpan.FromMilliseconds(500)))
            {
            }

            ServerStatus status = host.Status;
            Console.WriteLine($"players {status.Players}, tick {status.AverageTickMilliseconds:F2} ms avg / {status.WorstTickMilliseconds:F2} ms max, {status.BytesPerSecond / 1024} KiB/s");
            if (host.Error is not null)
            {
                Console.Error.WriteLine(host.Error);
                return 1;
            }
        }

        return 0;
    }

    private static string[] List(string[] args, string name) =>
        Option(args, name)?.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries) ?? [];

    private static string? Option(string[] args, string name) =>
        args.SkipWhile(argument => argument != name).Skip(1).FirstOrDefault();
}
