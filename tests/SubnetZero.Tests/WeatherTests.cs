using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using SubnetZero.Core;
using SubnetZero.Net;

namespace SubnetZero.Tests;

/// <summary>Rain and thunderstorms: the same for everybody, and dry below a roof.</summary>
internal static class WeatherTests
{
    [Test]
    public static void EverybodyGetsTheSameWeather()
    {
        using var match = new TestMatch(TestMatch.Defaults with { Weather = WeatherChoice.Storm });
        TestPlayer a = match.Join("A");
        TestPlayer b = match.Join("B");
        match.Run(0.3);
        Check.That(match.Server.Weather == Weather.Storm && a.Client.Weather == Weather.Storm && b.Client.Weather == Weather.Storm, "a storm for both");
        Check.That(Math.Abs(a.Client.WorldSeconds - b.Client.WorldSeconds) < 0.1, $"lightning at the same time: {a.Client.WorldSeconds} and {b.Client.WorldSeconds}");
        float hazy = match.Server.BotSight;

        match.Server.ChangeSettings(match.Server.Settings with { Weather = WeatherChoice.AsMap });
        match.Server.ApplySettings();
        match.Run(0.3);
        Check.That(a.Client.Weather == Weather.Dry && b.Client.Weather == Weather.Dry, "dry for both after the host changed it");
        Check.That(hazy < match.Server.BotSight && hazy > match.Server.BotSight / 2, "bots see a little less far in the rain");
        Check.That(match.Log.Count == 0, string.Join("\n", match.Log));
    }

    [Test]
    public static void ChanceDecidesForEachMatch()
    {
        using var match = new TestMatch(TestMatch.Defaults with { Rules = new Dictionary<string, double> { ["weather"] = WeatherChoice.Random } });
        TestPlayer a = match.Join("A");
        var seen = new HashSet<Weather>();
        for (int i = 0; i < 80 && seen.Count < 3; i++)
        {
            match.Server.StartMap();
            match.Run(0.1);
            Check.That(a.Client.Weather == match.Server.Weather, "the player knows it");
            seen.Add(a.Client.Weather);
        }

        Check.That(seen.Count == 3, $"all three: {string.Join(", ", seen)}");
        Check.That(Enumerable.Range(0, 100).GroupBy(WeatherChoice.Throw).ToDictionary(group => group.Key, group => group.Count()) is { Count: 3 } shares
            && shares[Weather.Dry] == 50 && shares[Weather.Rain] == 30 && shares[Weather.Storm] == 20, "every second match is dry");
    }

    [Test]
    public static void MapsChooseTheirWeather()
    {
        static MapLight With(string light) => GameMap.Parse("room", $$"""{ "boxes": [], "spawns": [{ "position": [0, 0, 0], "yaw": 0 }], "light": {{light}} }""").Light;

        MapLight wet = With("""{ "weather": "rain" }"""), closed = With("""{ "hasWeather": false }"""), usual = With("{}");
        Check.That(WeatherChoice.Of(WeatherChoice.AsMap, wet, Weather.Storm) == Weather.Rain && WeatherChoice.Of(WeatherChoice.Dry, wet, Weather.Storm) == Weather.Dry, "its own, unless the host wants something else");
        Check.That(WeatherChoice.Of(WeatherChoice.AsMap, usual, Weather.Storm) == Weather.Dry && WeatherChoice.Of(WeatherChoice.Random, usual, Weather.Storm) == Weather.Storm, "usually dry");
        Check.That(Enumerable.Range(0, 5).All(choice => WeatherChoice.Of(choice, closed, Weather.Storm) == Weather.Dry), "never without a sky");
        Check.That(!TestMatch.BaseContent.Maps["base:switch"].Light.HasWeather, "it does not rain into the network switch");
    }

    [Test]
    public static void RainNeverHidesAnybody()
    {
        foreach ((string id, GameMap map) in TestMatch.BaseContent.Maps)
        {
            foreach (Weather weather in new[] { Weather.Rain, Weather.Storm })
            {
                MapLight light = RainLight.Of(map.Light, weather);
                Check.That(light.Haze <= 3 && light.Ambient >= map.Light.Ambient && (light.SunEnergy > 0 || map.Light.SunEnergy == 0) && light.Night!.Haze <= 2, $"{id}, {weather}: {light}");
                Check.That(light.Lamps.SequenceEqual(map.Light.Lamps), $"{id}: the lamps stay");
            }

            Check.That(RainLight.Of(map.Light, Weather.Dry) == map.Light, $"{id}: nothing changes without rain");
        }
    }

