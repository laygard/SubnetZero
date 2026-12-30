using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using SubnetZero.Core;
using SubnetZero.ModApi;
using SubnetZero.Net;

namespace SubnetZero.Tests;

/// <summary>The shield: what it stops and what it leaves open, how it is carried and what bots do about it.</summary>
public static class ShieldTests
{
    private const string Id = "base:shield";
    private const string Rifle = "base:rifle_allround";
    private static readonly WeaponCatalog m_Weapons = TestMatch.BaseContent.Weapons;
    private static readonly ShieldInfo m_Info = m_Weapons[m_Weapons.NumberOf(Id)].Shield!;
    private static readonly GameMap m_Map = GameMap.Parse("room", """{ "boxes": [ { "center": [0, -0.5, 0], "size": [100, 1, 100], "material": "floor" } ], "spawns": [ { "position": [0, 0, 0], "yaw": 0 } ] }""");

    [Test]
    public static void BulletsFromTheFrontStopAndLegsStayOpen()
    {
        Check.That(Shoot(1.65f) is { PlayerId: 0, ShieldOf: 7 } head && m_Info.IsWindow(head.ShieldPoint), "the head is behind the glass");
        Check.That(Shoot(1.2f) is { PlayerId: 0, ShieldOf: 7 } chest && !m_Info.IsWindow(chest.ShieldPoint), "the chest is behind the plate");
        Check.That(Shoot(0.3f) is { PlayerId: 7, Zone: HitZone.Legs, ShieldOf: 0 }, "the legs are open");
        Check.That(Shoot(0.3f, crouching: true) is { ShieldOf: 7 }, "but not while crouching");
        // The bullet of a heavy rifle gets through walls, but not through this.
        Check.That(Shoot(1.2f, weapon: "base:sniper_heavy") is { PlayerId: 0 }, "stops large calibers");
    }

    [Test]
    public static void OnlyTheSideOfTheShieldIsCovered()
    {
        Check.That(Shoot(1.2f, turned: MathF.PI) is { PlayerId: 7, Zone: HitZone.Chest }, "open from behind");
        Check.That(Shoot(1.2f, turned: MathF.PI / 2) is { PlayerId: 7 } && Shoot(1.2f, turned: -MathF.PI / 2) is { PlayerId: 7 }, "open from both sides");
        Check.That(Shoot(1.2f, turned: 0.4f) is { PlayerId: 0 }, "a little turned it still helps");
        Check.That(Shoot(1.2f, raised: 0) is { PlayerId: 7 } && Shoot(1.65f, raised: 0) is { PlayerId: 7, Zone: HitZone.Head }, "lowered it leaves the front open");
        Check.That(Shoot(0.7f, turned: MathF.PI / 2, raised: 0) is { ShieldOf: 7 }, "but it hangs at the left side");
        // Whoever stands behind the carrier is safe as well.
        var friend = new PlayerPose(8, new Vector3(0, 0, 1), false);
        TraceResult result = HitTest.Trace(m_Map, new Vector3(0.1f, 1.2f, -8), Vector3.UnitZ, m_Weapons[m_Weapons.NumberOf(Rifle)], [friend, Carrier(0, false, 1)]);
        Check.That(result is { PlayerId: 0, ShieldOf: 7 }, "covers a friend");
    }

    [Test]
    public static void TheShieldGrowsAndShrinksWithItsOwner()
    {
        TraceResult At(float height, float scale) => HitTest.Trace(m_Map, new Vector3(0.1f * scale, height * scale, -12), Vector3.UnitZ, m_Weapons[m_Weapons.NumberOf(Rifle)], [Carrier(0, false, 1) with { Scale = scale }]);
        foreach (float scale in new[] { 0.45f, 2f })
        {
            Check.That(At(1.2f, scale) is { PlayerId: 0, ShieldOf: 7 } plate && Math.Abs(plate.ShieldPoint.Y - At(1.2f, 1).ShieldPoint.Y) < 0.001f, $"the same place of the plate at {scale}");
            Check.That(At(1.65f, scale) is { ShieldOf: 7 } head && m_Info.IsWindow(head.ShieldPoint), $"the head is behind the glass at {scale}");
            Check.That(At(0.3f, scale) is { PlayerId: 7, Zone: HitZone.Legs }, $"the legs are open at {scale}");
            float front = At(1.2f, scale).End.Z;
            Check.That(Math.Abs(front - (At(1.2f, 1).End.Z * scale)) < 0.02f, $"as far in front of the body as it looks at {scale}, {front}");
        }
    }

