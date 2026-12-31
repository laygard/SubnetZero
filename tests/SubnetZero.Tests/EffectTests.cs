using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text.RegularExpressions;
using SubnetZero.Core;
using SubnetZero.ModApi;
using SubnetZero.Net;

namespace SubnetZero.Tests;

/// <summary>Timed effects on players, and the two rules that use them: "power_ups" and "funny_hits".</summary>
internal static class EffectTests
{
    private static readonly GameMap m_Hall = TestMatch.BaseContent.Maps["base:testhall"];

    /// <summary>Nothing is in the way for a few meters.</summary>
    private static readonly Vector3 m_Open = new NavGrid(m_Hall).Places.First(place => m_Hall.IsFree(new Aabb(place + new Vector3(-5, 0.05f, -5), place + new Vector3(5, 4, 5))));

    private static EffectValues With(Func<EffectValues, EffectValues> change) => change(EffectValues.None);

    private static PlayerState Walk(GameMap map, PlayerState state, InputButtons buttons, int ticks, Action<PlayerState>? each = null)
    {
        for (int i = 0; i < ticks; i++)
        {
            PlayerMovement.Step(ref state, new PlayerInput((uint)i, buttons, 0, 0, 0, 0), map, new MovementSettings(), 1 / 64f);
            each?.Invoke(state);
        }

        return state;
    }

    private static PlayerState Standing(EffectValues effects) => Walk(m_Hall, new PlayerState { Modifiers = MovementModifiers.None, Position = m_Open, Effects = effects }, InputButtons.None, 60);

    [Test]
    public static void EffectsChangeHowSomebodyMoves()
    {
        static Vector3 Way(EffectValues effects, InputButtons buttons, int ticks = 32)
        {
            PlayerState start = Standing(effects);
            return Walk(m_Hall, start, buttons, ticks).Position - start.Position;
        }

        Vector3 usual = Way(EffectValues.None, InputButtons.Left);
        Check.That(usual.Length() > 1, $"the usual way is {usual}");
        Vector3 inverted = Way(With(none => none with { Inverted = true }), InputButtons.Right);
        Check.That(Vector3.Distance(usual, inverted) < 0.01f, $"right is left: {usual} and {inverted}");
        Check.That(Way(With(none => none with { Speed = 0.3f }), InputButtons.Left).Length() < usual.Length() * 0.4f, "slow");
        Check.That(Way(With(none => none with { Grip = 0.05f }), InputButtons.Left).Length() < usual.Length() * 0.7f, "ice needs time to get going");
        PlayerState sliding = Standing(With(none => none with { Grip = 0.05f })) with { Velocity = new Vector3(5, 0, 0) };
        Check.That(Walk(m_Hall, sliding, InputButtons.None, 32).Position.X - sliding.Position.X > 1.5f, "and slides on");

        float highest = 0;
        PlayerState hopping = Standing(With(none => none with { Hopping = true }));
        float ground = m_Open.Y;
        Walk(m_Hall, hopping, InputButtons.None, 120, state => highest = MathF.Max(highest, state.Position.Y - ground));
        Check.That(highest > 0.8f, $"hops {highest} m high without a key");
    }

