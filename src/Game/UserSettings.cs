using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using Godot;
using SubnetZero.Core;
using SubnetZero.ModApi;

namespace SubnetZero.Game;

/// <summary>What the host has changed for one mode.</summary>
public sealed class HostRules
{
    public Dictionary<string, double> Values { get; set; } = [];
    public HashSet<string> Banned { get; set; } = [];

    /// <summary>What the mode would not allow by itself.</summary>
    public HashSet<string> Allowed { get; set; } = [];

    public int Count => Values.Count + Banned.Count + Allowed.Count;
}

/// <summary>Personal settings and the last used host values. Passwords are deliberately not saved.</summary>
public sealed class UserSettings
{
    private const string FilePath = "user://settings.json";

    private static readonly JsonSerializerOptions m_JsonOptions = new() { WriteIndented = true };

    public string PlayerName { get; set; } = "";
    public string Language { get; set; } = "";
    public float MouseSensitivity { get; set; } = 1f;
    public bool FullScreen { get; set; }

    /// <summary>0 to 1, of everything.</summary>
    public float Volume { get; set; } = 0.8f;

    /// <summary>0 to 1, of rain and thunder compared to everything else.</summary>
    public float RainVolume { get; set; } = 0.8f;

    /// <summary>Degrees from top to bottom, without aiming.</summary>
    public float FieldOfView { get; set; } = 62;

    /// <summary>Pictures only when the screen is ready for them.</summary>
    public bool VSync { get; set; } = true;

    /// <summary>Most pictures per second, 0 for no limit.</summary>
    public int MaxFps { get; set; }
    public string HostName { get; set; } = "";
    public int HostMaxPlayers { get; set; } = 16;
    public string HostMode { get; set; } = "base:deathmatch";
    public string HostMap { get; set; } = "base:arena";
    public int HostKillLimit { get; set; } = 30;
    public int HostTimeMinutes { get; set; } = 10;
    public int HostBots { get; set; } = 8;
    public bool HostBotsFillUp { get; set; } = true;

    /// <summary>0 = easy, 1 = medium, 2 = hard, 3 = mixed, 4 = hardcore.</summary>
    public int HostBotSkill { get; set; } = 1;

    /// <summary>Maps that follow one after the other, in this order.</summary>
    public List<string> HostMaps { get; set; } = [];

    public bool HostRandomMaps { get; set; }

    /// <summary>Changed rules for each mode.</summary>
    public Dictionary<string, HostRules> HostRules { get; set; } = [];

    /// <summary>Random number that lets a server recognize this player after a lost connection.</summary>
    public ulong PlayerKey { get; set; }
    public string Primary { get; set; } = "";
    public string Secondary { get; set; } = "";
    public string Melee { get; set; } = "";

    /// <summary>Ids of weapons and equipment, see <see cref="Net.Loadouts"/>.</summary>
    public List<List<string>> Loadouts { get; set; } = [];

    /// <summary>0 = low, 1 = medium, 2 = high, 3 = ultra.</summary>
    public int Quality { get; set; } = 1;

    /// <summary>What was changed by hand below the quality, see <see cref="GraphicsParts"/>.</summary>
    public Dictionary<string, int> GraphicsChanges { get; set; } = [];

    /// <summary>Both together.</summary>
    [JsonIgnore]
    public GraphicsChoice Graphics
    {
        get => new(Quality, GraphicsChanges);
        set => (Quality, GraphicsChanges) = (value.Quality, new(value.Changes));
    }

    /// <summary>0 = none, 1 = little, 2 = normal, 3 = much, 4 = extreme.</summary>
    public int Blood { get; set; } = 1;

    /// <summary>How long the fallen stay on the ground. 0 lets them vanish at once.</summary>
    public int CorpseSeconds { get; set; } = 20;
    public int MaxCorpses { get; set; } = 16;

    /// <summary>How long empty cases stay on the ground. 0 lets them vanish soon after they have landed.</summary>
    public int CaseSeconds { get; set; } = 60;

    // What does not stay is still seen for a few seconds.

    /// <summary>Pieces of walls and of things that have broken.</summary>
    public bool DebrisStays { get; set; } = true;
    public bool ShardsStay { get; set; } = true;

    /// <summary>Bullet holes, broken surfaces and soot.</summary>
    public bool MarksStay { get; set; } = true;

    /// <summary>Stains on walls and on the ground.</summary>
    public bool BloodStays { get; set; } = true;

