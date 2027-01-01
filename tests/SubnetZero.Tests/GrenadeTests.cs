using System;
using System.Collections.Generic;
using System.Linq;
using SubnetZero.Core;
using SubnetZero.ModApi;
using SubnetZero.Net;

namespace SubnetZero.Tests;

/// <summary>Grenades at the start of a life, and the key that throws one right away.</summary>
internal static class GrenadeTests
{
    private const float Tick = 1f / 60;

    private static readonly WeaponCatalog m_Weapons = TestMatch.BaseContent.Weapons;

    [Test]
    public static void TheSetFollowsWishesNumberAndBans()
    {
        Check.That(Names(Choose([], 3)) == "frag flash smoke", Names(Choose([], 3)));
        Check.That(Choose([], 0).Count == 0 && Choose([], 1).Count == 1 && Choose([], GrenadeSet.Most).Distinct().Count() == 4, "number of the host");
        Check.That(Names(Choose(["fire", "flash", "flash", "flash"], 3)) == "flash flash fire", "the first wishes count");
        Check.That(Names(Choose(["frag", "frag", "frag", "smoke"], 3)) == "frag frag frag", "three times the same");
        Check.That(Choose(["frag", "frag", "frag", "frag"], 4).Count(number => number == Number("frag")) == 3, "never more of a kind than fit");
        Check.That(Names(Choose(["frag", "smoke"], 3, "frag")) == "flash smoke fire", $"a banned kind is replaced: {Names(Choose(["frag", "smoke"], 3, "frag"))}");
        Check.That(GrenadeSet.Choose([250, m_Weapons.NumberOf("base:rifle_heavy")], 2, m_Weapons, []).All(number => m_Weapons[number].IsGrenade), "nonsense from a client");

        var wishes = new List<string>();
        foreach (string id in new[] { "a", "b", "b", "b", "c" })
        {
            GrenadeSet.Wish(wishes, id, 2);
        }

        Check.That(wishes.SequenceEqual(["c", "b", "b", "a"]), string.Join(" ", wishes));
    }

    [Test]
    public static void EveryModeHasGrenadesExceptTwo()
    {
        string[] without = [.. TestMatch.BaseContent.Modes.Values.Where(mode => !mode.HasGrenades).Select(mode => mode.Id).Order()];
        Check.That(without.SequenceEqual(["base:gungame", "base:prop_hunt", "base:team_gungame"]), string.Join(" ", without));
        foreach ((string mode, double shop, int expected) in new[]
        {
            ("base:deathmatch", 0.0, 3), ("base:team_deathmatch", 0, 3), ("base:range", 0, 3), ("base:king_of_the_hill", 0, 3), ("base:capture_the_flag", 0, 3), ("base:infection", 0, 3), ("base:waves", 0, 3), ("base:duel", 0, 3),
            ("base:king_of_the_hill", 1, 0), ("base:capture_the_flag", 1, 0), ("base:tactical", 0, 0), ("base:gungame", 0, 0), ("base:team_gungame", 0, 0),
        })
        {
            string map = mode == "base:range" ? "base:range" : TestMatch.Defaults.MapId;
            using var match = new TestMatch(TestMatch.Defaults with { ModeId = mode, MapId = map, Rules = new Dictionary<string, double> { ["shop"] = shop } });
            TestPlayer a = match.Join("A");
            match.Join("B");
            match.Run(0.5);
            Check.That(Carried(a) == expected && a.Client.StartGrenades == expected, $"{mode}, shop {shop}: {Carried(a)}, told {a.Client.StartGrenades}");
        }
    }

    [Test]
    public static void ShopsSellThem()
    {
        foreach (string mode in new[] { "base:king_of_the_hill", "base:capture_the_flag", "base:tactical" })
        {
            foreach (int number in new[] { 3, 0 })
            {
                using var match = new TestMatch(TestMatch.Defaults with { ModeId = mode, Grenades = number, Rules = new Dictionary<string, double> { ["shop"] = 1, ["start_money"] = 5000 } });
                TestPlayer a = match.Join("A");
                match.Join("B");
                match.Run(0.5);
                a.Client.Buy("base:grenade_frag");
                a.Client.Buy("base:grenade_smoke");
                match.Run(0.3);
                Check.That(Carried(a) == (number == 0 ? 0 : 2), $"{mode} with the rule {number}: {Carried(a)}");
            }
        }
    }

