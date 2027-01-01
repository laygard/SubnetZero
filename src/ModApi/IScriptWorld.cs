using System;
using System.Collections.Generic;
using System.Linq;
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
    /// <summary>In radians. Players only take it over from the server at the start of a life.</summary>
    float Yaw { get; set; }
    float Pitch { get; }
    bool OnGround { get; }
    bool Crouching { get; }
    MovementModifiers Modifiers { get; set; }

    /// <summary>Id of the weapon in the hands.</summary>
    string Weapon { get; }

    void Hurt(int damage, IScriptPlayer? attacker);

    void Respawn();

    /// <summary>Whoever is dead comes back in so many seconds, in modes where that happens by itself.</summary>
    void HoldRespawn(double seconds);

    int Armor { get; set; }
    bool Helmet { get; set; }
    int Money { get; set; }

    /// <summary>Stands still and cannot shoot.</summary>
    bool Frozen { get; set; }

    /// <summary>Holds the key for using things.</summary>
    bool Using { get; }

    /// <summary>Whether this player may buy right now.</summary>
    bool ShopOpen { get; set; }

    /// <summary>Name of the starting points this player uses. Empty for all.</summary>
    string SpawnGroup { get; set; }

    /// <summary>Things without a slot, such as a kit. Names of <see cref="ItemInfo"/> or own ones.</summary>
    ISet<string> Items { get; }

    bool IsBot { get; }

    /// <summary>Like the other one, for mods that were built before bots could hurry.</summary>
    void GoTo(Vector3? position, float radius, bool use, bool hold = false) => GoTo(position, radius, use, hold, false);

    /// <summary>Order for a bot. Null lets it decide itself. Does nothing for real players.</summary>
    /// <param name="hold">Stay there instead of going after opponents who get out of sight.</param>
    /// <param name="hurry">Together with hold: runs there whatever happens and only shoots on the way.</param>
    void GoTo(Vector3? position, float radius, bool use, bool hold, bool hurry);

    /// <summary>How well a bot plays, with the numbers of <see cref="GameSettings.BotSkill"/>. Null for what the host has chosen. Does nothing for real players.</summary>
    void SetSkill(int? level)
    {
    }

    /// <summary>Buys something as if the player had chosen it in the menu.</summary>
    bool Buy(string id);

    /// <summary>Returns false if the weapon does not exist or there is no room.</summary>
    bool Give(string weaponId);

    /// <summary>From the next equipment on only these weapons, whatever the player has chosen. Null for the usual ones.</summary>
    void SetLoadout(IReadOnlyList<string>? weapons)
    {
    }

    /// <summary>Looks like this character from now on. Null for the one that fits the player and the side.</summary>
    void SetFigure(string? character)
    {
    }

    /// <summary>Back to the weapons everybody starts with, without armor and items.</summary>
    void ResetInventory();

    /// <summary>Full ammunition for all weapons.</summary>
    void Refill();

    /// <summary>Starts again at another place but keeps everything that is carried.</summary>
    void Relocate();

    /// <summary>Puts the player out of the game until the next start, without counting a death.</summary>
    void Bench();

    /// <summary>Everybody sees this model instead of the player, and hits count for its size. Null ends it. It also ends with every new start.</summary>
    void Disguise(string? model, Vector3 size);

    /// <summary>Looks like something else, because of a script or of an effect.</summary>
    bool Disguised { get; }

    /// <summary>Everybody sees a model on the body of this player, for example a flag on the back. Null takes it away. It also ends with the life.</summary>
    /// <param name="part">Own name for it, so that one player can wear several things.</param>
    void Wear(string part, WornDescription? thing);

    /// <summary>The next lives begin close to this place, on maps where the group of starting points does not exist. Null for anywhere.</summary>
    Vector3? SpawnNear { get; set; }

    /// <summary>Covers the whole screen of this player with one color. 0 seconds takes it away.</summary>
    void CoverScreen(string color, double seconds);

    void Notice(string text);

    /// <summary>A line in the list at the edge of the screen.</summary>
    void Message(string text);

    /// <summary>Begins an effect, again with the same name renews it, null ends it. A new life begins without any.</summary>
    void SetEffect(string id, EffectDescription? effect);

    /// <summary>0 if the player does not have it.</summary>
    double EffectSecondsLeft(string id);

    /// <summary>Only for bots: fetches something nearby and then does again what <c>GoTo</c> says.</summary>
    void Detour(Vector3 position, double seconds);

    /// <summary>A permanent line on the screen. An empty text removes it.</summary>
    void Hud(string key, string text);

    void ShowMenu(int number, string title, IReadOnlyList<string> items);

    void PlaySound(string file, float volume);
}

