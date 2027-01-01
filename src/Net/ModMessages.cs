using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text;
using SubnetZero.Core;
using SubnetZero.ModApi;

namespace SubnetZero.Net;

/// <summary>Look of a player: numbers in the lists of characters and skins.</summary>
public sealed record Cosmetics(byte Character, IReadOnlyList<byte> Skins)
{
    public const int MaxSkins = 64;

    public static Cosmetics Default { get; } = new(0, []);
}

public sealed record ModAction(string Id, string NameKey, string DefaultKey);

/// <summary>Rare things the server tells a client, in order and without loss.</summary>
public abstract record ServerMessage;

public sealed record ActionsMessage(IReadOnlyList<ModAction> Actions) : ServerMessage;

public sealed record HudMessage(string Key, string Text) : ServerMessage;

public sealed record NoticeMessage(string Text) : ServerMessage;

public sealed record MenuMessage(int Number, string Title, IReadOnlyList<string> Items) : ServerMessage;

public sealed record SoundMessage(string File, float Volume) : ServerMessage;

public sealed record SoundAtMessage(string File, Vector3 Position, float Distance) : ServerMessage;

public sealed record LineMessage(Vector3 From, Vector3 To, string Color, float Seconds) : ServerMessage;

/// <param name="Rotation">Degrees around x, y and z.</param>
public sealed record EntityMessage(ushort Id, string Shape, string Model, Vector3 Size, string Color, Vector3 Position, Vector3 Rotation) : ServerMessage
{
    /// <summary>Turns and floats up and down. Only for the picture.</summary>
    public bool Hovers { get; init; }
}

public sealed record EntityRemovedMessage(ushort Id) : ServerMessage;

/// <summary>A marked place, see <see cref="ModApi.MarkerDescription"/>.</summary>
public sealed record MarkerMessage(string Id, Vector3 Position, float Radius, string Color, string Label, string Status) : ServerMessage
{
    /// <summary>The player it moves along with, 0 for a fixed place.</summary>
    public ushort Player { get; init; }
}

public sealed record MarkerRemovedMessage(string Id) : ServerMessage;

/// <summary>The tree of a tournament, see <see cref="ModApi.BracketDescription"/>. Without duels there is none.</summary>
public sealed record BracketMessage(BracketDescription Bracket) : ServerMessage;

public sealed record CosmeticsMessage(ushort PlayerId, Cosmetics Cosmetics) : ServerMessage;

/// <summary>A player looks like an object. An empty model ends it.</summary>
public sealed record DisguiseMessage(ushort PlayerId, string Model, Vector3 Size, float Scale = 1) : ServerMessage;

/// <summary>A model on the body of a player, see <see cref="ModApi.WornDescription"/>. An empty model takes it away.</summary>
public sealed record WornMessage(ushort PlayerId, string Part, string Model, string Color, string Bone, Vector3 Position) : ServerMessage;

/// <summary>A timed effect on the player who gets this message, see <see cref="ModApi.EffectDescription"/>. 0 seconds end it.</summary>
public sealed record EffectMessage(string Id, string Label, string Icon, string Color, string View, float Seconds) : ServerMessage;

/// <summary>How large a player is, for the figure and for what can be hit. 1 is the usual size.</summary>
public sealed record SizeMessage(ushort PlayerId, float Size) : ServerMessage;

public sealed record CoverMessage(string Color, float Seconds) : ServerMessage;

public sealed record ChatMessage(string Text) : ServerMessage;

/// <param name="Banned">Numbers of weapons that nobody can get.</param>
/// <param name="Night">Whether it is night. Everybody has to see the same.</param>
/// <param name="Weather">Whether it rains, the same for everybody as well.</param>
/// <param name="Shop">Whether weapons are bought. Only counts in modes that leave it to the host.</param>
public sealed record RulesMessage(string MapId, int MaxHealth, MovementSettings Movement, IReadOnlyList<byte> Banned, bool Night, Weather Weather, bool Shop, byte Grenades = 0) : ServerMessage
{
    public MatchInfo? Match { get; init; }
}

public sealed record PhaseMessage(string Name) : ServerMessage;

public sealed record BannerMessage(string Text, float Seconds) : ServerMessage;

/// <summary>This player was blinded.</summary>
public sealed record FlashMessage(float Seconds) : ServerMessage;

public sealed record SmokeMessage(Vector3 Position, float Radius, float Seconds) : ServerMessage;

