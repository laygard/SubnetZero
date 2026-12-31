using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using SubnetZero.Core;
using SubnetZero.Net;

namespace SubnetZero.DedicatedServer;

/// <summary>All texts of the console in one place. It is a tool for administrators, so they exist only in English.</summary>
internal static class Texts
{
    // Where something is wrong.
    public const string CommandLine = "command line";
    public static string Line(string source, int line) => line > 0 ? $"{source}, line {line}" : source;
    public static string Problem(string place, string name, string reason) => place.Length > 0 ? $"{place}: \"{name}\" {reason}" : $"\"{name}\" {reason}";
    public static string Inside(string name, string reason) => $"contains \"{name}\", which {reason}";

    // What is wrong.
    public const string Twice = "is there twice. Keep only one of them.";
    public static string FileMissing(string path) => $"The file {path} does not exist. Create it with: subnetzero-server --init {path}";
    public static string FileUnreadable(string path, string reason) => $"The file {path} cannot be read: {reason}";
    public static string InvalidJson(string source, long line, bool escape) => $"{source}, line {line}: this is not valid JSON. "
        + (escape ? "In paths write / or \\\\ instead of a single \\." : "Often a comma, a quotation mark or a bracket is missing here or one line above.");
    public static string NotAnObject(string source) => $"{source}: the settings have to stand between {{ and }}.";
    public static string UnknownSetting(string? closest) => "is not a setting." + (closest is null ? "" : $" Do you mean \"{closest}\"?");
    public static string NeedsText(string value) => $"has to be a text in quotation marks{But(value)}.";
    public static string NeedsBool(string value) => $"has to be true or false{But(value)}.";
    public static string NeedsNumber(string value) => $"has to be a number{But(value)}.";
    public static string NeedsWholeNumber(string value) => $"has to be a whole number{But(value)}.";
    public static string NeedsList(string value) => $"has to be a list of texts like [\"one\", \"two\"]{But(value)}.";
    public static string NeedsObject(string value) => $"has to be a group like {{ \"name\": 1 }}{But(value)}.";
    public static string OutsideLimits(string value, double min, double max) => $"is {value}, allowed is {Number(min)} to {Number(max)}.";
    public static string Unknown(string value, IEnumerable<string> known) => $"'{value}' does not exist. Available: {string.Join(", ", known)}";
    public static string BadServerName(int length) => $"needs 1 to {length} characters, without line breaks and without spaces at the ends.";
    public static string BadChecksum(string value) => $"contains '{value}', which is not a SHA-256 checksum of 64 digits and letters from a to f.";
    public static string FolderMissing(string folder) => $"contains the folder {folder}, which does not exist.";
    public static string AlsoInRules(string rule) => $"is ignored, because \"rules\" contains the same as \"{rule}\".";
    public static string RuleOfOtherMode(string mode) => $"is ignored, it does not belong to the mode {mode}.";

    // Command line.
    public const string Usage = """
        SubnetZero server without graphics, only for the local network.

        subnetzero-server                    uses server.json from the current folder if it is there
        subnetzero-server --init [file]      writes a file with all settings, explained (server.json)
        subnetzero-server --config <file>    uses this file

        Options win over the file:
          --name <text>  --password <text>  --players <n>  --bots <n>  --port <n>
          --mode <id>  --map <id>  --mods <a,b>  --mods-folder <path>
          --csharp-mods-folder <path>  --trust <checksum,...>  --log <file>
          --set <setting>=<value>            any setting of the file
          --rule <name>=<value>              any rule
          --seconds <n>                      ends by itself, for tests
          --help
        """;
    public static string UnknownOption(string option) => $"Unknown option '{option}'. --help shows all.";
    public static string MissingValue(string option) => $"A value is missing after {option}.";
    public static string NeedsEquals(string option) => $"{option} needs the form name=value.";
    public static string BadSeconds(string value) => $"--seconds needs a number, not '{value}'.";
    public static string InitExists(string path) => $"{path} exists already and was not changed.";
    public static string InitDone(string path) => $"{path} was written. Change it with any text editor, then start: subnetzero-server --config {path}";
    public static string InitFailed(string path, string reason) => $"{path} could not be written: {reason}";

