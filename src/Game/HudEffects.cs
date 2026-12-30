using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SubnetZero.Net;

namespace SubnetZero.Game;

/// <summary>What is going on with the player: name of each effect, a bar and the seconds that are left.</summary>
public sealed partial class HudEffects : HudPart
{
    private const int Rows = 5;
    private const float RowHeight = 44;
    private const int Steps = 60;
    private static readonly Vector2 m_RowSize = new(300, 40);

    private readonly Label[] m_Names = new Label[Rows];
    private readonly Label[] m_Seconds = new Label[Rows];
    private (string Icon, Color Color, int Share)[] m_Shown = [];

    public HudEffects()
    {
        // Above the health, the oldest at the bottom.
        Place(LayoutPreset.BottomLeft, new Vector2(28, -144 - (Rows * RowHeight)), new Vector2(m_RowSize.X, Rows * RowHeight));
        for (int row = 0; row < Rows; row++)
        {
            float top = TopOf(row);
            m_Names[row] = AddText(18, 46, top + 3, color: Colors.White);
            m_Seconds[row] = AddText(18, m_RowSize.X - 12, top + 3, HorizontalAlignment.Right, Colors.White);
        }
    }

    private static float TopOf(int row) => ((Rows - 1 - row) * RowHeight) + (RowHeight - m_RowSize.Y);

    public void Show(IReadOnlyList<RunningEffect> effects)
    {
        if (effects.Count == 0)
        {
            // The last picture stays while it fades out.
            return;
        }

        RunningEffect[] rows = effects.Where(running => running.Effect.Label.Length > 0 && running.SecondsLeft > 0).TakeLast(Rows).ToArray();
        for (int row = 0; row < Rows; row++)
        {
            bool used = row < rows.Length;
            Set(m_Names[row], used ? Loca.Message(rows[row].Effect.Label) : "", HudTheme.Text);
            Set(m_Seconds[row], used ? $"{Math.Ceiling(rows[row].SecondsLeft)}" : "", HudTheme.Text);
        }

        (string, Color, int)[] shown = rows.Select(running => (
            running.Effect.Icon, HudTheme.MarkerColor(running.Effect.Color), (int)Math.Ceiling(running.SecondsLeft / running.Effect.Seconds * Steps))).ToArray();
        if (!shown.SequenceEqual(m_Shown))
        {
            m_Shown = shown;
            QueueRedraw();
        }
    }

    public override void _Draw()
    {
        for (int row = 0; row < m_Shown.Length; row++)
        {
            (string icon, Color color, int share) = m_Shown[row];
            float top = TopOf(row);
            DrawStyleBox(HudTheme.Panel(color), new Rect2(new Vector2(0, top), m_RowSize));
            HudTheme.DrawBlocks(this, new Rect2(46, top + 30, m_RowSize.X - 58, 5), 24, share / (float)Steps, color);
            DrawIcon(icon, new Vector2(25, top + 20), color);
        }
    }

    /// <summary>Simple signs of a few shapes, about 22 pixels wide.</summary>
    private void DrawIcon(string icon, Vector2 middle, Color color)
    {
        void Shape(params float[] points) => DrawColoredPolygon(points.Chunk(2).Select(point => middle + new Vector2(point[0], point[1])).ToArray(), color);
        void Stroke(params float[] points) => DrawPolyline(points.Chunk(2).Select(point => middle + new Vector2(point[0], point[1])).ToArray(), color, 3, true);
        void Arrow(float x, float y, float dx, float dy)
        {
            Stroke(x - (dx * 8), y - (dy * 8), x + (dx * 5), y + (dy * 5));
            Shape(x + (dx * 11), y + (dy * 11), x + (dx * 4) - (dy * 5), y + (dy * 4) + (dx * 5), x + (dx * 4) + (dy * 5), y + (dy * 4) - (dx * 5));
        }

        switch (icon)
        {
            case "shield":
                Shape(0, -11, 9, -7, 8, 3, 0, 11, -8, 3, -9, -7);
                break;
            case "health":
                DrawRect(new Rect2(middle.X - 3.5f, middle.Y - 10, 7, 20), color);
                DrawRect(new Rect2(middle.X - 10, middle.Y - 3.5f, 20, 7), color);
                break;
            case "speed":
                Stroke(-8, -8, 0, 0, -8, 8);
                Stroke(1, -8, 9, 0, 1, 8);
                break;
            case "slow":
                Stroke(8, -8, 0, 0, 8, 8);
                Stroke(-1, -8, -9, 0, -1, 8);
                break;
            case "damage":
                Shape([.. Enumerable.Range(0, 16).Select(i => Vector2.Up.Rotated(i * Mathf.Pi / 8) * (i % 2 == 0 ? 11 : 5)).SelectMany(point => new[] { point.X, point.Y })]);
                break;
            case "inverted":
                Arrow(-5, 0, 0, -1);
                Arrow(5, 0, 0, 1);
                break;
            case "bullet":
                Shape(-4, 10, -4, -3, 0, -11, 4, -3, 4, 10);
                break;
            case "spread":
                Arrow(0, 0, 0, -1);
                Arrow(-5, 2, -0.6f, -0.8f);
                Arrow(5, 2, 0.6f, -0.8f);
                break;
            case "feather":
                Arrow(0, 0, 0, -1);
                Stroke(-9, 10, 9, 10);
                break;
            case "big":
                Arrow(3, -3, 0.7f, -0.7f);
                Arrow(-3, 3, -0.7f, 0.7f);
                break;
            case "small":
                Arrow(8, -8, -0.7f, 0.7f);
                Arrow(-8, 8, 0.7f, -0.7f);
                break;
            case "ice":
                for (int i = 0; i < 3; i++)
                {
                    Vector2 way = Vector2.Up.Rotated(i * Mathf.Pi / 3) * 10;
                    DrawLine(middle - way, middle + way, color, 3, true);
                }

                break;
            case "hop":
                Stroke(-10, 8, -7, -3, -3, -3, 0, 8, 3, -8, 7, -8, 10, 2);
                break;
            case "drunk":
                Stroke(-10, 3, -6, -4, -2, 3, 2, -4, 6, 3, 10, -4);
                break;
            case "voice":
                Shape(-9, -4, -4, -4, 1, -9, 1, 9, -4, 4, -9, 4);
                DrawArc(middle + new Vector2(2, 0), 7, -0.9f, 0.9f, 8, color, 3, true);
                break;
            case "chicken":
                Shape(-11, -5, -6, 1, 2, 0, 4, -9, 8, -9, 9, -5, 8, 3, 3, 8, -5, 7, -10, 2);
                Shape(9, -8, 13, -5, 9, -4);
                Stroke(-2, 7, -2, 12);
                Stroke(3, 7, 3, 12);
                break;
            case "target":
                DrawArc(middle, 8, 0, Mathf.Tau, 24, color, 2.5f, true);
                DrawCircle(middle, 2.5f, color);
                Stroke(-11, 0, -5, 0);
                Stroke(11, 0, 5, 0);
                Stroke(0, -11, 0, -5);
                Stroke(0, 11, 0, 5);
                break;
            default:
                Shape(0, -8, 8, 0, 0, 8, -8, 0);
                break;
        }
    }
}