public sealed record ExplosionMessage(Vector3 Position, float Radius) : ServerMessage;

/// <param name="Seconds">0 if the fire at this place goes out.</param>
public sealed record FireMessage(Vector3 Position, float Radius, float Seconds) : ServerMessage;

/// <summary>Something that only sounds like a shot.</summary>
public sealed record DecoyMessage(Vector3 Position, byte Weapon) : ServerMessage;

/// <summary>One piece of the decoration breaks.</summary>
/// <param name="Direction">Where the parts fly.</param>
public sealed record DecorBrokenMessage(ushort Index, Vector3 Direction) : ServerMessage;

/// <summary>A script has put something on the map. It gets the next number.</summary>
/// <param name="Type">Number in the list of all kinds.</param>
public sealed record DecorAddedMessage(ushort Type, Vector3 Position, float Yaw) : ServerMessage;

/// <summary>What is missing without anything to see, for guests who come late and after changes by scripts.</summary>
/// <param name="Gone">One bit for each piece.</param>
public sealed record DecorStateMessage(byte[] Gone) : ServerMessage;

/// <summary>One piece of the decoration gets another trace or looks more damaged than before.</summary>
/// <param name="Damage">0 for new and 255 for ruined.</param>
/// <param name="Hit">Null if only the damage has changed.</param>
public sealed record DecorHurtMessage(ushort Index, byte Damage, DecorHit? Hit) : ServerMessage;

/// <summary>One piece of the decoration falls, or lies somewhere else already. See <see cref="DecorPush"/>.</summary>
public sealed record DecorPushedMessage(ushort Index, uint Tick, Vector3 Velocity, Vector3 Spin, Vector3 End, System.Numerics.Quaternion EndTurn, float Duration, bool Afloat) : ServerMessage
{
    public DecorPushedMessage(in DecorPush push, uint tick)
        : this((ushort)push.Index, tick, push.Velocity, push.Spin, push.End, push.EndTurn, push.Duration, push.Afloat)
    {
    }

    public DecorPush Push(int tickRate) => new(Index, Tick / (double)tickRate, Velocity, Spin, End, EndTurn, Duration, Afloat);
}

/// <summary>The same for one of the large things of the map, see <see cref="MapThing"/>.</summary>
public sealed record ThingPushedMessage(DecorPushedMessage Way) : ServerMessage;

/// <summary>A large thing gets a dent or loses the air of a tire.</summary>
/// <param name="Hit">Its place is seen from the center of mass, with the thing at home.</param>
public sealed record ThingHurtMessage(byte Index, byte FlatTires, DecorHit? Hit) : ServerMessage;

/// <summary>How much a vehicle has taken, and since which tick it burns, 0 if it does not.</summary>
public sealed record VehicleWornMessage(byte Index, byte Damage, uint BurnsSince) : ServerMessage;

/// <summary>A wall gets cracks or falls.</summary>
/// <param name="Direction">Where the parts fly.</param>
public sealed record BreachMessage(byte Index, byte Stage, Vector3 Direction) : ServerMessage;

/// <summary>How every breakable wall looks, for guests who come late.</summary>
public sealed record BreachStateMessage(byte[] Stages) : ServerMessage;

/// <summary>Glass gets another crack or falls out of its frame.</summary>
/// <param name="Place">Where it was hit, -1 to 1 from the middle to the edges.</param>
public sealed record PaneMessage(ushort Index, PaneStage Stage, System.Numerics.Vector2 Place, Vector3 Direction) : ServerMessage;

/// <summary>All glass that is damaged, for guests who come late. See <see cref="PaneField.Describe"/>.</summary>
public sealed record PaneStateMessage(byte[] Stages) : ServerMessage;

/// <summary>The table of a whole evening. The awards follow right behind it.</summary>
public sealed record EveningMessage(int Matches, int Minutes, IReadOnlyList<EveningRow> Rows) : ServerMessage;

public sealed record EveningAwardsMessage(IReadOnlyList<EveningAward> Awards, float Seconds) : ServerMessage;

/// <summary>All smoke and fire disappears, and the decoration is complete again.</summary>
public sealed record FieldClearedMessage : ServerMessage;

/// <summary>The red alarm of a map starts or ends, see <see cref="MapLight.RedAlert"/>.</summary>
/// <param name="Always">It goes on for the whole match, and only the emergency light is on.</param>
public sealed record AlarmMessage(bool On, bool Always = false) : ServerMessage;

