using System.Collections.Generic;
using System.Linq;
using SubnetZero.Core;
using SubnetZero.Net;

namespace SubnetZero.Game;

/// <summary>One page with all keys of the game and of the mods, in groups.</summary>
public sealed partial class Main
{
    private static readonly (KeyGroup Group, string Key)[] m_KeyGroups =
    [
        (KeyGroup.Movement, "keys.movement"), (KeyGroup.Weapons, "keys.weapons"), (KeyGroup.Game, "keys.game"), (KeyGroup.Ghost, "keys.ghost"), (KeyGroup.Mods, "keys.mods"),
    ];

    // The action that waits for its new key.
    private string m_AskedKey = "";

    // What has happened to the other keys after the last change.
    private string m_KeyNotice = "";

    public void ShowKeyOptions()
    {
        m_KeyNotice = "";
        OpenOptions("options.keys");
    }

    private List<MenuItem> KeyItems()
    {
        IReadOnlyList<GameKey> all = KeyInput.AllKeys;
        var items = new List<MenuItem>();
        foreach ((KeyGroup group, string name) in m_KeyGroups)
        {
            items.Add(new MenuItem(Loca.Text(name), null) { Control = new MenuControl(ControlKind.Heading) });
            items.AddRange(all.Where(key => key.Group == group).Select(key => KeyItem(key, all)));
        }

        if (all.Count == KeyBindings.All.Count)
        {
            items.Add(new MenuItem(Loca.Text("options.mod_keys"), null) { Help = HelpOf("options.mod_keys") });
        }

        return items;
    }

    private MenuItem KeyItem(GameKey key, IReadOnlyList<GameKey> all)
    {
        string name = Loca.Text(key.NameKey);
        string value = m_Menu.IsAskingKey && m_AskedKey == key.Id ? "..." : KeyInput.Label(KeyBindings.Of(m_Settings.ActionKeys, key));
        IReadOnlyList<GameKey> rivals = RivalsOf(key, all);
        string help = HelpOf(key.NameKey);
        bool standard = KeyBindings.IsStandard(m_Settings.ActionKeys, key);
        return new MenuItem(Loca.Text("options.mod_key", name, value), () => AskForKey(key, name))
        {
            Control = new MenuControl(ControlKind.Key, value) { Changed = !standard, Warning = rivals.Count == 0 ? "" : Loca.Text("keys.also", NamesOf(rivals)) },
            Help = help.Length > 0 ? help : Loca.Text("keys.mod_key"),
            Reset = standard ? null : () => ChangeSettings(() => TellAboutKeys(KeyBindings.Reset(m_Settings.ActionKeys, KeyInput.AllKeys, key))),
        };
    }

    /// <summary>Modes without weapons to choose from can use the key of that menu for something else.</summary>
    private IReadOnlyList<GameKey> RivalsOf(GameKey key, IEnumerable<GameKey> all)
    {
        bool noMenu = m_Session?.Client.Status == ClientStatus.Connected && !HasWeaponMenu;
        return noMenu && key.Id == KeyIds.Buy ? [] : KeyBindings.Rivals(m_Settings.ActionKeys, all.Where(other => !noMenu || other.Id != KeyIds.Buy), key);
    }

    private void AskForKey(GameKey key, string name)
    {
        m_KeyNotice = "";
        m_AskedKey = key.Id;
        m_Menu.AskKey(name, input =>
        {
            if (KeyBindings.CanUse(key, input))
            {
                ChangeSettings(() => TellAboutKeys(KeyBindings.Assign(m_Settings.ActionKeys, KeyInput.AllKeys, key, input)));
            }
            else
            {
                m_KeyNotice = Loca.Text("keys.no_wheel", name);
            }
        });
    }

    private void TellAboutKeys(IReadOnlyList<GameKey> moved) =>
        m_KeyNotice = string.Join('\n', moved.Select(key => Loca.Text("keys.moved", Loca.Text(key.NameKey), KeyInput.Label(KeyBindings.Of(m_Settings.ActionKeys, key)))));

    private string KeyNote()
    {
        IReadOnlyList<GameKey> all = KeyInput.AllKeys;
        string note = Loca.Text(all.Any(key => RivalsOf(key, all).Count > 0) ? "keys.double" : "keys.note");
        return m_KeyNotice.Length > 0 ? $"{m_KeyNotice}\n{note}" : note;
    }

    private static string NamesOf(IReadOnlyList<GameKey> keys) => string.Join(", ", keys.Select(key => Loca.Text(key.NameKey)));
}
