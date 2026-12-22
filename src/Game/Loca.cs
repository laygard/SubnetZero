using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Godot;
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

    public static string Language { get; private set; } = "en";

    public static void SetLanguage(string language)
    {
        Language = System.Array.IndexOf(Languages, language) >= 0 ? language : "en";
        m_Fallback = Load("en");
        m_Texts = Load(Language);
    }

    public static string Text(string key, params object[] values)
    {
        string text = m_Texts.GetValueOrDefault(key) ?? m_Fallback.GetValueOrDefault(key) ?? Mods?.Text(Language, key) ?? key;
        return values.Length == 0 ? text : string.Format(text, values);
    }

    /// <summary>With the separators of the chosen language, not those of the operating system.</summary>
    public static string Number(int value) => value.ToString("N0", new System.Globalization.NumberFormatInfo { NumberGroupSeparator = Text("common.thousands") });

    /// <summary>Text from a script: a key, optionally followed by values, all separated by "|". Values can be keys as well.</summary>
    public static string Message(string message)
    {
        string[] parts = message.Split('|');
        string text = Text(parts[0]);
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
