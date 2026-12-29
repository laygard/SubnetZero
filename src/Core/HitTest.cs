using System;
using System.Collections.Generic;
using System.Numerics;

namespace SubnetZero.Core;

public enum HitZone : byte
{
    None = 0,
    Legs = 1,
    Stomach = 2,
    Chest = 3,
    Head = 4,

    /// <summary>Stopped by a shield. Nobody is hurt.</summary>
    Shield = 5,
}

/// <summary>Where a player stood at a certain moment.</summary>
/// <param name="Size">Size of a disguise that replaces the body, or zero.</param>
/// <param name="Yaw">Only needed for the shield.</param>
public readonly record struct PlayerPose(ushort PlayerId, Vector3 Position, bool Crouching, Vector3 Size = default, float Yaw = 0, ShieldCover Shield = default);

/// <param name="Damage">Damage before any protection, 0 if nobody was hit.</param>
public readonly record struct TraceResult(Vector3 End, ushort PlayerId, HitZone Zone, float Damage);

public static class HitTest
{
    private const float HeadHeight = 0.32f;
    private const float HeadHalfWidth = 0.17f;
    private const float BodyHalfWidth = 0.3f;
    private const float LegsShare = 0.42f;
    private const float StomachShare = 0.62f;
    private const float StomachMultiplier = 1.25f;
    private const float LegsMultiplier = 0.75f;

    /// <summary>Loss when the full penetration of a weapon is used up.</summary>
    private const float WorstPenetrationLoss = 0.7f;

    /// <summary>Follows one bullet or pellet through thin cover until it hits a player or stops.</summary>
    public static TraceResult Trace(GameMap map, Vector3 origin, Vector3 direction, Weapon weapon, IReadOnlyList<PlayerPose> targets)
    {
        float penetrationLeft = weapon.PenetrationMeters;
        float start = 0;
        while (true)
        {
            (float wall, float thickness) = NextWall(map, origin, direction, start, weapon.Range);
            if (FindPlayer(origin, direction, start, wall, targets) is (PlayerPose player, HitZone zone, float distance))
            {
                float used = weapon.PenetrationMeters > 0 ? 1 - (penetrationLeft / weapon.PenetrationMeters) : 0;
                float damage = weapon.Damage * MathF.Pow(weapon.DamageKeptPer25m, distance / 25f)
                    * (1 - (used * WorstPenetrationLoss)) * Multiplier(zone, weapon);
                return new TraceResult(origin + (direction * distance), player.PlayerId, zone, damage);
            }

            if (wall >= weapon.Range || thickness > penetrationLeft)
            {
                return new TraceResult(origin + (direction * MathF.Min(wall, weapon.Range)), 0, HitZone.None, 0);
            }

            penetrationLeft -= thickness;
            start = wall + thickness + 0.001f;
        }
    }

    /// <summary>First wall or player in one direction, without any weapon.</summary>
    public static (float Distance, ushort PlayerId) Raycast(
        GameMap map, Vector3 origin, Vector3 direction, float range, IReadOnlyList<PlayerPose> targets)
    {
        (float wall, _) = NextWall(map, origin, direction, 0, range);
        return FindPlayer(origin, direction, 0, wall, targets) is (PlayerPose player, _, float distance)
            ? (distance, player.PlayerId) : (MathF.Min(wall, range), (ushort)0);
    }

    private static float Multiplier(HitZone zone, Weapon weapon) => zone switch
    {
        HitZone.Head => weapon.HeadMultiplier,
        HitZone.Stomach => StomachMultiplier,
        HitZone.Legs => LegsMultiplier,
        _ => 1,
    };

    private static (float Distance, float Thickness) NextWall(GameMap map, Vector3 origin, Vector3 direction, float from, float range)
    {
        float nearest = range;
        float thickness = float.MaxValue;
        foreach (MapBox box in map.Boxes)
        {
            if (box.Bounds.Intersect(origin, direction) is (float near, float far) && far > from && MathF.Max(near, from) < nearest)
            {
                nearest = MathF.Max(near, from);
                thickness = far - nearest;
            }
        }

        return (nearest, thickness);
    }

    private static (PlayerPose Player, HitZone Zone, float Distance)? FindPlayer(
        Vector3 origin, Vector3 direction, float from, float to, IReadOnlyList<PlayerPose> targets)
    {
        (PlayerPose, HitZone, float)? result = null;
        foreach (PlayerPose target in targets)
        {
            if (target.Shield.Intersect(target.Position, target.Yaw, origin, direction) is float plate && plate >= from && plate < to)
            {
                to = plate;
                result = (target, HitZone.Shield, to);
            }

            if (target.Size != Vector3.Zero)
            {
                // An object has no head. It may be turned, so its longer side counts for both directions.
                Test(HitZone.Chest, MathF.Max(target.Size.X, target.Size.Z) / 2, 0, target.Size.Y);
                continue;
            }

            float height = target.Crouching ? PlayerState.CrouchingHeight : PlayerState.StandingHeight;
            float neck = height - HeadHeight;
            // The head comes first, so it wins if a bullet enters two zones at the same distance.
            Test(HitZone.Head, HeadHalfWidth, neck, height);
            Test(HitZone.Chest, BodyHalfWidth, neck * StomachShare, neck);
            Test(HitZone.Stomach, BodyHalfWidth, neck * LegsShare, neck * StomachShare);
            Test(HitZone.Legs, BodyHalfWidth, 0, neck * LegsShare);

            void Test(HitZone zone, float halfWidth, float bottom, float top)
            {
                var box = new Aabb(
                    target.Position + new Vector3(-halfWidth, bottom, -halfWidth),
                    target.Position + new Vector3(halfWidth, top, halfWidth));
                if (box.Intersect(origin, direction) is (float near, float far) && far >= from && MathF.Max(near, from) < to)
                {
                    to = MathF.Max(near, from);
                    result = (target, zone, to);
                }
            }
        }

        return result;
    }
}
