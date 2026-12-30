using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Numerics;
using System.Threading;
using SubnetZero.Core;
using SubnetZero.ModApi;
using SubnetZero.Net;

namespace SubnetZero.Tests;

/// <summary>Scripts and transferred mods with a real server and real clients.</summary>
internal static class ModNetTests
{
    [Test]
    public static void ScriptsControlPlayers()
    {
        ModContent content = TestMods.Script("""
            game.on("PlayerJoin", function(event)
                event.player:notice("hello " .. event.player:name())
                event.player:hud("line", "one")
            end)
            game.on("PlayerSpawn", function(event)
                event.player:set_position({ x = 0, y = 5, z = 0 })
                event.player:set_health(42)
                event.player:give("base:sniper_heavy")
                event.player:set_movement({ gravity = 0, speed = 2 })
            end)
            """);
        using var match = new TestMatch(content: content);
        TestPlayer a = match.Join("Anna");
        match.Run(0.5);
        Check.That(a.Client.Health == 42, $"health {a.Client.Health}");
        Check.Near(a.Client.State.Position.Y, 5, 0.01f, "height without gravity");
        Check.That(content.Weapons[a.Client.State.Active.Weapon].Id == "base:sniper_heavy", "weapon");
        List<ServerMessage> messages = Messages(a);
        Check.That(messages.Contains(new NoticeMessage("hello Anna")), "notice");
        Check.That(messages.Contains(new HudMessage("test:line", "one")), "text on the screen");
        a.Buttons = InputButtons.Forward;
        match.Run(1);
        Check.That(a.Client.LargestCorrection < 0.05f, $"prediction knows about the changes, correction {a.Client.LargestCorrection}");
        Check.That(match.Log.Count == 0, string.Join("\n", match.Log));
    }

    [Test]
    public static void ScriptsChangeAndCancelDamage()
    {
        ModContent content = TestMods.Script("""
            game.on("PlayerDamage", function(event)
                if event.damage == 10 then event.cancel = true else event.damage = event.damage * 2 end
            end)
            game.on("PlayerSpawn", function(event)
                local player = event.player
                game.after(0.3, function() player:hurt(10) end)
                game.after(0.5, function() player:hurt(20) end)
            end)
            """);
        using var match = new TestMatch(content: content);
        TestPlayer a = match.Join("A");
        match.Run(1);
        Check.That(a.Client.Health == 60, $"100 - 2 * 20, got {a.Client.Health}");
    }

    [Test]
    public static void ActionsMenusAndEntitiesReachThePlayer()
    {
        ModContent content = TestMods.Script("""
            local action = game.action("use", "action.use", "F")
            game.on("ActionPressed", function(event)
                if event.action ~= action then return end
                event.player:menu("Choose", { "first", "second" }, function(item)
                    event.player:notice("chosen " .. item)
                    local box = game.spawn({ position = { x = -13, y = 3, z = 0 }, size = { x = 1, y = 1, z = 1 }, gravity = 1, lifetime = 2 })
                    game.on("EntityTouched", function(touch)
                        if touch.entity.id == box.id and not touch.player then event.player:notice("landed") end
                    end)
                end)
            end)
            """);
        using var match = new TestMatch(content: content);
        TestPlayer a = match.Join("A");
        match.RunUntil(() => a.Client.Actions.Any(action => action.Id == "test:use"), 1, "the action is known");
        Check.That(a.Client.Actions.Contains(new ModAction("test:use", "action.use", "F")), "action");
        a.Press("test:use");
        MenuMessage? menu = null;
        match.RunUntil(() => (menu ??= Messages(a).OfType<MenuMessage>().FirstOrDefault()) is not null, 1, "menu opens");
        Check.That(menu!.Title == "Choose" && menu.Items.SequenceEqual(["first", "second"]), "menu content");
        a.Client.SelectMenuItem(menu.Number, 9);
        a.Client.SelectMenuItem(menu.Number, 2);
        var seen = new List<ServerMessage>();
        match.RunUntil(() =>
        {
            seen.AddRange(Messages(a));
            return seen.Contains(new NoticeMessage("landed"));
        }, 2, "the box lands");
        Check.That(seen.Contains(new NoticeMessage("chosen 2")), "the choice arrives once and correctly");
        match.Run(0.1);
        Check.Near(a.Client.Entities.Single().Position.Y, 0.5f, 0.05f, "the box is visible on the ground");
        match.RunUntil(() => a.Client.Entities.Count == 0, 3, "the box disappears after its lifetime");
    }

