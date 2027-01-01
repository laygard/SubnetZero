using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Numerics;
using System.Threading;
using SubnetZero.Core;
using SubnetZero.ModApi;
using SubnetZero.Net;

namespace SubnetZero.Tests;

public static class NetTests
{
    private static LanGuard GuardFor(string address, int prefix) => new(() => [new LocalNetwork(IPAddress.Parse(address), prefix)]);

    [Test]
    public static void ManyMessagesArriveInOrderEvenWithLosses()
    {
        foreach (double loss in new[] { 0.0, 0.3 })
        {
            var from = new ReliableStream();
            var to = new ReliableStream();
            var writer = new PacketWriter();
            var random = new Random(3);
            for (int i = 0; i < 300; i++)
            {
                from.Send(new PacketWriter().Int(i).Bytes(new byte[90]));
            }

            var received = new List<int>();
            int rounds = 0;
            long started = System.Diagnostics.Stopwatch.GetTimestamp();
            for (; received.Count < 300; rounds++)
            {
                Check.That(System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalSeconds < 20, $"only {received.Count} arrived");
                for (int i = 0; i < 6 && from.Write(writer.Clear()); i++)
                {
                    if (random.NextDouble() >= loss)
                    {
                        var reader = new PacketReader(writer.Data.ToArray());
                        received.AddRange(to.Read(ref reader).Select(message => new PacketReader(message).Int()));
                    }
                }

                if (to.Write(writer.Clear()) && random.NextDouble() >= loss)
                {
                    var reader = new PacketReader(writer.Data.ToArray());
                    from.Read(ref reader);
                }

                System.Threading.Thread.Sleep(loss > 0 ? 1 : 0);
            }

            Check.That(received.SequenceEqual(Enumerable.Range(0, 300)), "all of them, once and in order");
            Check.That(loss > 0 || rounds <= 8, $"{rounds} rounds without any loss");
        }
    }

    [Test]
    public static void GuardAcceptsOnlyTheOwnSubnet()
    {
        LanGuard guard = GuardFor("192.168.178.20", 24);
        Check.That(guard.IsAllowed(IPAddress.Loopback), "loopback");
        Check.That(guard.IsAllowed(IPAddress.Parse("192.168.178.99")), "same subnet");
        Check.That(guard.IsAllowed(IPAddress.Parse("::ffff:192.168.178.99")), "same subnet, mapped to IPv6");
        foreach (string foreign in new[] { "192.168.179.1", "10.0.0.1", "8.8.8.8", "93.184.216.34", "2001:db8::1" })
        {
            Check.That(!guard.IsAllowed(IPAddress.Parse(foreign)), $"{foreign} must be rejected");
        }

        Check.That(!GuardFor("1.2.3.4", 0).IsAllowed(IPAddress.Parse("8.8.8.8")), "a zero prefix must not admit the internet");
        Check.That(new LocalNetwork(IPAddress.Parse("172.16.5.4"), 20).Broadcast.Equals(IPAddress.Parse("172.16.15.255")), "broadcast address");
    }

    [Test]
    public static void ServerIgnoresPacketsFromOutsideTheLan()
    {
        var socket = new FakeSocket();
        using var server = new GameServer(new GameSettings(), TestMatch.BaseContent, socket, GuardFor("192.168.1.2", 24));
        byte[] hello = new PacketWriter().Begin(PacketType.Hello).UShort(Protocol.Version).ULong(5).Data.ToArray();
        socket.Incoming.Enqueue((hello, new IPEndPoint(IPAddress.Parse("8.8.8.8"), 1000)));
        server.Step();
        Check.That(socket.SentTo.Count == 0 && server.RejectedForeignPackets == 1, "foreign sender must get no answer");
        socket.Incoming.Enqueue((hello, new IPEndPoint(IPAddress.Parse("192.168.1.50"), 1000)));
        server.Step();
        Check.That(socket.SentTo.Count == 1, "LAN sender must get an answer");
    }

