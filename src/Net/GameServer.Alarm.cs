using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using SubnetZero.Core;

namespace SubnetZero.Net;

/// <summary>The red alarm of a map: a charge starts it, and everybody can switch it on and off with the buttons on the walls.</summary>
public sealed partial class GameServer
{
    private const string ChargePhase = "planted";
    private const float ButtonMeters = 1.9f;

    /// <summary>Cosine of the angle within which a button counts as looked at.</summary>
    private const float ButtonView = 0.88f;

    /// <summary>Somebody who hammers on a button must not fill the network.</summary>
    private const float ButtonPauseSeconds = 0.4f;

    private const float HintPauseSeconds = 0.2f;
    private const string HintKey = "alarm";
    private const string HintText = "alarm.button";
    private const string HintAlways = "alarm.always";
    private const string ClickSound = "base:assets/sounds/trap_click.wav";
    private const float ClickMeters = 12;

    private readonly HashSet<ushort> m_AtButton = [];
    private uint m_ButtonTick;
    private bool m_ToldAlways;

    /// <summary>For tests.</summary>
    public bool Alarm { get; private set; }

    /// <summary>Whether the host wants it to go on for the whole match.</summary>
    private bool AlarmAlways => Settings.PermanentAlarm && m_Map.Light.RedAlert;

    private void SetAlarm(bool on)
    {
        if (on != Alarm)
        {
            Alarm = on;
            SendToAll(new AlarmMessage(on, m_ToldAlways));
        }
    }

    private void TellAlarm(Session session)
    {
        if (Alarm)
        {
            SendTo(session, new AlarmMessage(true, m_ToldAlways));
        }
    }

    /// <summary>Starts with the charge and ends with it.</summary>
    private void FollowCharge(string phase)
    {
        if (m_Map.Light.RedAlert && !AlarmAlways)
        {
            SetAlarm(phase == ChargePhase);
        }
    }

    /// <summary>True if the player has pressed a button.</summary>
    private bool PressAlarm(Session session)
    {
        if (!SeesButton(session))
        {
            return false;
        }

        if (Tick >= m_ButtonTick)
        {
            m_ButtonTick = Tick + (uint)(ButtonPauseSeconds * Settings.TickRate);
            if (!AlarmAlways)
            {
                SetAlarm(!Alarm);
            }

            foreach (Session other in m_Sessions.Values)
            {
                float away = Vector3.Distance(other.State.Position, session.State.Position);
                if (away < ClickMeters)
                {
                    other.PlaySound(ClickSound, 1 - (away / ClickMeters));
                }
            }
        }

        return true;
    }

    private bool SeesButton(Session session)
    {
        Vector3 eye = session.State.EyePosition, view = PlayerState.DirectionFromAngles(session.State.Yaw, session.State.Pitch);
        return session.Alive && m_Map.AlarmButtons.Any(button => Vector3.Distance(button, eye) < ButtonMeters && Vector3.Dot(Vector3.Normalize(button - eye), view) > ButtonView);
    }

    /// <summary>In every tick, because the map and the rules can change at any time.</summary>
    private void KeepAlarm()
    {
        if (AlarmAlways != m_ToldAlways)
        {
            m_ToldAlways = AlarmAlways;
            Alarm = !m_ToldAlways;
            SetAlarm(m_ToldAlways);
        }
        else if (m_ToldAlways)
        {
            SetAlarm(true);
        }
    }

    /// <summary>Whoever looks at a button reads what it does.</summary>
    private void ShowButtonHints()
    {
        if (m_Map.AlarmButtons.Count == 0 || Tick % (uint)MathF.Max(1, HintPauseSeconds * Settings.TickRate) != 0)
        {
            return;
        }

        foreach (Session session in m_Sessions.Values.Where(session => !session.IsBot))
        {
            if (SeesButton(session) ? m_AtButton.Add(session.PlayerId) : m_AtButton.Remove(session.PlayerId))
            {
                session.Hud(HintKey, m_AtButton.Contains(session.PlayerId) ? AlarmAlways ? HintAlways : HintText : "");
            }
        }
    }
}
