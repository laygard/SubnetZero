using System;
using System.Globalization;
using System.Linq;
using System.Text;

namespace SubnetZero.ModApi.Lua;

/// <summary>
/// The harmless part of the Lua standard library. Deliberately missing: io, os, debug, package, require,
/// load, dofile and coroutines.
/// </summary>
internal static class LuaLibrary
{
    private static readonly object?[] m_Nothing = [];

    public static void Install(LuaState state, Action<string> print)
    {
        InstallBasics(state, print);
        InstallMath(state);
        InstallTable(state);
        InstallString(state);
    }

    public static void Register(LuaTable table, string name, LuaCallback callback) => table[name] = new LuaFunction(name, callback);

    private static void InstallBasics(LuaState state, Action<string> print)
    {
        LuaTable globals = state.Globals;
        globals["_G"] = globals;
        globals["_VERSION"] = "Lua 5.2 (SubnetZero)";
        Register(globals, "print", arguments =>
        {
            string line = string.Join('\t', arguments.Select(state.ToText));
            print(state.CheckText(line.Length, () => line));
            return m_Nothing;
        });
        Register(globals, "type", arguments => arguments.Length > 0
            ? [LuaConvert.TypeName(arguments[0])] : throw state.Error("bad argument #1 to 'type' (value expected)"));
        Register(globals, "tostring", arguments => [state.ToText(At(arguments, 0))]);
        Register(globals, "tonumber", arguments => [ToNumber(state, arguments)]);
        Register(globals, "assert", arguments =>
        {
            if (LuaConvert.IsTrue(At(arguments, 0)))
            {
                return arguments;
            }

            object? message = arguments.Length > 1 ? arguments[1] : "assertion failed!";
            throw new LuaException(message, state.ToText(message));
        });
        Register(globals, "error", arguments =>
        {
            object? value = At(arguments, 0);
            // As in Lua: position is added to texts unless level 0 is given.
            if (value is string text && Optional(state, arguments, 1, 1) != 0)
            {
                value = state.Error(text).Message;
            }

            throw new LuaException(value, state.ToText(value));
        });
        Register(globals, "pcall", arguments =>
        {
            try
            {
                return [true, .. state.Call(At(arguments, 0), arguments.Length > 1 ? arguments[1..] : m_Nothing)];
            }
            catch (LuaException exception)
            {
                return [false, exception.Value];
            }
        });
        Register(globals, "next", arguments =>
            Table(state, arguments, 0, "next").Next(At(arguments, 1)) is (object key, var value) ? [key, value] : [null]);
        LuaFunction next = (LuaFunction)globals["next"]!;
        Register(globals, "pairs", arguments => [next, Table(state, arguments, 0, "pairs"), null]);
        var step = new LuaFunction("ipairs", arguments =>
        {
            double index = (double)arguments[1]! + 1;
            object? value = state.Index(arguments[0], index);
            return value is null ? [null] : [index, value];
        });
        Register(globals, "ipairs", arguments => [step, Table(state, arguments, 0, "ipairs"), 0.0]);
        Register(globals, "rawget", arguments => [Table(state, arguments, 0, "rawget")[At(arguments, 1)]]);
        Register(globals, "rawset", arguments =>
        {
            Table(state, arguments, 0, "rawset")[At(arguments, 1)] = At(arguments, 2);
            return [arguments[0]];
        });
        Register(globals, "rawequal", arguments => [Equals(At(arguments, 0), At(arguments, 1))]);
        Register(globals, "select", arguments =>
        {
            if (At(arguments, 0) is "#")
            {
                return [(double)(arguments.Length - 1)];
            }

            int index = Integer(state, arguments, 0, "select");
            index = index < 0 ? arguments.Length + index : index;
            return index < 1 ? throw state.Error("bad argument #1 to 'select' (index out of range)")
                : index >= arguments.Length ? m_Nothing : arguments[index..];
        });
        Register(globals, "getmetatable", arguments =>
        {
            LuaTable? meta = (At(arguments, 0) as LuaTable)?.Metatable;
            return [meta?["__metatable"] ?? meta];
        });
        Register(globals, "setmetatable", arguments =>
        {
            LuaTable table = Table(state, arguments, 0, "setmetatable");
            if (table.Metatable?["__metatable"] is not null)
            {
                throw state.Error("cannot change a protected metatable");
            }

            table.Metatable = At(arguments, 1) is null ? null : Table(state, arguments, 1, "setmetatable");
            return [table];
        });
    }

