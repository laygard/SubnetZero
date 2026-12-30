using System;
using System.Linq;
using System.Numerics;
using SubnetZero.Core;

namespace SubnetZero.Net;

/// <summary>The way of the one bullet that has killed. Everything comes from a <see cref="KillClip"/>, so it tells nothing new.</summary>
/// <param name="From">The eye of the killer at the moment of the shot.</param>
/// <param name="To">Where it has reached the victim.</param>
/// <param name="Side">Where it came from as the victim stood, clockwise from straight ahead, see <see cref="HitDirection.OnScreen"/>. Null from right above or below.</param>
/// <param name="Rise">How far from above it came, in radians. Negative from below.</param>
public readonly record struct KillShot(Vector3 From, Vector3 To, float? Side, float Rise)
{
    private const float BodyRadius = 0.25f;
    private const float HeadShare = 0.92f, BodyShare = 0.6f;

    /// <summary>A bolt is a little slower than at the start, and hits the front of a body.</summary>
    private const float FlightShare = 0.8f;

    /// <summary>Null where there is no straight way: blades, explosions, fire, a fall, or a script.</summary>
    public static KillShot? Of(KillClip clip, WeaponCatalog weapons)
    {
        if (clip.Weapon >= weapons.All.Count || weapons[clip.Weapon] is not Weapon weapon || weapon.IsGrenade || weapon.Projectile is { Radius: > 0 }
            || (weapon.Class == WeaponClass.Melee && weapon.Projectile is null))
        {
            return null;
        }

        // In the picture of the kill itself the victim already lies on the ground.
        int last = Math.Min((int)((clip.KillTick - clip.FirstTick) / (uint)clip.Step), clip.Views.Count - 1);
        if (clip.Players.FirstOrDefault(player => player.Id == clip.Victim)?.Moments.Take(last + 1).LastOrDefault(moment => moment is { Alive: true }) is not PlayerSnapshot victim)
        {
            return null;
        }

        float height = (victim.Crouching ? PlayerState.CrouchingHeight : PlayerState.StandingHeight) * victim.Size;
        Vector3 body = victim.Position + new Vector3(0, height * (clip.Headshot ? HeadShare : BodyShare), 0);
        bool Fits(uint tick, in Shot shot) => weapon.Projectile is ProjectileInfo flying
            ? tick + (Vector3.Distance(shot.Origin, body) / flying.Speed * clip.TickRate * FlightShare) <= clip.KillTick : tick == clip.KillTick;
        foreach ((uint tick, GameEvent item) in clip.Events.Reverse())
        {
            if (item.IsHit || item.ShooterId != clip.Killer || item.Shot.Weapon != clip.Weapon || !Fits(tick, item.Shot))
            {
                continue;
            }

            Vector3 from = item.Shot.Origin;
            float far = Vector3.Distance(from, body);
            if (far < BodyRadius * 2)
            {
                return null;
            }

            // A bolt falls on its way. Everything else flies straight, and of many pellets the one closest to the body counts.
            Vector3 way = weapon.Projectile is not null ? (body - from) / far : item.Shot.Directions(weapon.Pellets).MinBy(direction => Vector3.Distance(from + (direction * far), body));
            Vector3 to = from + (way * (far - BodyRadius));
            return new KillShot(from, to, HitDirection.Bearing(victim.Position, from) is float bearing ? HitDirection.OnScreen(bearing, victim.Yaw) : null, MathF.Asin(Math.Clamp(-way.Y, -1, 1)));
        }

        return null;
    }
}
