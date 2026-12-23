using System.Collections.Generic;
using System.Text.Json;
using Godot;

namespace SubnetZero.Game;

/// <summary>All visible texts. Code only knows keys, the texts are in loca/*.json.</summary>
public static class Loca
{
    public static readonly string[] Languages = ["de", "en"];

    private static Dictionary<string, string> m_Texts = [];
    private static Dictionary<string, string> m_Fallback = [];

    public static string Language { get; private set; } = "en";

    public static void SetLanguage(string language)
    {
        Language = System.Array.IndexOf(Languages, language) >= 0 ? language : "en";
        m_Fallback = Load("en");
        m_Texts = Load(Language);
    }

    public static string Text(string key, params object[] values)
    {
        string text = m_Texts.GetValueOrDefault(key) ?? m_Fallback.GetValueOrDefault(key) ?? key;
        return values.Length == 0 ? text : string.Format(text, values);
    }

    private static Dictionary<string, string> Load(string language)
    {
        string json = FileAccess.GetFileAsString($"res://loca/{language}.json");
        return JsonSerializer.Deserialize<Dictionary<string, string>>(json) ?? [];
    }
}
