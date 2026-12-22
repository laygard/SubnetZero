using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Threading;
using SubnetZero.Core;
using SubnetZero.Net;

namespace SubnetZero.Tests;

/// <summary>Real server thread plus many simulated clients on one computer.</summary>
internal static class LoadTest
{
    public static bool Run(int players, int seconds)
    {
        using ServerHost host = ServerHost.Start(new GameSettings { MaxPlayers = players, KillLimit = 100, ResultSeconds = 5 }, TestMatch.BaseContent, 0);
        var cache = new ModCache(System.IO.Path.GetTempPath(), TestMatch.BaseContent);
        List<TestPlayer> clients = Enumerable.Range(1, players)
            .Select(i => new TestPlayer(new GameClient(new IPEndPoint(IPAddress.Loopback, host.Port), $"Bot {i}", "", cache))).ToList();
        var random = new Random(1);
        long started = Stopwatch.GetTimestamp();
        double worst = 0;
        double sum = 0;
        int samples = 0;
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

            if (tick % 64 == 0 && Stopwatch.GetElapsedTime(started).TotalSeconds > 3)
            {
                worst = Math.Max(worst, host.Status.WorstTickMilliseconds);
                sum += host.Status.AverageTickMilliseconds;
                samples++;
            }

            while (Stopwatch.GetElapsedTime(started).TotalSeconds < tick / 64.0)
            {
                Thread.Sleep(1);
            }
        }

        uint ticksDone = host.Ticks;
        int connected = clients.Count(client => client.Client.Status == ClientStatus.Connected);
        double average = sum / Math.Max(samples, 1);
        Console.WriteLine($"{connected} of {players} clients still connected after {seconds} s, {shots / players} shots and {kills / players} kills, tick rate {ticksDone / Stopwatch.GetElapsedTime(started).TotalSeconds:F1}");
        Console.WriteLine($"memory {GC.GetTotalMemory(true) / 1048576} MiB, processor {(Process.GetCurrentProcess().TotalProcessorTime.TotalSeconds - cpuBefore) / seconds * 100:F0} % of one core for server and all clients");
        Console.WriteLine($"server tick {average:F2} ms average, {worst:F2} ms worst (budget {1000.0 / 64:F1} ms), {host.Status.BytesPerSecond / 1024} KiB/s, {host.Status.LateTicks} late ticks");
        bool good = connected == players && host.Error is null && average < 1000.0 / 64 / 2 && samples > 0;
        foreach (TestPlayer client in clients)
        {
            client.Client.Dispose();
        }

        return good;
    }
}
