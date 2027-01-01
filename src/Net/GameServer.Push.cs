using System;
using System.Linq;
using System.Numerics;
using SubnetZero.Core;
using SubnetZero.ModApi;

namespace SubnetZero.Net;

/// <summary>Wind and pulls of scripts, for example those of a leaf blower.</summary>
public sealed partial class GameServer
{
    /// <summary>Share that is left at the end of the range.</summary>
    private const float FarPushShare = 0.3f;

    /// <summary>What a wind of one meter per second does to loose things, in points of an explosion.</summary>
    private const float PushPointsPerSpeed = 6;

    /// <summary>Grenades and weapons are lighter than players.</summary>
    private const float ThingPushFactor = 1.6f;

    /// <summary>Wind from above would only press things to the ground. It lets them slide and hop instead.</summary>
    private const float LeastThingRise = 0.12f;

    public int Push(PushDescription push)
    {
        int reached = 0;
        var owner = push.Owner as Session;
        float narrow = MathF.Cos(Math.Clamp(push.Degrees, 0, 360) * MathF.PI / 360);
        bool pulls = push.Speed < 0;
        float speed = MathF.Abs(push.Speed);

        // Direction it is moved in and its share of the speed, or null outside of the cone and behind walls.
        (Vector3 Way, float Share)? At(Vector3 place, float size)
        {
            Vector3 way = place - push.Position;
            float distance = way.Length();
            if (distance > push.Range || distance < 1e-3f)
            {
                return null;
            }

            way /= distance;
            // Something large counts as soon as a part of it is inside.
            bool inside = distance < size || Vector3.Dot(way, push.Direction) >= MathF.Cos(MathF.Min(MathF.PI, MathF.Acos(narrow) + MathF.Atan(size / distance)));
            if (!inside || !m_Map.IsFreeLine(push.Position, way * MathF.Max(0, distance - size)))
            {
                return null;
            }

            float share = distance / push.Range;
            return (pulls ? -way : way, pulls ? share : 1 - ((1 - FarPushShare) * share));
        }

        Vector3 Faster(Vector3 velocity, Vector3 way, float more)
        {
            float already = Vector3.Dot(velocity, way);
            return velocity + (way * Math.Clamp(push.Most - already, 0, more)) + new Vector3(0, Math.Clamp(push.Lift - velocity.Y, 0, push.Lift), 0);
        }

        static Vector3 Risen(Vector3 way) => way.Y >= LeastThingRise ? way : Vector3.Normalize(new Vector3(way.X, LeastThingRise, way.Z));

        if (push.Players)
        {
            foreach (Session victim in m_Sessions.Values.Where(session => session.Alive && session != owner && !session.State.Frozen).ToList())
            {
                bool spared = owner is not null && m_Mode.HasTeams && victim.Team == owner.Team && !Settings.FriendlyFire;
                if (!spared && !IsProtected(victim) && At(victim.State.Position + new Vector3(0, victim.State.Height * 0.6f, 0), 0.4f) is (Vector3 way, float share))
                {
                    victim.State.Velocity = Faster(victim.State.Velocity, way, speed * share);
                    victim.State.OnGround &= push.Lift <= 0;
                    reached++;
                }
            }
        }

        foreach (Entity entity in m_Grenades.Where(grenade => grenade.Carrier is null).Select(grenade => grenade.Entity).Concat(m_Projectiles.Select(projectile => projectile.Entity)))
        {
            if (entity is { Exists: true, Stuck: false } && At(entity.Position, 0.15f) is (Vector3 way, float share))
            {
                entity.Velocity = Faster(entity.Velocity, Risen(way), speed * share * (pulls ? 1 : ThingPushFactor));
                reached++;
            }
        }

        foreach (Entity entity in m_Drops.Select(drop => drop.Entity))
        {
            // Those lie on the ground, where a line to their middle often ends just before.
            if (entity is { Exists: true, Stuck: false } && At(entity.Position, 0.25f) is (Vector3 way, float share))
            {
                entity.Velocity = Faster(entity.Velocity, Risen(way), speed * share * (pulls ? 1 : ThingPushFactor));
                reached++;
            }
        }

        if (!DecorMoves)
        {
            return reached;
        }

        for (int i = 0; i < m_Decor.Count; i++)
        {
            DecorPiece piece = m_Decor[i];
            // What is in the air already has to land first, otherwise every breath of wind would be calculated and sent again.
            if (!piece.Gone && !piece.IsMoving && piece.Type.CanMove && !m_Pushes.ContainsKey(i) && At(piece.Center, piece.Radius) is (Vector3 way, float share))
            {
                PushDecor(i, BlastOn(piece, way, share, (int)(speed * PushPointsPerSpeed)));
                reached++;
            }
        }

        return reached;
    }
}
