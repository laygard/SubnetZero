using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using SubnetZero.ModApi;

namespace SubnetZero.DedicatedServer;

/// <summary>The command line. Remembers the changes, because they also win when the file is read again later.</summary>
internal sealed record StartOptions
{
    public const string DefaultFile = "server.json";

    /// <summary>Short names for the settings that are needed most.</summary>
    private static readonly Dictionary<string, string> m_Short = new()
    {
        ["--name"] = "serverName",
        ["--password"] = "password",
        ["--players"] = "maxPlayers",
        ["--bots"] = "bots",
        ["--port"] = "port",
        ["--mode"] = "modeId",
        ["--map"] = "mapId",
        ["--mods"] = "mods",
        ["--mods-folder"] = "modsFolders",
        ["--csharp-mods-folder"] = "csharpModsFolders",
        ["--trust"] = "trustedMods",
        ["--log"] = "logFile",
    };

    public bool Help { get; private init; }

    /// <summary>File to write, or null.</summary>
    public string? Init { get; private init; }

    /// <summary>Null without a file.</summary>
    public string? ConfigFile { get; private init; }

    public double? Seconds { get; private init; }

    private IReadOnlyList<(string Name, string Value)> Settings { get; init; } = [];
    private IReadOnlyList<(string Name, string Value)> Rules { get; init; } = [];

    /// <exception cref="ConfigException">An option does not exist or is not complete.</exception>
    public static StartOptions Parse(IReadOnlyList<string> args)
    {
        var problems = new List<string>();
        var settings = new List<(string, string)>();
        var rules = new List<(string, string)>();
        var options = new StartOptions();
        for (int i = 0; i < args.Count; i++)
        {
            string option = args[i];
            bool hasValue = i + 1 < args.Count && !args[i + 1].StartsWith("--", System.StringComparison.Ordinal);
            if (option is "--help" or "-h" or "/?")
            {
                options = options with { Help = true };
                continue;
            }

            if (option == "--init")
            {
                options = options with { Init = hasValue ? args[++i] : DefaultFile };
                continue;
            }

            if (!m_Short.ContainsKey(option) && option is not ("--config" or "--seconds" or "--set" or "--rule"))
            {
                problems.Add(Texts.UnknownOption(option));
                i += hasValue ? 1 : 0;
                continue;
            }

            if (!hasValue)
            {
                problems.Add(Texts.MissingValue(option));
                continue;
            }

            string value = args[++i];
            switch (option)
            {
                case "--config":
                    options = options with { ConfigFile = value };
                    break;
                case "--seconds" when double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out double seconds):
                    options = options with { Seconds = seconds };
                    break;
                case "--seconds":
                    problems.Add(Texts.BadSeconds(value));
                    break;
                case "--set" or "--rule":
                    int equals = value.IndexOf('=');
                    if (equals <= 0)
                    {
                        problems.Add(Texts.NeedsEquals(option));
                        break;
                    }

                    (option == "--set" ? settings : rules).Add((value[..equals].Trim(), value[(equals + 1)..].Trim()));
                    break;
                default:
                    settings.Add((m_Short[option], value));
                    break;
            }
        }

        if (problems.Count > 0)
        {
            throw new ConfigException(problems);
        }

        return options with
        {
            Settings = settings,
            Rules = rules,
            ConfigFile = options.ConfigFile ?? (File.Exists(DefaultFile) ? DefaultFile : null),
        };
    }

    /// <summary>Reads the file, then the command line, loads the mods and checks everything.</summary>
    /// <exception cref="ConfigException">With all problems.</exception>
    /// <exception cref="ModException">The mods do not work.</exception>
    public (ServerConfig Config, ModContent Content, IReadOnlyList<string> Warnings) Load()
    {
        var reader = new ConfigReader();
        if (ConfigFile is not null)
        {
            reader.ReadFile(ConfigFile);
        }

        foreach ((string name, string value) in Settings)
        {
            reader.Set(name, value);
        }

        foreach ((string name, string value) in Rules)
        {
            reader.SetRule(name, value);
        }

        reader.CheckValues();
        ThrowIfWrong(reader);
        ModContent content = ModFolders.Load(reader.Config, reader.Config.Mods);
        reader.CheckContent(content);
        ThrowIfWrong(reader);
        return (reader.Config, content, reader.Warnings);
    }

    private static void ThrowIfWrong(ConfigReader reader)
    {
        if (reader.Problems.Count > 0)
        {
            throw new ConfigException(reader.Problems.Distinct().ToList());
        }
    }
}
