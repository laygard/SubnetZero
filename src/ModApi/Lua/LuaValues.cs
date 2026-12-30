using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;

namespace SubnetZero.ModApi.Lua;

/// <summary>An error a script can catch with pcall.</summary>
public class LuaException(object? value, string message) : Exception(message)
{
    public LuaException(string message)
        : this(message, message)
    {
    }

    /// <summary>The value given to error(), usually a text.</summary>
    public object? Value { get; } = value;
}

/// <summary>A limit was exceeded. Scripts cannot catch this, the whole call ends.</summary>
public sealed class LuaLimitException(string message) : Exception(message);

public delegate object?[] LuaCallback(object?[] arguments);

public sealed class LuaFunction
{
    private readonly LuaMemory? m_Memory;
    private readonly long m_Bytes;

    /// <param name="memory">Only for functions created by a script: they can hold on to other values.</param>
    public LuaFunction(string name, LuaCallback callback, LuaMemory? memory = null, long bytes = 0)
    {
        Name = name;
        Callback = callback;
        m_Memory = memory;
        m_Bytes = bytes;
        if (memory is null)
        {
            GC.SuppressFinalize(this);
        }
        else
        {
            memory.Charge(bytes);
        }
    }

    ~LuaFunction()
    {
        m_Memory?.Release(m_Bytes);
    }

    public string Name { get; }
    public LuaCallback Callback { get; }
}

/// <summary>
/// Lua table with an array part for 1..n and a dictionary for everything else.
/// Values are nil (null), bool, double, string, LuaTable or LuaFunction; nothing else can get into a script.
/// </summary>
public sealed class LuaTable
{
    private const int EntryBytes = 48;

    private readonly LuaMemory? m_Memory;
    private readonly List<object?> m_Array = [];
    private readonly Dictionary<object, object?> m_Hash = [];
    private List<object>? m_KeyOrder;
    private Dictionary<object, int>? m_KeyIndex;
    private long m_Bytes;

    public LuaTable(LuaMemory? memory = null)
    {
        m_Memory = memory;
        Charge(EntryBytes * 2);
    }

    ~LuaTable()
    {
        // Tells the owner that this memory is free again. The collector decides when.
        m_Memory?.Release(m_Bytes);
    }

    public LuaTable? Metatable { get; set; }

    public int Length => m_Array.Count;

    public object? this[object? key]
    {
        get
        {
            if (key is double number && number >= 1 && number <= m_Array.Count && number == Math.Floor(number))
            {
                return m_Array[(int)number - 1];
            }

            return key is not null && m_Hash.TryGetValue(key, out object? value) ? value : null;
        }

        set => Set(key, value);
    }

    public void Add(object? value) => Set((double)(m_Array.Count + 1), value);

    public void Insert(int position, object? value)
    {
        Charge(SizeOf(value));
        m_Array.Insert(position - 1, value);
        MoveFromHash();
    }

    public object? RemoveAt(int position)
    {
        object? value = m_Array[position - 1];
        m_Array.RemoveAt(position - 1);
        Charge(-SizeOf(value));
        return value;
    }

    public void Sort(Comparison<object?> comparison)
    {
        // Merge sort: a faulty comparison function in a script must not cause an exception or an endless loop.
        object?[] items = m_Array.ToArray();
        MergeSort(items, new object?[items.Length], 0, items.Length, comparison);
        for (int i = 0; i < items.Length; i++)
        {
            m_Array[i] = items[i];
        }
    }

    /// <summary>Next entry after a key, in a stable order. Null at the end.</summary>
    public (object Key, object? Value)? Next(object? key)
    {
        int hashStart = 0;
        if (key is null || (key is double number && number >= 1 && number <= m_Array.Count && number == Math.Floor(number)))
        {
            for (int i = key is null ? 0 : (int)(double)key; i < m_Array.Count; i++)
            {
                if (m_Array[i] is not null)
                {
                    return ((double)(i + 1), m_Array[i]);
                }
            }
        }
        else
        {
            if (m_KeyIndex is not null && m_KeyIndex.TryGetValue(key, out int index))
            {
                hashStart = index + 1;
            }
            else if (key is not double)
            {
                throw new LuaException("invalid key to 'next'");
            }

            // A number that is unknown was the end of the array part and has been removed during the walk.
        }

        if (hashStart == 0)
        {
            // Fixed order for this walk. Removing entries meanwhile is allowed, as in Lua.
            m_KeyOrder = [.. m_Hash.Keys];
            m_KeyIndex = new Dictionary<object, int>(m_KeyOrder.Count);
            for (int i = 0; i < m_KeyOrder.Count; i++)
            {
                m_KeyIndex[m_KeyOrder[i]] = i;
            }
        }

        for (int i = hashStart; i < m_KeyOrder!.Count; i++)
        {
            if (m_Hash.TryGetValue(m_KeyOrder[i], out object? value))
            {
                return (m_KeyOrder[i], value);
            }
        }

        // The order stays: another walk through the same table may still be on its way, for example a loop around this one.
        return null;
    }

