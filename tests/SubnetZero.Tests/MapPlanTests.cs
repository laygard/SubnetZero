using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using SubnetZero.Core;
using SubnetZero.ModApi;
using SubnetZero.Net;

namespace SubnetZero.Tests;

/// <summary>What has to be true for a map before anybody plays on it: closed on all sides, no traps, fair ways, and bots get along.</summary>
internal static class MapPlanTests
{
    // These maps have an invisible border around the whole area. The test hall and the range only have walls.
    private static readonly string[] m_Bordered = ["base:freibad", "base:karawanserei", "base:fischerdorf", "base:switch", "base:arena", "base:power_plant", "base:wadi", "base:pegelturm", "base:borgo", "base:freight_yard", "base:skigebiet", "base:flugzeughalle", "base:uboot"];

    private static IEnumerable<GameMap> Bordered => TestMatch.BaseContent.Maps.Values.Where(map => m_Bordered.Contains(map.Id));

    private static IEnumerable<GameMap> Tactical => TestMatch.BaseContent.Maps.Values.Where(map => map.Zones.Any(zone => zone.Name == "site_a"));

    [Test]
    public static void NobodyFallsOutOfAMapOrJumpsOverItsBorder()
    {
        foreach (GameMap map in Bordered)
        {
            float left = map.Spawns.Min(spawn => spawn.Position.X), right = map.Spawns.Max(spawn => spawn.Position.X);
            float front = map.Spawns.Min(spawn => spawn.Position.Z), back = map.Spawns.Max(spawn => spawn.Position.Z);
            var grid = new NavGrid(map);
            float highest = grid.Places.Max(place => place.Y);
            // The four boxes of the border are the highest of all.
            float top = map.Boxes.Max(box => box.Bounds.Max.Y);
            List<Aabb> border = map.Boxes.Select(box => box.Bounds).Where(box => box.Max.Y == top).ToList();
            Check.That(border.Count == 4, $"{map.Id}: {border.Count} sides");
            float minX = border.Where(box => box.Max.X < left).Max(box => box.Max.X), maxX = border.Where(box => box.Min.X > right).Min(box => box.Min.X);
            float minZ = border.Where(box => box.Max.Z < front).Max(box => box.Max.Z), maxZ = border.Where(box => box.Min.Z > back).Min(box => box.Min.Z);

            // Even with every other surface as a step one cannot get over it: nothing below the border comes close to its top.
            float roof = map.Boxes.Select(box => box.Bounds).Where(box => box.Max.Y < top).Max(box => box.Max.Y);
            float jump = 5.6f * 5.6f / (2 * 15);
            Check.That(highest + (2 * jump) < top, $"{map.Id}: places up to {highest}, border up to {top}");
            Check.That(roof + jump + 0.1f < top, $"{map.Id}: roofs up to {roof}, border up to {top}");
            float lowest = map.Boxes.Min(box => box.Bounds.Min.Y);
            Check.That(border.All(box => box.Min.Y <= lowest + 0.01f || box.Min.Y < -2), $"{map.Id}: the border starts below the ground");
            for (float x = minX - 0.05f; x <= maxX + 0.05f; x += 0.25f)
            {
                Check.That(border.Any(box => Contains(box, x, minZ - 0.1f)) && border.Any(box => Contains(box, x, maxZ + 0.1f)), $"{map.Id}: gap in the border at x = {x}");
            }

            for (float z = minZ - 0.05f; z <= maxZ + 0.05f; z += 0.25f)
            {
                Check.That(border.Any(box => Contains(box, minX - 0.1f, z)) && border.Any(box => Contains(box, maxX + 0.1f, z)), $"{map.Id}: gap in the border at z = {z}");
            }

            // There is ground everywhere, also between two pieces of it.
            for (float x = minX + 0.02f; x < maxX; x += 0.23f)
            {
                for (float z = minZ + 0.02f; z < maxZ; z += 0.23f)
                {
                    Check.That(map.Boxes.Any(box => box.Bounds.Max.Y < 8 && Contains(box.Bounds, x, z) && box.Bounds.Min.Y < -0.5f), $"{map.Id}: no ground at {x}, {z}");
                }
            }
        }
    }

    [Test]
    public static void EveryPlaceHasAWayBack()
    {
        var random = new Random(3);
        foreach (GameMap map in Bordered)
        {
            var grid = new NavGrid(map);
            Vector3 home = map.Spawns[0].Position;
            foreach (SpawnPoint spawn in map.Spawns)
            {
                Check.That(grid.FindPath(home, spawn.Position) is not null, $"{map.Id}: no way to {spawn.Position}");
            }

            Vector3 up = grid.Places.MaxBy(place => place.Y);
            List<Vector3> climb = grid.FindPath(home, up)!;
            Console.WriteLine($"        {map.Id}: highest place {up}, last corners {string.Join(" ", climb.TakeLast(7))}");
            for (int i = 0; i < 400; i++)
            {
                Vector3 place = grid.Places[random.Next(grid.Places.Count)];
                Check.That(grid.FindPath(place, home) is List<Vector3> path && Vector3.Distance(path[^1], home) < 1, $"{map.Id}: no way back from {place}");
            }
        }
    }

