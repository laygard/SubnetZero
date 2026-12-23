using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace SubnetZero.Game;

/// <param name="Text">Already translated text.</param>
/// <param name="Action">What happens on selection, or null for a greyed-out entry that keeps its number.</param>
/// <param name="Preview">Shown next to the list while the entry is below the mouse.</param>
public sealed record MenuItem(string Text, Action? Action, MenuPreview? Preview = null);

/// <param name="Build">Creates the entries. Called again regularly, so lists stay up to date.</param>
/// <param name="Note">Optional text below the entries.</param>
/// <param name="Back">Action for key 0.</param>
/// <param name="Preview">Shown next to the list for all entries that have none of their own.</param>
public sealed record MenuPage(
    Func<string> Title, Func<IReadOnlyList<MenuItem>> Build, Action Back, Func<string>? BackText = null, Func<string>? Note = null, Func<MenuPreview>? Preview = null);

/// <summary>
/// Numbered menu. Keys 1 to 9 select, 0 goes back, and everything can be clicked.
/// The arrow keys and Enter work as well. Next to the list there is room for a picture of the current entry.
/// Mods create their menus through the same class.
/// </summary>
public sealed partial class TextMenu : Control
{
    private const int ItemsPerPage = 9;
    private const double RefreshSeconds = 0.25;
    private const int FontSize = 26;
    private const float PaneGap = 16;

    /// <summary>Upper left corner of the list, and the distance the pane keeps to the right border.</summary>
    private static readonly Vector2 m_Corner = new(60, 220);

    private readonly VBoxContainer m_Lines = new();
    private readonly PanelContainer m_Panel = new();
    private readonly LineEdit m_Edit = new();
    private readonly Label m_EditHint = new();
    private readonly List<Action> m_Actions = [];
    private readonly MenuPane m_Pane = new() { Visible = false };
    private readonly List<(Button Button, int Digit)> m_Buttons = [];
    private readonly StyleBoxEmpty m_Plain = new();
    private IReadOnlyList<MenuPreview?> m_Previews = [];
    private MenuPage? m_Page;
    private Action<string>? m_EditDone;
    private Action<Key>? m_KeyDone;
    private string m_Shown = "";
    private double m_SinceRefresh;
    private int m_FirstItem;

    // Digit of the marked entry, by mouse or arrow keys. -1 if there is none yet.
    private int m_Marked = -1;

    public static Font MenuFont { get; } = new SystemFont
    {
        FontNames = ["Consolas", "Menlo", "DejaVu Sans Mono", "Liberation Mono", "monospace"],
        AllowSystemFallback = true,
    };

    public bool IsOpen => m_Page is not null;

    /// <summary>The visible text, for automatic tests.</summary>
    public string ShownText => m_Shown;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
        m_Plain.SetContentMarginAll(5);
        m_Panel.Position = m_Corner;
        m_Panel.CustomMinimumSize = new Vector2(620, 0);
        AddChild(m_Panel);
        AddChild(m_Pane);

