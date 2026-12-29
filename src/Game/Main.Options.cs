using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SubnetZero.Core;

namespace SubnetZero.Game;

/// <summary>Personal settings. Every page is a tab, every entry explains itself, and everything changes at once.</summary>
public sealed partial class Main
{
    private static readonly int[] m_FrameLimits = [0, 60, 90, 120, 144, 165, 240, 360];

    private void ShowOptions() => OpenOptions("options.general", () =>
    [
        TextItem("options.name", m_Settings.PlayerName, () => m_Menu.Edit(m_Settings.PlayerName, TextRules.MaxPlayerNameLength, text =>
        {
            string name = TextRules.Clean(text, TextRules.MaxPlayerNameLength);
            m_Settings.PlayerName = name.Length > 0 ? name : m_Settings.PlayerName;
        })),
        ChoiceItem("options.language", ["Deutsch", "English"], Array.IndexOf(Loca.Languages, m_Settings.Language), index =>
        {
            m_Settings.Language = Loca.Languages[index];
            Loca.SetLanguage(m_Settings.Language);
        }),
        SlideItem("options.volume", m_Settings.Volume, 0, 1, 0.05f, Percent, value => m_Settings.Volume = value),
        SlideItem("options.sensitivity", m_Settings.MouseSensitivity, 0.1f, 5, 0.05f, value => value.ToString("0.0#"), value => m_Settings.MouseSensitivity = value),
        TextItem("options.mod_keys", "", m_Session?.Client.Actions.Count > 0 ? ShowModKeys : null),
    ]);

    public void ShowGraphicOptions() => OpenOptions("options.graphics", () =>
    [
        ChoiceItem("options.quality", [Loca.Text("options.low"), Loca.Text("options.medium"), Loca.Text("options.high")], m_Settings.Quality, index => m_Settings.Quality = index),
        ToggleItem("options.fullscreen", m_Settings.FullScreen, value => m_Settings.FullScreen = value),
        SlideItem("options.fov", m_Settings.FieldOfView, 50, 85, 1, value => $"{value:0}°", value => m_Settings.FieldOfView = value),
        ToggleItem("options.vsync", m_Settings.VSync, value => m_Settings.VSync = value),
        ChoiceItem("options.max_fps", [.. m_FrameLimits.Select(limit => limit == 0 ? Loca.Text("common.unlimited") : $"{limit}")], Math.Max(0, Array.IndexOf(m_FrameLimits, m_Settings.MaxFps)), index => m_Settings.MaxFps = m_FrameLimits[index]),
    ]);

    /// <summary>Size, colors and contrast of everything on the screen. The picture next to the list changes at once.</summary>
    public void ShowDisplayOptions() => OpenOptions("options.display", () =>
    [
        SlideItem("display.scale", m_Settings.HudScale, 0.7f, 1.4f, 0.05f, Percent, value => m_Settings.HudScale = value),
        SlideItem("display.opacity", m_Settings.HudOpacity, 0.2f, 1, 0.05f, Percent, value => m_Settings.HudOpacity = value),
        ChoiceItem("display.accent", [.. HudTheme.Accents.Select(accent => Loca.Text(accent.Key)), Loca.Text("color.team")], m_Settings.HudAccent, index => m_Settings.HudAccent = index),
        ChoiceItem("display.palette", [.. HudTheme.Palettes.Select(palette => Loca.Text(palette))], m_Settings.HudPalette, index => m_Settings.HudPalette = index),
        ToggleItem("display.contrast", m_Settings.HudContrast, value => m_Settings.HudContrast = value),
        SlideItem("display.red_edge", m_Settings.HudRedEdge, 0, 1.5f, 0.05f, Percent, value => m_Settings.HudRedEdge = value),
        new MenuItem(Loca.Text("display.reset"), () => ChangeSettings(m_Settings.ResetDisplay)) { Help = HelpOf("display.reset") },
    ], () => new MenuPreview("display", Loca.Text("options.preview")) { Display = m_Settings });