    [Test]
    public static void WishesAndBansReachTheServer()
    {
        using var match = new TestMatch(TestMatch.Defaults with { Grenades = 2, BannedWeapons = ["base:grenade_frag"] });
        TestPlayer a = match.Join("A");
        match.Run(0.3);
        a.Client.WishGrenades([Number("fire"), Number("frag"), Number("sticky")]);
        match.Run(0.3);
        Check.That(Carried(a) == 2 && Has(a, "fire") && Has(a, "sticky") && !Has(a, "frag"), "the wish counts right after the start");
        a.Buttons = InputButtons.Fire;
        match.Run(0.2);
        a.Buttons = InputButtons.None;
        a.Client.WishGrenades([Number("smoke")]);
        match.Run(0.3);
        Check.That(!Has(a, "smoke"), "not in the middle of a life");
        ((IScriptWorld)match.Server).Players[0].Position = new System.Numerics.Vector3(0, -500, 0);
        match.RunUntil(() => a.Client.Alive && Has(a, "smoke"), 15, "the next life");
    }

    [Test]
    public static void NoneAtAllWithTheRuleAtZero()
    {
        using var match = new TestMatch(TestMatch.Defaults with { Grenades = 0 });
        TestPlayer a = match.Join("A");
        match.Run(0.3);
        Check.That(Carried(a) == 0 && a.Client.BannedWeapons.Contains(Number("frag")), "still there");
        a.Buttons = InputButtons.ThrowGrenade;
        match.Run(0.5);
        Check.That(a.Client.State.ActiveSlot == 1 && match.Log.Count == 0, "the key does nothing");
    }

    [Test]
    public static void OneKeyThrowsAndGoesBack()
    {
        PlayerState state = Armed();
        foreach (byte held in new byte[] { 1, 2, 3 })
        {
            state = Armed();
            Run(ref state, 0.5f, slot: held);
            // The key stays down, that must not throw twice.
            List<Shot> shots = Run(ref state, 2, InputButtons.ThrowGrenade);
            Check.That(shots.Count == 1 && Name(shots[0].Weapon) == "frag" && state.ActiveSlot == held && state.QuickThrow == QuickThrow.None, $"from slot {held}: {shots.Count}, now {state.ActiveSlot}");
        }

        // The kind selected last, as long as there is some of it.
        state = Armed();
        Run(ref state, 0.5f, slot: 5);
        Run(ref state, 0.5f, slot: 1);
        string thrown = "";
        for (int i = 0; i < 5; i++)
        {
            thrown += string.Join("", Run(ref state, 0.05f, InputButtons.ThrowGrenade).Concat(Run(ref state, 1.5f)).Select(shot => Name(shot.Weapon) + " "));
        }

        Check.That(thrown == "flash flash frag smoke " && state.ActiveSlot == 1 && WeaponHandling.GrenadeToThrow(state) == 0, thrown);
        Check.That(state.Grenade1.IsEmpty && state.Grenade2.IsEmpty && state.Grenade3.IsEmpty, "empty pockets stay");
    }

    [Test]
    public static void OneKeyRespectsEverythingElse()
    {
        PlayerState state = Armed();
        // Already in the hand: it flies at once, and the weapon from before comes back.
        Run(ref state, 0.5f, slot: 2);
        Run(ref state, 0.5f, slot: 6);
        Check.That(Run(ref state, 0.05f, InputButtons.ThrowGrenade).Count == 1 && Run(ref state, 1).Count == 0 && state.ActiveSlot == 2, "from the hand");

        // Another weapon stops it.
        state = Armed();
        Run(ref state, 0.1f, InputButtons.ThrowGrenade);
        Check.That(Run(ref state, 1, slot: 2).Count == 0 && state.ActiveSlot == 2 && state.Grenade1.Magazine == 1, "not stopped");

        // Nobody throws while standing still by order of the mode.
        state = Armed();
        state.Frozen = true;
        Check.That(Run(ref state, 1, InputButtons.ThrowGrenade).Count == 0 && state.ActiveSlot == 1, "frozen");

        // The trigger of the rifle does not fire while the hands are busy.
        state = Armed();
        List<Shot> both = Run(ref state, 0.6f, InputButtons.ThrowGrenade | InputButtons.Fire);
        Check.That(both.Count == 1 && m_Weapons[both[0].Weapon].IsGrenade, $"{both.Count} shots");

        // Beside a shield it works like everything else for one hand.
        state = Armed("base:shield");
        byte before = state.ActiveSlot;
        Check.That(Run(ref state, 2, InputButtons.ThrowGrenade).Count == 1 && state.ActiveSlot == before, "beside the shield");
    }

    [Test]
    public static void ServerAndPredictionAgreeAboutTheThrow()
    {
        using var match = new TestMatch(TestMatch.Defaults);
        TestPlayer a = match.Join("A");
        match.Run(0.5);
        a.Slot = 5;
        match.Run(0.5);
        a.Slot = 1;
        match.Run(0.5);
        a.Slot = 0;
        for (int i = 0; i < 2; i++)
        {
            a.Buttons = InputButtons.ThrowGrenade;
            match.Run(0.05);
            a.Buttons = InputButtons.None;
            bool flies = false;
            match.RunUntil(() => (flies |= a.Client.Entities.Count > 0) && a.Client.State is { ActiveSlot: 1, QuickThrow: QuickThrow.None, CooldownTicks: 0 }, 3, "back at the rifle");
            match.Run(0.5);
            // The flash was chosen last, then the first one that is left.
            Check.That(!Has(a, i == 0 ? "flash" : "frag") && Carried(a) == 2 - i, $"throw {i}: {Carried(a)} left");
        }

        Check.That(match.Log.Count == 0, string.Join("\n", match.Log));
    }

