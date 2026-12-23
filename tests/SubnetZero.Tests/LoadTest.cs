using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Threading;
using SubnetZero.Core;
using SubnetZero.Net;

namespace SubnetZero.Tests;

/// <summary>Real server thread plus many simulated clients on one computer. Or only the clients, for a dedicated server that is running already.</summary>
internal static class LoadTest
{
    /// <param name="port">Port of a running dedicated server on this computer, or null to start one here.</param>
    public static bool Run(int players, int seconds, int? port = null)
    {
        using ServerHost? host = port is not null ? null : ServerHost.Start(new GameSettings { MaxPlayers = players, KillLimit = 100, ResultSeconds = 5 }, TestMatch.BaseContent, 0);
        var cache = new ModCache(System.IO.Path.GetTempPath(), TestMatch.BaseContent);
        List<TestPlayer> clients = Enumerable.Range(1, players)
            .Select(i => new TestPlayer(new GameClient(new IPEndPoint(IPAddress.Loopback, port ?? host!.Port), $"Bot {i}", "", cache))).ToList();
        var random = new Random(1);
        long started = Stopwatch.GetTimestamp();
        double worst = 0;
        double sum = 0;
        int samples = 0;
        long lateAtStart = 0;
        long shots = 0;
        long kills = 0;
        double cpuBefore = Process.GetCurrentProcess().TotalProcessorTime.TotalSeconds;
        for (long tick = 1; Stopwatch.GetElapsedTime(started).TotalSeconds < seconds; tick++)
        {
            foreach (TestPlayer client in clients)
            {
                if (random.Next(40) == 0)
                {
                    client.Buttons = (InputButtons)random.Next(1024);
                    client.Slot = (byte)random.Next(4);
                    client.Client.WantedPrimary = (byte)random.Next(8);
                    client.Yaw = (float)(random.NextDouble() * Math.Tau);
                }

                client.Update();
                shots += client.Shots.Count;
                kills += client.Hits.Count(hit => hit.Killed);
                client.Shots.Clear();
                client.Hits.Clear();
            }

            if (host is not null && tick % 64 == 0 && Stopwatch.GetElapsedTime(started).TotalSeconds > 3)
            {
                worst = Math.Max(worst, host.Status.WorstTickMilliseconds);
                sum += host.Status.AverageTickMilliseconds;
                lateAtStart = samples++ == 0 ? host.Status.LateTicks : lateAtStart;
            }

            while (Stopwatch.GetElapsedTime(started).TotalSeconds < tick / 64.0)
            {
                Thread.Sleep(1);
            }
        }

        double elapsed = Stopwatch.GetElapsedTime(started).TotalSeconds;
        int connected = clients.Count(client => client.Client.Status == ClientStatus.Connected);
        Console.WriteLine($"{connected} of {players} clients still connected after {seconds} s, {shots / players} shots and {kills / players} kills, {(host is null ? "clients" : "server and clients")} used {(Process.GetCurrentProcess().TotalProcessorTime.TotalSeconds - cpuBefore) / seconds * 100:F0} % of one core");
        bool good = connected == players;
        if (host is not null)
        {
            double average = sum / Math.Max(samples, 1);
            Console.WriteLine($"tick rate {host.Ticks / elapsed:F1}, memory {GC.GetTotalMemory(true) / 1048576} MiB");
            Console.WriteLine($"server tick {average:F2} ms average, {worst:F2} ms worst (budget {1000.0 / 64:F1} ms), {host.Status.BytesPerSecond / 1024} KiB/s, {host.Status.LateTicks} late ticks, {lateAtStart} of them while everybody joined");
            good = good && host.Error is null && average < 1000.0 / 64 / 2 && samples > 0;
        }

        foreach (TestPlayer client in clients)
        {
            client.Client.Dispose();
        }

        return good;
    }
}
