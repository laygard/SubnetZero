using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using SubnetZero.Core;
using SubnetZero.ModApi;
using SubnetZero.Net;

namespace SubnetZero.Tests;

/// <summary>Rules, presets, changing maps and votes.</summary>
internal static class RuleTests
{
    [Test]
    public static void TheMenuOnlyOffersMapsOnWhichAModeWorks()
    {
        ModContent content = TestMatch.BaseContent;
        foreach (GameModeInfo mode in content.Modes.Values)
        {
            Check.That(content.Maps.Values.Any(mode.IsPlayableOn), $"{mode.Id}: no map for it");
            Check.That(mode.BestMap is null || content.Maps.ContainsKey(mode.BestMap), $"{mode.Id}: its best map does not exist");
            Check.That(mode.MainSettings.Count <= 4, $"{mode.Id}: too many settings on the last page");
        }

        GameModeInfo tactical = content.Modes["base:tactical"];
        Check.That(tactical.IsPlayableOn(content.Maps["base:wadi"]) && !tactical.IsPlayableOn(content.Maps["base:arena"]), "tactical needs A and B");
        Check.That(content.Modes["base:capture_the_flag"].IsPlayableOn(content.Maps["base:arena"]), "flags find their own places");
        Check.That(tactical.MainSettings.Any(setting => setting.Id == "round_time") && tactical.MainSettings.Count < tactical.Settings.Count, "only the most important ones");
    }

    [Test]
    public static void TheMenuOnlyOffersRulesThatMatterOnTheMap()
    {
        IReadOnlyDictionary<string, GameMap> maps = TestMatch.BaseContent.Maps;
        string On(string rule) => string.Join(' ', maps.Values.Where(map => CommonRules.MattersOn(rule, map)).Select(map => map.Id["base:".Length..]).Order());
        Check.That(On("water") == "pegelturm" && On("water_speed") == "pegelturm" && On("air_time") == "pegelturm", $"rising water: {On("water")}");
        Check.That(On("permanent_alarm") == "uboot", $"alarm: {On("permanent_alarm")}");
        Check.That(On("animals") == "fischerdorf", $"animals: {On("animals")}");
        Check.That(!CommonRules.MattersOn("weather", maps["base:uboot"]) && !CommonRules.MattersOn("weather", maps["base:flugzeughalle"]) && CommonRules.MattersOn("weather", maps["base:borgo"]), $"weather: {On("weather")}");
        Check.That(!CommonRules.MattersOn("time_of_day", maps["base:uboot"]) && On("time_of_day").Split(' ').Length == maps.Count - 1, $"day and night: {On("time_of_day")}");
        Check.That(!CommonRules.MattersOn("breakable_walls", maps["base:range"]) && CommonRules.MattersOn("breakable_walls", maps["base:arena"]), $"walls: {On("breakable_walls")}");
        Check.That(On("gravity").Split(' ').Length == maps.Count, "gravity is everywhere");
    }

    [Test]
    public static void EveryRuleStaysInsideItsLimits()
    {
        foreach (SettingInfo rule in CommonRules.All)
        {
            Check.That(rule.Min <= rule.Default && rule.Default <= rule.Max, rule.Id);
            GameSettings standard = CommonRules.Apply(new GameSettings(), new Dictionary<string, double> { [rule.Id] = rule.Default });
            Check.That(standard.Movement == new GameSettings().Movement && standard.MaxHealth == 100 && standard.RespawnSeconds == new GameSettings().RespawnSeconds, $"{rule.Id}: the default changes nothing");
            GameSettings extreme = CommonRules.Apply(new GameSettings(), new Dictionary<string, double> { [rule.Id] = 1e9 });
            GameSettings highest = CommonRules.Apply(new GameSettings(), new Dictionary<string, double> { [rule.Id] = rule.Max });
            Check.That(extreme.ToString() == highest.ToString(), $"{rule.Id}: limited");
        }

        GameSettings damaged = CommonRules.Apply(new GameSettings(), new Dictionary<string, double> { ["max_health"] = double.NaN, ["unknown"] = 5 });
        Check.That(damaged.MaxHealth == 100, "damaged values are ignored");
    }