    [Test]
    public static void SizeChangesTheHitBoxAndTheEyesButNotTheWay()
    {
        PlayerState huge = Standing(With(none => none with { Size = 2 }));
        PlayerState tiny = Standing(With(none => none with { Size = 0.5f }));
        PlayerState usual = Standing(EffectValues.None);
        Check.That(huge.Bounds.Max - huge.Bounds.Min == usual.Bounds.Max - usual.Bounds.Min, "nobody gets stuck in a door");
        Check.That(huge.EyePosition.Y > usual.EyePosition.Y + 0.5f, $"looks down: {huge.EyePosition.Y}");
        Check.That(tiny.EyePosition.Y < usual.EyePosition.Y - 0.5f, $"looks up: {tiny.EyePosition.Y}");

        // Under every roof of every map the eyes stay below it.
        foreach (GameMap map in TestMatch.BaseContent.Maps.Values)
        {
            foreach (Vector3 place in new NavGrid(map).Places.Where((_, i) => i % 97 == 0))
            {
                PlayerState state = new() { Modifiers = MovementModifiers.None, Position = place, Effects = With(none => none with { Size = 3 }) };
                state = Walk(map, state, InputButtons.Forward, 60);
                Vector3 eye = state.EyePosition;
                Check.That(map.IsFree(new Aabb(eye - new Vector3(0.05f), eye + new Vector3(0.05f))), $"{map.Id}: eyes inside of a wall at {eye}");
            }
        }

        Weapon rifle = TestMatch.BaseContent.Weapons.All.First(weapon => weapon.Slot == 1);
        float Hit(float height, float scale) => HitTest.Trace(
            m_Hall, usual.Position + new Vector3(3, height, 0), -Vector3.UnitX, rifle, [new PlayerPose(7, usual.Position, false, default, scale)]).PlayerId;
        Check.That(Hit(1.6f, 1) == 7 && Hit(1.6f, 0.5f) == 0 && Hit(0.7f, 0.5f) == 7, "a bullet goes over the head of a dwarf");
        Check.That(Hit(2.3f, 1) == 0 && Hit(2.3f, 1.5f) == 7, "a giant is hit further up");
    }

    [Test]
    public static void CursesChangeWeapons()
    {
        WeaponCatalog weapons = TestMatch.BaseContent.Weapons;
        PlayerState state = Standing(With(none => none with { SingleShot = true }));
        WeaponHandling.Equip(ref state, weapons, 0, 0);
        int all = state.Primary.Magazine + state.Primary.Reserve;
        int shots = 0;
        void Run(int ticks, InputButtons buttons)
        {
            for (int i = 0; i < ticks; i++)
            {
                // Lets go now and then, so weapons without continuous fire shoot too.
                InputButtons pressed = i % 3 == 0 ? InputButtons.None : buttons;
                shots += WeaponHandling.Step(ref state, new PlayerInput((uint)i, pressed, 0, 0, 0, 0), weapons, new MovementSettings(), 64) is null ? 0 : 1;
            }
        }

        Run(30, InputButtons.Fire);
        Check.That(shots == 1 && state.Primary.Magazine == 0 && state.Primary.Reserve == all - 1, $"one shot, nothing is lost: {shots}, {state.Primary}");
        Run((int)(weapons[state.Primary.Weapon].ReloadSeconds * 64) + 10, InputButtons.None);
        Check.That(state.Primary.Magazine == 1, $"one is loaded again: {state.Primary}");
        state.Effects = EffectValues.None;
        Run((int)(weapons[state.Primary.Weapon].ReloadSeconds * 64) + 10, InputButtons.Reload);
        Check.That(state.Primary.Magazine == weapons[state.Primary.Weapon].Magazine, "and afterwards all of them");

        Weapon weapon = weapons[state.Primary.Weapon];
        float before = WeaponHandling.SpreadOf(state, weapon, new MovementSettings());
        state.Effects = With(none => none with { Spread = 10 });
        Check.Near(WeaponHandling.SpreadOf(state, weapon, new MovementSettings()) - before, 10 * MathF.PI / 180, 0.001f, "more spread");
    }

