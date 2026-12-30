using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using SubnetZero.Core;

namespace SubnetZero.Net;

/// <summary>Windows of the map. The server decides when they crack and fall. They never stop a bullet or a player, so nobody has to predict them.</summary>
public sealed partial class GameServer
{
    /// <summary>An explosion breaks windows farther away than it hurts anybody.</summary>
    private const float GlassBlastReach = 1.6f;

    private const float SpeedThroughGlass = 0.5f;

    private PaneField m_Panes;

    /// <param name="inFlight">Only a part of a longer way. The glass right behind its end is the business of the next part.</param>
    private void HurtPanes(Weapon weapon, Vector3 from, Vector3 to, bool inFlight = false)
    {
        Vector3 way = to - from;
        float length = way.Length();
        if (m_Panes.Panes.Count == 0 || length < 1e-4f)
        {
            return;
        }

        Vector3 direction = way / length;
        for (int i = 0; i < m_Panes.Panes.Count; i++)
        {
            if (m_Panes[i] != PaneStage.Broken && m_Panes.Panes[i].Hit(from, direction, length) is (float distance, Vector2 place) && (!inFlight || distance <= length))
            {
                HurtPane(i, weapon.Damage * MathF.Pow(weapon.DamageKeptPer25m, distance / 25), place, direction);
            }
        }
    }

    private void BlastPanes(Vector3 origin, float radius, int damage)
    {
        float reach = radius * GlassBlastReach;
        for (int i = 0; damage > 0 && i < m_Panes.Panes.Count; i++)
        {
            MapPane pane = m_Panes.Panes[i];
            Vector3 way = pane.Center - origin;
            float distance = way.Length(), side = Vector3.Dot(way, pane.Normal);
            if (m_Panes[i] == PaneStage.Broken || distance >= reach || (!pane.IsClear && side > 0))
            {
                continue;
            }

            // The wall of the window would stand in the way right in front of the glass.
            Vector3 front = pane.Center + (pane.Normal * (side > 0 ? -0.35f : 0.35f)) - origin;
            if (m_Map.IsFreeLine(origin, front))
            {
                Vector2 place = Vector2.Clamp(pane.ToPane(origin), new Vector2(-0.8f), new Vector2(0.8f));
                HurtPane(i, damage * MathF.Min(1, (1 - (distance / reach)) * 1.25f), place, distance < 0.05f ? -pane.Normal : way / distance);
            }
        }
    }

    /// <param name="place">-1 to 1 from the middle to the edges.</param>
    public void HurtPane(int index, float points, Vector2 place, Vector3 direction)
    {
        if (m_Panes.Hurt(index, points))
        {
            SendToAll(new PaneMessage((ushort)index, m_Panes[index], place, direction));
        }
    }

    /// <summary>Whoever runs or jumps through glass breaks it.</summary>
    private void RunThroughPanes()
    {
        for (int i = 0; i < m_Panes.Panes.Count; i++)
        {
            MapPane pane = m_Panes.Panes[i];
            if (!pane.IsClear || m_Panes[i] == PaneStage.Broken)
            {
                continue;
            }

            Aabb bounds = pane.Bounds;
            foreach (Session session in m_Sessions.Values)
            {
                if (session.Alive && session.State.Velocity.Length() > SpeedThroughGlass && bounds.Overlaps(PlayerState.BoundsAt(session.State.Position, session.State.Height)))
                {
                    Vector3 chest = session.State.Position + new Vector3(0, session.State.Height * 0.6f, 0);
                    HurtPane(i, float.MaxValue, Vector2.Clamp(pane.ToPane(chest), new Vector2(-0.9f), new Vector2(0.9f)), Vector3.Normalize(session.State.Velocity));
                    break;
                }
            }
        }
    }

    private void SendPanes(Session session)
    {
        if (!m_Panes.IsWhole)
        {
            SendTo(session, new PaneStateMessage(m_Panes.Describe()));
        }
    }
}
