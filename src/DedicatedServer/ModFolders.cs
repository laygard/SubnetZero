using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SubnetZero.ModApi;

namespace SubnetZero.DedicatedServer;

/// <summary>Finds and loads mods in the folders from the settings.</summary>
internal static class ModFolders
{
    /// <exception cref="ModException">A mod is missing or does not work.</exception>
    public static ModContent Load(ServerConfig config, IEnumerable<string> mods) => ModContent.LoadFolders(Roots(config), mods, CodeRoots(config));

    /// <summary>Folders of all installed mods except the base game.</summary>
    public static IReadOnlyList<string> FindAll(ServerConfig config) => ModContent.FindFolders(Roots(config).Concat(CodeRoots(config)))
        .Where(folder => Path.GetFileName(folder) != ModContent.BaseId).ToList();

    private static List<string> Roots(ServerConfig config) => BaseFolder(config) is string folder
        ? config.ModsFolders.Prepend(folder).Distinct().SelectMany(root => (string[])[root, Path.Combine(root, "examples")]).ToList()
        : throw new ModException(Texts.BaseModMissing);

    private static IReadOnlyList<string> CodeRoots(ServerConfig config) => config.CsharpModsFolders.Count > 0 || BaseFolder(config) is not string folder
        ? config.CsharpModsFolders : [Path.Combine(Path.GetDirectoryName(Path.GetFullPath(folder))!, "csharp_mods")];

    /// <summary>One of the own folders can contain another base game. Usually it is the one next to the program.</summary>
    private static string? BaseFolder(ServerConfig config) =>
        config.ModsFolders.FirstOrDefault(folder => File.Exists(Path.Combine(folder, ModContent.BaseId, "mod.json"))) ?? ModContent.FindModsFolder(AppContext.BaseDirectory);
}
