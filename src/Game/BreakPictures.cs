using System;
using System.Collections.Concurrent;
using Godot;
using SubnetZero.Core;

namespace SubnetZero.Game;

/// <summary>
/// Calculates what is left where many bullets or an explosion have hit: broken plaster, splintered wood, dented metal, missing tiles.
/// Each kind has a color and a structure, so that the light falls into the hollow. All are made once and shared.
/// </summary>
public static class BreakPictures
{
    private const int Size = 256;

    /// <summary>Color and height at a place from -1 to 1. The height is 0 at the old surface and negative below it.</summary>
    private delegate (Color Color, float Height) Painter(float x, float y);

    private static readonly ConcurrentDictionary<SurfaceKind, (ImageTexture Color, ImageTexture Normal)?> m_All = [];

    public static (ImageTexture Color, ImageTexture Normal)? Of(SurfaceKind kind) => m_All.GetOrAdd(kind, Create);

    private static readonly ConcurrentDictionary<SurfaceKind, HolePicture?> m_Surfaces = [];

    /// <summary>The same for <see cref="HoleSurface"/>: only brighter or darker than the wall around it. Null for what has a color of its own.</summary>
    public static HolePicture? SurfaceOf(SurfaceKind kind) => m_Surfaces.GetOrAdd(kind, kind => kind switch
    {
        SurfaceKind.Concrete => CreateSurface(Plaster, 0.46f),
        SurfaceKind.Wood => CreateSurface(Splinters, 0.44f),
        SurfaceKind.Metal => CreateSurface(Dents, 0.40f, hasMetal: true),
        SurfaceKind.Sand or SurfaceKind.Grass => CreateSurface(Crater, 0.20f),
        _ => null,
    });

    private static HolePicture CreateSurface(Painter paint, float middle, bool hasMetal = false)
    {
        byte[] surface = new byte[Size * Size * 4], metal = new byte[Size * Size * 4];
        (Color[] colors, Vector3[] normals) = Draw(paint);
        for (int i = 0; i < colors.Length; i++)
        {
            Color color = colors[i];
            float bare = hasMetal ? Mathf.SmoothStep(0.55f, 0.75f, color.A) : 0;
            float tone = Mathf.Lerp(Mathf.Lerp(1, color.Luminance / middle, color.A), 1, bare);
            (surface[i * 4], surface[(i * 4) + 1], surface[(i * 4) + 2], surface[(i * 4) + 3]) = (ToByte((normals[i].X * 0.5f) + 0.5f), ToByte((normals[i].Y * 0.5f) + 0.5f), ToByte(tone * 0.5f), 255);
            (metal[i * 4], metal[(i * 4) + 3]) = (ToByte(color.R), ToByte(bare));
        }

        return new HolePicture(HolePictures.Finish(Size, surface), hasMetal ? HolePictures.Finish(Size, metal) : null, 1);
    }

    private static (ImageTexture Color, ImageTexture Normal)? Create(SurfaceKind kind) => kind switch
    {
        SurfaceKind.Concrete => Create(Plaster),
        SurfaceKind.Wood => Create(Splinters),
        SurfaceKind.Metal => Create(Dents),
        SurfaceKind.Tiles => Create(BrokenTiles),
        SurfaceKind.Plastic => Create(Shell),
        SurfaceKind.Sand or SurfaceKind.Grass => Create(Crater),
        _ => null,
    };

