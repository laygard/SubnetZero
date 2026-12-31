using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace SubnetZero.Core;

/// <summary>A flat piece that shines into one direction: a tube below a ceiling, or a window by day.</summary>
/// <param name="Right">From the middle to one side.</param>
/// <param name="Up">From the middle to the side at a right angle to it.</param>
/// <param name="Way">Where it shines to, one meter long.</param>
public sealed record ShiningArea(Vector3 Center, Vector3 Right, Vector3 Up, Vector3 Way)
{
    public float Width => Right.Length() * 2;
    public float Height => Up.Length() * 2;
}

/// <summary>
/// Finds out how large the light in rooms really is. Maps only say where a lamp shines from, its size is in the model. Windows
/// are not in the list of lamps at all. Only calculated from the map and its model, so mods need nothing new.
/// </summary>
public static class RoomLight
{
    /// <summary>A lamp and its body in the model are at most this far apart, sideways and in height.</summary>
    private const float Beside = 0.5f;
    private const float Above = 1.1f;

    /// <summary>The bulb of a small lamp lights up its shade, too. And nothing is so thin that its shadows are hard.</summary>
    private const float SmallBody = 0.6f;
    private const float SmallArea = 0.36f;
    private const float Thinnest = 0.16f;

    /// <summary>The light begins right below the lamp, or its own body would hold it back.</summary>
    private const float BelowBody = 0.03f;

    /// <summary>Sheets of glass with only a bar between them are one window.</summary>
    private const float Bar = 0.35f;
    private const float SamePlane = 0.08f;
    private const float LargestWindow = 5;
    private const float SmallestWindow = 0.35f;
    private const float Ceiling = 9;
    private const float Sky = 60;

    /// <summary>In meters from the glass.</summary>
    private static readonly float[] m_IntoRoom = [MapPane.Depth + 0.25f, 1.6f, 2.6f];
    private static readonly float[] m_BeyondEaves = [0.6f, 1.2f, 2];

    /// <summary>What belongs to a lamp of a room, or null if nothing hangs there. Then the light stays a point.</summary>
    /// <param name="bodies">Parts of the model that look like lamps.</param>
    public static ShiningArea? BodyOf(Vector3 lamp, IEnumerable<Aabb> bodies)
    {
        Aabb? best = null;
        float nearest = float.PositiveInfinity;
        foreach (Aabb body in bodies)
        {
            Vector3 way = lamp - Vector3.Clamp(lamp, body.Min, body.Max);
            float distance = way.Length();
            // A light above its lamp stands on the ground or on a table.
            if (new Vector2(way.X, way.Z).Length() < Beside && way.Y <= 0.01f && way.Y > -Above && distance < nearest)
            {
                (best, nearest) = (body, distance);
            }
        }

        if (best is not Aabb found)
        {
            return null;
        }

        Vector3 size = found.Max - found.Min, middle = (found.Min + found.Max) / 2;
        float least = MathF.Max(size.X, size.Z) < SmallBody ? SmallArea : Thinnest;
        return new ShiningArea(new Vector3(middle.X, found.Min.Y - BelowBody, middle.Z),
            new Vector3(MathF.Max(size.X, least) / 2, 0, 0), new Vector3(0, 0, MathF.Max(size.Z, least) / 2), -Vector3.UnitY);
    }

    /// <summary>All windows with the sky on one side and a room on the other. They shine into the room.</summary>
    public static List<ShiningArea> Windows(GameMap map)
    {
        List<ShiningArea> sheets = [];
        foreach (MapPane pane in map.Panes)
        {
            if (!map.IsOutside(pane.Center) && InwardOf(map, pane) is Vector3 inward)
            {
                sheets.Add(new ShiningArea(pane.Center, pane.Right, pane.Up, inward));
            }
        }

        return [.. Join(sheets).Where(window => MathF.Min(window.Width, window.Height) >= SmallestWindow)];
    }

    private static Vector3? InwardOf(GameMap map, MapPane pane)
    {
        if (!pane.IsClear)
        {
            // Painted glass in front of a wall, with nothing real behind it. Only its front is ever seen.
            return IsRoom(map, pane, pane.Normal) ? pane.Normal : null;
        }

        foreach (Vector3 way in new[] { pane.Normal, -pane.Normal })
        {
            if (IsRoom(map, pane, way) && m_BeyondEaves.Any(step => map.FirstHit(pane.Center - (way * step), Vector3.UnitY, Sky) is null))
            {
                return way;
            }
        }

        return null;
    }

    /// <summary>Whether there is a ceiling, not only right in front of the window as below an arcade.</summary>
    private static bool IsRoom(GameMap map, MapPane pane, Vector3 way) => m_IntoRoom.All(step =>
    {
        Vector3 place = pane.Center + (way * step);
        return map.IsFree(new Aabb(place, place)) && map.FirstHit(place, Vector3.UnitY, Ceiling) is not null;
    }) && map.IsFreeLine(pane.Center + (way * m_IntoRoom[0]), way * (m_IntoRoom[^1] - m_IntoRoom[0]));

    /// <summary>One area for all sheets of a window. Many small ones would cost much more and look the same.</summary>
    private static List<ShiningArea> Join(List<ShiningArea> sheets)
    {
        List<ShiningArea> result = [.. sheets];
        for (bool changed = true; changed;)
        {
            changed = false;
            for (int i = 0; i < result.Count; i++)
            {
                for (int k = result.Count - 1; k > i; k--)
                {
                    if (Together(result[i], result[k]) is ShiningArea both)
                    {
                        result[i] = both;
                        result.RemoveAt(k);
                        changed = true;
                    }
                }
            }
        }

        return result;
    }

    private static ShiningArea? Together(ShiningArea a, ShiningArea b)
    {
        Vector3 way = b.Center - a.Center;
        if (Vector3.Dot(a.Way, b.Way) < 0.99f || MathF.Abs(Vector3.Dot(way, a.Way)) > SamePlane || way.Length() > LargestWindow * 1.5f)
        {
            return null;
        }

        Vector3 right = Vector3.Normalize(a.Right), up = Vector3.Normalize(a.Up);
        (float x, float y) = (Vector3.Dot(way, right), Vector3.Dot(way, up));
        float wide = MathF.Abs(Vector3.Dot(b.Right, right)) + MathF.Abs(Vector3.Dot(b.Up, right)), high = MathF.Abs(Vector3.Dot(b.Right, up)) + MathF.Abs(Vector3.Dot(b.Up, up));
        (float halfWide, float halfHigh) = (a.Right.Length(), a.Up.Length());
        (float left, float end) = (MathF.Min(-halfWide, x - wide), MathF.Max(halfWide, x + wide));
        (float low, float top) = (MathF.Min(-halfHigh, y - high), MathF.Max(halfHigh, y + high));
        bool isNear = MathF.Abs(x) - halfWide - wide < Bar && MathF.Abs(y) - halfHigh - high < Bar;
        // Not across a corner: what both of them cover has to be most of the whole.
        bool isFilled = (halfWide * halfHigh) + (wide * high) > 0.55f * (end - left) * (top - low) / 4;
        return !isNear || !isFilled || end - left > LargestWindow || top - low > LargestWindow ? null
            : new ShiningArea(a.Center + (right * ((left + end) / 2)) + (up * ((low + top) / 2)), right * ((end - left) / 2), up * ((top - low) / 2), a.Way);
    }
}
