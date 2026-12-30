using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using SubnetZero.Core;

namespace SubnetZero.Net;

/// <summary>
/// Loose things that show what has hit them, fall over and fly away. The server calculates where each of them ends and says it once.
/// In modes with still decoration, such as Prop Hunt, nothing of this happens.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>Newton seconds for one point of damage. Far more than a real bullet has, or nobody would notice it.</summary>
    private const float PushPerPoint = 0.24f;

    /// <summary>What an explosion with 100 points of damage does right next to a square meter, in newton seconds.</summary>
    private const float BlastPush = 105;

    /// <summary>Explosions lift things a little.</summary>
    private const float BlastLift = 0.4f;
    private const float FastestBullet = 4.5f, FastestBlast = 9;
    private const float SpinPerBullet = 12;

    /// <summary>The rest waits for the next tick, so that one grenade between a hundred things does not hold up the match.</summary>
    private const int PushesPerTick = 8;

    /// <summary>A weaker push on something that lies still is not worth calculating.</summary>
    private const float LeastSpeed = 0.15f;

    /// <summary>Something that carries other things only moves if it moves a lot, or they would float in the air.</summary>
    private const float LeastWithLoad = 0.12f;

    /// <summary>Order in which things were pushed, with everything that hit them in the same moment added up.</summary>
    private readonly List<int> m_PushOrder = [];
    private readonly Dictionary<int, (Vector3 Velocity, Vector3 Spin)> m_Pushes = [];

    /// <summary>What breaks as soon as it hits the ground.</summary>
    private readonly List<(int Index, DecorPiece Piece, double PushedAt, double DueAt, bool Lost)> m_Falls = [];

    private readonly record struct Strike(DecorHitKind Kind, Vector3 Place, Vector3 Push, float Strength);

    private bool DecorMoves => !m_Mode.StillDecor;

    private double DecorSeconds => Tick / (double)Settings.TickRate;

    /// <summary>Longest time the server was busy with a single push, in milliseconds. For tests.</summary>
    public double LongestPush { get; private set; }

    /// <summary>For tests: the loose things as the server knows them.</summary>
    public DecorField DecorPieces => m_Decor;

    /// <summary>For pictures and tests: one hit on one thing, without a weapon.</summary>
    /// <param name="pushes">Otherwise it stays where it is.</param>
    public void HitDecor(int index, float points, Vector3 place, Vector3 way, DecorHitKind kind = DecorHitKind.Bullet, bool pushes = true) =>
        DamageDecor(index, null, null, points, way, new Strike(kind, place, way * (pushes ? points * PushPerPoint : 0.002f), MathF.Min(1, points / 60)));

    private static Strike BlastOn(DecorPiece piece, Vector3 direction, float share, int damage)
    {
        Vector3 size = piece.Type.Extent, local = Vector3.Abs(piece.WayToModel(direction));
        float area = (local.X * size.Y * size.Z) + (local.Y * size.X * size.Z) + (local.Z * size.X * size.Y);
        Vector3 way = Vector3.Normalize(direction + new Vector3(0, BlastLift, 0));
        // It comes from below the middle more often than from above, that turns things over.
        Vector3 place = piece.Center - (direction * piece.Radius * 0.6f) + new Vector3(0, (MathF.Abs(direction.Y) < 0.3f ? 0.22f : 0.05f) * size.Y, 0);
        return new Strike(DecorHitKind.Blast, place, way * (BlastPush * area * share * damage / 100), share);
    }

    /// <summary>Shows everybody the trace of a hit and how damaged the thing is by now.</summary>
    private void MarkDecor(int index, Strike? strike)
    {
        DecorPiece piece = m_Decor[index];
        DecorHit? hit = null;
        if (strike is Strike one && piece.Hits.Count < DecorPiece.MaxHits)
        {
            Vector3 way = one.Push.LengthSquared() > 1e-6f ? Vector3.Normalize(one.Push) : Vector3.UnitY;
            hit = new DecorHit(one.Kind, piece.ToModel(one.Place), piece.WayToModel(way), one.Strength);
        }

        if (piece.Scar(hit, 1 - (piece.Health / piece.Type.Health)))
        {
            SendToAll(new DecorHurtMessage((ushort)index, (byte)(piece.Damage * byte.MaxValue), hit));
        }
    }

    private void PushDecor(int index, Strike strike)
    {
        DecorPiece piece = m_Decor[index];
        if (!piece.Type.CanMove || piece.Afloat)
        {
            return;
        }

        (Vector3 velocity, Vector3 spin) = Tumble.Push(piece.Type.TumbleShape, piece.Rotation, strike.Place - piece.Center, strike.Push);
        AddPush(index, Shorten(velocity, strike.Kind == DecorHitKind.Blast ? FastestBlast : FastestBullet), Shorten(spin, SpinPerBullet));
    }

    private void AddPush(int index, Vector3 velocity, Vector3 spin)
    {
        if (m_Pushes.TryGetValue(index, out (Vector3 Velocity, Vector3 Spin) before))
        {
            m_Pushes[index] = (Shorten(before.Velocity + velocity, FastestBlast), before.Spin + spin);
        }
        else
        {
            m_PushOrder.Add(index);
            m_Pushes[index] = (velocity, spin);
        }
    }

    /// <summary>What has stood on something that moves or is gone falls down.</summary>
    private void DropLoad(int index, Vector3 velocity)
    {
        foreach (int other in m_Decor.LoadOf(index))
        {
            // Never exactly the same twice
            float turn = (float)m_Random.NextDouble() * MathF.Tau;
            AddPush(other, (velocity * 0.5f) + (new Vector3(MathF.Cos(turn), 0, MathF.Sin(turn)) * 0.25f), new Vector3(MathF.Sin(turn), 0.2f, -MathF.Cos(turn)) * 1.2f);
        }
    }

    private void MoveDecor()
    {
        double now = DecorSeconds;
        for (int i = m_Falls.Count - 1; i >= 0; i--)
        {
            (int index, DecorPiece piece, double pushedAt, double dueAt, bool lost) = m_Falls[i];
            if (index >= m_Decor.Count || m_Decor[index] != piece || piece.Gone || piece.PushedAt != pushedAt)
            {
                // Something else has happened to it on the way.
                m_Falls.RemoveAt(i);
            }
            else if (now >= dueAt)
            {
                m_Falls.RemoveAt(i);
                if (lost)
                {
                    m_Decor.Take(index, alone: true);
                    m_DecorChanged = true;
                }
                else
                {
                    BreakDecor(index, null, Vector3.UnitY, alone: true);
                }
            }
        }

        int count = Math.Min(PushesPerTick, m_PushOrder.Count);
        for (int i = 0; i < count; i++)
        {
            // Letting a load fall adds more to the end.
            int index = m_PushOrder[i];
            if (m_Pushes.Remove(index, out (Vector3 Velocity, Vector3 Spin) push) && Exists(index))
            {
                StartPush(index, push.Velocity, push.Spin, now);
            }
        }

        m_PushOrder.RemoveRange(0, count);
    }

    private void StartPush(int index, Vector3 velocity, Vector3 spin, double now)
    {
        if (!m_Decor[index].IsMoving && velocity.Length() + (spin.Length() * m_Decor[index].Radius) < LeastSpeed)
        {
            return;
        }

        long started = System.Diagnostics.Stopwatch.GetTimestamp();
        List<int> load = m_Decor.LoadOf(index);
        DecorPiece piece = m_Decor[index];
        if (m_Decor.Push(index, m_Map, velocity, spin, now, WaterLevel, load.Count > 0 ? LeastWithLoad : 0.02f) is not (DecorPush push, TumblePath path))
        {
            return;
        }

        SendToAll(new DecorPushedMessage(push, Tick));
        if (load.Count > 0)
        {
            DropLoad(index, velocity);
        }

        double? due = path.IsLost ? path.Seconds : null;
        foreach (TumbleImpact impact in path.Impacts)
        {
            if (impact.Speed > piece.Type.BreaksAtSpeed)
            {
                due = impact.Seconds;
                break;
            }
        }

        if (due is double seconds)
        {
            m_Falls.Add((index, piece, piece.PushedAt, now + seconds, path.IsLost && seconds >= path.Seconds));
        }

        LongestPush = Math.Max(LongestPush, System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalMilliseconds);
    }

    /// <summary>What a guest who comes late cannot know: which things are damaged, and where those lie that were pushed.</summary>
    private void SendWear(Session session)
    {
        for (int i = 0; i < m_Decor.Count; i++)
        {
            DecorPiece piece = m_Decor[i];
            if (piece.Gone || piece.Damage + piece.Hits.Count <= 0)
            {
                continue;
            }

            byte damage = (byte)(piece.Damage * byte.MaxValue);
            foreach (DecorHit hit in piece.Hits)
            {
                SendTo(session, new DecorHurtMessage((ushort)i, damage, hit));
            }

            if (piece.Hits.Count == 0)
            {
                SendTo(session, new DecorHurtMessage((ushort)i, damage, null));
            }
        }

        foreach (DecorPush push in m_Decor.Pushed)
        {
            SendTo(session, new DecorPushedMessage(push, Tick));
        }
    }

    private static Vector3 Shorten(Vector3 way, float most) => way.LengthSquared() > most * most ? Vector3.Normalize(way) * most : way;
}
