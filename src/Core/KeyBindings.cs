using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace SubnetZero.Core;

/// <summary>Groups on the page of the keys, in this order.</summary>
public enum KeyGroup
{
    Movement,
    Weapons,
    Game,
    Ghost,
    Mods,
}

/// <summary>When a key does something. Two actions may share a key as long as they never count at the same time.</summary>
[Flags]
public enum KeyTimes
{
    Alive = 1,
    Dead = 2,

    /// <summary>During the replay of a death.</summary>
    Replay = 4,
    Always = Alive | Dead,
}

/// <summary>Names of the actions, also used in the settings file and in texts as {key:name}.</summary>
public static class KeyIds
{
    public const string Forward = "forward";
    public const string Back = "back";
    public const string Left = "left";
    public const string Right = "right";
    public const string Jump = "jump";
    public const string Crouch = "crouch";
    public const string Walk = "walk";
    public const string Fire = "fire";
    public const string Aim = "aim";
    public const string Reload = "reload";
    public const string FireMode = "fire_mode";
    public const string Inspect = "inspect";
    public const string Shield = "shield";
    public const string Torch = "torch";
    public const string Primary = "primary";
    public const string Secondary = "secondary";
    public const string Melee = "melee";
    public const string Grenades = "grenades";
    public const string NextWeapon = "next_weapon";
    public const string PreviousWeapon = "previous_weapon";
    public const string LastWeapon = "last_weapon";
    public const string ThrowGrenade = "throw_grenade";
    public const string Drop = "drop";
    public const string Use = "use";
    public const string Score = "score";
    public const string Buy = "buy";
    public const string BuyAgain = "buy_again";
    public const string BuyVest = "buy_vest";
    public const string Team = "team";
    public const string Manage = "manage";
    public const string MenuMouse = "menu_mouse";
    public const string GhostNext = "ghost_next";
    public const string GhostPrevious = "ghost_previous";
    public const string GhostFly = "ghost_fly";
    public const string KillCamSkip = "kill_cam_skip";

    /// <summary>In the order of the places on the screen.</summary>
    public static readonly string[] Slots = [Primary, Secondary, Melee, Grenades];

    public static readonly string[] Loadouts = ["loadout_1", "loadout_2", "loadout_3", "loadout_4", "loadout_5"];
}

/// <summary>Something that can be done with a key.</summary>
/// <param name="Standard">Name of a physical key as in Godot, or of a mouse button with "Mouse" in front, such as MouseLeft or MouseWheelUp.</param>
/// <param name="Held">Counts as long as it is pressed, which nobody can do with the mouse wheel.</param>
public sealed record GameKey(string Id, string NameKey, KeyGroup Group, string Standard, KeyTimes Times, bool Held = false);

/// <summary>
/// Which key does what. Only changed keys are stored, so better standards of later versions reach everybody else.
/// Escape always belongs to the menu.
/// </summary>
public static partial class KeyBindings
{
    /// <summary>An action without any key.</summary>
    public const string None = "None";

    public const string Menu = "Escape";

    private const string Wheel = "MouseWheel";

