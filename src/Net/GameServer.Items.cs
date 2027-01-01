using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using SubnetZero.Core;
using SubnetZero.ModApi;

namespace SubnetZero.Net;

/// <summary>Building blocks for modes with money, equipment and grenades. Which of them are used is up to the mode.</summary>
public sealed partial class GameServer
{
    private const float ReachMeters = 2.2f;
    private const float AutomaticReachMeters = 0.9f;
    private const float ShortThrowFactor = 0.45f;
    private const double DropPauseSeconds = 1;
    private const double RememberSeconds = 600;

    private readonly List<GroundWeapon> m_Drops = [];
    private readonly List<Grenade> m_Grenades = [];
    private readonly List<Smoke> m_Smokes = [];
    private readonly Dictionary<ulong, LeftPlayer> m_Left = [];
    private ushort m_Goal;

    public void ClearField()
    {
        foreach (Entity entity in m_Drops.Select(drop => drop.Entity).Concat(m_Grenades.Select(grenade => grenade.Entity)).Concat(m_Projectiles.Select(projectile => projectile.Entity)).ToList())
        {
            entity.Remove();
        }

        // A new round. What was seen in the old one must not come back.
        ForgetKills();
        ResetWater();
        SetAlarm(false);
        m_Drops.Clear();
        m_Grenades.Clear();
        m_Smokes.Clear();
        m_Projectiles.Clear();
        m_Fires.Clear();
        ResetDecor();
        ResetThings();
        ResetBreaches();
        m_Panes.Reset();
        SendToAll(new FieldClearedMessage());
    }

    public void Explode(Vector3 position, float radius, int damage, IScriptPlayer? owner) =>
        Explode(position, radius, damage, owner as Session, byte.MaxValue);

    /// <summary>What the host has set for grenades and launchers. Gas bottles, charges and scripts keep their own radius.</summary>
    private float BlastFactor => Settings.ExplosionRadius / 100;

    /// <summary>More reach than usual also tears larger holes into walls.</summary>
    private float WallFactor => MathF.Max(1, Settings.ExplosionRadius / GameSettings.UsualExplosionRadius);

    /// <param name="walls">How much more walls take than everything else.</param>
    private void Explode(Vector3 position, float radius, int damage, Session? owner, byte weapon, float walls = 1)
    {
        SendToAll(new ExplosionMessage(position, radius));
        TellBots(position, 40, owner);
        AlarmEntities(owner, position, position, radius);
        Vector3 origin = position + new Vector3(0, 0.15f, 0);
        foreach (Session victim in m_Sessions.Values.Where(session => session.Alive).ToList())
        {
            bool spared = owner is not null && victim != owner && m_Mode.HasTeams && victim.Team == owner.Team && !Settings.FriendlyFire;
            Vector3 middle = victim.State.Position + new Vector3(0, victim.State.Height * 0.6f, 0);
            float distance = Vector3.Distance(middle, origin);
            if (spared || distance >= radius || IsProtected(victim) || !CanReach(origin, victim))
            {
                continue;
            }

            float share = 1 - (distance / radius);
            // The shield only helps against what comes from its side.
            float shielded = ShieldHandling.Of(victim.State, m_Weapons) is ShieldInfo shield && HitTest.IsBehindShield(PoseOf(victim), origin) ? shield.BlastShare : 1;
            int points = (int)MathF.Round(damage * MathF.Min(1, share * 1.25f) * shielded);
            if (points > 0)
            {
                Damage(victim, owner, points, weapon, HitZone.Chest, position);
            }
        }

        BlastDecor(origin, radius, damage, owner, weapon);
        // Before the walls, so that a new hole does not let the same explosion through.
        BlastPanes(origin, radius, damage);
        BlastThings(origin, radius, damage);
        BlastBreaches(origin, radius, damage * walls, owner);
    }

    /// <summary>Whether head, body or feet can be seen from a point.</summary>
    private bool CanReach(Vector3 from, Session target) => new[] { 0.2f, target.State.Height * 0.6f, target.State.Height - 0.1f }
        .Any(height => m_Map.IsFreeLine(from, target.State.Position + new Vector3(0, height, 0) - from));

