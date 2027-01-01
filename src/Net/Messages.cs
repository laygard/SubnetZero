using System;
using System.Collections.Generic;
using System.Numerics;
using SubnetZero.Core;

namespace SubnetZero.Net;

/// <summary>Another player as seen in one snapshot.</summary>
/// <param name="Reloading">The hands are busy with the weapon. Everybody nearby can see and hear that.</param>
public readonly record struct PlayerSnapshot(
    ushort PlayerId, Vector3 Position, float Yaw, float Pitch, bool Crouching, bool Alive, byte Team, bool Protected, byte Weapon, bool Reloading = false)
{
    /// <summary>What the others see of a shield.</summary>
    public ShieldLook Shield { get; init; } = ShieldLook.None;

    /// <summary>Whether the torch at the weapon shines.</summary>
    public bool Torch { get; init; }

    /// <summary>Of the figure. Only in replays, otherwise messages of their own tell it.</summary>
    public float Size { get; init; } = 1;

    /// <summary>What was worn, for example a flag. Only in replays as well.</summary>
    public IReadOnlyList<WornMessage> Worn { get; init; } = [];
}

/// <param name="Weapon">Number of the shield, or <see cref="WeaponSlot.NoWeapon"/>.</param>
/// <param name="Raised">0 at the side, 1 in front of the body.</param>
/// <param name="Cracks">In the glass, up to <see cref="ShieldHandling.MostCracks"/>.</param>
public readonly record struct ShieldLook(byte Weapon, float Raised, byte Cracks)
{
    public static ShieldLook None => new(WeaponSlot.NoWeapon, 0, 0);

    public bool Exists => Weapon != WeaponSlot.NoWeapon;

    public static ShieldLook Of(in PlayerState state, WeaponCatalog weapons) => ShieldHandling.Of(state, weapons) is ShieldInfo info
        ? new ShieldLook(state.Primary.Weapon, state.ShieldRaised, ShieldHandling.CracksOf(info, state.Primary.Reserve)) : None;

    public ShieldPose PoseOf(WeaponCatalog weapons, float yaw, float pitch) =>
        Weapon < weapons.All.Count && weapons[Weapon].Shield is ShieldInfo info ? new ShieldPose(info, yaw, pitch, Raised) : default;
}

public enum MatchPhase : byte
{
    Running = 0,

    /// <summary>The match is over, the result is shown. The next one starts by itself.</summary>
    Result = 1,
}

/// <param name="SecondsLeft">Until the end of the phase, 0 without a time limit.</param>
/// <param name="Winner">Player id or team number, 0 for a draw. Only valid in the result phase.</param>
public readonly record struct MatchState(MatchPhase Phase, ushort SecondsLeft, ushort Winner, ushort BlueKills, ushort RedKills, ushort Goal);

/// <summary>What only the player itself gets to know in every snapshot.</summary>
/// <param name="Attacker">Side of the player, null if both sides can buy the same.</param>
/// <param name="RespawnSeconds">Until the next life, 0 while alive and in modes with rounds.</param>
/// <param name="Air">Share of the breath that is left, 0 to 1. Only less than 1 after some time under water.</param>
public readonly record struct OwnStatus(int Health, ushort Armor, bool Helmet, int Money, bool ShopOpen, bool? Attacker = null, float RespawnSeconds = 0, float Air = 1);

/// <summary>Something that happened once. Either a shot or, if <see cref="VictimId"/> is set, a hit.</summary>
/// <param name="Armored">Vest or helmet has taken a part of the damage.</param>
/// <param name="From">Direction the damage came from, see <see cref="HitDirection"/>. Only the victim gets to know it.</param>
public readonly record struct GameEvent(
    uint EventId, ushort ShooterId, Shot Shot, ushort VictimId = 0, ushort Damage = 0, HitZone Zone = HitZone.None, bool Killed = false,
    bool Armored = false, float? From = null)
{
    public bool IsHit => VictimId != 0;
}

public readonly record struct RosterEntry(ushort PlayerId, string Name, byte Team, ushort Kills, ushort Deaths, ushort PingMilliseconds, bool IsBot);

/// <summary>What a client needs to know once, when it joins.</summary>
public sealed record SessionInfo(
    ulong Token, ushort PlayerId, string ServerName, string MapId, string ContentHash, string ModeId, byte Teams,
    int TickRate, int SnapshotEveryTicks, int MaxHealth, MovementSettings Movement)
{
    public bool HasTeams => Teams == 2;

    /// <summary>What the host has set. Null if the server does not tell it.</summary>
    public MatchInfo? Match { get; init; }
}

