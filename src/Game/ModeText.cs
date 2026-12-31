using System;
using System.Collections.Generic;
using System.Linq;
using SubnetZero.Core;
using SubnetZero.ModApi;
using SubnetZero.Net;

namespace SubnetZero.Game;

/// <summary>Explains modes and sides in the menus.</summary>
public static class ModeText
{
    /// <summary>What it is about, followed by the most important rules.</summary>
    public static string Describe(GameModeInfo mode)
    {
        var lines = new List<string>
        {
            Loca.Text(KindOf(mode)),
            Loca.Text(mode.Shop ? "about.shop" : mode.Settings.Any(setting => setting.Choices.Count > 0 && setting.Id.EndsWith("_weapons", StringComparison.Ordinal)) ? "about.weapons_by_rule" : mode.FreeWeapons ? "about.free_weapons" : "about.fixed_weapons"),
        };
        // Waves of bots are neither of them, their mode tells it itself.
        if (mode.BotSettings.Count == 0)
        {
            lines.Insert(1, Loca.Text(mode.Respawn ? "about.respawn" : "about.rounds"));
        }

        if (!mode.Bots)
        {
            lines.Add(Loca.Text("about.no_bots"));
        }

        string facts = "- " + string.Join("\n- ", lines);
        return mode.DescriptionKey is string key ? $"{Loca.Text(key)}\n\n{facts}" : facts;
    }

    /// <summary>Key of what the menus call it: everybody for themselves, teams, all together against bots, or teams that change all the time.</summary>
    public static string KindOf(GameModeInfo mode) => !mode.HasTeams ? "about.solo" : mode.BotSettings.Count > 0 ? "about.together" : mode.TeamChoice ? "about.teams" : "about.roles";

    /// <param name="team">1 or 2.</param>
    public static string TeamName(GameModeInfo mode, byte team) => Loca.Text(mode.TeamNames.Count == 2 ? mode.TeamNames[team - 1] : team == 1 ? "team.blue" : "team.red");

    /// <summary>What a map is like, in one or two sentences. Maps of mods can leave it out.</summary>
    public static string Describe(GameMap map) => Loca.Optional($"{map.NameKey}.description");

    /// <summary>Whether a weapon belongs to the opponents of this player.</summary>
    public static bool IsOfOtherSide(Weapon weapon, GameClient client) =>
        weapon.Side is string side && client.IsAttacker is bool attacks && attacks != (side == CharacterInfo.Attackers);
}
