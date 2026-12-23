using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SubnetZero.Core;

namespace SubnetZero.Game;

/// <summary>Personal settings.</summary>
public sealed partial class Main
{
    private void ShowOptions() => OpenMenu(new MenuPage(
        () => Loca.Text("options.title"),
        () =>
        [
            new MenuItem(Loca.Text("options.name", m_Settings.PlayerName), () => m_Menu.Edit(m_Settings.PlayerName, TextRules.MaxPlayerNameLength, text =>
            {
                string name = TextRules.Clean(text, TextRules.MaxPlayerNameLength);
                m_Settings.PlayerName = name.Length > 0 ? name : m_Settings.PlayerName;
            })),
            new MenuItem(Loca.Text("options.language", Loca.Text("language.name")), () =>
            {
                int next = (Array.IndexOf(Loca.Languages, m_Settings.Language) + 1) % Loca.Languages.Length;
                m_Settings.Language = Loca.Languages[next];
                Loca.SetLanguage(m_Settings.Language);
            }),
            new MenuItem(Loca.Text("options.sensitivity", m_Settings.MouseSensitivity.ToString("0.0#")), () =>
                m_Menu.Edit(m_Settings.MouseSensitivity.ToString("0.0#"), 5, text =>
                {
                    if (float.TryParse(text.Replace(',', '.'), System.Globalization.CultureInfo.InvariantCulture, out float value) && float.IsFinite(value))
                    {
                        m_Settings.MouseSensitivity = Math.Clamp(value, 0.1f, 10f);
                    }
                })),
            new MenuItem(Loca.Text("options.quality", Loca.Text(m_Settings.Quality switch { 0 => "options.low", 1 => "options.medium", _ => "options.high" })), () =>
                m_Settings.Quality = (m_Settings.Quality + 1) % 3),
            new MenuItem(Loca.Text("options.display"), ShowDisplayOptions),
            new MenuItem(Loca.Text("options.effects"), ShowEffectOptions),
            new MenuItem(Loca.Text("options.mod_keys"), m_Session?.Client.Actions.Count > 0 ? ShowModKeys : null),
            new MenuItem(Loca.Text("options.mods"), ShowModOptions),
            new MenuItem(Loca.Text("options.fullscreen", Loca.Text(m_Settings.FullScreen ? "common.on" : "common.off")), () =>
            {
                m_Settings.FullScreen = !m_Settings.FullScreen;
                m_Settings.Apply();
            }),
        ],
        () =>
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
        }));

    /// <summary>Size, colors and contrast of everything on the screen. The picture next to the list changes at once.</summary>
    public void ShowDisplayOptions() => OpenMenu(new MenuPage(
        () => Loca.Text("options.display").ToUpper(),
        () =>
        [
            StepItem("display.scale", Percent(m_Settings.HudScale), () => m_Settings.HudScale = Step(m_Settings.HudScale, 0.7f, 1.4f, 0.1f)),
            StepItem("display.opacity", Percent(m_Settings.HudOpacity), () => m_Settings.HudOpacity = Step(m_Settings.HudOpacity, 0.2f, 1, 0.1f)),
            StepItem("display.accent", Loca.Text(m_Settings.HudAccent < HudTheme.Accents.Length ? HudTheme.Accents[m_Settings.HudAccent].Key : "color.team"),
                () => m_Settings.HudAccent = (m_Settings.HudAccent + 1) % (HudTheme.Accents.Length + 1)),
            StepItem("display.palette", Loca.Text(HudTheme.Palettes[m_Settings.HudPalette]), () => m_Settings.HudPalette = (m_Settings.HudPalette + 1) % HudTheme.Palettes.Length),
            StepItem("display.contrast", OnOff(m_Settings.HudContrast), () => m_Settings.HudContrast = !m_Settings.HudContrast),
            StepItem("display.red_edge", Percent(m_Settings.HudRedEdge), () => m_Settings.HudRedEdge = Step(m_Settings.HudRedEdge, 0, 1.5f, 0.25f)),
            new MenuItem(Loca.Text("options.crosshair"), ShowCrosshairOptions),
            new MenuItem(Loca.Text("display.reset"), () => ChangeDisplay(m_Settings.ResetDisplay)),
        ],
        ShowOptions,
        null,
        () => Loca.Text("display.note"),
        () => new MenuPreview("display", Loca.Text("options.preview")) { Display = m_Settings }));

    /// <summary>Blood, corpses and jokes. Everybody decides for his own screen.</summary>
    public void ShowEffectOptions() => OpenMenu(new MenuPage(
        () => Loca.Text("options.effects").ToUpper(),
        () =>
        [
            StepItem("effects.blood", Loca.Text(m_Settings.Blood switch { 0 => "effects.blood_none", 1 => "effects.blood_little", _ => "effects.blood_normal" }), () => m_Settings.Blood = (m_Settings.Blood + 1) % 3),
            StepItem("effects.corpse_seconds", m_Settings.CorpseSeconds.ToString(), () => m_Settings.CorpseSeconds = (int)Step(m_Settings.CorpseSeconds, 0, 60, 10)),
            StepItem("effects.corpses", m_Settings.MaxCorpses.ToString(), () => m_Settings.MaxCorpses = (int)Step(m_Settings.MaxCorpses, 0, 32, 8)),
            StepItem("effects.funny_falls", $"{m_Settings.FunnyFallPercent} %", () => m_Settings.FunnyFallPercent = (int)Step(m_Settings.FunnyFallPercent, 0, 100, 25)),
            StepItem("effects.screams", $"{m_Settings.ScreamPercent} %", () => m_Settings.ScreamPercent = (int)Step(m_Settings.ScreamPercent, 0, 100, 25)),
            StepItem("effects.legs", OnOff(m_Settings.ShowOwnLegs), () => m_Settings.ShowOwnLegs = !m_Settings.ShowOwnLegs),
        ],
        ShowOptions,
        null,
        () => Loca.Text("effects.note")));

    public void ShowCrosshairOptions() => OpenMenu(new MenuPage(
        () => Loca.Text("options.crosshair").ToUpper(),
        () =>
        [
            StepItem("crosshair.color", Loca.Text(HudTheme.CrosshairColors[m_Settings.CrosshairColor].Key), () => m_Settings.CrosshairColor = (m_Settings.CrosshairColor + 1) % HudTheme.CrosshairColors.Length),
            StepItem("crosshair.thickness", $"{m_Settings.CrosshairThickness:0.#}", () => m_Settings.CrosshairThickness = Step(m_Settings.CrosshairThickness, 1, 6, 1)),
            StepItem("crosshair.length", $"{m_Settings.CrosshairLength:0.#}", () => m_Settings.CrosshairLength = Step(m_Settings.CrosshairLength, 0, 24, 2)),
            StepItem("crosshair.gap", $"{m_Settings.CrosshairGap:0.#}", () => m_Settings.CrosshairGap = Step(m_Settings.CrosshairGap, 0, 20, 2)),
            StepItem("crosshair.outline", OnOff(m_Settings.CrosshairOutline), () => m_Settings.CrosshairOutline = !m_Settings.CrosshairOutline),
            StepItem("crosshair.dot", OnOff(m_Settings.CrosshairDot), () => m_Settings.CrosshairDot = !m_Settings.CrosshairDot),
        ],
        ShowDisplayOptions,
        null,
        () => Loca.Text("crosshair.note"),
        () => new MenuPreview("crosshair", Loca.Text("options.preview")) { Display = m_Settings }));

    private MenuItem StepItem(string key, string value, Action change) => new(Loca.Text(key, value), () => ChangeDisplay(change));

    private void ChangeDisplay(Action change)
    {
        change();
        HudTheme.Apply(m_Settings);
        m_Session?.ApplySettings();
        m_Menu.ApplyTheme();
    }

    /// <summary>The next value. After the largest one it starts again with the smallest.</summary>
    private static float Step(float value, float min, float max, float step)
    {
        float next = MathF.Round((value + step) / step) * step;
        return value >= max - (step / 100) ? min : Math.Clamp(MathF.Round(next, 2), min, max);
    }

    private static string Percent(float value) => $"{MathF.Round(value * 100)} %";

    private static string OnOff(bool value) => Loca.Text(value ? "common.on" : "common.off");

    private void ShowModOptions() => OpenMenu(new MenuPage(
        () => Loca.Text("options.mods").ToUpper(),
        () =>
        [
            new MenuItem(Loca.Text("options.share_mods", Loca.Text(m_Settings.ShareMods ? "common.on" : "common.off")), () => m_Settings.ShareMods = !m_Settings.ShareMods),
            MegabytesItem("options.mod_cache", m_Settings.ModCacheMegabytes, value => m_Settings.ModCacheMegabytes = m_Cache.MaxMegabytes = value),
            MegabytesItem("options.mod_download", m_Settings.ModDownloadMegabytes, value => m_Settings.ModDownloadMegabytes = m_Cache.MaxDownloadMegabytes = value),
        ],
        ShowOptions,
        null,
        () => Loca.Text("options.mods_note", m_Cache.SizeInBytes >> 20)));

    private MenuItem MegabytesItem(string key, int value, Action<int> change) => new(
        Loca.Text(key, value == 0 ? Loca.Text("common.unlimited") : Loca.Text("common.megabytes", value)),
        () => m_Menu.Edit(value.ToString(), 7, text =>
        {
            if (int.TryParse(text, out int number))
            {
                change(Math.Clamp(number, 0, 1_000_000));
            }
        }));

    private void ShowModKeys() => OpenMenu(new MenuPage(
        () => Loca.Text("options.mod_keys").ToUpper(),
        () => m_Session!.Client.Actions.Select(action => new MenuItem(
            Loca.Text("options.mod_key", Loca.Text(action.NameKey), GameSession.KeyOf(m_Settings, action)),
            () => m_Menu.AskKey(key => m_Settings.ActionKeys[action.Id] = key.ToString()))).ToList(),
        ShowOptions));
}
