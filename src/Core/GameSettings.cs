using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace SubnetZero.Core;

/// <summary>How weapons are loaded.</summary>
public enum ReloadRule : byte
{
    Usual,

    /// <summary>The next round comes straight out of the reserve, until nothing is left.</summary>
    Never,

    /// <summary>A magazine holds one round, so every shot is followed by a reload.</summary>
    OneRound,
}

/// <summary>Movement values. The server sends them to clients so both sides simulate the same way.</summary>
public sealed record MovementSettings
{
    public float RunSpeed { get; init; } = 5.5f;
    public float WalkSpeed { get; init; } = 2.8f;
    public float CrouchSpeed { get; init; } = 2.2f;
    public float GroundAcceleration { get; init; } = 60f;
    public float AirAcceleration { get; init; } = 12f;
    public float JumpSpeed { get; init; } = 5.6f;
    public float Gravity { get; init; } = 15f;
    public float MaxFallSpeed { get; init; } = 40f;

    /// <summary>
    /// 0 without the rule <see cref="GameSettings.TacticalReload"/>, otherwise <see cref="GameSettings.EmptyReloadExtra"/>. Not a movement, but
    /// both sides have to calculate with it in the same way. The server fills it in.
    /// </summary>
    public float TacticalReload { get; init; }

    /// <summary>Factor for the time every reload takes. The server fills it in from <see cref="GameSettings.ReloadTime"/>, for the same reason.</summary>
    public float ReloadTime { get; init; } = 1;

    /// <summary>The same for <see cref="GameSettings.EndlessAmmo"/>.</summary>
    [JsonIgnore]
    public bool EndlessAmmo { get; init; }

    /// <summary>The same for <see cref="GameSettings.Reloading"/>.</summary>
    [JsonIgnore]
    public ReloadRule Reloading { get; init; }
}

/// <summary>All rules of a match. 32 players is a default, not a technical limit.</summary>
public sealed record GameSettings
{
    public const int RecommendedPlayersWithoutDedicatedServer = 32;

    public string ServerName { get; init; } = "SubnetZero";
    public string Password { get; init; } = "";
    public string MapId { get; init; } = "base:arena";
    public string ModeId { get; init; } = "base:deathmatch";
    public int MaxPlayers { get; init; } = 16;

    /// <summary>Number of bots, or of players and bots together if <see cref="BotsFillUp"/> is set.</summary>
    public int Bots { get; init; }

    /// <summary>A bot leaves for everybody who joins.</summary>
    public bool BotsFillUp { get; init; } = true;

    /// <summary>0 = easy, 1 = medium, 2 = hard, 3 = mixed, 4 = hardcore.</summary>
    public int BotSkill { get; init; } = 1;

    public int TickRate { get; init; } = 64;
    public int SnapshotEveryTicks { get; init; } = 2;
    public int MaxHealth { get; init; } = 100;
    public float RespawnSeconds { get; init; } = 1.5f;
    public float SpawnProtectionSeconds { get; init; } = 1f;

    /// <summary>The match ends when a player or team has this many kills. 0 means no limit.</summary>
    public int KillLimit { get; init; } = 30;

    /// <summary>0 means no limit.</summary>
    public int TimeLimitSeconds { get; init; } = 600;

    /// <summary>Changed rules, common ones and those of the mode. Everything that is missing keeps its default.</summary>
    public IReadOnlyDictionary<string, double> Rules { get; init; } = new Dictionary<string, double>();

    public float ResultSeconds { get; init; } = 10f;

    /// <summary>How long the awards of the evening are shown. After a match the next one waits for that.</summary>
    public float EveningSeconds { get; init; } = 60f;
    public bool FriendlyFire { get; init; }

    /// <summary>Teams that differ by two or more are made equal again, and nobody can choose the larger one.</summary>
    public bool BalanceTeams { get; init; } = true;

    /// <summary>Factor for the damage of long falls, 0 for none.</summary>
    public float FallDamage { get; init; } = 1;

    /// <summary>How many surprises lie around on the map, such as mines and presents. 0 for none.</summary>
    public int Traps { get; init; }

