using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SubnetZero.Core;
using SubnetZero.ModApi;
using SubnetZero.Net;

namespace SubnetZero.Tests;

/// <summary>
/// Compares the weapons: calculated times until a kill, and duels of bots in which one half has the weapon
/// and the other half the all-round rifle. Bots do not replace people, but they show outliers.
/// </summary>
internal static class Balance
{
    private const string Reference = "base:rifle_allround";
    private const int Bots = 8;

    public static void Run(double minutes, string? file, string? only = null)
    {
        ModContent content = TestMatch.BaseContent;
        var lines = new List<string>
        {
            "| Waffe | Preis | Schaden | Bis zum Kill auf 10 m | auf 30 m | Treffer der Bots | davon Kopf | Anteil der Kills gegen den Allrounder |",
            "|---|---:|---:|---:|---:|---:|---:|---:|",
        };
        foreach (Weapon weapon in content.Weapons.All.Where(weapon => !weapon.IsGrenade && (only is null || weapon.Id == only)).OrderBy(weapon => weapon.Class).ThenBy(weapon => weapon.MenuPosition))
        {
            string damage = weapon.Pellets > 1 ? $"{weapon.Pellets} × {weapon.Damage}" : $"{weapon.Damage}";
            string line = $"| {content.Text("de", weapon.NameKey)} | {weapon.Price} | {damage} | {Time(weapon, 10)} | {Time(weapon, 30)} |";
            if (weapon.Projectile is null)
            {
                (WeaponStatistic used, long others) = Duel(weapon, minutes);
                string share = weapon.Id == Reference ? "–" : $"{100.0 * used.Kills / Math.Max(1, used.Kills + others):F0} %";
                line += $" {100.0 * used.Hits / Math.Max(1, used.Shots):F0} % | {100.0 * used.Headshots / Math.Max(1, used.Hits):F0} % | {share} |";
            }
            else
            {
                line += " – | – | – |";
            }

            lines.Add(line);
            Console.WriteLine(line);
        }

        if (file is not null)
        {
            File.WriteAllLines(file, lines);
        }
    }

    /// <summary>Seconds of steady hits on the chest without protection.</summary>
    private static string Time(Weapon weapon, float meters)
    {
        if (meters > weapon.Range)
        {
            return "–";
        }

        // At a distance most of the pellets miss.
        double spread = Math.Tan(weapon.SpreadStanding * Math.PI / 180) * meters;
        double share = weapon.Pellets == 1 ? 1 : Math.Min(1, 0.6 * 1.1 / Math.Max(0.01, Math.PI * spread * spread));
        double each = weapon.Damage * weapon.Pellets * share * Math.Pow(weapon.DamageKeptPer25m, meters / 25);
        int shots = (int)Math.Ceiling(100 / Math.Max(0.1, each));
        int reloads = weapon.Magazine > 0 ? (shots - 1) / weapon.Magazine : 0;
        double pause = weapon.Modes[0] == FireMode.Burst ? (((weapon.Burst - 1) * 60 / weapon.BurstRpm) + (60 / weapon.FireRateRpm)) / weapon.Burst : 60 / weapon.FireRateRpm;
        double time = weapon.SpinUpSeconds + ((shots - 1) * pause) + (reloads * weapon.ReloadSeconds);
        return time > 10 ? "> 10 s" : time == 0 ? "sofort" : $"{time:F2} s";
    }

    private static (WeaponStatistic Used, long Others) Duel(Weapon weapon, double minutes)
    {
        // Everything else is taken away. What a bot gets by hand does not need permission.
        List<string> others = TestMatch.BaseContent.Weapons.All.Where(other => other.Slot is 1 or 2).Select(other => other.Id).ToList();
        using GameServer server = BotTests.Start(new GameSettings { BannedWeapons = others, MapId = "base:arena", Bots = Bots, BotSkill = 1, KillLimit = 0, TimeLimitSeconds = 0 });
        IScriptWorld world = server;
        var dead = new HashSet<ushort>();
        var known = new HashSet<ushort>();
        for (int i = 0; i < minutes * 60 * server.Settings.TickRate; i++)
        {
            server.Step();
            foreach (IScriptPlayer bot in world.Players)
            {
                if (!bot.Alive)
                {
                    dead.Add(bot.Id);
                }
                else if (known.Add(bot.Id) | dead.Remove(bot.Id))
                {
                    bot.ResetInventory();
                    bot.Give(bot.Id % 2 == 0 ? weapon.Id : Reference);
                }
            }
        }

        IReadOnlyList<WeaponStatistic> all = server.GetStatistics();
        return (all.FirstOrDefault(entry => entry.Id == weapon.Id), all.FirstOrDefault(entry => entry.Id == Reference).Kills);
    }
}
