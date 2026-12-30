using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using SubnetZero.Core;
using SubnetZero.ModApi;
using SubnetZero.Net;

namespace SubnetZero.Tests;

/// <summary>Which figure everybody sees: by side, by choice, or the same one for all.</summary>
internal static class FigureTests
{
    private const string Raider = "base:raider";
    private const string Operator = "base:operator";

    [Test]
    public static void FiguresFollowTheSideInsteadOfTheChoice()
    {
        using var match = new TestMatch(TestMatch.Defaults with { ModeId = "base:team_deathmatch" });
        TestPlayer blue = match.Join("Blue");
        TestPlayer red = match.Join("Red");
        Check.That(blue.Client.Team == 1 && red.Client.Team == 2, "one player in each team");
        blue.Client.SendCosmetics(Wish(match, Raider));
        red.Client.SendCosmetics(Wish(match, Operator));
        match.RunUntil(() => Seen(blue, red) == Raider, 2, "red attacks");
        match.Run(0.3);
        foreach (TestPlayer viewer in (TestPlayer[])[blue, red])
        {
            Check.That(Seen(viewer, blue) == Operator && Seen(viewer, red) == Raider, $"{Seen(viewer, blue)}, {Seen(viewer, red)}");
        }

        // Somebody who comes later gets the same picture.
        TestPlayer late = match.Join("Late");
        match.Run(0.2);
        Check.That(Seen(late, blue) == Operator && Seen(late, red) == Raider, "late player");
        ((IScriptWorld)match.Server).SetAttackers(1);
        match.RunUntil(() => Seen(late, blue) == Raider && Seen(late, red) == Operator, 2, "the sides change");
    }

    [Test]
    public static void WithoutTeamsTheChoiceCounts()
    {
        using var match = new TestMatch();
        TestPlayer a = match.Join("A");
        TestPlayer b = match.Join("B");
        a.Client.SendCosmetics(Wish(match, Raider));
        match.RunUntil(() => Seen(b, a) == Raider, 2, "the chosen figure");
        Check.That(Seen(b, b) == Operator, "the standard is the first one");
    }

    [Test]
    public static void FiguresWithoutASideFitBothTeams()
    {
        using var mods = new TestMods();
        mods.Add("guests", ("characters/guest.json", """{ "id": "guests:guest", "nameKey": "guest", "model": "base:assets/characters/operator.glb" }"""),
            ("characters/thief.json", """{ "id": "guests:thief", "nameKey": "thief", "side": "attackers", "model": "base:assets/characters/operator.glb" }"""));
        using var match = new TestMatch(TestMatch.Defaults with { ModeId = "base:team_deathmatch" }, mods.Load("guests"));
        TestPlayer blue = match.Join("Blue");
        TestPlayer red = match.Join("Red");
        blue.Client.SendCosmetics(Wish(match, "guests:guest"));
        red.Client.SendCosmetics(Wish(match, "guests:thief"));
        match.RunUntil(() => Seen(red, blue) == "guests:guest" && Seen(blue, red) == "guests:thief", 2, "figures of a mod");
        ((IScriptWorld)match.Server).SetAttackers(1);
        match.RunUntil(() => Seen(blue, red) == Operator, 2, "a figure of the attackers does not defend");
        Check.That(Seen(red, blue) == "guests:guest", "without a side nothing changes");
    }

    [Test]
    public static void NobodyCanBeToldApartWhereRolesAreSecret()
    {
        foreach (string mode in (string[])["base:ttt", "base:prop_hunt"])
        {
            using var match = new TestMatch(TestMatch.Defaults with { ModeId = mode });
            TestPlayer a = match.Join("A", waits: true);
            TestPlayer b = match.Join("B", waits: true);
            a.Client.SendCosmetics(Wish(match, Operator));
            b.Client.SendCosmetics(Wish(match, Raider));
            match.Run(0.5);
            Check.That(Seen(a, a) == Raider && Seen(a, b) == Raider && Seen(b, a) == Raider && Seen(b, b) == Raider, mode);
        }
    }

    [Test]
    public static void MistakesInFiguresAreExplained()
    {
        using var mods = new TestMods();
        mods.Add("wrong", ("characters/x.json", """{ "id": "wrong:x", "nameKey": "x", "side": "left", "model": "base:assets/characters/operator.glb" }"""));
        ModException? error = null;
        try
        {
            mods.Load("wrong");
        }
        catch (ModException exception)
        {
            error = exception;
        }

        Check.That(error?.Message.Contains("'left'") == true, error?.Message ?? "no message");
    }

    [Test]
    public static void TheTacticalModeNamesTheAttackers()
    {
        var world = new FakeWorld("base:tactical", new Dictionary<string, double> { ["half_rounds"] = 1 });
        world.Join("A", 1);
        world.Join("B", 2);
        world.RunUntilPhase("buy", 5);
        Check.That(world.Attackers == 1, "team 1 begins");
        world.RunUntilPhase("round_end");
        world.RunUntilPhase("buy");
        Check.That(world.Attackers == 2, "after half time the other team attacks");
    }

    [Test]
    public static void ATeamConsistsOfDifferentPeople()
    {
        foreach ((string id, int people) in ((string, int)[])[(Operator, 5), (Raider, 4)])
        {
            CharacterInfo character = TestMatch.BaseContent.Characters.Single(entry => entry.Id == id);
            CharacterLook[] looks = [.. Enumerable.Range(7, people).Select(number => character.LookOf((ushort)number))];
            Check.That(looks.Select(look => look.Model).Distinct().Count() == people, $"{id}: {people} people in a row are all different");
            Check.That(looks.All(look => look.Arms is not null), $"{id}: everybody has arms");
            Check.That(character.LookOf(7).Model == character.LookOf((ushort)(7 + people)).Model, $"{id}: the number alone decides");
        }
    }

    /// <summary>A missing file would only be noticed as a gray figure.</summary>
    [Test]
    public static void ThePicturesTheModelsShareExist()
    {
        ModContent content = TestMatch.BaseContent;
        int found = 0;
        foreach (string model in content.Characters.SelectMany(character => character.Looks.Select(look => look.Model).Append(character.Model)).Distinct())
        {
            byte[] data = File.ReadAllBytes(content.Locate(model));
            using JsonDocument scene = JsonDocument.Parse(data.AsMemory(20, BitConverter.ToInt32(data, 12)));
            foreach (string name in scene.RootElement.GetProperty("images").EnumerateArray().Select(image => image.GetProperty("name").GetString()!).Where(name => name.Contains(':')))
            {
                Check.That(content.Exists(name), $"{model}: {name}");
                found++;
            }
        }

        Check.That(found > 0, "the figures share pictures");
    }

    private static Cosmetics Wish(TestMatch match, string id) => new((byte)match.Server.Content.Characters.ToList().FindIndex(character => character.Id == id), []);

    private static string Seen(TestPlayer viewer, TestPlayer player) =>
        viewer.Client.Content.Characters[viewer.Client.GetCosmetics(player.Client.Session.PlayerId).Character].Id;
}
