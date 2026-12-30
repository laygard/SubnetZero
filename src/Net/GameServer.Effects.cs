using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using SubnetZero.Core;
using SubnetZero.ModApi;

namespace SubnetZero.Net;

/// <summary>Timed effects of scripts on single players, for example of a power-up.</summary>
public sealed partial class GameServer
{
    private const int MaxEffects = 12;

    /// <summary>Bots press the wrong keys for a moment too when somebody swaps them.</summary>
    private const float BotConfusionSeconds = 1.2f;

    /// <summary>Close enough to what a bot wanted to fetch.</summary>
    private const float DetourMeters = 0.5f;

    private sealed record TimedEffect(EffectDescription Effect, uint EndTick);

    private void SetEffect(Session session, string id, EffectDescription? effect)
    {
        if (effect is null)
        {
            if (session.Effects.Remove(id))
            {
                SendTo(session, new EffectMessage(id, "", "", "", "", 0));
                ApplyEffects(session);
            }

            return;
        }

        if (!session.Alive || (!session.Effects.ContainsKey(id) && session.Effects.Count >= MaxEffects))
        {
            return;
        }

        if (effect.Values.Inverted && !session.State.Effects.Inverted)
        {
            session.ConfusedUntil = Tick + (uint)(BotConfusionSeconds * Settings.TickRate);
        }

        session.Effects[id] = new TimedEffect(effect, Tick + (uint)Math.Max(1, effect.Seconds * Settings.TickRate));
        SendTo(session, new EffectMessage(id, effect.Label, effect.Icon, effect.Color, effect.View, (float)effect.Seconds));
        ApplyEffects(session);
    }

    private void ApplyEffects(Session session)
    {
        float before = session.State.Effects.Size;
        EffectValues values = EffectValues.None;
        (session.DamageFactor, session.TakenFactor) = (1, 1);
        foreach (TimedEffect running in session.Effects.Values)
        {
            values = values.With(running.Effect.Values);
            session.DamageFactor *= running.Effect.Damage;
            session.TakenFactor *= running.Effect.Taken;
        }

        session.State.Effects = values;
        if (values.Size != before)
        {
            SendToAll(new SizeMessage(session.PlayerId, values.Size));
        }

        ApplyForm(session, session.Effects.Values.LastOrDefault(running => running.Effect.Form is not null)?.Effect.Form);
    }

    /// <summary>Becomes something else for a while. Whoever a mode has disguised stays that, and what a mode does in the meantime wins.</summary>
    private void ApplyForm(Session session, FormDescription? form)
    {
        bool own = session.Form is not null;
        if (session.Costume is not null && !own)
        {
            return;
        }

        if (form is null || !session.Alive)
        {
            if (own)
            {
                SetDisguise(session, null, default);
            }
        }
        else if (!own || session.Costume != new DisguiseMessage(session.PlayerId, form.Model, form.Size, form.Scale))
        {
            SetDisguise(session, form.Model, form.Size, form.Scale);
            session.Form = session.Costume;
        }
    }

    private void EndEffects(Session session)
    {
        session.DetourUntil = 0;
        foreach (string id in session.Effects.Keys.ToList())
        {
            SetEffect(session, id, null);
        }
    }

    private void UpdateEffects()
    {
        foreach (Session session in m_Sessions.Values)
        {
            if (session.Effects.Count == 0)
            {
                continue;
            }

            foreach (string id in session.Effects.Where(effect => Tick >= effect.Value.EndTick).Select(effect => effect.Key).ToList())
            {
                SetEffect(session, id, null);
            }

            float heal = session.Effects.Values.Sum(running => running.Effect.Heal) * m_TickSeconds;
            if (heal <= 0 || session.Health >= Settings.MaxHealth)
            {
                session.Healed = 0;
                continue;
            }

            session.Healed += heal;
            int points = (int)session.Healed;
            session.Healed -= points;
            session.Health = Math.Min(Settings.MaxHealth, session.Health + points);
        }
    }

    /// <summary>What an attacker does more or less and what a victim gets through.</summary>
    private static int WithEffects(int points, Session victim, Session? attacker)
    {
        float factor = victim.TakenFactor * (attacker is not null && attacker != victim ? attacker.DamageFactor : 1);
        return factor == 1 ? points : (int)Math.Clamp(MathF.Round(points * factor), factor > 0 ? 1 : 0, ushort.MaxValue);
    }

    /// <summary>A bot fetches something and then does again what the mode wants from it.</summary>
    private void Detour(Session bot, Vector3 position, double seconds)
    {
        if (bot.Brain is null || !bot.Alive)
        {
            return;
        }

        bot.DetourTo = new BotGoal(m_Grid!.NearestPlace(position) ?? position, DetourMeters * 0.6f, Use: false, Hold: true);
        bot.DetourUntil = Tick + (uint)(seconds * Settings.TickRate);
    }

    private void ChooseGoal(Session bot)
    {
        if (bot.DetourUntil > Tick && (new Vector2(bot.State.Position.X, bot.State.Position.Z) - new Vector2(bot.DetourTo!.Position.X, bot.DetourTo.Position.Z)).Length() < DetourMeters)
        {
            bot.DetourUntil = 0;
        }

        bot.Brain!.Goal = AvoidWater(bot, bot.DetourUntil > Tick ? bot.DetourTo : bot.WantedGoal);
    }

    /// <summary>After the first surprise a bot gets along with swapped keys, like everybody else.</summary>
    private InputButtons Unconfused(Session bot, InputButtons buttons)
    {
        if (!bot.State.Effects.Inverted || Tick < bot.ConfusedUntil)
        {
            return buttons;
        }

        const InputButtons ways = InputButtons.Forward | InputButtons.Back | InputButtons.Left | InputButtons.Right;
        InputButtons Swap(InputButtons from, InputButtons to) => buttons.HasFlag(from) ? to : InputButtons.None;
        return (buttons & ~ways) | Swap(InputButtons.Forward, InputButtons.Back) | Swap(InputButtons.Back, InputButtons.Forward)
            | Swap(InputButtons.Left, InputButtons.Right) | Swap(InputButtons.Right, InputButtons.Left);
    }

    /// <summary>Bots aim at a body of the usual size. For another one they get a place that is as much lower or higher.</summary>
    private static Vector3 SeenPlace(Session session)
    {
        PlayerState state = session.State;
        return session.Form is DisguiseMessage form ? state.Position + new Vector3(0, MathF.Min((form.Size.Y * 0.5f) - (state.Height * 0.7f), state.Height * 0.28f), 0)
            : state.Effects.Size == 1 ? state.Position : state.Position + new Vector3(0, state.Height * 0.7f * (MathF.Min(state.Effects.Size, 1.4f) - 1), 0);
    }

    /// <summary>What there is to see of somebody, from the ground on.</summary>
    private static float SeenHeight(Session session) => session.Form?.Size.Y ?? session.State.Height;
}
