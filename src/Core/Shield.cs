using System;
using System.Collections.Generic;
using System.Numerics;

namespace SubnetZero.Core;

/// <summary>
/// For a "weapon" that is carried on the arm and stops bullets. It takes the place of the primary weapon, so there is no other one for both
/// hands besides it, and pistol, knife and grenades are used past it. All lengths in meters.
/// </summary>
public sealed record ShieldInfo
{
    public float Width { get; init; } = 0.6f;
    public float Height { get; init; } = 1.2f;
    public float Thickness { get; init; } = 0.04f;

    public float WindowWidth { get; init; } = 0.4f;
    public float WindowHeight { get; init; } = 0.24f;

    /// <summary>From the upper edge of the shield to the middle of the window.</summary>
    public float WindowBelowTop { get; init; } = 0.23f;

    /// <summary>Damage until the glass is so full of cracks that hardly anything can be seen through it. It never breaks out.</summary>
    public int WindowHealth { get; init; } = 260;

    /// <summary>References to pictures of the cracked glass, from few to many cracks. They are put on the part "glass" of the model.</summary>
    public IReadOnlyList<string> Cracks { get; init; } = [];

    /// <summary>From the eyes to the shield while it is raised.</summary>
    public float Distance { get; init; } = 0.42f;

    /// <summary>How far it is to the left of the eyes while it is raised.</summary>
    public float Left { get; init; } = 0.1f;

    /// <summary>Lowered it hangs at the left side of the body: how far away from its middle, how high above the ground, and turned by how many degrees.</summary>
    public float LoweredLeft { get; init; } = 0.4f;
    public float LoweredAbove { get; init; } = 0.12f;
    public float LoweredTurn { get; init; } = 70;

    public float RaiseSeconds { get; init; } = 0.35f;

    /// <summary>Share of the normal speed, together with that of what is in the other hand.</summary>
    public float RaisedSpeed { get; init; } = 0.72f;
    public float LoweredSpeed { get; init; } = 0.9f;

    /// <summary>While the weapon beside it is reloaded. The shield hangs at the side meanwhile, because that needs both hands.</summary>
    public float ReloadSpeed { get; init; } = 0.55f;

    /// <summary>Shooting with one hand past a shield is less accurate.</summary>
    public float RaisedSpread { get; init; } = 1.4f;

    /// <summary>Share of the damage of an explosion that comes through from the front.</summary>
    public float BlastShare { get; init; } = 0.35f;

    /// <summary>How fast somebody is pushed away by a blow with the shield, in meters per second.</summary>
    public float Push { get; init; } = 6;

    internal bool IsValid => this is
    {
        Width: > 0.05f and <= 3, Height: > 0.05f and <= 3, Thickness: > 0 and <= 0.5f, WindowWidth: >= 0, WindowHeight: >= 0, WindowBelowTop: >= 0,
        WindowHealth: >= 1 and <= short.MaxValue, Distance: >= 0.1f and <= 2, Left: >= -1 and <= 1, LoweredLeft: >= -2 and <= 2, LoweredAbove: >= 0 and <= 2,
        LoweredTurn: >= -180 and <= 180, RaiseSeconds: >= 0 and <= 5, RaisedSpeed: > 0 and <= 2, LoweredSpeed: > 0 and <= 2, ReloadSpeed: > 0 and <= 2, RaisedSpread: >= 1 and <= 10,
        BlastShare: >= 0 and <= 1, Push: >= 0 and <= 30,
    };

    /// <summary>Whether a point of the front is on the glass.</summary>
    /// <param name="point">From the middle of the shield to the right and up, as its owner sees it.</param>
    public bool IsWindow(Vector2 point) =>
        MathF.Abs(point.X) <= WindowWidth / 2 && MathF.Abs(point.Y - ((Height / 2) - WindowBelowTop)) <= WindowHeight / 2;
}

/// <summary>The shield of a player at one moment. The default value is none.</summary>
/// <param name="Raised">0 while it hangs at the side, 1 in front of the body.</param>
public readonly record struct ShieldPose(ShieldInfo? Info, float Yaw, float Pitch, float Raised);