    // ---------- Grenades ----------

    private void Throw(Session session, in Shot shot, Weapon weapon)
    {
        GrenadeInfo info = weapon.Grenade!;
        Vector3 direction = PlayerState.DirectionFromAngles(shot.Yaw, Math.Min(shot.Pitch + 0.12f, PlayerInput.MaxPitch));
        // Not through a wall right in front of the player.
        float room = m_Map.FirstHit(shot.Origin, direction, 0.6f)?.Distance ?? 0.6f;
        Entity? entity = CreateEntity(new EntityDescription(
            "sphere", weapon.Model, new Vector3(0.09f), "#4a5240", shot.Origin + (direction * Math.Max(0, room - 0.1f)),
            (direction * info.ThrowSpeed * (session.ThrowsShort ? ShortThrowFactor : 1)) + (session.State.Velocity * 0.6f), 1, info.FuseSeconds + info.DurationSeconds + 5)
        {
            Bounce = info.Sticky ? 0 : 0.42f,
        });
        if (entity is not null)
        {
            m_Grenades.Add(new Grenade(entity, session, shot.Weapon, Tick + (uint)MathF.Ceiling(info.FuseSeconds * Settings.TickRate)));
            CountShot(shot.Weapon);
        }
    }

    private void UpdateGrenades()
    {
        foreach (Grenade grenade in m_Grenades.Where(grenade => m_Weapons[grenade.Weapon].Grenade!.Sticky))
        {
            Stick(grenade);
        }

        foreach (Grenade grenade in m_Grenades.Where(grenade => Tick >= grenade.FuseTick).ToList())
        {
            Weapon weapon = m_Weapons[grenade.Weapon];
            if (weapon.Grenade!.Effect == GrenadeEffect.Decoy && Imitate(grenade, weapon.Grenade))
            {
                continue;
            }

            m_Grenades.Remove(grenade);
            grenade.Entity.Remove();
            Detonate(grenade, grenade.Entity.Position);
        }
    }

    /// <summary>Also for what a launcher has fired.</summary>
    private void Detonate(Grenade grenade, Vector3 position)
    {
        Weapon weapon = m_Weapons[grenade.Weapon];
        GrenadeInfo info = weapon.Grenade!;
        switch (info.Effect)
        {
            case GrenadeEffect.Explosion:
                // Whoever has left cannot get any points for it.
                Explode(position, info.Radius * BlastFactor, weapon.Damage, m_Sessions.ContainsValue(grenade.Owner) ? grenade.Owner : null, grenade.Weapon, WallFactor);
                break;
            case GrenadeEffect.Flash:
                Blind(position, info);
                break;
            case GrenadeEffect.Smoke:
                var smoke = new Smoke(position, info.Radius, Tick + (uint)(info.DurationSeconds * Settings.TickRate));
                m_Smokes.RemoveAll(old => old.EndTick <= Tick);
                m_Smokes.Add(smoke);
                SendToAll(new SmokeMessage(position, info.Radius, info.DurationSeconds));
                ExtinguishFires(position, info.Radius);
                break;
            case GrenadeEffect.Fire:
                StartFire(grenade, position, info);
                break;
            case GrenadeEffect.Decoy:
                SendToAll(new ExplosionMessage(position, 0));
                break;
        }
    }

    private void Blind(Vector3 position, GrenadeInfo info)
    {
        SendToAll(new ExplosionMessage(position, 0));
        Vector3 origin = position + new Vector3(0, 0.15f, 0);
        foreach (Session session in m_Sessions.Values.Where(session => session.Alive))
        {
            Vector3 way = origin - session.State.EyePosition;
            float distance = way.Length();
            if (distance > info.Radius || (distance > 0.1f && !m_Map.IsFreeLine(session.State.EyePosition, way)))
            {
                continue;
            }

            float facing = distance < 0.5f ? 1 : Vector3.Dot(PlayerState.DirectionFromAngles(session.State.Yaw, session.State.Pitch), way / distance);
            float strength = (1 - (0.65f * distance / info.Radius)) * (facing > 0.45f ? 1 : facing > 0 ? 0.6f : 0.25f);
            SendTo(session, new FlashMessage(info.DurationSeconds * strength));
            session.BlindUntil = (Tick * (double)m_TickSeconds) + (info.DurationSeconds * strength * 0.8);
        }
    }

