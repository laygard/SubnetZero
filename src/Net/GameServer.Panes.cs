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

    /// <summary>The blast goes around a corner close by. There it is just strong enough for cracks.</summary>
    private const float GlassCornerReach = 0.4f;

    /// <summary>In meters. Charges are strong but do not reach far.</summary>
    private const float MinGlassCornerReach = 3.5f;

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
            if (m_Panes[i] != PaneStage.Broken && !m_Map.IsOutside(m_Panes.Panes[i].Center) && m_Panes.Panes[i].Hit(from, direction, length) is (float distance, Vector2 place) && (!inFlight || distance <= length))
            {
                HurtPane(i, weapon.Damage * weapon.DamageShareAt(distance), place, direction);
            }
        }

        if (!inFlight && m_Map.IsOutside(to + (direction * 0.1f)))
        {
            HurtPaneOutside(weapon, from, direction);
        }
    }

    /// <summary>The border is invisible, so a bullet seems to fly on to the houses behind it. Only the first window on its way breaks.</summary>
    private void HurtPaneOutside(Weapon weapon, Vector3 from, Vector3 direction)
    {
        (int index, float nearest, Vector2 spot) = (-1, weapon.Range, default);
        for (int i = 0; i < m_Panes.Panes.Count; i++)
        {
            if (m_Map.IsOutside(m_Panes.Panes[i].Center) && m_Panes.Panes[i].Hit(from, direction, nearest) is (float distance, Vector2 place) && distance < nearest)
            {
                (index, nearest, spot) = (i, distance, place);
            }
        }

        if (index >= 0 && m_Panes[index] != PaneStage.Broken)
        {
            float border = MathF.Max(0, m_Map.ToBorder(from, direction) - 0.1f);
            if (m_Map.Outskirts.FirstHit(from + (direction * border), direction, nearest - border - 0.12f) is null)
            {
                HurtPane(index, weapon.Damage * weapon.DamageShareAt(nearest), spot, direction);
            }
        }
    }

    /// <summary>Reading the houses around the map takes a tenth of a second. In the background, so the first explosion near glass does not wait for it.</summary>
    private static void PrepareOutskirts(GameMap map) => System.Threading.Tasks.Task.Run(() => map.Outskirts);

    private void BlastPanes(Vector3 origin, float radius, int damage)
    {
        float reach = radius * GlassBlastReach, corner = MathF.Max(MinGlassCornerReach, radius * GlassCornerReach);
        for (int i = 0; damage > 0 && i < m_Panes.Panes.Count; i++)
        {
            MapPane pane = m_Panes.Panes[i];
            Vector3 way = pane.Center - origin;
            float distance = way.Length(), side = Vector3.Dot(way, pane.Normal);
            if (m_Panes[i] == PaneStage.Broken || distance >= reach)
            {
                continue;
            }

            // The wall of the window would stand in the way right in front of the glass.
            Vector3 front = pane.Center + (pane.Normal * (side > 0 ? -0.35f : 0.35f)) - origin;
            bool sees = (pane.IsClear || side <= 0) && (m_Map.IsOutside(pane.Center) ? m_Map.SeesOutside(origin, pane, pane.Center) : m_Map.IsFreeLine(origin, front));
            if (sees || (m_Panes[i] == PaneStage.Whole && distance < corner))
            {
                Vector2 place = Vector2.Clamp(pane.ToPane(origin), new Vector2(-0.8f), new Vector2(0.8f));
                float points = damage * MathF.Min(1, (1 - (distance / reach)) * 1.25f);
                HurtPane(i, sees ? points : MathF.Min(points, pane.Health * 0.5f), place, distance < 0.05f ? -pane.Normal : way / distance);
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