    /// <summary>Explosions open walls where the map allows it. They stand again when the next round begins.</summary>
    public bool BreakableWalls { get; init; } = true;

    /// <summary>How many power-ups and curses float over the map. 0 for none.</summary>
    public int PowerUps { get; init; }

    /// <summary>How long what they do lasts.</summary>
    public float PowerUpSeconds { get; init; } = 12;

    /// <summary>Weapons do little damage, but every hit does something funny to the victim for a while.</summary>
    public bool FunnyHits { get; init; }

    /// <summary>Percent of the usual damage that is left with <see cref="FunnyHits"/>.</summary>
    public float FunnyHitsDamage { get; init; } = 25;

    /// <summary>How long one of these effects lasts.</summary>
    public float FunnyHitsSeconds { get; init; } = 6;

    /// <summary>Whoever dies first may do funny things to those who still live.</summary>
    public bool Watcher { get; init; }

    /// <summary>How long the Watcher stays out in modes where everybody comes back.</summary>
    public float WatcherSeconds { get; init; } = 25;

    /// <summary>How long what the Watcher does lasts.</summary>
    public float WatcherEffectSeconds { get; init; } = 10;

    /// <summary>Whether animals live on maps that have a place for them. They do not get in anybody's way.</summary>
    public bool Animals { get; init; } = true;

    /// <summary>Whether the water rises on maps that have some, see <see cref="WaterPlan"/>.</summary>
    public bool Water { get; init; } = true;

    /// <summary>Percent of the usual speed of its whole course.</summary>
    public float WaterSpeed { get; init; } = 100;

    /// <summary>How long somebody can hold the breath.</summary>
    public float AirSeconds { get; init; } = 12;

    /// <summary>Without air a full life ends within this time.</summary>
    public float DrownSeconds { get; init; } = 7;

    /// <summary>Bullets only hurt at the head. Knives and explosions work as always.</summary>
    public bool HeadshotOnly { get; init; }

    /// <summary>Percent of the time that the weapons themselves name for reloading. Hands and sounds follow it.</summary>
    public float ReloadTime { get; init; } = 90;

    /// <summary>The rounds left in a dropped magazine are lost, and an empty weapon takes longer to reload than one with a round in the chamber.</summary>
    public bool TacticalReload { get; init; }

    /// <summary>The reserve of a weapon never gets less. Grenades and thrown knives always do.</summary>
    public bool EndlessAmmo { get; init; }

    /// <summary>Whether weapons have to be reloaded, and how often. A number of <see cref="ReloadRule"/>.</summary>
    public int Reloading { get; init; }

    /// <summary>With <see cref="TacticalReload"/>: how much longer an empty weapon takes, as a share of the usual time.</summary>
    public float EmptyReloadExtra { get; init; } = 0.12f;

    /// <summary>Every so many seconds another gravity, from moon to heavy planet. 0 for always the same.</summary>
    public float GravityChangeSeconds { get; init; }

    /// <summary>0 = as the map is, 1 = day, 2 = night, 3 = random for each match. The server decides, so that everybody sees the same.</summary>
    public int TimeOfDay { get; init; }

    /// <summary>On a map with a red alarm it never ends: the usual lamps are off, only red emergency light is left, and no button stops it.</summary>
    public bool PermanentAlarm { get; init; }

    /// <summary>One of <see cref="WeatherChoice"/>. The server decides, so that everybody sees and hears the same.</summary>
    public int Weather { get; init; }

    /// <summary>0 = never, 1 = where the mode allows it, 2 = also for the dead while a round goes on.</summary>
    public int KillCam { get; init; } = 1;

    /// <summary>How much of the time before a death is shown again.</summary>
    public float KillCamSeconds { get; init; } = 3;

    /// <summary>How many grenades every life begins with where weapons are free. 0 = there are none at all, also not in a shop.</summary>
    public int Grenades { get; init; } = 3;

    /// <summary>Percent of the radius that exploding grenades and projectiles name themselves. What everybody sees grows with it.</summary>
    public float ExplosionRadius { get; init; } = 100;

    /// <summary>Weapons nobody can get.</summary>
    public IReadOnlyList<string> BannedWeapons { get; init; } = [];