    // Start and end.
    public const string InvalidSettings = "The server was not started, because of these settings:";
    public const string BaseModMissing = "The folder 'mods' with the base game is missing. It belongs next to the program.";
    public const string Interactive = "Type 'help' for all commands, 'stop' ends the server.";
    public const string NoConfig = "No server.json here, so the standard settings are used. --init writes one.";
    public const string ManyPlayers = "More than 32 players: use a wired connection and watch the tick time.";
    public const string Stopping = "Stopping.";
    public const string Stopped = "Stopped.";
    public static string CannotStart(string reason) => $"Could not start: {reason}";
    public static string Started(string name) => $"SubnetZero {Protocol.GameVersion} server \"{name}\", LAN only";
    public static string UsesConfig(string path) => $"Settings from {path}";
    public static string JoinAt(string address, int port) => $"  join at {address}:{port}";
    public static string OtherPort(int wanted, int port) => $"Port {wanted} is in use by another program, this server uses {port}. Firewall rules have to fit to it.";
    public static string NotDiscoverable(int port) => $"Warning: search port {port} is in use, players must enter the address.";
    public static string Crashed(string reason) => $"The server ended because of an error: {reason}";
    public static string LogUnusable(string path, string reason) => $"The log file {path} cannot be written: {reason}";
    public static string LogFailed(string reason) => $"The log file cannot be written any more, only the console goes on: {reason}";
    public static string Warning(string text) => $"Warning: {text}";
    public static string Conflict(string text) => $"Two mods change the same: {text}";
    public static string Untrusted(string mod, string version, string checksum) =>
        $"{mod} {version} contains C# code with full access to this computer. It only runs if its checksum is in \"trustedMods\" or after --trust, while the server is running also with 'mods trust': {checksum}";

    // Things that happen.
    public static string Joined(ConnectedPlayer player) => $"{player.Entry.Name} joined from {player.Address}, number {player.Entry.PlayerId}";
    public static string Left(ConnectedPlayer player) => $"{player.Entry.Name} left";
    public static string MapIs(string map) => $"Map {map}";
    public static string Slow(ServerStatus status, int tickRate, long skipped) =>
        $"Warning: the computer is too slow. One tick took {Number(status.AverageTickMilliseconds)} ms on average of {Number(1000.0 / tickRate)} ms, {skipped} were skipped.";
    public static string Typed(string command) => $"> {command}";

