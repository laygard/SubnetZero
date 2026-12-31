using System;
using System.IO;
using System.Linq;
using System.Text;
using SubnetZero.ModApi.Lua;

namespace SubnetZero.Tests;

public static class LuaTests
{
    [Test]
    public static void BehavesLikeTheOriginalLua()
    {
        string folder = Path.Combine(AppContext.BaseDirectory, "lua");
        var output = new StringBuilder();
        // The original prints this name in error messages.
        Run(File.ReadAllText(Path.Combine(folder, "lua-basics.lua")), output, chunk: "tests/SubnetZero.Tests/lua-basics.lua");
        string[] expected = File.ReadAllText(Path.Combine(folder, "lua-basics.expected.txt")).Replace("\r\n", "\n").TrimEnd('\n').Split('\n');
        string[] actual = output.ToString().TrimEnd('\n').Split('\n');
        for (int i = 0; i < Math.Max(expected.Length, actual.Length); i++)
        {
            string want = i < expected.Length ? expected[i] : "(nothing)";
            string got = i < actual.Length ? actual[i] : "(nothing)";
            Check.That(want == got, $"line {i + 1}\n    expected: {want}\n    got:      {got}");
        }
    }

    [Test]
    public static void LoopsThroughTheSameTableCanBeNested()
    {
        var output = new StringBuilder();
        Run("""
            local t, n = { a = 1, b = 2, c = 3 }, 0
            for k in pairs(t) do
                for _ in pairs(t) do n = n + 1 end
            end
            print(n)
            """, output, "test");
        Check.That(output.ToString().Trim() == "9", output.ToString());
    }

    [Test]
    public static void ErrorsNameFileAndLine()
    {
        Check.That(ErrorOf("local x = nil\n\nprint(x.y)").StartsWith("test:3: attempt to index a nil value"), ErrorOf("local x = nil\n\nprint(x.y)"));
        Check.That(ErrorOf("local x = 5 +").StartsWith("test:1:"), "syntax error");
        Check.That(ErrorOf("x = = 5").Contains("test:1:"), "syntax error");
        Check.That(ErrorOf("foo()").Contains("attempt to call a nil value"), "missing function");
        Check.That(ErrorOf("return 1 < 'x'").Contains("compare number with string"), "comparison");
        Check.That(ErrorOf("goto nowhere").Contains("no visible label"), "goto");
    }

    [Test]
    public static void NothingDangerousIsReachable()
    {
        foreach (string name in new[] { "io", "os", "debug", "package", "require", "load", "loadstring", "loadfile", "dofile", "coroutine", "collectgarbage", "getfenv", "string.dump" })
        {
            string test = name.Contains('.') ? $"return {name}" : $"return _G['{name}']";
            Check.That(Evaluate(test) is null, $"{name} must not exist");
        }
    }

    [Test]
    public static void EndlessLoopsAreStoppedEverywhere()
    {
        string[] attacks =
        [
            "while true do end",
            "repeat until false",
            "for i = 1, math.huge do end",
            "::again:: goto again",
            "pcall(function() while true do end end) while true do end",
            "while true do pcall(function() while true do end end) end",
            "table.sort({3, 2, 1}, function() while true do end end)",
            "('x'):gsub('x', function() while true do end end)",
            "local t = setmetatable({}, {__index = function() while true do end end}) return t.x",
            "return setmetatable({}, {__add = function() while true do end end}) + 1",
            "for _ in function() return 1 end do end",
            "return (('a'):rep(3000)):find(('a-'):rep(100) .. 'b')",
            "return (('a'):rep(100000)):find('.-.-.-.-b')",
            "local t = {} for i = 1, 300000 do t[i] = 1 end while true do table.insert(t, 1, 1) table.remove(t, 1) end",
        ];
        foreach (string attack in attacks)
        {
            long started = System.Diagnostics.Stopwatch.GetTimestamp();
            Exception? error = Catch(() => Evaluate(attack));
            double seconds = System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalSeconds;
            Check.That(error is LuaLimitException or LuaException, $"'{attack}' ended with {error?.GetType().Name ?? "success"}");
            Check.That(seconds < 1.5, $"'{attack}' took {seconds:F1} s");
        }
    }

