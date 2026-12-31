using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using SubnetZero.Core;

namespace SubnetZero.ModApi;

public sealed record ModManifest
{
    public required string Id { get; init; }
    public required string Version { get; init; }
    public required string ApiVersion { get; init; }
    public required string NameKey { get; init; }
    public IReadOnlyList<string> Dependencies { get; init; } = [];

    /// <summary>Only for mods with own C# code. They have to be in the folder "csharp_mods".</summary>
    [JsonPropertyName("csharp")]
    public CSharpInfo? CSharp { get; init; }
}

/// <summary>Something that can be bought or carried and is not a weapon.</summary>
public sealed record ItemInfo
{
    public required string Id { get; init; }
    public required string NameKey { get; init; }

    /// <summary>Digit in the menu for equipment, 0 if it cannot be bought.</summary>
    public int MenuPosition { get; init; }

    public int Price { get; init; }

    /// <summary>Protection it gives, 0 for none.</summary>
    public int Armor { get; init; }

    public bool Helmet { get; init; }
}

/// <summary>A ready-made set of rules for the host.</summary>
public sealed record PresetInfo
{
    public string Id { get; init; } = "";

    /// <summary>Key of a text, or simply a name for presets saved by players.</summary>
    public required string NameKey { get; init; }

    /// <summary>Mode it belongs to, or null if it fits all.</summary>
    public string? Mode { get; init; }

    public IReadOnlyDictionary<string, double> Rules { get; init; } = new Dictionary<string, double>();

    /// <summary>Weapons nobody can get.</summary>
    public IReadOnlyList<string> BannedWeapons { get; init; } = [];

    /// <summary>Weapons that are available although the mode does not allow them by itself.</summary>
    public IReadOnlyList<string> AllowedWeapons { get; init; } = [];
}

/// <summary>Rules of a mode that the core has to know. Everything else is decided by its script.</summary>
public sealed record GameModeInfo
{
    public required string Id { get; init; }
    public required string NameKey { get; init; }

    /// <summary>What the mode is about, in one or two sentences for the menu.</summary>
    public string? DescriptionKey { get; init; }

    /// <summary>0 for everybody against everybody, 2 for two teams.</summary>
    public int Teams { get; init; }

    /// <summary>False if the script puts everybody into a team. Then nobody can choose one, and the teams are not made equal.</summary>
    public bool TeamChoice { get; init; } = true;

    /// <summary>Keys of the names of both teams, if they are more than colors.</summary>
    public IReadOnlyList<string> TeamNames { get; init; } = [];

    /// <summary>Whether a single player wins, although there are teams. The script then names the player at the end.</summary>
    public bool PlayerWins { get; init; }

    /// <summary>Whether players start again by themselves after the respawn time.</summary>
    public bool Respawn { get; init; } = true;

    /// <summary>Whether everybody may choose weapons freely.</summary>
    public bool FreeWeapons { get; init; } = true;

    /// <summary>Whether players have money and can buy. The script decides when.</summary>
    public bool Shop { get; init; }

    /// <summary>Whether weapons fall to the ground and can be picked up.</summary>
    public bool Drops { get; init; }

    /// <summary>False if bots cannot play this mode. The host cannot add any then.</summary>
    public bool Bots { get; init; } = true;

    /// <summary>Settings whose sum is the number of bots, for modes that are played against them. The usual number of the host then does not count.</summary>
    public IReadOnlyList<string> BotSettings { get; init; } = [];

    /// <summary>How many bots the mode wants for itself, or null if the host decides that as usual.</summary>
    /// <param name="valueOf">The value of a setting.</param>
    public int? OwnBots(Func<SettingInfo, double> valueOf) =>
        BotSettings.Count == 0 ? null : (int)Settings.Where(setting => BotSettings.Contains(setting.Id)).Sum(setting => Math.Clamp(valueOf(setting), setting.Min, setting.Max));

    /// <summary>Whether kills stay a secret while the match runs: no messages, no numbers in the list of players.</summary>
    public bool Secret { get; init; }

    /// <summary>Where the replay of a death may be shown. Null if it follows from the other rules, and the host may allow more.</summary>
    public KillCamUse? KillCam { get; init; }

    /// <summary>False if the script lays down bodies of its own. Otherwise fallen players stay on the ground for a while, only as decoration.</summary>
    public bool Corpses { get; init; } = true;

    /// <summary>True if loose things never drift on water, because a moving one would give away who is real.</summary>
    public bool StillDecor { get; init; }

    /// <summary>Whether explosions leave everything still. For modes with disguised players: whatever moves would show who is only a thing.</summary>
    public bool Still { get; init; }

    /// <summary>Whether there are grenades. Without an answer they exist where weapons are bought or chosen freely.</summary>
    public bool? Grenades { get; init; }

    [JsonIgnore]
    public bool HasGrenades => Grenades ?? (Shop || FreeWeapons || LetsHostChooseShop);

