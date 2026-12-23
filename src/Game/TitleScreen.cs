using System;
using Godot;

namespace SubnetZero.Game;

/// <summary>The picture behind the menus outside of a game: a slow zoom, dust in the light and the name of the game.</summary>
public sealed partial class TitleScreen : Control
{
    private const int Specks = 60;
    private const float ZoomSeconds = 48;
    private const float MostZoom = 0.05f;

    private readonly Texture2D? m_Picture = Load("res://title.jpg");
    private readonly Texture2D? m_Logo = Load("res://logo.png");
    private readonly (Vector2 Place, float Size, float Speed, float Phase)[] m_Dust = new (Vector2, float, float, float)[Specks];
    private float m_Time;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
        var random = new Random(7);
        for (int i = 0; i < Specks; i++)
        {
            m_Dust[i] = (new Vector2(random.NextSingle(), random.NextSingle()), 1 + (random.NextSingle() * 2.2f), 0.4f + random.NextSingle(), random.NextSingle() * Mathf.Tau);
        }
    }

    public override void _Process(double delta)
    {
        if (IsVisibleInTree())
        {
            m_Time += (float)delta;
            QueueRedraw();
        }
    }

    public override void _Draw()
    {
        if (m_Picture is not null)
        {
            // Fills every shape of screen. The zoom goes forth and back, so nothing ever jumps.
            float zoom = 1 + (MostZoom * (0.5f - (0.5f * Mathf.Cos(m_Time / ZoomSeconds * Mathf.Tau))));
            Vector2 picture = m_Picture.GetSize();
            Vector2 size = picture * Mathf.Max(Size.X / picture.X, Size.Y / picture.Y) * zoom;
            DrawTextureRect(m_Picture, new Rect2((Size - size) / 2, size), false);
        }

        foreach ((Vector2 place, float size, float speed, float phase) in m_Dust)
        {
            float x = Mathf.PosMod(place.X + (m_Time * speed * 0.006f), 1) * Size.X;
            float y = Mathf.PosMod(place.Y - (m_Time * speed * 0.003f) + (0.01f * Mathf.Sin((m_Time * 0.4f * speed) + phase)), 1) * Size.Y;
            float light = 0.10f + (0.10f * Mathf.Sin((m_Time * speed) + phase));
            DrawCircle(new Vector2(x, y), size, new Color(1, 0.86f, 0.66f, light));
        }

        if (m_Logo is not null)
        {
            DrawTexture(m_Logo, new Vector2(56, 44));
        }
    }

    private static Texture2D? Load(string path) => ResourceLoader.Exists(path) ? GD.Load<Texture2D>(path) : null;
}