    /// <summary>Two players reach the same object in the same tick, and one shot reaches two objects of which the first takes both away.</summary>
    [Test]
    public static void ARemovedEntityRaisesNothingMore()
    {
        ModContent content = TestMods.Script("""
            local touches, alarms, pair = 0, 0, {}
            local function crate(x, y)
                return game.spawn({ position = { x = x, y = y, z = 0 }, size = { x = 1, y = 1, z = 1 }, lifetime = 60, senses = 5 })
            end
            local function tell(text)
                for _, player in ipairs(game.players()) do player:notice(text) end
            end
            game.on("EntityTouched", function(event)
                touches = touches + 1
                event.entity:remove()
                game.spawn({ position = { x = 0, y = 30, z = 0 }, lifetime = 60 })
                tell("touches " .. touches .. " " .. event.entity.id)
            end)
            game.on("EntityAlarmed", function(event)
                alarms = alarms + 1
                for _, one in ipairs(pair) do one:remove() end
                game.spawn({ position = { x = 0, y = 30, z = 0 }, lifetime = 60 })
                tell("alarms " .. alarms .. " " .. event.entity.id)
            end)
            game.after(1, function()
                for _, player in ipairs(game.players()) do
                    player:set_movement({ gravity = 0 })
                    player:set_position({ x = 0, y = 5, z = 0 })
                end
                crate(0, 6)
            end)
            game.after(1.5, function()
                pair = { crate(0, 9), crate(1.5, 9) }
                game.explode({ position = { x = 0, y = 9, z = 0 }, radius = 3, damage = 1 })
            end)
            """);
        using var match = new TestMatch(content: content);
        TestPlayer a = match.Join("A");
        match.Join("B");
        match.Run(2);
        string[] seen = [.. Messages(a).OfType<NoticeMessage>().Select(message => message.Text)];
        Check.That(match.Log.Count == 0, string.Join("\n", match.Log));
        Check.That(seen.Length == 2 && seen[0].StartsWith("touches 1 ") && seen[1].StartsWith("alarms 1 "), string.Join(", ", seen));
    }

    [Test]
    public static void MessagesSurviveABadNetworkInOrder()
    {
        ModContent content = TestMods.Script("""
            game.on("PlayerJoin", function(event)
                for i = 1, 500 do event.player:notice("n" .. i) end
            end)
            """);
        using var match = new TestMatch(content: content);
        TestPlayer a = match.Join("A", delayMs: 20, jitterMs: 30, loss: 0.2);
        var seen = new List<ServerMessage>();
        match.RunUntil(() =>
        {
            seen.AddRange(Messages(a));
            return seen.Count >= 500;
        }, 8, "500 messages");
        Check.That(seen.SequenceEqual(Enumerable.Range(1, 500).Select(i => new NoticeMessage($"n{i}"))), "complete and in order");
    }

    [Test]
    public static void HostileScriptsDoNotStopTheGame()
    {
        ModContent content = TestMods.Script("""
            game.on("Tick", function() while true do end end)
            game.on("PlayerSpawn", function(event) event.player:set_position({ x = 0/0, y = 1, z = 1 }) end)
            game.on("PlayerSpawn", function(event) event.player:respawn() end)
            game.on("PlayerDamage", function(event) event.victim:hurt(1) end)
            game.on("MatchStart", function(event) match.restart() end)
            game.on("PlayerJoin", function(event) local s = "x" while true do s = s .. s end end)
            """);
        using var match = new TestMatch(content: content);
        TestPlayer a = match.Join("A");
        match.Run(1);
        Check.That(a.Client.Alive && float.IsFinite(a.Client.State.Position.X), "the player still plays");
        Check.That(match.Log.Any(line => line.Contains("switched off")), "the mod is switched off");
        uint before = match.Server.Tick;
        match.Run(0.5);
        Check.That(match.Server.Tick - before >= 30, "full speed afterwards");
    }