    // ---------- Weapons on the ground ----------

    private void Drop(Session session, int slot, bool thrown)
    {
        WeaponSlot content = session.State.SlotAt(slot);
        if (content.IsEmpty || slot == 3)
        {
            return;
        }

        Weapon weapon = m_Weapons[content.Weapon];
        if (weapon.IsGrenade)
        {
            // Only one at a time.
            WeaponHandling.Take(ref session.State, m_Weapons, slot);
            for (int i = 1; i < content.Magazine; i++)
            {
                WeaponHandling.Give(ref session.State, m_Weapons, content.Weapon);
            }

            content = content with { Magazine = 1 };
        }
        else
        {
            WeaponHandling.Take(ref session.State, m_Weapons, slot);
        }

        Vector3 forward = PlayerState.DirectionFromAngles(session.State.Yaw, thrown ? Math.Clamp(session.State.Pitch, -0.6f, 0.6f) : 0);
        float height = session.State.Height * 0.65f;
        Entity? entity = CreateEntity(new EntityDescription(
            "box", weapon.Model, new Vector3(0.22f, 0.12f, 0.22f), "#3a3a3c", session.State.Position + new Vector3(0, height, 0),
            thrown ? (forward * 6) + new Vector3(0, 1.5f, 0) + (session.State.Velocity * 0.5f) : new Vector3(0, 0.5f, 0), 1, 3600)
        {
            Bounce = 0.2f,
            Rotation = LyingTurn(weapon, session.State.Yaw * 180 / MathF.PI),
        });
        if (entity is not null)
        {
            m_Drops.Add(new GroundWeapon(entity, content, session, Tick));
            m_Scripts.Raise("WeaponDropped", ("player", session), ("weapon", weapon.Id));
        }
    }

    public bool DropWeapon(string weaponId, Vector3 position)
    {
        byte number = m_Weapons.NumberOf(weaponId);
        if (m_Banned.Contains(number))
        {
            return true;
        }

        Weapon weapon = m_Weapons[number];
        return DropWeapon(weapon, new WeaponSlot(number, (short)(weapon.IsGrenade ? 1 : weapon.Magazine), weapon.FullReserve), position + new Vector3(0, 0.3f, 0), null);
    }

    private bool DropWeapon(Weapon weapon, WeaponSlot content, Vector3 position, Session? owner)
    {
        Entity? entity = CreateEntity(new EntityDescription(
            "box", weapon.Model, new Vector3(0.22f, 0.12f, 0.22f), "#3a3a3c", position, Vector3.Zero, 1, 86400)
        {
            Rotation = LyingTurn(weapon, m_Random.Next(360)),
        });
        if (entity is not null)
        {
            m_Drops.Add(new GroundWeapon(entity, content, owner, Tick));
        }

        return entity is not null;
    }

    /// <summary>In degrees. Weapons lie on their side, a shield on its back.</summary>
    private static Vector3 LyingTurn(Weapon weapon, float yaw) => weapon.Shield is not null ? new Vector3(90, yaw, 0) : new Vector3(0, yaw, weapon.IsGrenade ? 0 : 88);

    private void DropOnDeath(Session session)
    {
        Drop(session, session.State.Primary.IsEmpty ? 2 : 1, thrown: false);
    }