    [Test]
    public static void LightningIsRareAndKnownToAll()
    {
        var before = new Lightning(double.MinValue, 0, 0, 0);
        var directions = new HashSet<int>();
        for (long number = 0; number < 400; number++)
        {
            Lightning flash = StormPlan.Of(number);
            Check.That(flash == StormPlan.Of(number) && flash == StormPlan.Around(flash.Second) && flash == StormPlan.Around(flash.Second + Lightning.Seconds), $"flash {number} belongs to its span");
            Check.That(flash.Second - before.Second > 2, $"time to breathe before {number}");
            Check.That(flash.Meters is >= 350 and <= 4200 && flash.Delay is > 1 and < 13, $"{flash}");
            directions.Add((int)(flash.Yaw / MathF.Tau * 8));

            // Quick flashes are dangerous for some people from three in a second on.
            int strokes = 0;
            float last = 0, peak = 0, softest = 0;
            for (double since = 0; since < 1; since += 0.005)
            {
                float quick = flash.At(flash.Second + since, calm: false), calm = flash.At(flash.Second + since, calm: true);
                strokes += quick > last + 0.05f ? 1 : 0;
                (last, peak) = (quick, MathF.Max(peak, quick));
                softest = MathF.Max(softest, calm);
            }

            Check.That(strokes <= 3 && peak <= 1 && softest > 0.1f && softest < peak, $"flash {number}: {strokes} strokes, {peak}, calm {softest}");
            before = flash;
        }

        Check.That(directions.Count == 8, "from everywhere");
    }

    [Test]
    public static void ItIsDryBelowARoof()
    {
        var cover = new RainCover(new Vector2(-10, -10), new Vector2(10, 10));
        cover.Add(new Aabb(new Vector3(-10, -1, -10), new Vector3(10, 0, 10)));
        cover.Add(new Aabb(new Vector3(-9, 3, -9), new Vector3(-1, 3.2f, -1)));
        // An awning: 2 m high at one side, 3 m at the other
        cover.Add(new Vector3(2, 3, 2), new Vector3(6, 3, 2), new Vector3(6, 2, 6));
        cover.Add(new Vector3(2, 3, 2), new Vector3(6, 2, 6), new Vector3(2, 2, 6));
        Check.That(!cover.IsOpen(new Vector3(-5, 0, -5)) && cover.IsOpen(new Vector3(-5, 3.2f, -5)), "dry below the roof, wet on top of it");
        Check.That(cover.IsOpen(new Vector3(0, 0, 0)) && cover.IsOpen(new Vector3(40, 0, 0)), "wet in the open and beyond the border");
        Check.That(!cover.IsOpen(new Vector3(4, 0, 4)) && MathF.Abs(cover.HeightAt(4, 4) - 2.5f) < 0.1f, $"the awning is slanted: {cover.HeightAt(4, 4)}");
        float inside = cover.ShareAround(new Vector3(-5, 1.6f, -5)), door = cover.ShareAround(new Vector3(-1.2f, 1.6f, -5)), outside = cover.ShareAround(new Vector3(-0.5f, 1.6f, 9));
        Check.That(inside < door && door < outside && inside < 0.25f && outside > 0.9f, $"one hears it: {inside}, {door}, {outside}");
    }

    [Test]
    public static void DirtGathersAlongWalls()
    {
        var cover = new RainCover(new Vector2(-10, -10), new Vector2(10, 10));
        cover.Add(new Aabb(new Vector3(-10, -1, -10), new Vector3(10, 0, 10)));
        // A house whose roof reaches out over the street
        cover.Add(new Aabb(new Vector3(-9, 0, -9), new Vector3(-4, 5, 9)));
        cover.Add(new Aabb(new Vector3(-9, 5, -9), new Vector3(-3.4f, 5.2f, 9)));
        (float Ground, float Near)[] around = cover.Surroundings();
        (float ground, float near) = At(-3.9f);
        Check.That(MathF.Abs(ground) < 0.01f && near > 0.6f, $"the foot of the wall lies at the street: {ground}, {near}");
        Check.That(At(4) is (0, 0), "nothing in the open");

        (float, float) At(float x) => around[((int)(10 / cover.Cell) * cover.Width) + (int)((x + 10) / cover.Cell)];
    }

