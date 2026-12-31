using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using SubnetZero.Core;
using SubnetZero.ModApi;

namespace SubnetZero.Net;

/// <summary>Loose decoration that gets damaged, falls over and breaks. The server alone decides when.</summary>
public sealed partial class GameServer
{
    /// <summary>Share of the force a bullet keeps for the next piece. Players behind it get the full damage.</summary>
    private const float ForceKeptPerPiece = 0.7f;

    /// <summary>One explosion does not set off the next one in the same moment.</summary>
    private const double BlastDelaySeconds = 0.12;

    private readonly List<Blast> m_Blasts = [];
    private DecorField m_Decor;
    private bool m_DecorChanged;

    public IReadOnlyList<DecorInfo> DecorTypes => Content.Decor.Where(type => type.IsLoose).ToList();

    IReadOnlyList<ScriptDecor> IScriptWorld.Decor => Enumerable.Range(0, m_Decor.Count).Where(id => m_Decor[id].Type.IsLoose).Select(DescribeDecor).ToList();

    public ScriptDecor? FindDecor(Vector3 origin, Vector3 direction, float range, float margin)
    {
        float room = m_Map.FirstHit(origin, direction, range)?.Distance ?? range;
        List<(float Distance, int Index)> found = m_Decor.FindAlong(origin, direction, room, margin).FindAll(hit => m_Decor[hit.Index].Type.IsLoose);
        return found.Count > 0 ? DescribeDecor(found[0].Index) : null;
    }

    public int? AddDecor(string type, Vector3 position, float yaw)
    {
        int number = Content.Decor.ToList().FindIndex(entry => entry.Id == type);
        float radians = yaw * MathF.PI / 180;
        if (number < 0 || !Content.Decor[number].IsLoose || m_Decor.Add(Content.Decor[number], position, radians) is not int id)
        {
            return null;
        }

        SendToAll(new DecorAddedMessage((ushort)number, position, radians));
        return id;
    }

    public bool BreakDecor(int id, Vector3 direction, IScriptPlayer? player) => Exists(id) && BreakDecor(id, player as Session, direction);

    public bool RemoveDecor(int id)
    {
        if (!Exists(id))
        {
            return false;
        }

        m_Decor.Take(id);
        m_DecorChanged = true;
        return true;
    }

    public void RestoreDecor(int id)
    {
        if (id >= 0 && id < m_Decor.Count && m_Decor[id].Gone)
        {
            m_Decor.Restore(id);
            m_DecorChanged = true;
        }
    }

    private ScriptDecor DescribeDecor(int id)
    {
        DecorPiece piece = m_Decor[id];
        return new ScriptDecor(id, piece.Type.Id, piece.Position, piece.Yaw * 180 / MathF.PI, piece.Gone, piece.Carried.Any(other => !other.Gone));
    }

    private bool Exists(int id) => id >= 0 && id < m_Decor.Count && !m_Decor[id].Gone;

    /// <summary>Whether scripts hear about a piece. The windows of vehicles are nobody's hiding place.</summary>
    private bool IsLoose(int id) => m_Decor[id].Type.IsLoose;

    /// <summary>A bullet damages everything on its way, up to where it has really ended.</summary>
    /// <param name="inFlight">Part of a longer way. A piece only counts where it is entered.</param>
    private void HurtDecor(Session shooter, byte weapon, Vector3 from, Vector3 to, bool inFlight = false)
    {
        Vector3 way = to - from;
        float length = way.Length();
        if (m_Decor.Count == 0 || length < 1e-4f)
        {
            return;
        }

        Weapon info = m_Weapons[weapon];
        Vector3 direction = way / length;
        float force = info.Damage;
        foreach ((float distance, int index) in m_Decor.FindAlong(from, direction, length + DecorPiece.PaneDepth))
        {
            // A weak bullet ends at the collision of a car, right in front of the window.
            if (distance > length && IsLoose(index))
            {
                continue;
            }

            if (!inFlight || distance > 0)
            {
                float points = force * info.DamageShareAt(distance);
                DamageDecor(index, shooter, info.Id, points, direction, new Strike(info.Class == WeaponClass.Melee ? DecorHitKind.Blow : DecorHitKind.Bullet, from + (direction * distance), direction * (points * PushPerPoint), MathF.Min(1, points / 60)));
                force *= ForceKeptPerPiece;
            }
        }
    }

    private void BlastDecor(Vector3 origin, float radius, int damage, Session? owner, byte weapon)
    {
        string? weaponId = weapon < m_Weapons.All.Count ? m_Weapons[weapon].Id : null;
        // Scripts may change the list while hearing about it.
        for (int i = 0; i < m_Decor.Count; i++)
        {
            Vector3 way = m_Decor[i].SeenAt - origin;
            float distance = way.Length();
            if (distance < radius && !m_Decor[i].Gone && m_Map.IsFreeLine(origin, way))
            {
                float share = MathF.Min(1, (1 - (distance / radius)) * 1.25f);
                Vector3 direction = distance < 0.05f ? Vector3.UnitY : way / distance;
                DamageDecor(i, owner, weaponId, damage * share, direction, BlastOn(m_Decor[i], direction, share, damage));
            }
        }
    }