    /// <summary>Whether everybody has some at the start of a life, as many as the rule "grenades" says.</summary>
    [JsonIgnore]
    public bool StartsWithGrenades => FreeWeapons && !Shop && HasGrenades;

    /// <summary>Weapons everybody starts with, if they are not chosen freely.</summary>
    public IReadOnlyList<string> StartWeapons { get; init; } = [];

    /// <summary>Not available unless the host allows them.</summary>
    public IReadOnlyList<string> BannedWeapons { get; init; } = [];

    /// <summary>Everybody looks like this character, so that nobody can be told apart. Null if figures follow the side or the choice of the player.</summary>
    public string? Character { get; init; }

    /// <summary>Whether weapons that are not meant seriously can be used.</summary>
    public bool PartyWeapons { get; init; } = true;

    public IReadOnlyList<SettingInfo> Settings { get; init; } = [];

    /// <summary>Settings for the last page before a match. A mode that names none shows its first ones.</summary>
    [JsonIgnore]
    public IReadOnlyList<SettingInfo> MainSettings =>
        Settings.Any(setting => setting.Main) ? [.. Settings.Where(setting => setting.Main)] : [.. Settings.Take(4)];

    /// <summary>Zones without which the mode makes no sense, for example "site_a". The menu does not offer other maps.</summary>
    public IReadOnlyList<string> NeedsZones { get; init; } = [];

    /// <summary>Id of the map this mode was made for. It comes first in the menu.</summary>
    public string? BestMap { get; init; }

    public bool IsPlayableOn(GameMap map) => NeedsZones.All(name => map.Zones.Any(zone => zone.Name == name));

    /// <summary>Common rules that have another standard in this mode. The host can still change them.</summary>
    public IReadOnlyDictionary<string, double> Rules { get; init; } = new Dictionary<string, double>();

    /// <summary>The rules that exist in every mode, with the standards of this one.</summary>
    [JsonIgnore]
    public IReadOnlyList<SettingInfo> CommonSettings =>
        [.. CommonRules.All.Select(rule => Rules.TryGetValue(rule.Id, out double standard) ? rule with { Default = standard } : rule)];

    /// <summary>The settings of the host, completed with the standards of this mode.</summary>
    public GameSettings Complete(GameSettings settings)
    {
        Dictionary<string, double> own = Rules.Where(rule => CommonRules.IsStandard(settings, rule.Key)).ToDictionary();
        return own.Count == 0 ? settings : CommonRules.Apply(settings, own);
    }

    public required string Script { get; init; }

    /// <summary>A mode with this setting has both: weapons are chosen freely, or bought if it is not 0.</summary>
    public const string ShopSetting = "shop";

    [JsonIgnore]
    public bool LetsHostChooseShop => Settings.Any(setting => setting.Id == ShopSetting);

    /// <summary>The mode as it is played with the choice of the host.</summary>
    public GameModeInfo WithShop(bool shop) => this with { Shop = shop, FreeWeapons = !shop, Drops = shop && Drops };

    [JsonIgnore]
    public bool HasTeams => Teams == 2;

    /// <summary>Whether players have a say in which team they are.</summary>
    [JsonIgnore]
    public bool ChoosesTeams => HasTeams && TeamChoice;

    /// <summary>What nobody can use, from the rules of the mode and the choice of the host.</summary>
    public bool Bans(Weapon weapon, IEnumerable<string> banned, IEnumerable<string> allowed) =>
        weapon.Reserved || (weapon.Party && !PartyWeapons) || banned.Contains(weapon.Id) || (BannedWeapons.Contains(weapon.Id) && !allowed.Contains(weapon.Id));
}

/// <summary>Surface of map boxes or a replacement for a material inside a model.</summary>
public sealed record MaterialInfo
{
    public string Id { get; init; } = "";
    public string? Color { get; init; }
    public string? Albedo { get; init; }
    public string? Normal { get; init; }

    /// <summary>For skins: how much of the pattern of the old picture stays visible in the new color, 0 to 1.</summary>
    public float Pattern { get; init; }

    /// <summary>Red: ambient occlusion, green: roughness, blue: metal, as in glTF.</summary>
    public string? Orm { get; init; }

    /// <summary>Optional grey picture, white is high. Joints then have real depth at high quality.</summary>
    public string? Height { get; init; }

    /// <summary>Meters between black and white in <see cref="Height"/>.</summary>
    public float Depth { get; init; } = 0.02f;

    /// <summary>0 to 1: how dark the lower half of the heights is, for joints between stones.</summary>
    public float Joints { get; init; }

    /// <summary>
    /// A sheet with pictures for painted parts of a map model, such as "wear". The model says with its texture coordinates which part of it is shown,
    /// and transparent places stay free.
    /// </summary>
    public bool Sheet { get; init; }

    /// <summary>For surfaces without a pattern: the picture is mixed with itself at other places, so nobody sees where it repeats.</summary>
    public bool Scatter { get; init; }

    /// <summary>Another material that shows through in places, such as bricks below plaster. From medium quality on.</summary>
    public string? Worn { get; init; }