    [Test]
    public static void ClientsPredictEffectsAndSeeThem()
    {
        ModContent content = TestMods.Script("""
            game.on("PlayerSpawn", function(event)
                event.player:effect("one", { seconds = 2, label = "test.one", icon = "speed", color = "#ffffff", speed = 1.5, inverted = true, size = 2, grip = 0.4 })
                event.player:effect("two", { seconds = 30, speed = 1.2, hopping = true, damage = 2, taken = 0.5 })
            end)
            """);
        using var match = new TestMatch(content: content);
        TestPlayer a = match.Join("Anna", delayMs: 40);
        TestPlayer b = match.Join("Ben");
        match.Run(1);
        a.Buttons = InputButtons.Forward | InputButtons.Left;
        match.Run(0.6);
        Check.That(a.Client.State.Effects is { Inverted: true, Size: 2, Hopping: true } effects && MathF.Abs(effects.Speed - 1.8f) < 0.001f, $"both work together: {a.Client.State.Effects}");
        Check.That(a.Client.LargestCorrection < 0.05f, $"predicted, correction {a.Client.LargestCorrection}");
        Check.That(a.Client.Effects.Count == 2 && a.Client.Effects[0].Effect is { Label: "test.one", Icon: "speed" } && a.Client.Effects[0].SecondsLeft is > 0 and <= 2, "the display knows them");
        Check.That(b.Client.GetSize(a.Client.Session.PlayerId) == 2, "others see the size");
        TestPlayer late = match.Join("Cleo");
        match.Run(0.3);
        Check.That(late.Client.GetSize(b.Client.Session.PlayerId) == 2 || b.Client.State.Effects.Size == 1, "also who comes later");
        a.Buttons = InputButtons.None;
        match.Run(2);
        Check.That(!a.Client.State.Effects.Inverted && a.Client.State.Effects.Hopping && a.Client.Effects.Count == 1, "the first one is over");
        Check.That(b.Client.GetSize(a.Client.Session.PlayerId) == 1, "usual size again");

        IScriptPlayer anna = ((IScriptWorld)match.Server).Players.First(player => player.Name == "Anna");
        IScriptPlayer ben = ((IScriptWorld)match.Server).Players.First(player => player.Name == "Ben");
        ben.Health = 100;
        anna.SetEffect("test:two", new EffectDescription(5, EffectValues.None) { Damage = 2 });
        ben.Hurt(20, anna);
        Check.That(ben.Health == 80, $"twice and half are the same: {ben.Health}");
        ben.Hurt(1000, null);
        match.Run(0.2);
        Check.That(b.Client.Effects.Count == 0, "nothing stays after death");
        Check.That(match.Log.Count == 0, string.Join("\n", match.Log));
    }

    [Test]
    public static void ALateStartOfAnEffectOnlyPushesALittle()
    {
        using var match = new TestMatch();
        TestPlayer a = match.Join("Anna", delayMs: 50);
        match.Run(1);
        IScriptPlayer anna = ((IScriptWorld)match.Server).Players.Single();
        // The time is real here. If this computer stops for a moment, the delay is longer than it should be, and so is the way back.
        // That does not happen every time. A real mistake does.
        float smallest = float.MaxValue;
        for (int i = 0; i < 4 && smallest >= 1; i++)
        {
            // To the middle, because some places to start face a wall.
            a.Yaw = MathF.Atan2(a.Client.State.Position.X, a.Client.State.Position.Z);
            a.Buttons = InputButtons.Forward;
            match.Run(0.4);
            a.Client.ResetCorrection();
            anna.SetEffect("x", new EffectDescription(1, EffectValues.None with { Inverted = true }));
            match.Run(2);
            Check.That(a.Client.LargestCorrection > 0.2f, $"the effect reaches her late, correction {a.Client.LargestCorrection} m");
            smallest = Math.Min(smallest, a.Client.LargestCorrection);
        }

        Check.That(smallest < 1, $"correction {smallest} m");
    }

    [Test]
    public static void PowerUpsOnlyFloatIfTheHostWantsThem()
    {
        using TestMatch without = Start(0);
        TestPlayer a = without.Join("A");
        without.Run(3);
        Check.That(a.Client.Entities.Count == 0, $"{a.Client.Entities.Count} objects without the rule");
    }

