using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace SubnetZero.Game;

public enum ControlKind
{
    /// <summary>Leads to another page, or just does something.</summary>
    Link,

    /// <summary>The most important entry of a page, such as the start.</summary>
    Primary,

    /// <summary>Starts the match. Larger than everything else, because that is what the whole page is for.</summary>
    Start,

    /// <summary>On to the next step. Only has a frame, so that it does not look like the start.</summary>
    Next,
    Toggle,

    /// <summary>One of a few values, with an arrow on both sides.</summary>
    Choice,
    Slider,

    /// <summary>A number that can also be typed.</summary>
    Number,

    /// <summary>A key of the keyboard or the mouse.</summary>
    Key,

    /// <summary>Name of the entries below it. Has no digit and cannot be chosen.</summary>
    Heading,
}

/// <summary>What stands on the right side of an entry. The digits and Enter always do the action of the entry itself.</summary>
/// <param name="Value">Already translated.</param>
public sealed record MenuControl(ControlKind Kind, string Value = "")
{
    /// <summary>Position of a slider, 0 to 1.</summary>
    public float Share { get; init; }

    public Action<float>? Slide { get; init; }

    /// <summary>One step back or forth: -1 or 1.</summary>
    public Action<int>? Turn { get; init; }

    /// <summary>Place of a choice among all of them.</summary>
    public int Index { get; init; }

    public int Count { get; init; }
    public bool On { get; init; }

    /// <summary>Not the standard value any more.</summary>
    public bool Changed { get; init; }

    /// <summary>Warning next to the value.</summary>
    public string Warning { get; init; } = "";
}

public sealed record MenuTab(string Name, bool Selected, Action Open)
{
    /// <summary>Number of a step that is done one after the other, 0 for ordinary tabs.</summary>
    public int Step { get; init; }

    /// <summary>This step has its answer already.</summary>
    public bool Done { get; init; }

    /// <summary>Later steps cannot be opened yet.</summary>
    public bool Enabled { get; init; } = true;
}

/// <summary>Everything a sheet shows at one moment.</summary>
public sealed record SheetContent(string Title, IReadOnlyList<MenuTab> Tabs, IReadOnlyList<MenuItem> Items, string Back, string Note, bool Cards, bool Bare);

/// <summary>A menu page as a sheet: tabs on top, below them one line for each setting with its control on the right, or cards with pictures.</summary>
public sealed partial class MenuSheet : PanelContainer
{
    public const float SheetWidth = 980;
    private const float InnerWidth = SheetWidth - 48;
    private const int CardGap = 12;

    private const float CardHeight = 178;

    /// <summary>Cards get lower until all rows fit, but not lower than this.</summary>
    private const float LeastCardHeight = 112;

    private readonly VBoxContainer m_Column = new() { MouseFilter = MouseFilterEnum.Ignore };
    private readonly HBoxContainer m_Tabs = new() { MouseFilter = MouseFilterEnum.Ignore };
    private readonly ScrollContainer m_Scroll = new() { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, MouseFilter = MouseFilterEnum.Pass };
    private readonly VBoxContainer m_List = new() { MouseFilter = MouseFilterEnum.Pass, SizeFlagsHorizontal = SizeFlags.ExpandFill };
    private readonly GridContainer m_Cards = new() { MouseFilter = MouseFilterEnum.Pass };
    private readonly ScrollCue m_Cue;
    private readonly MarginContainer m_Middle = new() { MouseFilter = MouseFilterEnum.Ignore };

    /// <summary>Place for the way back.</summary>
    private readonly HBoxContainer m_Bottom = new() { MouseFilter = MouseFilterEnum.Ignore };
    private readonly Label m_Title = HudTheme.CreateLabel(30);
    private readonly Label m_Note = HudTheme.CreateLabel(18, HudTheme.Dim);
    private readonly List<SheetEntry> m_Entries = [];
    private SheetEntry? m_Back;
    private string m_Shape = "";
    private string m_OpenTab = "";
    private string m_TabsShown = "";

    /// <summary>Where the list was before it was built again, until it has its new length.</summary>
    private int? m_KeptScroll;