    /// <summary>Whether nothing but the fallen stays. Those have a setting of their own.</summary>
    public bool IsTidy() => CaseSeconds == 0 && !DebrisStays && !ShardsStay && !MarksStay && !BloodStays;

    public void Tidy() => (CaseSeconds, DebrisStays, ShardsStay, MarksStay, BloodStays) = (0, false, false, false, false);

    /// <summary>How much of the own death is shown again: 0 = nothing, 1 = what fits before the next life, 2 = all of it.</summary>
    public int KillCam { get; set; } = 2;

    /// <summary>One of <see cref="HeadshotSounds.Choices"/>.</summary>
    public string HeadshotSound { get; set; } = HeadshotSounds.Standard;

    /// <summary>One of <see cref="FanfareSounds.Choices"/>.</summary>
    public string FanfareSound { get; set; } = FanfareSounds.Standard;

    /// <summary>What happens at several kills in a row, see <see cref="StreakAnnouncer"/>: 0 = nothing, 1 = only the words on the screen, 2 = with the voice.</summary>
    public int KillStreaks { get; set; } = StreakAnnouncer.Voice;

    /// <summary>How many of 100 deaths look or sound less serious.</summary>
    public int FunnyFallPercent { get; set; } = 15;
    public int ScreamPercent { get; set; } = 15;

    /// <summary>Legs below the camera when looking down. Off, because raised knees still look like cut pipes.</summary>
    public bool ShowOwnLegs { get; set; }

    /// <summary>Ids of the switched on mods, without the base game.</summary>
    public List<string> Mods { get; set; } = [];

    /// <summary>Checksums of C# libraries the player has agreed to, with the name of the mod.</summary>
    public Dictionary<string, string> TrustedLibraries { get; set; } = [];

    /// <summary>Pass on mods of a server to other players there.</summary>
    public bool ShareMods { get; set; } = true;

    /// <summary>Space for mods received from servers. 0 for no limit.</summary>
    public int ModCacheMegabytes { get; set; } = 4096;

    /// <summary>A server that needs more than this is not joined. 0 for no limit.</summary>
    public int ModDownloadMegabytes { get; set; } = 1024;

    public string Character { get; set; } = "";

    /// <summary>Chosen skin for each weapon or character.</summary>
    public Dictionary<string, string> Skins { get; set; } = [];

    /// <summary>Which grenades to start with where weapons are free, the last choice first.</summary>
    public List<string> Grenades { get; set; } = [];

    /// <summary>Which standard keys <see cref="ActionKeys"/> was last checked against. 0 = from before the quick throw.</summary>
    public int KeyStandard { get; set; }

    /// <summary>Changed keys by the id of the action, see <see cref="KeyBindings"/>. Actions of mods have the name of the mod in front.</summary>
    public Dictionary<string, string> ActionKeys { get; set; } = [];

    // ---------- Display ----------

    /// <summary>1 is the size it was designed for.</summary>
    public float HudScale { get; set; } = 1;

    /// <summary>How dark the plates behind the texts are.</summary>
    public float HudOpacity { get; set; } = 0.76f;

    /// <summary>Number in <see cref="HudTheme.Accents"/>, or the one after them for the color of the team.</summary>
    public int HudAccent { get; set; }

    /// <summary>Number in <see cref="HudTheme.Palettes"/>, for people who see some colors badly.</summary>
    public int HudPalette { get; set; }

    public bool HudContrast { get; set; }

    /// <summary>Strength of the red edge after a hit and with little health. 0 switches it off.</summary>
    public float HudRedEdge { get; set; } = 1;

    /// <summary>Number in <see cref="HudTheme.CrosshairColors"/>.</summary>
    public int CrosshairColor { get; set; }

    // In pixels of a screen with 1080 lines.
    public float CrosshairThickness { get; set; } = 2;
    public float CrosshairLength { get; set; } = 10;
    public float CrosshairGap { get; set; } = 4;
    public bool CrosshairOutline { get; set; } = true;
    public bool CrosshairDot { get; set; }

    private static string SystemLanguage => OS.GetLocaleLanguage() == "de" ? "de" : "en";

