using System;
using System.Numerics;

namespace SubnetZero.Core;

/// <summary>How strongly explosions push large things. Far more than real ones do, so that one sees it.</summary>
public static class ThingBlast
{
    /// <summary>Newton seconds of an explosion with 100 points of damage on one square meter right next to it.</summary>
    private const float Strength = 310;
    private const float Lift = 0.45f;
    private const float Fastest = 8.5f, FastestVehicle = 5.8f, FastestFence = 5.5f, FastestSpin = 7, NearSpeed = 4.4f;

    /// <summary>A weaker push does not even let it tremble.</summary>
    private const float LeastSpeed = 0.35f;

    /// <summary>The place on a thing that an explosion hits first.</summary>
    public static Vector3 NearestPoint(MapThing thing, in ThingPose pose, Vector3 origin) =>
        thing.Place(pose, Vector3.Clamp(thing.Back(pose, origin), thing.Bounds.Min, thing.Bounds.Max));

    /// <summary>1 right beside it and 0 where it does not reach.</summary>
    public static float ShareAt(float distance, float radius) => Math.Clamp((1 - (distance / radius)) * 1.25f, 0, 1);

    /// <summary>Null if it stays where it is.</summary>
    public static ThingPush? On(MapThing thing, in ThingPose pose, int index, Vector3 origin, float radius, int damage)
    {
        Vector3 near = NearestPoint(thing, pose, origin);
        float share = ShareAt(Vector3.Distance(near, origin), radius);
        Vector3 middle = thing.Place(pose, (thing.Bounds.Min + thing.Bounds.Max) / 2), way = middle - origin;
        if (share <= 0 || way.LengthSquared() < 1e-4f)
        {
            return null;
        }

        way = Vector3.Normalize(way);
        Vector3 local = Vector3.Abs(Vector3.Transform(way, Quaternion.Conjugate(pose.Turn))), size = thing.Size;
        float area = (local.X * size.Y * size.Z) + (local.Y * size.X * size.Z) + (local.Z * size.X * size.Y);
        // Wire and cloth let some of it through, the canopy of a parasol catches it. A car would hardly slide.
        area *= thing.Kind switch { ThingKind.Fence => 0.22f, ThingKind.Parasol => 0.12f, ThingKind.Vehicle => 1.9f, _ => 1 };
        Vector3 push = Vector3.Normalize(way + new Vector3(0, Lift, 0)) * (Strength * area * share * share * damage / 100);
        // Between the side that it hits and the middle, so that it lifts that side.
        Vector3 place = Vector3.Lerp(near, middle, 0.35f);
        place.Y = MathF.Max(place.Y, middle.Y + (size.Y * (thing.Kind is ThingKind.Fence or ThingKind.Parasol ? 0.3f : 0.12f)));
        (Vector3 velocity, Vector3 spin) = Tumble.Push(thing.Shape, pose.Turn, place - pose.Center, push);
        // On its narrow side it would only tremble. Right beside an explosion everything is seen to move.
        float least = thing.Kind is ThingKind.Crate or ThingKind.Vehicle or ThingKind.Foot ? NearSpeed * share * share * MathF.Min(1, damage / 100f) : 0, speed = velocity.Length();
        if (speed > 1e-3f && speed < least)
        {
            (velocity, spin) = (velocity * (least / speed), spin * MathF.Min(3, least / speed));
        }

        return velocity.Length() < LeastSpeed ? null : new ThingPush(index, Shorten(velocity, thing.Kind switch { ThingKind.Vehicle => FastestVehicle, ThingKind.Fence => FastestFence, _ => Fastest }), Shorten(spin, FastestSpin));
    }

    private static Vector3 Shorten(Vector3 way, float most) => way.LengthSquared() > most * most ? Vector3.Normalize(way) * most : way;
}
