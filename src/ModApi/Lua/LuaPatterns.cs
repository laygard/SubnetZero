using System;
using System.Collections.Generic;
using System.Text;

namespace SubnetZero.ModApi.Lua;

/// <summary>Lua patterns for find, match, gmatch and gsub. Every comparison counts as a step, so no pattern can hang the server.</summary>
internal sealed class LuaPatterns
{
    private const int MaxCaptures = 32;
    private const int MaxDepth = 150;
    private const int PositionCapture = -2;
    private const int OpenCapture = -1;

    private readonly LuaState m_State;
    private readonly string m_Text;
    private readonly string m_Pattern;
    private readonly (int Start, int Length)[] m_Captures = new (int, int)[MaxCaptures];
    private int m_Level;
    private int m_Depth;

    private LuaPatterns(LuaState state, string text, string pattern)
    {
        m_State = state;
        m_Text = text;
        m_Pattern = pattern;
    }

    public static void Install(LuaState state, LuaTable library)
    {
        LuaLibrary.Register(library, "find", arguments => Find(state, arguments, "find", positions: true));
        LuaLibrary.Register(library, "match", arguments => Find(state, arguments, "match", positions: false));
        LuaLibrary.Register(library, "gmatch", arguments =>
        {
            string text = LuaLibrary.Text(state, arguments, 0, "gmatch");
            string pattern = LuaLibrary.Text(state, arguments, 1, "gmatch");
            int position = 0;
            return [new LuaFunction("gmatch", _ =>
            {
                for (; position <= text.Length; position++)
                {
                    var matcher = new LuaPatterns(state, text, pattern);
                    int end = matcher.Match(position, 0);
                    if (end >= 0)
                    {
                        int start = position;
                        position = end == start ? end + 1 : end;
                        return matcher.Results(start, end, wholeIfNone: true);
                    }
                }

                return [null];
            })];
        });
        LuaLibrary.Register(library, "gsub", arguments => Replace(state, arguments));
    }

    private static object?[] Find(LuaState state, object?[] arguments, string name, bool positions)
    {
        string text = LuaLibrary.Text(state, arguments, 0, name);
        string pattern = LuaLibrary.Text(state, arguments, 1, name);
        double from = LuaLibrary.Optional(state, arguments, 2, 1);
        if (from > text.Length + 1)
        {
            return [null];
        }

        int start = LuaLibrary.Range(text.Length, from, -1).Start - 1;
        if (positions && LuaConvert.IsTrue(LuaLibrary.At(arguments, 3)))
        {
            state.Step(1 + (text.Length / 16));
            int index = text.IndexOf(pattern, start, StringComparison.Ordinal);
            return index < 0 ? [null] : [(double)(index + 1), (double)(index + pattern.Length)];
        }

        bool anchored = pattern.StartsWith('^');
        for (int i = start; i <= text.Length; i++)
        {
            var matcher = new LuaPatterns(state, text, pattern);
            int end = matcher.Match(i, anchored ? 1 : 0);
            if (end >= 0)
            {
                object?[] captures = matcher.Results(i, end, wholeIfNone: !positions);
                return positions ? [(double)(i + 1), (double)end, .. captures] : captures;
            }

            if (anchored)
            {
                break;
            }
        }

        return [null];
    }

    private static object?[] Replace(LuaState state, object?[] arguments)
    {
        string text = LuaLibrary.Text(state, arguments, 0, "gsub");
        string pattern = LuaLibrary.Text(state, arguments, 1, "gsub");
        object? replacement = LuaLibrary.At(arguments, 2);
        double maximum = arguments.Length > 3 ? LuaLibrary.Number(state, arguments, 3, "gsub") : double.MaxValue;
        if (replacement is not (string or double or LuaTable or LuaFunction))
        {
            throw state.Error($"bad argument #3 to 'gsub' (string/function/table expected, got {LuaConvert.TypeName(replacement)})");
        }

        bool anchored = pattern.StartsWith('^');
        var result = new StringBuilder();
        int position = 0;
        int count = 0;
        while (count < maximum)
        {
            var matcher = new LuaPatterns(state, text, pattern);
            int end = matcher.Match(position, anchored ? 1 : 0);
            if (end >= 0)
            {
                count++;
                result.Append(matcher.Substitute(replacement, position, end));
            }

            if (end > position)
            {
                position = end;
            }
            else if (position < text.Length)
            {
                result.Append(text[position++]);
            }
            else
            {
                break;
            }

            state.CheckText(result.Length, () => "");
            if (anchored)
            {
                break;
            }
        }

        if (position < text.Length)
        {
            result.Append(text, position, text.Length - position);
        }

        return [state.CheckText(result.Length, result.ToString), (double)count];
    }