    [Test]
    public static void GarbageDoesNotCrashServerOrClient()
    {
        var random = new Random(42);
        using var match = new TestMatch();
        TestPlayer player = match.Join("A");
        using var attacker = new UdpDatagramSocket(IPAddress.Loopback, 0);
        var clientSocket = new FakeSocket();
        using var client = new GameClient(match.EndPoint, "B", "", match.Cache, clientSocket);
        match.Run(1, () =>
        {
            for (int i = 0; i < 100; i++)
            {
                byte[] junk = new byte[random.Next(1, Protocol.MaxPacketSize)];
                random.NextBytes(junk);
                if (junk.Length > 3 && i % 2 == 0)
                {
                    // Valid header, so the junk reaches the actual parsers.
                    BitConverter.TryWriteBytes(junk, Protocol.Magic);
                    junk[2] = (byte)random.Next(1, 28);
                }

                attacker.Send(junk, match.EndPoint);
                clientSocket.Incoming.Enqueue((junk, match.EndPoint));
            }

            client.Poll();
        });
        Check.That(player.Client.Status == ClientStatus.Connected && match.Server.PlayerCount == 1, "real player must be unaffected");
    }

    [Test]
    public static void JoinRulesAreEnforced()
    {
        using var match = new TestMatch(new GameSettings { Password = "geheim", MaxPlayers = 2 });
        Check.That(match.Join("A", "falsch").Client.Reason == DisconnectReason.WrongPassword, "wrong password");
        Check.That(match.Join("A").Client.Reason == DisconnectReason.WrongPassword, "missing password");
        Check.That(match.Join("\n", "geheim").Client.Reason == DisconnectReason.InvalidName, "invalid name");
        Check.That(match.Join("A", "geheim").Client.Status == ClientStatus.Connected, "first player");
        TestPlayer second = match.Join("A", "geheim");
        match.RunUntil(() => second.Client.Roster.Count == 2, 2, "roster");
        Check.That(second.Client.Roster.Select(entry => entry.Name).Order().SequenceEqual(["A", "A (2)"]), "equal names must differ");
        Check.That(match.Join("C", "geheim").Client.Reason == DisconnectReason.ServerFull, "server full");
        second.Client.Dispose();
        match.Players.Remove(second);
        match.RunUntil(() => match.Server.PlayerCount == 1, 1, "leaving frees the slot");
    }

    [Test]
    public static void ASlowPictureDoesNotEndTheMatch()
    {
        const double measured = 14, longAgo = 1000;
        Check.That(GameServer.PatienceWith(IPAddress.Loopback, longAgo) > 60, "the player at the computer of the server stays");
        Check.That(GameServer.PatienceWith(IPAddress.Parse("192.168.0.7"), longAgo) is > measured and < 40, "somebody else stays for as long as a picture took at the first time, but not for ever");
        Check.That(GameServer.PatienceWith(IPAddress.Parse("192.168.0.7"), 1) >= 40, "who has just joined still builds the map");
    }

    [Test]
    public static void OtherVersionsGetAReason()
    {
        using var match = new TestMatch();
        using var socket = new UdpDatagramSocket(IPAddress.Loopback, 0);
        socket.Send(new PacketWriter().Begin(PacketType.Hello).UShort(999).ULong(5).Data, match.EndPoint);
        match.Run(0.1);
        byte[] buffer = new byte[2048];
        var reader = new PacketReader(buffer.AsSpan(0, socket.Receive(buffer, out _)));
        Check.That(reader.TryReadHeader(out PacketType type) && type == PacketType.Rejected, "must be rejected");
        Check.That(reader.ULong() == 5 && reader.Byte() == (byte)RejectReason.WrongVersion, "with the right reason");
    }