    [Test]
    public static void ClientsGetMissingModsFromTheServer()
    {
        using var mods = new TestMods();
        string large = new('x', 3_000_000);
        mods.Add(
            "fancy",
            ("assets/large.txt", large),
            ("scripts/main.lua", "game.on('PlayerJoin', function(e) e.player:notice('hi') end)"),
            ("weapons/x.json", """{ "change": "base:rifle_allround", "damage": 77 }"""));
        ModContent content = mods.Load("fancy");
        string cacheFolder = Directory.CreateTempSubdirectory("subnetzero-cache-").FullName;
        using ServerHost host = ServerHost.Start(TestMatch.Defaults, content, 0);
        var cache = new ModCache(cacheFolder, TestMatch.BaseContent);
        using (GameClient client = Connect(host, cache))
        {
            Check.That(client.Status == ClientStatus.Connected, $"{client.Reason} {client.ReasonDetails}");
            Check.That(client.Content.Hash == content.Hash, "same content");
            Check.That(client.Weapons.All.First(weapon => weapon.Id == "base:rifle_allround").Damage == 77, "changed weapon");
            Check.That(File.ReadAllText(client.Content.Locate("fancy:assets/large.txt")) == large, "file content");
            Check.That(client.Content.Scripts.Count == 0, "scripts stay on the server");
            Check.That(client.Progress.Received is > 3_000_000 and < 3_010_000, $"only missing files are sent, got {client.Progress.Received}");
        }

        using GameClient second = Connect(host, new ModCache(cacheFolder, TestMatch.BaseContent));
        Check.That(second.Status == ClientStatus.Connected && second.Progress.Received == 0, "nothing is sent twice");
        Directory.Delete(cacheFolder, recursive: true);
    }

    [Test]
    public static void DamagedFilesInTheCacheAreNotUsed()
    {
        using var mods = new TestMods();
        mods.Add("fancy", ("assets/a.txt", "right"));
        ModContent content = mods.Load("fancy");
        string cacheFolder = Directory.CreateTempSubdirectory("subnetzero-cache-").FullName;
        ModFile file = content.TransferableFiles().First(entry => entry.File.Path == "assets/a.txt").File;
        string cached = Path.Combine(cacheFolder, file.Sha256[..2], file.Sha256);
        Directory.CreateDirectory(Path.GetDirectoryName(cached)!);
        File.WriteAllText(cached, "wrong");
        using ServerHost host = ServerHost.Start(TestMatch.Defaults, content, 0);
        using GameClient client = Connect(host, new ModCache(cacheFolder, TestMatch.BaseContent));
        Check.That(File.ReadAllText(client.Content.Locate("fancy:assets/a.txt")) == "right", "the damaged file is replaced");
        Directory.Delete(cacheFolder, recursive: true);
    }

    [Test]
    public static void TheFileServerOnlyServesPlayersAndOnlyModFiles()
    {
        using ServerHost host = ServerHost.Start(TestMatch.Defaults, TestMatch.BaseContent, 0);
        using GameClient client = Connect(host, new ModCache(Path.GetTempPath(), TestMatch.BaseContent));
        long? Ask(ulong token, byte fill)
        {
            using var connection = new TcpClient();
            connection.Connect(IPAddress.Loopback, host.Port);
            connection.ReceiveTimeout = 3000;
            byte[] request = [.. BitConverter.GetBytes(0x464D5A53u), .. BitConverter.GetBytes(token), .. Enumerable.Repeat(fill, 32)];
            connection.GetStream().Write(request);
            byte[] answer = new byte[8];
            try
            {
                return connection.GetStream().ReadAtLeast(answer, 8, throwOnEndOfStream: false) == 8 ? BitConverter.ToInt64(answer) : null;
            }
            catch (IOException)
            {
                return null;
            }
        }

        Check.That(Ask(12345, 0) is null, "strangers get nothing");
        Check.That(Ask(client.Session.Token, 0) > 100, "players get the list");
        Check.That(Ask(client.Session.Token, 7) == -1, "unknown files are refused");
    }

    private static GameClient Connect(ServerHost host, ModCache cache)
    {
        var client = new GameClient(new IPEndPoint(IPAddress.Loopback, host.Port), "A", "", cache);
        for (int i = 0; i < 1000 && (client.Status is ClientStatus.Connecting or ClientStatus.Loading || (client.Status == ClientStatus.Connected && !client.Alive)); i++)
        {
            client.Poll();
            client.Tick(InputButtons.None, 0, 0, 1);
            Thread.Sleep(10);
        }

        return client;
    }

    private static List<ServerMessage> Messages(TestPlayer player)
    {
        var messages = new List<ServerMessage>();
        while (player.Client.TryGetMessage(out ServerMessage? message))
        {
            messages.Add(message!);
        }

        return messages;
    }
}