    private void DamageDecor(int index, Session? attacker, string? weaponId, float points, Vector3 direction, Strike? strike = null)
    {
        if (!Exists(index))
        {
            return;
        }

        if (IsLoose(index) && m_Scripts.HasHandlers("DecorDamage"))
        {
            DecorPiece piece = m_Decor[index];
            double? changed = m_Scripts.RaiseChangeable(
                "DecorDamage",
                [("player", attacker), ("id", index), ("type", piece.Type.Id), ("position", piece.Position), ("damage", points), ("weapon", weaponId)],
                "damage");
            if (changed is null or <= 0 || !Exists(index) || m_Decor[index] != piece)
            {
                return;
            }

            points = (float)changed.Value;
        }

        if (!DecorMoves || !IsLoose(index))
        {
            if (m_Decor.Hurt(index, points))
            {
                BreakDecor(index, attacker, direction);
            }

            return;
        }

        bool whole = m_Decor[index].Health > 0, over = m_Decor.Hurt(index, points);
        if (over && !m_Decor[index].Type.StaysAsWreck)
        {
            BreakDecor(index, attacker, direction, alone: true);
            return;
        }

        MarkDecor(index, strike);
        if (strike is Strike hit)
        {
            PushDecor(index, hit);
        }

        if (over && whole && m_Scripts.HasHandlers("DecorBroken"))
        {
            m_Scripts.Raise("DecorBroken", ("player", attacker), ("id", index), ("type", m_Decor[index].Type.Id), ("position", m_Decor[index].Position));
        }
    }

    /// <param name="alone">What stands on it falls down instead of breaking with it.</param>
    private bool BreakDecor(int index, Session? attacker, Vector3 direction, bool alone = false)
    {
        if (alone)
        {
            DropLoad(index, Vector3.Zero);
        }

        List<(int Index, DecorPiece Piece)> broken = m_Decor.Take(index, alone).ConvertAll(id => (id, m_Decor[id]));
        foreach ((int id, DecorPiece piece) in broken)
        {
            SendToAll(new DecorBrokenMessage((ushort)id, direction));
            if (piece.Type.Explosive is BlastInfo blast)
            {
                m_Blasts.Add(new Blast(piece.Center, blast, attacker, Tick + (uint)Math.Ceiling(BlastDelaySeconds * Settings.TickRate)));
            }
        }

        TallyOf(attacker)?.Add(Deed.Broken, broken.Count);
        // Last, because a script may do anything now, even start a new match.
        if (m_Scripts.HasHandlers("DecorBroken"))
        {
            foreach ((int id, DecorPiece piece) in broken.Where(entry => entry.Piece.Type.IsLoose))
            {
                m_Scripts.Raise("DecorBroken", ("player", attacker), ("id", id), ("type", piece.Type.Id), ("position", piece.Position));
            }
        }

        return broken.Count > 0;
    }

    private void UpdateDecor()
    {
        foreach (Blast blast in m_Blasts.Where(blast => blast.DueTick <= Tick).ToList())
        {
            // A script may have cleared the field because of the one before.
            if (m_Blasts.Remove(blast))
            {
                // Whoever has left cannot get any points for it.
                Session? owner = blast.Owner is not null && m_Sessions.ContainsValue(blast.Owner) ? blast.Owner : null;
                Explode(blast.Position, blast.Info.Radius, blast.Info.Damage, owner, byte.MaxValue);
            }
        }

        if (m_DecorChanged)
        {
            m_DecorChanged = false;
            SendToAll(new DecorStateMessage(m_Decor.DescribeGone()));
        }

        MoveDecor();
    }

    /// <summary>The clients do the same when they hear that the field is cleared.</summary>
    private void ResetDecor()
    {
        m_Decor.Reset();
        m_Blasts.Clear();
        m_Pushes.Clear();
        m_PushOrder.Clear();
        m_Falls.Clear();
        m_DecorChanged = false;
    }

    /// <summary>What a new player cannot know from the map: things from scripts and what is missing.</summary>
    private void SendDecor(Session session)
    {
        foreach (DecorPiece piece in m_Decor.Added)
        {
            SendTo(session, new DecorAddedMessage((ushort)Content.Decor.ToList().IndexOf(piece.Type), piece.Home, piece.HomeYaw));
        }

        byte[] gone = m_Decor.DescribeGone();
        if (gone.Length > 0)
        {
            SendTo(session, new DecorStateMessage(gone));
        }

        SendWear(session);
    }

    private sealed record Blast(Vector3 Position, BlastInfo Info, Session? Owner, uint DueTick);
}
