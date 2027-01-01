using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using SubnetZero.Core;
using SubnetZero.Net;

namespace SubnetZero.Tests;

/// <summary>The rule for the time of day, and light in the dark.</summary>
internal static class NightTests
{
    [Test]
    public static void BelowTheSeaThereIsNoNight()
    {
        using var match = new TestMatch(TestMatch.Defaults with { MapId = "base:uboot", TimeOfDay = TimeOfDay.Night });
        Check.That(!match.Server.IsNight, "the host cannot order a night there");
    }

    [Test]
    public static void EverybodySeesTheSameTimeOfDay()
    {
        using var match = new TestMatch(TestMatch.Defaults with { TimeOfDay = TimeOfDay.Night });
        TestPlayer a = match.Join("A");
        TestPlayer b = match.Join("B");
        match.Run(0.2);
        Check.That(match.Server.IsNight && a.Client.IsNight && b.Client.IsNight, "night for both");
        float dark = match.Server.BotSight;

        match.Server.ChangeSettings(match.Server.Settings with { TimeOfDay = TimeOfDay.Day });
        match.Server.ApplySettings();
        match.Run(0.2);
        Check.That(!a.Client.IsNight && !b.Client.IsNight, "day for both after the host changed it");
        Check.That(dark < match.Server.BotSight && dark > match.Server.BotSight / 2, "bots see a little less far at night");
        Check.That(match.Log.Count == 0, string.Join("\n", match.Log));
    }

    [Test]
    public static void ChanceDecidesForEachMatch()
    {
        using var match = new TestMatch(TestMatch.Defaults with { Rules = new Dictionary<string, double> { ["time_of_day"] = TimeOfDay.Random } });
        TestPlayer a = match.Join("A");
        var seen = new HashSet<bool>();
        for (int i = 0; i < 40 && seen.Count < 2; i++)
        {
            match.Server.StartMap();
            match.Run(0.1);
            Check.That(a.Client.IsNight == match.Server.IsNight, "the player knows it");
            seen.Add(a.Client.IsNight);
        }

        Check.That(seen.Count == 2, "day and night");
    }

    [Test]
    public static void NightOfAMapIsCheckedAndOptional()
    {
        static MapLight With(string light) => GameMap.Parse("room", $$"""{ "boxes": [], "spawns": [{ "position": [0, 0, 0], "yaw": 0 }], "light": {{light}} }""").Light;

        MapLight light = With("""{ "isNight": true, "night": { "moonHeight": 30, "lamps": [{ "position": [1, 2, 3] }] } }""");
        Check.That(light is { IsNight: true, Night: { MoonHeight: 30, Lamps.Count: 1 } }, "its own night");
        foreach (string wrong in new[] { "\"ambient\": 0.1", "\"moonColor\": \"blue\"", "\"lamps\": [{ \"position\": [1] }]" })
        {
            string problem = "";
            try
            {
                With($"{{ \"night\": {{ {wrong} }} }}");
            }
            catch (System.IO.InvalidDataException exception)
            {
                problem = exception.Message;
            }

            Check.That(problem.Contains("night"), $"{wrong} is refused: {problem}");
        }
    }

    [Test]
    public static void EveryMapHasLampsAtNight()
    {
        foreach (GameMap map in TestMatch.BaseContent.Maps.Values)
        {
            IReadOnlyList<NightLamp> lamps = NightLamps.Create(map, []);
            Console.WriteLine($"  {map.Id}: {lamps.Count} lamps in addition to {map.Light.Lamps.Count}, {lamps.Count(lamp => lamp.Wall is not null)} of them lanterns");
            Check.That(lamps.Count + map.Light.Lamps.Count is >= 4 and <= MapLight.MaxLamps, $"{map.Id}: {lamps.Count} lamps");
            Check.That(lamps.SequenceEqual(NightLamps.Create(map, [])), $"{map.Id}: always the same ones");
            foreach (NightLamp lamp in lamps.Where(lamp => lamp.Wall is not null))
            {
                Check.That(map.IsFree(new Aabb(lamp.Position - new Vector3(0.05f), lamp.Position + new Vector3(0.05f))), $"{map.Id}: the lamp at {lamp.Position} is in front of the wall");
            }
        }
    }

    [Test]
    public static void WindowsAreFoundOneByOne()
    {
        Vector3[] points = [new(0, 0, 0), new(1, 0, 0), new(1, 1, 0), new(0, 0, 0), new(1, 1, 0), new(0, 1, 0), new(5, 0, 0), new(6, 0, 0), new(6, 1, 0)];
        List<Aabb> parts = NightLamps.Islands(points, [0, 1, 2, 3, 4, 5, 6, 7, 8]);
        Check.That(parts.Count == 2 && parts[0] == new Aabb(Vector3.Zero, new Vector3(1, 1, 0)), string.Join(", ", parts));

        int lit = Enumerable.Range(0, 1000).Count(i => NightLamps.IsLit(new Aabb(new Vector3(i * 1.7f, 3, 0), new Vector3((i * 1.7f) + 1, 4.4f, 0)), 0.3f));
        Check.That(lit is > 220 and < 380, $"about a third is lit, not {lit} of 1000");
        Check.That(!NightLamps.IsLit(new Aabb(Vector3.Zero, new Vector3(1, 0, 1)), 1), "nothing flat on the ground");
    }
}