/// <summary>What the water of the map does now. How high it is stands in every snapshot.</summary>
/// <param name="Seconds">Until the next phase, 0 if none follows.</param>
public sealed record WaterMessage(WaterPhase Phase, float Seconds) : ServerMessage;

/// <summary>One piece of a <see cref="KillClip"/>, which is too large for a single message.</summary>
public sealed record KillClipPart(ushort Clip, ushort Part, ushort Parts, byte[] Data) : ServerMessage
{
    public const int Size = 900;
}

internal enum ClientMessageType : byte
{
    /// <summary>Everything is loaded, the player can start.</summary>
    Ready = 1,
    Cosmetics = 2,
    MenuSelected = 3,
    Buy = 4,
    Drop = 5,

    /// <summary>Which grenades this player would like to start with, see <see cref="GrenadeSet"/>.</summary>
    Grenades = 6,

    /// <summary>How long this player wants to see the own death again, see <see cref="KillCamWish"/>.</summary>
    KillCam = 40,
    KillCamSkipped = 41,
}

internal static class ModMessageFormat
{
    private const int MaxText = 100;

    public static PacketWriter Write(PacketWriter writer, ServerMessage message)
    {
        writer.Clear();
        switch (message)
        {
            case ActionsMessage actions:
                writer.Byte(1).Byte((byte)actions.Actions.Count);
                foreach (ModAction action in actions.Actions)
                {
                    writer.Text(action.Id).Text(action.NameKey).Text(action.DefaultKey);
                }

                break;
            case HudMessage hud:
                writer.Byte(2).Text(hud.Key).Text(Short(hud.Text));
                break;
            case NoticeMessage notice:
                writer.Byte(3).Text(Short(notice.Text));
                break;
            case MenuMessage menu:
                writer.Byte(4).Int(menu.Number).Text(Short(menu.Title)).Byte((byte)menu.Items.Count);
                foreach (string item in menu.Items)
                {
                    writer.Text(TextRules.Clean(item, 40));
                }

                break;
            case SoundMessage sound:
                writer.Byte(5).Text(sound.File).Float(sound.Volume);
                break;
            case SoundAtMessage sound:
                writer.Byte(6).Text(sound.File).Vector(sound.Position).Float(sound.Distance);
                break;
            case LineMessage line:
                writer.Byte(7).Vector(line.From).Vector(line.To).Text(line.Color).Float(line.Seconds);
                break;
            case EntityMessage entity:
                writer.Byte(8).UShort(entity.Id).Text(entity.Shape).Text(entity.Model).Vector(entity.Size).Text(entity.Color).Vector(entity.Position).Vector(entity.Rotation).Bool(entity.Hovers);
                break;
            case EntityRemovedMessage removed:
                writer.Byte(9).UShort(removed.Id);
                break;
            case CosmeticsMessage cosmetics:
                Write(writer.Byte(10).UShort(cosmetics.PlayerId), cosmetics.Cosmetics);
                break;
            case PhaseMessage phase:
                writer.Byte(11).Text(phase.Name);
                break;
            case BannerMessage banner:
                writer.Byte(12).Text(Short(banner.Text)).Float(banner.Seconds);
                break;
            case FlashMessage flash:
                writer.Byte(13).Float(flash.Seconds);
                break;
            case SmokeMessage smoke:
                writer.Byte(14).Vector(smoke.Position).Float(smoke.Radius).Float(smoke.Seconds);
                break;
            case ExplosionMessage explosion:
                writer.Byte(15).Vector(explosion.Position).Float(explosion.Radius);
                break;
            case FieldClearedMessage:
                writer.Byte(16);
                break;
            case RulesMessage rules:
                MessageFormat.Write(writer.Byte(18).Text(rules.MapId).Int(rules.MaxHealth), rules.Movement);
                writer.Byte((byte)rules.Banned.Count).Bytes(rules.Banned.ToArray()).Bool(rules.Night).Byte((byte)rules.Weather).Bool(rules.Shop).Byte(rules.Grenades);
                rules.Match?.Write(writer, ReliableStream.MaxMessageSize);
                break;
            case DisguiseMessage disguise:
                writer.Byte(19).UShort(disguise.PlayerId).Text(disguise.Model).Vector(disguise.Size).Float(disguise.Scale);
                break;
            case CoverMessage cover:
                writer.Byte(20).Text(cover.Color).Float(cover.Seconds);
                break;
            case FireMessage fire:
                writer.Byte(21).Vector(fire.Position).Float(fire.Radius).Float(fire.Seconds);
                break;
            case DecoyMessage decoy:
                writer.Byte(22).Vector(decoy.Position).Byte(decoy.Weapon);
                break;
            case DecorBrokenMessage broken:
                writer.Byte(23).UShort(broken.Index).Bytes(PackDirection(broken.Direction));
                break;
            case DecorAddedMessage added:
                writer.Byte(24).UShort(added.Type).Vector(added.Position).Float(added.Yaw);
                break;
            case DecorStateMessage state:
                writer.Byte(25).Byte((byte)state.Gone.Length).Bytes(state.Gone);
                break;
            case DecorHurtMessage hurt:
                WriteHit(writer.Byte(66).UShort(hurt.Index).Byte(hurt.Damage), hurt.Hit);
                break;
            case ThingHurtMessage bent:
                WriteHit(writer.Byte(68).Byte(bent.Index).Byte(bent.FlatTires), bent.Hit);
                break;
            case VehicleWornMessage worn:
                writer.Byte(73).Byte(worn.Index).Byte(worn.Damage).UInt(worn.BurnsSince);
                break;
            case DecorPushedMessage pushed:
                WritePush(writer.Byte(67), pushed);
                break;
            case ThingPushedMessage large:
                WritePush(writer.Byte(69), large.Way);
                break;
            case BreachMessage breach:
                writer.Byte(60).Byte(breach.Index).Byte(breach.Stage).Bytes(PackDirection(breach.Direction));
                break;
            case BreachStateMessage breaches:
                writer.Byte(61).Byte((byte)breaches.Stages.Length).Bytes(breaches.Stages);
                break;
            case PaneMessage pane:
                writer.Byte(64).UShort(pane.Index).Byte((byte)pane.Stage).Byte(PackShare(pane.Place.X)).Byte(PackShare(pane.Place.Y)).Bytes(PackDirection(pane.Direction));
                break;
            case PaneStateMessage panes:
                writer.Byte(65).UShort((ushort)panes.Stages.Length).Bytes(panes.Stages);
                break;
            case MarkerMessage marker:
                writer.Byte(26).Text(marker.Id).Vector(marker.Position).Float(marker.Radius).Text(marker.Color).Text(Short(marker.Label)).Text(Short(marker.Status)).UShort(marker.Player);
                break;
            case BracketMessage tree:
                BracketFormat.Write(writer.Byte(72), tree.Bracket);
                break;
            case MarkerRemovedMessage removed:
                writer.Byte(27).Text(removed.Id);
                break;
            case WornMessage worn:
                writer.Byte(40).UShort(worn.PlayerId).Text(worn.Part).Text(worn.Model).Text(worn.Color).Text(worn.Bone).Vector(worn.Position);
                break;
            case EffectMessage effect:
                writer.Byte(41).Text(effect.Id).Text(Short(effect.Label)).Text(effect.Icon).Text(effect.Color).Text(effect.View).Float(effect.Seconds);
                break;
            case SizeMessage size:
                writer.Byte(42).UShort(size.PlayerId).Float(size.Size);
                break;
            case KillClipPart clip:
                writer.Byte(43).UShort(clip.Clip).UShort(clip.Part).UShort(clip.Parts).UShort((ushort)clip.Data.Length).Bytes(clip.Data);
                break;
            case AlarmMessage alarm:
                writer.Byte(90).Bool(alarm.On).Bool(alarm.Always);
                break;
            case WaterMessage water:
                writer.Byte(44).Byte((byte)water.Phase).Float(water.Seconds);
                break;
            case EveningMessage evening:
                writer.Byte(70).UShort((ushort)Math.Min(evening.Matches, ushort.MaxValue)).UShort((ushort)Math.Min(evening.Minutes, ushort.MaxValue));
                WriteFitting(writer, evening.Rows, row => 1 + Encoding.UTF8.GetByteCount(row.Name) + 8,
                    row => writer.Text(row.Name).UShort(row.Matches).UShort(row.Wins).UShort(row.Kills).UShort(row.Deaths));
                break;
            case EveningAwardsMessage awards:
                writer.Byte(71).Float(awards.Seconds);
                WriteFitting(writer, awards.Awards, award => 7 + Encoding.UTF8.GetByteCount(award.Name) + Encoding.UTF8.GetByteCount(award.Other),
                    award => writer.Byte((byte)award.Kind).Text(award.Name).Text(award.Other).Int(award.Value));
                break;
            case ChatMessage chat:
                writer.Byte(17).Text(Short(chat.Text));
                break;
        }

        return writer;
    }