    [Test]
    public static void PlayersSeeEachOtherMoveShootDieAndRespawn()
    {
        using var match = new TestMatch();
        TestPlayer a = match.Join("A");
        TestPlayer b = match.Join("B");
        ushort idA = a.Client.Session.PlayerId;
        ushort idB = b.Client.Session.PlayerId;

        Vector3 start = b.Client.State.Position;
        a.Yaw = a.Client.SpawnYaw;
        b.Yaw = b.Client.SpawnYaw;
        // Sideways, along the outer wall: from some spawn points there is cover right ahead.
        b.Buttons = InputButtons.Left;
        match.Run(0.5);
        b.Buttons = InputButtons.None;
        match.Run(0.3);
        Vector3 seen = a.Client.GetRemotePlayers().Single(player => player.PlayerId == idB).Position;
        Check.That(Vector3.Distance(start, seen) > 1.5f, "A must see B walking");
        Check.That(Vector3.Distance(seen, b.Client.State.Position) < 0.01f, "both must agree on the position");

        MoveToOpenArea(match, a, b);
        match.RunUntil(() =>
        {
            a.Buttons = a.AimAt(idB, 1.2f) ? InputButtons.Fire : InputButtons.None;
            return a.Hits.Any(hit => hit.Killed);
        }, 5, "A kills B");
        a.Buttons = InputButtons.None;
        match.RunUntil(() => !b.Client.Alive, 1, "B notices");
        Check.That(a.Hits.Count is 2 or 3 or 4 && a.Hits.All(hit => hit.VictimId == idB), $"31 damage at the chest means about four hits, got {a.Hits.Count}");
        Check.That(a.Shots.Select(shot => shot.EventId).Distinct().Count() == a.Shots.Count, "every shot is reported once");
        match.RunUntil(() => b.Client.Alive && b.Client.Health == 100, 2, "B respawns");
        match.RunUntil(() => a.Client.Roster.Any(entry => entry.PlayerId == idA && entry.Kills == 1)
            && a.Client.Roster.Any(entry => entry.PlayerId == idB && entry.Deaths == 1), 2, "score");
    }

    [Test]
    public static void LagCompensationHitsWhatTheShooterSees()
    {
        (int hits, int misses) = ShootAtRunner(TestMatch.Defaults with { MaxHealth = 10000 });
        Check.That(hits >= 5 && misses <= 1, $"with compensation: {hits} hits, {misses} misses");
        // Cross-check: the same scene without compensation must miss, or this test would prove nothing.
        (hits, misses) = ShootAtRunner(TestMatch.Defaults with { MaxHealth = 10000, MaxRewindSeconds = 0 });
        Check.That(misses > hits, $"without compensation: {hits} hits, {misses} misses");
    }

    private static (int Hits, int Misses) ShootAtRunner(GameSettings settings)
    {
        using var match = new TestMatch(settings);
        TestPlayer shooter = match.Join("Shooter", delayMs: 40, jitterMs: 5);
        TestPlayer runner = match.Join("Runner");
        MoveToOpenArea(match, shooter, runner);
        ushort target = runner.Client.Session.PlayerId;
        Vector3 way = shooter.Client.State.Position - runner.Client.State.Position;
        runner.Yaw = MathF.Atan2(-way.X, -way.Z);
        int ticks = 0;
        match.Run(3, () =>
        {
            // The runner strafes across the view of the shooter, who aims at what is on the screen.
            runner.Buttons = ticks++ / 40 % 2 == 0 ? InputButtons.Left : InputButtons.Right;
            shooter.Buttons = shooter.AimAt(target, 1.0f) && ticks % 32 == 0 ? InputButtons.Fire : InputButtons.None;
        });
        return (shooter.Hits.Count, shooter.Shots.Count(shot => shot.ShooterId == shooter.Client.Session.PlayerId) - shooter.Hits.Count);
    }

    [Test]
    public static void PredictionStaysCloseOnABadNetwork()
    {
        using var match = new TestMatch();
        TestPlayer player = match.Join("A", delayMs: 30, jitterMs: 20, loss: 0.1);
        int tick = 0;
        player.Yaw = player.Client.SpawnYaw;
        match.Run(5, () =>
        {
            tick++;
            player.Yaw += 0.03f;
            player.Buttons = InputButtons.Forward | (tick % 50 < 5 ? InputButtons.Jump : 0) | (tick % 90 < 30 ? InputButtons.Crouch : 0);
        });
        Check.That(player.Client.Status == ClientStatus.Connected, "must stay connected");
        Check.That(player.Client.LargestCorrection < 0.25f, $"largest correction {player.Client.LargestCorrection} m");
    }

