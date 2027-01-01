using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using SubnetZero.Core;
using SubnetZero.ModApi;

namespace SubnetZero.Net;

/// <summary>Walls that explosions open. The server alone decides when, the shape of the holes is part of the map.</summary>
public sealed partial class GameServer
{
    private BreachField m_Breaches;

    /// <summary>The ways of the bots through the new holes. Another thread looks for them, so nobody notices it.</summary>
    private (GameMap Map, Task<NavGrid> Grid)? m_NextGrid;

    /// <summary>The ways while everything is whole, for the next round.</summary>
    private NavGrid? m_WholeGrid;

    /// <summary>Where players hide as things, nothing else may change either.</summary>
    private bool WallsBreak => Settings.BreakableWalls && !m_Mode.StillDecor;

    private void BlastBreaches(Vector3 origin, float radius, float damage, Session? owner)
    {
        if (!WallsBreak || damage <= 0)
        {
            return;
        }

        // All of them before anything changes, so one hole does not let the same explosion through to the next wall.
        GameMap before = m_Map;
        List<(int Index, float Points, Vector3 Direction)> hurt = [];
        for (int i = 0; i < before.Breaches.Count; i++)
        {
            Aabb bounds = before.Breaches[i].Bounds;
            Vector3 way = Vector3.Clamp(origin, bounds.Min, bounds.Max) - origin;
            float distance = way.Length();
            if (distance < radius && (distance < 0.05f || before.IsFreeLine(origin, way * MathF.Max(0, 1 - (0.04f / distance)))))
            {
                Vector3 through = before.Breaches[i].Center - origin;
                Vector3 direction = Vector3.Zero;
                direction[before.Breaches[i].Axis] = through[before.Breaches[i].Axis] < 0 ? -1 : 1;
                hurt.Add((i, damage * MathF.Min(1, (1 - (distance / radius)) * 1.25f), direction));
            }
        }

        foreach ((int index, float points, Vector3 direction) in hurt)
        {
            // A script may have changed the map in the meantime.
            if (m_Map.Original == before.Original)
            {
                HurtBreach(index, points, direction, owner);
            }
        }
    }

    private void HurtBreaches(Session shooter, Weapon weapon, Vector3 from, Vector3 to)
    {
        Vector3 way = to - from;
        float length = way.Length();
        if (!WallsBreak || length < 1e-4f)
        {
            return;
        }

        GameMap map = m_Map;
        Vector3 direction = way / length;
        for (int i = 0; i < map.Breaches.Count && m_Map.Original == map.Original; i++)
        {
            Breach breach = map.Breaches[i];
            if (breach.BulletShare > 0 && breach.Bounds.Intersect(from, direction) is (float near, _) && near <= length + 0.02f)
            {
                HurtBreach(i, weapon.Damage * breach.BulletShare, direction, shooter);
            }
        }
    }

    private void HurtBreach(int index, float points, Vector3 direction, Session? attacker)
    {
        if (!m_Breaches.Hurt(index, points))
        {
            return;
        }

        byte stage = (byte)m_Breaches.StageOf(index);
        m_Map = m_Map.WithStages(m_Breaches.Describe());
        SendToAll(new BreachMessage((byte)index, stage, direction));
        if (stage >= (byte)BreachStage.Open && m_Grid is not null)
        {
            FindWays();
        }

        Breach breach = m_Map.Breaches[index];
        if (stage >= (byte)BreachStage.Open)
        {
            HitWithRubble(breach, direction, attacker);
            LoosenThings(breach.Bounds);
        }

        if (m_Scripts.HasHandlers("WallBroken"))
        {
            m_Scripts.Raise("WallBroken", ("player", attacker), ("id", index), ("kind", breach.Kind.ToString().ToLowerInvariant()), ("position", breach.Center), ("open", stage >= (byte)BreachStage.Open));
        }
    }