public sealed record EntityDescription(
    string Shape, string? Model, Vector3 Size, string Color, Vector3 Position, Vector3 Velocity, float Gravity, double Lifetime)
{
    /// <summary>Degrees around x, y and z. Only for the picture.</summary>
    public Vector3 Rotation { get; init; }

    /// <summary>0 stays where it lands, 1 loses nothing when it bounces.</summary>
    public float Bounce { get; init; }

    /// <summary>Shots and explosions that come this close raise the event EntityAlarmed. 0 for an object that notices nothing.</summary>
    public float Senses { get; init; }

    /// <summary>Turns and floats up and down. Only for the picture.</summary>
    public bool Hovers { get; init; }
}

/// <param name="Color">For the materials "team" and "cloth" of the model, or empty. "team_1" and "team_2" as for markers.</param>
/// <param name="Bone">Bone of the figure that carries it.</param>
/// <param name="Position">Meters from the bone: x to the right, y up, z to the back.</param>
public sealed record WornDescription(string Model, string Color, string Bone, Vector3 Position);

/// <summary>Something that happens to a player for a while. All values work together with those of other effects.</summary>
/// <param name="Values">What changes in movement and weapons. Clients calculate with it too.</param>
public sealed record EffectDescription(double Seconds, EffectValues Values)
{
    /// <summary>Name on the screen of the player.</summary>
    public string Label { get; init; } = "";

    /// <summary>One of <see cref="Icons"/>, or empty.</summary>
    public string Icon { get; init; } = "";
    public string Color { get; init; } = "";

    /// <summary>One of <see cref="Views"/>, or empty.</summary>
    public string View { get; init; } = "";

    /// <summary>Factor for the damage this player does.</summary>
    public float Damage { get; init; } = 1;

    /// <summary>Factor for the damage this player gets.</summary>
    public float Taken { get; init; } = 1;

    /// <summary>Health per second, up to the usual maximum.</summary>
    public float Heal { get; init; }

    /// <summary>What everybody sees instead of the figure as long as it lasts, or null.</summary>
    public FormDescription? Form { get; init; }

    public static IReadOnlyList<string> Icons { get; } = ["shield", "health", "speed", "damage", "inverted", "bullet", "spread", "slow", "feather", "big", "small", "ice", "hop", "drunk", "voice", "chicken", "target"];
    public static IReadOnlyList<string> Views { get; } = ["drunk"];
}

/// <summary>A model in place of the figure. Bullets hit it where it is seen, but walls and doors stop the player as always.</summary>
/// <param name="Size">Meters of what can be hit.</param>
/// <param name="Scale">Factor for the model.</param>
public sealed record FormDescription(string Model, Vector3 Size, float Scale)
{
    public const float MinScale = 0.1f;
    public const float MaxScale = 20;
}

/// <param name="Radius">Radius of a ring on the ground, 0 for none.</param>
/// <param name="Color">Like "#ffb43a", or "team_1" and "team_2" for the color each player has chosen for this team.</param>
/// <param name="Label">Short text at the place itself.</param>
/// <param name="Status">Text at the top of the screen.</param>
public sealed record MarkerDescription(Vector3 Position, float Radius, string Color, string Label, string Status)
{
    /// <summary>The mark moves along with this player. 0 for a fixed place.</summary>
    public ushort Player { get; init; }
}

