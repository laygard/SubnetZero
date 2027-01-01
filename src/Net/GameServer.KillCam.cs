using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using SubnetZero.Core;
using SubnetZero.ModApi;

namespace SubnetZero.Net;

/// <summary>
/// Replays of deaths. The server records what happens, cuts out what the killer saw and gives it only to those who may know it,
/// see <see cref="KillCamRules"/>. So a client can neither ask for more nor be asked to hide something.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>Shown after the death, so that one sees somebody fall. The replay is sent when this has happened.</summary>
    private const float AfterKillSeconds = 0.5f;
    private const float ShortAfterKillSeconds = 0.3f;

    /// <summary>Less than this before the shot is not worth a look.</summary>
    private const float ShortestClipSeconds = 0.4f;

    /// <summary>For the way to the player and the change of the picture.</summary>
    private const float ClipSlackSeconds = 0.15f;

    /// <summary>
    /// If the computer of the player falters, the replay falls behind and still has to reach the shot. Usually nobody waits for this: the player's
    /// game says at once when the replay is over. The short one must not take much longer than the normal wait.
    /// </summary>
    private const float ClipGraceSeconds = 1, ShortClipGraceSeconds = 0.4f;

    /// <summary>Whether somebody can be seen is looked up this often. In between it counts for the whole time.</summary>
    private const float SightSeconds = 0.25f;

    private readonly Queue<ReplayFrame> m_Replay = new();
    private readonly Queue<(uint Tick, GameEvent Event)> m_ReplayEvents = new();
    private readonly Queue<KillClipBlast> m_ReplayBlasts = new();
    private readonly List<(Session Watcher, uint Life, KillRecord Kill, uint SendTick, float Seconds, float After)> m_PendingClips = [];
    private ReplayFrame? m_LastFrame;
    private KillRecord? m_LastKill;
    private KillRecord? m_FinalKill;
    private uint m_FinalSendTick;

    /// <summary>Until then everybody watches the last kill, so nobody can be hurt.</summary>
    private uint m_FinalUntil;
    private ushort m_LastClip;

    private uint m_FinalFrom;

    /// <summary>Not yet in the tick of the kill itself: an explosion still hits everybody it reaches.</summary>
    private bool ShowsLastKill => m_FinalUntil > Tick && Tick > m_FinalFrom;

    private bool MayShowDeaths => KillCamRules.WhilePlaying(m_Mode, Settings.KillCam);

    private uint TicksOf(double seconds) => (uint)Math.Ceiling(seconds * Settings.TickRate);

    // ---------- Recording ----------

    /// <summary>At the end of a tick, in the same rhythm as the pictures for the players.</summary>
    private void RecordReplay()
    {
        if (Settings.KillCam == KillCamRules.Off || PlayerCount == 0)
        {
            m_Replay.Clear();
            m_ReplayEvents.Clear();
            m_ReplayBlasts.Clear();
            return;
        }

        if (Tick % (uint)Settings.SnapshotEveryTicks == 0)
        {
            m_Replay.Enqueue(m_LastFrame = new ReplayFrame(
                Tick,
                m_Sessions.Values.Where(session => session.Ready).ToDictionary(session => session.PlayerId, session => new ReplayPose(session.State, session.Life, session.Alive, session.Team, session.Costume, session.Alive && IsProtected(session), session.Worn.Count == 0 ? [] : SameAsBefore(session))),
                [.. m_Grenades.Where(grenade => grenade.Entity.Exists).Select(grenade => (grenade.Entity, grenade.Weapon)), .. m_Projectiles.Where(projectile => projectile.Entity.Exists).Select(projectile => (projectile.Entity, projectile.Weapon))]));
        }

        // Nothing new is made as long as nothing changes, and the clip only has to say it once.
        IReadOnlyList<WornMessage> SameAsBefore(Session session) =>
            m_Replay.Count > 0 && m_LastFrame?.Poses.GetValueOrDefault(session.PlayerId).Worn is { } before && before.SequenceEqual(session.Worn.Values) ? before : [.. session.Worn.Values];

        uint memory = TicksOf(Settings.KillCamSeconds + AfterKillSeconds + 0.5);
        while (m_Replay.TryPeek(out ReplayFrame? frame) && frame.Tick + memory < Tick)
        {
            m_Replay.Dequeue();
        }

        while (m_ReplayEvents.TryPeek(out var item) && item.Tick + memory < Tick)
        {
            m_ReplayEvents.Dequeue();
        }

        while (m_ReplayBlasts.TryPeek(out KillClipBlast blast) && blast.Tick + memory < Tick)
        {
            m_ReplayBlasts.Dequeue();
        }

        // Kept with its own pictures, because the end of a round can come much later.
        if (m_LastKill is { Frames: null } last && Tick >= last.Tick + TicksOf(AfterKillSeconds))
        {
            Keep(last);
        }
    }

    private void Keep(KillRecord kill)
    {
        kill.Frames = [.. m_Replay];
        kill.Events = [.. m_ReplayEvents];
        kill.Blasts = [.. m_ReplayBlasts];
    }

    // ---------- What is shown to whom ----------

    /// <summary>Has to be called before anything is taken away from the victim.</summary>
    private void PrepareKillCam(Session victim, Session? killer, string? weaponId, HitZone zone)
    {
        victim.KillCamUntil = 0;
        if (Settings.KillCam == KillCamRules.Off || killer is null || killer == victim)
        {
            return;
        }

        var kill = new KillRecord(
            Tick, killer.PlayerId, killer.Name, killer.Team, victim.PlayerId, victim.Name, victim.Team,
            weaponId is null ? byte.MaxValue : m_Weapons.NumberOf(weaponId), zone == HitZone.Head, killer.Alive ? killer.Life : null,
            (ushort)(killer.Alive ? Math.Clamp(killer.Health, 0, ushort.MaxValue) : 0), Vector3.Distance(killer.State.Position, victim.State.Position));
        if (KillCamRules.AtTheEnd(m_Mode, Settings.KillCam))
        {
            m_LastKill = kill;
        }

        if (victim.IsBot || victim.KillCam == KillCamWish.Off || !MayShowDeaths || m_Phase == MatchPhase.Result)
        {
            return;
        }

        bool isShort = victim.KillCam == KillCamWish.Short && m_Mode.Respawn;
        float after = isShort ? ShortAfterKillSeconds : AfterKillSeconds;
        float seconds = isShort ? MathF.Min(Settings.KillCamSeconds, Settings.RespawnSeconds - (after * 2) - ClipSlackSeconds) : Settings.KillCamSeconds;
        if (seconds < ShortestClipSeconds)
        {
            return;
        }

        uint sendTick = Tick + TicksOf(after);
        m_PendingClips.Add((victim, victim.Life, kill, sendTick, seconds, after));
        victim.KillCamUntil = sendTick + TicksOf(seconds + after + ClipSlackSeconds + (isShort ? ShortClipGraceSeconds : ClipGraceSeconds));
    }

    /// <summary>With the time for the replay, unless the player skips it.</summary>
    private uint RespawnTickOf(Session session) => Math.Max(session.RespawnTick, session.KillCamUntil);

    private void SkipKillCam(Session session)
    {
        session.KillCamUntil = 0;
        m_PendingClips.RemoveAll(clip => clip.Watcher == session);
    }

    public void ShowLastKill()
    {
        m_PendingClips.Clear();
        if (m_LastKill is null || !KillCamRules.AtTheEnd(m_Mode, Settings.KillCam))
        {
            return;
        }

        (m_FinalKill, m_LastKill) = (m_LastKill, null);
        m_FinalSendTick = Math.Max(Tick + 1, m_FinalKill.Tick + TicksOf(AfterKillSeconds));
        (m_FinalFrom, m_FinalUntil) = (Tick, m_FinalSendTick + 1);
    }

    /// <summary>A new round or match begins, the old one is not interesting any more.</summary>
    private void ForgetKills()
    {
        m_PendingClips.Clear();
        (m_LastKill, m_FinalKill, m_FinalUntil) = (null, null, 0);
        m_Replay.Clear();
        m_ReplayEvents.Clear();
        m_ReplayBlasts.Clear();
    }

    private void SendKillClips()
    {
        foreach (var pending in m_PendingClips.Where(clip => clip.SendTick <= Tick).ToList())
        {
            m_PendingClips.Remove(pending);
            // Somebody may have brought the player back in the meantime.
            if (!m_Sessions.ContainsValue(pending.Watcher) || pending.Watcher.Alive || pending.Watcher.Life != pending.Life)
            {
                continue;
            }

            Keep(pending.Kill);
            if (Cut(pending.Kill, pending.Seconds, pending.After, final: false) is KillClip clip)
            {
                SendClip(clip, [pending.Watcher]);
            }
            else
            {
                pending.Watcher.KillCamUntil = 0;
            }
        }

        if (m_FinalKill is not KillRecord last || Tick < m_FinalSendTick)
        {
            return;
        }

        m_FinalKill = null;
        if (last.Frames is null)
        {
            Keep(last);
        }

        // Only as much as fits before the next round begins.
        float room = m_PhaseEndTick == 0 ? float.MaxValue : (((float)m_PhaseEndTick - Tick) * m_TickSeconds) - AfterKillSeconds - (ClipSlackSeconds * 2) - ShortClipGraceSeconds;
        float seconds = MathF.Min(Settings.KillCamSeconds, room);
        List<Session> watchers = m_Sessions.Values.Where(session => session is { Ready: true, IsBot: false } && session.KillCam != KillCamWish.Off).ToList();
        if (seconds < ShortestClipSeconds || watchers.Count == 0 || Cut(last, seconds, AfterKillSeconds, final: true) is not KillClip final)
        {
            m_FinalUntil = 0;
            return;
        }

        m_FinalUntil = Tick + TicksOf(final.Seconds + ClipSlackSeconds + ShortClipGraceSeconds);
        SendClip(final, watchers);
    }

    private void SendClip(KillClip clip, IReadOnlyList<Session> watchers)
    {
        byte[][] parts = clip.Write().Chunk(KillClipPart.Size).ToArray();
        m_LastClip++;
        for (int i = 0; i < parts.Length; i++)
        {
            var part = new KillClipPart(m_LastClip, (ushort)i, (ushort)parts.Length, parts[i]);
            foreach (Session watcher in watchers)
            {
                SendTo(watcher, part);
            }
        }
    }

    // ---------- Cutting ----------

    /// <summary>What the killer saw. Null if there is not enough of it, for example right after the killer came into the game.</summary>
    private KillClip? Cut(KillRecord kill, float before, float after, bool final)
    {
        uint from = kill.Tick - Math.Min(kill.Tick, TicksOf(before));
        uint to = kill.Tick + TicksOf(after);
        List<ReplayFrame> frames = kill.Frames!.Where(frame => frame.Tick >= from && frame.Tick <= to).ToList();
        // A grenade can kill after its owner has died. Then it is about the life in which it was thrown.
        uint? life = kill.KillerLife ?? frames.Select(frame => frame.Poses.TryGetValue(kill.Killer, out ReplayPose pose) && pose.Alive ? (uint?)pose.Life : null).FirstOrDefault(entry => entry is not null);
        ReplayPose? KillerIn(ReplayFrame frame) => frame.Poses.TryGetValue(kill.Killer, out ReplayPose pose) && pose.Alive && pose.Life == life ? pose : null;
        frames = frames.SkipWhile(frame => KillerIn(frame) is null).ToList();
        if (frames.Count == 0 || frames[0].Tick + TicksOf(ShortestClipSeconds) > kill.Tick)
        {
            return null;
        }

        var views = new KillClipView[frames.Count];
        for (int i = 0; i < frames.Count; i++)
        {
            // If the killer dies as well, the picture stays where it was.
            views[i] = KillerIn(frames[i]) is ReplayPose pose ? ViewOf(pose.State) : views[i - 1];
        }

        List<KillClipPlayer> players = frames.SelectMany(frame => frame.Poses.Keys).Distinct().Where(id => id != kill.Killer)
            .Select(id => Watch(id, frames, views, always: id == kill.Victim)).Where(player => player.Moments.Any(moment => moment is not null)).Take(byte.MaxValue).ToList();
        HashSet<ushort> seen = [.. players.Select(player => player.Id), kill.Killer];
        return new KillClip
        {
            Killer = kill.Killer, KillerName = kill.KillerName, KillerTeam = kill.KillerTeam,
            Victim = kill.Victim, VictimName = kill.VictimName, VictimTeam = kill.VictimTeam,
            Weapon = kill.Weapon, Headshot = kill.Headshot, KillerHealth = kill.KillerHealth, Distance = kill.Distance, Final = final,
            TickRate = Settings.TickRate, Step = Settings.SnapshotEveryTicks, FirstTick = frames[0].Tick, KillTick = kill.Tick,
            Views = views, Players = players,
            Things = frames.SelectMany(frame => frame.Things).DistinctBy(thing => thing.Entity).Take(byte.MaxValue)
                .Select(thing => new KillClipThing(thing.Weapon, thing.Entity.Description.Rotation, frames.ConvertAll(frame => frame.PlaceOf(thing.Entity)))).ToList(),
            Events = kill.Events!.Where(entry => entry.Tick >= frames[0].Tick && entry.Tick <= to && IsKnownIn(entry.Event, entry.Tick)).Select(entry => (entry.Tick, entry.Event with { From = null })).ToList(),
            Blasts = kill.Blasts!.Where(blast => blast.Tick >= frames[0].Tick && blast.Tick <= to).Take(byte.MaxValue).ToList(),
        };

        // A shot of somebody who cannot be seen would give away where he is.
        bool IsKnownIn(in GameEvent item, uint tick)
        {
            ushort shooter = item.ShooterId;
            if (item.IsHit)
            {
                return (shooter == kill.Killer || item.VictimId == kill.Victim) && seen.Contains(item.VictimId) && (shooter == 0 || seen.Contains(shooter));
            }

            int index = Math.Clamp((int)((tick - frames[0].Tick) / (uint)Settings.SnapshotEveryTicks), 0, frames.Count - 1);
            return shooter == kill.Killer || players.FirstOrDefault(player => player.Id == shooter)?.Moments[index] is not null;
        }
    }

    private KillClipView ViewOf(in PlayerState state) => new(
        state.Position, state.Yaw + state.RecoilOffset.X, state.Pitch + state.RecoilOffset.Y, state.Crouching, state.OnGround, state.Zoomed, state.Active.Weapon, state.AimShare,
        state.ReloadTicks, m_Weapons[state.Active.Weapon] is { SpinUpSeconds: > 0 } heavy ? state.SpinTicks / (float)heavy.SpinUpTicks(Settings.TickRate) : 0,
        (byte)Math.Clamp((int)state.Active.Magazine, 0, byte.MaxValue)) { Shield = ShieldLook.Of(state, m_Weapons), Torch = state.Torch };

    /// <param name="always">The victim is part of the story, even behind a wall.</param>
    private KillClipPlayer Watch(ushort id, List<ReplayFrame> frames, KillClipView[] views, bool always)
    {
        int part = Math.Max(1, (int)(SightSeconds * Settings.TickRate / Settings.SnapshotEveryTicks));
        bool[] sight = new bool[(frames.Count / part) + 1];
        for (int i = 0; i < sight.Length; i++)
        {
            int middle = Math.Min((i * part) + (part / 2), frames.Count - 1);
            sight[i] = always || (frames[middle].Poses.TryGetValue(id, out ReplayPose pose) && pose.Alive && CouldSee(views[middle], pose.State));
        }

        DisguiseMessage? disguise = null;
        var moments = new PlayerSnapshot?[frames.Count];
        for (int i = 0; i < frames.Count; i++)
        {
            int at = i / part;
            // A little earlier and later as well, so that nobody appears out of nothing.
            bool visible = sight[at] || (at > 0 && sight[at - 1]) || (at + 1 < sight.Length && sight[at + 1]);
            if (visible && frames[i].Poses.TryGetValue(id, out ReplayPose pose))
            {
                PlayerState state = pose.State;
                // Whoever was a hen for a moment is shown as what it was in the end.
                disguise = pose.Alive ? pose.Costume : disguise;
                moments[i] = new PlayerSnapshot(id, state.Position, state.Yaw, state.Pitch, state.Crouching, pose.Alive, pose.Team, pose.Protected, state.Active.Weapon, pose.Alive && state.ReloadTicks > 0)
                {
                    Shield = ShieldLook.Of(state, m_Weapons), Size = state.Effects.Size, Worn = pose.Worn, Torch = pose.Alive && pose.Costume is null && state.Torch,
                };
            }
        }

        return new KillClipPlayer(id, disguise, moments);
    }

    private bool CouldSee(in KillClipView view, in PlayerState target)
    {
        Vector3 eye = view.Position + new Vector3(0, (view.Crouching ? PlayerState.CrouchingHeight : PlayerState.StandingHeight) - PlayerState.EyeBelowTop, 0);
        foreach (float height in stackalloc[] { 0.92f, 0.5f })
        {
            if (m_Map.IsFreeLine(eye, target.Position + new Vector3(0, target.Height * height, 0) - eye))
            {
                return true;
            }
        }

        return false;
    }

    private readonly record struct ReplayPose(PlayerState State, uint Life, bool Alive, byte Team, DisguiseMessage? Costume, bool Protected, IReadOnlyList<WornMessage> Worn);

    private sealed class ReplayFrame
    {
        private readonly Dictionary<Entity, Vector3> m_Places;

        public ReplayFrame(uint tick, Dictionary<ushort, ReplayPose> poses, IReadOnlyList<(Entity Entity, byte Weapon)> things)
        {
            (Tick, Poses, Things) = (tick, poses, things);
            m_Places = things.ToDictionary(thing => thing.Entity, thing => thing.Entity.Position);
        }

        public uint Tick { get; }
        public Dictionary<ushort, ReplayPose> Poses { get; }
        public IReadOnlyList<(Entity Entity, byte Weapon)> Things { get; }

        public Vector3? PlaceOf(Entity entity) => m_Places.TryGetValue(entity, out Vector3 place) ? place : null;
    }

    /// <param name="KillerLife">Null if the killer was already dead.</param>
    private sealed record KillRecord(
        uint Tick, ushort Killer, string KillerName, byte KillerTeam, ushort Victim, string VictimName, byte VictimTeam, byte Weapon, bool Headshot, uint? KillerLife, ushort KillerHealth, float Distance)
    {
        public IReadOnlyList<ReplayFrame>? Frames { get; set; }
        public IReadOnlyList<(uint Tick, GameEvent Event)>? Events { get; set; }
        public IReadOnlyList<KillClipBlast>? Blasts { get; set; }
    }
}