    public MenuSheet()
    {
        // A click between the lines is not a click next to the menu.
        MouseFilter = MouseFilterEnum.Stop;
        m_Column.AddThemeConstantOverride("separation", 14);
        m_Tabs.AddThemeConstantOverride("separation", 6);
        m_List.AddThemeConstantOverride("separation", 4);
        m_Cards.AddThemeConstantOverride("h_separation", CardGap);
        m_Cards.AddThemeConstantOverride("v_separation", CardGap);
        m_Note.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        m_Note.CustomMinimumSize = new Vector2(InnerWidth, 0);
        AddChild(m_Column);
        m_Cue = new ScrollCue(m_Scroll);
        m_Middle.AddChild(m_Scroll);
        m_Middle.AddChild(m_Cue);
        foreach (Control part in (Control[])[m_Title, m_Tabs, m_Middle, m_Bottom, Slot, m_Note])
        {
            m_Column.AddChild(part);
        }

        var both = new VBoxContainer { MouseFilter = MouseFilterEnum.Pass, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        both.AddChild(m_List);
        both.AddChild(m_Cards);
        m_Scroll.AddChild(both);
    }

    /// <summary>More than twelve cards would not fit below each other in rows of three.</summary>
    public static int CardColumnsFor(int count) => count > 12 ? 4 : 3;

    /// <summary>Place for the field where texts are typed.</summary>
    public VBoxContainer Slot { get; } = new() { MouseFilter = MouseFilterEnum.Ignore };

    /// <summary>The mouse is over an entry. The way back has the number -1.</summary>
    public event Action<int>? Pointed;

    /// <summary>Runs an action of an entry, unless a text is typed at the moment.</summary>
    public event Action<Action>? Used;

    public event Action<int>? Chosen;

    public override void _Process(double delta)
    {
        if (m_KeptScroll is int scroll)
        {
            m_KeptScroll = null;
            m_Scroll.ScrollVertical = scroll;
        }
    }

    public void Clear()
    {
        Visible = false;
        m_Shape = "";
        m_TabsShown = "";
        Empty();
    }

    /// <param name="marked">Number of the marked entry, -1 for the way back, or null.</param>
    /// <param name="mostHeight">Room on the screen. Longer lists can be scrolled.</param>
    public void Show(SheetContent content, int? marked, float mostHeight)
    {
        Visible = true;
        string shape = $"{content.Title}|{content.Items.Count}|{content.Cards}|{content.Bare}|{HudTheme.Accent}|{HudTheme.Contrast}|{HudTheme.Opacity}|{string.Join(',', content.Items.Select(item => item.Control?.Kind))}";
        if (shape != m_Shape)
        {
            // Some settings bring others with them. The page must not jump then.
            bool isSamePage = m_Shape.Length > 0 && m_Title.Text == content.Title && m_OpenTab == (content.Tabs.FirstOrDefault(tab => tab.Selected)?.Name ?? "");
            int scroll = m_Scroll.ScrollVertical;
            m_Shape = shape;
            Build(content);
            m_KeptScroll = isSamePage ? scroll : null;
        }

        for (int i = 0; i < m_Entries.Count; i++)
        {
            m_Entries[i].Update(content.Items[i], marked == i);
        }

        m_Back!.Update(new MenuItem(content.Back, () => { }), marked == -1);
        ShowTabs(content.Tabs);
        m_Title.Visible = !content.Bare;
        m_Title.Text = content.Title;
        m_Note.Text = content.Note;
        m_Note.Visible = content.Note.Length > 0;
        float others = 0;
        foreach (Control part in m_Column.GetChildren().OfType<Control>().Where(part => part.Visible && part != m_Middle))
        {
            others += part.GetCombinedMinimumSize().Y + 14;
        }

        float room = Mathf.Max(200, mostHeight - others - 56);
        if (content.Cards)
        {
            SizeCards(room);
        }

        float full = content.Cards ? m_Cards.GetCombinedMinimumSize().Y : m_List.GetCombinedMinimumSize().Y;
        m_Scroll.CustomMinimumSize = new Vector2(InnerWidth, Mathf.Min(full, room));
        ResetSize();
    }

    private void SizeCards(float room)
    {
        int columns = m_Cards.Columns;
        int rows = Mathf.Max(1, (m_Entries.Count + columns - 1) / columns);
        // A little is left for the bar at the side.
        var card = new Vector2(
            Mathf.Floor((InnerWidth - 12 - ((columns - 1) * CardGap)) / columns),
            Mathf.Floor(Mathf.Clamp((room - ((rows - 1) * CardGap)) / rows, LeastCardHeight, CardHeight)));
        foreach (SheetEntry entry in m_Entries)
        {
            entry.CustomMinimumSize = card;
        }
    }

    /// <summary>Brings an entry into view, for the arrow keys.</summary>
    public void Reveal(int number)
    {
        if (number >= 0 && number < m_Entries.Count)
        {
            m_Scroll.EnsureControlVisible(m_Entries[number]);
        }
    }

    private void Build(SheetContent content)
    {
        Empty();
        AddThemeStyleboxOverride("panel", content.Bare ? new StyleBoxEmpty() : HudTheme.Panel(HudTheme.Accent, Mathf.Max(HudTheme.Opacity, 0.88f), 24));
        m_Title.AddThemeColorOverride("font_color", HudTheme.Text);
        m_List.Visible = !content.Cards;
        m_Cards.Visible = content.Cards;
        m_Cards.Columns = CardColumnsFor(content.Items.Count);
        for (int i = 0; i < content.Items.Count; i++)
        {
            int number = i;
            if (content.Items[i].IsHeading)
            {
                var heading = new SheetHeading();
                m_Entries.Add(heading);
                m_List.AddChild(heading);
                continue;
            }

            SheetEntry entry = content.Cards ? new SheetCard() : content.Bare ? new SheetTitleLine() : new SheetLine();
            entry.MouseEntered += () => Pointed?.Invoke(number);
            entry.Pressed += () => Chosen?.Invoke(number);
            entry.Changed += action => Used?.Invoke(action);
            m_Entries.Add(entry);
            (content.Cards ? (Control)m_Cards : m_List).AddChild(entry);
        }

        m_Back = content.Bare ? new SheetTitleLine { IsSmall = true } : new SheetLine { IsBack = true };
        m_Back.MouseEntered += () => Pointed?.Invoke(-1);
        m_Back.Pressed += () => Chosen?.Invoke(-1);
        m_Bottom.AddChild(m_Back);
        m_Scroll.ScrollVertical = 0;
    }

    private void ShowTabs(IReadOnlyList<MenuTab> tabs)
    {
        string shown = string.Join('|', tabs.Select(tab => $"{tab.Name}{tab.Selected}{tab.Step}{tab.Done}{tab.Enabled}")) + HudTheme.Accent;
        m_Tabs.Visible = tabs.Count > 0;
        if (shown == m_TabsShown)
        {
            return;
        }

        m_TabsShown = shown;
        m_OpenTab = tabs.FirstOrDefault(tab => tab.Selected)?.Name ?? "";
        foreach (Node child in m_Tabs.GetChildren())
        {
            m_Tabs.RemoveChild(child);
            child.QueueFree();
        }

        // Long names of modes and maps must not make the sheet wider.
        int size = SheetTab.LargestFont;
        while (size > SheetTab.SmallestFont && tabs.Sum(tab => SheetTab.WidthOf(tab, size) + 6) - 6 > InnerWidth)
        {
            size--;
        }

        foreach (MenuTab tab in tabs)
        {
            var button = new SheetTab(tab, size);
            button.Pressed += () => Used?.Invoke(tab.Open);
            m_Tabs.AddChild(button);
        }
    }

    private void Empty()
    {
        foreach (SheetEntry entry in m_Entries)
        {
            entry.GetParent()?.RemoveChild(entry);
            entry.QueueFree();
        }

        m_Entries.Clear();
        foreach (Node child in m_Bottom.GetChildren())
        {
            m_Bottom.RemoveChild(child);
            child.QueueFree();
        }

        m_Back = null;
    }
}

/// <summary>Lies over a list and shows with a shade and an arrow that it goes on above or below.</summary>
public sealed partial class ScrollCue : Control
{
    private const float Shade = 40;

