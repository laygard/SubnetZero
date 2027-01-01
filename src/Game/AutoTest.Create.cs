using System;
using System.Collections.Generic;
using Godot;

namespace SubnetZero.Game;

/// <summary>Goes both ways to an own match with the real keys: the mode first and the map first.</summary>
public sealed partial class AutoTest
{
    private int m_CreateStep;

    /// <summary>How often the page was turned in search of an entry. There are more modes than fit on one.</summary>
    private int m_PagesTurned;
    private List<(Action Do, Func<bool> Is, string Name)>? m_CreateSteps;

    private string Shown => m_Main.Menu.ShownText;

    private List<(Action Do, Func<bool> Is, string Name)> PlanCreate()
    {
        UserSettings settings = m_Main.Settings;
        bool On(string title) => Shown.StartsWith(Loca.Text(title), StringComparison.Ordinal);
        // A grey entry ends with "False".
        bool Grey(string kind, string name) => Array.Exists(Shown.Split('\n'), line => line.Contains(Loca.Text($"{kind}.{name}")) && line.EndsWith("False", StringComparison.Ordinal));
        void Choose(string kind, string name) => m_PagesTurned = SelectLine(Loca.Text($"{kind}.{name}")) ? 0 : m_PagesTurned + 1;
        // Texts of the base mod, not of the game itself.
        static string Setting(string name) => Loca.Text($"setting.{name}");
        return
        [
            (m_Main.ShowMainMenu, () => true, "main"),
            (() => Press(Key.Key2), () => On("host.title"), "start"),
            // The first card is marked, so Enter is enough.
            (() => Press(Key.Enter), () => On("modes.title"), "modes"),
            (() => Choose("mode", "tactical"), () => On("maps.title") && settings.HostMode == "base:tactical", "maps-tactical"),
            (() => Press(Key.Key9), () => Grey("map", "arena") && Grey("map", "freibad") && !Grey("map", "wadi"), "maps-tactical-grey"),
            (() => Choose("map", "arena"), () => On("maps.title"), "grey-stays"),
            (m_Main.ShowMaps, () => On("maps.title"), "maps-again"),
            (() => Choose("map", "wadi"), () => On("create.settings_title") && settings.HostMap == "base:wadi" && Shown.Contains(Setting("start_money")), "settings-tactical"),
            // The first entry leads on to the last step. What belongs to a modifier comes with it.
            (() => Press(Key.Enter), () => On("create.modifiers_title") && !Shown.Contains(Loca.Text("rules.watcher_effect_time")) && Shown.Contains(Loca.Text("modifiers.not_in_mode")), "modifiers"),
            (() => SelectLine(Loca.Text("rules.watcher")), () => On("create.modifiers_title") && Shown.Contains(Loca.Text("rules.watcher_effect_time")), "modifiers-more"),
            (() => SelectLine(Loca.Text("rules.watcher")), () => !Shown.Contains(Loca.Text("rules.watcher_effect_time")), "modifiers-less"),
            (() => Press(Key.Escape), () => On("create.settings_title"), "back-to-settings"),
            // Back goes one step, not out of the menu.
            (() => Press(Key.Escape), () => On("maps.title"), "back-to-maps"),
            (() => Press(Key.Escape), () => On("modes.title"), "back-to-modes"),
            (() => Press(Key.Escape), () => On("host.title"), "back-to-start"),
            (() => Press(Key.Right), () => true, "arrow"),
            (() => Press(Key.Enter), () => On("maps.title"), "maps-first"),
            (() => Choose("map", "freibad"), () => On("modes.title") && settings.HostMap == "base:freibad", "modes-freibad"),
            (() => Press(Key.Key9), () => Grey("mode", "tactical"), "modes-freibad-grey"),
            (m_Main.ShowModes, () => On("modes.title"), "modes-again"),
            (() => Choose("mode", "prop_hunt"), () => On("create.settings_title") && !Shown.Contains(Loca.Text("bots.title_short")) && Shown.Contains(Setting("hide_time")), "settings-prop-hunt"),
            (() => Press(Key.Enter), () => On("create.modifiers_title"), "modifiers-prop-hunt"),
            (() => SelectLine(Loca.Text("modifiers.fun_weapons")), () => On("create.modifiers_title") && settings.Mods.Contains("fun"), "fun-weapons"),
            (() => SelectLine(Loca.Text("modifiers.fun_weapons")), () => On("create.modifiers_title") && !settings.Mods.Contains("fun"), "no-fun-weapons"),
            (() => Press(Key.Escape), () => On("create.settings_title"), "settings-again"),
            (() => SelectLine(Loca.Text("host.rules")), () => Shown.Contains(Loca.Text("rules.presets")), "rules"),
            (() => Press(Key.Escape), () => On("create.settings_title"), "back-from-rules"),
            // The mode decides again, and its map is not allowed any more.
            (m_Main.ShowHostMenu, () => On("host.title"), "start-again"),
            (() => Press(Key.Key1), () => On("modes.title"), "modes-third"),
            (() => Choose("mode", "range"), () => On("maps.title") && settings.HostMap == "base:range", "maps-range"),
            (() => Press(Key.Enter), () => On("create.settings_title"), "settings-range"),
            (m_Main.ShowHostMenu, () => On("host.title"), "start-last"),
            (() => Press(Key.Key3), () => On("create.settings_title") && settings.HostMode == "base:range", "same-as-last-time"),
        ];
    }

    private void DriveCreate()
    {
        if (m_Time < m_NextModStep)
        {
            return;
        }

        m_NextModStep = m_Time + 0.4;
        m_CreateSteps ??= PlanCreate();
        // Even numbers do something, odd ones look at what came of it.
        (Action act, Func<bool> check, string name) = m_CreateSteps[m_CreateStep / 2];
        if (m_CreateStep++ % 2 == 0)
        {
            act();
            if (m_PagesTurned is > 0 and < 4)
            {
                // Once more on the next page.
                m_CreateStep--;
            }

            return;
        }

        m_PagesTurned = 0;
        Screenshot(name);
        if (!check())
        {
            Finish(false, $"{name}: {Shown}");
        }
        else if (m_CreateStep == m_CreateSteps.Count * 2)
        {
            Finish(true, "a match from the mode and from the map, only with what goes together");
        }
    }
}