    private string Substitute(object? replacement, int start, int end)
    {
        string whole = m_Text[start..end];
        if (replacement is string or double)
        {
            string template = replacement as string ?? LuaConvert.NumberToText((double)replacement);
            var text = new StringBuilder();
            for (int i = 0; i < template.Length; i++)
            {
                m_State.Step();
                if (template[i] != '%')
                {
                    text.Append(template[i]);
                }
                else if (++i < template.Length && char.IsAsciiDigit(template[i]))
                {
                    text.Append(template[i] == '0' ? whole : m_State.ToText(Capture(template[i] - '1', start, end)));
                    m_State.CheckText(text.Length, () => "");
                }
                else
                {
                    text.Append(i < template.Length && template[i] == '%' ? '%' : throw m_State.Error("invalid use of '%' in replacement string"));
                }
            }

            return text.ToString();
        }

        object? key = Capture(0, start, end);
        object? value = replacement is LuaTable table ? m_State.Index(table, key)
            : LuaState.First(m_State.Call(replacement, Results(start, end, wholeIfNone: true)));
        return value switch
        {
            null or false => whole,
            string or double => m_State.ToText(value),
            _ => throw m_State.Error($"invalid replacement value (a {LuaConvert.TypeName(value)})"),
        };
    }

    private object?[] Results(int start, int end, bool wholeIfNone)
    {
        int count = m_Level == 0 && wholeIfNone ? 1 : m_Level;
        object?[] results = new object?[count];
        for (int i = 0; i < count; i++)
        {
            results[i] = Capture(i, start, end);
        }

        return results;
    }

    private object? Capture(int index, int start, int end)
    {
        if (index >= m_Level)
        {
            return index == 0 ? m_Text[start..end] : throw m_State.Error("invalid capture index");
        }

        (int from, int length) = m_Captures[index];
        return length == PositionCapture ? (double)(from + 1)
            : length == OpenCapture ? throw m_State.Error("unfinished capture") : m_Text.Substring(from, length);
    }

    /// <summary>Returns the end of the match or -1.</summary>
    private int Match(int text, int pattern)
    {
        if (++m_Depth > MaxDepth)
        {
            throw m_State.Error("pattern too complex");
        }

        try
        {
            while (true)
            {
                m_State.Step();
                if (pattern >= m_Pattern.Length)
                {
                    return text;
                }

                switch (m_Pattern[pattern])
                {
                    case '(':
                        bool isPosition = pattern + 1 < m_Pattern.Length && m_Pattern[pattern + 1] == ')';
                        return StartCapture(text, pattern + (isPosition ? 2 : 1), isPosition ? PositionCapture : OpenCapture);
                    case ')':
                        return EndCapture(text, pattern + 1);
                    case '$' when pattern + 1 == m_Pattern.Length:
                        return text == m_Text.Length ? text : -1;
                    case '%' when pattern + 1 < m_Pattern.Length && m_Pattern[pattern + 1] == 'b':
                        text = MatchBalance(text, pattern + 2);
                        if (text < 0)
                        {
                            return -1;
                        }

                        pattern += 4;
                        continue;
                    case '%' when pattern + 1 < m_Pattern.Length && m_Pattern[pattern + 1] == 'f':
                        pattern += 2;
                        int setEnd = ClassEnd(pattern);
                        char before = text == 0 ? '\0' : m_Text[text - 1];
                        char after = text < m_Text.Length ? m_Text[text] : '\0';
                        if (MatchSet(before, pattern, setEnd - 1) || !MatchSet(after, pattern, setEnd - 1))
                        {
                            return -1;
                        }

                        pattern = setEnd;
                        continue;
                    case '%' when pattern + 1 < m_Pattern.Length && char.IsAsciiDigit(m_Pattern[pattern + 1]):
                        string captured = Capture(m_Pattern[pattern + 1] - '1', text, text) as string ?? "";
                        if (string.CompareOrdinal(m_Text, text, captured, 0, captured.Length) != 0)
                        {
                            return -1;
                        }

                        text += captured.Length;
                        pattern += 2;
                        continue;
                }

                int next = ClassEnd(pattern);
                char suffix = next < m_Pattern.Length ? m_Pattern[next] : '\0';
                bool matches = text < m_Text.Length && MatchSingle(m_Text[text], pattern, next);
                switch (suffix)
                {
                    case '?':
                        if (matches)
                        {
                            int result = Match(text + 1, next + 1);
                            if (result >= 0)
                            {
                                return result;
                            }
                        }

                        pattern = next + 1;
                        continue;
                    case '+':
                        return matches ? MatchMany(text + 1, pattern, next) : -1;
                    case '*':
                        return MatchMany(text, pattern, next);
                    case '-':
                        while (true)
                        {
                            int result = Match(text, next + 1);
                            if (result >= 0)
                            {
                                return result;
                            }

                            if (text >= m_Text.Length || !MatchSingle(m_Text[text], pattern, next))
                            {
                                return -1;
                            }

                            text++;
                        }

                    default:
                        if (!matches)
                        {
                            return -1;
                        }

                        text++;
                        pattern = next;
                        continue;
                }
            }
        }
        finally
        {
            m_Depth--;
        }
    }

