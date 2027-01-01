using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using SubnetZero.Core;
using SubnetZero.ModApi;

namespace SubnetZero.Net;

/// <summary>How often a weapon was used and with which success, since the server started.</summary>
/// <param name="Shots">Pulls of the trigger. Several pellets count once.</param>
/// <param name="Kills">Without own teammates and oneself.</param>
public readonly record struct WeaponStatistic(string Id, long Shots, long Hits, long Headshots, long Damage, long Kills);

/// <summary>Everything that flies, burns or sticks, and the statistics of the weapons.</summary>
public sealed partial class GameServer
{
    private const float FireStepSeconds = 0.25f;
    private const double StuckBoltSeconds = 6;
    private const double StuckKnifeSeconds = 40;

    /// <summary>From the hand on the grip to the part of the blade that still looks out of the wall.</summary>
    private const float KnifeOutside = 0.1f;

    private readonly List<Projectile> m_Projectiles = [];
    private readonly List<FireArea> m_Fires = [];
    private long[][]? m_Statistics;
    private bool m_Burning;

    /// <summary>One entry for every weapon that was used. Can be called from other threads.</summary>
    public IReadOnlyList<WeaponStatistic> GetStatistics() => m_Statistics is not long[][] statistics ? []
        : statistics.Select((values, i) => new WeaponStatistic(m_Weapons[i].Id, values[0], values[1], values[2], values[3], values[4])).Where(entry => entry.Shots > 0).ToList();

    private void CountShot(byte weapon) => StatisticOf(weapon)[0]++;

    private void CountHit(byte weapon, Session victim, Session? attacker, int points, HitZone zone)
    {
        // Going on burning belongs to the damage of the weapon, but it is not another hit.
        int hits = m_Burning ? 0 : 1;
        if (weapon >= m_Weapons.All.Count || attacker is null || attacker == victim || (m_Mode.HasTeams && attacker.Team == victim.Team))
        {
            return;
        }

        long[] values = StatisticOf(weapon);
        values[1] += hits;
        values[2] += zone == HitZone.Head ? 1 : 0;
        values[3] += points;
        values[4] += victim.Health <= points ? 1 : 0;
    }

    private long[] StatisticOf(byte weapon) => (m_Statistics ??= m_Weapons.All.Select(_ => new long[5]).ToArray())[weapon];

    // ---------- Shots that need time ----------

    private void Launch(Session shooter, in Shot shot, Weapon weapon)
    {
        ProjectileInfo info = weapon.Projectile!;
        Vector3 direction = shot.Directions(1).First();
        Entity? entity = CreateEntity(new EntityDescription(
            "sphere", info.Model, new Vector3(0.05f), "#4a5240", shot.Origin, direction * info.Speed, info.Gravity, 15)
        {
            Rotation = new Vector3(MathF.Asin(Math.Clamp(direction.Y, -1, 1)), MathF.Atan2(-direction.X, -direction.Z), 0) * (180 / MathF.PI),
        });
        if (entity is not null)
        {
            m_Projectiles.Add(new Projectile(entity, shooter, shot.Weapon, shot.Origin, direction) { Last = shot.Origin, Load = WeaponHandling.LoadOf(shooter.State, weapon) });
        }
    }

