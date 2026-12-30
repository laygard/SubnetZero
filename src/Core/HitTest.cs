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

    /// <summary>No part of the body: the air ran out below the surface.</summary>
    Drowned = 5,
}

/// <summary>Where a player stood at a certain moment.</summary>
/// <param name="Size">Size of a disguise that replaces the body, or zero.</param>
/// <param name="Scale">1 for the usual size of a body.</param>
public readonly record struct PlayerPose(ushort PlayerId, Vector3 Position, bool Crouching, Vector3 Size = default, float Scale = 1, ShieldPose Shield = default);

/// <param name="Damage">Damage before any protection, 0 if neither a player nor a shield was hit.</param>
/// <param name="ShieldOf">Whose shield has stopped the bullet. Then nobody was hit.</param>
/// <param name="ShieldPoint">Where on the shield, from its middle to the right and up as its owner sees it.</param>
public readonly record struct TraceResult(Vector3 End, ushort PlayerId, HitZone Zone, float Damage, ushort ShieldOf = 0, Vector2 ShieldPoint = default);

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

    /// <summary>Share of the damage that is left after one meter of water.</summary>
    private const float KeptPerMeterOfWater = 0.55f;

    /// <summary>A bullet stops after so many meters of water.</summary>
    private const float WaterReach = 6;

    /// <summary>Meters of the first part of a way that lie below the surface.</summary>
    private static float MetersInWater(Vector3 origin, Vector3 direction, float distance, float water)
    {
        float end = origin.Y + (direction.Y * distance);
        float low = MathF.Min(origin.Y, end), high = MathF.Max(origin.Y, end);
        return low >= water ? 0 : high <= water ? distance : distance * (water - low) / (high - low);
    }

    /// <summary>Follows one bullet or pellet through thin cover until it hits a player or stops.</summary>
    public static TraceResult Trace(GameMap map, Vector3 origin, Vector3 direction, Weapon weapon, IReadOnlyList<PlayerPose> targets, float water = float.NegativeInfinity)
    {
        float wet = MetersInWater(origin, direction, weapon.Range, water);
        if (wet > WaterReach)
        {
            float dry = origin.Y > water ? (origin.Y - water) / -direction.Y : 0;
            // From below it leaves the water again and could fly on, but not after such a long way.
            weapon = weapon with { Range = dry + WaterReach };
        }

        float Kept(float distance) => wet > 0 ? MathF.Pow(KeptPerMeterOfWater, MetersInWater(origin, direction, distance, water)) : 1;
        float penetrationLeft = weapon.PenetrationMeters;
        float start = 0;
        while (true)
        {
            (float wall, float thickness, float density) = NextWall(map, origin, direction, start, weapon.Range);
            if (FindShield(origin, direction, start, wall, targets) is (PlayerPose carrier, float plate, Vector2 point)
                && FindPlayer(origin, direction, start, plate, targets) is null)
            {
                float left = weapon.Damage * MathF.Pow(weapon.DamageKeptPer25m, plate / 25f) * Kept(plate);
                return new TraceResult(origin + (direction * plate), 0, HitZone.None, left, carrier.PlayerId, point);
            }

            if (FindPlayer(origin, direction, start, wall, targets) is (PlayerPose player, HitZone zone, float distance))
            {
                float used = weapon.PenetrationMeters > 0 ? 1 - (penetrationLeft / weapon.PenetrationMeters) : 0;
                float damage = weapon.Damage * MathF.Pow(weapon.DamageKeptPer25m, distance / 25f)
                    * (1 - (used * WorstPenetrationLoss)) * Multiplier(zone, weapon) * Kept(distance);
                return new TraceResult(origin + (direction * distance), player.PlayerId, zone, damage);
            }

            if (wall >= weapon.Range || thickness * density > penetrationLeft)
            {
                return new TraceResult(origin + (direction * MathF.Min(wall, weapon.Range)), 0, HitZone.None, 0);
            }

            penetrationLeft -= thickness * density;
            start = wall + thickness + 0.001f;
        }
    }

    /// <summary>First wall, shield or player in one direction, without any weapon. A shield is something solid, not its owner.</summary>
    public static (float Distance, ushort PlayerId) Raycast(
        GameMap map, Vector3 origin, Vector3 direction, float range, IReadOnlyList<PlayerPose> targets)
    {
        (float wall, _, _) = NextWall(map, origin, direction, 0, range);
        wall = FindShield(origin, direction, 0, wall, targets) is (_, float plate, _) ? plate : wall;
        return FindPlayer(origin, direction, 0, wall, targets) is (PlayerPose player, _, float distance)
            ? (distance, player.PlayerId) : (MathF.Min(wall, range), (ushort)0);
    }

    /// <summary>Whether the own shield stands between a player and a point, for example the middle of an explosion.</summary>
    public static bool IsBehindShield(in PlayerPose target, Vector3 from)
    {
        float height = target.Crouching ? PlayerState.CrouchingHeight : PlayerState.StandingHeight;
        Vector3 way = target.Position + new Vector3(0, height * 0.6f * target.Scale, 0) - from;
        float distance = way.Length();
        return distance > 0.01f
            && ShieldPlace.Intersect(target.Shield, target.Position, target.Crouching, target.Scale, from, way / distance) is (float near, _) && near < distance;
    }

    private static (PlayerPose Carrier, float Distance, Vector2 Point)? FindShield(
        Vector3 origin, Vector3 direction, float from, float to, IReadOnlyList<PlayerPose> targets)
    {
        (PlayerPose, float, Vector2)? result = null;
        foreach (PlayerPose target in targets)
        {
            if (target.Size == Vector3.Zero
                && ShieldPlace.Intersect(target.Shield, target.Position, target.Crouching, target.Scale, origin, direction) is (float near, Vector2 point) && near >= from && near < to)
            {
                to = near;
                result = (target, near, point);
            }
        }

        return result;
    }

    private static float Multiplier(HitZone zone, Weapon weapon) => zone switch
    {
        HitZone.Head => weapon.HeadMultiplier,
        HitZone.Stomach => StomachMultiplier,
        HitZone.Legs => LegsMultiplier,
        _ => 1,
    };

    private static (float Distance, float Thickness, float Density) NextWall(GameMap map, Vector3 origin, Vector3 direction, float from, float range)
    {
        float nearest = range;
        float thickness = float.MaxValue;
        float density = 1;
        foreach (MapBox box in map.Boxes)
        {
            if (box.Bounds.Intersect(origin, direction) is not (float near, float far) || far <= from)
            {
                continue;
            }

            float shell = box.Shell;
            if (shell > 0)
            {
                // Only the two sides count, there is air between them. Whoever is past the first one meets the second one next.
                (near, far) = near + shell > from ? (near, MathF.Min(near + shell, far)) : (MathF.Max(far - shell, near + shell), far);
            }

            if (far > from && MathF.Max(near, from) < nearest)
            {
                nearest = MathF.Max(near, from);
                thickness = box.Build == BoxBuild.Block ? float.MaxValue : far - nearest;
                density = box.Density;
            }
        }

        return (nearest, thickness, density);
    }

    private static (PlayerPose Player, HitZone Zone, float Distance)? FindPlayer(
        Vector3 origin, Vector3 direction, float from, float to, IReadOnlyList<PlayerPose> targets)
    {
        (PlayerPose, HitZone, float)? result = null;
        foreach (PlayerPose target in targets)
        {
            if (target.Size != Vector3.Zero)
            {
                // An object has no head. It may be turned, so its longer side counts for both directions.
                Test(HitZone.Chest, MathF.Max(target.Size.X, target.Size.Z) / 2, 0, target.Size.Y);
                continue;
            }

            float height = (target.Crouching ? PlayerState.CrouchingHeight : PlayerState.StandingHeight) * target.Scale;
            float neck = height - (HeadHeight * target.Scale);
            // The head comes first, so it wins if a bullet enters two zones at the same distance.
            Test(HitZone.Head, HeadHalfWidth * target.Scale, neck, height);
            Test(HitZone.Chest, BodyHalfWidth * target.Scale, neck * StomachShare, neck);
            Test(HitZone.Stomach, BodyHalfWidth * target.Scale, neck * LegsShare, neck * StomachShare);
            Test(HitZone.Legs, BodyHalfWidth * target.Scale, 0, neck * LegsShare);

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
