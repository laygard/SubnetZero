using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.CompilerServices;

namespace SubnetZero.ModApi.Lua;

/// <summary>Limits for one mod.</summary>
/// <param name="StepsPerCall">Roughly the number of executed statements, calls and loop rounds.</param>
/// <param name="MillisecondsPerCall">Generous, because a busy computer can hold up a harmless script. The steps are the real limit.</param>
public sealed record LuaLimits(long StepsPerCall = 2_000_000, int MillisecondsPerCall = 200, long MemoryBytes = 64L << 20, int MaxTextLength = 1 << 20);

/// <summary>
/// One isolated script environment. Scripts can only reach what is put into <see cref="Globals"/>:
/// there is no access to files, network, processes, reflection or C# objects.
/// </summary>
public sealed class LuaState
{
    private const int StepsBetweenTimeChecks = 2048;
    private const int MaxCallDepth = 190;

    private readonly LuaLimits m_Limits;
    private readonly Dictionary<string, object?> m_StringMethods = [];
    private long m_StepsLeft;
    private long m_TextLeft;
    private long m_NextTimeCheck;
    private long m_Started;
    private TimeSpan m_PausedBefore;
    private int m_Depth;
    private bool m_Running;

    public LuaState(LuaLimits? limits = null, Action<string>? print = null)
    {
        m_Limits = limits ?? new LuaLimits();
        Memory = new LuaMemory(m_Limits.MemoryBytes);
        Globals = NewTable();
        LuaLibrary.Install(this, print ?? (_ => { }));
        if (Globals["string"] is LuaTable library)
        {
            for ((object Key, object? Value)? entry = library.Next(null); entry is not null; entry = library.Next(entry.Value.Key))
            {
                m_StringMethods[(string)entry.Value.Key] = entry.Value.Value;
            }
        }
    }

    public LuaTable Globals { get; }
    public LuaMemory Memory { get; }

    /// <summary>Position of the running code, for error messages.</summary>
    internal string Chunk { get; set; } = "";

    internal int Line { get; set; }

    public LuaTable NewTable() => new(Memory);

    /// <summary>Compiles a script without running it.</summary>
    public LuaFunction Load(string source, string chunk)
    {
        try
        {
            return LuaCompiler.Compile(this, source, chunk);
        }
        catch (InsufficientExecutionStackException)
        {
            throw new LuaException($"{chunk}: the code is nested too deeply");
        }
    }

    /// <summary>Calls a script function from outside, with fresh limits.</summary>
    public object?[] Run(LuaFunction function, params object?[] arguments)
    {
        if (m_Running)
        {
            // A script called the game, and the game calls back. The limits of the outer call stay in force.
            return Call(function, arguments);
        }

        m_Running = true;
        m_StepsLeft = m_Limits.StepsPerCall;
        m_TextLeft = m_Limits.MemoryBytes;
        m_NextTimeCheck = m_StepsLeft - StepsBetweenTimeChecks;
        m_Started = Stopwatch.GetTimestamp();
        m_PausedBefore = GC.GetTotalPauseDuration();
        m_Depth = 0;
        try
        {
            return Call(function, arguments);
        }
        finally
        {
            m_Running = false;
        }
    }

    public LuaException Error(string message) => new(Line > 0 ? $"{Chunk}:{Line}: {message}" : message);

    /// <summary>For work the game does on behalf of a script. The time it takes does not count for the script.</summary>
    internal T WithoutTimeLimit<T>(Func<T> work)
    {
        long before = Stopwatch.GetTimestamp();
        TimeSpan pausedBefore = GC.GetTotalPauseDuration();
        try
        {
            return work();
        }
        finally
        {
            m_Started += Stopwatch.GetTimestamp() - before;
            m_PausedBefore += GC.GetTotalPauseDuration() - pausedBefore;
        }
    }

    /// <summary>
    /// How long the script itself has been running. While .NET tidies up the memory of the whole game everything stands still,
    /// at times for 200 ms, and a harmless script that happens to be running then must not pay for it.
    /// </summary>
    private TimeSpan OwnTime() => Stopwatch.GetElapsedTime(m_Started) - (GC.GetTotalPauseDuration() - m_PausedBefore);

    internal void Step(int count = 1)
    {
        m_StepsLeft -= count;
        if (m_StepsLeft > m_NextTimeCheck)
        {
            return;
        }

        m_NextTimeCheck = m_StepsLeft - StepsBetweenTimeChecks;
        if (m_StepsLeft < 0 || OwnTime().TotalMilliseconds > m_Limits.MillisecondsPerCall)
        {
            throw new LuaLimitException($"{Chunk}:{Line}: the script takes too long");
        }
    }

    /// <summary>Every newly created text passes here, so a script cannot build gigantic ones.</summary>
    internal string CheckText(long length, Func<string> create)
    {
        if (length > m_Limits.MaxTextLength)
        {
            throw new LuaLimitException($"{Chunk}:{Line}: a text would be longer than {m_Limits.MaxTextLength} characters");
        }

        m_TextLeft -= length * 2;
        if (m_TextLeft < 0)
        {
            throw new LuaLimitException($"{Chunk}:{Line}: the script creates too much text in one call");
        }

        Step(1 + (int)(length / 64));
        return create();
    }

    internal object?[] Call(object? target, object?[] arguments)
    {
        Step();
        if (target is not LuaFunction function)
        {
            object? handler = (target as LuaTable)?.Metatable?["__call"];
            if (handler is null)
            {
                throw Error($"attempt to call a {LuaConvert.TypeName(target)} value");
            }

            return Call(handler, [target, .. arguments]);
        }

        if (m_Depth >= MaxCallDepth || !RuntimeHelpers.TryEnsureSufficientExecutionStack())
        {
            throw Error("stack overflow");
        }

