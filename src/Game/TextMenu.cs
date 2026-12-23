using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace SubnetZero.Game;

/// <param name="Text">Already translated text.</param>
/// <param name="Action">What happens on selection, or null for a greyed-out entry that keeps its number.</param>
public sealed record MenuItem(string Text, Action? Action);

/// <param name="Build">Creates the entries. Called again regularly, so lists stay up to date.</param>
/// <param name="Note">Optional text below the entries.</param>
/// <param name="Back">Action for key 0.</param>
public sealed record MenuPage(
    Func<string> Title, Func<IReadOnlyList<MenuItem>> Build, Action Back, Func<string>? BackText = null, Func<string>? Note = null);

/// <summary>
/// Plain numbered text menu. Keys 1 to 9 select, 0 goes back, the mouse is optional.
/// Mods create their menus through the same class.
/// </summary>
public sealed partial class TextMenu : Control
{
    private const int ItemsPerPage = 9;
    private const double RefreshSeconds = 0.25;
    private const int FontSize = 26;

    private readonly VBoxContainer m_Lines = new();
    private readonly PanelContainer m_Panel = new();
    private readonly LineEdit m_Edit = new();
    private readonly Label m_EditHint = new();
    private readonly List<Action> m_Actions = [];
    private MenuPage? m_Page;
    private Action<string>? m_EditDone;
    private Action<Key>? m_KeyDone;
    private string m_Shown = "";
    private double m_SinceRefresh;
    private int m_FirstItem;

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
        var background = new StyleBoxFlat { BgColor = new Color(0f, 0f, 0f, 0.6f) };
        background.SetContentMarginAll(28);
        m_Panel.AddThemeStyleboxOverride("panel", background);
        m_Panel.Position = new Vector2(60, 220);
        m_Panel.CustomMinimumSize = new Vector2(620, 0);
        AddChild(m_Panel);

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
        m_Shown = "";
        Visible = true;
        Refresh();
    }

    public void Close()
    {
        CloseEdit();
        m_Page = null;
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
            return;
        }

        m_Shown = shown;
        foreach (Node child in m_Lines.GetChildren())
        {
            m_Lines.RemoveChild(child);
            child.QueueFree();
        }

        AddLabel(title, new Color(1f, 0.75f, 0.2f));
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
    }

    private void AddButton(string text, int digit, bool enabled)
    {
        var button = new Button
        {
            Text = text,
            Flat = true,
            Disabled = !enabled,
            Alignment = HorizontalAlignment.Left,
            FocusMode = FocusModeEnum.None,
        };
        button.AddThemeFontOverride("font", MenuFont);
        button.AddThemeFontSizeOverride("font_size", FontSize);
        button.AddThemeColorOverride("font_disabled_color", new Color(1, 1, 1, 0.35f));
        button.Pressed += () =>
        {
            if (m_EditDone is null && m_KeyDone is null)
            {
                Select(digit);
            }
        };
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
