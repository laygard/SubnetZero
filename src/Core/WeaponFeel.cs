using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace SubnetZero.Core;

/// <summary>What happens while the trigger is held.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<FireMode>))]
public enum FireMode
{
    Automatic,
    Burst,
    Single,
}

/// <summary>How the next cartridge gets into the barrel.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<WeaponCycle>))]
public enum WeaponCycle
{
    /// <summary>By itself with every shot.</summary>
    Self,

    /// <summary>The hands do it between two shots, and only then the case leaves the weapon.</summary>
    Pump,
    Bolt,
    Lever,

    /// <summary>Nothing moves, for example the chambers of a revolver or two barrels.</summary>
    None,
}

/// <summary>What the hands do while reloading. Only for the eye, the time is always that of the weapon.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<ReloadStyle>))]
public enum ReloadStyle
{
    Magazine,

    /// <summary>One cartridge after the other.</summary>
    Shells,

    /// <summary>The drum of a revolver swings out.</summary>
    Cylinder,

    /// <summary>Barrels that fold down.</summary>
    Break,

    /// <summary>A box with a belt below a cover.</summary>
    Belt,

    /// <summary>One thing is put into the front.</summary>
    Front,
}

[JsonConverter(typeof(JsonStringEnumConverter<CaseKind>))]
public enum CaseKind
{
    None,
    Pistol,
    Rifle,
    Large,
    Shell,
}

/// <summary>How a weapon for close combat is moved.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<SwingStyle>))]
public enum SwingStyle
{
    Stab,
    Slash,
    Swing,
    Chop,
    Slap,

    /// <summary>Bare hands: both arms are stretched out and strike in turns.</summary>
    Claw,

    /// <summary>Over the shoulder and ahead with a cord, see ShotLook.Whip.</summary>
    Lash,
}

/// <summary>Aiming over the sights with weapons that have no scope. Everything that is missing comes from the class of the weapon.</summary>
public sealed record AimInfo
{
    /// <summary>False for weapons that nobody holds in front of the eye.</summary>
    public bool Enabled { get; init; } = true;

    /// <summary>Vertical field of view while aiming. 62 is normal.</summary>
    public float? Fov { get; init; }

    /// <summary>Share of the spread that is left.</summary>
    public float? SpreadFactor { get; init; }

    public float? SpeedFactor { get; init; }

    /// <summary>Time until the weapon is in front of the eye.</summary>
    public float? Seconds { get; init; }

    /// <summary>
    /// Point of the model in meters through which the eye looks: the middle of the rear sight, or of the ring of an optic.
    /// A model can have an empty object "sight" instead.
    /// </summary>
    public float[]? Sight { get; init; }

    /// <summary>Meters between the eye and this point.</summary>
    public float? Eye { get; init; }

    /// <summary>
    /// Meters the eye looks down on this point from above. The muzzle comes up a little, so the front sight still lies in the middle.
    /// For weapons with only a bead at the front, whose receiver would otherwise hide it.
    /// </summary>
    public float Rise { get; init; }

    /// <summary>A glowing point in the middle of the optic.</summary>
    public bool Dot { get; init; }

    /// <summary>
    /// Radius in meters of the glass at <see cref="Sight"/>. A weapon with a scope then shows its larger picture only in there, and the dot
    /// lies on the target instead of on the glass. Without it a scope fills the whole screen.
    /// </summary>
    public float? Lens { get; init; }
}

/// <summary>Values that hardly any weapon has to name, because they follow from its class.</summary>
internal static class WeaponDefaults
{
    private static readonly IReadOnlyList<FireMode> m_AutomaticOrSingle = [FireMode.Automatic, FireMode.Single];
    private static readonly IReadOnlyList<FireMode> m_Automatic = [FireMode.Automatic];
    private static readonly IReadOnlyList<FireMode> m_BurstOrSingle = [FireMode.Burst, FireMode.Single];
    private static readonly IReadOnlyList<FireMode> m_Single = [FireMode.Single];

    public static IReadOnlyList<FireMode> FireModes(Weapon weapon)
    {
        if (weapon.Automatic)
        {
            bool selectable = weapon.Class is WeaponClass.Pistol or WeaponClass.Smg or WeaponClass.Rifle or WeaponClass.Shotgun && weapon.SpinUpSeconds == 0;
            return selectable ? m_AutomaticOrSingle : m_Automatic;
        }

        return weapon.Burst > 1 ? m_BurstOrSingle : m_Single;
    }

    public static float AimFov(WeaponClass weapon) => weapon switch
    {
        WeaponClass.Rifle => 48,
        WeaponClass.MachineGun => 50,
        WeaponClass.Pistol => 54,
        _ => 52,
    };

    public static float AimSpread(WeaponClass weapon) => weapon switch
    {
        WeaponClass.Rifle => 0.4f,
        WeaponClass.Pistol or WeaponClass.MachineGun => 0.5f,
        WeaponClass.Smg => 0.55f,
        WeaponClass.Shotgun => 0.85f,
        _ => 0.7f,
    };

    public static float AimSpeed(WeaponClass weapon) => weapon switch
    {
        WeaponClass.Pistol => 0.85f,
        WeaponClass.Smg => 0.8f,
        WeaponClass.MachineGun => 0.6f,
        _ => 0.7f,
    };

    public static float AimSeconds(WeaponClass weapon) => weapon switch
    {
        WeaponClass.Pistol => 0.14f,
        WeaponClass.Smg => 0.17f,
        WeaponClass.MachineGun => 0.32f,
        _ => 0.2f,
    };

    public static float RecoilHold(WeaponClass weapon) => weapon switch
    {
        WeaponClass.Pistol or WeaponClass.Smg => 0.09f,
        WeaponClass.Rifle => 0.11f,
        _ => 0.15f,
    };

    public static float RecoilRandom(WeaponClass weapon) => weapon switch
    {
        WeaponClass.Sniper => 0.12f,
        WeaponClass.MachineGun => 0.24f,
        _ => 0.18f,
    };

    /// <summary>Degrees for every shot after the first ones, and the most that comes together.</summary>
    public static (float PerShot, float Most) Bloom(WeaponClass weapon) => weapon switch
    {
        WeaponClass.Pistol => (0.12f, 1.1f),
        WeaponClass.Smg => (0.06f, 0.9f),
        WeaponClass.Rifle => (0.07f, 1.1f),
        WeaponClass.MachineGun => (0.03f, 0.9f),
        _ => (0, 0),
    };

    public static CaseKind Cases(Weapon weapon) => weapon.Look is not (ShotLook.Bullet or ShotLook.Hidden) || weapon.Projectile is not null ? CaseKind.None : weapon.Class switch
    {
        WeaponClass.Pistol or WeaponClass.Smg => CaseKind.Pistol,
        WeaponClass.Rifle or WeaponClass.MachineGun => CaseKind.Rifle,
        WeaponClass.Sniper => CaseKind.Large,
        WeaponClass.Shotgun => CaseKind.Shell,
        _ => CaseKind.None,
    };

    public static float Flash(Weapon weapon) => weapon.IsGrenade || weapon.Shield is not null || weapon.Slot == 3 ? 0 : (weapon.Look, weapon.Class) switch
    {
        (ShotLook.Hidden, _) => 0.25f,
        (ShotLook.Bullet, WeaponClass.Shotgun or WeaponClass.Sniper) => 1.4f,
        (ShotLook.Bullet, WeaponClass.Pistol or WeaponClass.Smg) => 0.85f,
        (ShotLook.Bullet, _) => 1,
        // The others bring their own fire, sparks or paper.
        _ => 0,
    };
}