    /// <summary>Ways are measured from the middle of each start area. Defenders may be a little earlier, attackers must not have to run twice as far.</summary>
    [Test]
    public static void BothSidesNeedSimilarTimeToTheTargets()
    {
        foreach (GameMap map in Tactical)
        {
            var grid = new NavGrid(map);
            foreach (string site in new[] { "site_a", "site_b" })
            {
                Aabb zone = map.Zones.Single(zone => zone.Name == site).Bounds;
                Vector3 goal = grid.NearestPlace(((zone.Min + zone.Max) / 2) with { Y = zone.Min.Y })!.Value;
                float attack = Seconds(map, grid, "attack", goal), defend = Seconds(map, grid, "defend", goal);
                Console.WriteLine($"        {map.Id} {site}: attack {attack:F1} s, defend {defend:F1} s");
                Check.That(defend < attack + 0.5f && defend > attack * 0.55f && attack is > 5 and < 20, $"{map.Id} {site}: attack {attack:F1} s, defend {defend:F1} s");
            }
        }
    }

    /// <summary>Without any opponents: from everywhere to everywhere, through doors, over stairs and around posts.</summary>
    [Test]
    public static void BotsWalkEverywhereWithoutGettingCaught()
    {
        foreach (GameMap map in Bordered)
        {
            var random = new Random(11);
            var grid = new NavGrid(map);
            var caught = new List<string>();
            double slowest = 0;
            const int walks = 300;
            for (int i = 0; i < walks; i++)
            {
                Vector3 from = grid.Places[random.Next(grid.Places.Count)], to = grid.Places[random.Next(grid.Places.Count)];
                List<Vector3> path = grid.FindPath(from, to)!;
                float expected = path.Zip(path.Skip(1), Vector3.Distance).Sum() / 5;
                var brain = new BotBrain(grid, map, TestMatch.BaseContent.Weapons, BotSkill.Levels[1], i) { Goal = new BotGoal(to, 1, false) };
                var state = new PlayerState { Position = from + new Vector3(0, 0.01f, 0), Modifiers = MovementModifiers.None };
                WeaponHandling.Equip(ref state, TestMatch.BaseContent.Weapons, 0, 0);
                float time = 0;
                for (uint tick = 1; !Arrived(state.Position, to) && time < (expected * 2) + 8; tick++)
                {
                    time = tick / 64f;
                    BotCommand command = brain.Think(new BotView(time, state, [], false));
                    if (brain.WantsPath)
                    {
                        brain.SearchPath(state, time);
                    }

                    PlayerMovement.Step(ref state, new PlayerInput(tick, command.Buttons, command.Yaw, command.Pitch, 0, command.Slot), map, new MovementSettings(), 1 / 64f, 0.92f);
                }

                slowest = Math.Max(slowest, time / (expected + 1));
                if (!Arrived(state.Position, to))
                {
                    caught.Add($"{from} to {to} at {state.Position}");
                }
            }

            Console.WriteLine($"        {map.Id}: {caught.Count} of {walks} caught, slowest {slowest:F1} times the expected time");
            Check.That(caught.Count == 0, $"{map.Id}: caught\n{string.Join("\n", caught.Take(12))}");
        }
    }