    [Test]
    public static void AllSettingsWorkFromAFile()
    {
        const string json = """
            {
              "serverName": "File", "modeId": "base:tactical", "mapId": "base:power_plant", "bots": 5, "botsFillUp": false, "botSkill": 2,
              "rules": { "win_rounds": 3, "max_health": 150 }, "bannedWeapons": ["base:sniper_heavy"],
              "mapRotation": ["base:power_plant", "base:arena"], "randomMapOrder": true
            }
            """;
        GameSettings settings = JsonSerializer.Deserialize<GameSettings>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
        using var server = new GameServer(settings, TestMatch.BaseContent, new FakeSocket()) { BotsWithoutPlayers = true };
        for (int i = 0; i < 64 * 7; i++)
        {
            server.Step();
        }

        IScriptWorld world = server;
        Check.That(server.BotCount == 5 && server.Settings.MaxHealth == 150 && world.Settings["win_rounds"] == 3 && world.Settings["buy_time"] == 15, "rules");
        Check.That(server.Settings is { BotSkill: 2, RandomMapOrder: true, MapRotation.Count: 2, BannedWeapons.Count: 1 }, "lists");
    }

    [Test]
    public static void PresetsOnlyNameExistingRulesAndWeapons()
    {
        ModContent content = TestMatch.BaseContent;
        Check.That(content.Presets.Count >= 4, "standard, short, rich and pistols");
        foreach (PresetInfo preset in content.Presets)
        {
            IEnumerable<SettingInfo> known = CommonRules.All.Concat(preset.Mode is null ? [] : content.Modes[preset.Mode].Settings);
            foreach ((string id, double value) in preset.Rules)
            {
                Check.That(known.Any(rule => rule.Id == id && value >= rule.Min && value <= rule.Max), $"{preset.Id}: {id} = {value}");
            }

            Check.That(preset.BannedWeapons.All(id => content.Weapons.All.Any(weapon => weapon.Id == id)), $"{preset.Id}: unknown weapon");
        }
    }

    [Test]
    public static void BannedWeaponsCannotBeUsed()
    {
        PresetInfo pistols = TestMatch.BaseContent.Presets.Single(preset => preset.Id == "base:pistols");
        using var match = new TestMatch(TestMatch.Defaults with { BannedWeapons = pistols.BannedWeapons });
        TestPlayer a = match.Join("A");
        a.Client.WantedPrimary = a.Client.Weapons.NumberOf("base:rifle_heavy");
        match.Run(0.4);
        Check.That(a.Client.State.Primary.IsEmpty && a.Client.State.ActiveSlot == 2, "no rifle, pistol in the hands");
        Check.That(a.Client.BannedWeapons.Count(number => !a.Client.Weapons[number].Reserved) == pistols.BannedWeapons.Count, "the client knows what is not allowed");
    }

    [Test]
    public static void RulesChangeBetweenTwoRounds()
    {
        using var match = new TestMatch(TestMatch.Defaults with { KillLimit = 1, ResultSeconds = 1 });
        TestPlayer a = match.Join("A");
        TestPlayer b = match.Join("B");
        match.Server.ChangeSettings(TestMatch.Defaults with { KillLimit = 5, Rules = new Dictionary<string, double> { ["max_health"] = 250, ["speed"] = 200 } });
        match.Run(0.5);
        Check.That(a.Client.Health == 100, "not in the middle of a match");
        IScriptWorld world = match.Server;
        world.Players[1].Hurt(1000, world.Players[0]);
        match.RunUntil(() => a.Client.Match.Phase == MatchPhase.Result, 1, "result");
        match.RunUntil(() => a.Client.Health == 250, 4, "new health in the next match");
        Check.That(a.Client.Session.MaxHealth == 250 && a.Client.Match.Goal == 5 && a.Client.Session.Movement.RunSpeed == 11, "the client knows the new rules");
        a.Buttons = InputButtons.Forward;
        match.Run(0.6);
        Check.That(a.Client.LargestCorrection < 0.1f, $"and predicts the higher speed correctly, {a.Client.LargestCorrection}");
        Check.That(b.Client.Status == ClientStatus.Connected, "nobody has to join again");
    }

