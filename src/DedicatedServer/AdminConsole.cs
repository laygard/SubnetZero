using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Threading;
using SubnetZero.Core;
using SubnetZero.ModApi;
using SubnetZero.Net;

namespace SubnetZero.DedicatedServer;

/// <summary>Carries out the commands of the administrator. Knows nothing about where they come from.</summary>
internal sealed class AdminConsole
{
    private readonly ServerHost m_Host;
    private readonly StartOptions m_Options;
    private readonly ServerConfig m_Initial;
    private readonly ServerLog m_Log;
    private readonly Action m_Stop;
    private readonly IReadOnlyList<Command> m_Commands;
    private readonly long m_Started = Stopwatch.GetTimestamp();
    private readonly Lock m_Lock = new();

    /// <summary>What the server should do from the next round or match on.</summary>
    private ServerConfig m_Config;
    private ModContent m_Content;

    /// <summary>Mods that are chosen, but not applied yet.</summary>
    private List<string>? m_ChosenMods;
    private Action<string> m_Reply = _ => { };

    public AdminConsole(ServerHost host, ServerConfig config, ModContent content, StartOptions options, ServerLog log, Action stop)
    {
        m_Host = host;
        m_Config = m_Initial = config;
        m_Content = content;
        m_Options = options;
        m_Log = log;
        m_Stop = stop;
        m_Commands =
        [
            new("help", "help", "shows this list", _ => Help()),
            new("status", "status", "tick time, players, traffic", _ => Status()),
            new("players", "players", "everybody who is here, with number and address", _ => Players()),
            new("kick", "kick <name or number>", "removes a player", Kick) { Changes = true },
            new("say", "say <text>", "shows a line to all players", Say) { Changes = true },
            new("map", "map [<id> [after]]", "begins a new match on this map, now or after this match", ChangeMap) { Changes = true },
            new("next", "next map", "ends the match, the next map of the rotation follows", _ => NextMap()) { Changes = true },
            new("mode", "mode [<id> [after]]", "another mode, now or after this match", ChangeMode) { Changes = true },
            new("evening", "evening", "results and awards of all matches since the start", _ => Evening("")),
            new("evening", "evening show|after|new", "shows them to all players now or after this match, or begins a new evening", Evening) { Changes = true },
            new("rules", "rules", "all rules with value, standard and limits", _ => Rules()),
            new("rule", "rule <name> [<value>]", "shows or changes a rule, 'default' for the standard", ChangeRule) { Changes = true },
            new("weapons", "weapons [ban|allow <id>]", "shows, forbids or allows weapons", Weapons) { Changes = true },
            new("mods", "mods [on|off <id>]", "shows installed mods, chooses mods", Mods) { Changes = true },
            new("mods", "mods apply now|after", "uses the chosen mods now or after this match", Mods) { Changes = true },
            new("mods", "mods trust <checksum>", "allows exactly this C# library until the server stops", Mods) { Changes = true },
            new("reload", "reload config", "reads the file with the settings again", _ => Reload()) { Changes = true },
            new("stop", "stop", "ends the server", _ => Stop()) { Changes = true },
        ];
    }

    /// <summary>The settings including everything that was changed by commands.</summary>
    public ServerConfig Config => m_Config;

