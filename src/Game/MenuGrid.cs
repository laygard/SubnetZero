using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace SubnetZero.Game;

public enum TileState
{
    /// <summary>Can be chosen.</summary>
    Ready,

    /// <summary>Is there already, or belongs to the loadout.</summary>
    Chosen,

    /// <summary>Would be possible with more money.</summary>
    TooExpensive,

    /// <summary>Not for this player.</summary>
    Blocked,
}

/// <summary>A menu entry as a tile with a picture.</summary>
/// <param name="Detail">Price or a short reason.</param>
/// <param name="Icon">Null as long as the picture is not finished.</param>
public sealed record MenuTile(string Name, string Detail, TileState State, Func<Texture2D?>? Icon = null);

public sealed record MenuColumn(string Title, IReadOnlyList<MenuItem> Items);

/// <summary>Everything at a glance: one column for each class. The digits are the same as in the list: first the column, then the row.</summary>
/// <param name="Selected">Column whose rows the digits belong to, 0 for none.</param>
/// <param name="Rows">Wide tiles below the columns, for example the loadouts.</param>
/// <param name="RowKeys">Names of the keys of these tiles.</param>
public sealed record MenuGridContent(IReadOnlyList<MenuColumn> Columns, int Selected, string RowTitle, IReadOnlyList<MenuItem> Rows, IReadOnlyList<string> RowKeys);

public sealed partial class MenuGrid : PanelContainer
{
    public const float TileWidth = 140;
    private const float MostTileHeight = 76;

    /// <summary>Line with the name at the bottom of a tile.</summary>
    private const float NameHeight = 22;
    private const float LeastTileHeight = 24;
    private const int Gap = 6;

    private readonly VBoxContainer m_Column = new() { MouseFilter = MouseFilterEnum.Ignore };
    private string m_Shown = "";

    public MenuGrid()
    {
        // A click between the tiles is not a click next to the menu.
        MouseFilter = MouseFilterEnum.Stop;
        m_Column.AddThemeConstantOverride("separation", 12);
        AddChild(m_Column);
    }

    /// <summary>The mouse is over an entry.</summary>
    public event Action<MenuItem>? Pointed;

    public event Action<MenuItem>? Chosen;

    public void Clear()
    {
        m_Shown = "";
        Visible = false;
        Empty();
    }

    public void Show(MenuGridContent content, string title, string note, int marked)
    {
        Visible = true;
        string shown = string.Join('\n', [title, note, $"{content.Selected}", $"{marked}", content.RowTitle,
            .. content.Columns.SelectMany(column => column.Items).Concat(content.Rows).Select(item => $"{item.Text}|{item.Tile?.Detail}|{item.Tile?.State}|{item.Tile?.Icon?.Invoke() is not null}")]);
        if (shown == m_Shown)
        {
            return;
        }

        m_Shown = shown;
        Empty();
        AddThemeStyleboxOverride("panel", HudTheme.Panel(HudTheme.Accent, Mathf.Max(HudTheme.Opacity, 0.95f), 20));
        Label head = HudTheme.CreateLabel(26, HudTheme.Accent);
        head.Text = title;
        m_Column.AddChild(head);

        var columns = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        columns.AddThemeConstantOverride("separation", Gap);
        m_Column.AddChild(columns);
        int most = Math.Max(1, content.Columns.Max(column => column.Items.Count));
        var classTiles = new List<GridTile>();
        for (int i = 0; i < content.Columns.Count; i++)
        {
            MenuColumn column = content.Columns[i];
            bool selected = content.Selected == i + 1;
            var list = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            list.AddThemeConstantOverride("separation", Gap);
            columns.AddChild(list);
            list.AddChild(new GridHead($"{i + 1}", column.Title, selected) { CustomMinimumSize = new Vector2(TileWidth, 46) });
            for (int row = 0; row < column.Items.Count; row++)
            {
                string key = selected && row < 9 ? $"{row + 1}" : "";
                classTiles.Add(AddTile(list, column.Items[row], key, new Vector2(TileWidth, 0), content.Selected != 0 && !selected, selected && marked == row + 1));
            }
        }

        if (content.Rows.Count > 0)
        {
            Label rowTitle = HudTheme.CreateLabel(19, HudTheme.Accent);
            rowTitle.Text = content.RowTitle;
            m_Column.AddChild(rowTitle);
            var rows = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            rows.AddThemeConstantOverride("separation", Gap);
            m_Column.AddChild(rows);
            float width = ((content.Columns.Count * (TileWidth + Gap)) - Gap - ((content.Rows.Count - 1) * Gap)) / content.Rows.Count;
            for (int i = 0; i < content.Rows.Count; i++)
            {
                AddTile(rows, content.Rows[i], i < content.RowKeys.Count ? content.RowKeys[i] : "", new Vector2(width, 58), false, false);
            }
        }

        if (note.Length > 0)
        {
            Label text = HudTheme.CreateLabel(18, HudTheme.Dim);
            // Made for a narrow list. Here is more room to the side than below.
            text.Text = note.Replace("\n\n", "   ").Replace('\n', ' ');
            text.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            float width = (content.Columns.Count * (TileWidth + Gap)) - Gap;
            text.CustomMinimumSize = new Vector2(width, HudTheme.Font.GetMultilineStringSize(text.Text, HorizontalAlignment.Left, width, 18).Y);
            m_Column.AddChild(text);
        }

        // The tiles share what is left above the display of the health, which has to stay visible.
        float free = GetViewportRect().Size.Y - Position.Y - HudVitals.Reserved - GetCombinedMinimumSize().Y;
        float height = Mathf.Clamp(Mathf.Floor(free / most), LeastTileHeight, MostTileHeight);
        classTiles.ForEach(tile => tile.CustomMinimumSize = new Vector2(TileWidth, height));
        ResetSize();
    }