    [Test]
    public static void ExtraInputsDoNotMakePlayersFaster()
    {
        using var match = new TestMatch();
        TestPlayer cheater = match.Join("A");
        cheater.Yaw = cheater.Client.SpawnYaw;
        match.Run(0.5);
        Vector3 start = match.Join("Watcher").Client.GetRemotePlayers().Single().Position;
        match.Run(1, () =>
        {
            for (int i = 0; i < 5; i++)
            {
                cheater.Client.Tick(InputButtons.Forward, cheater.Yaw, 0);
            }
        });
        Vector3 end = match.Players[1].Client.GetRemotePlayers().Single().Position;
        float limit = (match.Server.Settings.Movement.RunSpeed * 1.35f) + 0.5f;
        Check.That(Vector3.Distance(start, end) < limit, $"moved {Vector3.Distance(start, end)} m in one second");
    }

    [Test]
    public static void ADeathmatchRunsFromStartToTheNextMatch()
    {
        using var match = new TestMatch(TestMatch.Defaults with { KillLimit = 2, ResultSeconds = 2 });
        TestPlayer a = match.Join("A");
        TestPlayer b = match.Join("B");
        for (int kill = 1; kill <= 2; kill++)
        {
            match.RunUntil(() => a.Client.Alive && b.Client.Alive, 3, "both alive");
            MoveToOpenArea(match, a, b);
            ShootUntil(match, a, b, () => a.Hits.Count(hit => hit.Killed) == kill, $"kill {kill}");
        }

        match.RunUntil(() => b.Client.Match.Phase == MatchPhase.Result, 1, "result phase");
        Check.That(b.Client.Match.Winner == a.Client.Session.PlayerId, "A must have won");
        int shots = a.Shots.Count;
        a.Buttons = InputButtons.Fire | InputButtons.Forward;
        Vector3 position = a.Client.State.Position;
        match.Run(1);
        Check.That(a.Shots.Count <= shots + 1 && Vector3.Distance(position, a.Client.State.Position) < 0.5f, "nobody moves or shoots during the result");
        a.Buttons = InputButtons.None;
        match.RunUntil(() => a.Client.Match.Phase == MatchPhase.Running && a.Client.Roster.All(entry => entry is { Kills: 0, Deaths: 0 }), 3, "next match from zero");
    }

    [Test]
    public static void TheTimeLimitEndsAMatchAsADraw()
    {
        using var match = new TestMatch(TestMatch.Defaults with { TimeLimitSeconds = 1 });
        TestPlayer a = match.Join("A");
        match.Join("B");
        match.RunUntil(() => a.Client.Match.Phase == MatchPhase.Result, 2, "time is up");
        Check.That(a.Client.Match.Winner == 0, "0:0 is a draw");
    }

    [Test]
    public static void TeamsAreBalancedAndDoNotHurtEachOther()
    {
        using var match = new TestMatch(TestMatch.Defaults with { ModeId = "base:team_deathmatch", KillLimit = 1 });
        TestPlayer[] players = [match.Join("A"), match.Join("B"), match.Join("C")];
        Check.That(players.Count(player => player.Client.Team == 1) == 2 && players.Count(player => player.Client.Team == 2) == 1, "2 against 1");
        TestPlayer a = players[0];
        TestPlayer enemy = players[1];
        TestPlayer friend = players[2];
        Check.That(a.Client.Team == friend.Client.Team, "A and C together");

        enemy.Client.WantedTeam = a.Client.Team;
        match.Run(0.3);
        Check.That(enemy.Client.Team != a.Client.Team, "3 against 0 must be refused");
        enemy.Client.WantedTeam = 0;

        MoveToOpenArea(match, a, friend);
        ShootUntil(match, a, friend, () => a.Shots.Count > 5, "shoot at the friend");
        Check.That(a.Hits.Count == 0 && friend.Client.Health == 100, "friends take no damage");
        Go(match, friend, new Vector3(-17.5f, 0, 6));
        Go(match, enemy, new Vector3(-17, 0, 0));
        ShootUntil(match, a, enemy, () => a.Hits.Any(hit => hit.Killed), "kill the enemy");
        match.RunUntil(() => a.Client.Match.Phase == MatchPhase.Result, 1, "result");
        Check.That(a.Client.Match.Winner == a.Client.Team, "the team wins");

        friend.Client.WantedTeam = enemy.Client.Team;
        match.RunUntil(() => friend.Client.Team == enemy.Client.Team, 1, "changing to the smaller team works");
    }