    public static readonly IReadOnlyList<GameKey> All =
    [
        // The free camera is moved with the same keys.
        Create(KeyIds.Forward, KeyGroup.Movement, "W", KeyTimes.Always, true),
        Create(KeyIds.Back, KeyGroup.Movement, "S", KeyTimes.Always, true),
        Create(KeyIds.Left, KeyGroup.Movement, "A", KeyTimes.Always, true),
        Create(KeyIds.Right, KeyGroup.Movement, "D", KeyTimes.Always, true),
        Create(KeyIds.Jump, KeyGroup.Movement, "Space", KeyTimes.Alive),
        Create(KeyIds.Crouch, KeyGroup.Movement, "Ctrl", KeyTimes.Alive, true),
        Create(KeyIds.Walk, KeyGroup.Movement, "Shift", KeyTimes.Always, true),

        Create(KeyIds.Fire, KeyGroup.Weapons, "MouseLeft", KeyTimes.Alive),
        Create(KeyIds.Aim, KeyGroup.Weapons, "MouseRight", KeyTimes.Alive, true),
        Create(KeyIds.Reload, KeyGroup.Weapons, "R", KeyTimes.Alive),
        Create(KeyIds.FireMode, KeyGroup.Weapons, "V", KeyTimes.Alive),
        Create(KeyIds.Primary, KeyGroup.Weapons, "Key1", KeyTimes.Alive),
        Create(KeyIds.Secondary, KeyGroup.Weapons, "Key2", KeyTimes.Alive),
        Create(KeyIds.Melee, KeyGroup.Weapons, "Key3", KeyTimes.Alive),
        Create(KeyIds.Grenades, KeyGroup.Weapons, "Key4", KeyTimes.Alive),
        Create(KeyIds.ThrowGrenade, KeyGroup.Weapons, "G", KeyTimes.Alive),
        Create(KeyIds.NextWeapon, KeyGroup.Weapons, "MouseWheelDown", KeyTimes.Alive),
        Create(KeyIds.PreviousWeapon, KeyGroup.Weapons, "MouseWheelUp", KeyTimes.Alive),
        Create(KeyIds.LastWeapon, KeyGroup.Weapons, "Q", KeyTimes.Alive),
        Create(KeyIds.Drop, KeyGroup.Weapons, "J", KeyTimes.Alive),
        Create(KeyIds.Inspect, KeyGroup.Weapons, "F", KeyTimes.Alive),
        Create(KeyIds.Shield, KeyGroup.Weapons, "H", KeyTimes.Alive),
        Create(KeyIds.Torch, KeyGroup.Weapons, "L", KeyTimes.Alive),

        Create(KeyIds.Use, KeyGroup.Game, "E", KeyTimes.Alive, true),
        Create(KeyIds.Score, KeyGroup.Game, "Tab", KeyTimes.Always, true),
        Create(KeyIds.Buy, KeyGroup.Game, "B", KeyTimes.Always),
        Create(KeyIds.BuyAgain, KeyGroup.Game, "F1", KeyTimes.Always),
        Create(KeyIds.BuyVest, KeyGroup.Game, "F2", KeyTimes.Always),
        .. KeyIds.Loadouts.Select((id, i) => Create(id, KeyGroup.Game, $"F{i + 3}", KeyTimes.Always)),
        Create(KeyIds.Team, KeyGroup.Game, "M", KeyTimes.Always),
        Create(KeyIds.Manage, KeyGroup.Game, "F8", KeyTimes.Always),
        Create(KeyIds.MenuMouse, KeyGroup.Game, "Alt", KeyTimes.Always),

        Create(KeyIds.GhostNext, KeyGroup.Ghost, "MouseLeft", KeyTimes.Dead),
        Create(KeyIds.GhostPrevious, KeyGroup.Ghost, "MouseRight", KeyTimes.Dead),
        Create(KeyIds.GhostFly, KeyGroup.Ghost, "Space", KeyTimes.Dead),
        Create(KeyIds.KillCamSkip, KeyGroup.Ghost, "Space", KeyTimes.Replay),
    ];

    /// <summary>Neither used by the game nor by the scripts of the base mod.</summary>
    private static readonly string[] m_SpareKeys = ["G", "J", "K", "U", "I", "O", "P", "MouseMiddle"];

    private static readonly Dictionary<string, GameKey> m_ById = All.ToDictionary(key => key.Id);

    public static GameKey? Find(string id) => m_ById.GetValueOrDefault(id);

    /// <summary>The key chosen by the player, or the standard one.</summary>
    /// <param name="chosen">Changed keys by the id of their action.</param>
    public static string Of(IReadOnlyDictionary<string, string> chosen, GameKey key) =>
        chosen.TryGetValue(key.Id, out string? input) && CanUse(key, input) ? input : key.Standard;

    public static bool CanUse(GameKey key, string input) =>
        input.Length > 0 && !IsSame(input, None) && !IsSame(input, Menu) && !(key.Held && IsWheel(input));

    public static bool IsWheel(string input) => input.StartsWith(Wheel, StringComparison.OrdinalIgnoreCase);

    public static bool IsSame(string input, string other) => input.Equals(other, StringComparison.OrdinalIgnoreCase);