    private void Set(object? key, object? value)
    {
        if (key is null || (key is double number && double.IsNaN(number)))
        {
            throw new LuaException(key is null ? "table index is nil" : "table index is NaN");
        }

        if (key is double position && position >= 1 && position <= m_Array.Count + 1 && position == Math.Floor(position))
        {
            int index = (int)position - 1;
            if (index < m_Array.Count)
            {
                Charge(SizeOf(value) - SizeOf(m_Array[index]));
                m_Array[index] = value;
                while (m_Array.Count > 0 && m_Array[^1] is null)
                {
                    m_Array.RemoveAt(m_Array.Count - 1);
                    Charge(-SizeOf(null));
                }

                return;
            }

            if (value is null)
            {
                RemoveFromHash(key);
                return;
            }

            Charge(SizeOf(value));
            m_Array.Add(value);
            RemoveFromHash(key);
            MoveFromHash();
            return;
        }

        if (value is null)
        {
            RemoveFromHash(key);
            return;
        }

        if (m_Hash.TryGetValue(key, out object? old))
        {
            Charge(SizeOf(value) - SizeOf(old));
        }
        else
        {
            Charge(EntryBytes + SizeOf(key) + SizeOf(value));
        }

        m_Hash[key] = value;
    }

    private void RemoveFromHash(object key)
    {
        if (m_Hash.Remove(key, out object? old))
        {
            Charge(-(EntryBytes + SizeOf(key) + SizeOf(old)));
        }
    }

    private void MoveFromHash()
    {
        while (m_Hash.Count > 0 && m_Hash.TryGetValue((double)(m_Array.Count + 1), out object? next))
        {
            m_Hash.Remove((double)(m_Array.Count + 1));
            m_Array.Add(next);
        }
    }

    private void Charge(long bytes)
    {
        m_Bytes += bytes;
        m_Memory?.Charge(bytes);
    }

    private static long SizeOf(object? value) => value switch
    {
        null => 8,
        string text => 40 + (text.Length * 2L),
        _ => 32,
    };

    private static void MergeSort(object?[] items, object?[] buffer, int start, int end, Comparison<object?> comparison)
    {
        if (end - start < 2)
        {
            return;
        }

        int middle = (start + end) / 2;
        MergeSort(items, buffer, start, middle, comparison);
        MergeSort(items, buffer, middle, end, comparison);
        int left = start;
        int right = middle;
        for (int i = start; i < end; i++)
        {
            bool takeLeft = right >= end || (left < middle && comparison(items[right], items[left]) >= 0);
            buffer[i] = takeLeft ? items[left++] : items[right++];
        }

        Array.Copy(buffer, start, items, start, end - start);
    }
}

/// <summary>Counts the memory held by the tables and texts of one mod.</summary>
public sealed class LuaMemory(long limit)
{
    private long m_Used;

    public long Used => Interlocked.Read(ref m_Used);

    public void Charge(long bytes)
    {
        if (Interlocked.Add(ref m_Used, bytes) <= limit || bytes <= 0)
        {
            return;
        }

        // Perhaps most of it is garbage already.
        GC.Collect();
        GC.WaitForPendingFinalizers();
        if (Used > limit)
        {
            throw new LuaLimitException($"the script uses more than {limit / 1048576} MiB of memory");
        }
    }

    public void Release(long bytes) => Interlocked.Add(ref m_Used, -bytes);
}

/// <summary>Conversions between Lua values and text.</summary>
public static class LuaConvert
{
    public static bool IsTrue(object? value) => value is not (null or false);

    public static string TypeName(object? value) => value switch
    {
        null => "nil",
        bool => "boolean",
        double => "number",
        string => "string",
        LuaTable => "table",
        _ => "function",
    };

    public static string NumberToText(double number)
    {
        if (double.IsNaN(number))
        {
            return "nan";
        }

        if (double.IsInfinity(number))
        {
            return number > 0 ? "inf" : "-inf";
        }

        return number == Math.Floor(number) && Math.Abs(number) < 1e15
            ? ((long)number).ToString(CultureInfo.InvariantCulture)
            : number.ToString("G14", CultureInfo.InvariantCulture).Replace("E+", "e+").Replace("E-", "e-");
    }

    public static double? ToNumber(object? value)
    {
        if (value is double number)
        {
            return number;
        }

        if (value is not string text)
        {
            return null;
        }

        text = text.Trim();
        bool negative = text.StartsWith('-');
        string digits = negative ? text[1..] : text;
        if (digits.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
        {
            return ulong.TryParse(digits.AsSpan(2), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out ulong hex)
                ? negative ? -(double)hex : hex
                : null;
        }

        const NumberStyles Styles = NumberStyles.AllowDecimalPoint | NumberStyles.AllowExponent | NumberStyles.AllowLeadingSign;
        // .NET would also accept "Infinity" and "NaN" here.
        bool plain = digits.Length > 0 && (char.IsAsciiDigit(digits[0]) || digits[0] == '.');
        return plain && double.TryParse(text, Styles, CultureInfo.InvariantCulture, out double result) ? result : null;
    }
}