    /// <summary>Returns null for unknown or damaged messages.</summary>
    public static ServerMessage? Read(byte[] data)
    {
        var reader = new PacketReader(data);
        ServerMessage? message = null;
        switch (reader.Byte())
        {
            case 1:
                var actions = new ModAction[reader.Byte()];
                for (int i = 0; i < actions.Length; i++)
                {
                    actions[i] = new ModAction(reader.Text(), reader.Text(), reader.Text());
                }

                message = new ActionsMessage(actions);
                break;
            case 2:
                message = new HudMessage(reader.Text(), TextRules.Clean(reader.Text(), 100));
                break;
            case 3:
                message = new NoticeMessage(TextRules.Clean(reader.Text(), 100));
                break;
            case 4:
                int number = reader.Int();
                string title = TextRules.Clean(reader.Text(), 100);
                string[] items = new string[reader.Byte()];
                for (int i = 0; i < items.Length; i++)
                {
                    items[i] = TextRules.Clean(reader.Text(), 100);
                }

                message = new MenuMessage(number, title, items);
                break;
            case 5:
                message = new SoundMessage(reader.Text(), reader.Float());
                break;
            case 6:
                message = new SoundAtMessage(reader.Text(), reader.Vector(), reader.Float());
                break;
            case 7:
                message = new LineMessage(reader.Vector(), reader.Vector(), reader.Text(), reader.Float());
                break;
            case 8:
                message = new EntityMessage(reader.UShort(), reader.Text(), reader.Text(), reader.Vector(), reader.Text(), reader.Vector(), reader.Vector()) { Hovers = reader.Bool() };
                break;
            case 9:
                message = new EntityRemovedMessage(reader.UShort());
                break;
            case 10:
                message = new CosmeticsMessage(reader.UShort(), ReadCosmetics(ref reader));
                break;
            case 11:
                message = new PhaseMessage(TextRules.Clean(reader.Text(), MaxText));
                break;
            case 12:
                message = new BannerMessage(TextRules.Clean(reader.Text(), MaxText), reader.Float());
                break;
            case 13:
                message = new FlashMessage(reader.Float());
                break;
            case 14:
                message = new SmokeMessage(reader.Vector(), reader.Float(), reader.Float());
                break;
            case 15:
                message = new ExplosionMessage(reader.Vector(), reader.Float());
                break;
            case 16:
                message = new FieldClearedMessage();
                break;
            case 17:
                message = new ChatMessage(TextRules.Clean(reader.Text(), MaxText));
                break;
            case 18:
                message = new RulesMessage(reader.Text(), reader.Int(), MessageFormat.ReadMovement(ref reader), reader.Bytes(reader.Byte()), reader.Bool(), (Weather)Math.Min(reader.Byte(), (byte)Weather.Storm), reader.Bool(), reader.Byte()) { Match = MatchInfo.Read(ref reader) };
                break;
            case 19:
                message = new DisguiseMessage(reader.UShort(), reader.Text(), reader.Vector(), Math.Clamp(reader.Float(), ModApi.FormDescription.MinScale, ModApi.FormDescription.MaxScale));
                break;
            case 20:
                message = new CoverMessage(TextRules.Clean(reader.Text(), 9), reader.Float());
                break;
            case 21:
                message = new FireMessage(reader.Vector(), reader.Float(), reader.Float());
                break;
            case 22:
                message = new DecoyMessage(reader.Vector(), reader.Byte());
                break;
            case 23:
                message = new DecorBrokenMessage(reader.UShort(), UnpackDirection(reader.Bytes(3)));
                break;
            case 24:
                message = new DecorAddedMessage(reader.UShort(), reader.Vector(), reader.Float());
                break;
            case 25:
                message = new DecorStateMessage(reader.Bytes(reader.Byte()));
                break;
            case 66:
                message = new DecorHurtMessage(reader.UShort(), reader.Byte(), ReadHit(ref reader));
                break;
            case 67:
                message = ReadPush(ref reader);
                break;
            case 68:
                message = new ThingHurtMessage(reader.Byte(), reader.Byte(), ReadHit(ref reader));
                break;
            case 73:
                message = new VehicleWornMessage(reader.Byte(), reader.Byte(), reader.UInt());
                break;
            case 69:
                message = new ThingPushedMessage(ReadPush(ref reader));
                break;
            case 60:
                message = new BreachMessage(reader.Byte(), reader.Byte(), UnpackDirection(reader.Bytes(3)));
                break;
            case 61:
                message = new BreachStateMessage(reader.Bytes(reader.Byte()));
                break;
            case 64:
                message = new PaneMessage(reader.UShort(), (PaneStage)Math.Min(reader.Byte(), (byte)PaneStage.Broken), new(UnpackShare(reader.Byte()), UnpackShare(reader.Byte())), UnpackDirection(reader.Bytes(3)));
                break;
            case 65:
                message = new PaneStateMessage(reader.Bytes(reader.UShort()));
                break;
            case 26:
                message = new MarkerMessage(
                    reader.Text(), reader.Vector(), reader.Float(), TextRules.Clean(reader.Text(), 9), TextRules.Clean(reader.Text(), MaxText), TextRules.Clean(reader.Text(), MaxText)) { Player = reader.UShort() };
                break;
            case 72:
                message = new BracketMessage(BracketFormat.Read(ref reader));
                break;
            case 27:
                message = new MarkerRemovedMessage(reader.Text());
                break;
            case 41:
                message = new EffectMessage(
                    reader.Text(), TextRules.Clean(reader.Text(), MaxText), reader.Text(), TextRules.Clean(reader.Text(), 9), reader.Text(), reader.Float());
                break;
            case 42:
                message = new SizeMessage(reader.UShort(), Math.Clamp(reader.Float(), EffectValues.MinSize, EffectValues.MaxSize));
                break;
            case 40:
                message = new WornMessage(reader.UShort(), reader.Text(), reader.Text(), TextRules.Clean(reader.Text(), 9), reader.Text(), reader.Vector());
                break;
            case 43:
                message = new KillClipPart(reader.UShort(), reader.UShort(), reader.UShort(), reader.Bytes(reader.UShort()));
                break;
            case 70:
                (int matches, int minutes) = (reader.UShort(), reader.UShort());
                var rows = new EveningRow[reader.Byte()];
                for (int i = 0; i < rows.Length; i++)
                {
                    rows[i] = new EveningRow(TextRules.Clean(reader.Text(), MaxText), reader.UShort(), reader.UShort(), reader.UShort(), reader.UShort());
                }

                message = new EveningMessage(matches, minutes, rows);
                break;
            case 71:
                float shown = reader.Float();
                var awards = new EveningAward[reader.Byte()];
                for (int i = 0; i < awards.Length; i++)
                {
                    awards[i] = new EveningAward((AwardKind)reader.Byte(), TextRules.Clean(reader.Text(), MaxText), TextRules.Clean(reader.Text(), MaxText), reader.Int());
                }

                message = new EveningAwardsMessage([.. awards.Where(award => Enum.IsDefined(award.Kind))], shown);
                break;
            case 90:
                message = new AlarmMessage(reader.Bool(), reader.Bool());
                break;
            case 44:
                message = new WaterMessage((WaterPhase)reader.Byte(), reader.Float());
                break;
        }

        return reader.Failed ? null : message;
    }