    /// <summary>The wall falls on what stands right beside it: pots and jugs do not survive that on either side.</summary>
    private void HitWithRubble(Breach breach, Vector3 direction, Session? attacker)
    {
        const float reach = 0.75f, points = 60;
        Vector3 around = new(0.4f);
        around[breach.Axis] = reach;
        var hit = new Aabb(breach.Bounds.Min - around, breach.Bounds.Max + around);
        // Scripts may change the list while hearing about it. Whatever explodes does so only because of the explosion itself.
        for (int i = 0; i < m_Decor.Count; i++)
        {
            if (Exists(i) && IsLoose(i) && m_Decor[i].Type.Explosive is null && hit.Overlaps(new Aabb(m_Decor[i].Center, m_Decor[i].Center)))
            {
                DamageDecor(i, attacker, null, points, direction, new Strike(DecorHitKind.Blast, m_Decor[i].Center + new Vector3(0, 0.1f, 0), direction * m_Decor[i].Type.TumbleShape.Kilos * 2.5f, 0.4f));
            }
        }
    }

    /// <summary>Begins with the whole map. The holes that are there already follow a moment later.</summary>
    [System.Diagnostics.CodeAnalysis.MemberNotNull(nameof(m_Grid))]
    private void PrepareWays()
    {
        if (m_Grid is null)
        {
            m_Grid = new NavGrid(m_Map.Original);
            if (m_Map != m_Map.Original)
            {
                FindWays();
            }
        }
    }

    private void FindWays()
    {
        GameMap map = m_Map;
        m_WholeGrid ??= m_Grid;
        m_NextGrid = (map, Task.Run(() => new NavGrid(map)));
    }

    private void UpdateWays()
    {
        if (m_NextGrid is not (GameMap map, Task<NavGrid> search) || !search.IsCompleted)
        {
            return;
        }

        m_NextGrid = null;
        UseWays(search.Result, map);
    }

    private void UseWays(NavGrid grid, GameMap map)
    {
        m_Grid = grid;
        foreach (Session bot in m_Sessions.Values.Where(session => session.IsBot))
        {
            bot.Brain?.UseMap(grid, map);
        }
    }

    /// <summary>The clients do the same when they hear that the field is cleared.</summary>
    private void ResetBreaches()
    {
        m_Breaches.Reset();
        m_NextGrid = null;
        if (m_Map == m_Map.Original)
        {
            return;
        }

        GameMap before = m_Map;
        m_Map = m_Map.Original;
        if ((m_WholeGrid ?? m_Grid) is NavGrid whole)
        {
            UseWays(whole, m_Map);
        }

        foreach (Session session in m_Sessions.Values.Where(session => session.Alive))
        {
            StepOutOfWall(session);
            StepAside(session, before, null);
        }
    }

    /// <summary>Whoever stands in a hole when it closes is put to the nearer side of the wall.</summary>
    private void StepOutOfWall(Session session)
    {
        Aabb body = PlayerState.BoundsAt(session.State.Position, session.State.Height);
        if (m_Map.IsFree(body) || m_Map.Breaches.FirstOrDefault(breach => breach.Bounds.Overlaps(body)) is not Breach breach)
        {
            return;
        }

        Vector3 place = session.State.Position;
        float nearer = place[breach.Axis] < breach.Center[breach.Axis] ? -1 : 1;
        foreach (float side in new[] { nearer, -nearer })
        {
            float edge = side > 0 ? breach.Bounds.Max[breach.Axis] - body.Min[breach.Axis] : breach.Bounds.Min[breach.Axis] - body.Max[breach.Axis];
            for (int step = 0; step < 6; step++)
            {
                Vector3 beside = place;
                beside[breach.Axis] += edge + (side * (0.02f + (step * 0.08f)));
                if (m_Map.IsFree(PlayerState.BoundsAt(beside, session.State.Height)))
                {
                    ((IScriptPlayer)session).Position = beside;
                    return;
                }
            }
        }
    }

    private void SendBreaches(Session session)
    {
        if (m_Map != m_Map.Original)
        {
            SendTo(session, new BreachStateMessage(m_Breaches.Describe()));
        }
    }
}