    /// <summary>Weapons that the mode does not allow by itself, but the host does.</summary>
    public IReadOnlyList<string> AllowedWeapons { get; init; } = [];

    /// <summary>Maps that follow one after the other. Empty for always the same.</summary>
    public IReadOnlyList<string> MapRotation { get; init; } = [];

    public bool RandomMapOrder { get; init; }
    public float MaxRewindSeconds { get; init; } = 0.25f;

    /// <summary>Megabytes per second for sending mods to players, so that a running game keeps its share of the network. 0 for no limit.</summary>
    public float ModMegabytesPerSecond { get; init; } = 60;

    /// <summary>How long the next match waits for players who are still loading new mods.</summary>
    public float ModWaitSeconds { get; init; } = 60;
    public MovementSettings Movement { get; init; } = new();

    /// <summary>Returns a copy with every value forced into a range the simulation can handle.</summary>
    public GameSettings Sanitized()
    {
        string name = TextRules.Clean(ServerName, TextRules.MaxServerNameLength);
        return this with
        {
            ServerName = name.Length == 0 ? "SubnetZero" : name,
            MaxPlayers = Math.Clamp(MaxPlayers, 2, ushort.MaxValue),
            Bots = Math.Clamp(Bots, 0, Math.Clamp(MaxPlayers, 2, ushort.MaxValue)),
            BotSkill = Math.Clamp(BotSkill, 0, Core.BotSkill.Beginner),
            Grenades = Math.Clamp(Grenades, 0, 8),
            ExplosionRadius = Math.Clamp(ExplosionRadius, 50f, 200f),
            TickRate = Math.Clamp(TickRate, 20, 128),
            SnapshotEveryTicks = Math.Clamp(SnapshotEveryTicks, 1, 8),
            MaxHealth = Math.Clamp(MaxHealth, 1, 10000),
            SpawnProtectionSeconds = Math.Clamp(SpawnProtectionSeconds, 0f, 60f),
            KillLimit = Math.Clamp(KillLimit, 0, 10000),
            TimeLimitSeconds = Math.Clamp(TimeLimitSeconds, 0, 24 * 60 * 60),
            ResultSeconds = Math.Clamp(ResultSeconds, 1f, 120f),
            EveningSeconds = Math.Clamp(EveningSeconds, 15f, 600f),
            GravityChangeSeconds = Math.Clamp(GravityChangeSeconds, 0f, 600f),
            Traps = Math.Clamp(Traps, 0, 40),
            PowerUps = Math.Clamp(PowerUps, 0, 40),
            PowerUpSeconds = Math.Clamp(PowerUpSeconds, 3f, 60f),
            FunnyHitsDamage = Math.Clamp(FunnyHitsDamage, 1f, 100f),
            FunnyHitsSeconds = Math.Clamp(FunnyHitsSeconds, 1f, 30f),
            Reloading = Math.Clamp(Reloading, 0, (int)ReloadRule.OneRound),
            WatcherSeconds = Math.Clamp(WatcherSeconds, 10f, 120f),
            WatcherEffectSeconds = Math.Clamp(WatcherEffectSeconds, 3f, 30f),
            ReloadTime = Math.Clamp(ReloadTime, 50f, 200f),
            WaterSpeed = Math.Clamp(WaterSpeed, 25f, 400f),
            AirSeconds = Math.Clamp(AirSeconds, 3f, 60f),
            DrownSeconds = Math.Clamp(DrownSeconds, 1f, 60f),
            TimeOfDay = Math.Clamp(TimeOfDay, 0, Core.TimeOfDay.Random),
            Weather = Math.Clamp(Weather, 0, WeatherChoice.Random),
            KillCam = Math.Clamp(KillCam, 0, 2),
            KillCamSeconds = Math.Clamp(KillCamSeconds, 1f, 8f),
            RespawnSeconds = Math.Clamp(RespawnSeconds, 0f, 60f),
            MaxRewindSeconds = Math.Clamp(MaxRewindSeconds, 0f, 1f),
            ModMegabytesPerSecond = Math.Clamp(ModMegabytesPerSecond, 0f, 10000f),
            ModWaitSeconds = Math.Clamp(ModWaitSeconds, 0f, 600f),
        };
    }
}
