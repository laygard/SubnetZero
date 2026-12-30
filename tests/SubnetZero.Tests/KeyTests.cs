using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using SubnetZero.Core;

namespace SubnetZero.Tests;

/// <summary>Changing keys, keys that are used twice, and the way back to the standard.</summary>
internal static class KeyTests
{
    private static readonly GameKey m_ModKey = new("mod:shop", "mod.shop", KeyGroup.Mods, "B", KeyTimes.Always);

    [Test]
    public static void TheStandardKeysDoNotCollide()
    {
        var chosen = new Dictionary<string, string>();
        foreach (GameKey key in KeyBindings.All)
        {
            Check.That(KeyBindings.CanUse(key, key.Standard), $"{key.Id} cannot use its standard key");
            Check.That(KeyBindings.Rivals(chosen, KeyBindings.All, key).Count == 0, $"{key.Id} shares its key");
        }

        Check.That(KeyIds.Slots.Concat(KeyIds.Loadouts).All(id => KeyBindings.Find(id) is not null), "a slot or loadout has no key");
    }

    [Test]
    public static void ATakenKeyIsSwapped()
    {
        var chosen = new Dictionary<string, string>();
        IReadOnlyList<GameKey> moved = KeyBindings.Assign(chosen, KeyBindings.All, Key(KeyIds.Drop), "q");
        Check.That(moved.Select(key => key.Id).SequenceEqual([KeyIds.LastWeapon]), "the other action is not reported");
        Check.That(Of(chosen, KeyIds.Drop) == "q" && Of(chosen, KeyIds.LastWeapon) == "J", "not swapped");

        // Back to the standard in one step, because the other one is not at home either.
        KeyBindings.Reset(chosen, KeyBindings.All, Key(KeyIds.Drop));
        Check.That(chosen.Count == 0, $"still changed: {string.Join(", ", chosen)}");
    }

    [Test]
    public static void KeysForDifferentTimesMayBeTheSame()
    {
        var chosen = new Dictionary<string, string>();
        // Firing and the next player share the left mouse button. Whatever always counts takes it from both.
        Check.That(KeyBindings.Assign(chosen, KeyBindings.All, Key(KeyIds.Team), "MouseLeft").Count == 2, "both have to make room");
        Check.That(Of(chosen, KeyIds.Fire) == "M" && Of(chosen, KeyIds.GhostNext) == "M", "wrong key after the swap");
        Check.That(KeyBindings.All.All(key => KeyBindings.Rivals(chosen, KeyBindings.All, key).Count == 0), "a key is used twice");
    }

    [Test]
    public static void EscapeAndTheWheelHaveLimits()
    {
        var chosen = new Dictionary<string, string> { [KeyIds.Jump] = "escape", [KeyIds.Forward] = "MouseWheelUp", [KeyIds.Fire] = "" };
        Check.That(Of(chosen, KeyIds.Jump) == "Space" && Of(chosen, KeyIds.Forward) == "W" && Of(chosen, KeyIds.Fire) == "MouseLeft", "a bad file must not take a key away");
        chosen.Clear();
        KeyBindings.Assign(chosen, KeyBindings.All, Key(KeyIds.Jump), KeyBindings.Menu);
        KeyBindings.Assign(chosen, KeyBindings.All, Key(KeyIds.Forward), "MouseWheelUp");
        Check.That(chosen.Count == 0, "Escape or the wheel was accepted");
        KeyBindings.Assign(chosen, KeyBindings.All, Key(KeyIds.Jump), "MouseWheelDown");
        Check.That(Of(chosen, KeyIds.Jump) == "MouseWheelDown" && Of(chosen, KeyIds.NextWeapon) == "Space", "jumping with the wheel");

        // The wheel cannot be given to something that has to be held. Then both have the key, with a warning.
        Check.That(KeyBindings.Assign(chosen, KeyBindings.All, Key(KeyIds.Jump), "W").Count == 0, "walking on the wheel");
        Check.That(KeyBindings.Rivals(chosen, KeyBindings.All, Key(KeyIds.Forward)).Single().Id == KeyIds.Jump, "no warning");
    }

