using System;
using System.Collections.Generic;
using SubnetZero.ModApi;

namespace ExampleStreak;

/// <summary>
/// Example for a mod in C#: whoever gets several kills without dying is announced and gets some health back.
/// Everything here would work in Lua, too. C# is only worth it for things that Lua cannot do.
/// </summary>
public sealed class StreakMod : IServerMod
{
    private const int AnnouncedFrom = 3;
    private const int HealthPerKill = 15;

    private readonly Dictionary<ushort, int> m_Streaks = [];

    public void Start(IServerModContext game)
    {
        game.On("MatchStart", _ => m_Streaks.Clear());
        game.On("PlayerLeave", happened => m_Streaks.Remove(((IScriptPlayer)happened["player"]!).Id));
        game.On("PlayerDeath", happened => OnDeath(game, (IScriptPlayer)happened["victim"]!, happened["killer"] as IScriptPlayer));
        game.Log("ready");
    }

    private void OnDeath(IServerModContext game, IScriptPlayer victim, IScriptPlayer? killer)
    {
        m_Streaks.Remove(victim.Id, out int ended);
        if (killer is null || killer.Id == victim.Id)
        {
            return;
        }

        if (ended >= AnnouncedFrom)
        {
            Tell(game, $"streak.ended|{killer.Name}|{victim.Name}");
        }

        int streak = m_Streaks[killer.Id] = m_Streaks.GetValueOrDefault(killer.Id) + 1;
        if (streak >= AnnouncedFrom)
        {
            killer.Health = Math.Max(killer.Health, Math.Min(killer.Health + HealthPerKill, (int)game.World.Settings["max_health"]));
            Tell(game, $"streak.running|{killer.Name}|{streak}");
        }
    }

    private static void Tell(IServerModContext game, string text)
    {
        foreach (IScriptPlayer player in game.World.Players)
        {
            player.Message(text);
        }
    }
}
