using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace SubnetZero.Tests;

/// <summary>The guide for mods has to know everything that scripts can use. Compares the source code with docs/MODS.md.</summary>
internal static class DocsTests
{
    private static readonly string m_Root = Path.GetDirectoryName(TestMatch.ModsFolder)!;
    private static readonly string m_Guide = File.ReadAllText(Path.Combine(m_Root, "docs", "MODS.md"));
    private static readonly string m_ScriptHost = File.ReadAllText(Path.Combine(m_Root, "src", "ModApi", "ScriptHost.cs"));

    [Test]
    public static void TheGuideForModsNamesEveryFunction()
    {
        // Method and Command are functions of players or objects.
        List<(string Kind, string Name)> functions = Regex.Matches(m_ScriptHost, "\\b(Game|Match|Method|Command)\\(\"([a-z_]+)\"")
            .Select(match => (match.Groups[1].Value, match.Groups[2].Value)).Distinct().ToList();
        foreach (string kind in new[] { "Game", "Match", "Method", "Command" })
        {
            Check.That(functions.Any(function => function.Kind == kind), $"no function found with {kind}, this test needs a new pattern");
        }

        IEnumerable<string> missing = functions.Where(function => !Regex.IsMatch(m_Guide, function.Kind is "Game" or "Match"
            ? $"\\b{function.Kind.ToLowerInvariant()}\\.{function.Name}\\b" : $"\\b{function.Name}[({{]")).Select(function => function.Name);
        Check.That(!missing.Any(), $"not in docs/MODS.md: {string.Join(", ", missing)}");
    }

    [Test]
    public static void TheGuideForModsNamesEveryEventWithItsFields()
    {
        string known = Regex.Match(m_ScriptHost, "m_KnownEvents =\\s*\\[(.*?)\\];", RegexOptions.Singleline).Groups[1].Value;
        HashSet<string> events = Names(known).ToHashSet();
        Check.That(events.Contains("Tick"), "no list of events found, this test needs a new pattern");
        string[] rows = m_Guide.Split('\n').Where(line => line.StartsWith("| `", System.StringComparison.Ordinal)).ToArray();
        string? Row(string name) => rows.FirstOrDefault(row => row.Split('|')[1].Contains($"`{name}`"));
        Check.That(events.All(name => Row(name) is not null), $"not in docs/MODS.md: {string.Join(", ", events.Where(name => Row(name) is null))}");

        string server = string.Join('\n', Directory.GetFiles(Path.Combine(m_Root, "src", "Net"), "*.cs").Select(File.ReadAllText));
        MatchCollection raised = Regex.Matches(server, "m_Scripts\\??\\.Raise(?:Changeable)?\\(([^,;]*)([^;]*);");
        Check.That(raised.Count > 0, "no raised event found, this test needs a new pattern");
        foreach (Match call in raised)
        {
            foreach (string name in Names(call.Groups[1].Value))
            {
                Check.That(events.Contains(name), $"scripts cannot listen to {name}, it is missing in ScriptHost");
                foreach (Match field in Regex.Matches(call.Groups[2].Value, "\\(\"([a-z_]+)\", "))
                {
                    Check.That(Row(name)!.Contains($"`{field.Groups[1].Value}`"), $"docs/MODS.md does not name the field '{field.Groups[1].Value}' of {name}");
                }
            }
        }
    }

    private static IEnumerable<string> Names(string code) => Regex.Matches(code, "\"([A-Z][A-Za-z]+)\"").Select(match => match.Groups[1].Value);
}
