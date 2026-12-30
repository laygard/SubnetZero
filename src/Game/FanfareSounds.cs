using System;
using System.Collections.Generic;
using System.Linq;

namespace SubnetZero.Game;

/// <summary>What the own team hears when it captures a flag. The server names one of them, and everybody chooses for himself which one it is.</summary>
public static class FanfareSounds
{
    public const string Standard = "royal";
    private const string Off = "off";
    private const string Any = "random";

    private static readonly string[] m_Sounds = [Standard, "film", "hunt", "stadium", "tell", "retro", "wonky"];

    // Without a fanfare a point still has to be heard.
    private static readonly string[] m_Plain = ["base:assets/sounds/level_up.wav"];

    /// <summary>All choices in the order of the menu.</summary>
    public static IReadOnlyList<string> Choices { get; } = [Off, .. m_Sounds, Any];

    /// <summary>The names of the choices, in the same order. Written out, so that a missing text is noticed.</summary>
    public static IReadOnlyList<string> NameKeys { get; } =
        ["fanfare.off", "fanfare.royal", "fanfare.film", "fanfare.hunt", "fanfare.stadium", "fanfare.tell", "fanfare.retro", "fanfare.wonky", "fanfare.random"];

    public static IReadOnlyList<string> AllFiles { get; } = [.. m_Sounds.Select(sound => $"base:assets/sounds/fanfare_{sound}.ogg")];

    public static int IndexOf(string? choice) => Array.IndexOf([.. Choices], Repaired(choice));

    public static string Repaired(string? choice) => choice is not null && Choices.Contains(choice) ? choice : Standard;

    /// <summary>One of these is played.</summary>
    public static IReadOnlyList<string> FilesOf(string choice) => choice switch { Off => m_Plain, Any => AllFiles, _ => [AllFiles[Array.IndexOf(m_Sounds, choice)]] };

    public static bool IsFanfare(string file) => AllFiles.Contains(file);
}
