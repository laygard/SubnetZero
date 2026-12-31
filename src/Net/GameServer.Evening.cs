using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using SubnetZero.Core;

namespace SubnetZero.Net;

/// <summary>Counts for the awards of the evening and shows them to everybody.</summary>
public sealed partial class GameServer
{
    /// <summary>Slower than this is standing still.</summary>
    private const float StillSpeed = 0.3f;

    /// <summary>More in one tick is no running, but another place given by a script.</summary>
    private const float LongestStep = 1;

    /// <summary>The same one for all servers that follow each other on this computer.</summary>
    public Evening Evening { get; init; } = new();

    /// <summary>The awards are shown when this match is over, instead of the result.</summary>
    public bool ShowsEveningAfterMatch { get; private set; }

    /// <summary>The running match counts already, unless that would give away a secret.</summary>
    public EveningSummary SummarizeEvening() => EveningAwards.Summarize(Evening.Count(!KillsAreSecret), Evening.Matches, Evening.Seconds);

    /// <param name="afterMatch">Waits for the end of the match and gives everybody enough time to read.</param>
    /// <returns>False if there is nothing to show yet.</returns>
    public bool ShowEvening(bool afterMatch)
    {
        if (afterMatch && m_Phase == MatchPhase.Running)
        {
            ShowsEveningAfterMatch = true;
            return true;
        }

        EveningSummary summary = SummarizeEvening();
        if (summary.Rows.Count == 0)
        {
            return false;
        }

        if (m_Phase == MatchPhase.Result)
        {
            // The next match waits until everybody has seen them.
            m_PhaseEndTick = Math.Max(m_PhaseEndTick, Tick + (uint)MathF.Ceiling(Settings.EveningSeconds * Settings.TickRate));
        }

        SendToAll(new EveningMessage(summary.Matches, summary.Minutes, summary.Rows));
        SendToAll(new EveningAwardsMessage(summary.Awards, Settings.EveningSeconds));
        return true;
    }

    public void CancelEvening() => ShowsEveningAfterMatch = false;

    /// <summary>Bots are not people. Neither are they on the list.</summary>
    private Tally? TallyOf(Session? session) => session is null || session.IsBot ? null : Evening.Of(KeyOf(session), session.Name);

    /// <summary>Two games on the same computer share their key, then only the first one has it.</summary>
    private static string KeyOf(Session session) => session.EveningKey ??= session.PlayerKey != 0 ? $"{session.PlayerKey:x}" : $"name:{session.Name}";

    private void CountMatch(ushort winner)
    {
        bool byTeam = m_Mode.HasTeams && !m_Mode.PlayerWins;
        Evening.FinishMatch(m_Sessions.Values.Where(session => session is { Ready: true, IsBot: false })
            .Select(session => (KeyOf(session), session.Name, winner != 0 && (byTeam ? session.Team : session.PlayerId) == winner)));
    }

    private void TellEvening()
    {
        if (ShowsEveningAfterMatch)
        {
            ShowsEveningAfterMatch = false;
            ShowEvening(afterMatch: false);
        }
    }

    private void NoteShot(Session shooter, Weapon weapon)
    {
        if (weapon.Class != WeaponClass.Melee)
        {
            TallyOf(shooter)?.Add(Deed.Shots);
        }
    }

    private void NoteHit(byte weapon, Session victim, Session? attacker)
    {
        if (m_Burning || attacker is null)
        {
            return;
        }

        if (attacker == victim)
        {
            TallyOf(attacker)?.Add(Deed.SelfHits);
        }
        else if (m_Mode.HasTeams && attacker.Team == victim.Team)
        {
            TallyOf(attacker)?.Add(Deed.TeamHits);
        }
        else if (weapon < m_Weapons.All.Count && m_Weapons[weapon] is { Class: not WeaponClass.Melee, IsGrenade: false })
        {
            TallyOf(attacker)?.Add(Deed.ShotHits);
        }
    }

    private void NoteDeath(Session victim, Session? killer, string? weaponId, HitZone zone, bool enemy)
    {
        if (TallyOf(victim) is Tally dead)
        {
            dead.Die();
            if (zone == HitZone.Drowned)
            {
                dead.Add(Deed.Drownings);
            }
            else if (killer is null && weaponId is null && (zone == HitZone.Legs || victim.State.Position.Y < KillHeight))
            {
                dead.Add(Deed.Falls);
            }

            if (enemy && killer!.IsBot)
            {
                dead.Add(Deed.KilledByBots);
            }
        }

        if (!enemy || TallyOf(killer) is not Tally tally)
        {
            return;
        }

        tally.Kill();
        if (!victim.IsBot)
        {
            tally.Victims[KeyOf(victim)] = tally.Victims.GetValueOrDefault(KeyOf(victim)) + 1;
        }

        // Somebody who was pushed into the water was not hit by any weapon.
        if (weaponId is null || zone == HitZone.Drowned)
        {
            return;
        }

        Weapon weapon = m_Weapons[m_Weapons.NumberOf(weaponId)];
        if (zone == HitZone.Head)
        {
            tally.Add(Deed.Headshots);
        }

        if (weapon.IsGrenade)
        {
            tally.Add(Deed.GrenadeKills);
        }
        else if (weapon.Class == WeaponClass.Melee && !weapon.IsThrown)
        {
            tally.Add(Deed.MeleeKills);
        }
        else
        {
            tally.Add(Deed.FarthestKill, Vector3.Distance(killer!.State.Position, victim.State.Position));
        }
    }

    /// <param name="from">Where the player was before this step.</param>
    private void NoteStep(Session session, Vector3 from)
    {
        // Nobody can help standing still while a round has not begun.
        if (m_Phase != MatchPhase.Running || session.State.Frozen || TallyOf(session) is not Tally tally)
        {
            return;
        }

        Vector3 way = session.State.Position - from;
        float length = new Vector2(way.X, way.Z).Length();
        tally.Add(Deed.AliveSeconds, m_TickSeconds);
        if (length < StillSpeed * m_TickSeconds)
        {
            tally.Add(Deed.StillSeconds, m_TickSeconds);
        }
        else if (length < LongestStep)
        {
            tally.Add(Deed.Meters, length);
        }
    }
}
