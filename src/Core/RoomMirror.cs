using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace SubnetZero.Core;

/// <summary>A room as smooth surfaces in it mirror it.</summary>
/// <param name="Bounds">From wall to wall and from the floor to the ceiling.</param>
/// <param name="Eye">Free place inside from where the room is looked at once.</param>
public sealed record RoomMirror(Aabb Bounds, Vector3 Eye)
{
    /// <summary>More would only cost memory of the graphics card. The largest rooms come first.</summary>
    public const int Most = 24;

    private const float Reach = 16;
    private const float Tallest = 12;

    /// <summary>What is smaller is a niche or a duct.</summary>
    private const float Narrowest = 1.2f;

    /// <summary>In meters below a lamp. Most furniture is lower.</summary>
    private static readonly float[] m_Heights = [0.4f, 1];
    private static readonly float[] m_Beside = [-0.6f, 0, 0.6f];

    /// <summary>
    /// Finds rooms by their lamps, so maps from mods need nothing new. The walls are where most of a few looks to each side end.
    /// One look alone could go through a door or end at a locker.
    /// </summary>
    public static List<RoomMirror> Find(GameMap map)
    {
        List<RoomMirror> rooms = [];
        foreach (RoomMirror room in map.Light.Lamps.Select(lamp => Around(map, new Vector3(lamp.Position[0], lamp.Position[1], lamp.Position[2]))).OfType<RoomMirror>().OrderByDescending(room => Volume(room.Bounds)))
        {
            // Several lamps in one room see nearly the same walls.
            if (rooms.Count < Most && rooms.All(other => Shared(room.Bounds, other.Bounds) < 0.6f * Volume(room.Bounds)))
            {
                rooms.Add(room);
            }
        }

        return rooms;
    }

    private static RoomMirror? Around(GameMap map, Vector3 lamp)
    {
        if (map.FirstHit(lamp - (Vector3.UnitY * 0.1f), Vector3.UnitY, Tallest) is not (float above, _))
        {
            return null;
        }

        float below = Middle(m_Beside.SelectMany(x => m_Beside.Select(z => Look(map, lamp + new Vector3(x, -0.3f, z), -Vector3.UnitY, Tallest))));
        float Side(Vector3 way)
        {
            Vector3 beside = new(way.Z, 0, way.X);
            return Middle(m_Heights.SelectMany(height => m_Beside.Select(step => Look(map, lamp + (beside * step) - (Vector3.UnitY * height), way, Reach))));
        }

        var bounds = new Aabb(
            lamp - new Vector3(Side(-Vector3.UnitX), below + 0.3f, Side(-Vector3.UnitZ)),
            lamp + new Vector3(Side(Vector3.UnitX), above - 0.1f, Side(Vector3.UnitZ)));
        Vector3 size = bounds.Max - bounds.Min, middle = (bounds.Min + bounds.Max) / 2;
        if (MathF.Min(size.X, MathF.Min(size.Y, size.Z)) < Narrowest)
        {
            return null;
        }

        // From the middle one sees most. If something stands there, from right below the lamp.
        Vector3 room = new(0.25f);
        Vector3[] places = [middle, middle with { Y = lamp.Y - m_Heights[1] }, middle with { Y = lamp.Y - m_Heights[0] }, lamp - (Vector3.UnitY * m_Heights[1]), lamp - (Vector3.UnitY * m_Heights[0])];
        return places.Where(place => map.IsFree(new Aabb(place - room, place + room))).Select(place => new RoomMirror(bounds, place)).FirstOrDefault();
    }

    private static float Look(GameMap map, Vector3 from, Vector3 way, float range) => map.FirstHit(from, way, range) is (float distance, _) ? MathF.Max(0, distance) : range;

    private static float Middle(IEnumerable<float> distances)
    {
        float[] sorted = [.. distances.Order()];
        return sorted[sorted.Length / 2];
    }

    private static float Volume(in Aabb box) => (box.Max.X - box.Min.X) * (box.Max.Y - box.Min.Y) * (box.Max.Z - box.Min.Z);

    private static float Shared(in Aabb a, in Aabb b)
    {
        Vector3 size = Vector3.Min(a.Max, b.Max) - Vector3.Max(a.Min, b.Min);
        return MathF.Min(size.X, MathF.Min(size.Y, size.Z)) <= 0 ? 0 : size.X * size.Y * size.Z;
    }
}