    /// <summary>How much of the surface is like that, 0 to 1.</summary>
    public float WornShare { get; init; } = 0.3f;

    /// <summary>How much the colors of a map model turn the color of the picture, 0 to 1. They always change its brightness.</summary>
    public float Stain { get; init; } = 1;

    /// <summary>Fine roughness right in front of the eyes, 0 for smooth paint and polished metal.</summary>
    public float Grain { get; init; } = 1;

    public float Roughness { get; init; } = 0.9f;
    public float Metallic { get; init; }

    /// <summary>Size of one texture repetition in meters.</summary>
    public float Meters { get; init; } = 2;

    /// <summary>One of <see cref="SurfaceKind"/> in lower case, for steps and the marks of bullets.</summary>
    public string Surface { get; init; } = "concrete";

    /// <summary>One of <see cref="StepKind"/> in lower case, or null if steps sound as usual for the surface.</summary>
    public string? Steps { get; init; }

    /// <summary>
    /// Thickness of the boards in meters if walls of this material are hollow, such as crates. A bullet then has to get
    /// through two boards instead of the whole thing. 0 for solid walls.
    /// </summary>
    public float Boards { get; init; }

    /// <summary>How much harder than an ordinary wall it is for a bullet, meter by meter. Below 1 for wood and plaster.</summary>
    public float Density { get; init; } = 1;

    [JsonIgnore]
    public SurfaceKind Kind => Enum.Parse<SurfaceKind>(Surface, ignoreCase: true);

    [JsonIgnore]
    public StepKind StepKind => Steps is null ? StepKinds.Of(Kind) : Enum.Parse<StepKind>(Steps, ignoreCase: true);
}

public sealed record CharacterInfo
{
    public const string Attackers = "attackers";
    public const string Defenders = "defenders";

    public required string Id { get; init; }
    public required string NameKey { get; init; }
    public required string Model { get; init; }

    /// <summary>Optional model with the arms seen by the player: nodes "right", "left_long" and "left_short".</summary>
    public string? Arms { get; init; }

    /// <summary>As in <see cref="CharacterLook.Gloves"/>.</summary>
    public string? Gloves { get; init; }

    /// <summary>More people of the same kind. Every player gets one of them by number, so a team does not consist of twins.</summary>
    public IReadOnlyList<CharacterLook> Looks { get; init; } = [];

    /// <summary>"attackers" or "defenders" in modes with two teams, or null if the character fits both.</summary>
    public string? Side { get; init; }

    /// <summary>Only for scripts, see player:set_figure. Nobody can choose it.</summary>
    public bool Reserved { get; init; }

    /// <summary>Materials of the model that get the color of the team.</summary>
    public IReadOnlyList<string> TeamMaterials { get; init; } = [];

    /// <summary>What this player looks like. The same on every computer, because it only depends on the number of the player.</summary>
    public CharacterLook LookOf(ushort playerId) => playerId % (Looks.Count + 1) is > 0 and int number ? Looks[number - 1] : new CharacterLook { Model = Model, Arms = Arms, Gloves = Gloves };
}

/// <summary>One person of a character with several.</summary>
public sealed record CharacterLook
{
    public required string Model { get; init; }

    /// <summary>As in <see cref="CharacterInfo.Arms"/>.</summary>
    public string? Arms { get; init; }

    /// <summary>Other arms with the same gloves, whose large pictures these ones use as well.</summary>
    public string? Gloves { get; init; }
}

/// <summary>Changes only the look of a weapon or character.</summary>
public sealed record SkinInfo
{
    public required string Id { get; init; }
    public required string NameKey { get; init; }

    /// <summary>Id of a weapon or character.</summary>
    public required string Target { get; init; }

    /// <summary>Name of a material in the model, and what replaces it.</summary>
    public required IReadOnlyDictionary<string, MaterialInfo> Materials { get; init; }
}

public sealed record ScriptFile(string ModId, string Path, string Source);

/// <summary>Everything the active mods provide, merged. Client and server build the same object from the same files.</summary>
public sealed class ModContent
{
    public const string ApiVersion = "1";
    public const string BaseId = "base";

