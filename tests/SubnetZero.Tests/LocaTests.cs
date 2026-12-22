using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using SubnetZero.Core;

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

        string code = string.Join('\n', Directory.GetFiles(game, "*.cs").Select(File.ReadAllText));
        HashSet<string> used = Regex.Matches(code, "\"([a-z]+\\.[a-z_]+)\"").Select(match => match.Groups[1].Value).ToHashSet();
        // These keys are not written in the code but follow from data.
        used.UnionWith(WeaponCatalog.BuiltIn.All.Select(weapon => weapon.NameKey));
        used.UnionWith(GameMap.BuiltInIds.Select(id => $"map.{id}"));
        used.UnionWith(GameModes.All.Select(id => $"mode.{id}"));
        Check.That(used.All(english.ContainsKey), $"missing texts: {string.Join(", ", used.Where(key => !english.ContainsKey(key)))}");
        Check.That(english.Keys.All(used.Contains), $"unused texts: {string.Join(", ", english.Keys.Where(key => !used.Contains(key)))}");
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
