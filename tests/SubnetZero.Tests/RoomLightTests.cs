using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using SubnetZero.Core;

namespace SubnetZero.Tests;

/// <summary>Lamps and windows that shine with their whole area.</summary>
internal static class RoomLightTests
{
    /// <summary>A room 6 m wide with a roof. Its wall at x = 3 has an opening from 1 m to 2.5 m.</summary>
    private const string Room = """{ "boxes": [{ "center": [0, 3.5, 0], "size": [6, 1, 8], "material": "base:concrete" }, { "center": [3.1, 0.5, 0], "size": [0.2, 1, 8], "material": "base:concrete" }, { "center": [3.1, 2.75, 0], "size": [0.2, 0.5, 8], "material": "base:concrete" }, { "center": [0, -0.5, 0], "size": [60, 1, 60], "material": "base:concrete" }], "spawns": [{ "position": [0, 0, 0], "yaw": 0 }] }""";

    [Test]
    public static void ALampIsAsLargeAsItsBody()
    {
        Aabb tube = new(new Vector3(-0.75f, 2.8f, -0.09f), new Vector3(0.75f, 2.84f, 0.09f)), bulb = new(new Vector3(3.9f, 2.8f, -0.1f), new Vector3(4.1f, 2.9f, 0.1f));
        ShiningArea area = RoomLight.BodyOf(new Vector3(0, 2.4f, 0), [bulb, tube]) ?? throw new TestFailedException("no body found");
        Check.Near(area.Width, 1.5f, 0.001f, "length of the tube");
        Check.Near(area.Height, 0.18f, 0.001f, "width of the tube");
        Check.That(area.Way == -Vector3.UnitY && area.Center.Y < tube.Min.Y, "it shines down from below its body");
        Check.That(RoomLight.BodyOf(new Vector3(4, 2.5f, 0), [bulb, tube]) is { Width: > 0.3f }, "a bulb lights up its shade");
        Check.That(RoomLight.BodyOf(new Vector3(2, 2.4f, 0), [bulb, tube]) is null, "too far beside");
        Check.That(RoomLight.BodyOf(new Vector3(0, 1.2f, 0), [bulb, tube]) is null, "too far below");
        Check.That(RoomLight.BodyOf(new Vector3(0, 3.2f, 0), [bulb, tube]) is null, "a lamp that shines upwards");
    }

    [Test]
    public static void AWindowShinesIntoTheRoom()
    {
        // Two sheets with a bar between them, one far away from them, and one that stands in the open.
        MapPane Sheet(float x, float z) => new(new Vector3(x, 1.75f, z), new Vector3(0, 0, 0.5f), new Vector3(0, 0.7f, 0), IsClear: true);
        GameMap map = GameMap.Parse("room", Room).WithPanes(() => [Sheet(3.1f, 0), Sheet(3.1f, 1.05f), Sheet(3.1f, -2.5f), Sheet(8, 0)]);
        List<ShiningArea> windows = RoomLight.Windows(map);
        Check.That(windows.Count == 2, $"{windows.Count} windows");
        Check.That(windows.All(window => Vector3.Distance(window.Way, -Vector3.UnitX) < 0.001f), "into the room, not out of it");
        Check.Near(windows.Max(window => window.Width), 2.05f, 0.01f, "two sheets are one window");
        // Painted glass only shines to its front.
        MapPane painted = Sheet(3.1f, 0) with { IsClear = false }, turned = new(painted.Center, -painted.Right, painted.Up, IsClear: false);
        Check.That(RoomLight.Windows(GameMap.Parse("room", Room).WithPanes(() => [painted])).Count == 1, "painted glass in a room");
        Check.That(RoomLight.Windows(GameMap.Parse("room", Room).WithPanes(() => [turned])).Count == 0, "painted glass outside");
    }

    private static bool IsIn(RoomMirror room, Vector3 place) => Vector3.Clamp(place, room.Bounds.Min, room.Bounds.Max) == place;

    [Test]
    public static void RoomsAreFoundByTheirLamps()
    {
        foreach (GameMap map in TestMatch.BaseContent.Maps.Values.Where(map => map.Light.Indoors))
        {
            List<RoomMirror> rooms = RoomMirror.Find(map);
            Console.WriteLine($"    {map.Id}: {rooms.Count} rooms for {map.Light.Lamps.Count} lamps: {string.Join(", ", rooms.Select(room => room.Bounds.Max - room.Bounds.Min).Select(size => $"{size.X:0.0} x {size.Y:0.0} x {size.Z:0.0}"))}");
            Check.That(rooms.Count is > 2 and <= RoomMirror.Most, $"{map.Id}: {rooms.Count} rooms");
            Check.That(rooms.All(room => IsIn(room, room.Eye) && map.IsFree(new Aabb(room.Eye, room.Eye))), $"{map.Id}: a room is looked at from inside a wall");
            int seen = map.Light.Lamps.Count(lamp => rooms.Any(room => IsIn(room, new Vector3(lamp.Position[0], lamp.Position[1] - 0.5f, lamp.Position[2]))));
            Check.That(seen > map.Light.Lamps.Count * 0.7f, $"{map.Id}: only {seen} lamps are in a room");
        }
    }

    [Test]
    public static void TheMapsHaveRoomsWithDaylight()
    {
        int found = 0;
        foreach (GameMap map in TestMatch.BaseContent.Maps.Values.Where(map => map.Panes.Count > 0))
        {
            List<ShiningArea> windows = RoomLight.Windows(map);
            Console.WriteLine($"    {map.Id}: {map.Panes.Count(p => p.IsClear)} clear, {windows.Count} windows, {(windows.Count > 0 ? windows.Average(window => window.Width * window.Height) : 0):0.0} square meters");
            Check.That(windows.Count < 400, $"{map.Id}: {windows.Count} windows");
            Check.That(windows.All(window => map.IsFree(new Aabb(window.Center + window.Way, window.Center + window.Way)) || window.Width < 5), $"{map.Id}: a window that shines into a wall");
            found += windows.Count;
        }

        Check.That(found > 40, $"only {found} windows on all maps");
    }
}
