using System;

namespace SubnetZero.Core;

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
}

/// <summary>The single placeholder weapon of phase 1. Real weapons become data files in phase 3.</summary>
public sealed record TestWeaponSettings
{
    public int BodyDamage { get; init; } = 34;
    public int HeadDamage { get; init; } = 100;
    public int FireIntervalTicks { get; init; } = 10;
    public float Range { get; init; } = 200f;
}

/// <summary>All rules of a match. 32 players is a default, not a technical limit.</summary>
public sealed record GameSettings
{
    public const int RecommendedPlayersWithoutDedicatedServer = 32;

    public string ServerName { get; init; } = "SubnetZero";
    public string Password { get; init; } = "";
    public string MapId { get; init; } = "testhall";
    public string ModeId { get; init; } = "test";
    public int MaxPlayers { get; init; } = 16;
    public int TickRate { get; init; } = 64;
    public int SnapshotEveryTicks { get; init; } = 2;
    public int MaxHealth { get; init; } = 100;
    public float RespawnSeconds { get; init; } = 3f;
    public float MaxRewindSeconds { get; init; } = 0.25f;
    public MovementSettings Movement { get; init; } = new();
    public TestWeaponSettings Weapon { get; init; } = new();

    /// <summary>Returns a copy with every value forced into a range the simulation can handle.</summary>
    public GameSettings Sanitized()
    {
        string name = TextRules.Clean(ServerName, TextRules.MaxServerNameLength);
        return this with
        {
            ServerName = name.Length == 0 ? "SubnetZero" : name,
            MaxPlayers = Math.Clamp(MaxPlayers, 2, ushort.MaxValue),
            TickRate = Math.Clamp(TickRate, 20, 128),
            SnapshotEveryTicks = Math.Clamp(SnapshotEveryTicks, 1, 8),
            MaxHealth = Math.Clamp(MaxHealth, 1, 10000),
            RespawnSeconds = Math.Clamp(RespawnSeconds, 0f, 60f),
            MaxRewindSeconds = Math.Clamp(MaxRewindSeconds, 0f, 1f),
        };
    }
}