    /// <summary>The upper layer has come off. Below it there are stones in grey mortar.</summary>
    private static (Color Color, float Height) Plaster(float x, float y)
    {
        float edge = 0.66f + (0.34f * Fractal(x * 2.2f, y * 2.2f, 1)) + (0.10f * Fractal(x * 9, y * 9, 2)) - 0.16f;
        float inside = edge - Mathf.Sqrt((x * x) + (y * y));
        if (inside < -0.05f)
        {
            // Fine cracks run on through the plaster.
            float crack = Mathf.Abs(Fractal(x * 3.1f, y * 3.1f, 3) - 0.5f);
            float reach = Mathf.Clamp(1 + ((inside + 0.05f) * 3.2f), 0, 1);
            return (new Color(0.1f, 0.09f, 0.08f, crack < 0.012f ? 0.75f * reach : 0), crack < 0.012f ? -0.12f * reach : 0);
        }

        float grain = Fractal(x * 26, y * 26, 4);
        if (inside < 0.035f)
        {
            // The broken edge is bright and stands up a little.
            return (new Color(0.80f, 0.77f, 0.72f, Mathf.SmoothStep(-0.05f, -0.01f, inside)), -0.35f * Mathf.SmoothStep(-0.03f, 0.035f, inside));
        }

        float stone = Fractal(x * 7, y * 7, 5);
        float tone = 0.34f + (0.20f * grain) + (stone > 0.56f ? 0.13f : 0);
        float shade = Mathf.Lerp(0.6f, 1, Mathf.SmoothStep(0.035f, 0.14f, inside));
        return (new Color(tone * 1.04f * shade, tone * 0.98f * shade, tone * 0.90f * shade, 1), -0.55f - (0.25f * grain) + (stone > 0.56f ? 0.18f : 0));
    }

    /// <summary>Long pale fibers around a dark hole.</summary>
    private static (Color Color, float Height) Splinters(float x, float y)
    {
        float fiber = Fractal(x * 30, y * 1.6f, 11);
        float length = 0.42f + (0.62f * Fractal(x * 13, 3.3f + Mathf.Sign(y), 12));
        float across = Mathf.Abs(x) / (0.42f + (0.12f * Fractal(2.2f, y * 6, 13)));
        float along = Mathf.Abs(y) / length;
        float inside = 1 - Mathf.Sqrt((across * across) + (along * along));
        if (inside < 0)
        {
            return (new Color(0.5f, 0.35f, 0.2f, 0), 0);
        }

        float hole = Mathf.SmoothStep(0.55f, 0.8f, inside + (0.25f * (fiber - 0.5f)));
        Color pale = new(0.68f + (0.16f * fiber), 0.50f + (0.14f * fiber), 0.30f + (0.10f * fiber));
        Color color = pale.Darkened(0.3f * (1 - fiber)).Lerp(new Color(0.06f, 0.04f, 0.025f), hole);
        return (color with { A = Mathf.SmoothStep(0, 0.06f, inside) }, (-0.25f * inside) - (0.35f * fiber) - (0.6f * hole));
    }

    /// <summary>Bent sheet: mostly structure, bare metal where the paint is gone.</summary>
    private static (Color Color, float Height) Dents(float x, float y)
    {
        float distance = Mathf.Sqrt((x * x) + (y * y));
        float dent = Mathf.SmoothStep(0.96f, 0.1f, distance + (0.14f * (Fractal(x * 3, y * 3, 21) - 0.5f)));
        float bare = Mathf.SmoothStep(0.42f, 0.5f, (dent * 0.75f) + (0.36f * (Fractal(x * 8, y * 8, 22) - 0.5f)));
        float scratch = Fractal((x * 3) + (y * 40), (y * 2) - (x * 2), 23);
        float tone = 0.42f + (0.22f * scratch);
        Color color = new Color(0.10f, 0.10f, 0.105f).Lerp(new Color(tone, tone, tone * 1.02f), bare);
        return (color with { A = Mathf.Max(0.30f * dent, 0.94f * bare) }, -0.95f * dent * dent);
    }

