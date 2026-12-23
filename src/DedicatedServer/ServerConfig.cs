using System;
using System.Collections.Generic;
using SubnetZero.Core;
using SubnetZero.Net;

namespace SubnetZero.DedicatedServer;

/// <summary>Everything from the file and the command line. The names of these properties are the names in the file.</summary>
internal sealed record ServerConfig
{
    /// <summary>The rules. In the file they stand directly next to the settings below.</summary>
    public GameSettings Game { get; init; } = new();

    public int Port { get; init; } = Protocol.DefaultGamePort;

    /// <summary>Ids of the active mods, without the base game.</summary>
    public IReadOnlyList<string> Mods { get; init; } = [];

    /// <summary>Further folders with mods. The one next to the program is always used.</summary>
    public IReadOnlyList<string> ModsFolders { get; init; } = [];

    /// <summary>Folders with C# mods. Empty for "csharp_mods" next to the folder "mods".</summary>
    public IReadOnlyList<string> CsharpModsFolders { get; init; } = [];

    /// <summary>SHA-256 of C# libraries that may run.</summary>
    public IReadOnlyList<string> TrustedMods { get; init; } = [];

    /// <summary>Empty for none.</summary>
    public string LogFile { get; init; } = "";

    public int LogMegabytes { get; init; } = 10;

    /// <summary>Number of files including the current one.</summary>
    public int LogFiles { get; init; } = 5;
}

/// <summary>Something is wrong with the settings. Contains all problems at once, so nobody has to find them one by one.</summary>
internal sealed class ConfigException(IReadOnlyList<string> problems) : Exception(string.Join(Environment.NewLine, problems))
{
    public IReadOnlyList<string> Problems { get; } = problems;
}