    private readonly ScrollContainer m_List;

    public ScrollCue(ScrollContainer list)
    {
        m_List = list;
        MouseFilter = MouseFilterEnum.Ignore;
        list.GetVScrollBar().ValueChanged += _ => QueueRedraw();
        list.GetVScrollBar().Changed += QueueRedraw;
    }

    public override void _Draw()
    {
        VScrollBar bar = m_List.GetVScrollBar();
        if (bar.Value > 2)
        {
            DrawCue(0, 1);
        }

        if (bar.MaxValue - bar.Page - bar.Value > 2)
        {
            DrawCue(Size.Y, -1);
        }
    }

    /// <param name="inside">Direction into the list: 1 is down.</param>
    private void DrawCue(float edge, int inside)
    {
        var dark = new Color(0.03f, 0.04f, 0.05f, 0.95f);
        Color clear = dark with { A = 0 };
        float end = edge + (inside * Shade);
        DrawPolygon([new Vector2(0, edge), new Vector2(Size.X, edge), new Vector2(Size.X, end), new Vector2(0, end)], [dark, dark, clear, clear]);
        var tip = new Vector2(Size.X / 2, edge + (inside * 6));
        DrawPolyline([tip + new Vector2(-16, inside * 11), tip, tip + new Vector2(16, inside * 11)], HudTheme.Accent, 4, true);
    }
}

/// <summary>Name of a group of settings, with a line below the open one.</summary>
public sealed partial class SheetTab : Control
{
    public const int LargestFont = 21;
    public const int SmallestFont = 14;

    private readonly MenuTab m_Tab;
    private readonly int m_FontSize;
    private bool m_Hovered;

    public SheetTab(MenuTab tab, int fontSize)
    {
        m_Tab = tab;
        m_FontSize = fontSize;
        CustomMinimumSize = new Vector2(WidthOf(tab, fontSize), 46);
        MouseDefaultCursorShape = tab.Enabled ? CursorShape.PointingHand : CursorShape.Arrow;
        MouseEntered += () => SetHovered(true);
        MouseExited += () => SetHovered(false);
    }

