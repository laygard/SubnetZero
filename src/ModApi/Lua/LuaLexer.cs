using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace SubnetZero.ModApi.Lua;

internal enum TokenKind
{
    End,
    Name,
    Text,
    Number,

    /// <summary>Keyword, operator or bracket. The text says which.</summary>
    Symbol,
}

internal readonly record struct Token(TokenKind Kind, string Text, double Number, int Line);

internal static class LuaLexer
{
    private static readonly HashSet<string> m_Keywords =
    [
        "and", "break", "do", "else", "elseif", "end", "false", "for", "function", "goto", "if", "in",
        "local", "nil", "not", "or", "repeat", "return", "then", "true", "until", "while",
    ];

    private static readonly string[] m_Symbols =
    [
        "...", "..", "==", "~=", "<=", ">=", "//", "::", "+", "-", "*", "/", "%", "^", "#", "<", ">", "=",
        "(", ")", "{", "}", "[", "]", ";", ":", ",", ".",
    ];

    public static List<Token> Read(string source, string chunk)
    {
        var tokens = new List<Token>();
        int position = source.StartsWith('#') ? Math.Max(source.IndexOf('\n'), 0) : 0;
        int line = 1;
        while (true)
        {
            SkipSpace(source, chunk, ref position, ref line);
            if (position >= source.Length)
            {
                tokens.Add(new Token(TokenKind.End, "<eof>", 0, line));
                return tokens;
            }

            char current = source[position];
            int start = position;
            int startLine = line;
            if (char.IsAsciiLetter(current) || current == '_')
            {
                while (position < source.Length && (char.IsAsciiLetterOrDigit(source[position]) || source[position] == '_'))
                {
                    position++;
                }

                string word = source[start..position];
                tokens.Add(new Token(m_Keywords.Contains(word) ? TokenKind.Symbol : TokenKind.Name, word, 0, line));
            }
            else if (char.IsAsciiDigit(current) || (current == '.' && position + 1 < source.Length && char.IsAsciiDigit(source[position + 1])))
            {
                tokens.Add(new Token(TokenKind.Number, "", ReadNumber(source, chunk, ref position, line), line));
            }
            else if (current is '"' or '\'')
            {
                tokens.Add(new Token(TokenKind.Text, ReadQuoted(source, chunk, ref position, ref line), 0, startLine));
            }
            else if (current == '[' && LongBracketLevel(source, position) is int level)
            {
                tokens.Add(new Token(TokenKind.Text, ReadLong(source, chunk, level, ref position, ref line), 0, startLine));
            }
            else
            {
                string? symbol = Array.Find(m_Symbols, candidate => string.CompareOrdinal(source, start, candidate, 0, candidate.Length) == 0);
                if (symbol is null)
                {
                    throw Error(chunk, line, $"unexpected symbol near '{current}'");
                }

                position += symbol.Length;
                tokens.Add(new Token(TokenKind.Symbol, symbol, 0, line));
            }
        }
    }

    public static LuaException Error(string chunk, int line, string message) => new($"{chunk}:{line}: {message}");

    private static void SkipSpace(string source, string chunk, ref int position, ref int line)
    {
        while (position < source.Length)
        {
            if (char.IsWhiteSpace(source[position]))
            {
                line += source[position] == '\n' ? 1 : 0;
                position++;
            }
            else if (string.CompareOrdinal(source, position, "--", 0, 2) == 0)
            {
                position += 2;
                if (LongBracketLevel(source, position) is int level)
                {
                    ReadLong(source, chunk, level, ref position, ref line);
                    continue;
                }

                while (position < source.Length && source[position] != '\n')
                {
                    position++;
                }
            }
            else
            {
                return;
            }
        }
    }

    private static double ReadNumber(string source, string chunk, ref int position, int line)
    {
        int start = position;
        bool hex = string.Compare(source, position, "0x", 0, 2, StringComparison.OrdinalIgnoreCase) == 0;
        while (position < source.Length)
        {
            char current = source[position];
            bool sign = current is '+' or '-' && !hex && position > start && source[position - 1] is 'e' or 'E';
            if (!char.IsAsciiLetterOrDigit(current) && current != '.' && !(sign && current is '+' or '-'))
            {
                break;
            }

            // "1..2" is a concatenation, not a number.
            if (current == '.' && position + 1 < source.Length && source[position + 1] == '.')
            {
                break;
            }

            position++;
        }

        string text = source[start..position];
        return LuaConvert.ToNumber(text) ?? throw Error(chunk, line, $"malformed number near '{text}'");
    }

    private static string ReadQuoted(string source, string chunk, ref int position, ref int line)
    {
        char quote = source[position++];
        var text = new StringBuilder();
        while (true)
        {
            if (position >= source.Length || source[position] == '\n')
            {
                throw Error(chunk, line, "unfinished string");
            }

            char current = source[position++];
            if (current == quote)
            {
                return text.ToString();
            }

            if (current != '\\')
            {
                text.Append(current);
                continue;
            }

            if (position >= source.Length)
            {
                throw Error(chunk, line, "unfinished string");
            }

            char escape = source[position++];
            switch (escape)
            {
                case 'n': text.Append('\n'); break;
                case 't': text.Append('\t'); break;
                case 'r': text.Append('\r'); break;
                case 'a': text.Append('\a'); break;
                case 'b': text.Append('\b'); break;
                case 'f': text.Append('\f'); break;
                case 'v': text.Append('\v'); break;
                case '\n':
                    text.Append('\n');
                    line++;
                    break;
                case 'z':
                    while (position < source.Length && char.IsWhiteSpace(source[position]))
                    {
                        line += source[position++] == '\n' ? 1 : 0;
                    }

                    break;
                case 'x':
                    if (position + 2 > source.Length
                        || !byte.TryParse(source.AsSpan(position, 2), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out byte hex))
                    {
                        throw Error(chunk, line, "hexadecimal digit expected");
                    }

                    text.Append((char)hex);
                    position += 2;
                    break;
                case >= '0' and <= '9':
                    int code = escape - '0';
                    for (int i = 0; i < 2 && position < source.Length && char.IsAsciiDigit(source[position]); i++)
                    {
                        code = (code * 10) + source[position++] - '0';
                    }

                    text.Append(code <= 255 ? (char)code : throw Error(chunk, line, "decimal escape too large"));
                    break;
                case '\\' or '"' or '\'':
                    text.Append(escape);
                    break;
                default:
                    throw Error(chunk, line, $"invalid escape sequence '\\{escape}'");
            }
        }
    }

    private static int? LongBracketLevel(string source, int position)
    {
        if (position >= source.Length || source[position] != '[')
        {
            return null;
        }

        int level = 0;
        while (position + 1 + level < source.Length && source[position + 1 + level] == '=')
        {
            level++;
        }

        return position + 1 + level < source.Length && source[position + 1 + level] == '[' ? level : null;
    }

    private static string ReadLong(string source, string chunk, int level, ref int position, ref int line)
    {
        int start = position + level + 2;
        string close = $"]{new string('=', level)}]";
        int end = source.IndexOf(close, start, StringComparison.Ordinal);
        if (end < 0)
        {
            throw Error(chunk, line, "unfinished long string or comment");
        }

        string text = source[start..end];
        foreach (char current in text)
        {
            line += current == '\n' ? 1 : 0;
        }

        position = end + close.Length;
        return text.StartsWith("\r\n", StringComparison.Ordinal) ? text[2..] : text.StartsWith('\n') ? text[1..] : text;
    }
}