    /// <summary>One line as somebody has typed it. Never throws because of a wrong command.</summary>
    public void Execute(string line, Action<string> reply)
    {
        string[] words = line.Split((char[]?)null, 2, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (words.Length == 0)
        {
            return;
        }

        lock (m_Lock)
        {
            m_Reply = reply;
            // "maps" is as good as "map".
            Command? command = m_Commands.FirstOrDefault(command => command.Name.Equals(words[0], StringComparison.OrdinalIgnoreCase))
                ?? m_Commands.FirstOrDefault(command => $"{command.Name}s".Equals(words[0], StringComparison.OrdinalIgnoreCase));
            if (command is null)
            {
                reply(Texts.UnknownCommand(words[0]));
                return;
            }

            string rest = words.Length > 1 ? words[1] : "";
            if (command.Changes && (rest.Length > 0 || command.Name is "next" or "reload" or "stop"))
            {
                m_Log.Write(Texts.Typed($"{command.Name} {rest}".Trim()));
            }

            try
            {
                command.Run(rest);
            }
            catch (CommandException exception)
            {
                reply(exception.Message);
            }
            catch (ConfigException exception)
            {
                reply(Texts.ConfigNotReloaded);
                Reply(exception.Problems);
            }
            catch (Exception exception) when (exception is ModException or ObjectDisposedException)
            {
                reply(Texts.CommandFailed(exception.Message));
            }
        }
    }

    private void Reply(IEnumerable<string> lines)
    {
        foreach (string line in lines)
        {
            m_Reply(line);
        }
    }

    private void Help()
    {
        int width = m_Commands.Max(command => command.Usage.Length);
        Reply(m_Commands.Select(command => Texts.HelpLine(command.Usage, command.Help, width)));
    }

    private void Status()
    {
        ServerStatus status = m_Host.Status;
        GameSettings settings = m_Host.Settings;
        (string map, int bots, int players) = m_Host.Ask(server => (server.MapId, server.BotCount, server.PlayerCount));
        m_Reply(Texts.AddressLine(settings.ServerName, m_Host.Port, Stopwatch.GetElapsedTime(m_Started)));
        m_Reply(Texts.MatchLine(settings.ModeId, map));
        m_Reply(Texts.PlayersLine(players, settings.MaxPlayers, bots));
        m_Reply(Texts.TickLine(status, settings.TickRate));
        m_Reply(Texts.TrafficLine(status, m_Host.ModBytesSent));
        if (m_Host.ModChangePending)
        {
            m_Reply(Texts.PendingMods);
        }
    }

    private void Players()
    {
        IReadOnlyList<ConnectedPlayer> players = m_Host.Ask(server => server.ListPlayers());
        Reply(players.Count == 0 ? [Texts.NoPlayers] : players.Select(Texts.PlayerLine));
    }

    private void Kick(string wanted)
    {
        Need(wanted.Length > 0, "kick <name or number>");
        IReadOnlyList<ConnectedPlayer> players = m_Host.Ask(server => server.ListPlayers());
        ConnectedPlayer player = FindPlayer(players, wanted);
        if (player.Entry.IsBot)
        {
            throw new CommandException(Texts.IsBot(player.Entry.Name));
        }

        m_Reply(m_Host.Ask(server => server.Kick(player.Entry.PlayerId)) ? Texts.Kicked(player.Entry.Name) : Texts.NoSuchPlayer(wanted));
    }

    /// <summary>The number, the whole name or the beginning of a name. A name can be a number, too, so both have to fit to the same player.</summary>
    private static ConnectedPlayer FindPlayer(IReadOnlyList<ConnectedPlayer> players, string wanted)
    {
        bool Named(ConnectedPlayer player) => player.Entry.Name.Equals(wanted, StringComparison.OrdinalIgnoreCase);
        List<ConnectedPlayer> found = players.Where(player => Named(player) || wanted.TrimStart('#') == player.Entry.PlayerId.ToString()).ToList();
        if (wanted.StartsWith('#'))
        {
            found = found.Where(player => !Named(player)).ToList();
        }

        if (found.Count == 0)
        {
            found = players.Where(player => player.Entry.Name.StartsWith(wanted, StringComparison.OrdinalIgnoreCase)).ToList();
        }

        return found.Count switch
        {
            0 => throw new CommandException(Texts.NoSuchPlayer(wanted)),
            1 => found[0],
            _ => throw new CommandException(Texts.SeveralPlayers(wanted, found.Select(player => $"{player.Entry.Name} (#{player.Entry.PlayerId})"))),
        };
    }

    private void Say(string text)
    {
        Need(text.Length > 0, "say <text>");
        if (text.Length > GameServer.MaxSayLength)
        {
            throw new CommandException(Texts.SayTooLong(GameServer.MaxSayLength));
        }

        int players = m_Host.Ask(server =>
        {
            server.Say(text);
            return server.PlayerCount;
        });
        m_Reply(players > 0 ? Texts.Said : Texts.NobodyHears);
    }

    private void Evening(string text)
    {
        switch (text)
        {
            case "":
                EveningSummary summary = m_Host.Ask(server => server.SummarizeEvening());
                Reply(summary.Rows.Count == 0 ? [Texts.EveningEmpty] : [Texts.EveningLine(summary), .. summary.Rows.Select(Texts.EveningRowLine), .. summary.Awards.Select(Texts.AwardLine)]);
                break;
            case "show":
                m_Reply(m_Host.Ask(server => server.ShowEvening(afterMatch: false)) ? Texts.EveningShown : Texts.EveningEmpty);
                break;
            case "after":
                m_Host.Ask(server => server.ShowEvening(afterMatch: true));
                m_Reply(Texts.EveningAfter);
                break;
            case "new":
                m_Host.Ask(server =>
                {
                    server.Evening.Reset();
                    return true;
                });
                m_Reply(Texts.EveningNew);
                break;
            default:
                Need(false, "evening [show|after|new]");
                break;
        }
    }

    private void ChangeMap(string text)
    {
        if (text.Length == 0)
        {
            string current = m_Host.Ask(server => server.MapId);
            Reply(m_Content.Maps.Values.Select(map => Texts.ListLine(map.Id == current ? "*" : " ", map.Id, m_Content.Text("en", map.NameKey))));
            m_Reply(Texts.MapsFooter);
            return;
        }

        (string wanted, bool now) = WithTime(text, "map <id> [after]");
        string id = FindId(wanted, m_Content.Maps.Keys);
        if (m_Host.ModChangePending)
        {
            // The match ends either way, so the waiting mods come at the same time.
            ApplyContent(m_Content, m_Config, id, now);
        }
        else
        {
            m_Host.Ask(server => now ? server.StartMap(id) : server.SetNextMap(id));
        }

        m_Reply(now ? Texts.MapNow(id) : Texts.MapAfter(id));
    }

    private void NextMap()
    {
        if (m_Host.ModChangePending)
        {
            ApplyContent(m_Content, m_Config, null, now: true);
        }
        else
        {
            m_Host.Ask(server => server.StartMap());
        }

        m_Reply(Texts.NextMapNow);
    }

    private void ChangeMode(string text)
    {
        if (text.Length == 0)
        {
            Reply(m_Content.Modes.Values.Select(mode => Texts.ListLine(mode.Id == m_Host.Settings.ModeId ? "*" : " ", mode.Id, m_Content.Text("en", mode.NameKey))));
            m_Reply(Texts.MapsFooter);
            return;
        }

        (string wanted, bool now) = WithTime(text, "mode <id> [after]");
        string id = FindId(wanted, m_Content.Modes.Keys);
        ApplyContent(m_Content, m_Config with { Game = m_Config.Game with { ModeId = id } }, null, now);
        m_Reply(now ? Texts.ModsNow : Texts.ModsAfterMatch);
    }

    private IReadOnlyList<RuleValue> CurrentRules() => RuleBook.List(m_Config.Game, m_Content.Modes[m_Config.Game.ModeId]);

    private void Rules()
    {
        IReadOnlyList<RuleValue> rules = CurrentRules();
        int width = rules.Max(rule => rule.Name.Length);
        Reply(rules.Select(rule => Texts.RuleLine(rule, width)));
        m_Reply(Texts.RulesFooter);
    }

    private void ChangeRule(string text)
    {
        string[] words = Split(text);
        Need(words.Length is 1 or 2, "rule <name> [<value>]");
        RuleValue rule = CurrentRules().FirstOrDefault(rule => rule.Name.Equals(words[0], StringComparison.OrdinalIgnoreCase))
            ?? throw new CommandException(Texts.NoSuchRule(words[0]));
        if (words.Length == 1)
        {
            m_Reply(Texts.RuleLimits(rule));
            return;
        }

        double value = words[1].Equals("default", StringComparison.OrdinalIgnoreCase) ? rule.Default
            : ConfigReader.ParseNumber(words[1]) ?? throw new CommandException(Texts.NeedsRuleNumber(words[1]));
        if (value < rule.Min || value > rule.Max)
        {
            throw new CommandException(Texts.RuleOutside(rule));
        }

        ChangeSettings(RuleBook.Change(m_Config.Game, rule.Name, value));
        m_Reply(Texts.RuleSet(rule.Name, CurrentRules().First(changed => changed.Name == rule.Name).Value));
    }

    private void Weapons(string text)
    {
        List<string> ids = m_Content.Weapons.All.Where(weapon => !weapon.Reserved).Select(weapon => weapon.Id).ToList();
        if (text.Length == 0)
        {
            Reply(m_Content.Weapons.All.Where(weapon => !weapon.Reserved).Select(weapon => Texts.ListLine(IsBanned(weapon) ? "x" : " ", weapon.Id, m_Content.Text("en", weapon.NameKey))));
            m_Reply(Texts.WeaponsFooter);
            return;
        }

        string[] words = Split(text);
        Need(words is ["ban" or "allow", _], "weapons ban|allow <id>");
        string id = FindId(words[1], ids);
        bool ban = words[0] == "ban";
        if (ban && id == ids[m_Content.Weapons.Fitting(byte.MaxValue, 3)])
        {
            throw new CommandException(Texts.AlwaysAllowed(id));
        }

        IEnumerable<string> banned = m_Config.Game.BannedWeapons.Where(weapon => weapon != id);
        IEnumerable<string> allowed = m_Config.Game.AllowedWeapons.Where(weapon => weapon != id);
        ChangeSettings(m_Config.Game with { BannedWeapons = (ban ? banned.Append(id) : banned).ToList(), AllowedWeapons = (ban ? allowed : allowed.Append(id)).ToList() });
        m_Reply(ban ? Texts.Banned(id) : IsBanned(m_Content.Weapons.All.First(weapon => weapon.Id == id)) ? Texts.NotInThisMode(id, m_Config.Game.ModeId) : Texts.Allowed(id));
    }

    private bool IsBanned(Weapon weapon) => m_Content.Modes[m_Config.Game.ModeId].Bans(weapon, m_Config.Game.BannedWeapons, m_Config.Game.AllowedWeapons);

    private void Mods(string text)
    {
        switch (Split(text))
        {
            case []:
                ListMods();
                break;
            case ["on" or "off", string wanted]:
                string id = FindId(wanted, ModFolders.FindAll(m_Config).Select(NameOf).Concat(m_Config.Mods).Distinct());
                List<string> chosen = (m_ChosenMods ?? m_Config.Mods).Where(mod => mod != id).ToList();
                if (text.StartsWith("on", StringComparison.Ordinal))
                {
                    chosen.Add(id);
                }

                m_ChosenMods = chosen.ToHashSet().SetEquals(m_Config.Mods) ? null : chosen;
                m_Reply(m_ChosenMods is null ? Texts.ModsUnchanged : Texts.ModsNotYet);
                break;
            case ["apply", "now" or "after", ..]:
                ApplyMods(now: Split(text)[1] == "now");
                break;
            case ["trust", string checksum]:
                Need(checksum.Length == 64 && checksum.All(char.IsAsciiHexDigit), "mods trust <checksum>");
                m_Config = m_Config with { TrustedMods = [.. m_Config.TrustedMods, checksum] };
                m_Reply(Texts.Trusted(checksum));
                break;
            default:
                throw new CommandException(Texts.CommandUsage("mods, mods on|off <id>, mods apply now|after, mods trust <checksum>"));
        }
    }

    private void ListMods()
    {
        IReadOnlyList<string> active = m_Config.Mods;
        IReadOnlyList<string> chosen = m_ChosenMods ?? active;
        foreach (string folder in ModFolders.FindAll(m_Config))
        {
            string id = NameOf(folder);
            string mark = (active.Contains(id), chosen.Contains(id)) switch { (true, true) => "*", (false, true) => "+", (true, false) => "-", _ => " " };
            string more;
            try
            {
                (ModManifest manifest, string name) = ModContent.Describe(folder, "en");
                more = $"{manifest.Version}  {name}{(manifest.CSharp is null ? "" : "  (C#)")}";
            }
            catch (ModException exception)
            {
                more = Texts.BrokenMod(exception.Message);
            }

            m_Reply(Texts.ListLine(mark, id, more));
        }

        m_Reply(Texts.ModsFooter);
        if (m_ChosenMods is not null || m_Host.ModChangePending)
        {
            m_Reply(m_ChosenMods is null ? Texts.ModsAfterMatch : Texts.ModsNotYet);
        }
    }

    private void ApplyMods(bool now)
    {
        if (m_ChosenMods is null && !m_Host.ModChangePending)
        {
            throw new CommandException(Texts.ModsUnchanged);
        }

        ServerConfig config = m_Config with { Mods = m_ChosenMods ?? m_Config.Mods };
        ApplyContent(ModFolders.Load(config, config.Mods), config, null, now);
        m_ChosenMods = null;
        m_Reply(now ? Texts.ModsNow : Texts.ModsAfterMatch);
    }

    private void Reload()
    {
        if (m_Options.ConfigFile is null)
        {
            throw new CommandException(Texts.NoConfigFile);
        }

        (ServerConfig config, ModContent content, IReadOnlyList<string> warnings) = m_Options.Load();
        Reply(warnings.Select(Texts.Warning));
        (config, List<string> needRestart) = KeepFixed(config);
        GameModeInfo mode = content.Modes[config.Game.ModeId];
        bool same = config.Game.ModeId == m_Config.Game.ModeId && config.Mods.SequenceEqual(m_Config.Mods) && content.Hash == m_Content.Hash
            && content.Scripts.SequenceEqual(m_Content.Scripts) && content.CSharpMods.SequenceEqual(m_Content.CSharpMods)
            && content.ReadModeScript(mode) == m_Content.ReadModeScript(m_Content.Modes[config.Game.ModeId]);
        if (same)
        {
            m_Config = config;
            m_Host.ChangeSettings(config.Game);
        }
        else
        {
            m_Host.ChangeSettings(config.Game with { ModeId = m_Config.Game.ModeId });
            ApplyContent(content, config, null, now: false);
        }

        m_ChosenMods = null;
        m_Reply(Texts.ConfigReloaded);
        if (!same)
        {
            m_Reply(Texts.ModsAfterMatch);
        }

        if (needRestart.Count > 0)
        {
            m_Reply(Texts.ReloadNeedsRestart(needRestart));
        }
    }

    /// <summary>Settings that only count at the start stay as they were then.</summary>
    private (ServerConfig Config, List<string> Changed) KeepFixed(ServerConfig config)
    {
        var changed = new List<string>();
        GameSettings game = config.Game;
        foreach (PropertyInfo property in RuleBook.GameProperties.Where(RuleBook.IsFixed))
        {
            object old = property.GetValue(m_Initial.Game)!;
            if (!old.Equals(property.GetValue(game)))
            {
                changed.Add(ConfigReader.NameOf(property));
                game = RuleBook.With(game, property, old);
            }
        }

        foreach (string name in (string[])[nameof(ServerConfig.Port), nameof(ServerConfig.LogFile), nameof(ServerConfig.LogMegabytes), nameof(ServerConfig.LogFiles)])
        {
            PropertyInfo property = ConfigReader.ServerProperties.First(property => property.Name == name);
            if (!property.GetValue(m_Initial)!.Equals(property.GetValue(config)))
            {
                changed.Add(ConfigReader.NameOf(property));
            }
        }

        return (config with { Game = game }, changed);
    }

    private void Stop()
    {
        m_Reply(Texts.StopAsked);
        m_Stop();
    }

    private void ChangeSettings(GameSettings game)
    {
        m_Config = m_Config with { Game = game };
        m_Host.ChangeSettings(game);
    }

    /// <summary>Other mods or another mode: the server begins again with everybody who is there.</summary>
    /// <param name="map">Null for the current one, as long as it still exists.</param>
    private void ApplyContent(ModContent content, ServerConfig config, string? map, bool now)
    {
        map ??= m_Host.Ask(server => server.MapId);
        config = config with { Game = config.Game with { MapId = content.Maps.ContainsKey(map) ? map : content.Maps.ContainsKey(config.Game.MapId) ? config.Game.MapId : content.Maps.Keys.First() } };
        List<string> trusted = config.TrustedMods.Select(checksum => checksum.ToUpperInvariant()).ToList();
        List<CSharpMod> refused = content.CSharpMods.Where(mod => !trusted.Contains(mod.Sha256)).ToList();
        if (refused.Count > 0)
        {
            throw new CommandException(string.Join(Environment.NewLine, refused.Select(mod => Texts.Untrusted(mod.ModId, mod.Version, mod.Sha256))));
        }

        m_Host.ChangeMods(content, config.Game, trusted, now);
        Reply(content.Conflicts.Select(Texts.Conflict));
        m_Content = content;
        m_Config = config;
    }

    private static string NameOf(string folder) => System.IO.Path.GetFileName(folder);

    private static string[] Split(string text) => text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

    private static void Need(bool condition, string usage)
    {
        if (!condition)
        {
            throw new CommandException(Texts.CommandUsage(usage));
        }
    }

    /// <summary>"arena", "arena now" or "arena after".</summary>
    private static (string Id, bool Now) WithTime(string text, string usage)
    {
        string[] words = Split(text);
        Need(words.Length == 1 || (words.Length == 2 && words[1] is "now" or "after"), usage);
        return (words[0], words.Length == 1 || words[1] == "now");
    }

    /// <summary>The whole id, or only the part after the name of the mod if that is clear.</summary>
    private static string FindId(string wanted, IEnumerable<string> ids)
    {
        List<string> all = ids.ToList();
        List<string> found = all.Where(id => id.Equals(wanted, StringComparison.OrdinalIgnoreCase)).ToList();
        if (found.Count == 0)
        {
            found = all.Where(id => id.EndsWith($":{wanted}", StringComparison.OrdinalIgnoreCase)).ToList();
        }

        return found.Count switch
        {
            0 => throw new CommandException(Texts.Unknown(wanted, all)),
            1 => found[0],
            _ => throw new CommandException(Texts.Fits(wanted, found)),
        };
    }

    private sealed record Command(string Name, string Usage, string Help, Action<string> Run)
    {
        /// <summary>Changes something if it is used with more words, and then appears in the log.</summary>
        public bool Changes { get; init; }
    }

    private sealed class CommandException(string message) : Exception(message);
}
