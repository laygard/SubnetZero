using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using SubnetZero.ModApi.Lua;

namespace SubnetZero.ModApi;

/// <summary>The tree of a tournament as a script describes it.</summary>
public sealed partial class ScriptHost
{
    private static BracketDescription ReadBracket(LuaState state, LuaTable values)
    {
        List<LuaTable> Rows(string name, int most)
        {
            if (values[name] is not LuaTable list)
            {
                throw state.Error($"the bracket needs a list '{name}'");
            }

            return list.Length <= most ? [.. Enumerable.Range(1, list.Length).Select(i => list[(double)i] as LuaTable ?? throw state.Error($"'{name}' must contain tables"))]
                : throw state.Error($"the bracket has too many {name}");
        }

        static int Number(LuaTable row, string name, int most) => (int)Math.Clamp(LuaConvert.ToNumber(row[name]) ?? 0, 0, most);
        List<BracketPlayer> players = [.. Rows("players", BracketDescription.MostPlayers)
            .Select(row => new BracketPlayer((ushort)Number(row, "id", ushort.MaxValue), row["name"] is object name ? state.ToText(name) : ""))];
        List<BracketDuel> duels = [.. Rows("duels", BracketDescription.MostDuels)
            .Select(row => new BracketDuel(
                (byte)Number(row, "round", 7), (byte)Number(row, "first", players.Count), (byte)Number(row, "second", players.Count),
                (byte)Number(row, "first_wins", BracketDescription.MostWins), (byte)Number(row, "second_wins", BracketDescription.MostWins), (byte)Number(row, "winner", 2), row["bye"] is true, row["live"] is true))
            .OrderBy(duel => duel.Round)];
        // Everything that draws it relies on this form.
        int first = duels.Count(duel => duel.Round == 1);
        bool complete = first > 0 && BitOperations.IsPow2(first) && duels.Count == (first * 2) - 1
            && Enumerable.Range(0, BitOperations.Log2((uint)first) + 1).All(round => duels.Count(duel => duel.Round == round + 1) == first >> round);
        return complete ? new BracketDescription(players, duels, values["open"] is true)
            : throw state.Error("the first round of a bracket needs 1, 2, 4, 8 … duels, and every other round half of the one before");
    }
}
