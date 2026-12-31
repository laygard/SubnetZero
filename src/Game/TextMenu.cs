using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace SubnetZero.Game;

/// <param name="Text">Already translated text.</param>
/// <param name="Action">What happens on selection, or null for a greyed-out entry that keeps its number.</param>
/// <param name="Preview">Shown next to the list while the entry is below the mouse.</param>
public sealed record MenuItem(string Text, Action? Action, MenuPreview? Preview = null)
{
    /// <summary>How the entry looks between the tiles of a grid.</summary>
    public MenuTile? Tile { get; init; }

    /// <summary>What stands on the right side of the line.</summary>
    public MenuControl? Control { get; init; }

    /// <summary>One or two sentences about what the entry does, shown next to the list.</summary>
    public string Help { get; init; } = "";

    /// <summary>Takes back this one setting. Null if it is the standard already.</summary>
    public Action? Reset { get; init; }

    public bool IsHeading => Control?.Kind == ControlKind.Heading;

    /// <summary>Small text below the name, only on the title screen.</summary>
    public string Subtitle { get; init; } = "";

    /// <summary>Whether this is the current choice, for cards.</summary>
    public bool Chosen { get; init; }
}

/// <param name="Build">Creates the entries. Called again regularly, so lists stay up to date.</param>
/// <param name="Note">Optional text below the entries.</param>
/// <param name="Back">Action for key 0.</param>
/// <param name="Preview">Shown next to the list for all entries that have none of their own.</param>
public sealed record MenuPage(
    Func<string> Title, Func<IReadOnlyList<MenuItem>> Build, Action Back, Func<string>? BackText = null, Func<string>? Note = null, Func<MenuPreview>? Preview = null)
{
    /// <summary>Shows everything at once as tiles, as long as the mouse is free. The digits do the same as in the list.</summary>
    public Func<MenuGridContent>? Grid { get; init; }

    /// <summary>Without a plate, for the title.</summary>
    public bool Bare { get; init; }

    /// <summary>Pictures next to each other instead of lines.</summary>
    public bool Cards { get; init; }

    /// <summary>The current choice, or the first entry, is marked from the beginning. So Enter alone is enough.</summary>
    public bool StartsMarked { get; init; }

    /// <summary>Pages that belong together. The key Tab goes to the next one.</summary>
    public Func<IReadOnlyList<MenuTab>>? Tabs { get; init; }
}