    private GridTile AddTile(Container parent, MenuItem item, string key, Vector2 size, bool faded, bool marked)
    {
        var tile = new GridTile(item, key, marked) { CustomMinimumSize = size, Modulate = new Color(1, 1, 1, faded ? 0.55f : 1) };
        tile.MouseEntered += () => Pointed?.Invoke(item);
        tile.Pressed += () => Chosen?.Invoke(item);
        parent.AddChild(tile);
        return tile;
    }

    private void Empty()
    {
        foreach (Node child in m_Column.GetChildren())
        {
            m_Column.RemoveChild(child);
            child.QueueFree();
        }
    }

    /// <summary>Text on one line, smaller if it would be too long.</summary>
    internal static void DrawFittedText(CanvasItem canvas, string text, Vector2 place, float width, int size, Color color, HorizontalAlignment alignment = HorizontalAlignment.Left)
    {
        while (size > 10 && HudTheme.Font.GetStringSize(text, HorizontalAlignment.Left, -1, size).X > width)
        {
            size--;
        }

        canvas.DrawString(HudTheme.Font, place, text, alignment, width, size, color);
    }

    private sealed partial class GridHead(string digit, string title, bool selected) : Control
    {
        public override void _Ready() => MouseFilter = MouseFilterEnum.Ignore;

        public override void _Draw()
        {
            DrawRect(new Rect2(0, Size.Y - 3, Size.X, 3), selected ? HudTheme.Accent : HudTheme.Empty);
            DrawFittedText(this, digit, new Vector2(2, 17), 20, 17, HudTheme.Accent);
            DrawFittedText(this, title, new Vector2(2, 37), Size.X - 4, 17, selected ? HudTheme.Accent : HudTheme.Text);
        }
    }

    private sealed partial class GridTile(MenuItem item, string key, bool marked) : Button
    {
        public override void _Ready()
        {
            FocusMode = FocusModeEnum.None;
            Disabled = item.Action is null;
            Flat = true;
            ClipContents = true;
            TextureFilter = TextureFilterEnum.LinearWithMipmaps;
            // The game reads the mouse on its own, so the tile has to be repainted when it comes and goes.
            MouseEntered += QueueRedraw;
            MouseExited += QueueRedraw;
            foreach (string state in new[] { "normal", "hover", "pressed", "disabled", "hover_pressed", "focus" })
            {
                AddThemeStyleboxOverride(state, new StyleBoxEmpty());
            }
        }

        public override void _Draw()
        {
            MenuTile tile = item.Tile ?? new MenuTile(item.Text, "", item.Action is null ? TileState.Blocked : TileState.Ready);
            bool pointed = marked || (IsHovered() && !Disabled);
            (Color picture, Color name, Color detail) = tile.State switch
            {
                TileState.Chosen => (HudTheme.Accent, HudTheme.Accent, HudTheme.Accent),
                TileState.TooExpensive => (HudTheme.Dim with { A = 0.55f }, HudTheme.Dim, HudTheme.Critical),
                TileState.Blocked => (HudTheme.Dim with { A = 0.25f }, HudTheme.Dim with { A = 0.6f }, HudTheme.Dim with { A = 0.6f }),
                _ => (HudTheme.Text, HudTheme.Text, HudTheme.Low),
            };
            DrawRect(new Rect2(Vector2.Zero, Size), pointed ? HudTheme.Accent with { A = 0.24f } : new Color(1, 1, 1, tile.State == TileState.Ready ? 0.08f : 0.035f));
            if (tile.State == TileState.Chosen || pointed)
            {
                DrawRect(new Rect2(1, 1, Size.X - 2, Size.Y - 2), HudTheme.Accent, false, 2);
            }

            if (tile.Icon?.Invoke() is Texture2D icon)
            {
                // The picture gets everything beside or below the price, or it would be too small to tell one weapon from another.
                float price = tile.Detail.Length > 0 ? Mathf.Min(Size.X * 0.42f, HudTheme.Font.GetStringSize(tile.Detail, HorizontalAlignment.Left, -1, 13).X + 6) : 0;
                var beside = new Rect2(7, 4, Size.X - 14 - price, Mathf.Max(4, Size.Y - NameHeight - 4));
                var below = new Rect2(7, 19, Size.X - 14, Mathf.Max(1, Size.Y - NameHeight - 19));
                HudTheme.DrawFitted(this, icon, price > 0 && ScaleIn(below) > ScaleIn(beside) ? below : beside, picture);
                DrawFittedText(this, tile.Detail, new Vector2(Size.X - 6 - price, 15), price, 13, detail, HorizontalAlignment.Right);
                float left = key.Length > 0 ? 21 : 7;
                DrawFittedText(this, key, new Vector2(7, Size.Y - 6), 14, 15, HudTheme.Accent);
                DrawFittedText(this, tile.Name, new Vector2(left, Size.Y - 6), Size.X - left - 7, 15, name);
                return;

                float ScaleIn(Rect2 area) => Mathf.Min(area.Size.X / icon.GetWidth(), area.Size.Y / icon.GetHeight());
            }

            float textTop = Size.Y - 8;
            if (key.Length > 0)
            {
                DrawFittedText(this, key, new Vector2(7, 19), 30, 16, HudTheme.Accent);
            }

            DrawFittedText(this, tile.Name, new Vector2(key.Length > 0 ? 36 : 8, (Size.Y / 2) - 2), Size.X - (key.Length > 0 ? 42 : 14), 16, name);
            DrawFittedText(this, tile.Detail, new Vector2(key.Length > 0 ? 36 : 8, textTop), Size.X - (key.Length > 0 ? 42 : 14), 15, detail);
        }
    }
}