        var column = new VBoxContainer();
        m_Panel.AddChild(column);
        m_Lines.AddThemeConstantOverride("separation", 4);
        column.AddChild(m_Lines);
        m_Edit.AddThemeFontOverride("font", MenuFont);
        m_Edit.AddThemeFontSizeOverride("font_size", FontSize);
        m_Edit.TextSubmitted += OnEditSubmitted;
        m_Edit.Visible = false;
        column.AddChild(m_Edit);
        Style(m_EditHint, new Color(1, 1, 1, 0.6f));
        m_EditHint.Visible = false;
        column.AddChild(m_EditHint);
        Visible = false;
    }

    public void Open(MenuPage page)
    {
        CloseEdit();
        m_Page = page;
        m_FirstItem = 0;
        m_Marked = -1;
        m_Shown = "";
        m_Panel.AddThemeStyleboxOverride("panel", HudTheme.Panel(HudTheme.Accent, Mathf.Max(HudTheme.Opacity, 0.82f), 26));
        m_Pane.Clear();
        Visible = true;
        Refresh();
    }

    public void Close()
    {
        CloseEdit();
        m_Page = null;
        // Models in the pane must not go on turning where nobody sees them.
        m_Pane.Clear();
        Visible = false;
    }

    /// <summary>Asks for a text below the menu. While it is open, digits are typed instead of selecting entries.</summary>
    public void Edit(string value, int maxLength, Action<string> done, bool secret = false)
    {
        m_EditDone = done;
        m_Edit.Text = value;
        m_Edit.MaxLength = maxLength;
        m_Edit.Secret = secret;
        m_Edit.Visible = true;
        m_EditHint.Text = Loca.Text("common.edit_hint");
        m_EditHint.Visible = true;
        // Deferred: otherwise the digit that opened the field would also be typed into it.
        m_Edit.CallDeferred(Control.MethodName.GrabFocus);
        m_Edit.CallDeferred(LineEdit.MethodName.SelectAll);
    }

    /// <summary>Waits for one key. Escape keeps the old one.</summary>
    public void AskKey(Action<Key> done)
    {
        m_KeyDone = done;
        m_EditHint.Text = Loca.Text("common.key_hint");
        m_EditHint.Visible = true;
    }

    /// <summary>After a change of the colors.</summary>
    public void ApplyTheme()
    {
        m_Panel.AddThemeStyleboxOverride("panel", HudTheme.Panel(HudTheme.Accent, Mathf.Max(HudTheme.Opacity, 0.82f), 26));
        m_Pane.Clear();
        m_Shown = "";
        Refresh();
    }

    public override void _Process(double delta)
    {
        m_SinceRefresh += delta;
        if (IsOpen && m_SinceRefresh >= RefreshSeconds)
        {
            Refresh();
        }
    }

    public override void _Input(InputEvent @event)
    {
        if (!IsOpen || @event is not InputEventKey { Pressed: true, Echo: false } key)
        {
            return;
        }

        if (m_KeyDone is not null)
        {
            Action<Key> done = m_KeyDone;
            CloseEdit();
            if (key.PhysicalKeycode != Key.Escape)
            {
                done(key.PhysicalKeycode);
            }

            GetViewport().SetInputAsHandled();
            Refresh();
            return;
        }

        if (m_EditDone is not null)
        {
            if (key.PhysicalKeycode == Key.Escape)
            {
                CloseEdit();
                GetViewport().SetInputAsHandled();
            }

            return;
        }

        int digit = key.PhysicalKeycode switch
        {
            >= Key.Key0 and <= Key.Key9 => (int)(key.PhysicalKeycode - Key.Key0),
            >= Key.Kp0 and <= Key.Kp9 => (int)(key.PhysicalKeycode - Key.Kp0),
            Key.Escape => 0,
            _ => -1,
        };
        if (digit >= 0)
        {
            GetViewport().SetInputAsHandled();
            Select(digit);
        }
        else if (key.PhysicalKeycode is Key.Up or Key.Down)
        {
            GetViewport().SetInputAsHandled();
            MarkNext(key.PhysicalKeycode == Key.Up ? -1 : 1);
        }
        else if (key.PhysicalKeycode is Key.Enter or Key.KpEnter && m_Marked >= 0)
        {
            GetViewport().SetInputAsHandled();
            Select(m_Marked);
        }
    }

    /// <summary>Goes through the entries in the order in which they are on the screen, the way back comes last.</summary>
    private void MarkNext(int step)
    {
        int count = m_Buttons.Count;
        if (count > 0)
        {
            int index = m_Buttons.FindIndex(entry => entry.Digit == m_Marked);
            Mark(m_Buttons[index < 0 ? (step > 0 ? 0 : count - 1) : (index + step + count) % count].Digit);
        }
    }

    /// <summary>Marks an entry and shows its picture, without selecting it.</summary>
    public void Mark(int digit)
    {
        m_Marked = digit;
        ShowMark();
        ShowPane();
    }

    private void ShowMark()
    {
        StyleBoxFlat marked = HudTheme.Panel(HudTheme.Accent);
        marked.BgColor = HudTheme.Accent with { A = 0.2f };
        marked.SetContentMarginAll(5);
        foreach ((Button button, int digit) in m_Buttons)
        {
            StyleBox style = digit == m_Marked ? marked : m_Plain;
            foreach (string state in new[] { "normal", "hover", "pressed", "disabled", "hover_pressed" })
            {
                button.AddThemeStyleboxOverride(state, style);
            }
        }
    }

    private void ShowPane()
    {
        if (Input.MouseMode == Input.MouseModeEnum.Captured)
        {
            // The player looks around at the same time and needs the middle of the screen.
            m_Pane.Clear();
            return;
        }

        MenuPreview? preview = m_Marked > 0 && m_Marked <= m_Previews.Count ? m_Previews[m_Marked - 1] : null;
        preview ??= m_Page?.Preview?.Invoke() ?? m_Previews.FirstOrDefault(entry => entry is not null);
        float left = m_Corner.X + m_Panel.GetCombinedMinimumSize().X + PaneGap;
        // Very long lists of servers need the whole width.
        if (preview is null || left + MenuPane.PaneWidth + (m_Corner.X / 2) > Size.X)
        {
            m_Pane.Clear();
            return;
        }

        m_Pane.Position = new Vector2(left, m_Corner.Y);
        m_Pane.Show(preview);
    }

    public void Select(int digit)
    {
        Refresh();
        if (digit < m_Actions.Count)
        {
            m_Actions[digit]();
        }
    }

    private void Refresh()
    {
        if (m_Page is null)
        {
            return;
        }

        m_SinceRefresh = 0;
        IReadOnlyList<MenuItem> items = m_Page.Build();
        bool paged = items.Count > ItemsPerPage;
        int visibleCount = paged ? ItemsPerPage - 1 : ItemsPerPage;
        if (m_FirstItem >= items.Count)
        {
            m_FirstItem = 0;
        }

        var lines = new List<(string Text, Action? Action)>();
        m_Previews = items.Skip(m_FirstItem).Take(visibleCount).Select(item => item.Preview).ToList();
        foreach (MenuItem item in items.Skip(m_FirstItem).Take(visibleCount))
        {
            lines.Add(($"{lines.Count + 1}. {item.Text}", item.Action));
        }

        if (paged)
        {
            while (lines.Count < ItemsPerPage - 1)
            {
                lines.Add(("", null));
            }

            lines.Add(($"9. {Loca.Text("common.next_page")}", () =>
            {
                m_FirstItem += visibleCount;
                Refresh();
            }));
        }

        string back = $"0. {m_Page.BackText?.Invoke() ?? Loca.Text("common.back")}";
        string title = m_Page.Title();
        string note = m_Page.Note?.Invoke() ?? "";
        m_Actions.Clear();
        m_Actions.Add(m_Page.Back);
        m_Actions.AddRange(lines.Select(line => line.Action ?? (() => { })));

        // Rebuilding while the mouse button is down would swallow clicks, so only do it when something changed.
        string shown = string.Join('\n', [title, .. lines.Select(line => $"{line.Text}|{line.Action is not null}"), back, note]);
        if (shown == m_Shown)
        {
            ShowPane();
            return;
        }

        m_Shown = shown;
        foreach (Node child in m_Lines.GetChildren())
        {
            m_Lines.RemoveChild(child);
            child.QueueFree();
        }

        m_Buttons.Clear();
        AddLabel(title, HudTheme.Accent);
        AddLabel("", Colors.White);
        for (int i = 0; i < lines.Count; i++)
        {
            AddButton(lines[i].Text, i + 1, lines[i].Action is not null);
        }

        AddLabel("", Colors.White);
        AddButton(back, 0, true);
        if (note.Length > 0)
        {
            AddLabel("", Colors.White);
            AddLabel(note, new Color(1, 1, 1, 0.75f));
        }

        m_Panel.ResetSize();
        ShowMark();
        ShowPane();
    }

    private void AddButton(string text, int digit, bool enabled)
    {
        var button = new Button
        {
            Text = text,
            Disabled = !enabled,
            Alignment = HorizontalAlignment.Left,
            FocusMode = FocusModeEnum.None,
        };
        button.AddThemeFontOverride("font", MenuFont);
        button.AddThemeFontSizeOverride("font_size", FontSize);
        button.AddThemeColorOverride("font_color", HudTheme.Text);
        button.AddThemeColorOverride("font_disabled_color", new Color(1, 1, 1, HudTheme.Contrast ? 0.55f : 0.38f));
        button.Pressed += () =>
        {
            if (m_EditDone is null && m_KeyDone is null)
            {
                Select(digit);
            }
        };
        button.MouseEntered += () => Mark(digit);
        m_Buttons.Add((button, digit));
        m_Lines.AddChild(button);
    }

    private void AddLabel(string text, Color color)
    {
        var label = new Label { Text = text };
        Style(label, color);
        m_Lines.AddChild(label);
    }

    private void OnEditSubmitted(string text)
    {
        Action<string>? done = m_EditDone;
        CloseEdit();
        done?.Invoke(text);
        m_Shown = "";
        Refresh();
    }

    private void CloseEdit()
    {
        m_EditDone = null;
        m_KeyDone = null;
        m_Edit.ReleaseFocus();
        m_Edit.Visible = false;
        m_EditHint.Visible = false;
    }

    private static void Style(Label label, Color color)
    {
        label.AddThemeFontOverride("font", MenuFont);
        label.AddThemeFontSizeOverride("font_size", FontSize - 4);
        label.AddThemeColorOverride("font_color", color);
    }
}
