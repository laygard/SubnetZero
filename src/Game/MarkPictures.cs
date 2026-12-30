using System;
using System.Collections.Concurrent;
using Godot;
using SubnetZero.Core;

namespace SubnetZero.Game;

/// <summary>Calculates the pictures of bullet holes, soot and splashes. All are made once and shared.</summary>
public static class MarkPictures
{
    /// <summary>Color with the share of each part from 0 to 1. Gets the distance from the middle (1 at the edge), the angle and a random number.</summary>
    private delegate Color Painter(float distance, float angle, float grain);

    /// <summary>Splashes with some drops around them. Every one has another shape.</summary>
    public static ImageTexture[] Splashes { get; } = [CreateSplash(1), CreateSplash(2), CreateSplash(3)];

    public static ImageTexture Pool { get; } = Create(128, 11, (distance, angle, grain) =>
    {
        float edge = 0.72f + (0.16f * Wave(angle, 5, 5)) + (0.05f * Wave(angle, 13, 6));
        return new Color(1, 1, 1, 0.94f * Mathf.SmoothStep(edge, edge - 0.05f, distance));
    });

    public static ImageTexture Scorch { get; } = Create(256, 12, (distance, angle, grain) =>
    {
        float rays = 0.80f + (0.09f * Wave(angle, 9, 7)) + (0.10f * Wave(angle, 31, 8));
        float soot = Mathf.SmoothStep(rays, rays * 0.15f, distance) * (0.72f + (0.28f * grain));
        float tone = 0.012f + (0.05f * distance);
        return new Color(tone * 1.1f, tone, tone * 0.92f, 0.93f * soot);
    });

    private static readonly ConcurrentDictionary<SurfaceKind, ImageTexture?> m_Holes = [];

    /// <summary>Hole of a bullet, or null for ground that closes again.</summary>
    public static ImageTexture? Hole(SurfaceKind kind) => m_Holes.GetOrAdd(kind, CreateHole);

    private static ImageTexture? CreateHole(SurfaceKind kind) => kind switch
    {
        SurfaceKind.Water => null,
        // A round hole and long pale splinters along the grain.
        SurfaceKind.Wood => Create(64, 21, (distance, angle, grain) =>
        {
            float along = Mathf.Abs(Mathf.Sin(angle));
            float edge = 0.30f + (0.55f * Mathf.Pow(along, 5) * (0.5f + (0.5f * Wave(angle, 17, 3))));
            return distance < 0.20f ? new Color(0.03f, 0.02f, 0.012f)
                : new Color(0.62f, 0.45f, 0.27f, 0.9f * Mathf.SmoothStep(edge, edge - 0.10f, distance));
        }),
        // Dark hole with a narrow, uneven rim of dull bare metal where the paint has come off, darker towards the dent.
        SurfaceKind.Metal => Create(64, 22, (distance, angle, grain) =>
        {
            float ring = 0.40f + (0.07f * Wave(angle, 7, 4)) + (0.04f * Wave(angle, 15, 2));
            float shine = 0.30f + (0.10f * Wave(angle, 2, 5)) + (0.06f * grain);
            Color bare = new(shine, shine, shine * 1.03f, 0.9f * Mathf.SmoothStep(ring + 0.10f, ring - 0.02f, distance));
            return distance < 0.24f ? new Color(0.01f, 0.01f, 0.012f) : distance < 0.30f ? new Color(0.12f, 0.12f, 0.125f) : bare;
        }),
        // Melted edge, a little paler where the plastic was bent.
        SurfaceKind.Plastic => Create(64, 27, (distance, angle, grain) =>
        {
            float edge = 0.52f + (0.10f * Wave(angle, 5, 6));
            return distance < 0.27f ? new Color(0.02f, 0.02f, 0.022f) : new Color(0.80f, 0.82f, 0.84f, 0.3f * Mathf.SmoothStep(edge, 0.27f, distance));
        }),
        SurfaceKind.Tiles => Create(64, 23, (distance, angle, grain) => Cracks(distance, angle, 7, 0.32f, new Color(0.86f, 0.84f, 0.8f), new Color(0.12f, 0.11f, 0.1f))),
        SurfaceKind.Glass => Create(64, 24, (distance, angle, grain) => Cracks(distance, angle, 11, 0.16f, new Color(0.92f, 0.96f, 0.98f), new Color(0.9f, 0.95f, 0.97f))),
        // Loose ground only gets a small dark hollow.
        SurfaceKind.Sand or SurfaceKind.Grass => Create(64, 25, (distance, angle, grain) =>
        {
            float edge = 0.86f + (0.06f * Wave(angle, 4, 2));
            return new Color(0.09f, 0.065f, 0.04f, 0.6f * Mathf.SmoothStep(edge, 0.1f, distance) * (0.6f + (0.4f * grain)));
        }),
        // Broken bright edge around a dark middle.
        _ => Create(64, 26, (distance, angle, grain) =>
        {
            float edge = 0.62f + (0.16f * Wave(angle, 8, 1)) + (0.08f * Wave(angle, 19, 2));
            return distance < 0.26f ? new Color(0.03f, 0.03f, 0.03f) : distance < 0.33f ? new Color(0.24f, 0.23f, 0.22f)
                : new Color(0.72f, 0.70f, 0.66f, 0.85f * (0.7f + (0.3f * grain)) * Mathf.SmoothStep(edge, edge - 0.18f, distance));
        }),
    };

