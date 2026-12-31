using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace SubnetZero.Tests;

public static class LocaTests
{
    [Test]
    public static void AllLanguagesAreCompleteAndEveryUsedKeyExists()
    {
        string game = FindGameFolder();
        Dictionary<string, string> english = Load(game, "en");
        Dictionary<string, string> german = Load(game, "de");
        Check.That(english.Keys.Order().SequenceEqual(german.Keys.Order()), $"different keys: {string.Join(", ", english.Keys.Except(german.Keys).Union(german.Keys.Except(english.Keys)))}");
        foreach (string key in english.Keys)
        {
            Check.That(Placeholders(english[key]).SetEquals(Placeholders(german[key])), $"different placeholders in {key}");
        }

        // The server sends keys as well, for example why something cannot be bought.
        string code = string.Join('\n', Directory.GetFiles(game, "*.cs").Concat(Directory.GetFiles(Path.Combine(game, "..", "Net"), "*.cs")).Select(File.ReadAllText));
        HashSet<string> used = Regex.Matches(code, "\"([a-z]+\\.[a-z_]+)\"").Select(match => match.Groups[1].Value)
            .Concat(Core.CommonRules.All.SelectMany(rule => rule.Choices.Prepend(rule.NameKey))).Concat(Core.KeyBindings.All.Select(key => key.NameKey))
            .Concat(Core.GraphicsParts.Groups.Select(group => group.NameKey)).Concat(Core.GraphicsParts.All.SelectMany(part => part.Names.Prepend(part.NameKey))).ToHashSet();
        // Explanations are looked up by the key of the entry they belong to.
        used.UnionWith(english.Keys.Where(key => key.EndsWith("_help", StringComparison.Ordinal) && used.Contains(key[..^5])));
        string[] unexplained = [.. Core.CommonRules.All.Select(rule => rule.NameKey).Concat(Core.KeyBindings.All.Select(key => key.NameKey)).Concat(Core.GraphicsParts.All.Select(part => part.NameKey)).Where(key => !english.ContainsKey($"{key}_help"))];
        Check.That(unexplained.Length == 0, $"rules, keys or settings without an explanation: {string.Join(", ", unexplained)}");
        Check.That(used.All(english.ContainsKey), $"missing texts: {string.Join(", ", used.Where(key => !english.ContainsKey(key)))}");
        Check.That(english.Keys.All(used.Contains), $"unused texts: {string.Join(", ", english.Keys.Where(key => !used.Contains(key)))}");
    }

    [Test]
    public static void NoCodeAsksTheSystemForACulture()
    {
        // The packages have none (InvariantGlobalization). It works when started from the repository and fails in the finished game. Loca.Numbers knows how numbers are written.
        string source = Path.Combine(FindGameFolder(), "..");
        string[] asking = [.. Directory.GetFiles(source, "*.cs", SearchOption.AllDirectories).Where(file => !file.Contains("/obj/") && !file.Contains("\\obj\\") && Regex.IsMatch(File.ReadAllText(file), @"GetCultureInfo\(|new CultureInfo\(|CreateSpecificCulture\("))];
        Check.That(asking.Length == 0, $"asks for a culture by its name: {string.Join(", ", asking.Select(Path.GetFileName))}");
    }

    [Test]
    public static void TheBaseGameHasTextsInAllLanguages()
    {
        ModApi.ModContent content = TestMatch.BaseContent;
        IEnumerable<string> keys = content.Weapons.All.Select(weapon => weapon.NameKey)
            .Concat(content.Maps.Values.SelectMany(map => new[] { map.NameKey, $"{map.NameKey}.description" })).Concat(content.Modes.Values.Select(mode => mode.NameKey))
            .Concat(content.Characters.Select(character => character.NameKey)).Concat(content.Skins.Select(skin => skin.NameKey))
            .Concat(content.Mods.Select(mod => mod.NameKey)).Concat(content.Items.Select(item => item.NameKey))
            .Concat(content.Presets.Select(preset => preset.NameKey)).Concat(content.Decor.Select(decor => decor.NameKey))
            .Concat(content.Modes.Values.SelectMany(mode => mode.Settings).SelectMany(setting => new[] { setting.NameKey, $"{setting.NameKey}_help" }));
        foreach (string key in keys)
        {
            Check.That(content.HasText("de", key) && content.HasText("en", key), $"missing text: {key}");
        }
    }

    [Test]
    public static void ScriptsOfTheBaseGameOnlyUseExistingTexts()
    {
        ModApi.ModContent content = TestMatch.BaseContent;
        foreach (string file in Directory.GetFiles(Path.Combine(TestMatch.ModsFolder, "base"), "*.lua", SearchOption.AllDirectories))
        {
            foreach (Match match in Regex.Matches(File.ReadAllText(file), "\"((?:tactical|radio|shop|vote|hill|flag|waves|duel)\\.[a-z_]*[a-z])\""))
            {
                Check.That(content.HasText("de", match.Groups[1].Value) && content.HasText("en", match.Groups[1].Value), $"{Path.GetFileName(file)}: {match.Value}");
            }
        }
    }

    private static HashSet<string> Placeholders(string text) => Regex.Matches(text, "\\{\\d\\}").Select(match => match.Value).ToHashSet();

    private static Dictionary<string, string> Load(string folder, string language) =>
        JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(Path.Combine(folder, "loca", $"{language}.json")))!;

    private static string FindGameFolder()
    {
        for (DirectoryInfo? folder = new(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            string candidate = Path.Combine(folder.FullName, "src", "Game");
            if (Directory.Exists(candidate))
            {
                return candidate;
            }
        }

        throw new DirectoryNotFoundException("src/Game not found");
    }
}