/// <summary>The tree of a tournament, for everybody.</summary>
/// <param name="Players">Everybody in it, also those who have left.</param>
/// <param name="Duels">Round by round, each round from the top to the bottom. The first round has a power of two of them, every other one half of the one before.</param>
/// <param name="Open">Whether it covers the screen now. Otherwise players see it when they hold the key for the score.</param>
public sealed record BracketDescription(IReadOnlyList<BracketPlayer> Players, IReadOnlyList<BracketDuel> Duels, bool Open)
{
    public const int MostPlayers = 128;
    public const int MostDuels = MostPlayers - 1;
    public const int MostWins = 15;

    /// <summary>How far everybody has come, by id: 1 for the winner, 2 for the other one of the final, 3 for both who lost right before it, then 5 and so on.</summary>
    public IReadOnlyDictionary<ushort, int> Places()
    {
        // The last round of everybody, and one more for who has won that one as well.
        var reached = new int[Players.Count];
        void Reach(byte player, int round)
        {
            if (player > 0 && player <= reached.Length)
            {
                reached[player - 1] = Math.Max(reached[player - 1], round);
            }
        }

        foreach (BracketDuel duel in Duels)
        {
            Reach(duel.First, duel.Round + (duel.Winner == 1 ? 1 : 0));
            Reach(duel.Second, duel.Round + (duel.Winner == 2 ? 1 : 0));
        }

        var places = new Dictionary<ushort, int>();
        for (int i = 0; i < reached.Length; i++)
        {
            if (Players[i].Id != 0)
            {
                places[Players[i].Id] = 1 + reached.Count(other => other > reached[i]);
            }
        }

        return places;
    }
}

/// <param name="Id">0 if the player has left.</param>
public sealed record BracketPlayer(ushort Id, string Name);

/// <param name="Round">1 for the first one.</param>
/// <param name="First">Place in the list of players, from 1. 0 if it is not known yet.</param>
/// <param name="Bye">The first one goes on without an opponent.</param>
/// <param name="Winner">1 or 2, 0 as long as it is open.</param>
/// <param name="Live">This one is fought at the moment.</param>
public sealed record BracketDuel(byte Round, byte First, byte Second, byte FirstWins, byte SecondWins, byte Winner, bool Bye, bool Live);

/// <summary>Wind or a pull: everything in a cone that can move gets faster. What is further away gets less of it, and walls keep it off.</summary>
/// <param name="Direction">Middle of the cone, with the length 1.</param>
/// <param name="Degrees">From one edge of the cone to the other.</param>
/// <param name="Speed">Meters per second right in front. Below 0 it pulls instead, and then all the more the further away something is.</param>
public sealed record PushDescription(Vector3 Position, Vector3 Direction, float Range, float Degrees, float Speed)
{
    /// <summary>Meters per second upwards.</summary>
    public float Lift { get; init; }

    /// <summary>Nobody gets faster than this by it, however often it happens.</summary>
    public float Most { get; init; } = 30;

    /// <summary>Otherwise only things.</summary>
    public bool Players { get; init; } = true;

    /// <summary>Who does it. Stays in place, and the own team as well if it cannot be hurt.</summary>
    public IScriptPlayer? Owner { get; init; }
}

public interface IScriptEntity
{
    ushort Id { get; }
    bool Exists { get; }
    Vector3 Position { get; set; }
    Vector3 Velocity { get; set; }

    void Remove();
}

public readonly record struct ScriptHit(Vector3 Position, float Distance, IScriptPlayer? Player);