    public event Action? Pressed;

    /// <summary>Room for the circle with the number.</summary>
    private float Left => LeftOf(m_Tab);

    public static float WidthOf(MenuTab tab, int fontSize) => HudTheme.Font.GetStringSize(tab.Name, HorizontalAlignment.Left, -1, fontSize).X + 36 + LeftOf(tab);

    private static float LeftOf(MenuTab tab) => tab.Step > 0 ? 40 : 0;

    public override void _GuiInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
        {
            AcceptEvent();
            if (m_Tab.Enabled)
            {
                Pressed?.Invoke();
            }
        }
    }

    public override void _Draw()
    {
        bool open = m_Tab.Selected;
        // A step with an answer is in color, one that waits for its turn is white, one that cannot be opened yet is dark.
        bool done = m_Tab.Done && !open;
        bool waits = m_Tab is { Step: > 0, Enabled: true, Done: false } && !open;
        DrawRect(new Rect2(0, 0, Size.X, Size.Y), open ? HudTheme.Accent with { A = 0.16f } : new Color(1, 1, 1, m_Hovered ? 0.12f : waits ? 0.07f : 0.03f));
        DrawRect(new Rect2(0, Size.Y - 3, Size.X, 3), open ? HudTheme.Accent : done ? HudTheme.Accent with { A = 0.45f } : new Color(1, 1, 1, waits ? 0.45f : 0.10f));
        Color name = !m_Tab.Enabled ? HudTheme.Dim with { A = 0.4f } : open || m_Hovered || waits ? HudTheme.Text : done ? HudTheme.Accent : HudTheme.Dim;
        DrawString(HudTheme.Font, new Vector2(Left, 30), m_Tab.Name, HorizontalAlignment.Center, Size.X - Left, m_FontSize, name);
        if (m_Tab.Step == 0)
        {
            return;
        }

        var middle = new Vector2(30, 22);
        var dark = new Color(0.06f, 0.07f, 0.08f);
        bool filled = open || done;
        DrawCircle(middle, 13, filled ? HudTheme.Accent : new Color(1, 1, 1, waits ? 0.06f : 0.08f));
        if (waits)
        {
            DrawArc(middle, 12, 0, Mathf.Tau, 32, HudTheme.Text, 2, true);
        }

        if (done)
        {
            DrawPolyline([middle + new Vector2(-6, 0), middle + new Vector2(-2, 5), middle + new Vector2(6, -5)], dark, 3, true);
        }
        else
        {
            DrawString(HudTheme.Font, middle + new Vector2(-13, 6), $"{m_Tab.Step}", HorizontalAlignment.Center, 26, 17, filled ? dark : name);
        }
    }

    private void SetHovered(bool hovered)
    {
        m_Hovered = hovered && m_Tab.Enabled;
        QueueRedraw();
    }
}

/// <summary>One entry of a sheet, however it looks.</summary>
public abstract partial class SheetEntry : Control
{
    protected SheetEntry() => MouseFilter = MouseFilterEnum.Pass;

    public event Action? Pressed;

    /// <summary>The control itself was used, not the entry.</summary>
    public event Action<Action>? Changed;

    protected MenuItem Item { get; private set; } = new("", null);
    protected bool Marked { get; private set; }
    protected bool Enabled => Item.Action is not null;

    public virtual void Update(MenuItem item, bool marked)
    {
        // Records compare their actions as well, and those are new each time. So only look at what is visible.
        bool same = Item.Text == item.Text && Item.Control?.Kind == item.Control?.Kind && Marked == marked && Enabled == item.Action is not null && Item.Subtitle == item.Subtitle && Item.Chosen == item.Chosen
            && Item.Control?.Value == item.Control?.Value && Item.Control?.Share == item.Control?.Share && Item.Control?.On == item.Control?.On && Item.Control?.Index == item.Control?.Index && Item.Control?.Changed == item.Control?.Changed
            && Item.Control?.Warning == item.Control?.Warning && Item.Reset is null == item.Reset is null;
        (Item, Marked) = (item, marked);
        MouseDefaultCursorShape = Enabled ? CursorShape.PointingHand : CursorShape.Arrow;
        if (!same)
        {
            QueueRedraw();
        }
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
        {
            AcceptEvent();
            Press();
        }
    }

    protected void Press() => Pressed?.Invoke();

    protected void Change(Action action) => Changed?.Invoke(action);
}

/// <summary>Name of a group on a longer page.</summary>
public sealed partial class SheetHeading : SheetEntry
{
    public SheetHeading()
    {
        CustomMinimumSize = new Vector2(0, 46);
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
    }

