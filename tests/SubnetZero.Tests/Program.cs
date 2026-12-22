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

/// <summary>Small test runner without external packages. Usage: [filter] or --load players seconds.</summary>
internal static class Program
{
    private static int Main(string[] args)
    {
        if (args is ["--load", string players, string seconds])
        {
            return LoadTest.Run(int.Parse(players), int.Parse(seconds)) ? 0 : 1;
        }

        string filter = args.FirstOrDefault() ?? "";
        List<MethodInfo> tests = Assembly.GetExecutingAssembly().GetTypes()
            .SelectMany(type => type.GetMethods(BindingFlags.Static | BindingFlags.Public))
            .Where(method => method.GetCustomAttribute<TestAttribute>() is not null)
            .Where(method => $"{method.DeclaringType!.Name}.{method.Name}".Contains(filter, StringComparison.OrdinalIgnoreCase))
            .OrderBy(method => method.DeclaringType!.Name).ThenBy(method => method.Name).ToList();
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
}