    [Test]
    public static void WeaponChoiceIsAppliedEarlyOrInTheNextLife()
    {
        using var match = new TestMatch();
        TestPlayer a = match.Join("A");
        WeaponCatalog weapons = a.Client.Weapons;
        a.Yaw = a.Client.SpawnYaw;
        Check.That(a.Client.ActiveWeapon.Id == "base:rifle_allround", "default weapon");
        a.Client.WantedPrimary = weapons.NumberOf("base:smg_compact");
        match.RunUntil(() => a.Client.ActiveWeapon.Id == "base:smg_compact", 1, "change directly after the start");
        a.Buttons = InputButtons.Fire;
        match.Run(0.3);
        a.Buttons = InputButtons.None;
        a.Client.WantedPrimary = weapons.NumberOf("base:sniper_heavy");
        match.Run(0.5);
        Check.That(a.Client.ActiveWeapon.Id == "base:smg_compact", "no change after the first shot");
        a.Client.WantedSecondary = weapons.NumberOf("base:knife");
        match.Run(0.2);
        Check.That(weapons[a.Client.State.Secondary.Weapon].Slot == 2, "a knife does not fit into the pistol slot");
    }

    [Test]
    public static void FreshPlayersAreProtectedUntilTheyShoot()
    {
        using var match = new TestMatch(TestMatch.Defaults with { SpawnProtectionSeconds = 60 });
        TestPlayer a = match.Join("A");
        TestPlayer b = match.Join("B");
        MoveToOpenArea(match, a, b);
        ShootUntil(match, a, b, () => a.Shots.Count > 5, "shoot");
        Check.That(b.Client.Health == 100, "protected");
        b.Yaw = MathF.PI / 2; // away from the other one
        b.Buttons = InputButtons.Fire;
        match.Run(0.2);
        b.Buttons = InputButtons.None;
        ShootUntil(match, a, b, () => b.Client.Health < 100, "protection ends with the first shot");
    }

    private static void ShootUntil(TestMatch match, TestPlayer shooter, TestPlayer target, Func<bool> condition, string what)
    {
        match.RunUntil(() =>
        {
            shooter.Buttons = shooter.AimAt(target.Client.Session.PlayerId, 1.2f) ? InputButtons.Fire : InputButtons.None;
            return condition();
        }, 8, what);
        shooter.Buttons = InputButtons.None;
    }

    [Test]
    public static void SearchFindsSeveralServersWithinTwoSeconds()
    {
        // Only the search counts here, not how long the system takes to list its adapters. Windows sometimes needs seconds for that.
        long asked = Stopwatch.GetTimestamp();
        while (NetworkWatch.Shared.Get(TimeSpan.FromSeconds(60)).Count == 0 && Stopwatch.GetElapsedTime(asked).TotalSeconds < 20)
        {
            Thread.Sleep(5);
        }

        using var scanner = new LanDiscoveryScanner();
        using ServerHost first = ServerHost.Start(new GameSettings { ServerName = "Eins", MaxPlayers = 8, PowerUps = 4 }, TestMatch.BaseContent);
        using ServerHost second = ServerHost.Start(new GameSettings { ServerName = "Zwei", Password = "x" }, TestMatch.BaseContent);
        Check.That(first.Port != second.Port, "each server needs its own port");
        IReadOnlyList<FoundServer> found = [];
        void Wait(Func<bool> condition, double seconds, string what)
        {
            long started = Stopwatch.GetTimestamp();
            while (!condition())
            {
                Check.That(Stopwatch.GetElapsedTime(started).TotalSeconds < seconds, $"{what}; found: {string.Join(", ", found.Select(server => server.Info.Name))}");
                scanner.Poll();
                found = scanner.Servers;
                Thread.Sleep(5);
            }
        }

        Wait(() => found.Count == 2, 2, "both servers within two seconds");
        Check.That(found[0].Info is { Name: "Eins", MaxPlayers: 8, HasPassword: false } && found[0].EndPoint.Port == first.Port, "details of the first");
        Check.That(found[0].Info.Match?.Changed.Contains(("power_ups", 4)) == true && found[1].Info.Match?.Changed.Count == 0, "rules in the list");
        Check.That(found[1].Info is { Name: "Zwei", HasPassword: true } && found[1].IsCompatible, "details of the second");
        first.Dispose();
        Wait(() => found.Count == 1, 6, "stopped server disappears");
    }