    private static object? ToNumber(LuaState state, object?[] arguments)
    {
        if (arguments.Length < 2 || arguments[1] is null)
        {
            return LuaConvert.ToNumber(At(arguments, 0));
        }

        int radix = Integer(state, arguments, 1, "tonumber");
        string digits = Text(state, arguments, 0, "tonumber").Trim().ToLowerInvariant();
        bool negative = digits.StartsWith('-');
        double result = 0;
        foreach (char digit in negative ? digits[1..] : digits)
        {
            int value = char.IsAsciiDigit(digit) ? digit - '0' : char.IsAsciiLetterLower(digit) ? digit - 'a' + 10 : 99;
            if (value >= radix)
            {
                return null;
            }

            result = (result * radix) + value;
        }

        return digits.Length == 0 ? null : negative ? -result : result;
    }

    private static void InstallMath(LuaState state)
    {
        LuaTable math = state.NewTable();
        state.Globals["math"] = math;
        math["pi"] = Math.PI;
        math["huge"] = double.PositiveInfinity;
        void Simple(string name, Func<double, double> function) =>
            Register(math, name, arguments => [function(Number(state, arguments, 0, name))]);
        Simple("abs", Math.Abs);
        Simple("ceil", Math.Ceiling);
        Simple("floor", Math.Floor);
        Simple("sqrt", Math.Sqrt);
        Simple("sin", Math.Sin);
        Simple("cos", Math.Cos);
        Simple("tan", Math.Tan);
        Simple("asin", Math.Asin);
        Simple("acos", Math.Acos);
        Simple("exp", Math.Exp);
        Simple("deg", value => value * 180 / Math.PI);
        Simple("rad", value => value * Math.PI / 180);
        Register(math, "atan", arguments => [Math.Atan2(Number(state, arguments, 0, "atan"), Optional(state, arguments, 1, 1))]);
        Register(math, "atan2", arguments => [Math.Atan2(Number(state, arguments, 0, "atan2"), Number(state, arguments, 1, "atan2"))]);
        Register(math, "log", arguments => [arguments.Length > 1
            ? Math.Log(Number(state, arguments, 0, "log")) / Math.Log(Number(state, arguments, 1, "log")) : Math.Log(Number(state, arguments, 0, "log"))]);
        Register(math, "pow", arguments => [Math.Pow(Number(state, arguments, 0, "pow"), Number(state, arguments, 1, "pow"))]);
        Register(math, "fmod", arguments => [Number(state, arguments, 0, "fmod") % Number(state, arguments, 1, "fmod")]);
        Register(math, "modf", arguments =>
        {
            double value = Number(state, arguments, 0, "modf");
            double whole = Math.Truncate(value);
            return [whole, double.IsInfinity(value) ? 0.0 : value - whole];
        });
        Register(math, "min", arguments => [arguments.Select((_, i) => Number(state, arguments, i, "min")).DefaultIfEmpty(Number(state, arguments, 0, "min")).Min()]);
        Register(math, "max", arguments => [arguments.Select((_, i) => Number(state, arguments, i, "max")).DefaultIfEmpty(Number(state, arguments, 0, "max")).Max()]);
        var random = new Random();
        Register(math, "random", arguments =>
        {
            if (arguments.Length == 0)
            {
                return [random.NextDouble()];
            }

            double low = arguments.Length > 1 ? Number(state, arguments, 0, "random") : 1;
            double high = Number(state, arguments, arguments.Length > 1 ? 1 : 0, "random");
            return high < low ? throw state.Error("bad argument to 'random' (interval is empty)")
                : [Math.Floor(low + (random.NextDouble() * (high - low + 1)))];
        });
        Register(math, "randomseed", arguments =>
        {
            random = new Random((int)(long)Math.Clamp(Number(state, arguments, 0, "randomseed"), int.MinValue, int.MaxValue));
            return m_Nothing;
        });
    }

