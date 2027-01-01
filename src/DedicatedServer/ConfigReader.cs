using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.Json;
using SubnetZero.Core;
using SubnetZero.ModApi;

namespace SubnetZero.DedicatedServer;

/// <summary>
/// Collects settings from the file and then from the command line, which wins.
/// Every problem names the place, the setting and the reason.
/// </summary>
internal sealed class ConfigReader
{
    private const double FastestMovement = 1000;

    private static readonly PropertyInfo[] m_ServerProperties = typeof(ServerConfig).GetProperties(BindingFlags.Public | BindingFlags.Instance)
        .Where(property => property.Name != nameof(ServerConfig.Game)).ToArray();

    private static readonly Dictionary<string, (double Min, double Max)> m_ServerLimits = new()
    {
        [nameof(ServerConfig.Port)] = (0, ushort.MaxValue),
        [nameof(ServerConfig.LogMegabytes)] = (1, 10000),
        [nameof(ServerConfig.LogFiles)] = (1, 100),
    };

    /// <summary>Settings with paths. In the file they are relative to the file, on the command line to the current folder.</summary>
    private static readonly string[] m_Paths = [nameof(ServerConfig.ModsFolders), nameof(ServerConfig.CsharpModsFolders), nameof(ServerConfig.LogFile)];

    private readonly List<string> m_Problems = [];
    private readonly List<string> m_Warnings = [];

    /// <summary>Where the current value of a setting comes from.</summary>
    private readonly Dictionary<string, string> m_Places = new(StringComparer.OrdinalIgnoreCase);

    private ServerConfig m_Config = new();

    public static IReadOnlyList<PropertyInfo> ServerProperties => m_ServerProperties;

    public IReadOnlyList<string> Problems => m_Problems;

    /// <summary>Things that are probably not intended, but do no harm.</summary>
    public IReadOnlyList<string> Warnings => m_Warnings;

    public ServerConfig Config => m_Config;

    public static string NameOf(PropertyInfo property) => JsonNamingPolicy.CamelCase.ConvertName(property.Name);

    /// <exception cref="ConfigException">The file cannot be read at all.</exception>
    public void ReadFile(string path)
    {
        string json;
        try
        {
            json = File.ReadAllText(path);
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            throw new ConfigException([Texts.FileMissing(path)]);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            throw new ConfigException([Texts.FileUnreadable(path, exception.Message)]);
        }

        Read(json, Path.GetFileName(path), Path.GetDirectoryName(Path.GetFullPath(path))!);
    }