    [Test]
    public static void ChangedKeysOfPlayersStay()
    {
        static string Of(Dictionary<string, string> chosen, string id) => KeyBindings.Of(chosen, KeyBindings.Find(id)!);
        var chosen = new Dictionary<string, string>();
        KeyBindings.KeepChosen(chosen);
        Check.That(chosen.Count == 0 && Of(chosen, KeyIds.ThrowGrenade) == "G" && Of(chosen, KeyIds.Drop) == "J", "the new standard");

        // As it was stored by the version before: dropping and the last weapon had been swapped, and J was used as well.
        chosen = new Dictionary<string, string> { [KeyIds.Drop] = "Q", [KeyIds.LastWeapon] = "G", [KeyIds.Inspect] = "J" };
        KeyBindings.KeepChosen(chosen);
        Check.That(Of(chosen, KeyIds.Drop) == "Q" && Of(chosen, KeyIds.LastWeapon) == "G" && Of(chosen, KeyIds.Inspect) == "J", "a choice was changed");
        Check.That(KeyBindings.All.All(key => KeyBindings.Rivals(chosen, KeyBindings.All, key).Count == 0), $"two actions at once, throwing is on {Of(chosen, KeyIds.ThrowGrenade)}");
        chosen = new Dictionary<string, string> { [KeyIds.Crouch] = "J" };
        KeyBindings.KeepChosen(chosen);
        Check.That(Of(chosen, KeyIds.Crouch) == "J" && KeyBindings.All.All(key => KeyBindings.Rivals(chosen, KeyBindings.All, key).Count == 0), "J");
    }

    [Test]
    public static void BotsThrowThem()
    {
        using GameServer server = BotTests.Start(new GameSettings { ModeId = "base:deathmatch", MapId = "base:arena", Bots = 10, BotSkill = 2, KillLimit = 0, TimeLimitSeconds = 0 });
        BotTests.Run(server, 120);
        var thrown = server.GetStatistics().Where(entry => entry.Id.StartsWith("base:grenade_", StringComparison.Ordinal) && entry.Id != "base:grenade_launcher" && entry.Shots > 0).ToList();
        Console.WriteLine($"        {string.Join(", ", thrown.Select(entry => $"{entry.Id} {entry.Shots}"))}");
        Check.That(thrown.Sum(entry => entry.Shots) > 5 && thrown.Count > 1, "bots keep their grenades");
    }

    private static PlayerState Armed(string primary = "base:rifle_allround")
    {
        var state = new PlayerState();
        WeaponHandling.Equip(ref state, m_Weapons, m_Weapons.NumberOf(primary), m_Weapons.NumberOf("base:pistol_standard"));
        foreach (string kind in new[] { "frag", "flash", "flash", "smoke" })
        {
            WeaponHandling.Give(ref state, m_Weapons, Number(kind));
        }

        return state;
    }

    private static List<Shot> Run(ref PlayerState state, float seconds, InputButtons buttons = InputButtons.None, byte slot = 0)
    {
        var shots = new List<Shot>();
        for (float time = 0; time < seconds; time += Tick)
        {
            if (WeaponHandling.Step(ref state, new PlayerInput(1, buttons, 0, 0, 0, slot), m_Weapons, new MovementSettings(), 60) is Shot shot)
            {
                shots.Add(shot);
            }
        }

        return shots;
    }

    private static IReadOnlyList<byte> Choose(string[] wishes, int count, params string[] banned) => GrenadeSet.Choose(wishes.Select(Number), count, m_Weapons, [.. banned.Select(Number)]);

    private static byte Number(string kind) => m_Weapons.NumberOf($"base:grenade_{kind}");

    private static string Name(byte number) => m_Weapons[number].Id["base:grenade_".Length..];

    private static string Names(IEnumerable<byte> numbers) => string.Join(" ", numbers.Select(Name));

    private static IEnumerable<WeaponSlot> Pockets(TestPlayer player) =>
        Enumerable.Range(WeaponHandling.FirstGrenadeSlot, 4).Select(slot => player.Client.State.SlotAt(slot)).Where(content => !content.IsEmpty);

    private static int Carried(TestPlayer player) => Pockets(player).Sum(content => content.Magazine);

    private static bool Has(TestPlayer player, string kind) => Pockets(player).Any(content => content.Weapon == Number(kind) && content.Magazine > 0);
}