    // Commands.
    public const string ConfigReloaded = "The file was read again. Rules count from the next round on.";
    public const string ConfigNotReloaded = "Nothing was changed, because of these settings:";
    public const string NoConfigFile = "The server was started without a file, there is nothing to read again.";
    public const string ModsAfterMatch = "Everybody gets the new content after this match. 'mods apply now' does not wait.";
    public const string ModsNow = "The match ends now and everybody gets the new content.";
    public const string ModsNotYet = "Not active yet: 'mods apply after' waits for the end of the match, 'mods apply now' ends it.";
    public const string ModsUnchanged = "These mods are active already.";
    public const string NoPlayers = "Nobody is here.";
    public const string NextRound = "It counts from the next round on.";
    public const string NextMapNow = "The next match begins.";
    public const string EveningEmpty = "Nobody has played yet.";
    public const string EveningShown = "Everybody sees the awards now.";
    public const string EveningAfter = "Everybody sees the awards after this match.";
    public const string EveningNew = "A new evening begins, everything counted so far is gone.";
    public static string EveningLine(EveningSummary summary) => $"{summary.Matches} matches, {summary.Minutes} minutes";
    public static string EveningRowLine(EveningRow row) => $"  {row.Name,-24} {row.Wins,3} wins {row.Matches,3} matches {row.Kills,5} kills {row.Deaths,5} deaths";
    public static string AwardLine(EveningAward award) => $"  {award.Kind}: {award.Name}{(award.Other.Length > 0 ? $" by {award.Other}" : "")} ({award.Value})";
    public const string StopAsked = "The server stops.";
    public const string Said = "Sent.";
    public const string NobodyHears = "Nobody is here to read it.";
    public const string PendingMods = "after this match other mods or another mode begin";
    public static string UnknownCommand(string name) => $"Unknown command '{name}'. 'help' shows all.";
    public static string CommandUsage(string usage) => $"Use it like this: {usage}";
    public static string CommandFailed(string reason) => $"This did not work: {reason}";
    public static string ReloadNeedsRestart(IEnumerable<string> names) => $"Only a restart of the server changes: {string.Join(", ", names)}";
    public static string Kicked(string name) => $"{name} was removed. They can join again, a new password prevents that.";
    public static string NoSuchPlayer(string name) => $"There is no player '{name}'. 'players' shows all.";
    public static string SeveralPlayers(string name, IEnumerable<string> found) => $"'{name}' fits to several: {string.Join(", ", found)}";
    public static string IsBot(string name) => $"{name} is a bot. Change their number with: rule bots <n>";
    public static string SayTooLong(int max) => $"Too long, a line has at most {max} characters.";
    public static string MapNow(string map) => $"A new match begins on {map}.";
    public static string MapAfter(string map) => $"The next match is played on {map}.";
    public static string RuleSet(string name, double value) => $"{name} = {Number(value)}. {NextRound}";
    public static string RuleLimits(RuleValue rule) => $"{rule.Name} is {Number(rule.Value)}. Standard {Number(rule.Default)}, allowed {Number(rule.Min)} to {Number(rule.Max)}.";
    public static string RuleOutside(RuleValue rule) => $"{rule.Name} has to be between {Number(rule.Min)} and {Number(rule.Max)}.";
    public static string NeedsRuleNumber(string value) => $"'{value}' is not a number. on, off and default are possible, too.";
    public static string NoSuchRule(string name) => $"There is no rule '{name}' in this mode. 'rules' shows all.";
    public static string RuleLine(RuleValue rule, int width) =>
        $"  {rule.Name.PadRight(width)} {Number(rule.Value),8}{(rule.Value == rule.Default ? " " : "*")}  standard {Number(rule.Default)}, {Number(rule.Min)} to {Number(rule.Max)}";
    public const string RulesFooter = "* differs from the standard";
    public static string Fits(string text, IEnumerable<string> found) => $"'{text}' fits to several: {string.Join(", ", found)}";
    public static string Banned(string weapon) => $"{weapon} is not allowed any more. {NextRound}";
    public static string Allowed(string weapon) => $"{weapon} is allowed. {NextRound}";
    public static string NotInThisMode(string weapon, string mode) => $"{mode} never allows {weapon}. Other modes do.";
    public static string AlwaysAllowed(string weapon) => $"{weapon} cannot be banned, everybody keeps it for close combat.";
    public static string ListLine(string mark, string id, string more) => $"  {mark} {id}{(more.Length > 0 ? $"  {more}" : "")}";
    public const string MapsFooter = "* now";
    public const string WeaponsFooter = "x not allowed";
    public const string ModsFooter = "* active, + will be switched on, - will be switched off";
    public static string BrokenMod(string reason) => $"does not work: {reason}";
    public static string Trusted(string checksum) => $"C# library {checksum[..8]}... may run until the server stops. For always add it to \"trustedMods\" in the file.";
    public static string AddressLine(string name, int port, TimeSpan time) =>
        $"SubnetZero {Protocol.GameVersion} \"{name}\", port {port}, running for {(int)time.TotalHours}:{time.Minutes:00}:{time.Seconds:00}";
    public static string MatchLine(string mode, string map) => $"mode {mode}, map {map}";
    public static string PlayersLine(int players, int max, int bots) => $"players {players} of {max}, bots {bots}";
    public static string TickLine(ServerStatus status, int tickRate) => string.Create(CultureInfo.InvariantCulture,
        $"tick {status.AverageTickMilliseconds:F2} ms on average, {status.WorstTickMilliseconds:F2} ms at most, {1000.0 / tickRate:F1} ms available, {status.LateTicks} skipped");
    public static string TrafficLine(ServerStatus status, long modBytes) => string.Create(CultureInfo.InvariantCulture,
        $"sends {status.BytesPerSecond / 1024.0:F0} KiB/s to players, {modBytes / 1048576.0:F1} MiB of mods so far");
    public static string PlayerLine(ConnectedPlayer player) =>
        $"  {player.Entry.PlayerId,4}  {player.Entry.Name,-TextRules.MaxPlayerNameLength}  {Team(player.Entry.Team),-4}  {player.Entry.Kills,3} kills  {player.Entry.Deaths,3} deaths  "
        + (player.Entry.IsBot ? "bot" : $"{player.Entry.PingMilliseconds,3} ms  {player.Address}{(player.Playing ? "" : "  (loading)")}");
    public static string HelpLine(string usage, string text, int width) => $"  {usage.PadRight(width)}  {text}";

    public static string Number(double value) => Math.Round(value, 3).ToString("0.###", CultureInfo.InvariantCulture);

    private static string Team(byte team) => team switch { 1 => "blue", 2 => "red", _ => "" };

    private static string But(string value) => value.Length > 0 ? $", but is {(value.Length > 60 ? $"{value[..60]}..." : value)}" : "";
}
