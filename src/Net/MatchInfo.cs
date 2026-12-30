using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using SubnetZero.Core;
using SubnetZero.ModApi;

namespace SubnetZero.Net;

/// <summary>
/// What the host has set, for those who are about to join. Only what differs from the standard travels, whoever knows the mode knows the rest.
/// It always comes last in its packet, so that versions without it simply stop reading earlier.
/// </summary>
public sealed record MatchInfo
{
    /// <summary>These are about the network, not about the match.</summary>
    private static readonly string[] m_Technical = ["mod_speed", "mod_wait"];

    private const int FixedSize = 17;
    private const int MaxIdLength = 64;

    public int Bots { get; init; }
    public bool BotsFillUp { get; init; }
    public int BotSkill { get; init; }

    /// <summary>Only counts in modes without settings of their own, like <see cref="TimeLimitSeconds"/>.</summary>
    public int KillLimit { get; init; }
    public int TimeLimitSeconds { get; init; }
    public bool Night { get; init; }
    public Weather Weather { get; init; }

    /// <summary>Weapons that the host has forbidden, without those that the mode never allows.</summary>
    public int BannedWeapons { get; init; }

    /// <summary>Rules that differ from the standard of the mode, the most important ones first.</summary>
    public IReadOnlyList<(string Id, double Value)> Changed { get; init; } = [];

    /// <summary>Maps that follow one after the other. Empty for always the same.</summary>
    public IReadOnlyList<string> Maps { get; init; } = [];

    /// <summary>Can be more than there are in <see cref="Maps"/>, if not all fit into the packet.</summary>
    public int MapCount { get; init; }
    public bool RandomMaps { get; init; }

    /// <summary>Of one of the <see cref="CommonRules"/>, also if it is the standard.</summary>
    public double ValueOf(string id) => Changed.Where(entry => entry.Id == id).Select(entry => (double?)entry.Value).FirstOrDefault() ?? CommonRules.All.First(rule => rule.Id == id).Default;

    /// <param name="settings">With all rules already applied.</param>
    public static MatchInfo Of(GameSettings settings, GameModeInfo mode, bool night, Weather weather = Weather.Dry)
    {
        IEnumerable<(SettingInfo Rule, double Value)> own = mode.Settings.OrderByDescending(rule => mode.MainSettings.Contains(rule))
            .Select(rule => (rule, Math.Clamp(settings.Rules.GetValueOrDefault(rule.Id, rule.Default), rule.Min, rule.Max)));
        IEnumerable<(SettingInfo Rule, double Value)> common = mode.CommonSettings.Where(rule => !m_Technical.Contains(rule.Id)).Select(rule => (rule, CommonRules.ValueOf(settings, rule.Id)));
        int? ownBots = mode.OwnBots(rule => settings.Rules.GetValueOrDefault(rule.Id, rule.Default));
        return new MatchInfo
        {
            Bots = !mode.Bots ? 0 : ownBots ?? settings.Bots,
            BotsFillUp = settings.BotsFillUp && ownBots is null,
            BotSkill = settings.BotSkill,
            KillLimit = settings.KillLimit,
            TimeLimitSeconds = settings.TimeLimitSeconds,
            Night = night,
            Weather = weather,
            BannedWeapons = settings.BannedWeapons.Except(mode.BannedWeapons).Count(),
            Changed = [.. own.Concat(common).Where(entry => double.IsFinite(entry.Value) && Math.Abs(entry.Value - entry.Rule.Default) > 0.001).Select(entry => (entry.Rule.Id, entry.Value))],
            Maps = settings.MapRotation,
            MapCount = settings.MapRotation.Count,
            RandomMaps = settings.RandomMapOrder,
        };
    }

    /// <param name="limit">Size of the whole packet. What does not fit any more is left out.</param>
    internal void Write(PacketWriter writer, int limit = Protocol.MaxPacketSize)
    {
        if (writer.Length + FixedSize > limit)
        {
            return;
        }

        writer.UShort((ushort)Math.Clamp(Bots, 0, ushort.MaxValue)).Byte((byte)BotSkill)
            .Byte((byte)((BotsFillUp ? 1 : 0) | (Night ? 2 : 0) | (RandomMaps ? 4 : 0) | ((int)Weather << 3)))
            .Int(KillLimit).Int(TimeLimitSeconds).Byte((byte)Math.Min(BannedWeapons, byte.MaxValue)).Byte((byte)Math.Min(MapCount, byte.MaxValue));
        // Room for the number of maps
        limit--;
        WriteMany(writer, Changed, limit, entry => SizeOf(entry.Id) + sizeof(float), entry => writer.Text(entry.Id).Float((float)entry.Value));
        WriteMany(writer, Maps, limit + 1, SizeOf, map => writer.Text(map));
    }

    /// <summary>Null if the packet ends before it.</summary>
    internal static MatchInfo? Read(ref PacketReader reader)
    {
        if (reader.AtEnd)
        {
            return null;
        }

        int bots = reader.UShort();
        byte skill = reader.Byte();
        byte flags = reader.Byte();
        var info = new MatchInfo
        {
            Bots = bots, BotSkill = Math.Min((int)skill, Core.BotSkill.Beginner), BotsFillUp = (flags & 1) != 0, Night = (flags & 2) != 0, RandomMaps = (flags & 4) != 0, Weather = (Weather)Math.Min((flags >> 3) & 3, (int)Weather.Storm),
            KillLimit = Math.Max(0, reader.Int()), TimeLimitSeconds = Math.Max(0, reader.Int()), BannedWeapons = reader.Byte(), MapCount = reader.Byte(),
        };
        var changed = new List<(string, double)>();
        for (int left = reader.Byte(); left > 0 && !reader.Failed; left--)
        {
            (string id, float value) = (TextRules.Clean(reader.Text(), MaxIdLength), reader.Float());
            if (float.IsFinite(value))
            {
                changed.Add((id, Math.Round(value, 3)));
            }
        }

        var maps = new List<string>();
        for (int left = reader.Byte(); left > 0 && !reader.Failed; left--)
        {
            maps.Add(TextRules.Clean(reader.Text(), MaxIdLength));
        }

        return info with { Changed = changed, Maps = maps };
    }

    private static int SizeOf(string text) => 1 + Encoding.UTF8.GetByteCount(text);

    private static void WriteMany<T>(PacketWriter writer, IReadOnlyList<T> items, int limit, Func<T, int> size, Action<T> write)
    {
        int place = writer.Length;
        writer.Byte(0);
        byte count = 0;
        foreach (T item in items)
        {
            if (count == byte.MaxValue || writer.Length + size(item) > limit)
            {
                break;
            }

            write(item);
            count++;
        }

        writer.PatchByte(place, count);
    }
}