/// <summary>
/// Where a shield is. Hits, the figures of the others and the own view all use this, so a bullet stops exactly where the shield can be seen.
/// </summary>
/// <param name="Right">As its owner sees it.</param>
/// <param name="Forward">Away from the owner.</param>
public readonly record struct ShieldPlace(Vector3 Center, Vector3 Right, Vector3 Up, Vector3 Forward)
{
    /// <summary>The shield follows the view up and down only in part, otherwise it would leave the legs or the head open.</summary>
    private const float PitchShare = 0.45f;
    private const float MostPitch = 0.45f;

    /// <summary>Leaves a gap above the eyes.</summary>
    private const float AboveEyes = 0.16f;

    public static ShieldPlace Of(ShieldInfo info, Vector3 feet, bool crouching, float yaw, float pitch, float raised)
    {
        float height = crouching ? PlayerState.CrouchingHeight : PlayerState.StandingHeight;
        float eye = height - PlayerState.EyeBelowTop;
        float share = raised * raised * (3 - (2 * raised));
        float turned = yaw + ((1 - share) * info.LoweredTurn * MathF.PI / 180);
        float tilt = Math.Clamp(pitch * PitchShare, -MostPitch, MostPitch) * share;

        Vector3 up = PlayerState.DirectionFromAngles(turned, tilt + (MathF.PI / 2));
        Vector3 forward = PlayerState.DirectionFromAngles(turned, tilt);
        Vector3 right = Vector3.Cross(forward, up);

        // Raised it turns around the eyes, so the window stays where one looks through.
        Vector3 viewRight = PlayerState.DirectionFromAngles(yaw - (MathF.PI / 2), 0);
        Vector3 raisedCenter = feet + new Vector3(0, eye, 0) + (PlayerState.DirectionFromAngles(yaw, tilt) * info.Distance)
            - (viewRight * info.Left) + (up * (AboveEyes - (info.Height / 2)));
        Vector3 loweredCenter = feet + new Vector3(0, info.LoweredAbove + (info.Height / 2), 0) - (viewRight * info.LoweredLeft);
        return new ShieldPlace(Vector3.Lerp(loweredCenter, raisedCenter, share), right, up, forward);
    }

    public static ShieldPlace Of(in ShieldPose pose, Vector3 feet, bool crouching) => Of(pose.Info!, feet, crouching, pose.Yaw, pose.Pitch, pose.Raised);

    /// <summary>Where a line enters the shield of somebody of any size, or null. Everything grows from the feet, like the figure. The direction has the length 1.</summary>
    /// <param name="scale">Size of its owner.</param>
    public static (float Distance, Vector2 Point)? Intersect(in ShieldPose pose, Vector3 feet, bool crouching, float scale, Vector3 origin, Vector3 direction)
    {
        if (pose.Info is not ShieldInfo info || scale <= 0)
        {
            return null;
        }

        return Of(pose, default, crouching).Intersect(info, (origin - feet) / scale, direction) is (float near, Vector2 point) ? (near * scale, point) : null;
    }

    /// <summary>Where a line enters the shield, or null. Which side it comes from does not matter.</summary>
    /// <param name="Point">From the middle to the right and up.</param>
    public (float Distance, Vector2 Point)? Intersect(ShieldInfo info, Vector3 origin, Vector3 direction)
    {
        Vector3 from = Local(origin - Center);
        Vector3 way = Local(direction);
        var half = new Vector3(info.Width / 2, info.Height / 2, info.Thickness / 2);
        if (new Aabb(-half, half).Intersect(from, way) is not (float near, float far) || far < 0 || near < 0)
        {
            return null;
        }

        Vector3 point = from + (way * near);
        return (near, new Vector2(point.X, point.Y));
    }

    private Vector3 Local(Vector3 value) => new(Vector3.Dot(value, Right), Vector3.Dot(value, Up), Vector3.Dot(value, Forward));
}

/// <summary>What the player does with the shield. Part of the prediction like the weapons.</summary>
public static class ShieldHandling
{
    /// <summary>Steps of the cracks in the glass. 0 is whole.</summary>
    public const int MostCracks = 3;

    /// <summary>Null without a shield.</summary>
    public static ShieldInfo? Of(in PlayerState state, WeaponCatalog weapons) => state.Primary.IsEmpty ? null : weapons[state.Primary.Weapon].Shield;

    public static ShieldPose PoseOf(in PlayerState state, WeaponCatalog weapons) =>
        Of(state, weapons) is ShieldInfo info ? new ShieldPose(info, state.Yaw, state.Pitch, state.ShieldRaised) : default;

    /// <summary>For the reserve in the slot of the shield, which is what the glass still endures.</summary>
    public static byte CracksOf(ShieldInfo info, short windowLeft) =>
        (byte)Math.Clamp((int)MathF.Ceiling((1 - (windowLeft / (float)info.WindowHealth)) * MostCracks), 0, MostCracks);

    /// <summary>Whether a weapon can be used while the other arm carries a shield.</summary>
    public static bool FitsBeside(Weapon weapon) => weapon.Shield is not null || !weapon.TwoHanded;

    internal static void Step(ref PlayerState state, in PlayerInput input, WeaponCatalog weapons, int tickRate)
    {
        bool held = input.Buttons.HasFlag(InputButtons.Shield);
        if (Of(state, weapons) is not ShieldInfo info)
        {
            (state.ShieldRaised, state.ShieldLowered, state.ShieldKeyHeld, state.ReloadWaits) = (0, false, held, false);
            return;
        }

        if (held && !state.ShieldKeyHeld)
        {
            if (IsReloading(state))
            {
                // Whoever wants the shield now gives up the reload for it, and does not start again before asking for it.
                (state.ReloadTicks, state.ShieldLowered, state.ReloadWaits) = (0, false, true);
            }
            else
            {
                state.ShieldLowered = !state.ShieldLowered;
            }
        }
        else if ((input.Buttons & (InputButtons.Reload | InputButtons.Fire)) != 0 || state.ShieldLowered || state.Active.Magazine > 0)
        {
            state.ReloadWaits = false;
        }

        state.ShieldKeyHeld = held;
        float step = 1 / MathF.Max(1, info.RaiseSeconds * tickRate);
        state.ShieldRaised = Math.Clamp(state.ShieldRaised + (state.ShieldLowered || IsReloading(state) ? -step : step), 0, 1);
    }

    /// <summary>Both hands are at the weapon, so the shield covers nothing.</summary>
    private static bool IsReloading(in PlayerState state) => state.ReloadTicks > 0;

    internal static float SpeedFactor(in PlayerState state, WeaponCatalog weapons) => Of(state, weapons) is not ShieldInfo info ? 1
        : IsReloading(state) ? info.ReloadSpeed : info.LoweredSpeed + ((info.RaisedSpeed - info.LoweredSpeed) * state.ShieldRaised);

    internal static float SpreadFactor(in PlayerState state, WeaponCatalog weapons) =>
        Of(state, weapons) is ShieldInfo info ? 1 + ((info.RaisedSpread - 1) * state.ShieldRaised) : 1;
}