    public static bool IsStandard(IReadOnlyDictionary<string, string> chosen, GameKey key) => IsSame(Of(chosen, key), key.Standard);

    /// <summary>Other actions that happen at the same time with the same key.</summary>
    public static IReadOnlyList<GameKey> Rivals(IReadOnlyDictionary<string, string> chosen, IEnumerable<GameKey> keys, GameKey key) => Rivals(chosen, keys, key, Of(chosen, key));

    /// <summary>Gives an action another key. Whoever had it before gets the old one, so nothing is lost.</summary>
    /// <returns>The other actions that have a new key now.</returns>
    public static IReadOnlyList<GameKey> Assign(Dictionary<string, string> chosen, IReadOnlyList<GameKey> keys, GameKey key, string input) =>
        CanUse(key, input) ? Exchange(chosen, key, input, Rivals(chosen, keys, key, input)) : [];

    /// <summary>Back to the standard. Others only make room if they are not on their own standard key.</summary>
    /// <returns>The other actions that have a new key now.</returns>
    public static IReadOnlyList<GameKey> Reset(Dictionary<string, string> chosen, IReadOnlyList<GameKey> keys, GameKey key) =>
        Exchange(chosen, key, key.Standard, [.. Rivals(chosen, keys, key, key.Standard).Where(other => !IsStandard(chosen, other))]);

    /// <summary>
    /// For settings from before the quick throw and the torch: the standard keys G, J and L mean something else now. Whatever the player has put there stays,
    /// and the new action moves to a free key instead of doing two things at once.
    /// </summary>
    public static void KeepChosen(Dictionary<string, string> chosen)
    {
        foreach (GameKey key in new[] { Find(KeyIds.ThrowGrenade)!, Find(KeyIds.Drop)!, Find(KeyIds.Torch)! }.Where(key => !chosen.ContainsKey(key.Id) && Rivals(chosen, All, key).Count > 0))
        {
            // Other actions may be on their standard keys, so all of them are checked.
            if (m_SpareKeys.FirstOrDefault(input => Rivals(chosen, All, key, input).Count == 0) is string free)
            {
                Store(chosen, key, free);
            }
        }
    }

    /// <summary>Puts the names of keys into a text. An action that does not exist becomes a dash.</summary>
    /// <param name="escape">Whether the text is a pattern for <see cref="string.Format(string, object[])"/> afterwards. There are keys with a brace on them.</param>
    public static string FillIn(string text, Func<string, string?> nameOf, bool escape) => !text.Contains("{key:", StringComparison.Ordinal) ? text
        : KeyInText().Replace(text, match =>
        {
            string name = nameOf(match.Groups[1].Value) ?? "–";
            return escape ? name.Replace("{", "{{").Replace("}", "}}") : name;
        });

    private static IReadOnlyList<GameKey> Rivals(IReadOnlyDictionary<string, string> chosen, IEnumerable<GameKey> keys, GameKey key, string input) =>
        IsSame(input, None) ? [] : [.. keys.Where(other => other.Id != key.Id && (other.Times & key.Times) != 0 && IsSame(Of(chosen, other), input))];

    private static IReadOnlyList<GameKey> Exchange(Dictionary<string, string> chosen, GameKey key, string input, IReadOnlyList<GameKey> others)
    {
        string old = Of(chosen, key);
        Store(chosen, key, input);
        if (IsSame(old, input))
        {
            return [];
        }

        List<GameKey> moved = [.. others.Where(other => CanUse(other, old))];
        moved.ForEach(other => Store(chosen, other, old));
        return moved;
    }

    private static void Store(Dictionary<string, string> chosen, GameKey key, string input)
    {
        if (IsSame(input, key.Standard))
        {
            chosen.Remove(key.Id);
        }
        else
        {
            chosen[key.Id] = input;
        }
    }

    private static GameKey Create(string id, KeyGroup group, string standard, KeyTimes times, bool held = false) => new(id, $"key.{id}", group, standard, times, held);

    [GeneratedRegex(@"\{key:([^{}]+)\}")]
    private static partial Regex KeyInText();
}