    public override void _Draw()
    {
        DrawString(HudTheme.Font, new Vector2(14, 34), Item.Text.ToUpper(), HorizontalAlignment.Left, Size.X - 28, 17, HudTheme.Accent);
        DrawRect(new Rect2(0, Size.Y - 3, Size.X, 1), HudTheme.Accent with { A = 0.35f });
    }
}

/// <summary>A line with a name on the left and a control on the right.</summary>
public sealed partial class SheetLine : SheetEntry
{
    private const float Height = 52;
    private const float StartHeight = 76;
    private const float ControlWidth = 380;
    private const float ArrowWidth = 44;
    private const float ValueWidth = 96;
    private const float ResetWidth = 38;
    private const int FontSize = 22;
    private const float NameLeft = 28;

    private bool m_Dragging;
    private int m_Arrow;
    private bool m_OnReset;

    public SheetLine()
    {
        CustomMinimumSize = new Vector2(0, Height);
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        MouseExited += () =>
        {
            m_Arrow = 0;
            m_OnReset = false;
            QueueRedraw();
        };
    }

    /// <summary>Leads out of the page, not further into it.</summary>
    public bool IsBack { get; init; }

    private Rect2 Area => new(Size.X - ControlWidth - 14, 0, ControlWidth, Size.Y);
    /// <summary>The small arrow back to the standard, always at the same place.</summary>
    private Rect2 ResetArea => new(Area.Position.X - ResetWidth - 12, 7, ResetWidth, ResetWidth);
    private Rect2 Track => new(Area.Position.X, 0, ControlWidth - ValueWidth, Size.Y);

    public override void _GuiInput(InputEvent @event)
    {
        MenuControl? control = Item.Control;
        switch (@event)
        {
            case InputEventMouseMotion motion:
                if (m_Dragging)
                {
                    SlideTo(motion.Position.X);
                }

                int arrow = ArrowAt(motion.Position);
                bool onReset = Item.Reset is not null && ResetArea.HasPoint(motion.Position);
                if (arrow != m_Arrow || onReset != m_OnReset)
                {
                    (m_Arrow, m_OnReset) = (arrow, onReset);
                    QueueRedraw();
                }

                return;
            case InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: false } when m_Dragging:
                m_Dragging = false;
                AcceptEvent();
                return;
            case InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } click:
                if (Item.Reset is Action reset && ResetArea.HasPoint(click.Position))
                {
                    AcceptEvent();
                    Change(reset);
                    return;
                }

                if (control is { Kind: ControlKind.Slider, Slide: not null } && Track.Grow(8).HasPoint(click.Position))
                {
                    AcceptEvent();
                    m_Dragging = true;
                    SlideTo(click.Position.X);
                    return;
                }

                if (control?.Turn is Action<int> turn && ArrowAt(click.Position) is int way && way != 0)
                {
                    AcceptEvent();
                    Change(() => turn(way));
                    return;
                }