    /// <summary>As many as one message can carry. Only names of many bytes for each letter can need more.</summary>
    private static void WriteFitting<T>(PacketWriter writer, IReadOnlyList<T> entries, Func<T, int> sizeOf, Action<T> write)
    {
        int room = ReliableStream.MaxMessageSize - writer.Length - 1;
        T[] fitting = [.. entries.TakeWhile(entry => (room -= sizeOf(entry)) >= 0)];
        writer.Byte((byte)fitting.Length);
        foreach (T entry in fitting)
        {
            write(entry);
        }
    }

    public static PacketWriter Write(PacketWriter writer, Cosmetics cosmetics)
    {
        writer.Byte(cosmetics.Character).Byte((byte)cosmetics.Skins.Count);
        foreach (byte skin in cosmetics.Skins)
        {
            writer.Byte(skin);
        }

        return writer;
    }

    public static Cosmetics ReadCosmetics(ref PacketReader reader)
    {
        byte character = reader.Byte();
        return new Cosmetics(character, reader.Bytes(reader.Byte()).Take(Cosmetics.MaxSkins).ToList());
    }

    /// <summary>Only for the picture, so one byte for each axis is enough.</summary>
    private static byte PackShare(float value) => (byte)Math.Clamp((int)MathF.Round((value + 1) * 127.5f), 0, 255);

