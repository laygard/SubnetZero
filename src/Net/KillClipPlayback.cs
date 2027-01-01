using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using SubnetZero.Core;
using SubnetZero.ModApi;

namespace SubnetZero.Net;

/// <summary>Plays a <see cref="KillClip"/>: everything between two frames is blended, everything that happened once comes at its time.</summary>
public sealed class KillClipPlayback
{
    private const float TeleportDistance = 3;

    private readonly KillClip m_Clip;
    private readonly WeaponCatalog m_Weapons;
    private readonly List<(KillClipThing Thing, RemoteEntity Entity)> m_Things;
    private int m_NextEvent;
    private int m_NextBlast;

    public KillClipPlayback(KillClip clip, WeaponCatalog weapons)
    {
        m_Clip = clip;
        m_Weapons = weapons;
        ushort id = ushort.MaxValue;
        m_Things = clip.Things.Where(thing => thing.Weapon < weapons.All.Count).Select(thing => (thing, new RemoteEntity(new EntityMessage(
            id--, "sphere", ModelOf(weapons[thing.Weapon]) ?? "", new Vector3(0.09f), "#4a5240", thing.Places.FirstOrDefault(place => place is not null) ?? default, thing.Rotation)))).ToList();
    }

    public KillClip Clip => m_Clip;

    /// <summary>Since the start of the clip.</summary>
    public float Seconds { get; private set; }

    public bool IsOver => Seconds >= m_Clip.Seconds;

    /// <summary>0 to 1.</summary>
    public float Progress => m_Clip.Seconds <= 0 ? 1 : Math.Clamp(Seconds / m_Clip.Seconds, 0, 1);

    /// <summary>Whether the victim has already been hit.</summary>
    public bool IsAfterKill => TickNow >= m_Clip.KillTick;

    /// <summary>Negative before it.</summary>
    public float SecondsAfterKill => (float)((TickNow - m_Clip.KillTick) / m_Clip.TickRate);

    private double Frame => Seconds * (double)m_Clip.TickRate / m_Clip.Step;

    private double TickNow => m_Clip.FirstTick + (Frame * m_Clip.Step);

    /// <summary>A picture that takes longer than this is a stutter. The replay waits for it instead of jumping over the shot.</summary>
    private const double LongestStep = 0.1;
    private const double CatchUp = 1.4;

    private double? m_Began;
    private double m_Before;

    /// <summary>Seconds that the replay may be late, less than the server waits.</summary>
    public double Patience { get; init; } = 0.35;

    public void Advance(float seconds) => Seconds += Math.Max(0, seconds);

    /// <summary>
    /// Goes on with the time on the wall. After a stutter it continues where it was and catches up a little faster than usual, because the
    /// server does not wait for long. Only very far behind it jumps.
    /// </summary>
    /// <param name="now">Any clock, in seconds.</param>
    public void Follow(double now)
    {
        if (m_Began is null)
        {
            (m_Began, m_Before) = (now - Seconds, now);
            return;
        }

        double due = now - m_Began.Value;
        double step = Math.Min(now - m_Before, LongestStep);
        m_Before = now;
        double next = due - Seconds - step > 0.01 ? Math.Min(Seconds + (step * CatchUp), due) : due;
        Seconds = (float)Math.Max(Seconds, Math.Max(next, due - Patience));
    }

