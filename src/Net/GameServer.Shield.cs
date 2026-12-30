using System;
using System.Linq;
using System.Numerics;
using SubnetZero.Core;

namespace SubnetZero.Net;

/// <summary>What happens to shields and to whoever is hit with one.</summary>
public sealed partial class GameServer
{
    /// <summary>Whoever is pushed leaves the ground for a moment, otherwise the friction would stop it at once.</summary>
    private const float PushUp = 1.8f;

    /// <summary>A blow against another shield moves its owner less than one against the body.</summary>
    private const float PushOnShield = 0.6f;

    /// <summary>The bullet has been stopped. Only the glass suffers from it.</summary>
    private void HitShield(Session shooter, in TraceResult hit, Weapon weapon, Vector3 direction)
    {
        ushort carrierId = hit.ShieldOf;
        if (m_Sessions.Values.FirstOrDefault(session => session.PlayerId == carrierId) is not { Alive: true } carrier || ShieldHandling.Of(carrier.State, m_Weapons) is not ShieldInfo info)
        {
            return;
        }

        bool spared = m_Mode.HasTeams && carrier.Team == shooter.Team && !Settings.FriendlyFire;
        if (spared || IsProtected(carrier))
        {
            return;
        }

        if (info.IsWindow(hit.ShieldPoint))
        {
            WeaponSlot slot = carrier.State.Primary;
            carrier.State.Primary = slot with { Reserve = (short)Math.Max(0, slot.Reserve - Math.Max(1, (int)hit.Damage)) };
        }

        if (weapon.Shield is ShieldInfo own)
        {
            Push(carrier, direction, own.Push * PushOnShield);
        }
    }

    private static void Push(Session victim, Vector3 direction, float speed)
    {
        Vector3 way = direction with { Y = 0 };
        if (speed > 0 && victim.Alive && !victim.State.Frozen && way.LengthSquared() > 0.0001f)
        {
            victim.State.Velocity += (Vector3.Normalize(way) * speed) + new Vector3(0, PushUp, 0);
            victim.State.OnGround = false;
        }
    }
}
