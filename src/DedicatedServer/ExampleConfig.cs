using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using SubnetZero.Core;
using SubnetZero.ModApi;
using SubnetZero.Net;

namespace SubnetZero.DedicatedServer;

/// <summary>Writes a file with all settings, their explanation, standard and limits. Values come from the code, so they always fit.</summary>
internal static class ExampleConfig
{
    private static readonly (string Title, (string Name, string Comment)[] Settings)[] m_Sections =
    [
        ("Server",
        [
            (nameof(GameSettings.ServerName), "Shown in the list of servers."),
            (nameof(GameSettings.Password), "Empty for none. Everybody who can read this file can read it."),
            (nameof(ServerConfig.Port), $"UDP for the game and TCP for mods. The search always uses UDP {Protocol.DiscoveryPort}."),
            (nameof(GameSettings.MaxPlayers), "Players including bots."),
            (nameof(ServerConfig.LogFile), "For example \"server.log\". Empty for none."),
            (nameof(ServerConfig.LogMegabytes), "The log file starts again when it is larger."),
            (nameof(ServerConfig.LogFiles), "So many log files are kept."),
        ]),
        ("Mode and maps",
        [
            (nameof(GameSettings.ModeId), ""),
            (nameof(GameSettings.MapId), "The first map."),
            (nameof(GameSettings.MapRotation), "Maps one after the other, for example [\"base:arena\", \"base:power_plant\"]. Empty for always the same."),
            (nameof(GameSettings.RandomMapOrder), "Maps of the rotation in random order."),
        ]),
        ("Bots",
        [
            (nameof(GameSettings.Bots), "Not more than maxPlayers."),
            (nameof(GameSettings.BotsFillUp), "true: \"bots\" counts players and bots together, a bot leaves for everybody who joins."),
            (nameof(GameSettings.BotSkill), "0 easy, 1 medium, 2 hard, 3 mixed, 4 hardcore, 5 old folks mode (even weaker than easy)."),
        ]),
        ("Match",
        [
            (nameof(GameSettings.KillLimit), "The match ends with so many kills. 0 for no limit."),
            (nameof(GameSettings.TimeLimitSeconds), "0 for no limit."),
            (nameof(GameSettings.ResultSeconds), "How long the result is shown."),
            (nameof(GameSettings.EveningSeconds), "How long the awards of the evening are shown."),
            (nameof(GameSettings.MaxHealth), ""),
            (nameof(GameSettings.RespawnSeconds), ""),
            (nameof(GameSettings.SpawnProtectionSeconds), ""),
            (nameof(GameSettings.FriendlyFire), "Whether players can hurt their own team."),
            (nameof(GameSettings.BalanceTeams), "Whether teams that differ by two or more are made equal again: bots change first, then whoever came last."),
            (nameof(GameSettings.Grenades), "How many everybody has at the start of a life where weapons are free. 0 for none at all, also not in shops."),
            (nameof(GameSettings.FallDamage), "Factor for long falls, 0 for none."),
            (nameof(GameSettings.Traps), "How many surprises lie around, such as mines and presents. 0 for none."),
            (nameof(GameSettings.PowerUps), "How many power-ups and curses float over the map. 0 for none."),
            (nameof(GameSettings.PowerUpSeconds), "How long what they do lasts."),
            (nameof(GameSettings.FunnyHits), "Weapons do little damage, but every hit does something funny to the victim for a while."),
            (nameof(GameSettings.FunnyHitsDamage), "Percent of the usual damage that is left with it."),
            (nameof(GameSettings.FunnyHitsSeconds), "How long one of these effects lasts."),
            (nameof(GameSettings.Watcher), "Whoever dies first becomes the Watcher and does funny things to those who still live."),
            (nameof(GameSettings.WatcherEffectSeconds), "How long one of these effects lasts."),
            (nameof(GameSettings.WatcherSeconds), "How long the Watcher stays out in modes where everybody comes back."),
            (nameof(GameSettings.EndlessAmmo), "The reserve of weapons never runs out. Grenades always do."),
            (nameof(GameSettings.Reloading), "0 usual, 1 nobody has to reload, 2 a magazine holds one round."),
            (nameof(GameSettings.ExplosionRadius), "Percent of the radius that each exploding grenade or projectile names, 50 to 200."),
            (nameof(GameSettings.HeadshotOnly), "Bullets only hurt at the head."),
            (nameof(GameSettings.ReloadTime), "Percent of the time that each weapon names for reloading, 50 to 200."),
            (nameof(GameSettings.TacticalReload), "Rounds left in a dropped magazine are lost, and an empty weapon takes a little longer to reload."),
            (nameof(GameSettings.EmptyReloadExtra), "With tacticalReload: how much longer an empty weapon takes, 0.12 is 12 percent."),
            (nameof(GameSettings.BreakableWalls), "Whether explosions open the walls that the map has marked for it."),
            (nameof(GameSettings.Animals), "Whether chickens and the like live on maps that have a place for them."),
            (nameof(GameSettings.Water), "Whether the water rises on maps that have some."),
            (nameof(GameSettings.WaterSpeed), "Percent of its usual speed."),
            (nameof(GameSettings.AirSeconds), "How long somebody can hold the breath under water."),
            (nameof(GameSettings.DrownSeconds), "Without air a full life ends within this time."),
            (nameof(GameSettings.GravityChangeSeconds), "Another gravity every so many seconds. 0 for always the same."),
            (nameof(GameSettings.KillCam), "0 off, 1 as the mode wants it, 2 always. Modes with secret roles never show it while a round is running."),
            (nameof(GameSettings.KillCamSeconds), "How long a replay is, before the shot."),
            (nameof(GameSettings.TimeOfDay), "0 as the map is, 1 day, 2 night, 3 random for each match."),
            (nameof(GameSettings.PermanentAlarm), "Only on maps with a red alarm, as the submarine: it never ends, with emergency light only."),
            (nameof(GameSettings.Weather), "0 as the map is, 1 dry, 2 rain, 3 thunderstorm, 4 random for each match."),
            (nameof(GameSettings.BannedWeapons), "For example [\"base:sniper_heavy\"]."),
            (nameof(GameSettings.AllowedWeapons), "Weapons the mode does not allow by itself, for example [\"base:crossbow\"] in the tactical mode."),
            (nameof(GameSettings.Rules), "Rules by name, also those of the mode. For example { \"speed\": 120, \"win_rounds\": 5 }."),
        ]),
        ("Mods",
        [
            (nameof(ServerConfig.Mods), "Ids of the active mods, for example [\"example_grapple\"]. Players get them automatically."),
            (nameof(ServerConfig.ModsFolders), "Further folders with mods. In paths write / or \\\\, also on Windows."),
            (nameof(ServerConfig.CsharpModsFolders), "Folders with C# mods. Empty for \"csharp_mods\" next to the folder \"mods\"."),
            (nameof(ServerConfig.TrustedMods), "SHA-256 of C# libraries that may run. They have full access to this computer!"),
            (nameof(GameSettings.ModMegabytesPerSecond), "Limit for sending mods to players. 0 for no limit."),
            (nameof(GameSettings.ModWaitSeconds), "How long the next match waits for players who are still loading new mods."),
        ]),
        ("Technology, only for experiments",
        [
            (nameof(GameSettings.TickRate), "Steps of the simulation per second."),
            (nameof(GameSettings.SnapshotEveryTicks), "Players get the positions of the others every so many ticks."),
            (nameof(GameSettings.MaxRewindSeconds), "Balances the ping of whoever shoots, up to this limit."),
            (nameof(GameSettings.Movement), "Usually the rules speed, gravity and jump are easier."),
        ]),
    ];