    private void UpdateProjectiles()
    {
        foreach (Projectile projectile in m_Projectiles.ToList())
        {
            if (!projectile.Entity.Exists)
            {
                m_Projectiles.Remove(projectile);
                continue;
            }

            Weapon weapon = m_Weapons[projectile.Weapon];
            Vector3 way = projectile.Entity.Position - projectile.Last;
            float length = way.Length();
            TraceResult hit = length < 1e-4f ? default
                : HitTest.Trace(m_Map, projectile.Last, way / length, weapon with { Range = length, PenetrationMeters = 0 }, TargetsAt(Tick, projectile.Owner.PlayerId));
            if (length >= 1e-4f && weapon.Projectile!.Radius <= 0)
            {
                HurtDecor(projectile.Owner, projectile.Weapon, projectile.Last, hit.End, inFlight: true);
                HurtPanes(weapon, projectile.Last, hit.End, inFlight: !projectile.Entity.HitWall);
            }

            AlarmEntities(projectile.Owner, projectile.Last, projectile.Entity.Position);
            projectile.Last = projectile.Entity.Position;
            Session? victim = hit.PlayerId == 0 ? null : m_Sessions.Values.FirstOrDefault(session => session.PlayerId == hit.PlayerId);
            bool stopped = hit.ShieldOf != 0;
            if (stopped)
            {
                HitShield(projectile.Owner, hit, weapon, projectile.Direction);
            }

            if (victim is null && !stopped && !projectile.Entity.HitWall)
            {
                continue;
            }

            m_Projectiles.Remove(projectile);
            // Whoever has left cannot get any points for it.
            Session? owner = m_Sessions.ContainsValue(projectile.Owner) ? projectile.Owner : null;
            if (projectile.Load is null && weapon.Projectile!.Radius <= 0 && !stopped && m_Scripts.HasHandlers("ProjectileLanded"))
            {
                Vector3 place = victim is null ? projectile.Entity.Position : hit.End;
                double? landed = m_Scripts.RaiseChangeable(
                    "ProjectileLanded", [("player", owner), ("weapon", weapon.Id), ("position", place), ("victim", victim), ("distance", Vector3.Distance(projectile.Start, place))], "distance");
                // A script makes something of its own out of it.
                if (landed is null && victim is null)
                {
                    projectile.Entity.Remove();
                    continue;
                }
            }

            if (projectile.Load is string load)
            {
                projectile.Entity.Remove();
                Detonate(new Grenade(projectile.Entity, projectile.Owner, m_Weapons.NumberOf(load), Tick), victim is null && !stopped ? projectile.Last : hit.End);
            }
            else if (weapon.Projectile!.Radius > 0)
            {
                projectile.Entity.Remove();
                Explode(victim is null && !stopped ? projectile.Last : hit.End, weapon.Projectile.Radius * BlastFactor, weapon.Damage, owner, projectile.Weapon, WallFactor);
            }
            else if (victim is not null)
            {
                projectile.Entity.Remove();
                bool sameTeam = m_Mode.HasTeams && owner is not null && victim.Team == owner.Team;
                if ((!sameTeam || Settings.FriendlyFire) && !IsProtected(victim))
                {
                    Damage(victim, owner, Math.Clamp((int)MathF.Round(hit.Damage), 1, ushort.MaxValue), projectile.Weapon, hit.Zone, projectile.Start);
                    Ignite(victim, owner, projectile.Weapon);
                }
            }
            else if (stopped)
            {
                // Bolts break, knives fall down in front of the shield.
                projectile.Entity.Remove();
                if (weapon.IsThrown)
                {
                    DropWeapon(weapon, new WeaponSlot(projectile.Weapon, 1, 0), hit.End - (projectile.Direction * 0.15f), projectile.Owner);
                }
            }
            else
            {
                projectile.Entity.Stuck = true;
                projectile.Entity.ExpireTick = Tick + (uint)((weapon.IsThrown ? StuckKnifeSeconds : StuckBoltSeconds) * Settings.TickRate);
                if (weapon.IsThrown)
                {
                    // Everybody can pull it out by walking over it.
                    projectile.Entity.SetPosition(projectile.Entity.Position - (projectile.Direction * KnifeOutside));
                    m_Drops.Add(new GroundWeapon(projectile.Entity, new WeaponSlot(projectile.Weapon, 1, 0), projectile.Owner, Tick));
                }
            }
        }
    }

    // ---------- Special grenades ----------

    /// <summary>Stays at a wall, or moves along with the player it has touched.</summary>
    private void Stick(Grenade grenade)
    {
        Entity entity = grenade.Entity;
        if (grenade.Carrier is Session carrier)
        {
            if (carrier.Alive)
            {
                ((IScriptEntity)entity).Position = carrier.State.Position + grenade.Offset;
            }

            return;
        }

        if (entity.Stuck)
        {
            return;
        }

        var bounds = new Aabb(entity.Position - new Vector3(0.1f), entity.Position + new Vector3(0.1f));
        Session? touched = m_Sessions.Values.FirstOrDefault(session => session.Alive && session != grenade.Owner && session.State.Bounds.Overlaps(bounds));
        if (touched is not null)
        {
            (grenade.Carrier, grenade.Offset, entity.Stuck) = (touched, entity.Position - touched.State.Position, true);
        }

        entity.Stuck |= entity.HitWall;
    }

    /// <summary>Returns false when it is over.</summary>
    private bool Imitate(Grenade grenade, GrenadeInfo info)
    {
        if (Tick >= grenade.FuseTick + (info.DurationSeconds * Settings.TickRate) || !grenade.Entity.Exists)
        {
            return false;
        }

        if (Tick >= grenade.NextNoiseTick)
        {
            PlayerState owner = grenade.Owner.State;
            WeaponSlot slot = !owner.Primary.IsEmpty ? owner.Primary : !owner.Secondary.IsEmpty ? owner.Secondary : new WeaponSlot(m_Weapons.Fitting(byte.MaxValue, 2), 0, 0);
            Weapon imitated = m_Weapons[slot.Weapon];
            SendToAll(new DecoyMessage(grenade.Entity.Position, slot.Weapon));
            TellBots(grenade.Entity.Position, 8 + (imitated.Loudness * 45), grenade.Owner);
            // Some shots in a row, then a pause like a person would make.
            bool pause = !imitated.Automatic || m_Random.Next(5) == 0;
            grenade.NextNoiseTick = Tick + (uint)imitated.FireIntervalTicks(Settings.TickRate) + (pause ? (uint)m_Random.Next(Settings.TickRate / 3, Settings.TickRate * 2) : 0);
        }

        return true;
    }

