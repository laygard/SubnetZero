using System;
using System.Collections.Generic;
using System.Linq;
using SubnetZero.Core;
using SubnetZero.ModApi;

namespace SubnetZero.Game;

/// <summary>What the loading screen tells while waiting. Only things that exist in the mode that is about to begin.</summary>
public static class ConnectTips
{
    /// <summary>The keys in a tip have to be assigned, or it would explain nothing.</summary>
    private static readonly (string Key, string[] Actions, Func<GameModeInfo, bool>? Fits)[] m_All =
    [
        ("tip.walk", [KeyIds.Walk], null),
        ("tip.score", [KeyIds.Score], null),
        ("tip.last_weapon", [KeyIds.LastWeapon], mode => mode.FreeWeapons || mode.Shop),
        ("tip.grenades", [KeyIds.Grenades], mode => mode.FreeWeapons || mode.Shop),
        ("tip.short_throw", [KeyIds.Aim], mode => mode.FreeWeapons || mode.Shop),
        ("tip.fire_mode", [KeyIds.FireMode], null),
        ("tip.inspect", [KeyIds.Inspect], null),
        ("tip.torch", [KeyIds.Torch], null),
        ("tip.weapons", [KeyIds.Buy], mode => mode.FreeWeapons && !mode.Shop),
        ("tip.shop", [KeyIds.Buy, KeyIds.BuyAgain], mode => mode.Shop),
        ("tip.vest", [KeyIds.BuyVest], mode => mode.Shop),
        ("tip.loadout", ["loadout_1"], mode => mode.FreeWeapons || mode.Shop),
        ("tip.drop", [KeyIds.Drop], mode => mode.Drops),
        ("tip.team", [KeyIds.Team], mode => mode.ChoosesTeams),
        ("tip.ghost", [KeyIds.GhostNext, KeyIds.GhostFly], mode => !mode.Respawn),
    ];

    /// <param name="mode">Null as long as it is unknown.</param>
    public static IReadOnlyList<string> For(GameModeInfo? mode) =>
        [.. m_All.Where(tip => (tip.Fits is null || (mode is not null && tip.Fits(mode))) && tip.Actions.All(id => !KeyBindings.IsSame(KeyInput.Of(id), KeyBindings.None))).Select(tip => tip.Key)];
}