    // Readable names in every language, not \u00FC.
    private static readonly JsonSerializerOptions m_JsonOptions = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    /// <param name="content">For the lists of what is available, or null if it could not be loaded.</param>
    public static string Create(ModContent? content)
    {
        var config = new ServerConfig();
        var text = new StringBuilder("""
            // Settings of a SubnetZero server. Text after // is only an explanation.
            // Everything that is missing here keeps its standard. All values below are the standard.
            {

            """.ReplaceLineEndings("\n"));
        foreach ((string title, (string Name, string Comment)[] settings) in m_Sections)
        {
            text.Append($"{(title == m_Sections[0].Title ? "" : "\n")}  // ----- {title} -----\n");
            foreach ((string name, string comment) in settings)
            {
                PropertyInfo? own = ConfigReader.ServerProperties.FirstOrDefault(property => property.Name == name);
                PropertyInfo property = own ?? RuleBook.GameProperties.First(property => property.Name == name);
                object value = property.GetValue(own is null ? config.Game : config)!;
                string line = string.Join(' ', ((string[])[comment, own is null ? DescribeLimits(property) : "", Available(name, content)]).Where(part => part.Length > 0));
                text.Append(line.Length > 0 ? $"  // {line}\n" : "").Append($"  \"{ConfigReader.NameOf(property)}\": {JsonSerializer.Serialize(value, m_JsonOptions)},\n");
            }
        }

        text.Append("}\n");
        if (content is not null)
        {
            text.Append("\n// Names for \"rules\" in every mode:\n").Append(DescribeRules(CommonRules.All));
            foreach (GameModeInfo mode in content.Modes.Values.Where(mode => mode.Settings.Count > 0))
            {
                text.Append($"//\n// and in {mode.Id}:\n").Append(DescribeRules(mode.Settings));
            }

            text.Append($"//\n// Names for \"bannedWeapons\":\n");
            foreach (string[] weapons in content.Weapons.All.Where(weapon => !weapon.Reserved).Select(weapon => weapon.Id).Chunk(5))
            {
                text.Append($"//   {string.Join(", ", weapons)}\n");
            }
        }

        return text.ToString();
    }

    private static string DescribeLimits(PropertyInfo property)
    {
        if (!RuleBook.IsNumber(property) || property.PropertyType == typeof(bool))
        {
            return "";
        }

        (double min, double max) = RuleBook.Limits(property, new GameSettings());
        return property.Name == nameof(GameSettings.Bots) ? "" : $"{Texts.Number(min)} to {Texts.Number(max)}.";
    }

    private static string Available(string name, ModContent? content) => content is null ? "" : name switch
    {
        nameof(GameSettings.ModeId) => $"Available: {string.Join(", ", content.Modes.Keys)}",
        nameof(GameSettings.MapId) => $"Available: {string.Join(", ", content.Maps.Keys)}",
        _ => "",
    };

    private static string DescribeRules(IEnumerable<SettingInfo> rules) => string.Concat(rules.Select(rule =>
        $"//   {rule.Id,-18} standard {Texts.Number(rule.Default)}, {Texts.Number(rule.Min)} to {Texts.Number(rule.Max)}\n"));
}