    [Test]
    public static void PowerUpsMoveOnAndComeUpEverywhere()
    {
        foreach (GameMap map in TestMatch.BaseContent.Maps.Values.Where(map => map.Id is not ("base:testhall" or "base:range")))
        {
            var log = new List<string>();
            using GameServer server = BotTests.Start(new GameSettings { ModeId = "base:team_deathmatch", MapId = map.Id, Bots = 6, PowerUps = 14, KillLimit = 0 }, log);
            var places = new HashSet<Vector3>();
            var since = new Dictionary<Vector3, int>();
            int oldest = 0;
            for (int i = 0; i < 300; i++)
            {
                BotTests.Run(server, 1);
                IReadOnlyList<Vector3> now = server.HoveringPlaces;
                Check.That(now.Count <= 14, $"{map.Id}: {now.Count} of 14 float");
                Check.That(now.All(one => now.All(other => other == one || Vector3.Distance(one, other) >= 3.9f)), $"{map.Id}: two in one place");
                since = now.ToDictionary(place => place, place => since.GetValueOrDefault(place, i));
                oldest = Math.Max(oldest, since.Values.Select(start => i - start).DefaultIfEmpty().Max());
                places.UnionWith(now);
            }

            // Up to 45 seconds, and up to 30 more while somebody is close.
            Check.That(oldest is > 20 and < 80, $"{map.Id}: one floated in the same place for {oldest} s");

            // Areas of 12 meters with room to stand, without looking at storeys.
            static (int, int) Area(Vector3 place) => ((int)MathF.Floor(place.X / 12), (int)MathF.Floor(place.Z / 12));
            List<(int, int)> areas = [.. new NavGrid(map).Places.GroupBy(Area).Where(area => area.Count() > 100).Select(area => area.Key)];
            int reached = areas.Intersect(places.Select(Area)).Count();
            Console.WriteLine($"        {map.Id}: {places.Count} places in 5 minutes, {reached} of {areas.Count} areas, at most {oldest} s");
            Check.That(reached >= areas.Count * 0.85f, $"{map.Id}: only {reached} of {areas.Count} areas had one");
            Check.That(log.Count == 0, string.Join("\n", log.Take(5)));
        }
    }

    [Test]
    public static void ABotRightOnAPowerUpIsNoError()
    {
        var log = new List<string>();
        using GameServer server = BotTests.Start(new GameSettings { ModeId = "base:team_deathmatch", MapId = "base:arena", Bots = 12, PowerUps = 14, KillLimit = 0 }, log);
        BotTests.Run(server, 5);
        // The script looks twice a second, so the bots get there once at every moment in between. The things float 1.05 m above their place, see power_ups.lua.
        for (int moment = 0; moment < server.Settings.TickRate / 2; moment++)
        {
            BotTests.Run(server, 6);
            List<IScriptPlayer> bots = [.. ((IScriptWorld)server).Players.Where(bot => bot.Alive)];
            foreach ((IScriptPlayer bot, Vector3 place) in bots.Zip(server.HoveringPlaces))
            {
                (bot.Position, bot.Velocity, bot.Frozen) = (place - new Vector3(0, 1.05f, 0), Vector3.Zero, true);
            }

            BotTests.Run(server, 0.5 / server.Settings.TickRate);
            bots.ForEach(bot => bot.Frozen = false);
        }

        Check.That(log.Count == 0, string.Join("\n", log.Take(5)));
    }

    [Test]
    public static void EveryPowerUpWorksAndIsShown()
    {
        var seen = new HashSet<string>();
        for (int round = 0; round < 16 && seen.Count < 7; round++)
        {
            using TestMatch match = Start(16);
            TestPlayer player = match.Join("A");
            match.Run(4);
            Check.That(player.Client.Entities.Count >= 12 && player.Client.Entities.All(entity => entity.Description.Hovers), $"{player.Client.Entities.Count} of 16 float");
            IScriptPlayer body = ((IScriptWorld)match.Server).Players.Single();
            // Those with a question mark have a test of their own. What lies there is drawn by lot, so every other one is taken: about eight in each round.
            for (int i = 0; i < 25 && player.Client.Entities.FirstOrDefault(one => KindOf(one) != "random") is RemoteEntity entity; i++)
            {
                string kind = KindOf(entity);
                body.Health = 40;
                body.Position = entity.Position - new Vector3(0, 1, 0);
                match.Run(0.3);
                Check.That(player.Client.Effects.Any(running => running.Effect.Label == $"power.{kind}"), $"{kind} is shown");
                EffectValues values = player.Client.State.Effects;
                bool works = kind switch
                {
                    "speed" => values.Speed > 1.3f, "inverted" => values.Inverted, "single_shot" => values.SingleShot, "spread" => values.Spread > 5,
                    "health" => WaitForHealth(match, body), _ => true,
                };
                Check.That(works, $"{kind} works: {values}");
                seen.Add(kind);
            }

            Check.That(match.Log.Count == 0, string.Join("\n", match.Log));
        }

        Check.That(seen.Count == 7, string.Join(", ", seen));

        static string KindOf(RemoteEntity entity) => Regex.Match(entity.Description.Model, "power_([a-z_]+)\\.glb").Groups[1].Value;

        static bool WaitForHealth(TestMatch match, IScriptPlayer body)
        {
            match.Run(1);
            return body.Health is > 45 and <= 100;
        }
    }

