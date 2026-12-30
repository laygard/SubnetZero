using System;
using Godot;
using SubnetZero.Core;

namespace SubnetZero.Game;

public sealed partial class WorldView
{
    /// <summary>A bullet has been stopped by somebody's shield: whose, and where on it.</summary>
    public event Action<ushort, System.Numerics.Vector2>? ShieldStruck;

    private void StrikeShield(in TraceResult hit, Vector3 from, Vector3 to, Weapon weapon)
    {
        if (weapon.Class == WeaponClass.Melee)
        {
            PlayShield(to);
            return;
        }

        if (weapon.Look == ShotLook.Bullet)
        {
            AddBeam(from, to, 0.012f, m_TracerMaterial, TracerSeconds);
        }

        if (m_Figures.TryGetValue(hit.ShieldOf, out PlayerFigure? figure))
        {
            figure.Shield?.AddMark(hit.ShieldPoint);
        }

        ShieldStruck?.Invoke(hit.ShieldOf, hit.ShieldPoint);
        AddTemporary(new OmniLight3D { Position = to + ((from - to).Normalized() * 0.1f), LightColor = new Color(1, 0.78f, 0.45f), LightEnergy = 1.2f, OmniRange = 1.6f }, 0.05);
        PlayShield(to);
    }

    /// <summary>Like every hit, not more often than somebody can tell apart.</summary>
    private void PlayShield(Vector3 place)
    {
        if (m_Time >= m_NextImpactSound && place.DistanceTo(Eye) < ImpactDistance)
        {
            m_NextImpactSound = m_Time + ImpactPause;
            PlayAny(m_ShieldSounds, place, ImpactDistance);
        }
    }
}