    private int MatchMany(int text, int pattern, int next)
    {
        int count = 0;
        while (text + count < m_Text.Length && MatchSingle(m_Text[text + count], pattern, next))
        {
            m_State.Step();
            count++;
        }

        for (; count >= 0; count--)
        {
            int result = Match(text + count, next + 1);
            if (result >= 0)
            {
                return result;
            }
        }

        return -1;
    }

    private int StartCapture(int text, int pattern, int kind)
    {
        if (m_Level >= MaxCaptures)
        {
            throw m_State.Error("too many captures");
        }

        m_Captures[m_Level++] = (text, kind);
        int result = Match(text, pattern);
        if (result < 0)
        {
            m_Level--;
        }

        return result;
    }

    private int EndCapture(int text, int pattern)
    {
        int index = m_Level - 1;
        while (index >= 0 && m_Captures[index].Length != OpenCapture)
        {
            index--;
        }

        if (index < 0)
        {
            throw m_State.Error("invalid pattern capture");
        }

        m_Captures[index].Length = text - m_Captures[index].Start;
        int result = Match(text, pattern);
        if (result < 0)
        {
            m_Captures[index].Length = OpenCapture;
        }

        return result;
    }

    private int MatchBalance(int text, int pattern)
    {
        if (pattern + 1 >= m_Pattern.Length)
        {
            throw m_State.Error("missing arguments to '%b'");
        }

        if (text >= m_Text.Length || m_Text[text] != m_Pattern[pattern])
        {
            return -1;
        }

        int level = 1;
        for (int i = text + 1; i < m_Text.Length; i++)
        {
            m_State.Step();
            if (m_Text[i] == m_Pattern[pattern + 1])
            {
                if (--level == 0)
                {
                    return i + 1;
                }
            }
            else if (m_Text[i] == m_Pattern[pattern])
            {
                level++;
            }
        }

        return -1;
    }

    /// <summary>Position after a single character class such as "a", "%d" or "[a-z]".</summary>
    private int ClassEnd(int pattern)
    {
        if (pattern >= m_Pattern.Length)
        {
            throw m_State.Error("malformed pattern (missing '[' after '%f')");
        }

        char first = m_Pattern[pattern++];
        if (first == '%')
        {
            return pattern < m_Pattern.Length ? pattern + 1 : throw m_State.Error("malformed pattern (ends with '%')");
        }

        if (first != '[')
        {
            return pattern;
        }

        if (pattern < m_Pattern.Length && m_Pattern[pattern] == '^')
        {
            pattern++;
        }

        do
        {
            if (pattern >= m_Pattern.Length)
            {
                throw m_State.Error("malformed pattern (missing ']')");
            }

            if (m_Pattern[pattern++] == '%')
            {
                pattern++;
            }
        }
        while (pattern >= m_Pattern.Length || m_Pattern[pattern] != ']');

        return pattern + 1;
    }

    private bool MatchSingle(char letter, int pattern, int next) => m_Pattern[pattern] switch
    {
        '.' => true,
        '%' => MatchClass(letter, m_Pattern[pattern + 1]),
        '[' => MatchSet(letter, pattern, next - 1),
        char expected => expected == letter,
    };

    private bool MatchSet(char letter, int pattern, int last)
    {
        bool positive = true;
        pattern++;
        if (m_Pattern[pattern] == '^')
        {
            positive = false;
            pattern++;
        }

        for (; pattern < last; pattern++)
        {
            if (m_Pattern[pattern] == '%')
            {
                if (MatchClass(letter, m_Pattern[++pattern]))
                {
                    return positive;
                }
            }
            else if (pattern + 2 < last && m_Pattern[pattern + 1] == '-')
            {
                if (letter >= m_Pattern[pattern] && letter <= m_Pattern[pattern + 2])
                {
                    return positive;
                }

                pattern += 2;
            }
            else if (m_Pattern[pattern] == letter)
            {
                return positive;
            }
        }

        return !positive;
    }

    private static bool MatchClass(char letter, char name)
    {
        bool result;
        switch (char.ToLowerInvariant(name))
        {
            case 'a': result = char.IsAsciiLetter(letter); break;
            case 'd': result = char.IsAsciiDigit(letter); break;
            case 'l': result = char.IsAsciiLetterLower(letter); break;
            case 'u': result = char.IsAsciiLetterUpper(letter); break;
            case 's': result = letter is ' ' or (>= '\t' and <= '\r'); break;
            case 'w': result = char.IsAsciiLetterOrDigit(letter); break;
            case 'x': result = char.IsAsciiHexDigit(letter); break;
            case 'p': result = letter is > ' ' and < (char)127 && !char.IsAsciiLetterOrDigit(letter); break;
            case 'c': result = letter is < ' ' or (char)127; break;
            case 'g': result = letter is > ' ' and < (char)127; break;
            default: return name == letter;
        }

        return char.IsAsciiLetterUpper(name) ? !result : result;
    }
}