    [Test]
    public static void RandomOnesHideWhatIsInside()
    {
        string[] funny = ["hen", "giant_hen", "turbo", "slippery", "hopping", "target"];
        var seen = new HashSet<string>();
        for (int round = 0; round < 12 && !funny.All(seen.Contains); round++)
        {
            using TestMatch match = Start(30);
            TestPlayer player = match.Join("A"), other = match.Join("B");
            match.Run(4);
            List<RemoteEntity> all = [.. player.Client.Entities.Where(entity => entity.Description.Hovers)];
            List<RemoteEntity> random = [.. all.Where(entity => entity.Description.Model.EndsWith("power_random.glb"))];
            Check.That(random.Count >= 3 && random.Count <= all.Count - 3, $"{random.Count} of {all.Count} are random, the others show what they are");
            Check.That(random.Select(entity => entity.Description.Color).Distinct().Count() == 1, "nothing gives away what is inside");
            IScriptPlayer body = ((IScriptWorld)match.Server).Players.Single(one => one.Name == "A");
            ushort id = player.Client.Session.PlayerId;
            foreach (RemoteEntity entity in random)
            {
                if (!player.Client.Entities.Contains(entity))
                {
                    continue;
                }

                body.Health = 100;
                body.Position = entity.Position - new Vector3(0, 1, 0);
                match.Run(0.2);
                string kind = player.Client.Effects.Count > 0 ? player.Client.Effects[^1].Effect.Label["power.".Length..] : "";
                Check.That(kind.Length > 0, "the display says what it was");
                EffectValues values = player.Client.State.Effects;
                DisguiseMessage? form = other.Client.GetDisguise(id);
                Check.That(kind switch
                {
                    "hen" => values.Unarmed && form is { Size.Y: < 0.7f }, "giant_hen" => values.Unarmed && form is { Size.Y: > 2, Scale: > 4 }, "turbo" => values.Speed > 2.5f,
                    "slippery" => values.Grip < 0.1f, "hopping" => values.Hopping, "target" => other.Client.Markers.Any(marker => marker.Player == id), _ => true,
                }, $"{kind} works: {values}, {form}");
                seen.Add(kind);
                // Each one alone, and everything is as before.
                foreach (string name in new[] { "shield", "health", "speed", "damage", "inverted", "single_shot", "spread" }.Concat(funny))
                {
                    body.SetEffect($"base:{name}", null);
                }

                match.Run(0.3);
                Check.That(player.Client.State.Effects == EffectValues.None && other.Client.GetDisguise(id) is null && other.Client.Markers.All(marker => marker.Player != id), $"{kind} is over");
            }

            Check.That(match.Log.Count == 0, string.Join("\n", match.Log));
        }

        Check.That(funny.All(seen.Contains), string.Join(", ", seen));
    }

    [Test]
    public static void EverybodySeesHensAndTheyCannotShoot()
    {
        using var match = new TestMatch();
        TestPlayer a = match.Join("Anna", delayMs: 40), b = match.Join("Ben");
        match.Run(1);
        IScriptPlayer anna = ((IScriptWorld)match.Server).Players.Single(player => player.Name == "Anna");
        ushort id = a.Client.Session.PlayerId;
        EffectDescription Hen(double seconds, float scale) => new(seconds, EffectValues.None with { Unarmed = true })
            { Form = new FormDescription("base:assets/props/chicken_white.glb", new Vector3(0.32f, 0.44f, 0.32f) * scale, scale) };
        int Rounds() => a.Client.State.Primary.Magazine + a.Client.State.Secondary.Magazine;
        a.Buttons = InputButtons.Fire;
        match.Run(0.3);
        anna.SetEffect("x", Hen(1.5, 1.3f));
        match.Run(0.4);
        int rounds = Rounds();
        a.Buttons = InputButtons.None;
        match.Run(0.1);
        a.Buttons = InputButtons.Fire | InputButtons.ThrowGrenade;
        match.Run(0.4);
        Check.That(Rounds() == rounds && a.Client.LargestCorrection < 0.05f, $"no shot, {rounds} and {Rounds()} rounds, correction {a.Client.LargestCorrection}");
        Check.That(b.Client.GetDisguise(id) is { Scale: 1.3f }, "the other one sees a hen");
        TestPlayer late = match.Join("Cleo");
        Check.That(late.Client.GetDisguise(id) is not null, "a late guest as well");
        match.Run(1.5);
        Check.That(b.Client.GetDisguise(id) is null && !a.Client.State.Effects.Unarmed && Rounds() < rounds, "a person again who can shoot");

        // Whatever a mode wants somebody to look like is more important.
        anna.Disguise("base:assets/props/crate.glb", new Vector3(1));
        anna.SetEffect("x", Hen(0.5, 1.3f));
        match.Run(0.2);
        Check.That(b.Client.GetDisguise(id)?.Model == "base:assets/props/crate.glb", "still a crate");
        match.Run(1);
        Check.That(b.Client.GetDisguise(id)?.Model == "base:assets/props/crate.glb", "also afterwards");
        anna.Disguise(null, default);
        anna.SetEffect("x", Hen(20, 5.2f));
        match.Run(0.2);
        anna.Hurt(1000, null);
        match.Run(0.2);
        Check.That(b.Client.GetDisguise(id) is null, "nothing stays after death");
    }