    private static float UnpackShare(byte value) => (value / 127.5f) - 1;

    private static void WriteHit(PacketWriter writer, DecorHit? hit)
    {
        writer.Byte(hit is DecorHit one ? (byte)(one.Kind + 1) : (byte)0);
        if (hit is DecorHit trace)
        {
            writer.Short(Small(trace.At.X * DecorHit.UnitsPerMeter)).Short(Small(trace.At.Y * DecorHit.UnitsPerMeter)).Short(Small(trace.At.Z * DecorHit.UnitsPerMeter));
            writer.Bytes(PackDirection(trace.Way)).Byte((byte)Math.Clamp(trace.Strength * byte.MaxValue, 0, byte.MaxValue));
        }
    }

    private static DecorHit? ReadHit(ref PacketReader reader)
    {
        byte kind = reader.Byte();
        return kind == 0 ? null : new DecorHit((DecorHitKind)Math.Min(kind - 1, (int)DecorHitKind.Blast), ReadSmall(ref reader, DecorHit.UnitsPerMeter), UnpackDirection(reader.Bytes(3)), reader.Byte() / (float)byte.MaxValue);
    }

    private static void WritePush(PacketWriter writer, DecorPushedMessage pushed)
    {
        writer.UShort(pushed.Index).UInt(pushed.Tick).Vector(pushed.End);
        writer.Short(Turn(pushed.EndTurn.X)).Short(Turn(pushed.EndTurn.Y)).Short(Turn(pushed.EndTurn.Z)).Short(Turn(pushed.EndTurn.W));
        writer.UShort((ushort)Math.Clamp(MathF.Round(pushed.Duration * DecorPush.DurationUnits), 0, ushort.MaxValue)).Bool(pushed.Afloat);
        if (pushed.Duration > 0)
        {
            writer.Short(Small(pushed.Velocity.X * DecorPush.SpeedUnits)).Short(Small(pushed.Velocity.Y * DecorPush.SpeedUnits)).Short(Small(pushed.Velocity.Z * DecorPush.SpeedUnits));
            writer.Short(Small(pushed.Spin.X * DecorPush.SpeedUnits)).Short(Small(pushed.Spin.Y * DecorPush.SpeedUnits)).Short(Small(pushed.Spin.Z * DecorPush.SpeedUnits));
        }
    }

