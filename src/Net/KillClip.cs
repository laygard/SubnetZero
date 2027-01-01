using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using SubnetZero.Core;

namespace SubnetZero.Net;

/// <summary>What the killer saw and held at one moment.</summary>
/// <param name="Yaw">With the recoil, so exactly where the weapon pointed.</param>
/// <param name="Spin">0 to 1, for weapons that have to get up to speed.</param>
public readonly record struct KillClipView(
    Vector3 Position, float Yaw, float Pitch, bool Crouching, bool OnGround, bool Zoomed, byte Weapon, float AimShare, ushort ReloadTicks, float Spin, byte Magazine)
{
    public ShieldLook Shield { get; init; } = ShieldLook.None;
    public bool Torch { get; init; }
}

/// <summary>Somebody the killer could see.</summary>
/// <param name="Moments">One for every frame, null while there was a wall in between.</param>
public sealed record KillClipPlayer(ushort Id, DisguiseMessage? Disguise, IReadOnlyList<PlayerSnapshot?> Moments);

/// <summary>A grenade, a bolt or a thrown knife on its way.</summary>
public sealed record KillClipThing(byte Weapon, Vector3 Rotation, IReadOnlyList<Vector3?> Places);

public readonly record struct KillClipBlast(uint Tick, Vector3 Position, float Radius);

/// <summary>
/// A few seconds before a death, as the killer saw them. The server records them, decides who may see them and leaves out
/// everybody the killer could not see. Clients never put such a replay together on their own.
/// </summary>
public sealed record KillClip
{
    public const int MaxFrames = 2000;
    private const float AngleScale = short.MaxValue / MathF.PI;

    /// <summary>Centimeters, for everything but the camera itself.</summary>
    private const float PlaceScale = 100;
    private const float SizeScale = 80;

    public required ushort Killer { get; init; }
    public required ushort Victim { get; init; }

    /// <summary>With the clip, because somebody may have left since then.</summary>
    public required string KillerName { get; init; }
    public required string VictimName { get; init; }
    public byte KillerTeam { get; init; }
    public byte VictimTeam { get; init; }

    /// <summary>What has killed. Not always what the killer had in the hands at that moment.</summary>
    public required byte Weapon { get; init; }
    public bool Headshot { get; init; }

    /// <summary>What the killer had left right after the kill, 0 for somebody who was already dead.</summary>
    public ushort KillerHealth { get; init; }

    /// <summary>Meters from the killer to the victim.</summary>
    public float Distance { get; init; }

    /// <summary>The last kill of a round or match, for everybody.</summary>
    public bool Final { get; init; }

    public required int TickRate { get; init; }

    /// <summary>Ticks from one frame to the next.</summary>
    public required int Step { get; init; }
    public required uint FirstTick { get; init; }
    public required uint KillTick { get; init; }
    public required IReadOnlyList<KillClipView> Views { get; init; }
    public IReadOnlyList<KillClipPlayer> Players { get; init; } = [];
    public IReadOnlyList<KillClipThing> Things { get; init; } = [];
    public IReadOnlyList<(uint Tick, GameEvent Event)> Events { get; init; } = [];
    public IReadOnlyList<KillClipBlast> Blasts { get; init; } = [];

    public float Seconds => (Views.Count - 1) * Step / (float)TickRate;

    public byte[] Write()
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write(Killer);
        writer.Write(Victim);
        WriteText(writer, KillerName);
        WriteText(writer, VictimName);
        writer.Write(KillerTeam);
        writer.Write(VictimTeam);
        writer.Write(Weapon);
        writer.Write((byte)((Headshot ? 1 : 0) | (Final ? 2 : 0)));
        writer.Write(KillerHealth);
        writer.Write(Distance);
        writer.Write((ushort)TickRate);
        writer.Write((byte)Step);
        writer.Write(FirstTick);
        writer.Write(KillTick);
        writer.Write((ushort)Views.Count);
        foreach (KillClipView view in Views)
        {
            WriteVector(writer, view.Position);
            writer.Write(PackAngle(view.Yaw));
            writer.Write(PackAngle(view.Pitch));
            writer.Write((byte)((view.Crouching ? 1 : 0) | (view.OnGround ? 2 : 0) | (view.Zoomed ? 4 : 0) | (view.Torch ? 8 : 0)));
            writer.Write(view.Weapon);
            writer.Write(PackShare(view.AimShare));
            writer.Write(view.ReloadTicks);
            writer.Write(PackShare(view.Spin));
            writer.Write(view.Magazine);
            WriteShield(writer, view.Shield);
        }