    private static void InstallTable(LuaState state)
    {
        LuaTable library = state.NewTable();
        state.Globals["table"] = library;
        Register(library, "insert", arguments =>
        {
            LuaTable table = Table(state, arguments, 0, "insert");
            state.Step(1 + (table.Length / 64));
            if (arguments.Length < 3)
            {
                table.Add(At(arguments, 1));
                return m_Nothing;
            }

            int position = Integer(state, arguments, 1, "insert");
            if (position < 1 || position > table.Length + 1)
            {
                throw state.Error("bad argument #2 to 'insert' (position out of bounds)");
            }

            table.Insert(position, arguments[2]);
            return m_Nothing;
        });
        Register(library, "remove", arguments =>
        {
            LuaTable table = Table(state, arguments, 0, "remove");
            state.Step(1 + (table.Length / 64));
            int position = arguments.Length > 1 ? Integer(state, arguments, 1, "remove") : table.Length;
            return position < 1 || position > table.Length ? [null] : [table.RemoveAt(position)];
        });
        Register(library, "concat", arguments =>
        {
            LuaTable table = Table(state, arguments, 0, "concat");
            string separator = arguments.Length > 1 && arguments[1] is not null ? Text(state, arguments, 1, "concat") : "";
            int first = (int)Optional(state, arguments, 2, 1);
            int last = (int)Optional(state, arguments, 3, table.Length);
            var text = new StringBuilder();
            for (int i = first; i <= last; i++)
            {
                object? value = table[(double)i];
                string part = value as string ?? (value is double number ? LuaConvert.NumberToText(number)
                    : throw state.Error($"invalid value (at index {i}) in table for 'concat'"));
                text.Append(part);
                if (i < last)
                {
                    text.Append(separator);
                }

                state.CheckText(text.Length, () => "");
            }

            return [text.ToString()];
        });
        LuaCallback unpack = arguments =>
        {
            LuaTable table = Table(state, arguments, 0, "unpack");
            int first = (int)Optional(state, arguments, 1, 1);
            int last = (int)Optional(state, arguments, 2, table.Length);
            if ((long)last - first >= 8000)
            {
                throw state.Error("too many results to unpack");
            }

            state.Step(Math.Max(1, last - first));
            return last < first ? m_Nothing : Enumerable.Range(first, last - first + 1).Select(i => table[(double)i]).ToArray();
        };
        Register(library, "unpack", unpack);
        Register(state.Globals, "unpack", unpack);
        Register(library, "pack", arguments =>
        {
            LuaTable table = state.NewTable();
            for (int i = 0; i < arguments.Length; i++)
            {
                table[(double)(i + 1)] = arguments[i];
            }

            table["n"] = (double)arguments.Length;
            return [table];
        });
        Register(library, "sort", arguments =>
        {
            LuaTable table = Table(state, arguments, 0, "sort");
            object? compare = At(arguments, 1);
            table.Sort((a, b) =>
            {
                state.Step();
                bool less = compare is null ? state.IsLess(a, b, false) : LuaConvert.IsTrue(LuaState.First(state.Call(compare, [a, b])));
                return less ? -1 : 0;
            });
            return m_Nothing;
        });
    }

