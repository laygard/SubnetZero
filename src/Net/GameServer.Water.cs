using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using SubnetZero.Core;

namespace SubnetZero.Net;

/// <summary>Water that rises over some maps, and what happens to those who stay below it.</summary>
public sealed partial class GameServer
{
    /// <summary>Breath comes back so many times faster than it goes.</summary>
    private const float BreatheIn = 4;
    private const float DrownStepSeconds = 1;

    /// <summary>Who was hit by somebody so shortly before going under did not drown by accident.</summary>
    private const float PushedUnderSeconds = 8;

    /// <summary>Deep enough to put out burning clothes.</summary>
    private const float WetDepth = 0.6f;

    /// <summary>With less water above the ground a place still counts as dry.</summary>
    private const float DampMeters = 0.3f;

    /// <summary>Nobody starts where the water comes within this time.</summary>
    private const float SpawnAheadSeconds = 20;

    /// <summary>So early bots begin to climb.</summary>
    private const float BotAheadSeconds = 25;

    /// <summary>A place bots climb to should not be the next one that floods.</summary>
    private const float BotStaySeconds = 60;
    private const float BotFlightMeters = 7;
    private const int BotFlightChoices = 12;

    /// <summary>What the clock of the water shows while a mode still waits for players.</summary>
    private const string WaitingPhase = "waiting";

    private double m_WaterSeconds;
    private WaterMoment? m_Water;
    private WaterPhase? m_ToldWater;

    /// <summary>Null on maps without water, and if the rules say so.</summary>
    private WaterPlan? Plan => Settings.Water ? m_Map.Water : null;

    /// <summary>Height of the surface, far below everything if there is none.</summary>
    public float WaterLevel => m_Water?.Level ?? float.NegativeInfinity;

    /// <summary>What the water does, for the display and for tests.</summary>
    public WaterMoment? Water => m_Water;

    /// <summary>Jumps to a moment. For tests and pictures.</summary>
    internal void SetWaterClock(double seconds) => m_WaterSeconds = seconds;

    /// <summary>The highest the water stands from now on until in so many seconds.</summary>
    public float WaterWithin(float seconds)
    {
        if (Plan is not WaterPlan plan)
        {
            return float.NegativeInfinity;
        }

        WaterMoment now = MomentAt(plan, 0);
        // Rises and falls are longer than any look ahead, so both ends are enough. Only a low place in between could be missed.
        return MathF.Max(now.Level, MomentAt(plan, seconds).Level);
    }

    private WaterMoment MomentAt(WaterPlan plan, float ahead)
    {
        float speed = Settings.WaterSpeed / 100;
        WaterMoment moment = plan.At(m_WaterSeconds + (ahead * speed), toTheEnd: !m_Mode.Respawn);
        return moment with { Speed = moment.Speed * speed, Next = moment.Next / speed };
    }

    /// <summary>A new round or map: everything is dry again.</summary>
    private void ResetWater()
    {
        m_WaterSeconds = 0;
        m_Water = Plan is WaterPlan plan ? MomentAt(plan, 0) : null;
        TellWater(null);
    }

    private void UpdateWater()
    {
        if (Plan is not WaterPlan plan)
        {
            if (m_Water is not null)
            {
                ResetWater();
            }
        }
        else
        {
            m_WaterSeconds = m_PhaseName == WaitingPhase ? 0 : m_WaterSeconds + (m_TickSeconds * Settings.WaterSpeed / 100);
            m_Water = MomentAt(plan, 0);
            if (m_Water.Value.Phase != m_ToldWater)
            {
                TellWater(null);
            }
        }

        foreach (Session session in m_Sessions.Values)
        {
            session.State.WaterLevel = WaterLevel;
            session.State.WaterSpeed = m_Water?.Speed ?? 0;
        }
    }

    /// <param name="session">Null for everybody.</param>
    private void TellWater(Session? session)
    {
        var message = new WaterMessage(m_Water?.Phase ?? WaterPhase.Still, m_Water?.Next ?? 0);
        if (session is null)
        {
            m_ToldWater = m_Water?.Phase;
            SendToAll(message);
        }
        else if (m_Water is not null)
        {
            SendTo(session, message);
        }
    }