    [Test]
    public static void ShotsHitAHenOnlyWhereItIsSeen()
    {
        using var match = new TestMatch(TestMatch.Defaults with { ModeId = "base:deathmatch", KillLimit = 0 });
        TestPlayer a = match.Join("Anna"), b = match.Join("Ben");
        match.Run(0.5);
        IScriptPlayer anna = ((IScriptWorld)match.Server).Players.First(player => player.Name == "Anna");
        IScriptPlayer ben = ((IScriptWorld)match.Server).Players.First(player => player.Name == "Ben");
        // Protection after the start ends with the first shot or with time.
        match.Run(5);
        bool Hits(float scale, float height)
        {
            ben.SetEffect("x", new EffectDescription(30, EffectValues.None with { Unarmed = true }) { Form = new FormDescription("base:assets/props/chicken_white.glb", new Vector3(0.32f, 0.44f, 0.32f) * scale, scale) });
            anna.Position = m_Hall.Spawns[0].Position;
            ben.Position = m_Hall.Spawns[0].Position + (Vector3.Normalize(new Vector3(-m_Hall.Spawns[0].Position.X, 0, -m_Hall.Spawns[0].Position.Z)) * 2.5f);
            anna.Refill();
            ben.Health = 100;
            match.Run(0.4);
            a.AimAt(b.Client.Session.PlayerId, height);
            a.Buttons = InputButtons.Fire;
            match.Run(0.05);
            a.Buttons = InputButtons.None;
            match.Run(0.3);
            return ben.Health < 100;
        }

        Check.That(Hits(1.3f, 0.3f), "the small one is hit close to the ground");
        Check.That(!Hits(1.3f, 1.2f), "and not where the chest of a person would be");
        Check.That(Hits(5.2f, 2.1f), "the giant one is hit above the head of a person");
    }

    [Test]
    public static void NobodyGetsStuckWithAFunnyCurse()
    {
        EffectValues[] curses = [With(none => none with { Speed = 1.6f, Jump = 1.25f, Gravity = 0.6f }), With(none => none with { Speed = 5, Grip = 0.6f }), With(none => none with { Grip = 0.05f }), With(none => none with { Hopping = true })];
        var random = new Random(5);
        foreach (GameMap map in TestMatch.BaseContent.Maps.Values)
        {
            IReadOnlyList<Vector3> places = new NavGrid(map).Places;
            foreach (EffectValues curse in curses)
            {
                for (int run = 0; run < 6; run++)
                {
                    PlayerState state = new() { Modifiers = MovementModifiers.None, Position = places[random.Next(places.Count)], Effects = curse };
                    for (int i = 0; i < 40; i++)
                    {
                        float yaw = (float)random.NextDouble() * MathF.Tau;
                        InputButtons buttons = InputButtons.Forward | (random.Next(3) == 0 ? InputButtons.Jump : InputButtons.None);
                        for (int k = 0; k < 16; k++)
                        {
                            PlayerMovement.Step(ref state, new PlayerInput((uint)k, buttons, yaw, 0, 0, 0), map, new MovementSettings(), 1 / 64f);
                        }

                        Check.That(map.IsFree(new Aabb(state.Bounds.Min + new Vector3(0.002f), state.Bounds.Max - new Vector3(0.002f))), $"{map.Id}: inside of a wall at {state.Position} with {curse}");
                    }
                }
            }
        }
    }