                break;
        }

        base._GuiInput(@event);
    }

    public override void Update(MenuItem item, bool marked)
    {
        base.Update(item, marked);
        CustomMinimumSize = new Vector2(0, item.Control?.Kind == ControlKind.Start ? StartHeight : Height);
    }

    public override void _Draw()
    {
        MenuControl? control = Item.Control;
        bool primary = control?.Kind == ControlKind.Primary;
        Color color = !Enabled ? new Color(1, 1, 1, HudTheme.Contrast ? 0.55f : 0.36f) : HudTheme.Text;
        if (primary && Enabled)
        {
            DrawRect(new Rect2(Vector2.Zero, Size), HudTheme.Accent with { A = Marked ? 1 : 0.88f });
            DrawString(HudTheme.Font, new Vector2(0, 35), Item.Text.ToUpper(), HorizontalAlignment.Center, Size.X, 25, new Color(0.06f, 0.07f, 0.08f));
            return;
        }

        if (control?.Kind == ControlKind.Start && Enabled)
        {
            DrawStart();
            return;
        }

        DrawRect(new Rect2(Vector2.Zero, Size), Marked ? HudTheme.Accent with { A = 0.15f } : new Color(1, 1, 1, 0.035f));
        if (control?.Kind == ControlKind.Next && Enabled)
        {
            DrawRect(new Rect2(1, 1, Size.X - 2, Size.Y - 2), HudTheme.Accent with { A = Marked ? 1 : 0.6f }, filled: false, width: 2);
            DrawString(HudTheme.Font, new Vector2(0, 34), $"{Item.Text}  ›", HorizontalAlignment.Center, Size.X, FontSize, HudTheme.Accent);
            return;
        }

        if (Marked)
        {
            DrawRect(new Rect2(0, 0, 3, Size.Y), HudTheme.Accent);
        }

        bool hasControl = control is not null && (control.Kind != ControlKind.Link || control.Value.Length > 0);
        float room = Size.X - NameLeft - (hasControl ? ControlWidth + 26 : 40) - (Item.Reset is null ? 0 : ResetWidth);
        string name = control is null ? Item.Text : LabelOf(Item.Text, control);
        MenuGrid.DrawFittedText(this, name, new Vector2(NameLeft, 34), room, FontSize, color);
        if (control?.Changed == true)
        {
            DrawCircle(new Vector2(16, 26), 3.5f, HudTheme.Accent);
        }

        if (Item.Reset is not null)
        {
            DrawReset();
        }

        switch (control?.Kind)
        {
            case ControlKind.Key:
                DrawKeyCap(control);
                break;
            case ControlKind.Toggle:
                DrawToggle(control, color);
                break;
            case ControlKind.Slider:
                DrawSlider(control, color);
                break;
            case ControlKind.Choice or ControlKind.Number:
                DrawChoice(control, color);
                break;
            default:
                if (Enabled && !IsBack)
                {
                    DrawString(HudTheme.Font, new Vector2(Size.X - 36, 34), "›", HorizontalAlignment.Center, 20, 26, Marked ? HudTheme.Accent : HudTheme.Dim);
                }

                if (control?.Value.Length > 0)
                {
                    DrawString(HudTheme.Font, new Vector2(Area.Position.X, 34), control.Value, HorizontalAlignment.Right, ControlWidth - 34, 20, HudTheme.Dim, TextServer.JustificationFlag.None);
                }

                break;
        }
    }

    /// <summary>A large button with the sign for "play" in front of its name.</summary>
    private void DrawStart()
    {
        const int size = 34;
        const float sign = 24, gap = 18;
        var dark = new Color(0.06f, 0.07f, 0.08f);
        var area = new Rect2(0, 4, Size.X, Size.Y - 8);
        DrawRect(area, Marked ? HudTheme.Accent.Lightened(0.25f) : HudTheme.Accent);
        // A darker edge below, and a frame around it when it is chosen
        DrawRect(new Rect2(area.Position.X, area.End.Y - 5, area.Size.X, 5), dark with { A = 0.28f });
        if (Marked)
        {
            DrawRect(area.Grow(-1.5f), HudTheme.Text, filled: false, width: 3);
        }

        string name = Item.Text.ToUpper();
        float width = Mathf.Min(HudTheme.Font.GetStringSize(name, HorizontalAlignment.Left, -1, size).X, area.Size.X - sign - gap - 40);
        float left = (area.Size.X - width - sign - gap) / 2, middle = area.GetCenter().Y - 1;
        DrawColoredPolygon([new Vector2(left, middle - (sign / 2)), new Vector2(left + sign, middle), new Vector2(left, middle + (sign / 2))], dark);
        MenuGrid.DrawFittedText(this, name, new Vector2(left + sign + gap, middle + 12), width + 2, size, dark);
    }

    /// <summary>The texts are "name: value" for the list with digits. Here the value has its own place.</summary>
    private static string LabelOf(string text, MenuControl control)
    {
        if (control.Kind == ControlKind.Link && control.Value.Length == 0)
        {
            return text;
        }

        // "[x] name" of lists where several things can be switched on
        int mark = text.StartsWith('[') ? text.IndexOf(']') : -1;
        text = mark > 0 ? text[(mark + 1)..].TrimStart() : text;
        int end = mark > 0 ? -1 : text.IndexOf(": ", StringComparison.Ordinal);
        return end > 0 ? text[..end] : text;
    }

    /// <summary>An arrow in a circle: back to how it was.</summary>
    private void DrawReset()
    {
        Rect2 area = ResetArea;
        Color color = m_OnReset ? HudTheme.Accent : HudTheme.Dim;
        if (m_OnReset)
        {
            DrawRect(area, HudTheme.Accent with { A = 0.25f });
        }

        const float radius = 8;
        Vector2 middle = area.GetCenter();
        DrawArc(middle, radius, Mathf.DegToRad(-150), Mathf.DegToRad(120), 20, color, 2.5f, true);
        Vector2 end = middle + (Vector2.FromAngle(Mathf.DegToRad(-150)) * radius);
        DrawColoredPolygon([end + new Vector2(-5, -4), end + new Vector2(5, -1), end + new Vector2(-3, 6)], color);
    }

    /// <summary>Looks like the key itself. In another color if something else has the same one.</summary>
    private void DrawKeyCap(MenuControl control)
    {
        bool warning = control.Warning.Length > 0;
        Color color = warning ? HudTheme.Low : Marked ? HudTheme.Accent : HudTheme.Text;
        float width = Mathf.Clamp(HudTheme.Font.GetStringSize(control.Value, HorizontalAlignment.Left, -1, 20).X + 28, 46, ControlWidth);
        var cap = new Rect2(Size.X - 14 - width, 8, width, 36);
        var style = new StyleBoxFlat { BgColor = new Color(1, 1, 1, Marked ? 0.16f : 0.09f), BorderColor = color with { A = 0.6f } };
        style.SetCornerRadiusAll(6);
        style.SetBorderWidthAll(1);
        style.BorderWidthBottom = 3;
        DrawStyleBox(style, cap);
        MenuGrid.DrawFittedText(this, control.Value, new Vector2(cap.Position.X + 6, 32), width - 12, 20, color, HorizontalAlignment.Center);
        if (warning && cap.Position.X - Area.Position.X > 60)
        {
            MenuGrid.DrawFittedText(this, control.Warning, new Vector2(Area.Position.X, 32), cap.Position.X - Area.Position.X - 12, 16, HudTheme.Low, HorizontalAlignment.Right);
        }
    }

    private void DrawToggle(MenuControl control, Color color)
    {
        var pill = new Rect2(Size.X - 14 - 60, 12, 60, 28);
        var style = new StyleBoxFlat { BgColor = control.On && Enabled ? HudTheme.Accent : new Color(1, 1, 1, 0.16f) };
        style.SetCornerRadiusAll(14);
        DrawStyleBox(style, pill);
        DrawCircle(new Vector2(control.On ? pill.End.X - 14 : pill.Position.X + 14, 26), 10, control.On && Enabled ? new Color(0.07f, 0.08f, 0.09f) : new Color(1, 1, 1, 0.75f));
        DrawString(HudTheme.Font, new Vector2(Area.Position.X, 33), control.Value, HorizontalAlignment.Right, ControlWidth - 74, 20, control.On ? color : HudTheme.Dim);
    }

    private void DrawSlider(MenuControl control, Color color)
    {
        Rect2 track = Track;
        float share = Mathf.Clamp(control.Share, 0, 1);
        DrawRect(new Rect2(track.Position.X, 23, track.Size.X, 6), new Color(1, 1, 1, 0.16f));
        DrawRect(new Rect2(track.Position.X, 23, track.Size.X * share, 6), HudTheme.Accent);
        DrawCircle(new Vector2(track.Position.X + (track.Size.X * share), 26), Marked || m_Dragging ? 10 : 8, HudTheme.Text);
        DrawString(HudTheme.Font, new Vector2(track.End.X, 33), control.Value, HorizontalAlignment.Right, ValueWidth, 20, color);
    }

    private void DrawChoice(MenuControl control, Color color)
    {
        Rect2 area = Area;
        DrawRect(new Rect2(area.Position.X, 7, area.Size.X, 38), new Color(1, 1, 1, 0.06f));
        if (control.Turn is not null && Enabled)
        {
            for (int way = -1; way <= 1; way += 2)
            {
                float middle = way < 0 ? area.Position.X + (ArrowWidth / 2) : area.End.X - (ArrowWidth / 2);
                if (m_Arrow == way)
                {
                    DrawRect(new Rect2(middle - (ArrowWidth / 2), 7, ArrowWidth, 38), HudTheme.Accent with { A = 0.25f });
                }

                DrawColoredPolygon([new Vector2(middle + (way * 6), 26), new Vector2(middle - (way * 4), 18), new Vector2(middle - (way * 4), 34)], m_Arrow == way ? HudTheme.Accent : HudTheme.Dim);
            }
        }

        MenuGrid.DrawFittedText(this, control.Value, new Vector2(area.Position.X + ArrowWidth, control.Count > 1 ? 30 : 33), area.Size.X - (ArrowWidth * 2), 20, color, HorizontalAlignment.Center);
        if (control.Count is < 2 or > 12)
        {
            return;
        }

        // How many there are and which one it is
        const float dash = 14;
        float left = area.GetCenter().X - ((control.Count * (dash + 4)) - 4) / 2;
        for (int i = 0; i < control.Count; i++)
        {
            DrawRect(new Rect2(left + (i * (dash + 4)), 38, dash, 3), i == control.Index ? HudTheme.Accent : new Color(1, 1, 1, 0.22f));
        }
    }

    private int ArrowAt(Vector2 place)
    {
        if (Item.Control is not { Turn: not null, Kind: ControlKind.Choice or ControlKind.Number } || !Area.HasPoint(place))
        {
            return 0;
        }

        return place.X < Area.Position.X + ArrowWidth ? -1 : place.X > Area.End.X - ArrowWidth ? 1 : 0;
    }

    private void SlideTo(float x)
    {
        if (Item.Control?.Slide is Action<float> slide)
        {
            float share = Mathf.Clamp((x - Track.Position.X) / Track.Size.X, 0, 1);
            Change(() => slide(share));
        }
    }
}

