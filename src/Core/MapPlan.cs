using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace SubnetZero.Core;

/// <summary>
/// A map seen from above, made only from its boxes, so it works with every map from a mod. Roofs are left out:
/// each point shows the lowest place where somebody can stand, and what is massive shows its top.
/// </summary>
public sealed class MapPlan
{
    private const float Headroom = 1.7f;

    /// <summary>A higher edge is drawn as a line. Stairs and curbs are lower.</summary>
    private const float EdgeHeight = 0.45f;

    /// <summary>What lies this much lower than the wanted storey belongs to the one below.</summary>
    private const float StoreyBelow = 1;

    /// <summary>Up to this height above the wanted storey its floor is looked for. Higher up are its ceiling and the next one.</summary>
    private const float StoreyAbove = 1.5f;

    private const float LowestTone = -2;
    private const float HighestTone = 7;
    private const int MaxPixels = 1024;

    // Matte like the rest of the display: from low to high, and the edges.
    private static readonly Vector3 m_Low = new(34, 42, 49);
    private static readonly Vector3 m_High = new(124, 138, 148);
    private static readonly Vector3 m_Edge = new(196, 208, 216);

    private readonly float[] m_Heights;
    private readonly float m_Floor;

    private MapPlan(float left, float top, float pixelsPerMeter, int width, int height, float[] heights, float floor)
    {
        m_Floor = floor;
        Left = left;
        Top = top;
        PixelsPerMeter = pixelsPerMeter;
        Width = width;
        Height = height;
        m_Heights = heights;
    }

    /// <summary>World x of the left border.</summary>
    public float Left { get; }

    /// <summary>World z of the upper border. North, the direction of -z, is above.</summary>
    public float Top { get; }

    public float PixelsPerMeter { get; }
    public int Width { get; }
    public int Height { get; }

    /// <param name="floor">Height of the storey to show, for maps that have several. Otherwise the lowest one everywhere.</param>
    public static MapPlan Create(GameMap map, float? floor = null, float pixelsPerMeter = 5)
    {
        float left = map.Boxes.Min(box => box.Bounds.Min.X);
        float right = map.Boxes.Max(box => box.Bounds.Max.X);
        float top = map.Boxes.Min(box => box.Bounds.Min.Z);
        float bottom = map.Boxes.Max(box => box.Bounds.Max.Z);
        float scale = MathF.Min(pixelsPerMeter, MaxPixels / MathF.Max(right - left, bottom - top));
        int width = Math.Max(1, (int)MathF.Ceiling((right - left) * scale));
        int height = Math.Max(1, (int)MathF.Ceiling((bottom - top) * scale));
        float[] heights = new float[width * height];
        Array.Fill(heights, float.NaN);

        // From below: whoever comes next either lies on what is there already or leaves room to stand and is a roof.
        bool[] closed = new bool[heights.Length];
        foreach (Aabb box in map.Boxes.Select(box => box.Bounds).OrderBy(box => box.Min.Y))
        {
            int firstX = Math.Max(0, (int)MathF.Ceiling(((box.Min.X - left) * scale) - 0.5f));
            int lastX = Math.Min(width - 1, (int)MathF.Ceiling(((box.Max.X - left) * scale) - 0.5f) - 1);
            int firstY = Math.Max(0, (int)MathF.Ceiling(((box.Min.Z - top) * scale) - 0.5f));
            int lastY = Math.Min(height - 1, (int)MathF.Ceiling(((box.Max.Z - top) * scale) - 0.5f) - 1);
            for (int y = firstY; y <= lastY; y++)
            {
                for (int x = firstX; x <= lastX; x++)
                {
                    int index = (y * width) + x;
                    if (closed[index])
                    {
                        continue;
                    }

                    if (box.Min.Y - heights[index] >= Headroom)
                    {
                        if (floor is float wanted && heights[index] < wanted - StoreyBelow && box.Max.Y < wanted + StoreyAbove)
                        {
                            heights[index] = box.Max.Y;
                        }
                        else
                        {
                            closed[index] = true;
                        }
                    }
                    else
                    {
                        heights[index] = float.IsNaN(heights[index]) ? box.Max.Y : MathF.Max(heights[index], box.Max.Y);
                    }
                }
            }
        }

        return new MapPlan(left, top, scale, width, height, heights, floor ?? 0);
    }

    /// <summary>Height of the ground or of what stands on it. Null outside of the map.</summary>
    public float? HeightAt(Vector3 position)
    {
        Vector2 pixel = ToPixel(position);
        int x = (int)MathF.Floor(pixel.X);
        int y = (int)MathF.Floor(pixel.Y);
        return x >= 0 && y >= 0 && x < Width && y < Height && m_Heights[(y * Width) + x] is float height && !float.IsNaN(height) ? height : null;
    }

    public Vector2 ToPixel(Vector3 position) => new((position.X - Left) * PixelsPerMeter, (position.Z - Top) * PixelsPerMeter);

    /// <summary>The picture, four bytes for each pixel: red, green, blue and opacity.</summary>
    public byte[] Paint()
    {
        byte[] pixels = new byte[m_Heights.Length * 4];
        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < Width; x++)
            {
                int index = (y * Width) + x;
                float height = m_Heights[index];
                if (float.IsNaN(height))
                {
                    continue;
                }

                float tone = Math.Clamp((height - m_Floor - LowestTone) / (HighestTone - LowestTone), 0, 1);
                Vector3 color = Neighbours(x, y).Any(other => height - other > EdgeHeight) ? m_Edge : Vector3.Lerp(m_Low, m_High, tone);
                pixels[index * 4] = (byte)color.X;
                pixels[(index * 4) + 1] = (byte)color.Y;
                pixels[(index * 4) + 2] = (byte)color.Z;
                pixels[(index * 4) + 3] = byte.MaxValue;
            }
        }

        return pixels;
    }

    private IEnumerable<float> Neighbours(int x, int y)
    {
        if (x > 0)
        {
            yield return m_Heights[(y * Width) + x - 1];
        }

        if (x < Width - 1)
        {
            yield return m_Heights[(y * Width) + x + 1];
        }

        if (y > 0)
        {
            yield return m_Heights[((y - 1) * Width) + x];
        }

        if (y < Height - 1)
        {
            yield return m_Heights[((y + 1) * Width) + x];
        }
    }
}
