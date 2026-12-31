using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using Godot;
using SubnetZero.Core;

namespace SubnetZero.Game;

/// <summary>Personal settings. Every page is a tab, every entry explains itself, and everything changes at once.</summary>
public sealed partial class Main
{
    /// <param name="Key">Name of the tab.</param>
    private sealed record OptionPage(string Key, Action Open, Func<List<MenuItem>> Items)
    {
        public Func<string>? Note { get; init; }
        public Func<MenuPreview>? Preview { get; init; }
    }

    /// <summary>How everything was after the installation. Only for comparing.</summary>
    private readonly UserSettings m_Standard = UserSettings.Standard();

    // Several settings change at once.
    private bool m_IsChanging;

    private static readonly int[] m_FrameLimits = [0, 60, 90, 120, 144, 165, 240, 360];

    public void ShowOptions() => OpenOptions("options.general");

    private List<MenuItem> GeneralItems() =>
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
        SlideItem("options.rain", m_Settings.RainVolume, 0, 1, 0.05f, Percent, value => m_Settings.RainVolume = value),
        ChoiceItem("options.headshot", [.. HeadshotSounds.NameKeys.Select(key => Loca.Text(key))], HeadshotSounds.IndexOf(m_Settings.HeadshotSound), index =>
        {
            m_Settings.HeadshotSound = HeadshotSounds.Choices[index];
            PlaySample(m_MenuAssets?.AnyOf(HeadshotSounds.FilesOf(m_Settings.HeadshotSound)));
        }),
        ChoiceItem("options.fanfare", [.. FanfareSounds.NameKeys.Select(key => Loca.Text(key))], FanfareSounds.IndexOf(m_Settings.FanfareSound), index =>
        {
            m_Settings.FanfareSound = FanfareSounds.Choices[index];
            PlaySample(m_MenuAssets?.AnyOf(FanfareSounds.FilesOf(m_Settings.FanfareSound)));
        }),
        ChoiceItem("options.streaks", [Loca.Text("options.streaks_off"), Loca.Text("options.streaks_text"), Loca.Text("options.streaks_voice")], m_Settings.KillStreaks, index =>
        {
            m_Settings.KillStreaks = index;
            PlaySample(index == StreakAnnouncer.Voice ? m_MenuAssets?.Sound(StreakAnnouncer.FileOf(StreakCall.MonsterKill)) : null);
        }),
        SlideItem("options.sensitivity", m_Settings.MouseSensitivity, 0.1f, 5, 0.05f, value => value.ToString("0.0#"), value => m_Settings.MouseSensitivity = value),
        ChoiceItem("options.kill_cam", [Loca.Text("options.kill_cam_off"), Loca.Text("options.kill_cam_short"), Loca.Text("options.kill_cam_full")], m_Settings.KillCam, index => m_Settings.KillCam = index),
    ];

    /// <summary>Whoever chooses a sound wants to hear it.</summary>
    private void PlaySample(AudioStream? sound)
    {
        m_Sample.Stop();
        if (sound is not null)
        {
            m_Sample.Stream = sound;
            m_Sample.Play();
        }
    }

    public void ShowGraphicOptions() => OpenOptions("options.graphics");

    private List<MenuItem> GraphicItems() =>
    [
        ChoiceItem("options.quality", QualityNames(), m_Settings.Quality, index => m_Settings.Graphics = m_Settings.Graphics.WithQuality(index)),
        ToggleItem("options.fullscreen", m_Settings.FullScreen, value => m_Settings.FullScreen = value),
        SlideItem("options.fov", m_Settings.FieldOfView, 50, 85, 1, value => $"{value:0}°", value => m_Settings.FieldOfView = value),
        ToggleItem("options.vsync", m_Settings.VSync, value => m_Settings.VSync = value),
        ChoiceItem("options.max_fps", [.. m_FrameLimits.Select(limit => limit == 0 ? Loca.Text("common.unlimited") : $"{limit}")], Math.Max(0, Array.IndexOf(m_FrameLimits, m_Settings.MaxFps)), index => m_Settings.MaxFps = m_FrameLimits[index]),
        .. GraphicsParts.Groups.SelectMany(group => group.Parts.Select(PartItem).Prepend(new MenuItem(Loca.Text(group.NameKey), null) { Control = new MenuControl(ControlKind.Heading) })),
    ];

    /// <summary>The one in use says so when something below it was changed by hand.</summary>
    private string[] QualityNames()
    {
        string[] names = [Loca.Text("options.low"), Loca.Text("options.medium"), Loca.Text("options.high"), Loca.Text("options.ultra")];
        if (m_Settings.Graphics.IsAdjusted)
        {
            names[m_Settings.Quality] = Loca.Text("graphics.adjusted", names[m_Settings.Quality]);
        }

        return names;
    }

    /// <summary>One part of the picture. Taking it back lets it follow the quality again.</summary>
    private MenuItem PartItem(GraphicsPart part)
    {
        GraphicsChoice graphics = m_Settings.Graphics;
        int level = graphics[part];
        void Set(int wanted) => ChangeSettings(() => m_Settings.Graphics = m_Settings.Graphics.With(part, (wanted + part.Names.Length) % part.Names.Length));
        Action? reset = level == graphics.Preset(part) ? null : () => Set(graphics.Preset(part));
        // Grey, with the reason in the place of the value.
        string? idle = part.IsDemanding && !WorldView.HasEverything ? "graphics.impossible"
            : (part == GraphicsParts.Scale || part == GraphicsParts.Sharpness) && (graphics[GraphicsParts.Upscaling] == 0 || !WorldView.HasEverything) ? "graphics.needs_fsr"
            : part == GraphicsParts.Wires && (!graphics.CanSampleWires || !WorldView.HasEverything) ? "graphics.needs_native"
            : part == GraphicsParts.Edges && graphics.SmoothsItself && WorldView.HasEverything ? "graphics.done_by_fsr" : null;
        string name = Loca.Text(idle ?? part.Names[level]);
        MenuControl control = idle is not null ? new MenuControl(ControlKind.Link, name)
            : part.Names.Length == 2 ? new MenuControl(ControlKind.Toggle, name) { On = level == 1 }
            : new MenuControl(ControlKind.Choice, name) { Index = level, Count = part.Names.Length, Turn = way => Set(level + way) };
        return new MenuItem(Loca.Text(part.NameKey, name), idle is null ? () => Set(level + 1) : null)
        {
            Control = control with { Changed = reset is not null },
            Reset = reset,
            Help = HelpOf(part.NameKey),
        };
    }

    /// <summary>Size, colors and contrast of everything on the screen. The picture next to the list changes at once.</summary>
    public void ShowDisplayOptions() => OpenOptions("options.display");

    private List<MenuItem> DisplayItems() =>
    [
        SlideItem("display.scale", m_Settings.HudScale, 0.7f, 1.4f, 0.05f, Percent, value => m_Settings.HudScale = value),
        SlideItem("display.opacity", m_Settings.HudOpacity, 0.2f, 1, 0.05f, Percent, value => m_Settings.HudOpacity = value),
        ChoiceItem("display.accent", [.. HudTheme.Accents.Select(accent => Loca.Text(accent.Key)), Loca.Text("color.team")], m_Settings.HudAccent, index => m_Settings.HudAccent = index),
        ChoiceItem("display.palette", [.. HudTheme.Palettes.Select(palette => Loca.Text(palette))], m_Settings.HudPalette, index => m_Settings.HudPalette = index),
        ToggleItem("display.contrast", m_Settings.HudContrast, value => m_Settings.HudContrast = value),
        SlideItem("display.red_edge", m_Settings.HudRedEdge, 0, 1.5f, 0.05f, Percent, value => m_Settings.HudRedEdge = value),
    ];

    public void ShowCrosshairOptions() => OpenOptions("options.crosshair");

    private List<MenuItem> CrosshairItems() =>
    [
        ChoiceItem("crosshair.color", [.. HudTheme.CrosshairColors.Select(color => Loca.Text(color.Key))], m_Settings.CrosshairColor, index => m_Settings.CrosshairColor = index),
        SlideItem("crosshair.thickness", m_Settings.CrosshairThickness, 1, 6, 0.5f, value => $"{value:0.#}", value => m_Settings.CrosshairThickness = value),
        SlideItem("crosshair.length", m_Settings.CrosshairLength, 0, 24, 1, value => $"{value:0.#}", value => m_Settings.CrosshairLength = value),
        SlideItem("crosshair.gap", m_Settings.CrosshairGap, 0, 20, 1, value => $"{value:0.#}", value => m_Settings.CrosshairGap = value),
        ToggleItem("crosshair.outline", m_Settings.CrosshairOutline, value => m_Settings.CrosshairOutline = value),
        ToggleItem("crosshair.dot", m_Settings.CrosshairDot, value => m_Settings.CrosshairDot = value),
    ];

    /// <summary>Blood, corpses and jokes. Everybody decides for his own screen.</summary>
    public void ShowEffectOptions() => OpenOptions("options.effects");

    private List<MenuItem> EffectItems() =>
    [
        ChoiceItem("effects.blood", [Loca.Text("effects.blood_none"), Loca.Text("effects.blood_little"), Loca.Text("effects.blood_normal"), Loca.Text("effects.blood_much"), Loca.Text("effects.blood_extreme")], m_Settings.Blood, index => m_Settings.Blood = index),
        SlideItem("effects.corpse_seconds", m_Settings.CorpseSeconds, 0, 60, 5, value => $"{value:0} s", value => m_Settings.CorpseSeconds = (int)value),
        SlideItem("effects.cases", m_Settings.CaseSeconds, 0, 300, 10, value => $"{value:0} s", value => m_Settings.CaseSeconds = (int)value),
        ToggleItem("effects.debris", m_Settings.DebrisStays, value => m_Settings.DebrisStays = value),
        ToggleItem("effects.shards", m_Settings.ShardsStay, value => m_Settings.ShardsStay = value),
        ToggleItem("effects.marks", m_Settings.MarksStay, value => m_Settings.MarksStay = value),
        ToggleItem("effects.blood_stays", m_Settings.BloodStays, value => m_Settings.BloodStays = value),
        new MenuItem(Loca.Text("effects.tidy"), m_Settings.IsTidy() ? null : () => ChangeSettings(m_Settings.Tidy)) { Help = HelpOf("effects.tidy") },
        SlideItem("effects.corpses", m_Settings.MaxCorpses, 0, 32, 4, value => $"{value:0}", value => m_Settings.MaxCorpses = (int)value),
        SlideItem("effects.funny_falls", m_Settings.FunnyFallPercent, 0, 100, 5, value => $"{value:0} %", value => m_Settings.FunnyFallPercent = (int)value),
        SlideItem("effects.screams", m_Settings.ScreamPercent, 0, 100, 5, value => $"{value:0} %", value => m_Settings.ScreamPercent = (int)value),
        ToggleItem("effects.legs", m_Settings.ShowOwnLegs, value => m_Settings.ShowOwnLegs = value),
    ];

    private void ShowModOptions() => OpenOptions("options.mods");

    private List<MenuItem> ModItems() =>
    [
        ToggleItem("options.share_mods", m_Settings.ShareMods, value => m_Settings.ShareMods = value),
        MegabytesItem("options.mod_cache", m_Settings.ModCacheMegabytes, value => m_Settings.ModCacheMegabytes = m_Cache.MaxMegabytes = value),
        MegabytesItem("options.mod_download", m_Settings.ModDownloadMegabytes, value => m_Settings.ModDownloadMegabytes = m_Cache.MaxDownloadMegabytes = value),
    ];

    /// <summary>All pages in the order of their tabs. Taking back everything goes through the same entries that are shown.</summary>
    private OptionPage[] OptionPages() =>
    [
        new("options.general", ShowOptions, GeneralItems),
        new("options.keys", ShowKeyOptions, KeyItems) { Note = KeyNote },
        new("options.graphics", ShowGraphicOptions, GraphicItems),
        new("options.display", ShowDisplayOptions, DisplayItems) { Preview = () => new MenuPreview("display", Loca.Text("options.preview")) { Display = m_Settings } },
        new("options.crosshair", ShowCrosshairOptions, CrosshairItems) { Preview = () => new MenuPreview("crosshair", Loca.Text("options.preview")) { Display = m_Settings } },
        new("options.effects", ShowEffectOptions, EffectItems),
        new("options.mods", ShowModOptions, ModItems) { Note = () => Loca.Text("options.mods_note", m_Cache.SizeInBytes >> 20) },
    ];

    private void OpenOptions(string tab)
    {
        OptionPage[] pages = OptionPages();
        OptionPage page = pages.First(entry => entry.Key == tab);
        OpenMenu(new MenuPage(() => Loca.Text("options.title"), () => [.. page.Items(), .. ResetItems(page)], CloseOptions, null, page.Note, page.Preview)
        {
            Tabs = () => [.. pages.Select(entry => new MenuTab(Loca.Text(entry.Key), entry == page, entry.Open))],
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

    // ---------- Back to the standard ----------

    /// <summary>The last entries of each page. Grey as long as there is nothing to take back.</summary>
    private IEnumerable<MenuItem> ResetItems(OptionPage page)
    {
        yield return ResetItem("reset.page", page, [page]);
        if (page.Key == "options.general")
        {
            yield return ResetItem("reset.all", page, OptionPages());
        }
    }

    private MenuItem ResetItem(string key, OptionPage back, IReadOnlyList<OptionPage> pages)
    {
        bool changed = pages.Any(page => page.Items().Any(item => item.Reset is not null)) || (pages.Any(IsKeyPage) && m_Settings.ActionKeys.Count > 0);
        return new MenuItem(Loca.Text(key), changed ? () => AskForReset(key, back, pages) : null) { Help = HelpOf(key) };
    }

    /// <summary>No is the first entry. Everything without an entry of its own, such as names, loadouts and presets, is not touched.</summary>
    private void AskForReset(string key, OptionPage back, IReadOnlyList<OptionPage> pages) => OpenMenu(new MenuPage(
        () => Loca.Text(key).ToUpper(),
        () =>
        [
            new MenuItem(Loca.Text("reset.no"), back.Open),
            new MenuItem(Loca.Text("reset.yes"), () =>
            {
                ResetPages(pages);
                back.Open();
            }),
        ],
        back.Open,
        null,
        () => HelpOf(key)));

    private void ResetPages(IReadOnlyList<OptionPage> pages) => ChangeSettings(() =>
    {
        foreach (OptionPage page in pages)
        {
            if (IsKeyPage(page))
            {
                // Also those of mods that are not here at the moment.
                m_Settings.ActionKeys.Clear();
                continue;
            }

            foreach (MenuItem item in page.Items())
            {
                item.Reset?.Invoke();
            }
        }
    });

    private static bool IsKeyPage(OptionPage page) => page.Key == "options.keys";

    /// <summary>Takes back the setting an entry reads its value from, or null if it has the standard value.</summary>
    /// <param name="source">The code behind the value, filled in by the compiler. So no entry can forget it.</param>
    private Action? ResetOf(string source)
    {
        if (StandardValues.NameIn(source, nameof(m_Settings)) is not string name || StandardValues.IsStandard(m_Settings, m_Standard, name))
        {
            return null;
        }

        return () => ChangeSettings(() => StandardValues.Reset(m_Settings, m_Standard, name));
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

    private MenuItem ToggleItem(string key, bool on, Action<bool> set, [CallerArgumentExpression(nameof(on))] string source = "") => new(Loca.Text(key, OnOff(on)), () => ChangeSettings(() => set(!on)))
    {
        Control = new MenuControl(ControlKind.Toggle, OnOff(on)) { On = on, Changed = ResetOf(source) is not null },
        Reset = ResetOf(source),
        Help = HelpOf(key),
    };

    private MenuItem ChoiceItem(string key, IReadOnlyList<string> names, int index, Action<int> set, [CallerArgumentExpression(nameof(index))] string source = "")
    {
        int now = Math.Clamp(index, 0, names.Count - 1);
        void Turn(int way) => ChangeSettings(() => set((now + way + names.Count) % names.Count));
        return new MenuItem(Loca.Text(key, names[now]), () => Turn(1))
        {
            Control = new MenuControl(ControlKind.Choice, names[now]) { Index = now, Count = names.Count, Turn = Turn, Changed = ResetOf(source) is not null },
            Reset = ResetOf(source),
            Help = HelpOf(key),
        };
    }

    /// <summary>With the digits it goes one tenth further each time, and after the end it starts again.</summary>
    private MenuItem SlideItem(string key, float value, float min, float max, float step, Func<float, string> format, Action<float> set, [CallerArgumentExpression(nameof(value))] string source = "")
    {
        void Set(float wanted) => ChangeSettings(() => set(Math.Clamp(MathF.Round(MathF.Round(wanted / step) * step, 3), min, max)));
        return new MenuItem(Loca.Text(key, format(value)), () => Set(value >= max - (step / 2) ? min : value + MathF.Max(step, (max - min) / 10)))
        {
            Control = new MenuControl(ControlKind.Slider, format(value)) { Share = (value - min) / (max - min), Slide = share => Set(min + (share * (max - min))), Turn = way => Set(value + (way * step)), Changed = ResetOf(source) is not null },
            Reset = ResetOf(source),
            Help = HelpOf(key),
        };
    }

    private void ChangeSettings(Action change)
    {
        if (m_IsChanging)
        {
            // Part of a larger change, which applies everything at its end.
            change();
            return;
        }

        bool full = m_Settings.FullScreen;
        m_IsChanging = true;
        change();
        m_IsChanging = false;
        if (Loca.Language != m_Settings.Language)
        {
            Loca.SetLanguage(m_Settings.Language);
        }

        (m_Cache.MaxMegabytes, m_Cache.MaxDownloadMegabytes) = (m_Settings.ModCacheMegabytes, m_Settings.ModDownloadMegabytes);
        m_Settings.ApplySound();
        m_Settings.ApplyScreen(full != m_Settings.FullScreen);
        HudTheme.Apply(m_Settings);
        m_Session?.ApplySettings();
        m_Menu.ApplyTheme();
    }

    private static string Percent(float value) => $"{MathF.Round(value * 100)} %";

    private static string OnOff(bool value) => Loca.Text(value ? "common.on" : "common.off");

    private MenuItem MegabytesItem(string key, int value, Action<int> change, [CallerArgumentExpression(nameof(value))] string source = "") => new(
        Loca.Text(key, value == 0 ? Loca.Text("common.unlimited") : Loca.Text("common.megabytes", value)),
        () => m_Menu.Edit(value.ToString(), 7, text =>
        {
            if (int.TryParse(text, out int number))
            {
                change(Math.Clamp(number, 0, 1_000_000));
            }
        }))
    {
        Control = new MenuControl(ControlKind.Link, value == 0 ? Loca.Text("common.unlimited") : Loca.Text("common.megabytes", value)) { Changed = ResetOf(source) is not null },
        Reset = ResetOf(source),
        Help = HelpOf(key),
    };
}