    [Test]
    public static void TheHostDecidesHowLongReloadingTakes()
    {
        Check.That(new GameSettings().ReloadTime == 90 && CommonRules.All.First(rule => rule.Id == "reload_time").Default == 90, "a little shorter than the weapons say");
        foreach (int percent in new[] { 90, 50, 200 })
        {
            using var match = new TestMatch(TestMatch.Defaults with { Rules = new Dictionary<string, double> { ["reload_time"] = percent } });
            TestPlayer a = match.Join("A");
            match.RunUntil(() => a.Client.Alive, 3, "alive");
            Check.That(a.Client.Session.Movement.ReloadTime == percent / 100f, $"the client knows it, got {a.Client.Session.Movement.ReloadTime}");
            Check.That(match.Server.Describe().Match!.Changed.Any(entry => entry.Id == "reload_time") == (percent != 90), "whoever joins is told if it differs");
            a.Buttons = InputButtons.Fire;
            match.RunUntil(() => a.Client.State.Active.Magazine < a.Client.ActiveWeapon.Magazine, 2, "a shot");
            a.Buttons = InputButtons.None;
            match.Run(1);
            int whole = a.Client.ActiveWeapon.Magazine;
            a.Buttons = InputButtons.Reload;
            match.RunUntil(() => a.Client.State.ReloadTicks > 0, 1, "reloading");
            a.Buttons = InputButtons.None;
            int expected = (int)MathF.Ceiling(a.Client.ActiveWeapon.ReloadSeconds * (percent / 100f) * a.Client.Session.TickRate);
            Check.That(Math.Abs(a.Client.State.ReloadTicks - expected) <= 2, $"{percent} %: {a.Client.State.ReloadTicks} of {expected} ticks");
            match.Run((expected / (double)a.Client.Session.TickRate) + 0.3);
            Check.That(a.Client.State.Active.Magazine == whole && a.Client.State.ReloadTicks == 0, $"{percent} %: full again on both sides, {a.Client.State.Active}");
        }
    }

    [Test]
    public static void MapsFollowOneAfterTheOther()
    {
        using var match = new TestMatch(TestMatch.Defaults with { KillLimit = 1, ResultSeconds = 1, MapRotation = ["base:testhall", "base:arena"], Bots = 3 });
        TestPlayer a = match.Join("A");
        match.RunUntil(() => a.Client.Roster.Count == 3, 4, "bots");
        IScriptWorld world = match.Server;
        foreach (string map in new[] { "base:arena", "base:testhall" })
        {
            world.Players[1].Hurt(1000, world.Players[0]);
            match.RunUntil(() => a.Client.Map.Id == map, 4, $"change to {map}");
            match.RunUntil(() => a.Client.Alive, 3, "everybody starts again");
            match.Run(1);
            Check.That(a.Client.Map.IsFree(a.Client.State.Bounds), "standing in a free place of the new map");
            Check.That(a.Client.Session.MapId == map && match.Server.BotCount == 2, "still the same game");
        }

        Check.That(match.Log.Count == 0, string.Join("\n", match.Log));
    }

    [Test]
    public static void LongFallsHurt()
    {
        using var match = new TestMatch();
        TestPlayer a = match.Join("A");
        IScriptWorld world = match.Server;
        world.Players[0].Position = new Vector3(-13, 2.5f, 0);
        match.Run(1);
        Check.That(a.Client.Health == 100, "a jump from a container is harmless");
        world.Players[0].Position = new Vector3(-13, 9, 0);
        match.Run(1.6);
        Check.That(a.Client.Health is > 10 and < 80, $"nine meters are not, {a.Client.Health} left");
    }

    [Test]
    public static void VotesNeedMoreThanHalf()
    {
        using var match = new TestMatch();
        TestPlayer a = match.Join("A");
        TestPlayer b = match.Join("B");
        TestPlayer c = match.Join("C");
        match.RunUntil(() => a.Client.Actions.Any(action => action.Id == "base:vote"), 1, "the key is known");
        int index = a.Client.Actions.ToList().FindIndex(action => action.Id == "base:vote");
        Choose(match, a, () => a.Client.HeldActions = (ushort)(1 << index), item: 3);
        Choose(match, a, () => a.Client.HeldActions = 0, item: 2);
        // One yes from the player who asks. The second one decides.
        MenuMessage question = WaitForMenu(match, b);
        Check.That(question.Title == "vote.ask_kick|A|C", question.Title);
        Check.That(c.Client.Status == ClientStatus.Connected, "not yet");
        b.Client.SelectMenuItem(question.Number, 1);
        match.RunUntil(() => c.Client.Status == ClientStatus.Disconnected, 2, "kicked");
        Check.That(c.Client.Reason == DisconnectReason.Kicked && b.Client.Status == ClientStatus.Connected, "with the right reason");
        Check.That(match.Log.Count == 0, string.Join("\n", match.Log));
    }

    private static void Choose(TestMatch match, TestPlayer player, System.Action before, int item)
    {
        before();
        player.Client.SelectMenuItem(WaitForMenu(match, player).Number, item);
    }

    private static MenuMessage WaitForMenu(TestMatch match, TestPlayer player)
    {
        MenuMessage? menu = null;
        match.RunUntil(() =>
        {
            while (menu is null && player.Client.TryGetMessage(out ServerMessage? message))
            {
                menu = message as MenuMessage;
            }

            return menu is not null;
        }, 2, "menu");
        return menu!;
    }
}