/// <summary>Large words on the title screen.</summary>
public sealed partial class SheetTitleLine : SheetEntry
{
    private float m_Shift;

    public SheetTitleLine() => CustomMinimumSize = new Vector2(720, 74);

    /// <summary>For the way out.</summary>
    public bool IsSmall
    {
        set => CustomMinimumSize = new Vector2(720, value ? 44 : 74);
    }

    public override void _Process(double delta)
    {
        float target = Marked ? 1 : 0;
        if (Mathf.Abs(m_Shift - target) > 0.002f)
        {
            m_Shift = Mathf.Lerp(m_Shift, target, 1 - Mathf.Exp(-16 * (float)delta));
            QueueRedraw();
        }
    }

    public override void _Draw()
    {
        bool small = Size.Y < 60;
        float left = 8 + (m_Shift * 18);
        int size = small ? 24 : 38;
        DrawRect(new Rect2(0, small ? 10 : 8, 5 * m_Shift, Size.Y - (small ? 18 : 14)), HudTheme.Accent);
        DrawStringOutline(HudTheme.Font, new Vector2(left, small ? 32 : 42), Item.Text, HorizontalAlignment.Left, -1, size, 8, new Color(0, 0, 0, 0.6f));
        DrawString(HudTheme.Font, new Vector2(left, small ? 32 : 42), Item.Text, HorizontalAlignment.Left, -1, size, Marked ? HudTheme.Accent : small ? HudTheme.Dim : HudTheme.Text);
        if (!small)
        {
            DrawStringOutline(HudTheme.Font, new Vector2(left + 2, 65), Item.Subtitle, HorizontalAlignment.Left, -1, 18, 6, new Color(0, 0, 0, 0.7f));
            DrawString(HudTheme.Font, new Vector2(left + 2, 65), Item.Subtitle, HorizontalAlignment.Left, -1, 18, new Color(1, 1, 1, 0.72f));
        }
    }
}