    private static void InstallString(LuaState state)
    {
        LuaTable library = state.NewTable();
        state.Globals["string"] = library;
        Register(library, "len", arguments => [(double)Text(state, arguments, 0, "len").Length]);
        Register(library, "upper", arguments => [Changed(state, arguments, "upper", text => text.ToUpperInvariant())]);
        Register(library, "lower", arguments => [Changed(state, arguments, "lower", text => text.ToLowerInvariant())]);
        Register(library, "reverse", arguments => [Changed(state, arguments, "reverse", text => new string(text.Reverse().ToArray()))]);
        Register(library, "sub", arguments =>
        {
            string text = Text(state, arguments, 0, "sub");
            (int start, int end) = Range(text.Length, Optional(state, arguments, 1, 1), Optional(state, arguments, 2, -1));
            return [start > end ? "" : state.CheckText(end - start + 1, () => text[(start - 1)..end])];
        });
        Register(library, "rep", arguments =>
        {
            string text = Text(state, arguments, 0, "rep");
            double count = Math.Max(0, Math.Floor(Number(state, arguments, 1, "rep")));
            string separator = arguments.Length > 2 ? Text(state, arguments, 2, "rep") : "";
            double length = (text.Length + separator.Length) * count;
            return [state.CheckText(length > long.MaxValue / 2.0 ? long.MaxValue : (long)length, () =>
                separator.Length == 0 ? new StringBuilder().Insert(0, text, (int)count).ToString() : string.Join(separator, Enumerable.Repeat(text, (int)count)))];
        });
        Register(library, "byte", arguments =>
        {
            string text = Text(state, arguments, 0, "byte");
            double first = Optional(state, arguments, 1, 1);
            (int start, int end) = Range(text.Length, first, Optional(state, arguments, 2, first));
            state.Step(Math.Max(1, end - start));
            return start > end ? m_Nothing : end - start >= 8000 ? throw state.Error("string slice too long")
                : text[(start - 1)..end].Select(letter => (object?)(double)letter).ToArray();
        });
        Register(library, "char", arguments => [new string(arguments.Select((_, i) =>
            Integer(state, arguments, i, "char") is >= 0 and <= 0xFFFF and int code ? (char)code : throw state.Error("bad argument to 'char' (value out of range)")).ToArray())]);
        Register(library, "format", arguments => [Format(state, arguments)]);
        LuaPatterns.Install(state, library);
    }

    private static string Changed(LuaState state, object?[] arguments, string name, Func<string, string> change)
    {
        string text = Text(state, arguments, 0, name);
        return state.CheckText(text.Length, () => change(text));
    }

    /// <summary>Lua counts from 1 and allows negative positions from the end.</summary>
    internal static (int Start, int End) Range(int length, double start, double end)
    {
        start = start < 0 ? Math.Max(length + start + 1, 1) : Math.Max(start, 1);
        end = end < 0 ? length + end + 1 : Math.Min(end, length);
        return ((int)Math.Min(start, length + 1.0), (int)Math.Max(end, 0));
    }

    private static string Format(LuaState state, object?[] arguments)
    {
        string format = Text(state, arguments, 0, "format");
        var result = new StringBuilder();
        int next = 1;
        for (int i = 0; i < format.Length; i++)
        {
            state.Step();
            if (format[i] != '%')
            {
                result.Append(format[i]);
                continue;
            }

            if (++i >= format.Length)
            {
                throw state.Error("invalid option '%' to 'format'");
            }

            if (format[i] == '%')
            {
                result.Append('%');
                continue;
            }

            int start = i;
            while (i < format.Length && "-+ #0".Contains(format[i]))
            {
                i++;
            }

            string flags = format[start..i];
            int width = ReadSmallNumber(format, ref i) ?? 0;
            int? precision = null;
            if (i < format.Length && format[i] == '.')
            {
                i++;
                precision = ReadSmallNumber(format, ref i) ?? 0;
            }

            if (i >= format.Length || width > 99 || precision > 99)
            {
                throw state.Error("invalid conversion to 'format'");
            }

            string text = FormatValue(state, format[i], flags, precision, arguments, next++);
            bool zeros = flags.Contains('0') && !flags.Contains('-') && format[i] is not ('s' or 'q' or 'c');
            if (zeros && text.Length < width)
            {
                int sign = text.Length > 0 && text[0] is '-' or '+' or ' ' ? 1 : 0;
                text = text[..sign] + new string('0', width - text.Length) + text[sign..];
            }

            result.Append(flags.Contains('-') ? text.PadRight(width) : text.PadLeft(width));
            state.CheckText(result.Length, () => "");
        }

        return result.ToString();
    }