    /// <summary>Some tiles are gone, others have cracks.</summary>
    private static (Color Color, float Height) BrokenTiles(float x, float y)
    {
        const float tiles = 3.5f;
        (float column, float row) = (Mathf.Floor((x + 1) * tiles), Mathf.Floor((y + 1) * tiles));
        (float u, float v) = (((x + 1) * tiles) - column, ((y + 1) * tiles) - row);
        float middleX = ((column + 0.5f) / tiles) - 1, middleY = ((row + 0.5f) / tiles) - 1;
        float far = Mathf.Sqrt((middleX * middleX) + (middleY * middleY)) + (0.45f * (Random((int)column, (int)row, 31) - 0.5f));
        float edge = Mathf.Min(Mathf.Min(u, 1 - u), Mathf.Min(v, 1 - v));
        // One corner of some tiles is still there.
        float corner = Random((int)column, (int)row, 32) > 0.55f ? (u * (Random((int)column, (int)row, 33) - 0.3f)) + v - 0.95f - (0.12f * Fractal(x * 9, y * 9, 34)) : -1;
        if (far < 0.62f && corner < 0)
        {
            float mortar = Fractal(x * 22, y * 22, 35);
            float tone = 0.42f + (0.2f * mortar) - (edge < 0.08f ? 0.12f : 0);
            float shade = corner > -0.08f ? 0.6f : 1;
            return (new Color(tone * shade, tone * 0.97f * shade, tone * 0.9f * shade, 1), -0.6f - (0.18f * mortar));
        }

        float crack = Mathf.Abs(Fractal(x * 4, y * 4, 36) - 0.5f);
        return far < 0.95f && crack < 0.014f ? (new Color(0.12f, 0.11f, 0.10f, 0.8f), -0.15f) : (new Color(0.5f, 0.48f, 0.45f, 0), 0);
    }

    /// <summary>A hole with sharp corners in a thin shell. Behind it is darkness, and long cracks run away from it.</summary>
    private static (Color Color, float Height) Shell(float x, float y)
    {
        const int corners = 9;
        float distance = Mathf.Sqrt((x * x) + (y * y));
        float turn = (Mathf.Atan2(y, x) / Mathf.Tau) + 0.5f;
        float place = turn * corners;
        int corner = (int)Mathf.Floor(place);
        float Reach(int number) => 0.30f + (0.38f * Random(number % corners, 1, 51));
        float edge = Mathf.Lerp(Reach(corner), Reach(corner + 1), place - corner);
        float inside = edge - distance;
        if (inside > 0)
        {
            float depth = Mathf.SmoothStep(0, 0.09f, inside);
            float tone = Mathf.Lerp(0.55f, 0.045f + (0.03f * Fractal(x * 14, y * 14, 52)), depth);
            return (new Color(tone, tone, tone * 1.05f), -0.9f * depth);
        }

        // One crack starts at each corner. Around the hole the plastic is pale from bending.
        float side = Mathf.Abs(place - Mathf.Round(place) + (0.10f * (Fractal(x * 5, y * 5, 53) - 0.5f))) * distance;
        float length = Reach((int)Mathf.Round(place)) + 0.12f + (0.30f * Random((int)Mathf.Round(place) % corners, 2, 54));
        bool crack = side < 0.012f && distance < length;
        float pale = 0.3f * Mathf.SmoothStep(-0.10f, 0, inside);
        return crack ? (new Color(0.05f, 0.05f, 0.055f, 0.85f), -0.3f) : (new Color(0.82f, 0.84f, 0.86f, pale), 0.12f * pale);
    }

    private static (Color Color, float Height) Crater(float x, float y)
    {
        float distance = Mathf.Sqrt((x * x) + (y * y)) + (0.16f * (Fractal(x * 3, y * 3, 41) - 0.5f));
        float grain = Fractal(x * 24, y * 24, 42);
        float hollow = Mathf.SmoothStep(0.62f, 0.1f, distance);
        float rim = Mathf.SmoothStep(0.34f, 0.60f, distance) * Mathf.SmoothStep(0.92f, 0.66f, distance);
        float tone = 0.7f + (0.4f * grain);
        Color color = new Color(0.20f * tone, 0.145f * tone, 0.09f * tone).Lerp(new Color(0.07f * tone, 0.05f * tone, 0.035f * tone), hollow);
        return (color with { A = 0.92f * Mathf.SmoothStep(0.94f, 0.66f, distance + (0.12f * grain)) }, (-0.9f * hollow) + (0.45f * rim) + (0.12f * grain));
    }