    /// <summary>Windows sometimes takes seconds to list the adapters. The picture must not stand still for that long.</summary>
    [Test]
    public static void SlowAdaptersDoNotHoldUpTheSearch()
    {
        using var answer = new ManualResetEventSlim();
        var watch = new NetworkWatch(() =>
        {
            answer.Wait();
            return [new LocalNetwork(IPAddress.Parse("127.0.0.2"), 8)];
        });
        using var scanner = new LanDiscoveryScanner(watch: watch);
        using ServerHost host = ServerHost.Start(new GameSettings { ServerName = "Slow" }, TestMatch.BaseContent);
        long started = Stopwatch.GetTimestamp();
        while (scanner.Servers.All(server => server.Info.Name != "Slow"))
        {
            Check.That(Stopwatch.GetElapsedTime(started).TotalSeconds < 2, "a server on this computer is found before the adapters are known");
            scanner.Poll();
            Thread.Sleep(5);
        }

        Check.That(watch.Get(TimeSpan.Zero).Count == 0, "the adapters are still unknown");
        answer.Set();
        while (watch.Get(TimeSpan.FromSeconds(60)).Count == 0)
        {
            Check.That(Stopwatch.GetElapsedTime(started).TotalSeconds < 10, "the adapters are known as soon as the system answers");
            Thread.Sleep(5);
        }
    }

    [Test]
    public static void WhoeverJoinsLearnsTheRulesOfTheHost()
    {
        GameSettings settings = TestMatch.Defaults with
        {
            ModeId = "base:capture_the_flag", Bots = 6, BotSkill = 2, PowerUps = 5, MapRotation = ["base:wadi", "base:borgo"],
            Rules = new Dictionary<string, double> { ["flag_captures"] = 7, ["speed"] = 120, ["time_of_day"] = 2, ["weather"] = WeatherChoice.Storm, ["mod_speed"] = 3 },
        };
        using var match = new TestMatch(settings);
        MatchInfo told = match.Server.Describe().Match!;
        double? Of(MatchInfo info, string id) => info.Changed.Any(entry => entry.Id == id) ? info.Changed.First(entry => entry.Id == id).Value : null;
        // Directly in the settings or as a rule, that makes no difference. The other start time comes from the test hall.
        Check.That(Of(told, "power_ups") == 5 && Of(told, "flag_captures") == 7 && Of(told, "speed") == 120, $"changed: {string.Join(", ", told.Changed)}");
        Check.That(told.Changed[0].Id == "flag_captures" && Of(told, "mod_speed") is null && Of(told, "water") is null && Of(told, "flag_minutes") is null, "the goal first, nothing technical, no standards");
        Check.That(told is { Bots: 6, BotSkill: 2, Night: true, Weather: Weather.Storm, MapCount: 2 }, "the rest");

        TestPlayer guest = match.Join("A");
        MatchInfo heard = guest.Client.Session.Match!;
        Check.That(heard.Changed.SequenceEqual(told.Changed) && heard.Maps.SequenceEqual(told.Maps) && heard with { Changed = [], Maps = [] } == told with { Changed = [], Maps = [] }, $"arrives as it was sent: {heard}");

        match.Server.ChangeSettings(settings with { PowerUps = 0 });
        match.Server.ApplySettings();
        match.RunUntil(() => Of(guest.Client.Session.Match!, "power_ups") is null, 2, "changes are told as well");
    }