    /// <summary>Free slots are filled by walking over something.</summary>
    private void PickUpDrops()
    {
        m_Drops.RemoveAll(drop => !drop.Entity.Exists);
        if (m_Drops.Count == 0)
        {
            return;
        }

        foreach (Session session in m_Sessions.Values.Where(session => session.Alive))
        {
            foreach (GroundWeapon drop in m_Drops.ToList())
            {
                bool justDropped = drop.Owner == session && (Tick - drop.Tick) * m_TickSeconds < DropPauseSeconds;
                Vector3 way = drop.Entity.Position - session.State.Position;
                bool near = new Vector2(way.X, way.Z).Length() < AutomaticReachMeters && way.Y is > -0.5f and < PlayerState.StandingHeight;
                Weapon weapon = m_Weapons[drop.Content.Weapon];
                if (near && !justDropped && !(session.IsBot && weapon.Harmless) && (weapon.IsGrenade || weapon.IsThrown || session.State.SlotAt(weapon.Slot).IsEmpty))
                {
                    PickUp(session, drop);
                }
            }
        }
    }

    private bool PickUp(Session session, GroundWeapon drop)
    {
        Weapon weapon = m_Weapons[drop.Content.Weapon];
        // The own hands stay as they are, except if they are empty.
        byte active = session.State.ActiveSlot;
        if (WeaponHandling.Give(ref session.State, m_Weapons, drop.Content.Weapon, drop.Content) is null)
        {
            return false;
        }

        if (!weapon.IsGrenade && active != 3 && active < weapon.Slot)
        {
            session.State.ActiveSlot = active;
        }

        m_Drops.Remove(drop);
        drop.Entity.Remove();
        m_Scripts.Raise("WeaponPickup", ("player", session), ("weapon", weapon.Id));
        return true;
    }

    private void NotifyUse(Session session, bool held)
    {
        if (held == session.Using)
        {
            return;
        }

        session.Using = held;
        if (!session.Alive)
        {
            return;
        }

        m_Scripts.Raise(held ? "UsePressed" : "UseReleased", ("player", session));
        if (!held)
        {
            return;
        }

        if (PressAlarm(session))
        {
            return;
        }

        // Swap with what lies in front of the player.
        Vector3 view = PlayerState.DirectionFromAngles(session.State.Yaw, session.State.Pitch);
        GroundWeapon? best = m_Drops
            .Select(drop => (Drop: drop, Way: drop.Entity.Position - session.State.EyePosition))
            .Where(entry => entry.Way.Length() < ReachMeters + 0.6f && Vector3.Dot(Vector3.Normalize(entry.Way), view) > 0.8f)
            .OrderByDescending(entry => Vector3.Dot(Vector3.Normalize(entry.Way), view)).Select(entry => entry.Drop).FirstOrDefault();
        if (best is not null)
        {
            Weapon weapon = m_Weapons[best.Content.Weapon];
            if (!weapon.IsGrenade)
            {
                Drop(session, weapon.Slot, thrown: false);
            }

            PickUp(session, best);
        }
    }

    // ---------- Shop ----------

    /// <summary>True for attackers. Null if both sides can buy the same weapons.</summary>
    private bool? SideOf(Session session) =>
        m_Mode.Shop && m_Mode.HasTeams && m_ScriptSettings.GetValueOrDefault("side_weapons") >= 0.5 ? session.Team == m_Attackers : null;

    private bool IsOfOtherSide(Session session, Weapon weapon) =>
        weapon.Side is string side && SideOf(session) is bool attacks && attacks != (side == CharacterInfo.Attackers);

    /// <summary>What the mode gives at the start of a life. If it names a weapon of each side for the same slot, everybody gets the own one.</summary>
    private IEnumerable<Weapon> StartWeaponsOf(Session session) => m_Mode.StartWeapons
        .Select(id => m_Weapons.All.First(weapon => weapon.Id == id))
        .Where(weapon => !IsOfOtherSide(session, weapon))
        .GroupBy(weapon => weapon.Slot)
        .SelectMany(slot => slot.Key == WeaponHandling.FirstGrenadeSlot ? slot : slot.Take(1));