    [Test]
    public static void ShotsAndExplosionsDestroyPowerUps()
    {
        using TestMatch match = Start(10);
        TestPlayer player = match.Join("A");
        match.Run(4);
        IScriptPlayer body = ((IScriptWorld)match.Server).Players.Single();
        // From two meters away along a free line, both on the ground: some float above crates, and outside of the border nobody can stand.
        GameMap map = TestMatch.BaseContent.Maps["base:arena"];
        Vector3 down = new(0, 1, 0);
        (RemoteEntity target, Vector3 way) = player.Client.Entities.Where(entity => entity.Description.Hovers && entity.Position.Y < 1.2f)
            .SelectMany(entity => Enumerable.Range(0, 16).Select(i => (Entity: entity, Side: new Vector3(MathF.Cos(i * MathF.Tau / 16), 0, MathF.Sin(i * MathF.Tau / 16)) * 2)))
            .First(place => map.IsFree(PlayerState.BoundsAt(place.Entity.Position + place.Side - down, 1.8f)) && map.IsFreeLine(place.Entity.Position, place.Side * 1.2f + new Vector3(0, 0.6f, 0))
                && MathF.Abs(place.Entity.Position.X + place.Side.X) < 22 && MathF.Abs(place.Entity.Position.Z + place.Side.Z) < 22
                && player.Client.Entities.All(other => other == place.Entity || Vector3.Distance(other.Position, place.Entity.Position + place.Side) > 2));
        body.Position = target.Position + way - down;
        match.Run(0.3);
        Vector3 aim = Vector3.Normalize(target.Position - player.Client.State.EyePosition);
        (player.Yaw, player.Pitch) = (MathF.Atan2(-aim.X, -aim.Z), MathF.Asin(aim.Y));
        match.Run(0.1);
        player.Buttons = InputButtons.Fire;
        match.Run(0.5);
        player.Buttons = InputButtons.None;
        Check.That(!player.Client.Entities.Contains(target) && player.Client.Effects.Count == 0, "shot, and nobody gets anything");

        RemoteEntity other = player.Client.Entities.First(entity => entity.Description.Hovers);
        ((IScriptWorld)match.Server).Explode(other.Position + new Vector3(0, 0.5f, 0), 3, 1, null);
        match.Run(0.2);
        Check.That(!player.Client.Entities.Contains(other), "blown up");
        Check.That(match.Log.Count == 0, string.Join("\n", match.Log));
    }

    [Test]
    public static void BotsFetchPowerUps()
    {
        string[] helpful = ["shield", "health", "speed", "damage"];
        string[] harmful = ["inverted", "single_shot", "spread"];
        string[] funny = ["hen", "giant_hen", "turbo", "slippery", "hopping", "target"];
        int lots = 0;
        (int good, int bad) = (0, 0);
        foreach ((string mode, string map) in new[] { ("base:capture_the_flag", "base:arena"), ("base:team_deathmatch", "base:switch"), ("base:deathmatch", "base:power_plant") })
        {
            var log = new List<string>();
            using GameServer server = BotTests.Start(new GameSettings { ModeId = mode, MapId = map, Bots = 10, PowerUps = 20, KillLimit = 0 }, log);
            IScriptWorld world = server;
            var had = new HashSet<(ushort, string)>();
            for (int i = 0; i < 480; i++)
            {
                BotTests.Run(server, 0.25);
                HashSet<(ushort Player, string Kind)> have = world.Players.SelectMany(bot => helpful.Concat(harmful).Concat(funny).Where(kind => bot.EffectSecondsLeft($"base:{kind}") > 0).Select(kind => (bot.Id, kind))).ToHashSet();
                good += have.Count(entry => !had.Contains(entry) && helpful.Contains(entry.Kind));
                bad += have.Count(entry => !had.Contains(entry) && harmful.Contains(entry.Kind));
                lots += have.Count(entry => !had.Contains(entry) && funny.Contains(entry.Kind));
                had = have;
            }

            Check.That(log.Count == 0, string.Join("\n", log.Take(5)));
        }

        Console.WriteLine($"        {good} good ones, {bad} bad ones, {lots} funny ones");
        // Without looking for them it is about 25 good ones, with it about 65. Bad ones they only run into, about 20.
        Check.That(lots > 5, $"bots take random ones too: {lots}");
        Check.That(good > 40 && good > bad * 1.6, $"good {good}, bad {bad}");
    }

