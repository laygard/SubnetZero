using System;
using System.Collections.Generic;
using System.Numerics;
using SubnetZero.Core;
using SubnetZero.ModApi;
using SubnetZero.Net;

namespace SubnetZero.Tests;

/// <summary>The red alarm of the submarine: buttons on the walls, everybody hears the same, also who comes later.</summary>
internal static class AlarmTests
{
    [Test]
    public static void EveryButtonSwitchesTheAlarmForAll()
    {
        using var match = new TestMatch(TestMatch.Defaults with { MapId = "base:uboot" });
        TestPlayer a = match.Join("A"), b = match.Join("B");
        IScriptWorld world = match.Server;
        GameMap map = TestMatch.BaseContent.Maps["base:uboot"];
        var grid = new NavGrid(map);
        Check.That(map.AlarmButtons.Count >= 6 && !a.Client.Alarm, $"{map.AlarmButtons.Count} buttons, and quiet at first");
        bool on = false;
        foreach (Vector3 button in map.AlarmButtons)
        {
            // From the floor in front of it, as a player would.
            Vector3 place = grid.NearestPlace(button - new Vector3(0, 1.3f, 0)) ?? throw new InvalidOperationException($"nobody reaches the button at {button}");
            world.Players[0].Position = place + new Vector3(0, 0.01f, 0);
            Vector3 way = button - (place + new Vector3(0, a.Client.State.EyePosition.Y - a.Client.State.Position.Y, 0));
            (a.Yaw, a.Pitch) = (MathF.Atan2(-way.X, -way.Z), MathF.Asin(way.Y / way.Length()));
            match.Run(0.5);
            a.Buttons = InputButtons.Use;
            match.Run(0.2);
            a.Buttons = InputButtons.None;
            on = !on;
            match.RunUntil(() => a.Client.Alarm == on && b.Client.Alarm == on, 2, $"the button at {button} from {place} switches it {(on ? "on" : "off")} for both");
        }

        if (!on)
        {
            match.Run(0.5);
            a.Buttons = InputButtons.Use;
            match.Run(0.3);
            a.Buttons = InputButtons.None;
        }

        TestPlayer late = match.Join("C");
        match.RunUntil(() => late.Client.Alarm, 2, "who comes later hears it as well");

        // Away from every button nothing happens.
        (a.Yaw, a.Pitch) = (a.Yaw + MathF.PI, 0);
        match.Run(0.3);
        a.Buttons = InputButtons.Use;
        match.Run(0.5);
        Check.That(match.Server.Alarm, "one has to look at the button");
    }

    [Test]
    public static void ThePermanentAlarmNeverEnds()
    {
        using var match = new TestMatch(TestMatch.Defaults with { MapId = "base:uboot", Rules = new Dictionary<string, double> { ["permanent_alarm"] = 1 } });
        TestPlayer a = match.Join("A");
        match.RunUntil(() => a.Client.Alarm && a.Client.AlarmAlways, 2, "it runs from the start");
        GameMap map = TestMatch.BaseContent.Maps["base:uboot"];
        Vector3 button = map.AlarmButtons[0];
        Vector3 place = new NavGrid(map).NearestPlace(button - new Vector3(0, 1.3f, 0))!.Value;
        ((IScriptWorld)match.Server).Players[0].Position = place + new Vector3(0, 0.01f, 0);
        Vector3 way = button - (place + new Vector3(0, a.Client.State.EyePosition.Y - a.Client.State.Position.Y, 0));
        (a.Yaw, a.Pitch) = (MathF.Atan2(-way.X, -way.Z), MathF.Asin(way.Y / way.Length()));
        match.Run(0.5);
        a.Buttons = InputButtons.Use;
        match.Run(1);
        Check.That(match.Server.Alarm && a.Client.Alarm, "no button stops it");
        TestPlayer late = match.Join("B");
        match.RunUntil(() => late.Client.Alarm && late.Client.AlarmAlways, 2, "who comes later sees the same");
    }

    [Test]
    public static void OtherMapsHaveNoPermanentAlarm()
    {
        using var match = new TestMatch(TestMatch.Defaults with { Rules = new Dictionary<string, double> { ["permanent_alarm"] = 1 } });
        TestPlayer a = match.Join("A");
        match.Run(0.5);
        Check.That(!a.Client.Alarm && !match.Server.Alarm, "nothing to see on a map without red lamps");
    }
}