    /// <summary>The state of the killer, as far as it can be seen.</summary>
    public PlayerState View
    {
        get
        {
            (int index, int next, float blend) = Between(m_Clip.Views.Count);
            KillClipView from = m_Clip.Views[index];
            KillClipView to = m_Clip.Views[next];
            Vector3 way = to.Position - from.Position;
            bool jumps = way.Length() > TeleportDistance;
            blend = jumps ? 0 : blend;
            byte weapon = from.Weapon < m_Weapons.All.Count ? from.Weapon : (byte)0;
            // Everything is in one slot, whichever it was.
            var held = new WeaponSlot(weapon, from.Magazine, 0);
            var state = new PlayerState
            {
                Position = from.Position + (way * blend),
                Velocity = jumps ? Vector3.Zero : way * m_Clip.TickRate / m_Clip.Step,
                Yaw = from.Yaw + (MathF.IEEERemainder(to.Yaw - from.Yaw, MathF.Tau) * blend),
                Pitch = from.Pitch + ((to.Pitch - from.Pitch) * blend),
                Crouching = from.Crouching,
                OnGround = from.OnGround,
                Zoomed = from.Zoomed,
                Torch = from.Torch,
                AimShare = from.AimShare + ((to.AimShare - from.AimShare) * blend),
                ReloadTicks = from.ReloadTicks,
                SpinTicks = (ushort)(from.Spin * m_Weapons[weapon].SpinUpTicks(m_Clip.TickRate)),
                Primary = held,
                Secondary = held,
                Melee = held,
                ActiveSlot = (byte)Math.Clamp(m_Weapons[weapon].Slot, 1, 3),
                Modifiers = MovementModifiers.None,
            };
            if (from.Shield.Exists && from.Shield.Weapon < m_Weapons.All.Count && m_Weapons[from.Shield.Weapon].Shield is ShieldInfo shield)
            {
                state.Primary = new WeaponSlot(from.Shield.Weapon, 0, (short)MathF.Ceiling(shield.WindowHealth * (1 - (from.Shield.Cracks / (float)ShieldHandling.MostCracks))));
                state.ShieldRaised = from.Shield.Raised + ((to.Shield.Raised - from.Shield.Raised) * blend);
            }

            return state;
        }
    }

    /// <summary>Everybody the killer could see at this moment.</summary>
    public IReadOnlyList<PlayerSnapshot> Players
    {
        get
        {
            var result = new List<PlayerSnapshot>();
            foreach (KillClipPlayer player in m_Clip.Players)
            {
                (int index, int next, float blend) = Between(player.Moments.Count);
                if (player.Moments[index] is not PlayerSnapshot earlier)
                {
                    continue;
                }

                if (player.Moments[next] is not PlayerSnapshot later || later.Alive != earlier.Alive || Vector3.Distance(earlier.Position, later.Position) > TeleportDistance)
                {
                    result.Add(earlier);
                    continue;
                }

                result.Add(earlier with
                {
                    Position = Vector3.Lerp(earlier.Position, later.Position, blend),
                    Yaw = earlier.Yaw + (MathF.IEEERemainder(later.Yaw - earlier.Yaw, MathF.Tau) * blend),
                    Pitch = earlier.Pitch + ((later.Pitch - earlier.Pitch) * blend),
                    Size = earlier.Size + ((later.Size - earlier.Size) * blend),
                    Shield = earlier.Shield with { Raised = earlier.Shield.Raised + ((later.Shield.Raised - earlier.Shield.Raised) * blend) },
                });
            }

            return result;
        }
    }

    public DisguiseMessage? DisguiseOf(ushort playerId) => m_Clip.Players.FirstOrDefault(player => player.Id == playerId)?.Disguise;

    /// <summary>What flies through the air at this moment.</summary>
    public IReadOnlyList<RemoteEntity> Things
    {
        get
        {
            var result = new List<RemoteEntity>();
            foreach ((KillClipThing thing, RemoteEntity entity) in m_Things)
            {
                (int index, int next, float blend) = Between(thing.Places.Count);
                if (thing.Places[index] is Vector3 from)
                {
                    entity.Place(thing.Places[next] is Vector3 to ? Vector3.Lerp(from, to, blend) : from);
                    result.Add(entity);
                }
            }

            return result;
        }
    }

    /// <summary>The next shot or hit whose time has come.</summary>
    public bool TryGetEvent(out GameEvent item)
    {
        bool due = m_NextEvent < m_Clip.Events.Count && m_Clip.Events[m_NextEvent].Tick <= TickNow;
        item = due ? m_Clip.Events[m_NextEvent++].Event : default;
        return due;
    }

    public bool TryGetBlast(out KillClipBlast blast)
    {
        bool due = m_NextBlast < m_Clip.Blasts.Count && m_Clip.Blasts[m_NextBlast].Tick <= TickNow;
        blast = due ? m_Clip.Blasts[m_NextBlast++] : default;
        return due;
    }

    private static string? ModelOf(Weapon weapon) => weapon.Projectile?.Model ?? weapon.Model;

    private (int Index, int Next, float Blend) Between(int count)
    {
        int index = Math.Clamp((int)Frame, 0, count - 1);
        return (index, Math.Min(index + 1, count - 1), Math.Clamp((float)(Frame - index), 0, 1));
    }
}