internal static class MessageFormat
{
    private const float AngleScale = short.MaxValue / MathF.PI;

    /// <summary>Upper bound of one serialized player, used to split large matches over several packets.</summary>
    public const int PlayerSize = 23;
    public const int EventSize = 37;

    public static void Write(PacketWriter writer, in PlayerSnapshot player) => writer
        .UShort(player.PlayerId).Vector(player.Position)
        .Short(PackAngle(player.Yaw)).Short(PackAngle(player.Pitch))
        .Byte((byte)((player.Crouching ? 1 : 0) | (player.Alive ? 2 : 0) | (player.Protected ? 4 : 0) | ((player.Team & 15) << 3) | (player.Reloading ? 128 : 0)))
        .Byte(player.Weapon).Byte(player.Shield.Weapon).Byte((byte)MathF.Round(player.Shield.Raised * 255)).Byte((byte)(player.Shield.Cracks | (player.Torch ? TorchBit : 0)));

    /// <summary>Next to the cracks of a shield, which are only a few.</summary>
    private const int TorchBit = 128;

    public static PlayerSnapshot ReadPlayer(ref PacketReader reader)
    {
        ushort id = reader.UShort();
        Vector3 position = reader.Vector();
        float yaw = reader.Short() / AngleScale;
        float pitch = reader.Short() / AngleScale;
        byte flags = reader.Byte();
        byte cracks;
        return new PlayerSnapshot(id, position, yaw, pitch, (flags & 1) != 0, (flags & 2) != 0, (byte)((flags >> 3) & 15), (flags & 4) != 0, reader.Byte(), (flags & 128) != 0)
        {
            Shield = new ShieldLook(reader.Byte(), reader.Byte() / 255f, (byte)((cracks = reader.Byte()) & ~TorchBit)),
            Torch = (cracks & TorchBit) != 0,
        };
    }

    public static void Write(PacketWriter writer, in GameEvent item)
    {
        writer.UInt(item.EventId).UShort(item.ShooterId).UShort(item.VictimId).Byte(item.Shot.Weapon);
        if (item.IsHit)
        {
            writer.UShort(item.Damage).Byte((byte)item.Zone).Byte((byte)((item.Killed ? 1 : 0) | (item.Armored ? 2 : 0) | (item.From is null ? 0 : 4)));
            if (item.From is float bearing)
            {
                writer.Short(PackAngle(bearing));
            }
        }
        else
        {
            writer.Vector(item.Shot.Origin).Float(item.Shot.Yaw).Float(item.Shot.Pitch).Float(item.Shot.Spread).UInt(item.Shot.Seed);
        }
    }

    public static GameEvent ReadEvent(ref PacketReader reader)
    {
        uint id = reader.UInt();
        ushort shooter = reader.UShort();
        ushort victim = reader.UShort();
        byte weapon = reader.Byte();
        if (victim == 0)
        {
            return new GameEvent(id, shooter, new Shot(weapon, reader.Vector(), reader.Float(), reader.Float(), reader.Float(), reader.UInt()));
        }

        ushort damage = reader.UShort();
        var zone = (HitZone)reader.Byte();
        byte flags = reader.Byte();
        float? from = (flags & 4) != 0 ? reader.Short() / AngleScale : null;
        return new GameEvent(id, shooter, new Shot { Weapon = weapon }, victim, damage, zone, (flags & 1) != 0, (flags & 2) != 0, from);
    }

    public static void Write(PacketWriter writer, in MatchState match) => writer
        .Byte((byte)match.Phase).UShort(match.SecondsLeft).UShort(match.Winner).UShort(match.BlueKills).UShort(match.RedKills).UShort(match.Goal);

    public static MatchState ReadMatch(ref PacketReader reader) =>
        new((MatchPhase)reader.Byte(), reader.UShort(), reader.UShort(), reader.UShort(), reader.UShort(), reader.UShort());

    public static void Write(PacketWriter writer, in OwnStatus own) => writer
        .Int(own.Health).UShort(own.Armor).Bool(own.Helmet).Int(own.Money).Bool(own.ShopOpen).Byte(own.Attacker switch { null => 0, true => 1, _ => 2 })
        .UShort((ushort)Math.Clamp(MathF.Ceiling(own.RespawnSeconds * 10), 0, ushort.MaxValue)).Byte((byte)MathF.Ceiling(Math.Clamp(own.Air, 0, 1) * 255));

    public static OwnStatus ReadOwn(ref PacketReader reader) =>
        new(reader.Int(), reader.UShort(), reader.Bool(), reader.Int(), reader.Bool(), reader.Byte() switch { 1 => true, 2 => false, _ => null }, reader.UShort() / 10f, reader.Byte() / 255f);

