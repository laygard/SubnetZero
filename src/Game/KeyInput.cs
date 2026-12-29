using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SubnetZero.Core;
using SubnetZero.Net;

namespace SubnetZero.Game;

/// <summary>
/// Connects <see cref="KeyBindings"/> with the keyboard and the mouse. Keys are physical: they stay at the same place on
/// every layout, and only their names follow the keyboard.
/// </summary>
public static class KeyInput
{
    private const string Mouse = "Mouse";

    private static readonly Dictionary<string, (Key Key, MouseButton Button)> m_Read = new(StringComparer.OrdinalIgnoreCase);
    private static UserSettings m_Settings = new();
    private static Func<IReadOnlyList<ModAction>> m_Actions = () => [];

    /// <summary>Keys of the mods on this server.</summary>
    public static IReadOnlyList<GameKey> ModKeys => [.. m_Actions().Select(ToKey)];

    /// <summary>Everything that has a key at the moment.</summary>
    public static IReadOnlyList<GameKey> AllKeys => [.. KeyBindings.All, .. ModKeys];

    public static void Use(UserSettings settings, Func<IReadOnlyList<ModAction>> actions) => (m_Settings, m_Actions) = (settings, actions);

    /// <summary>The key of an action of the game.</summary>
    public static string Of(string id) => KeyBindings.Of(m_Settings.ActionKeys, KeyBindings.Find(id)!);

    public static string Of(ModAction action) => KeyBindings.Of(m_Settings.ActionKeys, ToKey(action));

    public static bool IsHeld(string id) => IsPressed(Of(id));

    public static bool IsPressed(string input)
    {
        (Key key, MouseButton button) = Read(input);
        return key != Key.None ? Input.IsPhysicalKeyPressed(key) : button != MouseButton.None && !KeyBindings.IsWheel(input) && Input.IsMouseButtonPressed(button);
    }

    public static bool IsMouse(string input) => Read(input).Button != MouseButton.None;

    /// <summary>What has just been pressed, or null if it is something else.</summary>
    public static string? NameOf(InputEvent input) => input switch
    {
        InputEventKey { Pressed: true, Echo: false } key when key.PhysicalKeycode != Key.None && Enum.IsDefined(key.PhysicalKeycode) => key.PhysicalKeycode.ToString(),
        InputEventMouseButton { Pressed: true } button when button.ButtonIndex != MouseButton.None && Enum.IsDefined(button.ButtonIndex) => $"{Mouse}{button.ButtonIndex}",
        _ => null,
    };

    /// <summary>Whether the name belongs to a key or a mouse button. The settings file can be edited by hand.</summary>
    public static bool Exists(string input) => Read(input) != (Key.None, MouseButton.None);

    /// <summary>The name of the key of an action, for texts. Null if there is no such action.</summary>
    public static string? LabelOf(string id) => KeyBindings.Find(id) is not null ? Label(Of(id))
        : m_Actions().FirstOrDefault(action => action.Id == id) is ModAction action ? Label(Of(action)) : null;

    /// <summary>What is written on a key of this keyboard.</summary>
    public static string Label(string input)
    {
        (Key key, MouseButton button) = Read(input);
        return button switch
        {
            MouseButton.Left => Loca.Text("mouse.left"),
            MouseButton.Right => Loca.Text("mouse.right"),
            MouseButton.Middle => Loca.Text("mouse.middle"),
            MouseButton.WheelUp => Loca.Text("mouse.wheel_up"),
            MouseButton.WheelDown => Loca.Text("mouse.wheel_down"),
            MouseButton.WheelLeft => Loca.Text("mouse.wheel_left"),
            MouseButton.WheelRight => Loca.Text("mouse.wheel_right"),
            MouseButton.Xbutton1 => Loca.Text("mouse.side_back"),
            MouseButton.Xbutton2 => Loca.Text("mouse.side_forward"),
            _ => LabelOf(key),
        };
    }

    private static string LabelOf(Key key)
    {
        switch (key)
        {
            case Key.None:
                return "–";
            // On a French keyboard the label would be the sign that comes without shift.
            case >= Key.Key0 and <= Key.Key9:
                return $"{key - Key.Key0}";
            case >= Key.Kp0 and <= Key.Kp9:
                return Loca.Text("keyboard.numpad", key - Key.Kp0);
            case Key.KpAdd:
                return Loca.Text("keyboard.numpad", "+");
            case Key.KpSubtract:
                return Loca.Text("keyboard.numpad", "-");
            case Key.KpMultiply:
                return Loca.Text("keyboard.numpad", "*");
            case Key.KpDivide:
                return Loca.Text("keyboard.numpad", "/");
            case Key.KpPeriod:
                return Loca.Text("keyboard.numpad", ",");
            case Key.KpEnter:
                return Loca.Text("keyboard.numpad", Loca.Text("keyboard.enter"));
        }

        string? name = key switch
        {
            Key.Space => "keyboard.space",
            Key.Shift => "keyboard.shift",
            Key.Ctrl => "keyboard.ctrl",
            Key.Alt => "keyboard.alt",
            Key.Tab => "keyboard.tab",
            Key.Enter => "keyboard.enter",
            Key.Backspace => "keyboard.backspace",
            Key.Capslock => "keyboard.capslock",
            Key.Insert => "keyboard.insert",
            Key.Delete => "keyboard.delete",
            Key.Home => "keyboard.home",
            Key.End => "keyboard.end",
            Key.Pageup => "keyboard.page_up",
            Key.Pagedown => "keyboard.page_down",
            Key.Up => "keyboard.up",
            Key.Down => "keyboard.down",
            Key.Left => "keyboard.left",
            Key.Right => "keyboard.right",
            _ => null,
        };
        if (name is not null)
        {
            return Loca.Text(name);
        }

        Key label = key < Key.Special && DisplayServer.GetName() != "headless" ? DisplayServer.KeyboardGetLabelFromPhysical(key) : key;
        label = label == Key.None ? key : label;
        // Signs and letters stand for themselves, only the others have a name.
        return label is > Key.Space and < Key.Special && System.Text.Rune.IsValid((int)label)
            ? new System.Text.Rune((int)label).ToString().ToUpperInvariant() : OS.GetKeycodeString(label);
    }

    /// <summary>A mod can propose anything, even something that does not exist.</summary>
    private static GameKey ToKey(ModAction action)
    {
        bool usable = Exists(action.DefaultKey) && !KeyBindings.IsSame(action.DefaultKey, KeyBindings.Menu);
        return new GameKey(action.Id, action.NameKey, KeyGroup.Mods, usable ? action.DefaultKey : KeyBindings.None, KeyTimes.Always);
    }

    private static (Key Key, MouseButton Button) Read(string input)
    {
        if (!m_Read.TryGetValue(input, out (Key Key, MouseButton Button) found))
        {
            if (input.StartsWith(Mouse, StringComparison.OrdinalIgnoreCase))
            {
                found.Button = Enum.TryParse(input[Mouse.Length..], ignoreCase: true, out MouseButton button) && Enum.IsDefined(button) ? button : MouseButton.None;
            }
            else
            {
                found.Key = Enum.TryParse(input, ignoreCase: true, out Key key) && Enum.IsDefined(key) ? key : Key.None;
            }

            m_Read[input] = found;
        }

        return found;
    }
}
