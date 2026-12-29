using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using SubnetZero.Core;

namespace SubnetZero.Net;

/// <summary>Shields wear out and break. Where they are is part of the poses, so that the lag compensation counts for them, too.</summary>
public sealed partial class GameServer
{
    private PlayerPose PoseOf(Session session)
    {
        // Something that looks like a box carries nothing.
        ShieldCover cover = session.Costume is null ? CoverOf(session) : default;
        return new PlayerPose(session.PlayerId, session.State.Position, session.State.Crouching, session.Costume?.Size ?? default, session.State.Yaw, cover);
    }

    private ShieldCover CoverOf(Session session) =>
        CarriedShield.Of(session.State, m_Weapons)?.CoverOf(m_Weapons, session.State.Active.Weapon, session.State.Crouching) ?? default;

    /// <summary>A bullet, bolt or blade was stopped.</summary>
    private void HitShield(Session victim, Session? attacker, float damage, byte weapon, Vector3 source)
    {
        bool sameTeam = m_Mode.HasTeams && attacker is not null && victim.Team == attacker.Team;
        if ((sameTeam && !Settings.FriendlyFire) || IsProtected(victim) || m_Phase == MatchPhase.Result)
        {
            return;
        }

        int points = Math.Clamp((int)MathF.Round(damage), 1, ushort.MaxValue);
        AddEvent(new GameEvent(m_NextEventId++, attacker?.PlayerId ?? 0, new Shot { Weapon = weapon }, victim.PlayerId, (ushort)points, HitZone.Shield,
            Armored: true, From: HitDirection.Bearing(victim.State.Position, source)));
        WearShield(victim, points);
    }

    /// <summary>An explosion in front of a shield also damages it. The player is hurt all the same.</summary>
    private void BlastShield(Session victim, Vector3 origin, int points)
    {
        Vector3 way = victim.State.Position + new Vector3(0, victim.State.Height * 0.6f, 0) - origin;
        if (victim.State.Primary.IsEmpty || m_Weapons[victim.State.Primary.Weapon].Shield is not ShieldInfo shield || way.LengthSquared() < 0.0001f
            || CoverOf(victim).Intersect(victim.State.Position, victim.State.Yaw, origin, Vector3.Normalize(way)) is null)
        {
            return;
        }

        WearShield(victim, (int)MathF.Round(points * shield.ExplosionWear));
    }

    private void WearShield(Session victim, int points)
    {
        byte number = victim.State.Primary.Weapon;
        if (points <= 0 || !WeaponHandling.WearShield(ref victim.State, m_Weapons, points))
        {
            return;
        }

        victim.Notice("shield.broken");
        if (m_Weapons[number].Sounds.GetValueOrDefault("break")?.FirstOrDefault() is string sound)
        {
            SendToAll(new SoundAtMessage(sound, victim.State.EyePosition, 45));
        }
    }
}