    private static string FormatValue(LuaState state, char conversion, string flags, int? precision, object?[] arguments, int index)
    {
        CultureInfo culture = CultureInfo.InvariantCulture;
        if (conversion == 's')
        {
            string text = state.ToText(index < arguments.Length ? arguments[index] : throw state.Error($"bad argument #{index + 1} to 'format' (no value)"));
            return precision is int maximum && maximum < text.Length ? text[..maximum] : text;
        }

        if (conversion == 'q')
        {
            return $"\"{Text(state, arguments, index, "format").Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n")}\"";
        }

        double number = Number(state, arguments, index, "format");
        string value = conversion switch
        {
            'd' or 'i' => Math.Clamp(Math.Truncate(number), long.MinValue, long.MaxValue).ToString("F0", culture),
            'u' => Math.Max(0, Math.Truncate(number)).ToString("F0", culture),
            'c' => ((char)(ushort)Math.Clamp(number, 0, 65535)).ToString(),
            'x' => ((long)number).ToString("x", culture),
            'X' => ((long)number).ToString("X", culture),
            'f' or 'F' => number.ToString($"F{precision ?? 6}", culture),
            'e' or 'E' => FormatExponent(number, precision ?? 6, conversion),
            'g' or 'G' => FormatGeneral(number, precision ?? 6),
            _ => throw state.Error($"invalid option '%{conversion}' to 'format'"),
        };
        return number >= 0 && conversion is not ('c' or 'x' or 'X' or 'u')
            ? flags.Contains('+') ? $"+{value}" : flags.Contains(' ') ? $" {value}" : value
            : value;
    }

    private static string FormatExponent(double number, int precision, char conversion)
    {
        string zeros = precision > 0 ? $".{new string('0', precision)}" : "";
        return number.ToString($"0{zeros}{conversion}+00", CultureInfo.InvariantCulture);
    }

    private static string FormatGeneral(double number, int precision)
    {
        precision = Math.Max(precision, 1);
        if (number == 0 || !double.IsFinite(number))
        {
            return LuaConvert.NumberToText(number);
        }

        int exponent = (int)Math.Floor(Math.Log10(Math.Abs(number)));
        if (exponent < -4 || exponent >= precision)
        {
            string digits = precision > 1 ? $".{new string('#', precision - 1)}" : "";
            return number.ToString($"0{digits}e+00", CultureInfo.InvariantCulture);
        }

        string text = number.ToString($"F{Math.Max(precision - 1 - exponent, 0)}", CultureInfo.InvariantCulture);
        return text.Contains('.') ? text.TrimEnd('0').TrimEnd('.') : text;
    }

    private static int? ReadSmallNumber(string text, ref int position)
    {
        int start = position;
        while (position < text.Length && position - start < 3 && char.IsAsciiDigit(text[position]))
        {
            position++;
        }

        return position > start ? int.Parse(text.AsSpan(start, position - start), CultureInfo.InvariantCulture) : null;
    }

    // ---------- Arguments ----------

    internal static object? At(object?[] arguments, int index) => index < arguments.Length ? arguments[index] : null;

    internal static LuaTable Table(LuaState state, object?[] arguments, int index, string function) =>
        At(arguments, index) as LuaTable ?? throw Bad(state, arguments, index, function, "table");

    internal static string Text(LuaState state, object?[] arguments, int index, string function) => At(arguments, index) switch
    {
        string text => text,
        double number => LuaConvert.NumberToText(number),
        _ => throw Bad(state, arguments, index, function, "string"),
    };

    internal static double Number(LuaState state, object?[] arguments, int index, string function) =>
        LuaConvert.ToNumber(At(arguments, index)) ?? throw Bad(state, arguments, index, function, "number");

    internal static int Integer(LuaState state, object?[] arguments, int index, string function)
    {
        double number = Number(state, arguments, index, function);
        return double.IsNaN(number) ? throw Bad(state, arguments, index, function, "number")
            : (int)Math.Clamp(Math.Floor(number), int.MinValue, int.MaxValue);
    }

    internal static double Optional(LuaState state, object?[] arguments, int index, double fallback)
    {
        double value = At(arguments, index) is null ? fallback : Number(state, arguments, index, "function");
        return double.IsNaN(value) ? 0 : Math.Clamp(Math.Floor(value), int.MinValue, int.MaxValue);
    }

    private static LuaException Bad(LuaState state, object?[] arguments, int index, string function, string expected) =>
        state.Error($"bad argument #{index + 1} to '{function}' ({expected} expected, got {(index < arguments.Length ? LuaConvert.TypeName(arguments[index]) : "no value")})");
}