        writer.Write((byte)Players.Count);
        foreach (KillClipPlayer player in Players)
        {
            writer.Write(player.Id);
            WriteText(writer, player.Disguise?.Model ?? "");
            if (player.Disguise is DisguiseMessage disguise)
            {
                WriteVector(writer, disguise.Size);
                writer.Write(disguise.Scale);
            }

            // The things stay the same most of the time, so every moment only says which of the sets it was.
            List<IReadOnlyList<WornMessage>> worn = [.. player.Moments.Select(moment => moment?.Worn ?? []).Where(things => things.Count > 0).Distinct().Take(byte.MaxValue)];
            writer.Write((byte)worn.Count);
            foreach (IReadOnlyList<WornMessage> things in worn)
            {
                writer.Write((byte)things.Count);
                foreach (WornMessage thing in things)
                {
                    WriteText(writer, thing.Part);
                    WriteText(writer, thing.Model);
                    WriteText(writer, thing.Color);
                    WriteText(writer, thing.Bone);
                    WriteVector(writer, thing.Position);
                }
            }

            WriteRuns(writer, player.Moments, moment =>
            {
                WritePlace(writer, moment.Position);
                writer.Write(PackAngle(moment.Yaw));
                writer.Write(PackAngle(moment.Pitch));
                writer.Write((byte)((moment.Crouching ? 1 : 0) | (moment.Alive ? 2 : 0) | (moment.Protected ? 4 : 0) | (moment.Team << 3) | (moment.Reloading ? 128 : 0)));
                writer.Write(moment.Weapon);
                WriteShield(writer, moment.Shield);
                writer.Write((byte)Math.Clamp(MathF.Round(moment.Size * SizeScale), 1, byte.MaxValue));
                writer.Write((byte)(worn.IndexOf(moment.Worn) + 1));
                writer.Write(moment.Torch);
            });
        }

        writer.Write((byte)Things.Count);
        foreach (KillClipThing thing in Things)
        {
            writer.Write(thing.Weapon);
            WriteVector(writer, thing.Rotation);
            WriteRuns(writer, thing.Places, place => WritePlace(writer, place));
        }

        var packed = new PacketWriter();
        writer.Write((ushort)Events.Count);
        foreach ((uint tick, GameEvent item) in Events)
        {
            MessageFormat.Write(packed.Clear().UShort((ushort)(tick - FirstTick)), item);
            writer.Write(packed.Data);
        }

        writer.Write((byte)Blasts.Count);
        foreach (KillClipBlast blast in Blasts)
        {
            writer.Write((ushort)(blast.Tick - FirstTick));
            WriteVector(writer, blast.Position);
            writer.Write(blast.Radius);
        }