    private static readonly JsonSerializerOptions m_JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        MaxDepth = 32,
    };

    private readonly Dictionary<string, ModSource> m_Sources = [];
    private readonly Dictionary<string, GameMap> m_Maps = [];
    private readonly Dictionary<string, Dictionary<string, string>> m_Texts = [];

    private ModContent()
    {
    }

    public IReadOnlyList<ModManifest> Mods { get; private set; } = [];
    public WeaponCatalog Weapons { get; private set; } = null!;
    public IReadOnlyDictionary<string, GameMap> Maps => m_Maps;
    public IReadOnlyDictionary<string, GameModeInfo> Modes { get; private set; } = null!;
    public IReadOnlyDictionary<string, MaterialInfo> Materials { get; private set; } = null!;
    public IReadOnlyList<CharacterInfo> Characters { get; private set; } = [];
    public IReadOnlyList<SkinInfo> Skins { get; private set; } = [];
    public IReadOnlyList<ItemInfo> Items { get; private set; } = [];
    public IReadOnlyList<PresetInfo> Presets { get; private set; } = [];

    /// <summary>All kinds of loose decoration. Server and clients have them in the same order.</summary>
    public IReadOnlyList<DecorInfo> Decor { get; private set; } = [];

    /// <summary>General scripts of the mods, not those of game modes. Empty on clients.</summary>
    public IReadOnlyList<ScriptFile> Scripts { get; private set; } = [];

    /// <summary>Libraries of the active mods on this computer. Never filled from what a server sends.</summary>
    public IReadOnlyList<CSharpMod> CSharpMods { get; private set; } = [];

    /// <summary>Things two mods both want to decide. The later mod wins.</summary>
    public IReadOnlyList<string> Conflicts { get; private set; } = [];

    /// <summary>Identifies all transferable files. If it matches, client and server have the same content.</summary>
    public string Hash { get; private set; } = "";

    /// <summary>Loads mods in the given order, but always after the mods they depend on.</summary>
    public static ModContent Load(IEnumerable<ModSource> sources)
    {
        var content = new ModContent();
        try
        {
            content.LoadAll(sources.ToList());
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new ModException(exception.Message);
        }

        return content;
    }

    /// <summary>All mod folders below the given folders, for example the one of the game and the one of the user.</summary>
    public static IReadOnlyList<string> FindFolders(IEnumerable<string> roots) => roots
        .Where(Directory.Exists)
        .SelectMany(root => Directory.EnumerateDirectories(root))
        .Where(folder => File.Exists(Path.Combine(folder, "mod.json")))
        .GroupBy(folder => Path.GetFileName(folder)).Select(group => group.First())
        .OrderBy(folder => Path.GetFileName(folder) == BaseId ? 0 : 1).ThenBy(Path.GetFileName, StringComparer.Ordinal).ToList();

    /// <summary>Loads the base game and the chosen mods from their folders.</summary>
    /// <param name="codeRoots">Folders with mods that contain C# code. Only from there libraries are used.</param>
    public static ModContent LoadFolders(IEnumerable<string> roots, IEnumerable<string> enabled, IEnumerable<string>? codeRoots = null)
    {
        Dictionary<string, string> folders = FindFolders(roots).ToDictionary(folder => Path.GetFileName(folder)!);
        Dictionary<string, string> code = FindFolders(codeRoots ?? []).ToDictionary(folder => Path.GetFileName(folder)!);
        return Load(enabled.Prepend(BaseId).Distinct().Select(id => folders.TryGetValue(id, out string? folder) ? ModSource.FromFolder(folder)
            : code.TryGetValue(id, out folder) ? ModSource.FromFolder(folder, ModOrigin.CodeFolder) : throw new ModException($"The mod '{id}' is not installed.")));
    }

    /// <summary>The "mods" folder next to the program or, during development, in the repository.</summary>
    public static string? FindModsFolder(string start)
    {
        for (DirectoryInfo? folder = new(start); folder is not null; folder = folder.Parent)
        {
            // The second place is the one inside of an app on macOS.
            foreach (string candidate in (string[])[Path.Combine(folder.FullName, "mods"), Path.Combine(folder.FullName, "Resources", "mods")])
            {
                if (File.Exists(Path.Combine(candidate, BaseId, "mod.json")))
                {
                    return candidate;
                }
            }
        }

        return null;
    }

    /// <summary>Reads only what is needed to show a mod in a list.</summary>
    public static (ModManifest Manifest, string Name) Describe(string folder, string language)
    {
        string name = Path.GetFileName(folder);
        var source = new ModSource(name, [], _ => "");
        ModManifest manifest = Read<ModManifest>(source, "mod.json", ParseJson(source, "mod.json", ReadFile(Path.Combine(folder, "mod.json"))));
        foreach (string candidate in (string[])[language, "en"])
        {
            string path = Path.Combine(folder, "loca", $"{candidate}.json");
            if (File.Exists(path) && ParseJson(source, path, ReadFile(path))[manifest.NameKey] is JsonValue value && value.TryGetValue(out string? text))
            {
                return (manifest, text);
            }
        }

        return (manifest, manifest.Id);
    }

    public string Text(string language, string key) =>
        m_Texts.GetValueOrDefault(language)?.GetValueOrDefault(key) ?? m_Texts.GetValueOrDefault("en")?.GetValueOrDefault(key) ?? key;

    public bool HasText(string language, string key) => m_Texts.GetValueOrDefault(language)?.ContainsKey(key) == true;

    /// <summary>Turns a reference such as "base:assets/x.png" into a file on this computer.</summary>
    public string Locate(string reference)
    {
        int colon = reference.IndexOf(':');
        return m_Sources[reference[..colon]].Locate(reference[(colon + 1)..]);
    }

    /// <summary>For files that nobody has to deliver.</summary>
    public bool Exists(string reference)
    {
        int colon = reference.IndexOf(':');
        return colon > 0 && m_Sources.TryGetValue(reference[..colon], out ModSource? source) && source.Files.Any(file => file.Path == reference[(colon + 1)..]);
    }

    public IReadOnlyList<(string Mod, ModFile File)> TransferableFiles() => Mods
        .SelectMany(mod => m_Sources[mod.Id].Files.Where(file => ModFileRules.IsTransferable(file.Path)).Select(file => (mod.Id, file))).ToList();

    private void LoadAll(List<ModSource> sources)
    {
        var manifests = new Dictionary<string, ModManifest>();
        foreach (ModSource source in sources)
        {
            ModManifest manifest = Read<ModManifest>(source, "mod.json", ReadJson(source, "mod.json"));
            if (!ModFileRules.IsValidId(manifest.Id))
            {
                throw new ModException($"{source.Id}: '{manifest.Id}' is not a valid mod id. Use a-z, 0-9, '-' and '_'.");
            }

            if (manifest.ApiVersion != ApiVersion)
            {
                throw new ModException($"{manifest.Id}: made for mod interface {manifest.ApiVersion}, this game offers {ApiVersion}");
            }

            if (!manifests.TryAdd(manifest.Id, manifest))
            {
                throw new ModException($"The mod '{manifest.Id}' is there twice.");
            }

            m_Sources[manifest.Id] = source;
        }

        Mods = SortByDependencies(manifests);
        CSharpMods = Mods.Where(mod => mod.CSharp is not null).Select(FindLibrary).OfType<CSharpMod>().ToList();
        Merge();
        Hash = CreateHash();
    }

    private CSharpMod? FindLibrary(ModManifest mod)
    {
        ModSource source = m_Sources[mod.Id];
        switch (source.Origin)
        {
            case ModOrigin.Network:
                return null;
            case ModOrigin.Folder:
                throw new ModException($"{mod.Id}: contains C# code. Such mods belong into the folder 'csharp_mods'.");
        }

        ModFile file = source.Files.FirstOrDefault(file => file.Path == mod.CSharp!.File && file.Path.EndsWith(".dll", StringComparison.Ordinal))
            ?? throw new ModException($"{mod.Id}: the library '{mod.CSharp!.File}' is missing");
        return new CSharpMod(mod.Id, mod.Version, source.Locate(file.Path), file.Sha256, mod.CSharp!.Runs);
    }

    private static List<ModManifest> SortByDependencies(Dictionary<string, ModManifest> manifests)
    {
        var sorted = new List<ModManifest>();
        var visiting = new HashSet<string>();
        void Visit(ModManifest mod)
        {
            if (sorted.Contains(mod))
            {
                return;
            }

            if (!visiting.Add(mod.Id))
            {
                throw new ModException($"The mods {string.Join(", ", visiting)} depend on each other in a circle.");
            }

            foreach (string dependency in mod.Dependencies)
            {
                Visit(manifests.GetValueOrDefault(dependency) ?? throw new ModException($"{mod.Id}: needs the mod '{dependency}', which is not active"));
            }

            visiting.Remove(mod.Id);
            sorted.Add(mod);
        }

        foreach (ModManifest mod in manifests.Values)
        {
            Visit(mod);
        }

        return sorted;
    }

    /// <summary>Things with solid parts become a piece of the maps they stand on, and their panes things of their own.</summary>
    private void AddFixtures()
    {
        foreach (DecorInfo decor in Decor)
        {
            if (decor.FindProblem() is string problem)
            {
                throw new ModException($"{decor.Id}: {problem}");
            }
        }

        foreach (string id in m_Maps.Keys.ToList())
        {
            m_Maps[id] = Guard(id, () => m_Maps[id].WithFixtures(Decor).WithMaterials(
                name => Materials.TryGetValue(name, out MaterialInfo? material) ? (Math.Clamp(material.Boards, 0, 1), Math.Clamp(material.Density, 0.05f, 100)) : (0, 1)));
            string? model = m_Maps[id].Model;
            m_Maps[id].WithPanes(() => string.IsNullOrEmpty(model) || !Exists(model) ? [] : PaneFinder.Read(Locate(model)),
                map => string.IsNullOrEmpty(model) || !Exists(model) ? new Outskirts() : PaneFinder.ReadOutskirts(Locate(model), map.EdgeMin, map.EdgeMax, GameMap.OutskirtsReach + 5));
        }

        Decor = [.. Decor, .. Decor.SelectMany(decor => decor.PaneTypes())];
    }

    private void Merge()
    {
        var conflicts = new List<string>();
        List<JsonObject> weapons = MergeKind("weapons", conflicts);
        Weapons = Guard("weapons", () => WeaponCatalog.Parse(new JsonArray([.. weapons]).ToJsonString()));
        foreach (JsonObject map in MergeKind("maps", conflicts))
        {
            string id = (string)map["id"]!;
            m_Maps[id] = Guard(id, () => GameMap.Parse(id, map.ToJsonString()));
        }

        Modes = MergeTyped<GameModeInfo>("gamemodes", conflicts).ToDictionary(mode => mode.Id);
        Materials = MergeTyped<MaterialInfo>("materials", conflicts).ToDictionary(material => material.Id);
        Characters = MergeTyped<CharacterInfo>("characters", conflicts);
        Skins = MergeTyped<SkinInfo>("skins", conflicts);
        Items = MergeTyped<ItemInfo>("items", conflicts);
        Presets = MergeTyped<PresetInfo>("presets", conflicts);
        Decor = MergeTyped<DecorInfo>("decor", conflicts);
        AddFixtures();
        Conflicts = conflicts;
        CheckReferences();

        var scripts = new List<ScriptFile>();
        foreach (ModManifest mod in Mods)
        {
            ModSource source = m_Sources[mod.Id];
            foreach (ModFile file in source.Files)
            {
                if (file.Path.StartsWith("scripts/", StringComparison.Ordinal) && file.Path.EndsWith(".lua", StringComparison.Ordinal))
                {
                    scripts.Add(new ScriptFile(mod.Id, file.Path, source.ReadText(file.Path)));
                }
                else if (file.Path.StartsWith("loca/", StringComparison.Ordinal))
                {
                    LoadTexts(source, file.Path);
                }
            }
        }

        Scripts = scripts;
        if (m_Maps.Count == 0 || Modes.Count == 0)
        {
            throw new ModException("The active mods contain no map or no game mode.");
        }
    }

    /// <summary>
    /// Reads all files of one kind. A file with "id" adds or replaces an entry,
    /// a file with "change" modifies single values of an existing one.
    /// </summary>
    private List<JsonObject> MergeKind(string folder, List<string> conflicts)
    {
        var entries = new List<JsonObject>();
        var changedBy = new Dictionary<string, string>();
        foreach (ModManifest mod in Mods)
        {
            ModSource source = m_Sources[mod.Id];
            foreach (ModFile file in source.Files.Where(file =>
                file.Path.StartsWith($"{folder}/", StringComparison.Ordinal) && file.Path.EndsWith(".json", StringComparison.Ordinal)))
            {
                JsonObject json = ReadJson(source, file.Path);
                ResolveReferences(json, mod.Id);
                bool isChange = json.ContainsKey("change");
                string id = (isChange ? json["change"] : json["id"]) is JsonValue value && value.TryGetValue(out string? text) ? text
                    : throw new ModException($"{mod.Id}/{file.Path}: needs an \"id\", or \"change\" with the id of something that exists");
                int index = entries.FindIndex(entry => (string)entry["id"]! == id);
                if (index < 0 && (isChange || !id.StartsWith($"{mod.Id}:", StringComparison.Ordinal)))
                {
                    throw new ModException(isChange
                        ? $"{mod.Id}/{file.Path}: '{id}' does not exist and cannot be changed"
                        : $"{mod.Id}/{file.Path}: new ids must start with '{mod.Id}:'");
                }

                if (index < 0)
                {
                    entries.Add(json);
                    continue;
                }

                string owner = id.Split(':')[0];
                if (changedBy.TryGetValue(id, out string? other) && other != mod.Id)
                {
                    conflicts.Add($"{id}: {other}, {mod.Id}");
                }

                if (owner != mod.Id)
                {
                    changedBy[id] = mod.Id;
                }

                if (!isChange)
                {
                    entries[index] = json;
                    continue;
                }

                json.Remove("change");
                // The curve would win over the simple value, so a mod that only knows the simple one takes it away.
                if (json.ContainsKey("damageKeptPer25m") && !json.ContainsKey("damageFalloff"))
                {
                    entries[index].Remove("damageFalloff");
                }

                foreach ((string key, JsonNode? node) in json.ToList())
                {
                    json.Remove(key);
                    entries[index][key] = node;
                }
            }
        }

        return entries;
    }

    private List<T> MergeTyped<T>(string folder, List<string> conflicts) => MergeKind(folder, conflicts)
        .Select(json => Guard((string)json["id"]!, () => json.Deserialize<T>(m_JsonOptions)!)).ToList();

    /// <summary>"assets/x.png" means a file of the same mod. Afterwards every reference names its mod.</summary>
    private static void ResolveReferences(JsonNode? node, string modId)
    {
        switch (node)
        {
            case JsonObject json:
                foreach ((string key, JsonNode? child) in json.ToList())
                {
                    if (child is JsonValue value && value.TryGetValue(out string? text) && IsLocalReference(text))
                    {
                        json[key] = $"{modId}:{text}";
                    }
                    else
                    {
                        ResolveReferences(child, modId);
                    }
                }

                break;
            case JsonArray array:
                for (int i = 0; i < array.Count; i++)
                {
                    if (array[i] is JsonValue value && value.TryGetValue(out string? text) && IsLocalReference(text))
                    {
                        array[i] = $"{modId}:{text}";
                    }
                    else
                    {
                        ResolveReferences(array[i], modId);
                    }
                }

                break;
        }
    }

    private static bool IsLocalReference(string text) =>
        text.StartsWith("assets/", StringComparison.Ordinal) || text.StartsWith("gamemodes/", StringComparison.Ordinal);

    private void CheckReferences()
    {
        void Check(string owner, string? reference)
        {
            if (reference is null)
            {
                return;
            }

            int colon = reference.IndexOf(':');
            if (colon < 0 || !m_Sources.TryGetValue(reference[..colon], out ModSource? source) || !source.Contains(reference[(colon + 1)..]))
            {
                throw new ModException($"{owner}: the file '{reference}' is missing");
            }
        }

        foreach (Weapon weapon in Weapons.All)
        {
            Check(weapon.Id, weapon.Model);
            foreach (string sound in weapon.Sounds.Values.SelectMany(files => files))
            {
                Check(weapon.Id, sound);
            }
        }

        foreach (MaterialInfo material in Materials.Values.Concat(Skins.SelectMany(skin => skin.Materials.Values)))
        {
            Check(material.Id, material.Albedo);
            Check(material.Id, material.Normal);
            Check(material.Id, material.Orm);
            Check(material.Id, material.Height);
            if (material.Worn is string worn && !Materials.ContainsKey(worn))
            {
                throw new ModException($"{material.Id}: the material '{worn}' does not exist");
            }

            if (!(material.Depth is >= 0 and <= 0.2f))
            {
                throw new ModException($"{material.Id}: 'depth' must be between 0 and 0.2");
            }

            if (!(material.Joints is >= 0 and <= 1))
            {
                throw new ModException($"{material.Id}: 'joints' must be between 0 and 1");
            }

            string[] kinds = Enum.GetNames<SurfaceKind>().Select(name => name.ToLowerInvariant()).ToArray();
            if (!kinds.Contains(material.Surface))
            {
                throw new ModException($"{material.Id}: the surface '{material.Surface}' does not exist. Possible: {string.Join(", ", kinds)}");
            }

            string[] steps = Enum.GetNames<StepKind>().Select(name => name.ToLowerInvariant()).ToArray();
            if (material.Steps is not null && !steps.Contains(material.Steps))
            {
                throw new ModException($"{material.Id}: the steps '{material.Steps}' do not exist. Possible: {string.Join(", ", steps)}");
            }
        }

        foreach (GameMap map in m_Maps.Values)
        {
            Check(map.Id, map.Light.Sky);
            Check(map.Id, map.Lawn?.Picture);
            foreach (string model in map.Details.Select(detail => detail.Model).Distinct())
            {
                Check(map.Id, model);
            }

            if (map.Looks.Values.Concat(map.Overlays.Select(overlay => overlay.Look)).Concat(map.Lawn is null ? [] : [map.Lawn.Look]).Concat(map.Forest is null ? [] : [map.Forest.Look]).FirstOrDefault(id => !Materials.ContainsKey(id)) is string look)
            {
                throw new ModException($"{map.Id}: the material '{look}' does not exist");
            }
        }

        foreach (GameModeInfo mode in Modes.Values)
        {
            string? missing = mode.StartWeapons.FirstOrDefault(id => Weapons.All.All(weapon => weapon.Id != id));
            if (missing is not null)
            {
                throw new ModException($"{mode.Id}: the weapon '{missing}' does not exist");
            }

            if (mode.BotSettings.FirstOrDefault(id => mode.Settings.All(setting => setting.Id != id)) is string absent)
            {
                throw new ModException($"{mode.Id}: 'botSettings' names '{absent}', which is not one of its settings");
            }

            if (mode.TeamNames.Count is not (0 or 2))
            {
                throw new ModException($"{mode.Id}: 'teamNames' needs a name for each of the two teams");
            }

            if (mode.Character is not null && Characters.All(character => character.Id != mode.Character))
            {
                throw new ModException($"{mode.Id}: the character '{mode.Character}' does not exist");
            }

            string? twice = mode.Settings.Select(setting => setting.Id).FirstOrDefault(id => CommonRules.All.Any(rule => rule.Id == id));
            if (twice is not null)
            {
                throw new ModException($"{mode.Id}: the name '{twice}' already belongs to a rule of the game");
            }

            if (mode.Rules.Keys.FirstOrDefault(id => CommonRules.All.All(rule => rule.Id != id)) is string unknown)
            {
                throw new ModException($"{mode.Id}: the rule '{unknown}' does not exist");
            }

            SettingInfo? wrong = mode.Settings.Concat(mode.CommonSettings).FirstOrDefault(setting => !(setting.Min <= setting.Default && setting.Default <= setting.Max));
            if (wrong is not null)
            {
                throw new ModException($"{mode.Id}: the default of '{wrong.Id}' is outside of its limits");
            }
        }

        foreach (CharacterInfo character in Characters)
        {
            Check(character.Id, character.Model);
            Check(character.Id, character.Arms);
            foreach (CharacterLook look in character.Looks)
            {
                Check(character.Id, look.Model);
                Check(character.Id, look.Arms);
                Check(character.Id, look.Gloves);
            }

            if (character.Side is not (null or CharacterInfo.Attackers or CharacterInfo.Defenders))
            {
                throw new ModException($"{character.Id}: the side '{character.Side}' does not exist, use '{CharacterInfo.Attackers}' or '{CharacterInfo.Defenders}'");
            }
        }

        foreach (DecorInfo decor in Decor)
        {
            Check(decor.Id, decor.Model);
        }

        HashSet<string> decorKinds = Decor.Select(decor => decor.Id).ToHashSet();
        foreach (GameMap map in Maps.Values)
        {
            if (map.Decor.Concat(map.Scenery).FirstOrDefault(thing => !decorKinds.Contains(thing.Type)) is MapDecor unknown)
            {
                throw new ModException($"{map.Id}: the decoration '{unknown.Type}' does not exist");
            }

            Check(map.Id, map.Model);
            string? missing = map.Boxes.Where(box => box.Build == BoxBuild.Wall).Select(box => box.Material).FirstOrDefault(name => !Materials.ContainsKey(name));
            if (missing is not null)
            {
                throw new ModException($"{map.Id}: the material '{missing}' does not exist");
            }
        }

        foreach (SkinInfo skin in Skins)
        {
            if (Weapons.All.All(weapon => weapon.Id != skin.Target) && Characters.All(character => character.Id != skin.Target))
            {
                throw new ModException($"{skin.Id}: the target '{skin.Target}' does not exist");
            }
        }
    }

    /// <summary>What a part of a map model is made of, by the name of its material. Null for signs, leaves and everything else that nobody can stand on or hit.</summary>
    public SurfaceKind? SurfaceOf(string material) => Materials.TryGetValue(material, out MaterialInfo? info) ? info.Kind : material switch
    {
        "water" => SurfaceKind.Water,
        "window" or "pane" or "lamp" or "glow" or "led" or "monitor" => SurfaceKind.Glass,
        _ => null,
    };

    /// <summary>How steps sound on a part of a map model, by the name of its material. Null if it is nothing special.</summary>
    public StepKind? StepsOf(string material) => Materials.TryGetValue(material, out MaterialInfo? info) ? info.StepKind : null;

    /// <summary>Source of a mode script. Only available where the mod is really installed.</summary>
    public ScriptFile ReadModeScript(GameModeInfo mode)
    {
        int colon = mode.Script.IndexOf(':');
        string modId = mode.Script[..Math.Max(colon, 0)];
        string path = mode.Script[(colon + 1)..];
        return m_Sources.TryGetValue(modId, out ModSource? source)
            ? new ScriptFile(modId, path, source.ReadText(path)) : throw new ModException($"{mode.Id}: the script '{mode.Script}' is missing");
    }

    private void LoadTexts(ModSource source, string path)
    {
        string language = Path.GetFileNameWithoutExtension(path);
        if (!m_Texts.TryGetValue(language, out Dictionary<string, string>? texts))
        {
            m_Texts[language] = texts = [];
        }

        foreach ((string key, string text) in Read<Dictionary<string, string>>(source, path, ReadJson(source, path)))
        {
            texts[key] = text;
        }
    }

    private static string ReadFile(string path)
    {
        try
        {
            return File.ReadAllText(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new ModException(exception.Message);
        }
    }

    private static JsonObject ReadJson(ModSource source, string path) => ParseJson(source, path, source.ReadText(path));

    private static JsonObject ParseJson(ModSource source, string path, string text)
    {
        try
        {
            var options = new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true, MaxDepth = 32 };
            return JsonNode.Parse(text, documentOptions: options) as JsonObject
                ?? throw new ModException($"{source.Id}/{path}: must contain an object in curly brackets");
        }
        catch (Exception exception) when (exception is JsonException or ArgumentException)
        {
            throw new ModException($"{source.Id}/{path}: {exception.Message}");
        }
    }

    private static T Read<T>(ModSource source, string path, JsonObject json) => Guard($"{source.Id}/{path}", () => json.Deserialize<T>(m_JsonOptions)!);

    private static T Guard<T>(string owner, Func<T> action)
    {
        try
        {
            return action();
        }
        catch (Exception exception) when (exception is JsonException or InvalidDataException or InvalidOperationException
            or KeyNotFoundException or FormatException or ArgumentException or NotSupportedException)
        {
            throw new ModException($"{owner}: {exception.Message}");
        }
    }

    private string CreateHash()
    {
        var text = new StringBuilder();
        foreach (ModManifest mod in Mods)
        {
            text.Append($"{mod.Id} {mod.Version}\n");
            foreach (ModFile file in m_Sources[mod.Id].Files.Where(file => ModFileRules.IsTransferable(file.Path)).OrderBy(file => file.Path, StringComparer.Ordinal))
            {
                text.Append($"{file.Path} {file.Sha256}\n");
            }
        }

        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text.ToString())));
    }
}
