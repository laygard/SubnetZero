using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Godot;
using SubnetZero.Core;
using SubnetZero.ModApi;

namespace SubnetZero.Game;

/// <summary>All visible texts. Code only knows keys, the texts are in loca/*.json of the game and of the mods.</summary>
public static class Loca
{
    public static readonly string[] Languages = ["de", "en"];

    private static Dictionary<string, string> m_Texts = [];
    private static Dictionary<string, string> m_Fallback = [];

    /// <summary>Texts of the active mods. The own texts of the game come first.</summary>
    public static ModContent? Mods { get; set; }

    /// <summary>Finds the name of the key of an action, for texts with {key:name}.</summary>
    public static System.Func<string, string?> KeyName { get; set; } = _ => null;

    public static string Language { get; private set; } = "en";

    public static void SetLanguage(string language)
    {
        Language = System.Array.IndexOf(Languages, language) >= 0 ? language : "en";
        m_Fallback = Load("en");
        m_Texts = Load(Language);
    }

    public static string Text(string key, params object[] values)
    {
        string text = Find(key, values.Length > 0);
        return values.Length == 0 ? text : string.Format(text, values);
    }

    /// <summary>Empty if there is none, for texts that a mod may leave out.</summary>
    public static string Optional(string key) => Text(key) is string text && text != key ? text : "";

    /// <summary>A text in parts, so that the names of keys can be drawn like keys.</summary>
    public static IReadOnlyList<(string Text, bool IsKey)> Parts(string key)
    {
        const char mark = '\u0001';
        string text = KeyBindings.FillIn(m_Texts.GetValueOrDefault(key) ?? m_Fallback.GetValueOrDefault(key) ?? Mods?.Text(Language, key) ?? key, name => $"{mark}{KeyName(name)}{mark}", escape: false);
        return [.. text.Split(mark).Select((part, index) => (part, index % 2 == 1)).Where(part => part.part.Length > 0)];
    }

    /// <summary>How numbers are written. The finished game knows no cultures of the system (InvariantGlobalization), asking for one by its name fails there.</summary>
    public static System.Globalization.NumberFormatInfo Numbers => Language == "de" ? m_GermanNumbers : System.Globalization.NumberFormatInfo.InvariantInfo;

    private static readonly System.Globalization.NumberFormatInfo m_GermanNumbers = new() { NumberDecimalSeparator = ",", NumberGroupSeparator = "." };

    /// <summary>With one digit behind the comma.</summary>
    public static string Decimal(double value) => value.ToString("0.0", Numbers);

    /// <param name="pattern">Whether values are put into the text afterwards.</param>
    private static string Find(string key, bool pattern) =>
        KeyBindings.FillIn(m_Texts.GetValueOrDefault(key) ?? m_Fallback.GetValueOrDefault(key) ?? Mods?.Text(Language, key) ?? key, KeyName, pattern);

    /// <summary>With the separators of the chosen language, not those of the operating system.</summary>
    public static string Number(int value) => value.ToString("N0", new System.Globalization.NumberFormatInfo { NumberGroupSeparator = Text("common.thousands") });

    /// <summary>Text from a script: a key, optionally followed by values, all separated by "|". Values can be keys as well.</summary>
    public static string Message(string message)
    {
        string[] parts = message.Split('|');
        string text = Find(parts[0], parts.Length > 1);
        if (parts.Length == 1)
        {
            return text;
        }

        try
        {
            return string.Format(text, parts.Skip(1).Select(part => (object)Text(part)).ToArray());
        }
        catch (System.FormatException)
        {
            // The text of a mod expects more values than its script sends.
            return text;
        }
    }

    private static Dictionary<string, string> Load(string language)
    {
        string json = FileAccess.GetFileAsString($"res://loca/{language}.json");
        return JsonSerializer.Deserialize<Dictionary<string, string>>(json) ?? [];
    }
}