    [Test]
    public static void IvyStandsAtTheWallsOfItsMap()
    {
        Check.That(TestMatch.BaseContent.Maps["base:borgo"].Growth is { Litter: > 0, Climbers.Count: > 0 }, "Borgo has leaves and ivy");
        foreach ((string id, GameMap map, MapClimber climber) in TestMatch.BaseContent.Maps.SelectMany(entry => entry.Value.Growth.Climbers.Select(climber => (entry.Key, entry.Value, climber))))
        {
            var outward = new Vector3(-MathF.Sin(climber.Yaw), 0, -MathF.Cos(climber.Yaw));
            Vector3 middle = climber.Position + new Vector3(0, climber.Height * 0.6f, 0) + (outward * 0.5f);
            Check.That(map.FirstHit(middle, -outward, 1) is (float far, _) && MathF.Abs(far - 0.5f) < 0.2f, $"{id}: a wall behind the ivy at {climber.Position}");
            Check.That(map.FirstHit(middle, -Vector3.UnitY, (climber.Height * 0.6f) + 0.5f) is not null, $"{id}: somebody can stand in front of the ivy at {climber.Position}");
        }
    }

    [Test]
    public static void RoomsWithAHoleInTheRoofAreStillRooms()
    {
        foreach ((string id, Vector3 place, bool isRoom) in new[]
        {
            ("base:karawanserei", new Vector3(15.5f, 0, 4.4f), true), ("base:karawanserei", new Vector3(3.4f, -1, 21.5f), true),
            ("base:karawanserei", new Vector3(20, 0, -1), false), ("base:karawanserei", new Vector3(-4, 0, -15), false),
            ("base:freibad", new Vector3(-21, 0, 2), true), ("base:freibad", new Vector3(-10, 0, 9), false),
            ("base:borgo", new Vector3(-3.9f, 0, 25.2f), false),
        })
        {
            GameMap map = TestMatch.BaseContent.Maps[id];
            RainCover cover = RainCover.Of(map);
            Check.That(cover.IsOpen(place) && cover.IsRoom(map, place) == isRoom, $"{id} at {place}: {(isRoom ? "a room" : "outside")}");
            float highest = 0;
            (float Ground, float Near)[] around = cover.Surroundings();
            for (float x = place.X - 2; x < place.X + 2; x += cover.Cell)
            {
                int cell = ((int)((place.Z - cover.Min.Y) / cover.Cell) * cover.Width) + (int)((x - cover.Min.X) / cover.Cell);
                highest = MathF.Max(highest, cover.IsOpen(place with { X = x }) ? around[cell].Near : 0);
            }

            Check.That(!isRoom || highest is > 0 and < 0.41f, $"{id} at {place}: no band of moss below the edge of the roof, {highest}");
        }
    }

    [Test]
    public static void MostOfEveryMapGetsWet()
    {
        foreach ((string id, GameMap map) in TestMatch.BaseContent.Maps.Where(entry => entry.Value.Light.HasWeather))
        {
            RainCover cover = RainCover.Of(map);
            int open = map.Spawns.Count(spawn => cover.IsOpen(spawn.Position));
            Console.WriteLine($"    {id}: {cover.Width} x {cover.Depth} cells of {cover.Cell:0.00} m, {open} of {map.Spawns.Count} starts in the rain");
            Check.That(cover.Width <= 641 && cover.Depth <= 641 && cover.Heights.ToArray().Any(height => height > 1), $"{id}: a sensible size");
        }
    }

    [Test]
    public static void AllSoundsOfTheRainAreThere()
    {
        string folder = Path.Combine(TestMatch.ModsFolder, "base", "assets", "sounds");
        foreach (string name in new[] { "rain_open", "rain_heavy", "rain_roof", "thunder_near_1", "thunder_near_2", "thunder_near_3", "thunder_far_1", "thunder_far_2", "thunder_far_3" })
        {
            Check.That(File.Exists(Path.Combine(folder, $"{name}.ogg")), name);
        }
    }
}
