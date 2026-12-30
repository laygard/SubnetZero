using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;

namespace SubnetZero.Tests;

[AttributeUsage(AttributeTargets.Method)]
internal sealed class TestAttribute : Attribute;

internal sealed class TestFailedException(string message) : Exception(message);

internal static class Check
{
    public static void That(bool condition, string message)
    {
        if (!condition)
        {
            throw new TestFailedException(message);
        }
    }

    public static void Near(float actual, float expected, float tolerance, string what) =>
        That(MathF.Abs(actual - expected) <= tolerance, $"{what}: expected {expected} +/- {tolerance}, got {actual}");
}

/// <summary>Small test runner without external packages. Usage: [--part 1/3] [filter] or --load players seconds [port of a running server], or --swarm players megabytes, or --balance minutes [file], or --headshots minutes, or --camps map-file number, or --scan.</summary>
internal static class Program
{
    private static int Main(string[] args)
    {
        if (args is ["--load", string players, string seconds])
        {
            return LoadTest.Run(int.Parse(players), int.Parse(seconds)) ? 0 : 1;
        }

        if (args is ["--load", string guests, string duration, string port])
        {
            return LoadTest.Run(int.Parse(guests), int.Parse(duration), int.Parse(port)) ? 0 : 1;
        }

        if (args is ["--swarm", string clients, string megabytes])
        {
            return SwarmTests.Measure(int.Parse(clients), int.Parse(megabytes)) ? 0 : 1;
        }

        if (args is ["--balance", string minutes, .. string[] file])
        {
            Balance.Run(double.Parse(minutes, System.Globalization.CultureInfo.InvariantCulture), file.FirstOrDefault(), file.ElementAtOrDefault(1));
            return 0;
        }

        if (args is ["--headshots", string length])
        {
            HeadshotTests.Measure(double.Parse(length, System.Globalization.CultureInfo.InvariantCulture));
            return 0;
        }

        if (args is ["--camps", string map, string camps])
        {
            Camps.Write(map, int.Parse(camps));
            return 0;
        }

        if (args is ["--scan"])
        {
            return Scan() ? 0 : 1;
        }

        (int part, int parts) = (1, 1);
        if (args is ["--part", string share, .. string[] rest])
        {
            // Several machines share the work: every part gets each n-th test, so long classes are spread over all of them.
            (part, parts, args) = (int.Parse(share.Split('/')[0]), int.Parse(share.Split('/')[1]), rest);
        }

        string filter = args.FirstOrDefault() ?? "";
        List<MethodInfo> tests = Assembly.GetExecutingAssembly().GetTypes()
            .SelectMany(type => type.GetMethods(BindingFlags.Static | BindingFlags.Public))
            .Where(method => method.GetCustomAttribute<TestAttribute>() is not null)
            .Where(method => $"{method.DeclaringType!.Name}.{method.Name}".Contains(filter, StringComparison.OrdinalIgnoreCase))
            .OrderBy(method => method.DeclaringType!.Name).ThenBy(method => method.Name)
            .Where((_, index) => index % parts == part - 1).ToList();
        int failed = 0;
        foreach (MethodInfo test in tests)
        {
            long started = Stopwatch.GetTimestamp();
            string name = $"{test.DeclaringType!.Name}.{test.Name}";
            try
            {
                test.Invoke(null, null);
                Console.WriteLine($"  ok    {name} ({Stopwatch.GetElapsedTime(started).TotalMilliseconds:F0} ms)");
            }
            catch (TargetInvocationException exception)
            {
                failed++;
                Exception inner = exception.InnerException!;
                Console.WriteLine($"  FAIL  {name}: {(inner is TestFailedException ? inner.Message : inner.ToString())}");
            }
        }

        Console.WriteLine($"{tests.Count - failed} of {tests.Count} tests passed.");
        return failed == 0 && tests.Count > 0 ? 0 : 1;
    }

    /// <summary>Searches the real network and joins the first server. Helps to track down problems on a LAN.</summary>
    private static bool Scan()
    {
        using var scanner = new Net.LanDiscoveryScanner();
        long started = Stopwatch.GetTimestamp();
        while (scanner.Servers.Count == 0 && Stopwatch.GetElapsedTime(started).TotalSeconds < 5)
        {
            scanner.Poll();
            System.Threading.Thread.Sleep(5);
        }

        if (scanner.Servers.Count == 0)
        {
            Console.WriteLine("No server found.");
            return false;
        }

        Net.FoundServer server = scanner.Servers[0];
        Console.WriteLine($"Found \"{server.Info.Name}\" at {server.EndPoint} after {Stopwatch.GetElapsedTime(started).TotalMilliseconds:F0} ms");
        using var client = new Net.GameClient(server.EndPoint, "Scan", "", new Net.ModCache(System.IO.Path.GetTempPath(), TestMatch.BaseContent));
        while (client.Status is Net.ClientStatus.Connecting or Net.ClientStatus.Loading)
        {
            client.Poll();
            System.Threading.Thread.Sleep(5);
        }

        Console.WriteLine($"Join: {client.Status} {client.Reason}");
        return client.Status == Net.ClientStatus.Connected;
    }
}
