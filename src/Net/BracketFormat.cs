using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using SubnetZero.Core;
using SubnetZero.ModApi;

namespace SubnetZero.Net;

/// <summary>The tree of a tournament in one message. With very many players the names become shorter, so that it always fits: whoever is still there has the full one in the list of players.</summary>
public static class BracketFormat
{
    private const int DuelSize = 4;

    /// <summary>Number of the message, number of players and of duels, and whether it is open.</summary>
    private const int HeadSize = 4;

    /// <summary>Id and length of the name.</summary>
    private const int PlayerSize = 3;

    private const byte ByeFlag = 4;
    private const byte LiveFlag = 8;

    public static void Write(PacketWriter writer, BracketDescription bracket)
    {
        string[] names = Fit(bracket);
        writer.Bool(bracket.Open).Byte((byte)bracket.Players.Count);
        for (int i = 0; i < names.Length; i++)
        {
            writer.UShort(bracket.Players[i].Id).Text(names[i]);
        }

        writer.Byte((byte)bracket.Duels.Count);
        foreach (BracketDuel duel in bracket.Duels)
        {
            // Seven rounds are enough for 128 players, so the round shares a byte with the rest.
            writer.Byte(duel.First).Byte(duel.Second).Byte((byte)(Math.Min((int)duel.FirstWins, BracketDescription.MostWins) | (Math.Min((int)duel.SecondWins, BracketDescription.MostWins) << 4)))
                .Byte((byte)(duel.Winner | (duel.Bye ? ByeFlag : 0) | (duel.Live ? LiveFlag : 0) | (duel.Round << 4)));
        }
    }

    public static BracketDescription Read(ref PacketReader reader)
    {
        bool open = reader.Bool();
        var players = new List<BracketPlayer>();
        for (int i = reader.Byte(); i > 0 && !reader.Failed; i--)
        {
            players.Add(new BracketPlayer(reader.UShort(), TextRules.Clean(reader.Text(), TextRules.MaxPlayerNameLength + 8)));
        }

        var duels = new List<BracketDuel>();
        for (int i = reader.Byte(); i > 0 && !reader.Failed; i--)
        {
            (byte first, byte second, byte wins, byte rest) = (reader.Byte(), reader.Byte(), reader.Byte(), reader.Byte());
            duels.Add(new BracketDuel((byte)(rest >> 4), Known(first), Known(second), (byte)(wins & 15), (byte)(wins >> 4), (byte)(rest & 3), (rest & ByeFlag) != 0, (rest & LiveFlag) != 0));
        }

        return new BracketDescription(players, duels, open);

        byte Known(byte player) => player <= players.Count ? player : (byte)0;
    }

    private static string[] Fit(BracketDescription bracket)
    {
        string[] names = [.. bracket.Players.Select(player => TextRules.Clean(player.Name, TextRules.MaxPlayerNameLength + 8))];
        int room = ReliableStream.MaxMessageSize - HeadSize - (bracket.Duels.Count * DuelSize) - (names.Length * PlayerSize);
        for (int most = TextRules.MaxPlayerNameLength + 7; most >= 0 && names.Sum(Encoding.UTF8.GetByteCount) > room; most--)
        {
            names = [.. names.Select(name => TextRules.Clean(name, most))];
        }

        return names;
    }
}