    public static void Write(PacketWriter writer, in PlayerState state)
    {
        bool water = float.IsFinite(state.WaterLevel);
        bool effects = state.Effects != EffectValues.None || state.EyeLift != 0;
        writer
        .Vector(state.Position).Vector(state.Velocity).Float(state.Yaw).Float(state.Pitch)
        .Byte((byte)((state.OnGround ? 1 : 0) | (state.Crouching ? 2 : 0) | (state.TriggerHeld ? 4 : 0) | (state.Zoomed ? 8 : 0) | (state.JumpHeld ? 16 : 0) | (state.Frozen ? 32 : 0) | (state.FireModeHeld ? 64 : 0) | (effects ? 128 : 0)))
        .Float(state.Modifiers.Speed).Float(state.Modifiers.Gravity).Float(state.Modifiers.Jump).Byte(state.Modifiers.AirJumps).Byte(state.AirJumpsUsed)
        .Byte(state.ActiveSlot).UShort(state.CooldownTicks).UShort(state.ReloadTicks).Float(state.RecoilShots).Byte(state.BurstLeft).UShort(state.SpinTicks)
        .Float(state.RecoilOffset.X).Float(state.RecoilOffset.Y).Float(state.RecoilGoal.X).Float(state.RecoilGoal.Y).Short(state.RecoilWait).Float(state.Heat).Float(state.AimShare)
        .Float(state.ShieldRaised).Byte((byte)((state.ShieldLowered ? 1 : 0) | (state.ShieldKeyHeld ? 2 : 0) | (water ? 4 : 0) | (state.ReloadWaits ? 8 : 0) | (state.Torch ? 16 : 0)))
        .Byte(state.Primary.Weapon).Short(state.Primary.Magazine).Short(state.Primary.Reserve).Byte(state.Primary.Mode)
        .Byte(state.Secondary.Weapon).Short(state.Secondary.Magazine).Short(state.Secondary.Reserve).Byte(state.Secondary.Mode)
        .Byte(state.Melee.Weapon).Byte((byte)state.Melee.Magazine)
        .Byte(state.Grenade1.Weapon).Byte((byte)state.Grenade1.Magazine).Byte(state.Grenade2.Weapon).Byte((byte)state.Grenade2.Magazine)
        .Byte(state.Grenade3.Weapon).Byte((byte)state.Grenade3.Magazine).Byte(state.Grenade4.Weapon).Byte((byte)state.Grenade4.Magazine)
        .Byte(state.ChosenGrenade).Byte((byte)(state.HandSlot | ((int)state.QuickThrow << 2) | (state.ThrowKeyHeld ? 16 : 0)));
        if (water)
        {
            writer.Float(state.WaterLevel).Float(state.WaterSpeed);
        }

        if (effects)
        {
            EffectValues values = state.Effects;
            writer.Float(values.Speed).Float(values.Gravity).Float(values.Jump).Float(values.Grip).Float(values.Spread).Float(values.Size)
                .Byte((byte)((values.Inverted ? 1 : 0) | (values.Hopping ? 2 : 0) | (values.SingleShot ? 4 : 0) | (values.Unarmed ? 8 : 0))).Float(state.EyeLift);
        }
    }