    [Test]
    public static void ExplosionsAreWeakerFromTheFront()
    {
        int Hurt(bool shield, float side)
        {
            using TestMatch match = new(TestMatch.Defaults);
            (_, TestPlayer b, _, IScriptPlayer carrier) = FaceToFace(match, 4);
            if (shield)
            {
                carrier.Give(Id);
                match.Run(0.6);
            }

            ((IScriptWorld)match.Server).Explode(carrier.Position + new Vector3(side, 0.8f, 0), 5, 90, null);
            match.Run(0.2);
            return 100 - b.Client.Health;
        }

        (int bare, int front, int back) = (Hurt(false, 2), Hurt(true, 2), Hurt(true, -2));
        Check.That(bare > 30 && front < bare * 0.5f && front > 0, $"weaker from the front, {bare} and {front}");
        Check.That(Math.Abs(back - bare) <= 1, $"not from behind, {back}");
    }

    [Test]
    public static void TheServerStopsBulletsAndTheGlassCracks()
    {
        using TestMatch match = new(TestMatch.Defaults);
        (TestPlayer a, TestPlayer b, IScriptPlayer shooter, IScriptPlayer carrier) = FaceToFace(match, 5);
        shooter.Give(Rifle);
        carrier.Give(Id);
        match.Run(0.8);
        Check.That(b.Client.State.ShieldRaised == 1 && b.Client.State.ActiveSlot == 2, "in front of the body, with the pistol in the hand");
        ShieldLook seen = a.Client.GetRemotePlayers().Single().Shield;
        Check.That(seen is { Exists: true, Raised: > 0.99f, Cracks: 0 }, $"others see it, {seen}");
        a.Buttons = InputButtons.Fire;
        match.Run(0.8);
        a.Buttons = InputButtons.None;
        match.Run(0.3);
        Check.That(b.Client.Health == 100, $"nothing gets through, {b.Client.Health}");
        Check.That(b.Client.State.Primary.Reserve < m_Info.WindowHealth && a.Client.GetRemotePlayers().Single().Shield.Cracks > 0, "the glass has cracks");
        Check.That(a.Client.TraceForDisplay(a.Predicted[0], a.Client.Session.PlayerId).Single().ShieldOf == b.Client.Session.PlayerId, "the picture shows it at the same place");

        b.Buttons = InputButtons.Shield;
        match.Run(0.1);
        b.Buttons = InputButtons.None;
        match.Run(0.6);
        Check.That(b.Client.State.ShieldRaised == 0, "one press lowers it");
        a.Buttons = InputButtons.Fire;
        match.Run(0.5);
        Check.That(b.Client.Health < 100, "then bullets hurt");
        Check.That(b.Client.LargestCorrection < 0.001f, $"client and server agree, {b.Client.LargestCorrection}");
    }