/// <summary>One piece of the loose decoration.</summary>
/// <param name="Yaw">Degrees.</param>
/// <param name="Loaded">Whether something stands on it.</param>
public readonly record struct ScriptDecor(int Id, string Type, Vector3 Position, float Yaw, bool Broken, bool Loaded);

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

    /// <summary>The round is decided: everybody sees its last kill again. Does nothing if there was none or the host does not want it.</summary>
    void ShowLastKill()
    {
    }

    int GetTeamScore(int team);

    void AddTeamScore(int team, int points);

    /// <summary>Which team attacks. The figures of the players follow it.</summary>
    void SetAttackers(int team);

    ScriptHit Raycast(Vector3 origin, Vector3 direction, float range, IScriptPlayer? ignore);

    IScriptEntity? Spawn(EntityDescription description);

    (Vector3 Center, Vector3 Size)? FindZone(string name);

    /// <summary>All zones with this name.</summary>
    IReadOnlyList<(Vector3 Center, Vector3 Size)> FindZones(string name);

    /// <summary>Open places that are about equally far from the starting points of both sides, the best one first. Always the same ones on the same map.</summary>
    IReadOnlyList<Vector3> FindFairPlaces(int count, float distance, float radius);

    /// <summary>One open place at home for each team, the first team first. Always the same ones on the same map. Empty if there is none.</summary>
    /// <param name="radius">Meters around the place that should be open.</param>
    IReadOnlyList<Vector3> FindTeamPlaces(float radius);

    /// <summary>Marks a place for everybody: in the world, on the small map and with its distance on the screen. The same id changes it. Returns false if there are too many.</summary>
    bool SetMarker(string id, MarkerDescription marker);

    void RemoveMarker(string id);

    /// <summary>Shows the tree of a tournament. Null takes it away.</summary>
    void SetBracket(BracketDescription? bracket)
    {
    }

    void PlaySoundAt(string file, Vector3 position, float distance);

    void DrawLine(Vector3 from, Vector3 to, string color, double seconds);

    /// <summary>Large text in the middle of the screen for everybody.</summary>
    void Banner(string text, double seconds);

    /// <summary>Number to reach, shown next to the score. 0 for none.</summary>
    void SetGoal(int goal);

    /// <summary>Weapons lying around and smoke disappear, and the decoration is complete again.</summary>
    void ClearField();

    /// <summary>The highest that water stands from now on until in so many seconds. Far below everything on maps without water.</summary>
    float WaterWithin(float seconds);

    /// <summary>Random points on the ground that players can reach, at least some meters apart from each other if there is enough room.</summary>
    /// <param name="zone">Only places in the zones with this name. Null for the whole map.</param>
    IReadOnlyList<Vector3> FindPlaces(int count, float distance, string? zone = null);

    /// <summary>Puts a weapon on the ground. Returns false if there is no room for more objects.</summary>
    bool DropWeapon(string weaponId, Vector3 position);

    /// <summary>All kinds of loose decoration.</summary>
    IReadOnlyList<DecorInfo> DecorTypes { get; }

    /// <summary>All pieces on the map, the broken ones as well. The number of a piece is its place in this list.</summary>
    IReadOnlyList<ScriptDecor> Decor { get; }

    /// <summary>The first piece in a direction that is not behind a wall, or null.</summary>
    /// <param name="margin">Meters by which the pieces count as larger.</param>
    ScriptDecor? FindDecor(Vector3 origin, Vector3 direction, float range, float margin);

    /// <summary>Puts something on the map until the field is cleared. Returns its number, or null if there are too many.</summary>
    int? AddDecor(string type, Vector3 position, float yaw);

    /// <summary>Breaks a piece and everything on it as if somebody had shot at it. Returns false if it is gone already.</summary>
    bool BreakDecor(int id, Vector3 direction, IScriptPlayer? player);

    /// <summary>Lets a piece and everything on it disappear without anything to see or hear.</summary>
    bool RemoveDecor(int id);

    /// <summary>Puts a piece back, as good as new.</summary>
    void RestoreDecor(int id);

    void Explode(Vector3 position, float radius, int damage, IScriptPlayer? owner);

    /// <summary>Pushes players, grenades, weapons on the ground and loose decoration. Objects of scripts stay where they are. Returns how many it has reached.</summary>
    int Push(PushDescription push) => 0;

    WeaponCatalog Weapons { get; }

    /// <summary>Whether the host does not allow this weapon.</summary>
    bool IsBanned(string weaponId);

    IReadOnlyList<(string Id, string NameKey)> Maps { get; }

    /// <summary>Returns false if the map does not exist. It is used from the next match on.</summary>
    bool SetNextMap(string id);

    /// <summary>Uses rules the host has changed in the meantime and makes the teams equal again. Modes call it between two rounds.</summary>
    void ApplySettings();

    void Kick(IScriptPlayer player);

    /// <summary>Adds a key binding for all players. Returns its number, or null if there are too many.</summary>
    int? RegisterAction(string id, string nameKey, string defaultKey);

    void Log(string modId, string text);
}
