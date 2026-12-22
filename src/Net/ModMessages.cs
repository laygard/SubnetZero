using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using SubnetZero.Core;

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

public sealed record EntityMessage(ushort Id, string Shape, string Model, Vector3 Size, string Color, Vector3 Position) : ServerMessage;

public sealed record EntityRemovedMessage(ushort Id) : ServerMessage;

public sealed record CosmeticsMessage(ushort PlayerId, Cosmetics Cosmetics) : ServerMessage;

internal enum ClientMessageType : byte
{
    /// <summary>Everything is loaded, the player can start.</summary>
    Ready = 1,
    Cosmetics = 2,
    MenuSelected = 3,
}

internal static class ModMessageFormat
{
    private const int MaxText = 60;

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
                    writer.Text(TextRules.Clean(item, MaxText / 2));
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
                writer.Byte(8).UShort(entity.Id).Text(entity.Shape).Text(entity.Model).Vector(entity.Size).Text(entity.Color).Vector(entity.Position);
                break;
            case EntityRemovedMessage removed:
                writer.Byte(9).UShort(removed.Id);
                break;
            case CosmeticsMessage cosmetics:
                Write(writer.Byte(10).UShort(cosmetics.PlayerId), cosmetics.Cosmetics);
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
                message = new EntityMessage(reader.UShort(), reader.Text(), reader.Text(), reader.Vector(), reader.Text(), reader.Vector());
                break;
            case 9:
                message = new EntityRemovedMessage(reader.UShort());
                break;
            case 10:
                message = new CosmeticsMessage(reader.UShort(), ReadCosmetics(ref reader));
                break;
        }

        return reader.Failed ? null : message;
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

    private static string Short(string text) => TextRules.Clean(text, MaxText);
}
