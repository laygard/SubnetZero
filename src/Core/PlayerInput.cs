using System;

namespace SubnetZero.Core;

[Flags]
public enum InputButtons : ushort
{
    None = 0,
    Forward = 1,
    Back = 2,
    Left = 4,
    Right = 8,
    Jump = 16,
    Crouch = 32,
    Walk = 64,
    Fire = 128,
    Reload = 256,
    Zoom = 512,
    Use = 1024,
    FireMode = 2048,

    /// <summary>Raises or lowers the shield.</summary>
    Shield = 4096,

    /// <summary>Throws the chosen grenade, whatever is in the hands, and goes back to that afterwards.</summary>
    ThrowGrenade = 8192,

    /// <summary>The torch at the weapon is on. Not a key that is held, but what the player has chosen.</summary>
    Torch = 16384,
}

/// <summary>
/// One tick of player intent. This is all a client may send about itself;
/// positions and hits are always decided by the server.
/// </summary>
/// <param name="Sequence">Increases by one per client tick.</param>
/// <param name="Yaw">Radians, 0 looks along -Z.</param>
/// <param name="Pitch">Radians, positive looks up.</param>
/// <param name="ViewTick">Server tick at which the client saw the other players, for lag compensation.</param>
/// <param name="Slot">Weapon slot the player wants to hold, 0 for no change.</param>
/// <param name="Actions">Held keys of mod actions, one bit each.</param>
public readonly record struct PlayerInput(uint Sequence, InputButtons Buttons, float Yaw, float Pitch, double ViewTick, byte Slot = 0, ushort Actions = 0)
{
    public const float MaxPitch = 1.55f;

    /// <summary>False if the values could poison the simulation (NaN, infinity).</summary>
    public bool IsFinite => float.IsFinite(Yaw) && float.IsFinite(Pitch) && double.IsFinite(ViewTick);

    public PlayerInput Normalized() => this with
    {
        Yaw = MathF.IEEERemainder(Yaw, MathF.Tau),
        Pitch = Math.Clamp(Pitch, -MaxPitch, MaxPitch),
    };
}