        writer.Flush();
        return stream.ToArray();
    }

    /// <summary>Returns null for damaged data.</summary>
    public static KillClip? Read(ReadOnlySpan<byte> data)
    {
        var reader = new PacketReader(data);
        ushort killer = reader.UShort();
        ushort victim = reader.UShort();
        string killerName = TextRules.Clean(reader.Text(), TextRules.MaxPlayerNameLength);
        string victimName = TextRules.Clean(reader.Text(), TextRules.MaxPlayerNameLength);
        byte killerTeam = reader.Byte();
        byte victimTeam = reader.Byte();
        byte weapon = reader.Byte();
        byte flags = reader.Byte();
        ushort health = reader.UShort();
        float distance = reader.Float();
        int tickRate = reader.UShort();
        int step = reader.Byte();
        uint first = reader.UInt();
        uint kill = reader.UInt();
        int count = reader.UShort();
        if (reader.Failed || count is 0 or > MaxFrames || tickRate == 0 || step == 0)
        {
            return null;
        }

        var views = new KillClipView[count];
        for (int i = 0; i < count && !reader.Failed; i++)
        {
            Vector3 position = reader.Vector();
            (float yaw, float pitch) = (reader.Short() / AngleScale, reader.Short() / AngleScale);
            byte state = reader.Byte();
            views[i] = new KillClipView(
                position, yaw, pitch, (state & 1) != 0, (state & 2) != 0, (state & 4) != 0, reader.Byte(), reader.Byte() / 255f, reader.UShort(), reader.Byte() / 255f, reader.Byte())
            {
                Shield = ReadShield(ref reader), Torch = (state & 8) != 0,
            };
        }

        var players = new List<KillClipPlayer>();
        for (int left = reader.Byte(); left > 0 && !reader.Failed; left--)
        {
            ushort id = reader.UShort();
            string model = reader.Text();
            DisguiseMessage? disguise = model.Length == 0 ? null : new DisguiseMessage(id, model, reader.Vector(), reader.Float());
            var worn = new List<IReadOnlyList<WornMessage>> { Array.Empty<WornMessage>() };
            for (int sets = reader.Byte(); sets > 0 && !reader.Failed; sets--)
            {
                var things = new List<WornMessage>();
                for (int more = reader.Byte(); more > 0 && !reader.Failed; more--)
                {
                    things.Add(new WornMessage(id, reader.Text(), reader.Text(), TextRules.Clean(reader.Text(), 9), reader.Text(), reader.Vector()));
                }

                worn.Add(things);
            }

            var moments = new PlayerSnapshot?[count];
            foreach (int i in ReadRuns(ref reader, count))
            {
                Vector3 place = ReadPlace(ref reader);
                (float yaw, float pitch) = (reader.Short() / AngleScale, reader.Short() / AngleScale);
                byte state = reader.Byte();
                moments[i] = new PlayerSnapshot(id, place, yaw, pitch, (state & 1) != 0, (state & 2) != 0, (byte)((state >> 3) & 15), (state & 4) != 0, reader.Byte(), (state & 128) != 0)
                {
                    Shield = ReadShield(ref reader), Size = reader.Byte() / SizeScale, Worn = reader.Byte() is byte set && set < worn.Count ? worn[set] : [], Torch = reader.Bool(),
                };
            }

            players.Add(new KillClipPlayer(id, disguise, moments));
        }

        var flying = new List<KillClipThing>();
        for (int left = reader.Byte(); left > 0 && !reader.Failed; left--)
        {
            byte number = reader.Byte();
            Vector3 rotation = reader.Vector();
            var places = new Vector3?[count];
            foreach (int i in ReadRuns(ref reader, count))
            {
                places[i] = ReadPlace(ref reader);
            }

            flying.Add(new KillClipThing(number, rotation, places));
        }

        var events = new List<(uint, GameEvent)>();
        for (int left = reader.UShort(); left > 0 && !reader.Failed; left--)
        {
            events.Add((first + reader.UShort(), MessageFormat.ReadEvent(ref reader)));
        }

        var blasts = new List<KillClipBlast>();
        for (int left = reader.Byte(); left > 0 && !reader.Failed; left--)
        {
            blasts.Add(new KillClipBlast(first + reader.UShort(), reader.Vector(), reader.Float()));
        }

        return reader.Failed ? null : new KillClip
        {
            Killer = killer, Victim = victim, KillerName = killerName, VictimName = victimName, KillerTeam = killerTeam, VictimTeam = victimTeam,
            Weapon = weapon, KillerHealth = health, Distance = distance, Headshot = (flags & 1) != 0, Final = (flags & 2) != 0, TickRate = tickRate, Step = step, FirstTick = first, KillTick = kill,
            Views = views, Players = players, Things = flying, Events = events, Blasts = blasts,
        };
    }

    /// <summary>Only the parts that exist: how many are missing, how many follow, and those.</summary>
    private static void WriteRuns<T>(BinaryWriter writer, IReadOnlyList<T?> values, Action<T> write)
        where T : struct
    {
        // First all runs and then all values, so that the reader knows the places before it needs them.
        var runs = new List<(int Start, int Count)>();
        for (int i = 0; i < values.Count; i++)
        {
            if (values[i] is null)
            {
                continue;
            }

            if (runs.Count > 0 && runs[^1].Start + runs[^1].Count == i)
            {
                runs[^1] = (runs[^1].Start, runs[^1].Count + 1);
            }
            else
            {
                runs.Add((i, 1));
            }
        }

        writer.Write((ushort)runs.Count);
        foreach ((int start, int count) in runs)
        {
            writer.Write((ushort)start);
            writer.Write((ushort)count);
        }

        foreach (T? value in values.Where(value => value is not null))
        {
            write(value!.Value);
        }
    }

    private static List<int> ReadRuns(ref PacketReader reader, int count)
    {
        var places = new List<int>();
        for (int left = reader.UShort(); left > 0 && !reader.Failed; left--)
        {
            int start = reader.UShort();
            int length = reader.UShort();
            for (int i = start; i < start + length && i < count && places.Count < count; i++)
            {
                places.Add(i);
            }
        }

        return places;
    }

    private static void WriteShield(BinaryWriter writer, in ShieldLook shield)
    {
        writer.Write(shield.Weapon);
        if (shield.Exists)
        {
            writer.Write(PackShare(shield.Raised));
            writer.Write(shield.Cracks);
        }
    }

    private static ShieldLook ReadShield(ref PacketReader reader)
    {
        byte weapon = reader.Byte();
        return weapon == WeaponSlot.NoWeapon ? ShieldLook.None : new ShieldLook(weapon, reader.Byte() / 255f, reader.Byte());
    }

    private static void WriteText(BinaryWriter writer, string text)
    {
        byte[] data = System.Text.Encoding.UTF8.GetBytes(text);
        writer.Write((byte)Math.Min(data.Length, byte.MaxValue));
        writer.Write(data, 0, Math.Min(data.Length, byte.MaxValue));
    }

    private static void WriteVector(BinaryWriter writer, Vector3 value)
    {
        writer.Write(value.X);
        writer.Write(value.Y);
        writer.Write(value.Z);
    }

    private static void WritePlace(BinaryWriter writer, Vector3 value)
    {
        writer.Write(PackPlace(value.X));
        writer.Write(PackPlace(value.Y));
        writer.Write(PackPlace(value.Z));
    }

    private static Vector3 ReadPlace(ref PacketReader reader) => new Vector3(reader.Short(), reader.Short(), reader.Short()) / PlaceScale;

    private static short PackPlace(float value) => (short)Math.Clamp(MathF.Round(value * PlaceScale), short.MinValue, short.MaxValue);

    private static byte PackShare(float value) => (byte)MathF.Round(Math.Clamp(value, 0, 1) * 255);

    private static short PackAngle(float angle) => (short)MathF.Round(MathF.IEEERemainder(angle, MathF.Tau) * AngleScale);
}
