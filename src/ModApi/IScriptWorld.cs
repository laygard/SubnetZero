using System.Collections.Generic;
using System.Numerics;
using SubnetZero.Core;

namespace SubnetZero.ModApi;

/// <summary>What scripts see of a player. Changes take effect immediately.</summary>
public interface IScriptPlayer
{
    ushort Id { get; }
    string Name { get; }
    byte Team { get; set; }
    bool Alive { get; }
    int Health { get; set; }
    int Kills { get; set; }
    int Deaths { get; set; }
    Vector3 Position { get; set; }
    Vector3 Velocity { get; set; }
    float Yaw { get; }
    float Pitch { get; }
    bool OnGround { get; }
    bool Crouching { get; }
    MovementModifiers Modifiers { get; set; }

    /// <summary>Id of the weapon in the hands.</summary>
    string Weapon { get; }

    void Hurt(int damage, IScriptPlayer? attacker);

    void Respawn();

    /// <summary>Returns false if the weapon does not exist.</summary>
    bool Give(string weaponId);

    void Notice(string text);

    /// <summary>A permanent line on the screen. An empty text removes it.</summary>
    void Hud(string key, string text);

    void ShowMenu(int number, string title, IReadOnlyList<string> items);

    void PlaySound(string file, float volume);
}

public sealed record EntityDescription(
    string Shape, string? Model, Vector3 Size, string Color, Vector3 Position, Vector3 Velocity, float Gravity, double Lifetime);

public interface IScriptEntity
{
    ushort Id { get; }
    bool Exists { get; }
    Vector3 Position { get; set; }
    Vector3 Velocity { get; set; }

    void Remove();
}

public readonly record struct ScriptHit(Vector3 Position, float Distance, IScriptPlayer? Player);

/// <summary>The part of the game that scripts can reach. Everything goes through here, nothing else is accessible.</summary>
public interface IScriptWorld
{
    double Time { get; }
    int Teams { get; }
    string Phase { get; }
    IReadOnlyList<IScriptPlayer> Players { get; }
    IReadOnlyDictionary<string, double> Settings { get; }

    /// <param name="seconds">0 for a phase without a time limit.</param>
    void StartPhase(string name, double seconds);

    /// <param name="winner">Player id or team number, 0 for a draw.</param>
    void Finish(ushort winner);

    void Restart();

    int GetTeamScore(int team);

    void AddTeamScore(int team, int points);

    ScriptHit Raycast(Vector3 origin, Vector3 direction, float range, IScriptPlayer? ignore);

    IScriptEntity? Spawn(EntityDescription description);

    void PlaySoundAt(string file, Vector3 position, float distance);

    void DrawLine(Vector3 from, Vector3 to, string color, double seconds);

    /// <summary>Adds a key binding for all players. Returns its number, or null if there are too many.</summary>
    int? RegisterAction(string id, string nameKey, string defaultKey);

    void Log(string modId, string text);
}
