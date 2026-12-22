using System.Collections.Generic;
using System.Numerics;

namespace SubnetZero.Core;

public enum HitZone : byte
{
    None = 0,
    Body = 1,
    Head = 2,
}

/// <summary>Where a player stood at a certain moment.</summary>
public readonly record struct PlayerPose(ushort PlayerId, Vector3 Position, bool Crouching);

public readonly record struct ShotResult(Vector3 End, ushort PlayerId, HitZone Zone);

public static class HitTest
{
    private const float HeadHeight = 0.32f;
    private const float HeadHalfWidth = 0.17f;
    private const float BodyHalfWidth = 0.3f;

    /// <summary>Finds the first thing a shot touches: a wall or a player.</summary>
    public static ShotResult Trace(GameMap map, Vector3 origin, Vector3 direction, float range, IEnumerable<PlayerPose> targets)
    {
        float nearest = map.RaycastDistance(origin, direction, range);
        ushort hitPlayer = 0;
        HitZone zone = HitZone.None;
        foreach (PlayerPose target in targets)
        {
            float height = target.Crouching ? PlayerState.CrouchingHeight : PlayerState.StandingHeight;
            Aabb head = Box(target.Position, HeadHalfWidth, height - HeadHeight, height);
            Aabb body = Box(target.Position, BodyHalfWidth, 0f, height - HeadHeight);
            // The head is tested first so it wins when both start at the same distance.
            if (head.Raycast(origin, direction, nearest) is float headDistance && headDistance < nearest)
            {
                (nearest, hitPlayer, zone) = (headDistance, target.PlayerId, HitZone.Head);
            }

            if (body.Raycast(origin, direction, nearest) is float bodyDistance && bodyDistance < nearest)
            {
                (nearest, hitPlayer, zone) = (bodyDistance, target.PlayerId, HitZone.Body);
            }
        }

        return new ShotResult(origin + (direction * nearest), hitPlayer, zone);
    }

    private static Aabb Box(Vector3 feet, float halfWidth, float bottom, float top) => new(
        feet + new Vector3(-halfWidth, bottom, -halfWidth),
        feet + new Vector3(halfWidth, top, halfWidth));
}