    [Test]
    public static void RulesNeverMakeAPacketTooLarge()
    {
        var info = new MatchInfo { MapCount = 90, Maps = [.. Enumerable.Range(0, 90).Select(i => $"base:map_{i}")], Changed = [.. Enumerable.Range(0, 200).Select(i => ($"rule_with_a_long_name_{i}", (double)i))] };
        foreach (int used in new[] { 0, 700, 1150, 1175, 1190, 1197 })
        {
            PacketWriter writer = new PacketWriter().Clear().Bytes(new byte[used]);
            info.Write(writer);
            var reader = new PacketReader(writer.Data[used..]);
            MatchInfo? read = MatchInfo.Read(ref reader);
            Check.That(!reader.Failed && reader.AtEnd, $"complete after {used} bytes");
            Check.That(read is null ? used > Protocol.MaxPacketSize - 20 : read.MapCount == 90 && read.Changed.SequenceEqual(info.Changed.Take(read.Changed.Count)), $"the first ones after {used} bytes");
        }
    }

    [Test]
    public static void ClientsNoticeWhenTheServerStops()
    {
        ServerHost host = ServerHost.Start(new GameSettings(), TestMatch.BaseContent, 0);
        using var client = new GameClient(new IPEndPoint(IPAddress.Loopback, host.Port), "A", "", new ModCache(System.IO.Path.GetTempPath(), TestMatch.BaseContent));
        long started = Stopwatch.GetTimestamp();
        while (client.Status != ClientStatus.Connected && Stopwatch.GetElapsedTime(started).TotalSeconds < 5)
        {
            client.Poll();
            Thread.Sleep(5);
        }

        Check.That(client.Status == ClientStatus.Connected, "connected");
        host.Dispose();
        Thread.Sleep(50);
        client.Poll();
        Check.That(client.Reason == DisconnectReason.ServerClosed, $"reason {client.Reason}");
    }

    [Test]
    public static void WhoeverBuildsTheWorldEntersTheMatchAfterwards()
    {
        using var match = new TestMatch();
        TestPlayer first = match.Join("A");
        using var guest = new GameClient(match.EndPoint, "B", "", match.Cache) { BuildsWorld = true };
        match.RunUntil(() => Poll(guest).CanBuildWorld, 3, "content");
        // As long as the connection would survive without any sign of life, and a little more.
        match.Run(6, () => guest.Poll());
        Check.That(guest.Status == ClientStatus.Loading, $"still building, not {guest.Status} {guest.Reason}");
        Check.That(guest.KnownSession?.MapId == guest.Map.Id, "the map is known");
        Check.That(((IScriptWorld)match.Server).Players.Count == 1 && first.Client.GetRemotePlayers().All(player => !player.Alive), "nobody may meet a player who still loads");
        guest.EnterWorld();
        Check.That(guest.Status == ClientStatus.Connected, "entered");
        match.RunUntil(() => Poll(guest).Alive, 3, "start");
        guest.EnterWorld();
        Check.That(((IScriptWorld)match.Server).Players.Count == 2, "both play");
    }

    [Test]
    public static void CancellingWhileBuildingFreesThePlace()
    {
        using var match = new TestMatch();
        var guest = new GameClient(match.EndPoint, "B", "", match.Cache) { BuildsWorld = true };
        match.RunUntil(() => Poll(guest).CanBuildWorld, 3, "content");
        Check.That(match.Server.PlayerCount == 1, "has a place");
        guest.Dispose();
        match.RunUntil(() => match.Server.PlayerCount == 0, 1, "leaving frees the slot");
    }

    private static GameClient Poll(GameClient client)
    {
        client.Poll();
        return client;
    }

    /// <summary>Puts both players on the free lane along x = +/-10 of the test hall, facing each other.</summary>
    private static void MoveToOpenArea(TestMatch match, TestPlayer a, TestPlayer b)
    {
        Go(match, a, new Vector3(-10, 0, 0));
        Go(match, b, new Vector3(-17, 0, 0));
    }

    private static void Go(TestMatch match, TestPlayer player, Vector3 target)
    {
        IScriptWorld world = match.Server;
        world.Players.First(other => other.Id == player.Client.Session.PlayerId).Position = target + new Vector3(0, 0.001f, 0);
        match.Run(0.3);
    }
}