    public void ShowCrosshairOptions() => OpenOptions("options.crosshair", () =>
    [
        ChoiceItem("crosshair.color", [.. HudTheme.CrosshairColors.Select(color => Loca.Text(color.Key))], m_Settings.CrosshairColor, index => m_Settings.CrosshairColor = index),
        SlideItem("crosshair.thickness", m_Settings.CrosshairThickness, 1, 6, 0.5f, value => $"{value:0.#}", value => m_Settings.CrosshairThickness = value),
        SlideItem("crosshair.length", m_Settings.CrosshairLength, 0, 24, 1, value => $"{value:0.#}", value => m_Settings.CrosshairLength = value),
        SlideItem("crosshair.gap", m_Settings.CrosshairGap, 0, 20, 1, value => $"{value:0.#}", value => m_Settings.CrosshairGap = value),
        ToggleItem("crosshair.outline", m_Settings.CrosshairOutline, value => m_Settings.CrosshairOutline = value),
        ToggleItem("crosshair.dot", m_Settings.CrosshairDot, value => m_Settings.CrosshairDot = value),
    ], () => new MenuPreview("crosshair", Loca.Text("options.preview")) { Display = m_Settings });

    /// <summary>Blood, corpses and jokes. Everybody decides for his own screen.</summary>
    public void ShowEffectOptions() => OpenOptions("options.effects", () =>
    [
        ChoiceItem("effects.blood", [Loca.Text("effects.blood_none"), Loca.Text("effects.blood_little"), Loca.Text("effects.blood_normal"), Loca.Text("effects.blood_much"), Loca.Text("effects.blood_extreme")], m_Settings.Blood, index => m_Settings.Blood = index),
        SlideItem("effects.corpse_seconds", m_Settings.CorpseSeconds, 0, 60, 5, value => $"{value:0} s", value => m_Settings.CorpseSeconds = (int)value),
        SlideItem("effects.cases", m_Settings.CaseSeconds, 0, 300, 10, value => $"{value:0} s", value => m_Settings.CaseSeconds = (int)value),
        SlideItem("effects.corpses", m_Settings.MaxCorpses, 0, 32, 4, value => $"{value:0}", value => m_Settings.MaxCorpses = (int)value),
        SlideItem("effects.funny_falls", m_Settings.FunnyFallPercent, 0, 100, 5, value => $"{value:0} %", value => m_Settings.FunnyFallPercent = (int)value),
        SlideItem("effects.screams", m_Settings.ScreamPercent, 0, 100, 5, value => $"{value:0} %", value => m_Settings.ScreamPercent = (int)value),
        ToggleItem("effects.legs", m_Settings.ShowOwnLegs, value => m_Settings.ShowOwnLegs = value),
    ]);

    private void ShowModOptions() => OpenOptions("options.mods", () =>
    [
        ToggleItem("options.share_mods", m_Settings.ShareMods, value => m_Settings.ShareMods = value),
        MegabytesItem("options.mod_cache", m_Settings.ModCacheMegabytes, value => m_Settings.ModCacheMegabytes = m_Cache.MaxMegabytes = value),
        MegabytesItem("options.mod_download", m_Settings.ModDownloadMegabytes, value => m_Settings.ModDownloadMegabytes = m_Cache.MaxDownloadMegabytes = value),
    ], null, () => Loca.Text("options.mods_note", m_Cache.SizeInBytes >> 20));

    private void OpenOptions(string tab, Func<IReadOnlyList<MenuItem>> build, Func<MenuPreview>? preview = null, Func<string>? note = null)
    {
        (string Key, Action Open)[] tabs =
        [
            ("options.general", ShowOptions), ("options.graphics", ShowGraphicOptions), ("options.display", ShowDisplayOptions),
            ("options.crosshair", ShowCrosshairOptions), ("options.effects", ShowEffectOptions), ("options.mods", ShowModOptions),
        ];
        OpenMenu(new MenuPage(() => Loca.Text("options.title"), build, CloseOptions, null, note, preview)
        {
            Tabs = () => [.. tabs.Select(entry => new MenuTab(Loca.Text(entry.Key), entry.Key == tab, entry.Open))],
        });
    }