    private static Color Cracks(float distance, float angle, int count, float chip, Color bright, Color dark)
    {
        float line = Mathf.Abs(Mathf.PosMod(angle + (0.12f * Wave(angle, 3, count)), Mathf.Tau / count) - (Mathf.Pi / count)) * distance;
        float length = 0.65f + (0.3f * Wave(angle, count, 9));
        return distance < 0.13f ? new Color(0.02f, 0.02f, 0.02f)
            : distance < chip + (0.05f * Wave(angle, 9, 5)) ? bright with { A = 0.85f }
            : dark with { A = line < 0.022f && distance < length ? 0.75f * (1 - (distance / length)) + 0.1f : 0 };
    }

    private static ImageTexture CreateSplash(int seed)
    {
        const int drops = 26;
        var random = new Random(seed * 977);
        var places = new (float X, float Y, float Size)[drops];
        for (int i = 0; i < drops; i++)
        {
            float away = 0.3f + (0.55f * MathF.Sqrt(random.NextSingle()));
            float angle = random.NextSingle() * MathF.Tau;
            places[i] = (MathF.Cos(angle) * away, MathF.Sin(angle) * away, 0.02f + (0.07f * random.NextSingle() * (1.1f - away)));
        }

        return Create(128, seed, (distance, angle, grain) =>
        {
            float edge = 0.30f + (0.14f * Wave(angle, 7, seed)) + (0.12f * Wave(angle, 15, seed + 3));
            float cover = Mathf.SmoothStep(edge, edge - 0.05f, distance);
            float x = Mathf.Cos(angle) * distance;
            float y = Mathf.Sin(angle) * distance;
            foreach ((float dropX, float dropY, float size) in places)
            {
                float gap = Mathf.Sqrt(((x - dropX) * (x - dropX)) + ((y - dropY) * (y - dropY)));
                cover = Mathf.Max(cover, Mathf.SmoothStep(size, size * 0.7f, gap));
            }

            return new Color(1, 1, 1, 0.95f * cover);
        });
    }

    /// <summary>Smooth random curve around a circle, -1 to 1.</summary>
    private static float Wave(float angle, int count, int seed)
    {
        float sum = 0;
        for (int i = 1; i <= 3; i++)
        {
            sum += Mathf.Sin((angle * (count + i - 1)) + (seed * i * 2.4f)) / i;
        }

        return sum / 1.84f;
    }

    private static ImageTexture Create(int size, int seed, Painter paint)
    {
        var random = new Random(seed);
        byte[] data = new byte[size * size * 4];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float across = ((x + 0.5f) / size * 2) - 1;
                float down = ((y + 0.5f) / size * 2) - 1;
                float distance = Mathf.Sqrt((across * across) + (down * down));
                Color color = paint(distance, Mathf.Atan2(down, across), random.NextSingle());
                int at = ((y * size) + x) * 4;
                data[at] = ToByte(color.R);
                data[at + 1] = ToByte(color.G);
                data[at + 2] = ToByte(color.B);
                // Nothing may touch the edge of the picture, there it would be cut off.
                data[at + 3] = ToByte(distance >= 0.99f ? 0 : color.A);
            }
        }

        var image = Image.CreateFromData(size, size, false, Image.Format.Rgba8, data);
        image.GenerateMipmaps();
        return ImageTexture.CreateFromImage(image);
    }

    private static byte ToByte(float value) => (byte)Math.Clamp((int)MathF.Round(value * 255), 0, 255);
}