    // ---------- Fire ----------

    private void StartFire(Grenade grenade, Vector3 position, GrenadeInfo info)
    {
        // Thrown into the air it burns below.
        float height = m_Map.FirstHit(position + new Vector3(0, 0.1f, 0), new Vector3(0, -1, 0), 30)?.Distance ?? 0;
        position.Y += 0.1f - height;
        if (position.Y < WaterLevel)
        {
            return;
        }

        if (m_Smokes.Any(smoke => smoke.EndTick > Tick && Vector3.Distance(smoke.Position, position) < smoke.Radius))
        {
            return;
        }

        m_Fires.Add(new FireArea(position, info.Radius, Tick + (uint)(info.DurationSeconds * Settings.TickRate), grenade.Owner, grenade.Weapon));
        SendToAll(new FireMessage(position, info.Radius, info.DurationSeconds));
        TellBots(position, 20, grenade.Owner);
    }

    private void ExtinguishFires(Vector3 position, float radius)
    {
        foreach (FireArea fire in m_Fires.Where(fire => Vector3.Distance(fire.Position, position) < radius).ToList())
        {
            PutOut(fire);
        }
    }

    private void PutOut(FireArea fire)
    {
        m_Fires.Remove(fire);
        SendToAll(new FireMessage(fire.Position, fire.Radius, 0));
    }

    private void Ignite(Session victim, Session? attacker, byte weapon)
    {
        if (victim.Alive && m_Weapons[weapon].Burn is BurnInfo burn)
        {
            (victim.BurnEndTick, victim.BurnOwner, victim.BurnWeapon) = (Tick + (uint)(burn.Seconds * Settings.TickRate), attacker, weapon);
        }
    }

    private void UpdateFires()
    {
        m_Fires.RemoveAll(fire => fire.EndTick <= Tick);
        foreach (FireArea fire in m_Fires.Where(fire => fire.Position.Y < WaterLevel).ToList())
        {
            PutOut(fire);
        }

        if (Tick % (uint)Math.Max(1, (int)(FireStepSeconds * Settings.TickRate)) != 0)
        {
            return;
        }

        foreach (Session session in m_Sessions.Values.Where(session => session.Alive).ToList())
        {
            if (session.BurnEndTick > Tick)
            {
                Burn(session, session.BurnOwner, session.BurnWeapon, m_Weapons[session.BurnWeapon].Burn!.DamagePerSecond);
            }

            FireArea? fire = m_Fires.FirstOrDefault(fire =>
            {
                Vector3 way = session.State.Position - fire.Position;
                return new Vector2(way.X, way.Z).Length() < fire.Radius + (PlayerState.HalfWidth / 2) && way.Y is > -1 and < 1.2f
                    && m_Map.IsFreeLine(fire.Position + new Vector3(0, 0.4f, 0), way + new Vector3(0, 0.1f, 0));
            });
            bool spared = fire is not null && m_Mode.HasTeams && fire.Owner != session && fire.Owner.Team == session.Team && !Settings.FriendlyFire;
            if (fire is not null && !spared && session.Alive)
            {
                Burn(session, fire.Owner, fire.Weapon, m_Weapons[fire.Weapon].Damage, fire.Position);
            }
        }
    }

    private void Burn(Session victim, Session? owner, byte weapon, float damagePerSecond, Vector3? source = null)
    {
        if (!IsProtected(victim))
        {
            m_Burning = true;
            Damage(victim, owner is not null && m_Sessions.ContainsValue(owner) ? owner : null, Math.Max(1, (int)MathF.Round(damagePerSecond * FireStepSeconds)), weapon, HitZone.Legs, source);
            m_Burning = false;
        }
    }

    private sealed record Projectile(Entity Entity, Session Owner, byte Weapon, Vector3 Start, Vector3 Direction)
    {
        public Vector3 Last { get; set; }

        /// <summary>Id of a grenade, if it is not the usual shot.</summary>
        public string? Load { get; init; }
    }

    private sealed record FireArea(Vector3 Position, float Radius, uint EndTick, Session Owner, byte Weapon);
}