    [Test]
    public static void BotsPlayRoundsOnEveryTacticalMapWithoutStandingStill()
    {
        foreach (GameMap map in Tactical.Where(map => m_Bordered.Contains(map.Id)))
        {
            // Every match is different. On the water tower both targets are on the upper floor, and whoever carries the charge mostly falls
            // on the way up: it is placed in 24 of 125 rounds (elsewhere in about every second one), and one match in ten goes without it.
            Check.That(Enumerable.Range(0, 4).Any(_ => PlaysRounds(map)), $"{map.Id}: the charge is used in none of four matches");
        }

        static bool PlaysRounds(GameMap map)
        {
            var log = new List<string>();
            using GameServer server = BotTests.Start(new GameSettings { ModeId = "base:tactical", MapId = map.Id, Bots = 12 }, log);
            IScriptWorld world = server;
            var last = new Dictionary<string, (Vector3 Position, double Since)>();
            var stuck = new Dictionary<string, int>();
            int rounds = 0, planted = 0;
            string phase = "";
            double attackersStood = 0;
            for (int second = 0; second < 60 * 40 && world.Phase != "result" && rounds < 12; second++)
            {
                BotTests.Run(server, 1);
                if (world.Phase != phase)
                {
                    phase = world.Phase;
                    rounds += phase == "round_end" ? 1 : 0;
                    planted += phase == "planted" ? 1 : 0;
                    last.Clear();
                }

                // Defenders may wait at a target, so only those count who stand somewhere else. Their post is up to 9 m away in both
                // directions, so 12.7 m, they stop 2.5 m before it, and if it is in a wall they take the closest free place.
                foreach (IScriptPlayer bot in world.Players.Where(bot => bot.Alive && phase is "live"))
                {
                    if (!last.TryGetValue(bot.Name, out var before) || Vector3.Distance(before.Position, bot.Position) > 1)
                    {
                        last[bot.Name] = (bot.Position, world.Time);
                    }

                    double stands = world.Time - last[bot.Name].Since;
                    bool atTarget = map.Zones.Any(zone => zone.Name.StartsWith("site_", StringComparison.Ordinal) && Vector3.Distance((zone.Bounds.Min + zone.Bounds.Max) / 2, bot.Position) < 17);
                    if (!atTarget)
                    {
                        attackersStood = Math.Max(attackersStood, stands);
                        if (stands > 20)
                        {
                            stuck[$"{bot.Position.X:F0} {bot.Position.Y:F1} {bot.Position.Z:F0}"] = stuck.GetValueOrDefault($"{bot.Position.X:F0} {bot.Position.Y:F1} {bot.Position.Z:F0}") + 1;
                        }
                    }
                }
            }

            Console.WriteLine($"        {map.Id}: {rounds} rounds, {world.GetTeamScore(1)} : {world.GetTeamScore(2)}, charge placed {planted} times, longest stand away from the targets {attackersStood:F0} s");
            Check.That(log.Count == 0, string.Join("\n", log.Take(5)));
            Check.That(rounds >= 9, $"{map.Id}: only {rounds} rounds");
            Check.That(attackersStood < 25, $"{map.Id}: bots stand still at {string.Join(", ", stuck.Keys.Take(6))}");
            return planted >= 1;
        }
    }

    [Test]
    public static void BotsFightOnTheSmallPoolMap()
    {
        if (!TestMatch.BaseContent.Maps.ContainsKey("base:freibad"))
        {
            return;
        }

        foreach (string mode in new[] { "base:deathmatch", "base:gungame", "base:team_deathmatch" })
        {
            var log = new List<string>();
            using GameServer server = BotTests.Start(new GameSettings { MapId = "base:freibad", ModeId = mode, Bots = 12, KillLimit = 0, TimeLimitSeconds = 0 }, log);
            IScriptWorld world = server;
            BotTests.Run(server, 9);
            var still = new Dictionary<string, (Vector3 Position, double Since)>();
            double longest = 0;
            Vector3 where = default;
            string phase = "";
            int kills = 0, before = 0;
            BotTests.Run(server, 120, () =>
            {
                // A gun game may end and start again in this time.
                int now = world.Players.Sum(bot => bot.Kills);
                kills += Math.Max(0, now - before);
                before = now;
                if (world.Phase != phase)
                {
                    phase = world.Phase;
                    still.Clear();
                }

                foreach (IScriptPlayer bot in world.Players.Where(bot => bot.Alive && phase != "result"))
                {
                    if (!still.TryGetValue(bot.Name, out var last) || Vector3.Distance(last.Position, bot.Position) > 1)
                    {
                        still[bot.Name] = (bot.Position, world.Time);
                    }

                    if (world.Time - still[bot.Name].Since > longest)
                    {
                        (longest, where) = (world.Time - still[bot.Name].Since, bot.Position);
                    }
                }
            });
            Console.WriteLine($"        {mode}: {kills} kills in 2 minutes, longest stand {longest:F0} s at {where}");
            Check.That(log.Count == 0, string.Join("\n", log.Take(5)));
            Check.That(kills > 25, $"{mode}: {kills} kills");
            Check.That(longest < 25, $"{mode}: somebody stood still for {longest:F0} s");
        }
    }

    private static bool Arrived(Vector3 position, Vector3 goal) =>
        Vector2.Distance(new Vector2(position.X, position.Z), new Vector2(goal.X, goal.Z)) < 1.3f && MathF.Abs(position.Y - goal.Y) < 1.5f;

    private static bool Contains(Aabb box, float x, float z) => box.Min.X <= x && box.Max.X >= x && box.Min.Z <= z && box.Max.Z >= z;

    private static float Seconds(GameMap map, NavGrid grid, string group, Vector3 goal)
    {
        List<float> times = map.Spawns.Where(spawn => spawn.Group == group).Select(spawn =>
        {
            List<Vector3> path = grid.FindPath(spawn.Position, goal)!;
            return path.Zip(path.Skip(1), Vector3.Distance).Sum() / new MovementSettings().RunSpeed;
        }).Order().ToList();
        return times[times.Count / 2];
    }
}