    public static UserSettings Load()
    {
        UserSettings settings = new();
        if (Godot.FileAccess.FileExists(FilePath))
        {
            try
            {
                settings = JsonSerializer.Deserialize<UserSettings>(Godot.FileAccess.GetFileAsString(FilePath)) ?? settings;
            }
            catch (JsonException exception)
            {
                GD.PushWarning($"Settings are damaged and will be reset: {exception.Message}");
            }
        }

        settings.PlayerName = TextRules.Clean(settings.PlayerName, TextRules.MaxPlayerNameLength);
        if (settings.PlayerName.Length == 0)
        {
            string user = TextRules.Clean(System.Environment.UserName, TextRules.MaxPlayerNameLength);
            settings.PlayerName = user.Length > 0 ? user : "Player";
        }

        settings.HostName = TextRules.Clean(settings.HostName, TextRules.MaxServerNameLength);
        if (settings.HostName.Length == 0)
        {
            settings.HostName = "SubnetZero";
        }

        if (string.IsNullOrEmpty(settings.Language))
        {
            settings.Language = SystemLanguage;
        }

        settings.MouseSensitivity = Math.Clamp(settings.MouseSensitivity, 0.1f, 10f);
        settings.GraphicsChanges ??= [];
        settings.Graphics = settings.Graphics.Repaired();
        settings.KillCam = Math.Clamp(settings.KillCam, 0, 2);
        settings.KillStreaks = Math.Clamp(settings.KillStreaks, StreakAnnouncer.Off, StreakAnnouncer.Voice);
        settings.HeadshotSound = HeadshotSounds.Repaired(settings.HeadshotSound);
        settings.FanfareSound = FanfareSounds.Repaired(settings.FanfareSound);
        settings.Blood = Math.Clamp(settings.Blood, 0, 4);
        settings.CorpseSeconds = Math.Clamp(settings.CorpseSeconds, 0, 300);
        settings.CaseSeconds = Math.Clamp(settings.CaseSeconds, 0, 300);
        settings.MaxCorpses = Math.Clamp(settings.MaxCorpses, 0, 64);
        settings.FunnyFallPercent = Math.Clamp(settings.FunnyFallPercent, 0, 100);
        settings.ScreamPercent = Math.Clamp(settings.ScreamPercent, 0, 100);
        settings.Mods ??= [];
        settings.TrustedLibraries ??= [];
        settings.ModCacheMegabytes = Math.Clamp(settings.ModCacheMegabytes, 0, 1_000_000);
        settings.ModDownloadMegabytes = Math.Clamp(settings.ModDownloadMegabytes, 0, 1_000_000);
        settings.Skins ??= [];
        settings.HostRules ??= [];
        settings.HostMaps ??= [];
        settings.HostBots = Math.Clamp(settings.HostBots, 0, 64);
        settings.HostBotSkill = Math.Clamp(settings.HostBotSkill, 0, BotSkill.Beginner);
        settings.PlayerKey = settings.PlayerKey == 0 ? (ulong)Random.Shared.NextInt64(1, long.MaxValue) : settings.PlayerKey;
        // Whatever is not a key would leave an action without one.
        settings.ActionKeys = (settings.ActionKeys ?? []).Where(entry => entry.Value is not null && KeyInput.Exists(entry.Value)).ToDictionary();
        if (settings.KeyStandard < 2)
        {
            KeyBindings.KeepChosen(settings.ActionKeys);
            settings.KeyStandard = 2;
        }

        settings.Grenades = (settings.Grenades ?? []).Where(id => id is not null).Take(Net.GrenadeSet.Most).ToList();
        settings.FixLoadouts();
        settings.LimitDisplay();
        settings.HostKillLimit = Math.Clamp(settings.HostKillLimit, 0, 10000);
        settings.HostTimeMinutes = Math.Clamp(settings.HostTimeMinutes, 0, 1440);
        settings.HostMaxPlayers = Math.Clamp(settings.HostMaxPlayers, 2, ushort.MaxValue);
        return settings;
    }

    /// <summary>Always as many loadouts as there are keys, with something in them at the first start.</summary>
    public void FixLoadouts()
    {
        Loadouts ??= [];
        if (Loadouts.Count == 0)
        {
            // Something to start with.
            Loadouts.Add(["base:rifle_allround", "base:vest_helmet", "base:grenade_frag", "base:grenade_flash"]);
            Loadouts.Add(["base:rifle_heavy", "base:vest_helmet", "base:grenade_smoke"]);
            Loadouts.Add(["base:sniper_heavy", "base:pistol_revolver", "base:vest"]);
            Loadouts.Add(["base:smg_compact", "base:vest", "base:grenade_flash"]);
        }

        Loadouts = Loadouts.Take(Net.Loadouts.Count).Select(entry => entry ?? []).ToList();
        while (Loadouts.Count < Net.Loadouts.Count)
        {
            Loadouts.Add([]);
        }
    }

