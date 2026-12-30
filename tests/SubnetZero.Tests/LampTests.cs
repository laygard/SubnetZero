using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using SubnetZero.Core;

namespace SubnetZero.Tests;

/// <summary>Shadows of lamps in rooms are expensive, so only few lamps may have some.</summary>
internal static class LampTests
{
    private static readonly GameMap m_Room = GameMap.Parse("room", """{ "boxes": [{ "center": [0, 2, 0], "size": [20, 4, 2], "material": "base:concrete" }, { "center": [0, 4.5, 0], "size": [20, 1, 100], "material": "base:concrete" }], "spawns": [{ "position": [0, 0, 5], "yaw": 0 }] }""");

    [Test]
    public static void OnlyTheNearestLampsHaveShadows()
    {
        Vector3[] lamps = [new(0, 3, 9), new(3, 3, 5), new(0, 3, 6), new(0, 3, 40)];
        Check.That(LampChoice.Near(m_Room, lamps, new Vector3(0, 1.7f, 5), [], 2).SequenceEqual([2, 1]), "the two nearest ones, the nearest first");
        Check.That(LampChoice.Near(m_Room, lamps, new Vector3(0, 1.7f, 5), [], 9).Count == 3, "never one that is far away");
        Check.That(LampChoice.Near(m_Room, lamps, new Vector3(0, 1.7f, 5), [], 0).Count == 0, "none at all");
    }

    [Test]
    public static void LampsBehindAWallComeLast()
    {
        Vector3[] lamps = [new(0, 3, -3), new(0, 3, 9.5f)];
        Check.That(LampChoice.Near(m_Room, lamps, new Vector3(0, 1.7f, 2), [], 1).SequenceEqual([1]), "the one in the same room, although it is farther away");
        Check.That(LampChoice.Near(m_Room, [lamps[0]], new Vector3(0, 1.7f, 2), [], 1).Count == 0, "none behind a wall");
    }

    [Test]
    public static void OutsideOnlyLampsRightBehindTheDoorCount()
    {
        Vector3[] lamps = [new(9, 3, 5)];
        Check.That(LampChoice.Near(m_Room, lamps, new Vector3(12, 1.7f, 5), [], 3).Count == 1, "right in front of the room");
        Check.That(LampChoice.Near(m_Room, lamps, new Vector3(18, 1.7f, 5), [], 3).Count == 0, "further away outside");
        Check.That(LampChoice.Near(m_Room, lamps, new Vector3(1, 1.7f, 5), [], 3).Count == 1, "as far away, but inside");
    }

    [Test]
    public static void ShadowsDoNotJumpBetweenTwoLamps()
    {
        Vector3[] lamps = [new(-3, 3, 5), new(3, 3, 5)];
        Check.That(LampChoice.Near(m_Room, lamps, new Vector3(0.3f, 1.7f, 5), [0], 1).SequenceEqual([0]), "the old one is kept");
        Check.That(LampChoice.Near(m_Room, lamps, new Vector3(2.4f, 1.7f, 5), [0], 1).SequenceEqual([1]), "until the other one is clearly nearer");
    }

    [Test]
    public static void ShadowsStayForAMoment()
    {
        Vector3[] lamps = [new(-3, 3, 5), new(3, 3, 5)];
        Check.That(LampChoice.Near(m_Room, lamps, new Vector3(2.8f, 1.7f, 5), [0], 1, _ => true).SequenceEqual([0]), "a new one stays, even if another one is nearer now");
        Check.That(LampChoice.Near(m_Room, lamps, new Vector3(2.8f, 1.7f, 5), [0], 1, _ => false).SequenceEqual([1]), "but not forever");
        Check.That(LampChoice.Near(m_Room, lamps, new Vector3(2.8f, 1.7f, 45), [0], 1, _ => true).Count == 0, "and not after a jump to another place");
    }

    [Test]
    public static void EveryRoomWithALampGetsShadows()
    {
        foreach (GameMap map in TestMatch.BaseContent.Maps.Values.Where(map => map.Light.Lamps.Count > 0))
        {
            Vector3[] lamps = [.. map.Light.Lamps.Select(lamp => new Vector3(lamp.Position[0], lamp.Position[1], lamp.Position[2]))];
            foreach (Vector3 lamp in lamps)
            {
                // Somebody who stands below it
                float down = Math.Min(map.FirstHit(lamp - new Vector3(0, 0.6f, 0), -Vector3.UnitY, 8)?.Distance ?? 2, 8);
                Vector3 eye = lamp - new Vector3(0, Math.Max(0.6f, down + 0.6f - 1.65f), 0);
                List<int> near = LampChoice.Near(map, lamps, eye, [], 3);
                Check.That(near.Count is > 0 and <= 3 && near.Any(index => Vector3.Distance(lamps[index], lamp) < 5), $"{map.Id}: {lamp}");
            }
        }
    }
}