    [Test]
    public static void MemoryIsLimitedAndReleased()
    {
        string[] attacks =
        [
            "local s = 'x' while true do s = s .. s end",
            "return ('x'):rep(1e9)",
            "return ('x'):rep(1e6, ('y'):rep(1000))",
            "return ('x'):rep(math.huge)",
            "return string.format('%99999d', 1)",
            "local t = {} while true do t[#t + 1] = {} end",
            "local t = {} for i = 1, 1e9 do t['k' .. i] = ('x'):rep(1000) end",
            "local f = 1 while true do local g = f f = function() return g end end",
            "return (('x'):rep(1000)):gsub('x', ('y'):rep(100000))",
            "local t = {} for i = 1, 1000 do t[i] = ('x'):rep(10000) end return table.concat(t)",
            "return table.unpack({}, 1, 1e8)",
        ];
        foreach (string attack in attacks)
        {
            Exception? error = Catch(() => Evaluate(attack, new LuaLimits(StepsPerCall: 20_000_000, MillisecondsPerCall: 1000, MemoryBytes: 16 << 20)));
            Check.That(error is LuaLimitException or LuaException, $"'{attack}' ended with {error?.GetType().Name ?? "success"}");
        }

        // A well-behaved script that creates and forgets a lot must not hit the limit.
        var state = new LuaState(new LuaLimits(StepsPerCall: 5_000_000, MillisecondsPerCall: 5000, MemoryBytes: 8 << 20));
        LuaFunction work = state.Load("local keep = {} for i = 1, 20000 do keep = {i, {i}, 'text' .. i} end return keep[1]", "test");
        for (int i = 0; i < 20; i++)
        {
            Check.That(state.Run(work)[0] is 20000.0, "result");
        }
    }

    [Test]
    public static void TidyingUpMemoryDoesNotCountForTheScript()
    {
        const string Script = "print('') for i = 1, 10000 do end return true";
        var limits = new LuaLimits(MillisecondsPerCall: 100);
        object[] ballast = [.. Enumerable.Range(0, 200_000).Select(i => new object[] { i })];
        var tidied = new LuaState(limits, _ =>
        {
            TimeSpan before = GC.GetTotalPauseDuration();
            while ((GC.GetTotalPauseDuration() - before).TotalMilliseconds < 250)
            {
                GC.Collect();
            }
        });
        Check.That(tidied.Run(tidied.Load(Script, "test"))[0] is true, "a script is stopped because memory was tidied up");
        GC.KeepAlive(ballast);

        var slow = new LuaState(limits, _ => System.Threading.Thread.Sleep(250));
        Check.That(Catch(() => slow.Run(slow.Load(Script, "test"))) is LuaLimitException, "a slow script is no longer stopped");
    }

    [Test]
    public static void DeepNestingDoesNotCrashTheProcess()
    {
        string[] attacks =
        [
            "local function f() return f() + 1 end return f()",
            "local t = {} setmetatable(t, {__index = t}) return t.x",
            "local t = setmetatable({}, {}) getmetatable(t).__index = function(_, k) return t[k .. 'x'] end return t.a",
            "local function f() return pcall(f) end while true do f() end",
            "local function f(a, b) table.sort({2, 1}, f) return true end f()",
            $"return {new string('(', 50000)}1{new string(')', 50000)}",
            $"return {string.Concat(Enumerable.Repeat("{", 50000))}",
            $"return {string.Concat(Enumerable.Repeat("not ", 50000))}1",
            $"return {string.Concat(Enumerable.Repeat("-", 50000).Select((_, i) => "- "))}1",
            $"return {string.Concat(Enumerable.Repeat("1 .. ", 50000))}1",
            string.Concat(Enumerable.Repeat("do ", 50000)),
            string.Concat(Enumerable.Repeat("return function() ", 50000)),
            $"x{string.Concat(Enumerable.Repeat("[1]", 50000))} = 1",
        ];
        foreach (string attack in attacks)
        {
            Exception? error = Catch(() => Evaluate(attack));
            Check.That(error is LuaLimitException or LuaException, $"'{attack[..Math.Min(60, attack.Length)]}' ended with {error?.GetType().Name ?? "success"}");
        }
    }

    [Test]
    public static void RandomCodeOnlyCausesScriptErrors()
    {
        string source = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "lua", "lua-basics.lua"));
        var random = new Random(7);
        for (int i = 0; i < 3000; i++)
        {
            int start = random.Next(source.Length - 200);
            char[] code = source.Substring(start, random.Next(5, 200)).ToCharArray();
            for (int change = random.Next(4); change > 0; change--)
            {
                code[random.Next(code.Length)] = source[random.Next(source.Length)];
            }

            string text = new(code);
            Exception? error = Catch(() => Evaluate(text, new LuaLimits(StepsPerCall: 20000)));
            Check.That(error is null or LuaLimitException or LuaException, $"{error} caused by\n{text}");
        }
    }

    private static object? Evaluate(string source, LuaLimits? limits = null)
    {
        var state = new LuaState(limits);
        return state.Run(state.Load(source, "test")).FirstOrDefault();
    }

    private static void Run(string source, StringBuilder output, string chunk)
    {
        var state = new LuaState(print: line => output.Append(line).Append('\n'));
        state.Run(state.Load(source, chunk));
    }

    private static string ErrorOf(string source) => Catch(() => Evaluate(source))?.Message ?? "no error";

    private static Exception? Catch(Action action)
    {
        try
        {
            action();
            return null;
        }
        catch (Exception exception)
        {
            return exception;
        }
    }
}