/// <summary>A picture or a symbol with a name, for maps and modes.</summary>
public sealed partial class SheetCard : SheetEntry
{
    public SheetCard() => ClipContents = true;

    public override void _Draw()
    {
        var area = new Rect2(Vector2.Zero, Size);
        bool narrow = Size.X < 260;
        DrawRect(area, new Color(0.10f, 0.12f, 0.14f));
        if (Item.Preview?.Symbol is string symbol)
        {
            DrawRect(area, HudTheme.Accent with { A = Marked ? 0.16f : 0.06f });
            ModeSymbol.Draw(this, symbol, new Vector2(Size.X / 2, (Size.Y - 44 + (Item.Subtitle.Length > 0 ? 22 : 0)) / 2), Size.Y - (Item.Subtitle.Length > 0 ? 82 : 66), Marked ? HudTheme.Accent : HudTheme.Text);
        }
        else if (Item.Preview?.Picture?.Invoke() is Texture2D picture)
        {
            // Fills the card, the rest is cut off.
            Vector2 size = picture.GetSize();
            Vector2 part = Size / Mathf.Max(Size.X / size.X, Size.Y / size.Y);
            DrawTextureRectRegion(picture, area, new Rect2((size - part) / 2, part), Marked ? Colors.White : new Color(0.82f, 0.82f, 0.82f));
        }
        else if (Item.Preview?.Map is Core.GameMap map)
        {
            HudTheme.DrawFitted(this, MapPicture.Of(map).Texture, new Rect2(20, 14, Size.X - 40, Size.Y - 66), Colors.White);
        }

        if (!Enabled)
        {
            DrawRect(area, new Color(0.05f, 0.06f, 0.07f, 0.72f));
        }

        if (Item.Subtitle.Length > 0)
        {
            DrawRect(new Rect2(0, 0, Size.X, 26), new Color(0.03f, 0.04f, 0.05f, 0.6f));
            MenuGrid.DrawFittedText(this, Item.Subtitle, new Vector2(14, 19), Size.X - 28, 15, Enabled ? HudTheme.Dim : HudTheme.Low);
        }

        DrawRect(new Rect2(0, Size.Y - 44, Size.X, 44), new Color(0.03f, 0.04f, 0.05f, 0.82f));
        MenuGrid.DrawFittedText(this, Item.Preview?.Title ?? Item.Text, new Vector2(14, Size.Y - 14), Size.X - 28, narrow ? 18 : 21, Enabled ? HudTheme.Text : HudTheme.Dim);
        if (Item.Chosen && Enabled)
        {
            DrawRect(new Rect2(0, 0, Size.X, 5), HudTheme.Accent);
            DrawRect(new Rect2(0, Size.Y - 44, 5, 44), HudTheme.Accent);
        }

        if (Marked)
        {
            DrawRect(area.Grow(-1), HudTheme.Accent, false, 3);
        }
    }
}