    [Test]
    public static void ResettingDoesNotPushOthersFromTheirStandard()
    {
        GameKey[] all = [.. KeyBindings.All, m_ModKey];
        var chosen = new Dictionary<string, string> { [m_ModKey.Id] = "K" };
        Check.That(KeyBindings.Reset(chosen, all, m_ModKey).Count == 0 && chosen.Count == 0, "the menu of the weapons lost its key");
        Check.That(KeyBindings.Rivals(chosen, all, m_ModKey).Single().Id == KeyIds.Buy, "no warning");
        GameKey without = m_ModKey with { Standard = KeyBindings.None };
        Check.That(KeyBindings.Rivals(chosen, [without, without with { Id = "mod:other" }], without).Count == 0, "no key is not a shared key");
    }

    [Test]
    public static void TextsShowTheActualKey()
    {
        static string? Name(string id) => id switch { "use" => "{", "mod:shop" => "K", _ => null };
        Check.That(KeyBindings.FillIn("{key:use} or {key:mod:shop}, {key:gone}", Name, escape: false) == "{ or K, –", "wrong names");
        Check.That(string.Format(KeyBindings.FillIn("{key:use} {0}", Name, escape: true), 5) == "{ 5", "a brace on a key breaks the text");
    }

    [Test]
    public static void TextsOnlyNameKeysThatExist()
    {
        string root = Path.GetDirectoryName(TestMatch.ModsFolder)!;
        string scripts = string.Join('\n', Directory.GetFiles(Path.Combine(TestMatch.ModsFolder, "base"), "*.lua", SearchOption.AllDirectories).Select(File.ReadAllText));
        foreach (string folder in new[] { Path.Combine(root, "src", "Game", "loca"), Path.Combine(TestMatch.ModsFolder, "base", "loca") })
        {
            foreach (Match match in Directory.GetFiles(folder, "*.json").SelectMany(file => Regex.Matches(File.ReadAllText(file), @"\{key:([^{}]*)\}")))
            {
                string id = match.Groups[1].Value;
                bool known = id.StartsWith("base:", StringComparison.Ordinal) ? scripts.Contains($"game.action(\"{id[5..].TrimEnd('1', '2')}\"") : KeyBindings.Find(id) is not null;
                Check.That(known, $"{folder}: {match.Value}");
            }
        }
    }

    [Test]
    public static void SingleSettingsGoBackToTheStandard()
    {
        var values = new Sample { Volume = 0.3f, Name = "Alex" };
        var standard = new Sample();
        Check.That(!StandardValues.IsStandard(values, standard, nameof(Sample.Volume)) && StandardValues.IsStandard(values, standard, nameof(Sample.Speed)), "wrong comparison");
        StandardValues.Reset(values, standard, nameof(Sample.Volume));
        Check.That(StandardValues.IsStandard(values, standard, nameof(Sample.Volume)) && values.Name == "Alex", "wrong reset");
        values.Volume += 0.00001f;
        Check.That(StandardValues.IsStandard(values, standard, nameof(Sample.Volume)), "rounding is not a change");
        Check.That(StandardValues.NameIn("Math.Max(0, Array.IndexOf(m_Limits, m_Settings.MaxFps))", "m_Settings") == "MaxFps", "name not found");
        Check.That(StandardValues.NameIn("on", "m_Settings") is null && StandardValues.NameIn("m_Settings.A + m_Settings.B", "m_Settings") is null, "guessed a name");
    }

    /// <summary>A reset only touches what has an entry with a standard. These must never get one.</summary>
    [Test]
    public static void PersonalThingsHaveNoReset()
    {
        string options = File.ReadAllText(Path.Combine(Path.GetDirectoryName(TestMatch.ModsFolder)!, "src", "Game", "Main.Options.cs"));
        IEnumerable<string> values = Regex.Matches(options, @"(?:Toggle|Choice|Slide|Megabytes)Item\(.*").Select(match => match.Value);
        Check.That(values.Count() > 15, "no entries found, this test needs a new pattern");
        foreach (string name in new[] { "PlayerName", "PlayerKey", "TrustedLibraries", "Loadouts" })
        {
            Check.That(!values.Any(value => value.Contains($"m_Settings.{name}")), $"{name} could be reset");
        }
    }

    private static GameKey Key(string id) => KeyBindings.Find(id)!;

    private static string Of(Dictionary<string, string> chosen, string id) => KeyBindings.Of(chosen, Key(id));

    private sealed class Sample
    {
        public float Volume { get; set; } = 0.8f;
        public int Speed { get; set; } = 3;
        public string Name { get; set; } = "";
    }
}