    [Test]
    public static void ReloadingTakesTheShieldDown()
    {
        using TestMatch match = new(TestMatch.Defaults);
        (TestPlayer a, TestPlayer b, IScriptPlayer shooter, IScriptPlayer carrier) = FaceToFace(match, 5);
        shooter.Give(Rifle);
        carrier.Give(Id);
        match.Run(0.8);
        void Press(InputButtons buttons)
        {
            // Into the air, the other one is still needed.
            (b.Buttons, b.Pitch) = (buttons, 1.2f);
            match.Run(0.1);
            (b.Buttons, b.Pitch) = (InputButtons.None, 0);
        }

        float raised = WeaponHandling.SpeedFactor(b.Client.State, m_Weapons);
        Press(InputButtons.Fire);
        match.Run(0.3);
        int left = b.Client.State.Secondary.Magazine;
        Press(InputButtons.Reload);
        match.Run(0.5);
        Check.That(b.Client.State is { ReloadTicks: > 0, ShieldRaised: 0, ShieldLowered: false }, "down while reloading");
        Check.That(a.Client.GetRemotePlayers().Single().Shield.Raised < 0.01f, "others see that");
        Check.That(WeaponHandling.SpeedFactor(b.Client.State, m_Weapons) < raised * 0.85f, "and slower than behind the shield");

        Press(InputButtons.Shield);
        match.Run(0.5);
        Check.That(b.Client.State is { ReloadTicks: 0, ShieldRaised: 1 } && b.Client.State.Secondary.Magazine == left, "its key breaks the reload off and raises it");

        Press(InputButtons.Reload);
        match.RunUntil(() => b.Client.State.ReloadTicks == 0, 5, "the reload ends");
        match.Run(0.6);
        Check.That(b.Client.State.ShieldRaised == 1 && b.Client.State.Secondary.Magazine > left, "it comes back by itself");
        Check.That(b.Client.Health == 100, "nobody has shot yet");

        Press(InputButtons.Fire);
        match.Run(0.3);
        Press(InputButtons.Reload);
        match.Run(0.4);
        a.Buttons = InputButtons.Fire;
        match.Run(0.3);
        a.Buttons = InputButtons.None;
        match.Run(0.1);
        Check.That(b.Client.Health < 100, $"bullets hurt meanwhile, {b.Client.Health}");
        Check.That(b.Client.LargestCorrection < 0.001f, $"client and server agree, {b.Client.LargestCorrection}");
    }

    [Test]
    public static void AnEmptyPistolWaitsAfterTheShieldWasWanted()
    {
        var movement = new MovementSettings();
        PlayerState state = default;
        WeaponHandling.Equip(ref state, m_Weapons, m_Weapons.NumberOf(Id), byte.MaxValue);
        uint sequence = 0;
        void Run(double seconds, InputButtons buttons = InputButtons.None)
        {
            for (int i = 0; i < seconds * 64; i++)
            {
                WeaponHandling.Step(ref state, new PlayerInput(++sequence, buttons, 0, 0, sequence, 0), m_Weapons, movement, 64);
            }
        }

        state.Secondary = state.Secondary with { Magazine = 0 };
        Run(0.5);
        Check.That(state is { ReloadTicks: > 0, ShieldRaised: 0 }, "reloads by itself");
        Run(0.05, InputButtons.Shield);
        Run(1);
        Check.That(state is { ReloadTicks: 0, ShieldRaised: 1 }, "stays behind the shield");
        Run(0.05, InputButtons.Fire);
        Check.That(state.ReloadTicks > 0, "the trigger asks for rounds again");
    }

    [Test]
    public static void BotsReloadBehindCover()
    {
        // A wall two meters beside the bot.
        GameMap map = GameMap.Parse("cover", """{ "boxes": [ { "center": [0, -0.5, 0], "size": [40, 1, 40], "material": "floor" }, { "center": [4, 1.5, -2], "size": [4, 3, 0.4], "material": "concrete" } ], "spawns": [ { "position": [0, 0, 0], "yaw": 0 } ] }""");
        var movement = new MovementSettings();
        var enemy = new BotEnemy(7, new Vector3(0, 0, -10), false);
        for (int seed = 1; seed <= 6; seed++)
        {
            var brain = new BotBrain(new NavGrid(map), map, m_Weapons, BotSkill.Levels[1], seed);
            PlayerState state = new() { Modifiers = MovementModifiers.None };
            WeaponHandling.Equip(ref state, m_Weapons, m_Weapons.NumberOf(Id), byte.MaxValue);
            state.Position = new Vector3(1, 0.001f, 0);
            state.Secondary = state.Secondary with { Magazine = 0 };
            bool hidden = false, broke = false;
            uint tick = 0;
            for (double time = 1; time < 6 && !(tick > 10 && state.ReloadTicks == 0); time += 1 / 64.0)
            {
                bool seen = map.IsFreeLine(enemy.Position + new Vector3(0, 1.65f, 0), state.EyePosition - enemy.Position - new Vector3(0, 1.65f, 0));
                hidden |= !seen;
                BotCommand command = brain.Think(new BotView(time, state, seen ? [enemy] : [], false));
                if (brain.WantsPath)
                {
                    brain.SearchPath(state, time);
                }

                var input = new PlayerInput(++tick, command.Buttons, command.Yaw, command.Pitch, tick, command.Slot);
                PlayerMovement.Step(ref state, input, map, movement, 1 / 64f, WeaponHandling.SpeedFactor(state, m_Weapons));
                broke |= state.ReloadTicks > 0 && command.Buttons.HasFlag(InputButtons.Shield);
                WeaponHandling.Step(ref state, input, m_Weapons, movement, 64);
            }

            Check.That(hidden && !broke && state.Secondary.Magazine > 0, $"out of sight and loaded, seed {seed}: {state.Position}, hidden {hidden}, broken off {broke}");
        }
    }