/// <summary>
/// Numbered menu. Keys 1 to 9 select, 0 goes back, and everything can be clicked. With a free mouse it is a sheet with
/// controls, during the movement a small list.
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

    private static readonly Vector2 m_GridCorner = new(20, 84);

    private readonly VBoxContainer m_Lines = new();
    private readonly PanelContainer m_Panel = new();
    private readonly LineEdit m_Edit = new();
    private readonly Label m_EditHint = new();
    private readonly List<Action> m_Actions = [];
    private readonly MenuPane m_Pane = new() { Visible = false };
    private readonly MenuGrid m_Grid = new() { Visible = false };
    private readonly MenuPane m_GridPane = new(500) { Visible = false };
    private readonly MenuSheet m_Sheet = new() { Visible = false };
    private readonly VBoxContainer m_Column = new();
    private readonly List<(Button Button, int Digit)> m_Buttons = [];
    private readonly StyleBoxEmpty m_Plain = new();
    private IReadOnlyList<MenuPreview?> m_Previews = [];
    private IReadOnlyList<MenuItem> m_Items = [];
    private MenuPage? m_Page;
    private Action<string>? m_EditDone;
    private Action<string>? m_KeyDone;
    private string m_Shown = "";
    private double m_SinceRefresh;
    private int m_FirstItem;

    // Digit of the marked entry, by mouse or arrow keys. -1 if there is none yet.
    private int m_Marked = -1;

    // Number of the marked entry on a sheet, -1 for the way back.
    private int? m_Entry;

    // The tile below the mouse.
    private MenuItem? m_Pointed;

    public static Font MenuFont { get; } = new SystemFont
    {
        FontNames = ["Consolas", "Menlo", "DejaVu Sans Mono", "Liberation Mono", "monospace"],
        AllowSystemFallback = true,
    };

    public bool IsOpen => m_Page is not null;

    /// <summary>Waits for a new key.</summary>
    public bool IsAskingKey => m_KeyDone is not null;

    /// <summary>The visible text, for automatic tests.</summary>
    public string ShownText => m_Shown;

    /// <summary>What stands next to the list, for automatic tests.</summary>
    public string PreviewText => m_Pane.Visible ? m_Pane.ShownText : "";

    /// <summary>Nothing of it is cut off at the edge of the screen.</summary>
    public bool PreviewFits => m_Pane.Position.X + m_Pane.Size.X <= Size.X && m_Pane.Position.Y + m_Pane.Size.Y <= Size.Y;

    /// <summary>The player has chosen something.</summary>
    public event Action? Used;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
        m_Plain.SetContentMarginAll(5);
        m_Panel.Position = m_Corner;
        m_Panel.CustomMinimumSize = new Vector2(620, 0);
        AddChild(m_Panel);
        AddChild(m_Pane);
        AddChild(m_Grid);
        AddChild(m_GridPane);
        m_Grid.Position = m_GridCorner;
        m_Grid.Pointed += item =>
        {
            m_Pointed = item;
            m_Marked = -1;
            Refresh();
        };
        m_Grid.Chosen += item =>
        {
            Used?.Invoke();
            item.Action?.Invoke();
            Refresh();
        };

        AddChild(m_Sheet);
        m_Sheet.Pointed += number => MarkEntry(number);
        m_Sheet.Chosen += number => WhenFree(ActionOf(number));
        m_Sheet.Used += WhenFree;
        m_Panel.AddChild(m_Column);
        m_Lines.AddThemeConstantOverride("separation", 4);
        m_Column.AddChild(m_Lines);
        m_Edit.AddThemeFontOverride("font", MenuFont);
        m_Edit.AddThemeFontSizeOverride("font_size", FontSize);
        m_Edit.TextSubmitted += OnEditSubmitted;
        m_Edit.Visible = false;
        m_Column.AddChild(m_Edit);
        Style(m_EditHint, new Color(1, 1, 1, 0.6f));
        m_EditHint.Visible = false;
        m_Column.AddChild(m_EditHint);
        Visible = false;
    }

    public void Open(MenuPage page)
    {
        CloseEdit();
        m_Page = page;
        m_FirstItem = 0;
        m_Marked = -1;
        m_Entry = null;
        m_Shown = "";
        m_Pointed = null;
        StylePanel();
        m_Pane.Clear();
        if (page.Grid is not null)
        {
            m_Sheet.Clear();
        }

        Visible = true;
        Refresh();
        if (page.StartsMarked && m_Sheet.Visible && m_Items.Count > 0)
        {
            MarkEntry(Math.Max(0, m_Items.ToList().FindIndex(item => item is { Chosen: true, Action: not null })));
            m_Sheet.Reveal(m_Entry ?? 0);
        }
    }

    public void Close()
    {
        CloseEdit();
        m_Page = null;
        // Models in the pane must not go on turning where nobody sees them.
        m_Pane.Clear();
        m_GridPane.Clear();
        m_Grid.Clear();
        m_Sheet.Clear();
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

    /// <summary>Waits for one key, mouse button or turn of the wheel. Escape keeps the old one.</summary>
    /// <param name="name">What the key is for, already translated.</param>
    /// <param name="done">Gets a name as in <see cref="Core.KeyBindings"/>.</param>
    public void AskKey(string name, Action<string> done)
    {
        m_KeyDone = done;
        m_EditHint.Text = Loca.Text("common.key_hint", name);
        m_EditHint.Visible = true;
    }

    /// <summary>After a change of the colors.</summary>
    public void ApplyTheme()
    {
        StylePanel();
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
        if (IsOpen && m_KeyDone is not null)
        {
            TakeKey(@event, m_KeyDone);
            return;
        }

        if (!IsOpen || @event is not InputEventKey { Pressed: true, Echo: false } key)
        {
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
        else if (m_Sheet.Visible && UseSheetKey(key.PhysicalKeycode))
        {
            GetViewport().SetInputAsHandled();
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

    private void TakeKey(InputEvent input, Action<string> done)
    {
        if (KeyInput.NameOf(input) is not string pressed)
        {
            return;
        }

        GetViewport().SetInputAsHandled();
        if (input is InputEventMouseButton { DoubleClick: true })
        {
            // Still belongs to the click that has asked for the key.
            return;
        }

        CloseEdit();
        if (pressed != Core.KeyBindings.Menu)
        {
            done(pressed);
        }

        Refresh();
    }

    /// <param name="number">Of an entry on a sheet, below 0 for the lines under them.</param>
    private Action ActionOf(int number) =>
        number == MenuSheet.MoreNumber ? () => Select(ItemsPerPage) : number < 0 ? m_Page!.Back : m_Items[number].Action ?? (() => { });

    /// <summary>Arrows, Enter, Tab and Backspace on a sheet.</summary>
    private bool UseSheetKey(Key key)
    {
        int count = m_Items.Count;
        switch (key)
        {
            case Key.Up or Key.Down or Key.Left or Key.Right when m_Page!.Cards:
                int card = NextCard(key, m_Entry, count);
                MarkEntry(card);
                m_Sheet.Reveal(card);
                return true;
            case Key.Up or Key.Down:
                // The way back is after the last entry.
                int step = key == Key.Up ? -1 : 1;
                int place = m_Entry is int now ? (now < 0 ? count : now) : step > 0 ? -1 : 0;
                int next = (place + step + count + 1) % (count + 1);
                while (next < count && m_Items[next].IsHeading)
                {
                    next = (next + step + count + 1) % (count + 1);
                }

                MarkEntry(next == count ? -1 : next);
                m_Sheet.Reveal(next);
                return true;
            case Key.Left or Key.Right when m_Entry is int entry && entry >= 0 && entry < count && m_Items[entry].Control?.Turn is Action<int> turn:
                WhenFree(() => turn(key == Key.Left ? -1 : 1));
                return true;
            case Key.Enter or Key.KpEnter when m_Entry is int chosen && chosen < count:
                WhenFree(ActionOf(chosen));
                return true;
            case Key.Backspace or Key.Delete when m_Entry is int changed && changed >= 0 && changed < count && m_Items[changed].Reset is Action reset:
                WhenFree(reset);
                return true;
            case Key.Tab when m_Page?.Tabs?.Invoke().Where(tab => tab.Enabled || tab.Selected).ToList() is { Count: > 1 } tabs:
                WhenFree(tabs[(tabs.FindIndex(tab => tab.Selected) + 1) % tabs.Count].Open);
                return true;
            default:
                return false;
        }
    }

    /// <summary>Cards lie in rows, so the arrows go where they point. The way back (-1) is below the last row.</summary>
    private static int NextCard(Key key, int? marked, int count)
    {
        if (marked is not int now)
        {
            return 0;
        }

        if (now < 0)
        {
            return key is Key.Up or Key.Left ? count - 1 : 0;
        }

        int columns = MenuSheet.CardColumnsFor(count);
        int next = now + key switch { Key.Up => -columns, Key.Down => columns, Key.Left => -1, _ => 1 };
        // From a full row above a shorter last one, down leads to its last card.
        bool isLastRow = now / columns == (count - 1) / columns;
        return next < 0 ? -1 : next < count ? next : key == Key.Down && !isLastRow ? count - 1 : -1;
    }

    private void MarkEntry(int number)
    {
        m_Entry = number;
        Refresh();
    }

    /// <summary>Nothing else can be used while a text or a key is asked for.</summary>
    private void WhenFree(Action action)
    {
        if (m_EditDone is null && m_KeyDone is null)
        {
            Used?.Invoke();
            action();
            Refresh();
        }
    }

    /// <summary>The sheet instead of the list. False while the player looks around at the same time.</summary>
    private bool ShowSheet(IReadOnlyList<MenuItem> items, int digits, string title, string back, string more, string note)
    {
        m_Items = items;
        if (m_Page!.Grid is not null || Input.MouseMode == Input.MouseModeEnum.Captured)
        {
            m_Sheet.Clear();
            MoveEdit(m_Column);
            return false;
        }

        m_Panel.Visible = false;
        MoveEdit(m_Sheet.Slot);
        var numbers = new List<int>();
        int place = -m_FirstItem;
        foreach (MenuItem item in items)
        {
            numbers.Add(!item.IsHeading && ++place >= 1 && place <= digits ? place : -1);
        }

        IReadOnlyList<MenuTab> tabs = m_Page.Tabs?.Invoke() ?? [];
        float top = m_Page.Bare ? 230 : m_Corner.Y;
        m_Sheet.Show(new SheetContent(title, tabs, items, numbers, back, more, note, m_Page.Cards, m_Page.Bare), m_Entry, Size.Y - top - 40);
        m_Sheet.Position = m_Page.Bare ? new Vector2(m_Corner.X, Size.Y - m_Sheet.GetCombinedMinimumSize().Y - 40) : m_Corner;
        MenuItem? marked = m_Entry is int number && number >= 0 && number < items.Count ? items[number] : null;
        MenuPreview? preview = marked?.Preview ?? m_Page.Preview?.Invoke() ?? (m_Page.Bare ? null : items.FirstOrDefault(item => item.Chosen)?.Preview);
        if (marked is { Help.Length: > 0 })
        {
            int end = marked.Text.IndexOf(": ", StringComparison.Ordinal);
            string name = end > 0 && marked.Control is not null ? marked.Text[..end] : marked.Text;
            string help = marked.Reset is null ? marked.Help : $"{marked.Help}\n\n{Loca.Text("reset.hint")}";
            preview = (preview ?? new MenuPreview("", "")) with { Key = $"{preview?.Key}|{name}", Title = name, Text = help, Warning = marked.Control?.Warning ?? "" };
        }

        if (preview is null)
        {
            m_Pane.Clear();
            return true;
        }

        float start = m_Corner.X + MenuSheet.SheetWidth + PaneGap;
        m_Pane.Position = new Vector2(start, m_Corner.Y);
        m_Pane.Show(preview, Size.X - start - PaneGap);
        return true;
    }

    private void MoveEdit(Container place)
    {
        if (m_Edit.GetParent() != place)
        {
            m_Edit.Reparent(place, false);
            m_EditHint.Reparent(place, false);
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
        m_Pointed = null;
        m_Marked = digit;
        m_Entry = digit == 0 ? -1 : digit < 0 ? null : EntryOf(m_FirstItem + digit - 1);
        if (m_Sheet.Visible)
        {
            Refresh();
            m_Sheet.Reveal(m_Entry ?? -1);
            return;
        }

        ShowMark();
        if (m_Page?.Grid is not null)
        {
            Refresh();
            return;
        }

        ShowPane();
    }

    /// <summary>Headings are entries, but they do not count for the digits.</summary>
    private int EntryOf(int place)
    {
        for (int i = 0; i < m_Items.Count; i++)
        {
            if (!m_Items[i].IsHeading && place-- == 0)
            {
                return i;
            }
        }

        return place;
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

    /// <summary>The tiles take almost the whole screen, only a narrow stripe above them stays free.</summary>
    public bool ShowsGrid => m_Grid.IsVisibleInTree();

    /// <summary>The tiles instead of the list. False if the page has none or the player looks around at the same time.</summary>
    private bool ShowGrid(string title, string note)
    {
        if (m_Page?.Grid is null || Input.MouseMode == Input.MouseModeEnum.Captured)
        {
            m_Grid.Clear();
            m_GridPane.Clear();
            m_Panel.Visible = true;
            return false;
        }

        m_Panel.Visible = false;
        m_Pane.Clear();
        MenuGridContent content = m_Page.Grid();
        m_Grid.Show(content, title, note, m_Marked);
        // The entry may have been built again since the mouse came.
        MenuItem? pointed = m_Pointed is null ? null : content.Columns.SelectMany(column => column.Items).Concat(content.Rows).FirstOrDefault(item => item.Preview?.Key == m_Pointed.Preview?.Key);
        MenuPreview? preview = pointed?.Preview ?? (m_Marked > 0 && m_Marked <= m_Previews.Count ? m_Previews[m_Marked - 1] : null) ?? m_Page.Preview?.Invoke();
        if (preview is null)
        {
            m_GridPane.Clear();
            return true;
        }

        m_GridPane.Position = m_GridCorner + new Vector2(m_Grid.GetCombinedMinimumSize().X + PaneGap, 0);
        m_GridPane.Show(preview);
        return true;
    }

    private void StylePanel() => m_Panel.AddThemeStyleboxOverride(
        "panel", m_Page?.Bare == true ? new StyleBoxEmpty() : HudTheme.Panel(HudTheme.Accent, Mathf.Max(HudTheme.Opacity, 0.82f), 26));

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
        float room = Size.X - left - (m_Corner.X / 2);
        if (preview is null || m_Pane.WidthFor(preview, room) > room)
        {
            m_Pane.Clear();
            return;
        }

        m_Pane.Position = new Vector2(left, m_Corner.Y);
        m_Pane.Show(preview, room);
    }

    public void Select(int digit)
    {
        Refresh();
        if (digit < m_Actions.Count)
        {
            Used?.Invoke();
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
        IReadOnlyList<MenuItem> all = m_Page.Build();
        IReadOnlyList<MenuItem> items = [.. all.Where(item => !item.IsHeading)];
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
                // Wherever the digits are now has to be on the screen.
                m_Sheet.Reveal(EntryOf(Math.Min(m_FirstItem + visibleCount, items.Count) - 1));
                m_Sheet.Reveal(EntryOf(m_FirstItem));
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
        int later = items.Count - m_FirstItem - visibleCount;
        string more = !paged ? "" : later > 0 ? Loca.Text("common.more_digits", Math.Min(later, visibleCount)) : Loca.Text("common.first_digits");
        bool grid = ShowGrid(title, note) || ShowSheet(all, paged ? visibleCount : ItemsPerPage, title, m_Page.BackText?.Invoke() ?? Loca.Text("common.back"), more, note);
        if (shown == m_Shown)
        {
            if (!grid)
            {
                ShowPane();
            }

            return;
        }

        m_Shown = shown;
        foreach (Node child in m_Lines.GetChildren())
        {
            m_Lines.RemoveChild(child);
            child.QueueFree();
        }

        m_Buttons.Clear();
        // The title screen shows the name of the game itself.
        if (!m_Page.Bare)
        {
            AddLabel(title, HudTheme.Accent);
            AddLabel("", Colors.White);
        }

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
        m_Panel.Position = m_Page.Bare ? new Vector2(m_Corner.X, Size.Y - m_Panel.GetCombinedMinimumSize().Y - 48) : m_Corner;
        ShowMark();
        if (!grid)
        {
            ShowPane();
        }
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
        if (m_Page?.Bare == true)
        {
            button.AddThemeColorOverride("font_outline_color", new Color(0, 0, 0, 0.8f));
            button.AddThemeConstantOverride("outline_size", 8);
        }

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