    private void CloseOptions()
    {
        m_Settings.Save();
        m_Session?.ApplySettings();
        if (m_Session is null)
        {
            ShowMainMenu();
        }
        else
        {
            ShowGameMenu();
        }
    }

    // ---------- Entries ----------

    /// <summary>Explanation of a setting, or nothing if a mod brings none.</summary>
    private static string HelpOf(string key)
    {
        string text = Loca.Text($"{key}_help");
        return text == $"{key}_help" ? "" : text;
    }

    private static MenuItem TextItem(string key, string value, Action? action) => new(Loca.Text(key, value), action)
    {
        Control = new MenuControl(ControlKind.Link, value),
        Help = HelpOf(key),
    };

    private MenuItem ToggleItem(string key, bool on, Action<bool> set) => new(Loca.Text(key, OnOff(on)), () => ChangeSettings(() => set(!on)))
    {
        Control = new MenuControl(ControlKind.Toggle, OnOff(on)) { On = on },
        Help = HelpOf(key),
    };

    private MenuItem ChoiceItem(string key, IReadOnlyList<string> names, int index, Action<int> set)
    {
        int now = Math.Clamp(index, 0, names.Count - 1);
        void Turn(int way) => ChangeSettings(() => set((now + way + names.Count) % names.Count));
        return new MenuItem(Loca.Text(key, names[now]), () => Turn(1))
        {
            Control = new MenuControl(ControlKind.Choice, names[now]) { Index = now, Count = names.Count, Turn = Turn },
            Help = HelpOf(key),
        };
    }

    /// <summary>With the digits it goes one tenth further each time, and after the end it starts again.</summary>
    private MenuItem SlideItem(string key, float value, float min, float max, float step, Func<float, string> format, Action<float> set)
    {
        void Set(float wanted) => ChangeSettings(() => set(Math.Clamp(MathF.Round(MathF.Round(wanted / step) * step, 3), min, max)));
        return new MenuItem(Loca.Text(key, format(value)), () => Set(value >= max - (step / 2) ? min : value + MathF.Max(step, (max - min) / 10)))
        {
            Control = new MenuControl(ControlKind.Slider, format(value)) { Share = (value - min) / (max - min), Slide = share => Set(min + (share * (max - min))), Turn = way => Set(value + (way * step)) },
            Help = HelpOf(key),
        };
    }

    private void ChangeSettings(Action change)
    {
        bool full = m_Settings.FullScreen;
        change();
        m_Settings.ApplySound();
        m_Settings.ApplyScreen(full != m_Settings.FullScreen);
        HudTheme.Apply(m_Settings);
        m_Session?.ApplySettings();
        m_Menu.ApplyTheme();
    }

    private static string Percent(float value) => $"{MathF.Round(value * 100)} %";

    private static string OnOff(bool value) => Loca.Text(value ? "common.on" : "common.off");

    private MenuItem MegabytesItem(string key, int value, Action<int> change) => new(
        Loca.Text(key, value == 0 ? Loca.Text("common.unlimited") : Loca.Text("common.megabytes", value)),
        () => m_Menu.Edit(value.ToString(), 7, text =>
        {
            if (int.TryParse(text, out int number))
            {
                change(Math.Clamp(number, 0, 1_000_000));
            }
        }))
    {
        Control = new MenuControl(ControlKind.Link, value == 0 ? Loca.Text("common.unlimited") : Loca.Text("common.megabytes", value)),
        Help = HelpOf(key),
    };

    private void ShowModKeys() => OpenMenu(new MenuPage(
        () => Loca.Text("options.mod_keys").ToUpper(),
        () => m_Session!.Client.Actions.Select(action => new MenuItem(
            Loca.Text("options.mod_key", Loca.Text(action.NameKey), GameSession.KeyOf(m_Settings, action)),
            () => m_Menu.AskKey(key => m_Settings.ActionKeys[action.Id] = key.ToString()))).ToList(),
        ShowOptions));
}