    /// <param name="source">Name of the file for messages.</param>
    /// <param name="folder">Relative paths start here.</param>
    /// <exception cref="ConfigException">This is not JSON.</exception>
    public void Read(string json, string source, string folder)
    {
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(json, new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
        }
        catch (JsonException exception)
        {
            throw new ConfigException([Texts.InvalidJson(source, (exception.LineNumber ?? 0) + 1, exception.Message.Contains("escape", StringComparison.Ordinal))]);
        }

        using (document)
        {
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                throw new ConfigException([Texts.NotAnObject(source)]);
            }

            Dictionary<string, int> lines = FindLines(json);
            string Place(string name) => Texts.Line(source, lines.GetValueOrDefault(name));
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (JsonProperty entry in document.RootElement.EnumerateObject())
            {
                if (!seen.Add(entry.Name))
                {
                    Report(Place(entry.Name), entry.Name, Texts.Twice);
                    continue;
                }

                if (entry.Value.ValueKind == JsonValueKind.Object)
                {
                    foreach (JsonProperty child in entry.Value.EnumerateObject())
                    {
                        m_Places[$"{entry.Name}.{child.Name}"] = Place($"{entry.Name}.{child.Name}");
                    }
                }

                Set(Place(entry.Name), entry.Name, entry.Value, folder);
            }
        }
    }

    /// <summary>A setting from the command line. Lists are separated by commas.</summary>
    public void Set(string name, string text)
    {
        Type? type = Find(name)?.PropertyType;
        object value = text;
        if (type == typeof(IReadOnlyList<string>))
        {
            value = text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        }
        else if (type == typeof(bool) || type == typeof(int) || type == typeof(float))
        {
            value = ParseNumber(text) is double number ? type == typeof(bool) ? number >= 0.5 : number : text;
        }

        Set(Texts.CommandLine, name, JsonSerializer.SerializeToElement(value), Environment.CurrentDirectory);
    }

    /// <summary>A single rule from the command line.</summary>
    public void SetRule(string name, string text)
    {
        if (ParseNumber(text) is not double value)
        {
            Report(Texts.CommandLine, name, Texts.NeedsNumber(text));
            return;
        }

        m_Places[$"rules.{name}"] = Texts.CommandLine;
        SetGame(m_Config.Game with { Rules = new Dictionary<string, double>(m_Config.Game.Rules) { [name] = value } });
    }

    /// <summary>Numbers as people write them, also "on" and "off".</summary>
    public static double? ParseNumber(string text) => text.ToLowerInvariant() switch
    {
        "on" or "true" or "yes" => 1,
        "off" or "false" or "no" => 0,
        _ => double.TryParse(text.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out double number) && double.IsFinite(number) ? number : null,
    };

    /// <summary>Checks everything that does not depend on the mods. Call it when all sources have been read.</summary>
    public void CheckValues()
    {
        foreach (PropertyInfo property in m_ServerProperties.Where(property => m_ServerLimits.ContainsKey(property.Name)))
        {
            CheckLimits(NameOf(property), Convert.ToDouble(property.GetValue(m_Config), CultureInfo.InvariantCulture), m_ServerLimits[property.Name]);
        }

        foreach (PropertyInfo property in RuleBook.GameProperties.Where(RuleBook.IsNumber))
        {
            CheckLimits(NameOf(property), RuleBook.Number(property, m_Config.Game), RuleBook.Limits(property, m_Config.Game));
            if (RuleBook.RuleOfProperty.TryGetValue(property.Name, out SettingInfo? rule) && m_Config.Game.Rules.ContainsKey(rule.Id) && m_Places.ContainsKey(NameOf(property)))
            {
                m_Warnings.Add(Texts.Problem(PlaceOf(NameOf(property)), NameOf(property), Texts.AlsoInRules(rule.Id)));
            }
        }

        string name = m_Config.Game.ServerName;
        if (name.Length == 0 || TextRules.Clean(name, TextRules.MaxServerNameLength) != name)
        {
            Report("serverName", Texts.BadServerName(TextRules.MaxServerNameLength));
        }

        foreach (string checksum in m_Config.TrustedMods.Where(checksum => checksum.Length != 64 || !checksum.All(char.IsAsciiHexDigit)))
        {
            Report("trustedMods", Texts.BadChecksum(checksum));
        }

        foreach (string folder in m_Config.ModsFolders.Where(folder => !Directory.Exists(folder)))
        {
            Report("modsFolders", Texts.FolderMissing(folder));
        }

        foreach (string folder in m_Config.CsharpModsFolders.Where(folder => !Directory.Exists(folder)))
        {
            Report("csharpModsFolders", Texts.FolderMissing(folder));
        }
    }

    /// <summary>Checks everything that comes from mods: modes, maps, weapons and rules.</summary>
    public void CheckContent(ModContent content)
    {
        GameSettings game = m_Config.Game;
        if (!content.Maps.ContainsKey(game.MapId))
        {
            Report("mapId", Texts.Unknown(game.MapId, content.Maps.Keys));
        }

        foreach (string map in game.MapRotation.Where(map => !content.Maps.ContainsKey(map)))
        {
            Report("mapRotation", Texts.Unknown(map, content.Maps.Keys));
        }

        List<string> weapons = content.Weapons.All.Where(weapon => !weapon.Reserved).Select(weapon => weapon.Id).ToList();
        foreach ((string setting, IReadOnlyList<string> chosen) in new[] { ("bannedWeapons", game.BannedWeapons), ("allowedWeapons", game.AllowedWeapons) })
        {
            foreach (string weapon in chosen.Where(weapon => !weapons.Contains(weapon)))
            {
                Report(setting, Texts.Unknown(weapon, weapons));
            }
        }

        if (!content.Modes.TryGetValue(game.ModeId, out GameModeInfo? mode))
        {
            Report("modeId", Texts.Unknown(game.ModeId, content.Modes.Keys));
            return;
        }

        List<SettingInfo> rules = CommonRules.All.Concat(mode.Settings).ToList();
        foreach ((string name, double value) in game.Rules)
        {
            if (rules.FirstOrDefault(rule => rule.Id == name) is SettingInfo rule)
            {
                CheckLimits($"rules.{name}", value, (rule.Min, rule.Max));
            }
            else if (content.Modes.Values.Any(other => other.Settings.Any(setting => setting.Id == name)))
            {
                m_Warnings.Add(Texts.Problem(PlaceOf($"rules.{name}"), $"rules.{name}", Texts.RuleOfOtherMode(mode.Id)));
            }
            else
            {
                Report($"rules.{name}", Texts.Unknown(name, rules.Select(known => known.Id)));
            }
        }
    }

    private static PropertyInfo? Find(string name) => m_ServerProperties.Concat(RuleBook.GameProperties)
        .FirstOrDefault(property => property.Name.Equals(name, StringComparison.OrdinalIgnoreCase));

    private void Set(string place, string name, JsonElement value, string folder)
    {
        if (Find(name) is not PropertyInfo property)
        {
            Report(place, name, Texts.UnknownSetting(Closest(name)));
            return;
        }

        m_Places[name] = place;
        try
        {
            object converted = ConvertValue(property, value);
            if (m_Paths.Contains(property.Name))
            {
                converted = converted is string path ? FullPath(folder, path) : ((IReadOnlyList<string>)converted).Select(entry => FullPath(folder, entry)).ToArray();
            }

            if (property.DeclaringType == typeof(ServerConfig))
            {
                m_Config = m_Config with { };
                property.SetValue(m_Config, converted);
            }
            else
            {
                SetGame(RuleBook.With(m_Config.Game, property, converted));
            }
        }
        catch (FormatException exception)
        {
            Report(place, name, exception.Message);
        }
    }

    private void SetGame(GameSettings game) => m_Config = m_Config with { Game = game };

    private static string FullPath(string folder, string path) => path.Length == 0 ? "" : Path.GetFullPath(path, folder);

    /// <exception cref="FormatException">With the reason as message.</exception>
    private static object ConvertValue(PropertyInfo property, JsonElement value)
    {
        // A wrong password must not appear in a message, somebody may copy that into a chat.
        string shown = property.Name == nameof(GameSettings.Password) ? "" : value.GetRawText();
        Type type = property.PropertyType;
        if (type == typeof(string))
        {
            return value.ValueKind == JsonValueKind.String ? value.GetString()! : throw new FormatException(Texts.NeedsText(shown));
        }

        if (type == typeof(bool))
        {
            return value.ValueKind is JsonValueKind.True or JsonValueKind.False ? value.GetBoolean() : throw new FormatException(Texts.NeedsBool(shown));
        }

        if (type == typeof(int))
        {
            double number = ReadNumber(value);
            return number == Math.Floor(number) && Math.Abs(number) <= int.MaxValue ? (int)number : throw new FormatException(Texts.NeedsWholeNumber(shown));
        }

        if (type == typeof(float))
        {
            return (float)ReadNumber(value);
        }

        if (type == typeof(IReadOnlyList<string>))
        {
            return value.ValueKind == JsonValueKind.Array && value.EnumerateArray().All(entry => entry.ValueKind == JsonValueKind.String)
                ? value.EnumerateArray().Select(entry => entry.GetString()!).ToArray() : throw new FormatException(Texts.NeedsList(shown));
        }

        if (value.ValueKind != JsonValueKind.Object)
        {
            throw new FormatException(Texts.NeedsObject(shown));
        }

        return type == typeof(MovementSettings) ? ReadMovement(value) : ReadRules(value);
    }

    private static double ReadNumber(JsonElement value) => value.ValueKind == JsonValueKind.Number && value.TryGetDouble(out double number) && double.IsFinite(number)
        ? number : throw new FormatException(Texts.NeedsNumber(value.GetRawText()));

    private static Dictionary<string, double> ReadRules(JsonElement value)
    {
        var rules = new Dictionary<string, double>();
        foreach (JsonProperty rule in value.EnumerateObject())
        {
            // Yes and no is a number for rules, but nobody should have to know that.
            rules[rule.Name] = rule.Value.ValueKind switch
            {
                JsonValueKind.True => 1,
                JsonValueKind.False => 0,
                JsonValueKind.Number => ReadNumber(rule.Value),
                _ => throw new FormatException(Texts.Inside(rule.Name, Texts.NeedsNumber(rule.Value.GetRawText()))),
            };
        }

        return rules;
    }

    private static MovementSettings ReadMovement(JsonElement value)
    {
        var movement = new MovementSettings();
        // The others are not numbers. The server fills them in from its rules.
        PropertyInfo[] properties = [.. typeof(MovementSettings).GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(property => property.PropertyType == typeof(float))];
        foreach (JsonProperty entry in value.EnumerateObject())
        {
            PropertyInfo property = properties.FirstOrDefault(property => property.Name.Equals(entry.Name, StringComparison.OrdinalIgnoreCase))
                ?? throw new FormatException(Texts.Inside(entry.Name, Texts.Unknown(entry.Name, properties.Select(NameOf))));
            double number = entry.Value.ValueKind == JsonValueKind.Number ? ReadNumber(entry.Value) : -1;
            property.SetValue(movement, number is >= 0 and <= FastestMovement ? (float)number
                : throw new FormatException(Texts.Inside(entry.Name, Texts.OutsideLimits(entry.Value.GetRawText(), 0, FastestMovement))));
        }

        return movement;
    }

    private void CheckLimits(string name, double value, (double Min, double Max) limits)
    {
        // Settings that cannot be read have a message already.
        if (value < limits.Min || value > limits.Max)
        {
            Report(name, Texts.OutsideLimits(Texts.Number(value), limits.Min, limits.Max));
        }
    }

    private string PlaceOf(string name) => m_Places.GetValueOrDefault(name) ?? m_Places.GetValueOrDefault(name.Split('.')[0]) ?? "";

    private void Report(string name, string reason) => Report(PlaceOf(name), name, reason);

    private void Report(string place, string name, string reason) => m_Problems.Add(Texts.Problem(place, name, reason));

    /// <summary>Line numbers of all names in the first two levels.</summary>
    private static Dictionary<string, int> FindLines(string json)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(json);
        var reader = new Utf8JsonReader(bytes, new JsonReaderOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
        var lines = new Dictionary<string, int>();
        string parent = "";
        int line = 1;
        int position = 0;
        while (reader.Read())
        {
            for (; position < reader.TokenStartIndex; position++)
            {
                line += bytes[position] == '\n' ? 1 : 0;
            }

            if (reader.TokenType == JsonTokenType.PropertyName && reader.CurrentDepth <= 2)
            {
                string name = reader.GetString()!;
                parent = reader.CurrentDepth == 1 ? name : parent;
                lines[reader.CurrentDepth == 1 ? name : $"{parent}.{name}"] = line;
            }
        }

        return lines;
    }

    /// <summary>The setting that was probably meant, or null.</summary>
    private static string? Closest(string name) => m_ServerProperties.Concat(RuleBook.GameProperties).Select(NameOf)
        .Select(known => (Name: known, Distance: Distance(known.ToLowerInvariant(), name.ToLowerInvariant())))
        .Where(entry => entry.Distance <= 3).OrderBy(entry => entry.Distance).Select(entry => entry.Name).FirstOrDefault();

    /// <summary>How many letters have to be changed, added or removed.</summary>
    private static int Distance(string a, string b)
    {
        int[] row = Enumerable.Range(0, b.Length + 1).ToArray();
        for (int i = 1; i <= a.Length; i++)
        {
            int corner = row[0];
            row[0] = i;
            for (int j = 1; j <= b.Length; j++)
            {
                int above = row[j];
                row[j] = Math.Min(Math.Min(above, row[j - 1]) + 1, corner + (a[i - 1] == b[j - 1] ? 0 : 1));
                corner = above;
            }
        }

        return row[b.Length];
    }
}