    public static PlayerState ReadState(ref PacketReader reader)
    {
        var state = new PlayerState
        {
            Position = reader.Vector(),
            Velocity = reader.Vector(),
            Yaw = reader.Float(),
            Pitch = reader.Float(),
        };
        byte flags = reader.Byte();
        state.OnGround = (flags & 1) != 0;
        state.Crouching = (flags & 2) != 0;
        state.TriggerHeld = (flags & 4) != 0;
        state.Zoomed = (flags & 8) != 0;
        state.JumpHeld = (flags & 16) != 0;
        state.Frozen = (flags & 32) != 0;
        state.FireModeHeld = (flags & 64) != 0;
        state.Modifiers = new MovementModifiers(reader.Float(), reader.Float(), reader.Float(), reader.Byte());
        state.AirJumpsUsed = reader.Byte();
        state.ActiveSlot = reader.Byte();
        state.CooldownTicks = reader.UShort();
        state.ReloadTicks = reader.UShort();
        state.RecoilShots = reader.Float();
        state.BurstLeft = reader.Byte();
        state.SpinTicks = reader.UShort();
        state.RecoilOffset = new Vector2(reader.Float(), reader.Float());
        state.RecoilGoal = new Vector2(reader.Float(), reader.Float());
        state.RecoilWait = reader.Short();
        state.Heat = reader.Float();
        state.AimShare = reader.Float();
        state.ShieldRaised = reader.Float();
        byte shield = reader.Byte();
        (state.ShieldLowered, state.ShieldKeyHeld, state.ReloadWaits) = ((shield & 1) != 0, (shield & 2) != 0, (shield & 8) != 0);
        state.Torch = (shield & 16) != 0;
        state.Primary = new WeaponSlot(reader.Byte(), reader.Short(), reader.Short(), reader.Byte());
        state.Secondary = new WeaponSlot(reader.Byte(), reader.Short(), reader.Short(), reader.Byte());
        state.Melee = new WeaponSlot(reader.Byte(), reader.Byte(), 0);
        state.Grenade1 = new WeaponSlot(reader.Byte(), reader.Byte(), 0);
        state.Grenade2 = new WeaponSlot(reader.Byte(), reader.Byte(), 0);
        state.Grenade3 = new WeaponSlot(reader.Byte(), reader.Byte(), 0);
        state.Grenade4 = new WeaponSlot(reader.Byte(), reader.Byte(), 0);
        state.ChosenGrenade = reader.Byte();
        byte quick = reader.Byte();
        (state.HandSlot, state.QuickThrow, state.ThrowKeyHeld) = ((byte)(quick & 3), (QuickThrow)((quick >> 2) & 3), (quick & 16) != 0);
        if ((shield & 4) != 0)
        {
            (state.WaterLevel, state.WaterSpeed) = (reader.Float(), reader.Float());
        }

        if ((flags & 128) != 0)
        {
            (float speed, float gravity, float jump, float grip, float spread, float size) = (reader.Float(), reader.Float(), reader.Float(), reader.Float(), reader.Float(), reader.Float());
            byte what = reader.Byte();
            state.Effects = new EffectValues(speed, gravity, jump, grip, spread, size, (what & 1) != 0, (what & 2) != 0, (what & 4) != 0, (what & 8) != 0);
            state.EyeLift = reader.Float();
        }

        return state;
    }

    public static void Write(PacketWriter writer, in PlayerInput input) => writer
        .UShort((ushort)input.Buttons).Float(input.Yaw).Float(input.Pitch).Double(input.ViewTick).Byte(input.Slot).UShort(input.Actions);

    public static PlayerInput ReadInput(ref PacketReader reader, uint sequence) =>
        new(sequence, (InputButtons)reader.UShort(), reader.Float(), reader.Float(), reader.Double(), reader.Byte(), reader.UShort());

    public static void Write(PacketWriter writer, SessionInfo info)
    {
        writer.ULong(info.Token).UShort(info.PlayerId).Text(info.ServerName).Text(info.MapId).Text(info.ContentHash).Text(info.ModeId).Byte(info.Teams)
            .UShort((ushort)info.TickRate).Byte((byte)info.SnapshotEveryTicks).Int(info.MaxHealth);
        Write(writer, info.Movement);
        info.Match?.Write(writer);
    }

    public static void Write(PacketWriter writer, MovementSettings movement) => writer
        .Float(movement.RunSpeed).Float(movement.WalkSpeed).Float(movement.CrouchSpeed)
        .Float(movement.GroundAcceleration).Float(movement.AirAcceleration)
        .Float(movement.JumpSpeed).Float(movement.Gravity).Float(movement.MaxFallSpeed).Float(movement.TacticalReload).Float(movement.ReloadTime);

    public static SessionInfo ReadSession(ref PacketReader reader) => new(
        reader.ULong(), reader.UShort(), TextRules.Clean(reader.Text(), TextRules.MaxServerNameLength), reader.Text(), reader.Text(), reader.Text(), reader.Byte(),
        reader.UShort(), reader.Byte(), reader.Int(),
        ReadMovement(ref reader)) { Match = MatchInfo.Read(ref reader) };

    public static MovementSettings ReadMovement(ref PacketReader reader) => new MovementSettings
    {
        RunSpeed = reader.Float(),
        WalkSpeed = reader.Float(),
        CrouchSpeed = reader.Float(),
        GroundAcceleration = reader.Float(),
        AirAcceleration = reader.Float(),
        JumpSpeed = reader.Float(),
        Gravity = reader.Float(),
        MaxFallSpeed = reader.Float(),
        TacticalReload = reader.Float(),
        ReloadTime = reader.Float(),
    };

    private static short PackAngle(float angle) => (short)MathF.Round(Math.Clamp(angle, -MathF.PI, MathF.PI) * AngleScale);
}
