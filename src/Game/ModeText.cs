using System.Collections.Generic;
using SubnetZero.Core;
using SubnetZero.ModApi;
using SubnetZero.Net;

namespace SubnetZero.Game;

/// <summary>Explains modes and sides in the menus.</summary>
public static class ModeText
{
    /// <summary>Key of the explanation a mode brings along, or null.</summary>
    // Merge with phase-11-feedback: mode.DescriptionKey
    private static string? DescriptionKeyOf(GameModeInfo mode) => null;

    /// <summary>"attackers" or "defenders", or null if both sides can use the weapon.</summary>
    // Merge with phase-11-feedback: weapon.Side
    private static string? SideOf(Weapon weapon) => null;

    /// <summary>Null if the mode has no sides.</summary>
    // Merge with phase-11-feedback: client.IsAttacker
    private static bool? IsAttacker(GameClient client) => null;

    /// <summary>What it is about, followed by the most important rules.</summary>
    public static string Describe(GameModeInfo mode)
    {
        var lines = new List<string>
        {
            Loca.Text(mode.HasTeams ? "about.teams" : "about.solo"),
            Loca.Text(mode.Respawn ? "about.respawn" : "about.rounds"),
            Loca.Text(mode.Shop ? "about.shop" : mode.FreeWeapons ? "about.free_weapons" : "about.fixed_weapons"),
        };
        if (!mode.Bots)
        {
            lines.Add(Loca.Text("about.no_bots"));
        }

        string facts = "- " + string.Join("\n- ", lines);
        return DescriptionKeyOf(mode) is string key ? $"{Loca.Text(key)}\n\n{facts}" : facts;
    }

    /// <summary>Whether a weapon belongs to the opponents of this player.</summary>
    public static bool IsOfOtherSide(Weapon weapon, GameClient client) =>
        SideOf(weapon) is string side && IsAttacker(client) is bool attacker && side != (attacker ? "attackers" : "defenders");
}