    private static (Color[] Colors, Vector3[] Normals) Draw(Painter paint)
    {
        var colors = new Color[Size * Size];
        float[] heights = new float[Size * Size];
        for (int row = 0; row < Size; row++)
        {
            for (int column = 0; column < Size; column++)
            {
                float x = ((column + 0.5f) / Size * 2) - 1, y = ((row + 0.5f) / Size * 2) - 1;
                (Color color, float height) = paint(x, y);
                // Nothing may touch the edge of the picture, there it would be cut off.
                float free = Mathf.SmoothStep(0.99f, 0.94f, Mathf.Max(Mathf.Abs(x), Mathf.Abs(y)));
                colors[(row * Size) + column] = color with { A = color.A * free };
                heights[(row * Size) + column] = height * free;
            }
        }

        var normals = new Vector3[Size * Size];
        for (int row = 0; row < Size; row++)
        {
            for (int column = 0; column < Size; column++)
            {
                float At(int c, int r) => heights[(Math.Clamp(r, 0, Size - 1) * Size) + Math.Clamp(c, 0, Size - 1)];
                normals[(row * Size) + column] = new Vector3((At(column - 1, row) - At(column + 1, row)) * 3.2f, (At(column, row + 1) - At(column, row - 1)) * 3.2f, 1).Normalized();
            }
        }

        return (colors, normals);
    }

    private static (ImageTexture Color, ImageTexture Normal) Create(Painter paint)
    {
        (Color[] drawn, Vector3[] leaning) = Draw(paint);
        byte[] colors = new byte[Size * Size * 4], normals = new byte[Size * Size * 3];
        for (int i = 0; i < drawn.Length; i++)
        {
            (Color color, Vector3 normal) = (drawn[i], leaning[i]);
            (colors[i * 4], colors[(i * 4) + 1], colors[(i * 4) + 2], colors[(i * 4) + 3]) = (ToByte(color.R), ToByte(color.G), ToByte(color.B), ToByte(color.A));
            (normals[i * 3], normals[(i * 3) + 1], normals[(i * 3) + 2]) = (ToByte((normal.X * 0.5f) + 0.5f), ToByte((normal.Y * 0.5f) + 0.5f), ToByte((normal.Z * 0.5f) + 0.5f));
        }

        return (Finish(Image.CreateFromData(Size, Size, false, Image.Format.Rgba8, colors), false), Finish(Image.CreateFromData(Size, Size, false, Image.Format.Rgb8, normals), true));
    }

    private static ImageTexture Finish(Image image, bool isNormal)
    {
        image.GenerateMipmaps(isNormal);
        return ImageTexture.CreateFromImage(image);
    }

    /// <summary>Several layers of soft noise, 0 to 1.</summary>
    internal static float Fractal(float x, float y, int seed)
    {
        float sum = 0, strength = 0.5f;
        for (int i = 0; i < 4; i++)
        {
            sum += strength * Soft(x, y, seed + (i * 101));
            (x, y, strength) = (x * 2.03f, y * 2.03f, strength * 0.5f);
        }

        return sum / 0.9375f;
    }

    private static float Soft(float x, float y, int seed)
    {
        (int column, int row) = ((int)MathF.Floor(x), (int)MathF.Floor(y));
        (float u, float v) = (x - column, y - row);
        (u, v) = (u * u * (3 - (2 * u)), v * v * (3 - (2 * v)));
        return Mathf.Lerp(Mathf.Lerp(Random(column, row, seed), Random(column + 1, row, seed), u), Mathf.Lerp(Random(column, row + 1, seed), Random(column + 1, row + 1, seed), u), v);
    }

    internal static float Random(int column, int row, int seed)
    {
        uint value = ((uint)column * 374761393u) + ((uint)row * 668265263u) + ((uint)seed * 2246822519u);
        value = (value ^ (value >> 13)) * 1274126177u;
        return (value ^ (value >> 16)) / (float)uint.MaxValue;
    }

    private static byte ToByte(float value) => (byte)Math.Clamp((int)MathF.Round(value * 255), 0, 255);
}