    [Test]
    public static void ABlowPushesAway()
    {
        using TestMatch match = new(TestMatch.Defaults);
        (TestPlayer a, TestPlayer b, IScriptPlayer carrier, IScriptPlayer other) = FaceToFace(match, 1.4f);
        carrier.Give(Id);
        a.Slot = 1;
        match.Run(0.7);
        a.Slot = 0;
        float before = other.Position.X;
        a.Buttons = InputButtons.Fire;
        match.Run(0.6);
        Check.That(b.Client.Health is < 70 and > 20, $"it hurts, {b.Client.Health}");
        Check.That(before - other.Position.X > 0.7f, $"and pushes, {before - other.Position.X} m");
    }

    [Test]
    public static void NothingForTwoHandsBesideIt()
    {
        var state = new PlayerState();
        byte shield = m_Weapons.NumberOf(Id), dual = m_Weapons.NumberOf("base:pistol_dual"), rifle = m_Weapons.NumberOf(Rifle);
        WeaponHandling.Equip(ref state, m_Weapons, rifle, byte.MaxValue);
        Check.That(WeaponHandling.Give(ref state, m_Weapons, shield) is WeaponSlot left && left.Weapon == rifle, "takes the place of the rifle");
        Check.That(state.ActiveSlot == 2 && WeaponHandling.CanHold(state, m_Weapons, 3), "pistol and knife work");
        float walking = WeaponHandling.SpeedFactor(state, m_Weapons);
        state.ShieldRaised = 1;
        Check.That(WeaponHandling.SpeedFactor(state, m_Weapons) < walking && walking < 1, "slower, most of all while raised");
        WeaponHandling.Give(ref state, m_Weapons, dual);
        Check.That(!WeaponHandling.CanHold(state, m_Weapons, 2) && state.ActiveSlot != 2, "two pistols do not");
        Check.That(WeaponHandling.Give(ref state, m_Weapons, rifle) is WeaponSlot old && old.Weapon == shield && state.ActiveSlot == 1, "a rifle takes its place again");
    }

    [Test]
    public static void ItCanBeBoughtAndLiesOnTheGroundAfterwards()
    {
        using TestMatch match = new(TestMatch.Defaults with { ModeId = "base:tactical", MapId = "base:power_plant", Rules = new Dictionary<string, double> { ["start_money"] = 5000, ["buy_time"] = 60 } });
        TestPlayer a = match.Join("A");
        match.Join("B");
        match.RunUntil(() => a.Client.Own.ShopOpen, 20, "the shop opens");
        int before = a.Client.Own.Money;
        a.Client.Buy(Id);
        match.Run(0.6);
        Check.That(m_Weapons[a.Client.State.Primary.Weapon].Id == Id && a.Client.Own.Money == before - m_Weapons[a.Client.State.Primary.Weapon].Price, "bought");
        a.Slot = 1;
        match.Run(0.6);
        a.Client.DropWeapon();
        match.Run(0.5);
        Check.That(a.Client.State.Primary.IsEmpty && a.Client.State.ShieldRaised == 0, "dropped");
    }

