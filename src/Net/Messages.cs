using System;
using System.Numerics;
using SubnetZero.Core;

namespace SubnetZero.Net;

/// <summary>Another player as seen in one snapshot.</summary>
public readonly record struct PlayerSnapshot(
    ushort PlayerId, Vector3 Position, float Yaw, float Pitch, bool Crouching, bool Alive);

/// <summary>A shot decided by the server.</summary>
public readonly record struct ShotEvent(
    uint EventId, ushort ShooterId, Vector3 Origin, Vector3 End, ushort VictimId, HitZone Zone, bool Killed);

public readonly record struct RosterEntry(ushort PlayerId, string Name, ushort Kills, ushort Deaths, ushort PingMilliseconds);

/// <summary>What a client needs to know once, when it joins.</summary>
public sealed record SessionInfo(
    ulong Token, ushort PlayerId, string ServerName, string MapId, string MapHash, int TickRate,
    int SnapshotEveryTicks, int MaxHealth, MovementSettings Movement, int FireIntervalTicks, float WeaponRange);

internal static class MessageFormat
{
    private const float AngleScale = short.MaxValue / MathF.PI;

    /// <summary>Upper bound of one serialized player, used to split large matches over several packets.</summary>
    public const int PlayerSize = 19;
    public const int ShotSize = 34;

    public static void Write(PacketWriter writer, in PlayerSnapshot player) => writer
        .UShort(player.PlayerId).Vector(player.Position)
        .Short(PackAngle(player.Yaw)).Short(PackAngle(player.Pitch))
        .Byte((byte)((player.Crouching ? 1 : 0) | (player.Alive ? 2 : 0)));

    public static PlayerSnapshot ReadPlayer(ref PacketReader reader)
    {
        ushort id = reader.UShort();
        Vector3 position = reader.Vector();
        float yaw = reader.Short() / AngleScale;
        float pitch = reader.Short() / AngleScale;
        byte flags = reader.Byte();
        return new PlayerSnapshot(id, position, yaw, pitch, (flags & 1) != 0, (flags & 2) != 0);
    }

    public static void Write(PacketWriter writer, in ShotEvent shot) => writer
        .UInt(shot.EventId).UShort(shot.ShooterId).Vector(shot.Origin).Vector(shot.End)
        .UShort(shot.VictimId).Byte((byte)shot.Zone).Bool(shot.Killed);

    public static ShotEvent ReadShot(ref PacketReader reader) => new(
        reader.UInt(), reader.UShort(), reader.Vector(), reader.Vector(), reader.UShort(), (HitZone)reader.Byte(), reader.Bool());

    public static void Write(PacketWriter writer, in PlayerState state) => writer
        .Vector(state.Position).Vector(state.Velocity).Float(state.Yaw).Float(state.Pitch)
        .Byte((byte)((state.OnGround ? 1 : 0) | (state.Crouching ? 2 : 0)))
        .UShort((ushort)Math.Clamp(state.FireCooldownTicks, 0, ushort.MaxValue));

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
        state.FireCooldownTicks = reader.UShort();
        return state;
    }

    public static void Write(PacketWriter writer, in PlayerInput input) => writer
        .UShort((ushort)input.Buttons).Float(input.Yaw).Float(input.Pitch).Double(input.ViewTick);

    public static PlayerInput ReadInput(ref PacketReader reader, uint sequence) =>
        new(sequence, (InputButtons)reader.UShort(), reader.Float(), reader.Float(), reader.Double());

    public static void Write(PacketWriter writer, SessionInfo info)
    {
        writer.ULong(info.Token).UShort(info.PlayerId).Text(info.ServerName).Text(info.MapId).Text(info.MapHash)
            .UShort((ushort)info.TickRate).Byte((byte)info.SnapshotEveryTicks).Int(info.MaxHealth);
        MovementSettings movement = info.Movement;
        writer.Float(movement.RunSpeed).Float(movement.WalkSpeed).Float(movement.CrouchSpeed)
            .Float(movement.GroundAcceleration).Float(movement.AirAcceleration)
            .Float(movement.JumpSpeed).Float(movement.Gravity).Float(movement.MaxFallSpeed)
            .Int(info.FireIntervalTicks).Float(info.WeaponRange);
    }

    public static SessionInfo ReadSession(ref PacketReader reader) => new(
        reader.ULong(), reader.UShort(), TextRules.Clean(reader.Text(), TextRules.MaxServerNameLength), reader.Text(), reader.Text(),
        reader.UShort(), reader.Byte(), reader.Int(),
        new MovementSettings
        {
            RunSpeed = reader.Float(),
            WalkSpeed = reader.Float(),
            CrouchSpeed = reader.Float(),
            GroundAcceleration = reader.Float(),
            AirAcceleration = reader.Float(),
            JumpSpeed = reader.Float(),
            Gravity = reader.Float(),
            MaxFallSpeed = reader.Float(),
        },
        reader.Int(), reader.Float());

    private static short PackAngle(float angle) => (short)MathF.Round(Math.Clamp(angle, -MathF.PI, MathF.PI) * AngleScale);
}