    /// <summary>Breath runs out below the surface, and life after it.</summary>
    private void Breathe(Session session)
    {
        if (!session.Alive || m_Water is null || !session.State.HeadUnderWater)
        {
            (session.DivedTick, session.DrownedFor) = (0, 0);
            session.Air = MathF.Min(Settings.AirSeconds, session.Air + (m_TickSeconds * BreatheIn));
            return;
        }

        session.DivedTick = session.DivedTick == 0 ? Tick : session.DivedTick;
        if (m_Phase == MatchPhase.Result || IsProtected(session))
        {
            return;
        }

        session.Air = MathF.Max(0, session.Air - m_TickSeconds);
        session.DrownedFor = session.Air > 0 ? 0 : session.DrownedFor + m_TickSeconds;
        if (session.DrownedFor >= DrownStepSeconds)
        {
            session.DrownedFor -= DrownStepSeconds;
            bool pushed = session.LastEnemy is not null && m_Sessions.ContainsValue(session.LastEnemy)
                && session.LastEnemyTick + (PushedUnderSeconds * Settings.TickRate) >= session.DivedTick;
            Damage(session, pushed ? session.LastEnemy : null, Math.Max(1, (int)MathF.Ceiling(Settings.MaxHealth * DrownStepSeconds / Settings.DrownSeconds)), byte.MaxValue, HitZone.Drowned);
        }
    }

    /// <summary>Starting points above the water, or the highest ones if there are none.</summary>
    private IReadOnlyList<SpawnPoint> Dry(IReadOnlyList<SpawnPoint> spawns)
    {
        if (Plan is null)
        {
            return spawns;
        }

        float water = WaterWithin(SpawnAheadSeconds);
        List<SpawnPoint> dry = Above(spawns, water);
        if (dry.Count == 0)
        {
            // The group has none up there.
            dry = Above(m_Map.Spawns, water);
        }

        float top = m_Map.Spawns.Max(spawn => spawn.Position.Y);
        return dry.Count > 0 ? dry : m_Map.Spawns.Where(spawn => spawn.Position.Y > top - 1).ToList();
    }

    private static List<SpawnPoint> Above(IReadOnlyList<SpawnPoint> spawns, float water) => spawns.Where(spawn => spawn.Position.Y + DampMeters > water).ToList();

    /// <summary>Nobody walks to a place that is under water. With water below the feet it goes up, whatever the mode wants.</summary>
    private BotGoal? AvoidWater(Session bot, BotGoal? goal)
    {
        BotBrain brain = bot.Brain!;
        if (Plan is null)
        {
            brain.DryFrom = float.NegativeInfinity;
            return goal;
        }

        float soon = WaterWithin(BotAheadSeconds) - DampMeters;
        brain.DryFrom = soon;
        if (bot.State.Position.Y > soon)
        {
            bot.DryGoal = null;
            return goal is not null && goal.Position.Y <= soon ? null : goal;
        }

        if (goal is not null && goal.Position.Y > soon)
        {
            bot.DryGoal = null;
            return goal with { Hold = true, Hurry = true };
        }

        if (bot.DryGoal is null || bot.DryGoal.Position.Y <= soon)
        {
            float later = WaterWithin(BotStaySeconds) - DampMeters;
            Vector3[] places = m_Grid!.Places.Where(place => place.Y > later && place.Y < later + BotFlightMeters).ToArray();
            places = places.Length > 0 ? places : m_Grid.Places.Where(place => place.Y > soon).ToArray();
            bot.DryGoal = places.Length == 0 ? null
                : new BotGoal(m_Random.GetItems(places, BotFlightChoices).MinBy(place => Vector3.DistanceSquared(place, bot.State.Position)), 1.5f, Use: false, Hold: true, Hurry: true);
        }

        return bot.DryGoal;
    }
}
