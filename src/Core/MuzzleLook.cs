namespace SubnetZero.Core;

/// <summary>What comes out of a barrel apart from the bullet. Only for the eye, the size comes from <see cref="Weapon.FlashSize"/>.</summary>
/// <param name="Ball">Ball of burning gas right at the muzzle, 1 for a rifle.</param>
/// <param name="Tongue">Flame along the barrel.</param>
/// <param name="Jets">Flames to the side, from the slots of a flash hider or a muzzle brake.</param>
/// <param name="JetAngle">Degrees between them and the barrel.</param>
/// <param name="Smoke">Smoke of one shot.</param>
/// <param name="Sparks">Burning grains of powder.</param>
public sealed record MuzzleLook(float Ball, float Tongue, int Jets, float JetAngle, float Smoke, int Sparks)
{
    private static readonly MuzzleLook m_Hidden = new(0.7f, 0, 0, 0, 0.6f, 0);
    private static readonly MuzzleLook m_Launcher = new(0.8f, 0, 0, 0, 2, 0);
    private static readonly MuzzleLook m_Pistol = new(1.05f, 0.7f, 0, 0, 0.6f, 2);
    private static readonly MuzzleLook m_Smg = new(0.95f, 0.85f, 0, 0, 0.45f, 1);
    private static readonly MuzzleLook m_Rifle = new(0.95f, 0.95f, 3, 48, 0.6f, 2);
    private static readonly MuzzleLook m_MachineGun = new(1.15f, 1.25f, 4, 40, 0.8f, 3);
    private static readonly MuzzleLook m_Shotgun = new(1.2f, 1.15f, 0, 0, 1.7f, 9);
    private static readonly MuzzleLook m_Sniper = new(0.8f, 0.85f, 2, 98, 1.6f, 3);

    /// <summary>A silencer hides the flame, a brake throws it to both sides, a wide barrel spits sparks and smoke.</summary>
    public static MuzzleLook Of(Weapon weapon) => (weapon.Look, weapon.Class) switch
    {
        (ShotLook.Hidden, _) => weapon.Projectile is null ? m_Hidden : m_Launcher,
        (_, WeaponClass.Pistol) => m_Pistol,
        (_, WeaponClass.Smg) => m_Smg,
        (_, WeaponClass.MachineGun) => m_MachineGun,
        (_, WeaponClass.Shotgun) => m_Shotgun,
        (_, WeaponClass.Sniper) => m_Sniper,
        _ => m_Rifle,
    };
}