    /// <summary>The file can be edited by hand, and nobody should end up with an invisible display.</summary>
    private void LimitDisplay()
    {
        Volume = Limit(Volume, 0, 1, 0.8f);
        RainVolume = Limit(RainVolume, 0, 1, 0.8f);
        FieldOfView = Limit(FieldOfView, 50, 85, 62);
        MaxFps = MaxFps <= 0 ? 0 : Math.Clamp(MaxFps, 30, 1000);
        HudScale = Limit(HudScale, 0.7f, 1.4f, 1);
        HudOpacity = Limit(HudOpacity, 0.1f, 1, 0.76f);
        HudRedEdge = Limit(HudRedEdge, 0, 1.5f, 1);
        HudAccent = Math.Clamp(HudAccent, 0, HudTheme.Accents.Length);
        HudPalette = Math.Clamp(HudPalette, 0, HudTheme.Palettes.Length - 1);
        CrosshairColor = Math.Clamp(CrosshairColor, 0, HudTheme.CrosshairColors.Length - 1);
        CrosshairThickness = Limit(CrosshairThickness, 1, 8, 2);
        CrosshairLength = Limit(CrosshairLength, 0, 30, 10);
        CrosshairGap = Limit(CrosshairGap, 0, 30, 4);
    }

    /// <summary>Everything as it was after the installation.</summary>
    public static UserSettings Standard() => new() { Language = SystemLanguage };

    private static float Limit(float value, float min, float max, float standard) => float.IsFinite(value) ? Math.Clamp(value, min, max) : standard;

    public void Save()
    {
        using Godot.FileAccess? file = Godot.FileAccess.Open(FilePath, Godot.FileAccess.ModeFlags.Write);
        if (file is null)
        {
            GD.PushWarning($"Settings could not be saved: {Godot.FileAccess.GetOpenError()}");
            return;
        }

        file.StoreString(JsonSerializer.Serialize(this, m_JsonOptions));
    }

    public static string PresetFolder => ProjectSettings.GlobalizePath("user://presets");

    /// <summary>Presets saved by the player or received as a file from somebody else.</summary>
    public IReadOnlyList<PresetInfo> LoadPresets()
    {
        var presets = new List<PresetInfo>();
        if (!Directory.Exists(PresetFolder))
        {
            return presets;
        }

        foreach (string file in Directory.GetFiles(PresetFolder, "*.json").Order(StringComparer.Ordinal))
        {
            try
            {
                if (JsonSerializer.Deserialize<PresetInfo>(File.ReadAllText(file), m_JsonOptions) is { NameKey: not null, Rules: not null, BannedWeapons: not null } preset)
                {
                    presets.Add(preset with { NameKey = TextRules.Clean(preset.NameKey, 24) });
                }
            }
            catch (Exception exception) when (exception is JsonException or IOException or UnauthorizedAccessException)
            {
                GD.PushWarning($"{file}: {exception.Message}");
            }
        }

        return presets;
    }

    public void SavePreset(PresetInfo preset)
    {
        string name = string.Concat(preset.NameKey.ToLowerInvariant().Select(letter => char.IsAsciiLetterOrDigit(letter) ? letter : '_'));
        try
        {
            Directory.CreateDirectory(PresetFolder);
            File.WriteAllText(System.IO.Path.Combine(PresetFolder, $"{name}.json"), JsonSerializer.Serialize(preset, m_JsonOptions));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            GD.PushWarning($"Preset could not be saved: {exception.Message}");
        }
    }

    public void Apply()
    {
        Loca.SetLanguage(Language);
        ApplySound();
        ApplyScreen(true);
    }

    public void ApplySound() => AudioServer.SetBusVolumeDb(0, Volume <= 0.001f ? -80 : Mathf.LinearToDb(Volume * Volume));

    /// <param name="window">Also the size of the window. That flickers, so only do it when it has changed.</param>
    public void ApplyScreen(bool window)
    {
        Engine.MaxFps = MaxFps;
        if (DisplayServer.GetName() == "headless")
        {
            return;
        }

        DisplayServer.WindowSetVsyncMode(VSync ? DisplayServer.VSyncMode.Enabled : DisplayServer.VSyncMode.Disabled);
        if (window)
        {
            DisplayServer.WindowSetMode(FullScreen ? DisplayServer.WindowMode.Fullscreen : DisplayServer.WindowMode.Maximized);
        }
    }
}
