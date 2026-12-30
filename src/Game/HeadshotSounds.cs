using System;
using System.Collections.Generic;
using System.Linq;

namespace SubnetZero.Game;

/// <summary>What whoever hits a head hears. Everybody chooses for himself.</summary>
public static class HeadshotSounds
{
    public const string Standard = "pan";
    private const string Off = "off";
    private const string Any = "random";

    private static readonly string[] m_Sounds = [Standard, "spring", "goose", "cork", "horn", "giggle", "goat"];

    /// <summary>All choices in the order of the menu.</summary>
    public static IReadOnlyList<string> Choices { get; } = [Off, .. m_Sounds, Any];

    /// <summary>The names of the choices, in the same order. Written out, so that a missing text is noticed.</summary>
    public static IReadOnlyList<string> NameKeys { get; } =
        ["headshot.off", "headshot.pan", "headshot.spring", "headshot.goose", "headshot.cork", "headshot.horn", "headshot.giggle", "headshot.goat", "headshot.random"];

    public static IReadOnlyList<string> AllFiles { get; } = [.. m_Sounds.Select(FileOf)];

    public static int IndexOf(string? choice) => Array.IndexOf([.. Choices], Repaired(choice));

    public static string Repaired(string? choice) => choice is not null && Choices.Contains(choice) ? choice : Standard;

    /// <summary>One of these is played. None means that a head sounds like every other hit.</summary>
    public static IReadOnlyList<string> FilesOf(string choice) => choice switch { Off => [], Any => AllFiles, _ => [FileOf(choice)] };

    private static string FileOf(string sound) => $"base:assets/sounds/headshot_{sound}.ogg";
}