    [Test]
    public static void BotsAimBelowAShieldAndCarryTheirOwn()
    {
        var grid = new NavGrid(m_Map);
        PlayerState bot = default;
        WeaponHandling.Equip(ref bot, m_Weapons, m_Weapons.NumberOf(Rifle), byte.MaxValue);
        BotCommand Watch(PlayerState state, BotEnemy enemy, double seconds)
        {
            var brain = new BotBrain(grid, m_Map, m_Weapons, BotSkill.Levels[2] with { HeadShare = 0 }, 4);
            BotCommand command = default;
            for (double time = 1; time < 1 + seconds; time += 1 / 64.0)
            {
                command = brain.Think(new BotView(time, state, [enemy], false));
            }

            return command;
        }

        var enemy = new BotEnemy(7, new Vector3(0, 0, -8), false);
        Check.That(Watch(bot, enemy, 2.5).Pitch > -0.09f && Watch(bot, enemy with { Shielded = true }, 2.5).Pitch < -0.12f, "lower than usual");
        Check.That((Watch(bot, enemy with { Shielded = true, Crouching = true }, 2.5).Buttons & (InputButtons.Left | InputButtons.Right)) != 0, "around somebody who hides behind it");

        WeaponHandling.Give(ref bot, m_Weapons, m_Weapons.NumberOf(Id));
        Check.That(Watch(bot, enemy, 1).Slot == 2, "shoots with the pistol");
        Check.That(Watch(bot, enemy with { Position = new Vector3(0, 0, -1.2f) }, 1).Slot == 1, "and strikes when somebody is close");
        bot.ShieldLowered = true;
        Check.That(Watch(bot, enemy, 0.1).Buttons.HasFlag(InputButtons.Shield), "raises it when it sees somebody");
    }

    [Test]
    public static void TheReplayOfADeathShowsIt()
    {
        var look = new ShieldLook(m_Weapons.NumberOf(Id), 1, 2);
        var clip = new KillClip
        {
            Killer = 1, Victim = 2, KillerName = "A", VictimName = "B", Weapon = 0, TickRate = 64, Step = 2, FirstTick = 10, KillTick = 11,
            Views = [new KillClipView(default, 0, 0, false, true, false, m_Weapons.NumberOf("base:pistol_standard"), 0, 0, 0, 3) { Shield = look }],
            Players = [new KillClipPlayer(2, null, [new PlayerSnapshot(2, default, 0, 0, false, true, 0, false, 0) { Shield = look }])],
        };
        var play = new KillClipPlayback(KillClip.Read(clip.Write())!, m_Weapons);
        Check.That(play.Players.Single().Shield == look && ShieldLook.Of(play.View, m_Weapons) == look, "for the killer and for the victim");
    }

    /// <summary>From in front of somebody who looks along -Z, a little beside the middle.</summary>
    private static TraceResult Shoot(float height, float turned = 0, float raised = 1, bool crouching = false, string weapon = Rifle)
    {
        Vector3 direction = -PlayerState.DirectionFromAngles(turned, 0);
        Vector3 origin = new Vector3(0, height, 0) - (direction * 8);
        return HitTest.Trace(m_Map, origin, direction, m_Weapons[m_Weapons.NumberOf(weapon)], [Carrier(0, crouching, raised)]);
    }

    private static PlayerPose Carrier(float yaw, bool crouching, float raised) => new(7, Vector3.Zero, crouching, default, 1, new ShieldPose(m_Info, yaw, 0, raised));

    private static (TestPlayer A, TestPlayer B, IScriptPlayer First, IScriptPlayer Second) FaceToFace(TestMatch match, float distance)
    {
        TestPlayer a = match.Join("A"), b = match.Join("B");
        IReadOnlyList<IScriptPlayer> players = ((IScriptWorld)match.Server).Players;
        players[0].Position = new Vector3(-10, 0.001f, 0);
        players[1].Position = new Vector3(-10 - distance, 0.001f, 0);
        (a.Yaw, b.Yaw) = (MathF.PI / 2, -MathF.PI / 2);
        match.Run(0.2);
        return (a, b, players[0], players[1]);
    }
}