    [Test]
    public static void FunnyHitsHurtLittleAndDoFunnyThings()
    {
        var kinds = new HashSet<string>();
        using var match = new TestMatch(TestMatch.Defaults with { ModeId = "base:deathmatch", KillLimit = 0, FunnyHits = true, FunnyHitsDamage = 10, FunnyHitsSeconds = 1 });
        TestPlayer a = match.Join("Anna");
        TestPlayer b = match.Join("Ben");
        match.Run(0.5);
        IScriptPlayer anna = ((IScriptWorld)match.Server).Players.First(player => player.Name == "Anna");
        IScriptPlayer ben = ((IScriptWorld)match.Server).Players.First(player => player.Name == "Ben");
        for (int i = 0; i < 120 && kinds.Count < 10; i++)
        {
            anna.Position = m_Hall.Spawns[0].Position;
            ben.Position = m_Hall.Spawns[0].Position + (Vector3.Normalize(new Vector3(-m_Hall.Spawns[0].Position.X, 0, -m_Hall.Spawns[0].Position.Z)) * 2.5f);
            anna.Refill();
            ben.Health = 100;
            match.Run(0.15);
            a.AimAt(b.Client.Session.PlayerId, 0.6f);
            a.Buttons = InputButtons.Fire;
            match.Run(0.12);
            a.Buttons = InputButtons.None;
            match.Run(0.3);
            Check.That(ben.Health > 75, $"little damage: {ben.Health}");
            kinds.UnionWith(b.Client.Effects.Select(running => running.Effect.Label));
            Check.That(b.Client.Effects.Count <= 3, "not too many");
        }

        Check.That(kinds.Count == 10, $"{kinds.Count}: {string.Join(", ", kinds)}");
        Check.That(match.Log.Count == 0, string.Join("\n", match.Log));
    }

    [Test]
    public static void BotsPlayWithFunnyHits()
    {
        var log = new List<string>();
        using GameServer server = BotTests.Start(new GameSettings { ModeId = "base:team_deathmatch", MapId = "base:switch", Bots = 10, FunnyHits = true, FunnyHitsDamage = 40, KillLimit = 0 }, log);
        BotTests.Run(server, 180);
        int kills = ((IScriptWorld)server).Players.Sum(player => player.Kills);
        Console.WriteLine($"        {kills} kills in 3 minutes");
        Check.That(kills >= 10, $"{kills} kills");
        Check.That(log.Count == 0, string.Join("\n", log.Take(5)));
    }

    [Test]
    public static void EveryEffectHasTexts()
    {
        foreach (string language in new[] { "de", "en" })
        {
            string texts = System.IO.File.ReadAllText(System.IO.Path.Combine(TestMatch.ModsFolder, "base", "loca", $"{language}.json"));
            foreach ((string file, string first, string second) in new[] { ("power_ups", "power.", "power.got_"), ("funny_hits", "hits.", "hits.did_") })
            {
                string code = System.IO.File.ReadAllText(System.IO.Path.Combine(TestMatch.ModsFolder, "base", "scripts", $"{file}.lua"));
                List<string> names = Regex.Matches(code, "\\{ name = \"([a-z_]+)\"").Select(match => match.Groups[1].Value).ToList();
                Check.That(names.Count >= 7, file);
                foreach (string key in names.SelectMany(name => new[] { first + name, second + name }))
                {
                    Check.That(texts.Contains($"\"{key}\""), $"{language}: {key}");
                }
            }
        }
    }

    private static TestMatch Start(int count) => new(TestMatch.Defaults with { ModeId = "base:deathmatch", MapId = "base:arena", PowerUps = count, KillLimit = 0 });
}
