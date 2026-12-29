using System;
using SubnetZero.Core;

namespace SubnetZero.Net;

/// <summary>Power-ups and curses. How they change movement and shots is part of the simulation, only health and armor belong to the server alone.</summary>
public sealed partial class GameServer
{
    private void StartEffect(Session session, Effect effect, double seconds)
    {
        if (!session.Alive)
        {
            return;
        }

        session.State.Effects[(int)effect] = (ushort)Math.Clamp(Math.Ceiling(seconds * Settings.TickRate), 0, ushort.MaxValue);
        if (seconds > 0 && effect == Effect.Overheal)
        {
            session.Overhealed = true;
            session.Health = Math.Max(session.Health, Math.Min(session.Health, Settings.MaxHealth) + EffectTimers.ExtraPoints);
        }
        else if (seconds > 0 && effect == Effect.Armor)
        {
            session.LastingArmor ??= session.Armor;
            session.Armor = Math.Max(session.Armor, session.LastingArmor.Value + EffectTimers.ExtraPoints);
        }

        EndEffects(session);
    }

    /// <summary>Takes back what was only lent.</summary>
    private void EndEffects(Session session)
    {
        if (session.Overhealed && !session.State.Effects.Has(Effect.Overheal))
        {
            session.Overhealed = false;
            session.Health = Math.Min(session.Health, Settings.MaxHealth);
        }

        if (session.LastingArmor is int lasting && !session.State.Effects.Has(Effect.Armor))
        {
            session.LastingArmor = null;
            session.Armor = Math.Min(session.Armor, lasting);
        }
    }

    private void ClearEffects(Session session)
    {
        session.State.Effects = default;
        EndEffects(session);
    }
}
