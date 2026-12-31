using System;
using System.IO;
using System.Linq;
using SubnetZero.Core;
using SubnetZero.ModApi;
using SubnetZero.Net;

namespace SubnetZero.Tests;

/// <summary>The examples are the first thing modders copy, so they have to work.</summary>
internal static class ExampleModTests
{
    private static readonly string m_Folder = Path.Combine(TestMatch.ModsFolder, "examples");

    [Test]
    public static void AllExamplesWorkTogether()
    {
        ModContent content = Load(Directory.GetDirectories(m_Folder).Select(folder => Path.GetFileName(folder)).ToArray());
        Check.That(content.Conflicts.Count == 0, string.Join(", ", content.Conflicts));
        Check.That(content.Weapons.All.Any(weapon => weapon.Id == "example_weapon:hummingbird"), "weapon");
        Check.That(content.Characters.Count(character => !character.Reserved) == 3 && content.Skins.Count == 3, "characters and skins");
        foreach ((string mod, ModFile file) in content.TransferableFiles())
        {
            string? problem = ModFileRules.CheckContent(file.Path, content.Locate($"{mod}:{file.Path}"));
            Check.That(problem is null, $"{mod}/{file.Path}: {problem}");
        }

        foreach (string key in content.Mods.Select(mod => mod.NameKey).Concat(content.Weapons.All.Select(weapon => weapon.NameKey))
            .Concat(content.Maps.Values.Select(map => map.NameKey)).Concat(content.Modes.Values.Select(mode => mode.NameKey))
            .Concat(content.Characters.Select(character => character.NameKey)).Concat(content.Skins.Select(skin => skin.NameKey)))
        {
            Check.That(content.HasText("de", key) && content.HasText("en", key), $"missing text: {key}");
        }

        GameMap depot = content.Maps["example_map:depot"];
        Check.That(depot.Spawns.Count >= 32, "enough spawns");
        Check.That(depot.Spawns.All(spawn => depot.IsFree(PlayerState.BoundsAt(spawn.Position, PlayerState.StandingHeight))), "all spawns are free");
    }

    [Test]
    public static void DoubleJumpReachesHigher()
    {
        using var match = new TestMatch(content: Load("example_double_jump"));
        TestPlayer a = match.Join("A");
        match.Run(0.3);
        float highest = 0;
        void Jump(double seconds)
        {
            a.Buttons = InputButtons.Jump;
            match.Run(0.1, () => highest = MathF.Max(highest, a.Client.State.Position.Y));
            a.Buttons = InputButtons.None;
            match.Run(seconds, () => highest = MathF.Max(highest, a.Client.State.Position.Y));
        }

        Jump(0.2);
        float single = highest;
        Jump(0.8);
        Check.That(highest > single + 0.5f, $"first jump {single}, second {highest}");
        Check.That(a.Client.LargestCorrection < 0.05f, "the client predicts the second jump");
        Check.That(match.Log.Count == 0, string.Join("\n", match.Log));
    }

    [Test]
    public static void GrapplePullsThePlayer()
    {
        using var match = new TestMatch(content: Load("example_grapple"));
        TestPlayer a = match.Join("A");
        match.Run(0.3);
        // Always the same place, looking at the near outer wall.
        IScriptWorld world = match.Server;
        world.Players[0].Position = new System.Numerics.Vector3(-8, 0.001f, 0);
        a.Yaw = MathF.PI / 2;
        a.Pitch = 0.2f;
        match.Run(0.2);
        System.Numerics.Vector3 start = a.Client.State.Position;
        a.Press("example_grapple:hook");
        match.Run(0.5);
        a.Client.HeldActions = 0;
        float way = System.Numerics.Vector3.Distance(start, a.Client.State.Position);
        Check.That(way > 3 && a.Client.State.Position.Y > 0.2f, $"moved {way} m, height {a.Client.State.Position.Y}");
        match.RunUntil(() => a.Client.State.OnGround, 4, "falls down after letting go");
        Check.That(match.Log.Count == 0, string.Join("\n", match.Log));
    }

    [Test]
    public static void TheOwnModeGivesPointsForCarrying()
    {
        ModContent content = Load("example_mode");
        using var match = new TestMatch(TestMatch.Defaults with { ModeId = "example_mode:hot_crate", MapId = "base:arena" }, content);
        TestPlayer a = match.Join("A");
        match.RunUntil(() => a.Client.Entities.Count == 1, 1, "the crate is there");
        // In the arena the crate lands on the platform in the middle, so the player is simply put next to it.
        IScriptWorld world = match.Server;
        match.Run(1.5);
        world.Players[0].Position = a.Client.Entities.Single().Position + new System.Numerics.Vector3(0, 0.6f, 0);
        match.RunUntil(() => a.Client.Entities.Count == 0, 1, "the crate is picked up");
        match.RunUntil(() => a.Client.Roster.Any(entry => entry.Kills >= 2), 4, "points while carrying");
        Check.That(match.Log.Count == 0, string.Join("\n", match.Log));
    }

    private static ModContent Load(params string[] mods) => ModContent.LoadFolders([TestMatch.ModsFolder, m_Folder], mods);
}