    private bool Buy(Session session, string id)
    {
        Weapon? weapon = m_Weapons.All.FirstOrDefault(candidate => candidate.Id == id && candidate.Price > 0);
        ItemInfo? item = Content.Items.FirstOrDefault(candidate => candidate.Id == id && candidate.MenuPosition > 0);
        if (!m_Mode.Shop || (weapon is null && item is null))
        {
            return false;
        }

        if (!session.Alive || !session.ShopOpen)
        {
            session.Notice("shop.closed");
            return false;
        }

        if (weapon is not null && m_Banned.Contains(m_Weapons.NumberOf(weapon.Id)))
        {
            session.Notice("shop.banned");
            return false;
        }

        if (weapon is not null && IsOfOtherSide(session, weapon))
        {
            session.Notice("shop.other_side");
            return false;
        }

        if (weapon is not null ? HasAlready(session, weapon) : HasAlready(session, item!))
        {
            session.Notice("shop.owned");
            return false;
        }

        double? price = m_Scripts.RaiseChangeable("BuyRequest", [("player", session), ("id", id), ("price", weapon?.Price ?? item!.Price)], "price");
        if (price is null || !session.Alive)
        {
            return false;
        }

        int cost = (int)Math.Clamp(price.Value, 0, 10_000_000);
        if (cost > session.Money)
        {
            session.Notice("shop.no_money");
            return false;
        }

        if (weapon is not null)
        {
            if (!weapon.IsGrenade && m_Mode.Drops)
            {
                Drop(session, weapon.Slot, thrown: false);
            }

            if (WeaponHandling.Give(ref session.State, m_Weapons, m_Weapons.NumberOf(id)) is null)
            {
                session.Notice("shop.full");
                return false;
            }
        }
        else if (item!.Armor > 0)
        {
            session.Armor = Math.Max(session.Armor, item.Armor);
            session.Helmet |= item.Helmet;
        }
        else
        {
            session.Items.Add(item.Id);
        }

        session.Money -= cost;
        m_Scripts.Raise("ItemBought", ("player", session), ("id", id), ("price", cost));
        return true;
    }

    private bool HasAlready(Session session, Weapon weapon)
    {
        byte number = m_Weapons.NumberOf(weapon.Id);
        for (int slot = 1; slot <= WeaponHandling.LastSlot; slot++)
        {
            WeaponSlot content = session.State.SlotAt(slot);
            if (content.Weapon == number && ((!weapon.IsGrenade && !weapon.IsThrown) || content.Magazine >= weapon.Magazine))
            {
                return true;
            }
        }

        return false;
    }

    private static bool HasAlready(Session session, ItemInfo item) => item.Armor > 0
        ? session.Armor >= item.Armor && (session.Helmet || !item.Helmet)
        : session.Items.Contains(item.Id);

    // ---------- Coming back after a lost connection ----------

    private void Forget(Session session)
    {
        if (session.Ready && session.PlayerKey != 0)
        {
            m_Left[session.PlayerKey] = new LeftPlayer(session.Team, session.Money, session.Kills, session.Deaths, Tick);
        }
    }

    private void Remember(Session session, ulong key)
    {
        if (key == 0 || m_Sessions.Values.Any(other => other.PlayerKey == key))
        {
            // Two games on the same computer share the key.
            return;
        }

        session.PlayerKey = key;
        if (m_Left.Remove(key, out LeftPlayer? left) && (Tick - left.Tick) * m_TickSeconds < RememberSeconds)
        {
            (session.Money, session.Kills, session.Deaths, session.Returned) = (left.Money, left.Kills, left.Deaths, true);
            session.Team = m_Mode.ChoosesTeams && left.Team != 0 && TeamSize(left.Team) <= TeamSize((byte)(3 - left.Team)) ? left.Team : session.Team;
        }
    }

    private sealed record GroundWeapon(Entity Entity, WeaponSlot Content, Session? Owner, uint Tick);

    private sealed record Grenade(Entity Entity, Session Owner, byte Weapon, uint FuseTick)
    {
        public Session? Carrier { get; set; }
        public Vector3 Offset { get; set; }
        public uint NextNoiseTick { get; set; }
    }

    private sealed record Smoke(Vector3 Position, float Radius, uint EndTick);

    private sealed record LeftPlayer(byte Team, int Money, ushort Kills, ushort Deaths, uint Tick);
}