    private static DecorPushedMessage ReadPush(ref PacketReader reader)
    {
        (ushort index, uint tick, Vector3 end) = (reader.UShort(), reader.UInt(), reader.Vector());
        var turn = new System.Numerics.Quaternion(reader.Short() / DecorPush.TurnUnits, reader.Short() / DecorPush.TurnUnits, reader.Short() / DecorPush.TurnUnits, reader.Short() / DecorPush.TurnUnits);
        (float duration, bool afloat) = (reader.UShort() / DecorPush.DurationUnits, reader.Bool());
        turn = turn.LengthSquared() > 0.5f ? System.Numerics.Quaternion.Normalize(turn) : System.Numerics.Quaternion.Identity;
        return new DecorPushedMessage(index, tick, duration > 0 ? ReadSmall(ref reader, DecorPush.SpeedUnits) : default, duration > 0 ? ReadSmall(ref reader, DecorPush.SpeedUnits) : default, end, turn, duration, afloat);
    }

    private static short Turn(float share) => (short)Math.Clamp(MathF.Round(share * DecorPush.TurnUnits), -short.MaxValue, short.MaxValue);

    private static short Small(float value) => (short)Math.Clamp(MathF.Round(value), -short.MaxValue, short.MaxValue);

    private static Vector3 ReadSmall(ref PacketReader reader, float units) => new Vector3(reader.Short(), reader.Short(), reader.Short()) / units;

    private static byte[] PackDirection(Vector3 direction) => [Pack(direction.X), Pack(direction.Y), Pack(direction.Z)];

    private static byte Pack(float value) => (byte)(sbyte)Math.Clamp(value * sbyte.MaxValue, -sbyte.MaxValue, sbyte.MaxValue);

    private static Vector3 UnpackDirection(byte[] data) => new Vector3((sbyte)data[0], (sbyte)data[1], (sbyte)data[2]) / sbyte.MaxValue;

    private static string Short(string text) => TextRules.Clean(text, MaxText);
}