        (string chunk, int line) = (Chunk, Line);
        m_Depth++;
        try
        {
            return function.Callback(arguments);
        }
        finally
        {
            m_Depth--;
            Chunk = chunk;
            Line = line;
        }
    }

    internal object? Index(object? target, object? key)
    {
        for (int i = 0; i < 32; i++)
        {
            object? handler;
            if (target is LuaTable table)
            {
                object? value = table[key];
                if (value is not null || table.Metatable is null)
                {
                    return value;
                }

                handler = table.Metatable["__index"];
                if (handler is null)
                {
                    return null;
                }
            }
            else if (target is string)
            {
                return key is string name ? m_StringMethods.GetValueOrDefault(name) : null;
            }
            else
            {
                throw Error($"attempt to index a {LuaConvert.TypeName(target)} value{DescribeKey(key)}");
            }

            if (handler is LuaFunction)
            {
                return First(Call(handler, [target, key]));
            }

            target = handler;
        }

        throw Error("'__index' chain too long; possible loop");
    }

    internal void SetIndex(object? target, object? key, object? value)
    {
        for (int i = 0; i < 32; i++)
        {
            if (target is not LuaTable table)
            {
                throw Error($"attempt to index a {LuaConvert.TypeName(target)} value{DescribeKey(key)}");
            }

            object? handler = table.Metatable is null || table[key] is not null ? null : table.Metatable["__newindex"];
            if (handler is null)
            {
                try
                {
                    table[key] = value;
                }
                catch (LuaException exception) when (exception.GetType() == typeof(LuaException))
                {
                    throw Error(exception.Message);
                }

                return;
            }

            if (handler is LuaFunction)
            {
                Call(handler, [target, key, value]);
                return;
            }

            target = handler;
        }

        throw Error("'__newindex' chain too long; possible loop");
    }

    internal object? Arithmetic(string operation, string metamethod, object? left, object? right)
    {
        double? a = LuaConvert.ToNumber(left);
        double? b = LuaConvert.ToNumber(right);
        if (a is double x && b is double y)
        {
            return operation switch
            {
                "+" => x + y,
                "-" => x - y,
                "*" => x * y,
                "/" => x / y,
                "%" => y == 0 ? double.NaN : double.IsInfinity(y) && double.IsFinite(x) ? (x * y >= 0 ? x : y) : x - (Math.Floor(x / y) * y),
                "^" => Math.Pow(x, y),
                _ => Math.Floor(x / y),
            };
        }

        return Metamethod(metamethod, left, right, out object? result)
            ? result
            : throw Error($"attempt to perform arithmetic on a {LuaConvert.TypeName(a is null ? left : right)} value");
    }

    internal object? Concat(object? left, object? right)
    {
        if (left is string or double && right is string or double)
        {
            string a = left as string ?? LuaConvert.NumberToText((double)left);
            string b = right as string ?? LuaConvert.NumberToText((double)right);
            return CheckText((long)a.Length + b.Length, () => a + b);
        }

        return Metamethod("__concat", left, right, out object? result)
            ? result
            : throw Error($"attempt to concatenate a {LuaConvert.TypeName(left is string or double ? right : left)} value");
    }

    internal bool AreEqual(object? left, object? right)
    {
        if (left is double a && right is double b)
        {
            return a == b;
        }

        if (Equals(left, right))
        {
            return true;
        }

        return left is LuaTable && right is LuaTable && Metamethod("__eq", left, right, out object? result) && LuaConvert.IsTrue(result);
    }

    internal bool IsLess(object? left, object? right, bool orEqual)
    {
        if (left is double a && right is double b)
        {
            return orEqual ? a <= b : a < b;
        }

        if (left is string x && right is string y)
        {
            int order = string.CompareOrdinal(x, y);
            return orEqual ? order <= 0 : order < 0;
        }

        return Metamethod(orEqual ? "__le" : "__lt", left, right, out object? result)
            ? LuaConvert.IsTrue(result)
            : throw Error($"attempt to compare {LuaConvert.TypeName(left)} with {LuaConvert.TypeName(right)}");
    }

    internal object? Negate(object? value) => LuaConvert.ToNumber(value) is double number ? -number
        : Metamethod("__unm", value, value, out object? result) ? result
        : throw Error($"attempt to perform arithmetic on a {LuaConvert.TypeName(value)} value");

    internal object? LengthOf(object? value) => value switch
    {
        string text => (double)text.Length,
        LuaTable table when table.Metatable?["__len"] is not null && Metamethod("__len", table, table, out object? result) => result,
        LuaTable table => (double)table.Length,
        _ => throw Error($"attempt to get length of a {LuaConvert.TypeName(value)} value"),
    };

    internal string ToText(object? value)
    {
        switch (value)
        {
            case null:
                return "nil";
            case bool flag:
                return flag ? "true" : "false";
            case double number:
                return LuaConvert.NumberToText(number);
            case string text:
                return text;
            case LuaTable table when (table.Metatable?["__tostring"]) is not null:
                return First(Call(table.Metatable!["__tostring"], [table])) as string ?? throw Error("'__tostring' must return a string");
            default:
                return $"{LuaConvert.TypeName(value)}: 0x{RuntimeHelpers.GetHashCode(value):x8}";
        }
    }

    internal static object? First(object?[] values) => values.Length > 0 ? values[0] : null;

    private bool Metamethod(string name, object? left, object? right, out object? result)
    {
        object? handler = (left as LuaTable)?.Metatable?[name] ?? (right as LuaTable)?.Metatable?[name];
        result = handler is null ? null : First(Call(handler, [left, right]));
        return handler is not null;
    }

    private static string DescribeKey(object? key) => key is string name && name.Length < 40 ? $" (field '{name}')" : "";
}
