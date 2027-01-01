using System;
using System.Numerics;

namespace SubnetZero.Core;

/// <param name="AirJumps">Additional jumps before landing.</param>
public record struct MovementModifiers(float Speed, float Gravity, float Jump, byte AirJumps)
{
    public static MovementModifiers None => new(1, 1, 1, 0);
}

/// <summary>Everything the movement simulation needs. A value type, so history and replay are plain copies.</summary>
public struct PlayerState
{
    public const float HalfWidth = 0.4f;
    public const float StandingHeight = 1.8f;
    public const float CrouchingHeight = 1.3f;
    public const float EyeBelowTop = 0.15f;
    public const float StepHeight = 0.3f;

    /// <summary>From this depth on the feet leave the ground.</summary>
    public const float SwimDepth = 1.25f;

    /// <summary>Center of the feet.</summary>
    public Vector3 Position;
    public Vector3 Velocity;
    public float Yaw;
    public float Pitch;
    public bool OnGround;
    public bool Crouching;

    public byte ActiveSlot;
    public WeaponSlot Primary;
    public WeaponSlot Secondary;
    public WeaponSlot Melee;

    // Slots 4 to 7: one for each kind of grenade that is carried.
    public WeaponSlot Grenade1;
    public WeaponSlot Grenade2;
    public WeaponSlot Grenade3;
    public WeaponSlot Grenade4;

    /// <summary>Kind of grenade that was in the hand last. The key for a quick throw takes it.</summary>
    public byte ChosenGrenade;

    /// <summary>What was in the hands last besides grenades, 1 to 3. A quick throw goes back to it.</summary>
    public byte HandSlot;

    public QuickThrow QuickThrow;
    public bool ThrowKeyHeld;
    public ushort CooldownTicks;
    public ushort ReloadTicks;

    /// <summary>Position in the recoil pattern. Grows with every shot and recovers in pauses.</summary>
    public float RecoilShots;

    /// <summary>How far the weapon points away from the view (yaw, pitch) in radians. The next shot goes there, and the camera shows it.</summary>
    public Vector2 RecoilOffset;

    /// <summary>Where the last kick pushes it to.</summary>
    public Vector2 RecoilGoal;

    /// <summary>Ticks until the return starts. Below 0 it is on its way back.</summary>
    public short RecoilWait;

    /// <summary>Shots of the current burst, for the growing spread.</summary>
    public float Heat;

    /// <summary>0 with the weapon at the hip, 1 with the eye behind the sights or the scope.</summary>
    public float AimShare;

    /// <summary>Shots that still follow by themselves after the trigger was pulled.</summary>
    public byte BurstLeft;

    /// <summary>For weapons that have to get up to speed before they fire.</summary>
    public ushort SpinTicks;

    public bool TriggerHeld;
    public bool FireModeHeld;

    /// <summary>0 with the shield at the side, 1 in front of the body. Always 0 without one.</summary>
    public float ShieldRaised;

    /// <summary>The player wants it at the side.</summary>
    public bool ShieldLowered;
    public bool ShieldKeyHeld;

    /// <summary>Whether the torch at the weapon is on.</summary>
    public bool Torch;

    /// <summary>The player broke off a reload to raise the shield. An empty weapon is not reloaded by itself until the player asks for it.</summary>
    public bool ReloadWaits;

    /// <summary>Changes made by mods. Part of the state, so clients predict them correctly.</summary>
    public MovementModifiers Modifiers;

    private EffectValues m_Effects;
    private bool m_HasEffects;

    /// <summary>What timed effects change at the moment.</summary>
    public EffectValues Effects
    {
        readonly get => m_HasEffects ? m_Effects : EffectValues.None;
        set => (m_Effects, m_HasEffects) = (value, value != EffectValues.None);
    }

    /// <summary>Meters the eyes are higher or lower than usual, because of another size.</summary>
    public float EyeLift;

    private float m_WaterLevel;
    private bool m_HasWater;

    /// <summary>Height of the water on this map, far below everything if there is none. The server sets it, clients carry it on between two messages.</summary>
    public float WaterLevel
    {
        readonly get => m_HasWater ? m_WaterLevel : float.NegativeInfinity;
        set => (m_WaterLevel, m_HasWater) = float.IsFinite(value) ? (value, true) : (0, false);
    }

    /// <summary>Meters per second it rises.</summary>
    public float WaterSpeed;

    /// <summary>How deep the feet are below the surface. Negative above it.</summary>
    public readonly float WaterDepth => WaterLevel - Position.Y;

    public readonly bool Swims => WaterDepth > SwimDepth;

    /// <summary>Nobody can breathe with the eyes below the surface.</summary>
    public readonly bool HeadUnderWater => EyePosition.Y < WaterLevel;

    public byte AirJumpsUsed;
    public bool JumpHeld;

    /// <summary>Looks through a scope. <see cref="AimShare"/> tells how far weapons without one are raised.</summary>
    public bool Zoomed;

    /// <summary>Set during a freeze phase: looking around and changing weapons is all that works.</summary>
    public bool Frozen;

    public readonly WeaponSlot Active => SlotAt(ActiveSlot);

    public readonly WeaponSlot SlotAt(int slot) => slot switch
    {
        1 => Primary,
        2 => Secondary,
        4 => Grenade1,
        5 => Grenade2,
        6 => Grenade3,
        7 => Grenade4,
        _ => Melee,
    };

    public readonly float Height => Crouching ? CrouchingHeight : StandingHeight;

    public readonly Vector3 EyePosition => Position + new Vector3(0f, Height - EyeBelowTop + EyeLift, 0f);

    public readonly Aabb Bounds => BoundsAt(Position, Height);

    public static Aabb BoundsAt(Vector3 position, float height) => new(
        position + new Vector3(-HalfWidth, 0f, -HalfWidth),
        position + new Vector3(HalfWidth, height, HalfWidth));

    public static Vector3 DirectionFromAngles(float yaw, float pitch)
    {
        float cosPitch = MathF.Cos(pitch);
        return new Vector3(-MathF.Sin(yaw) * cosPitch, MathF.Sin(pitch), -MathF.Cos(yaw) * cosPitch);
    }
}
