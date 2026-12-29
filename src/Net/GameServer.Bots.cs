using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Numerics;
using System.Threading;
using SubnetZero.Core;

namespace SubnetZero.Net;

/// <summary>Bots are players without a network connection. They give the same inputs and follow the same rules.</summary>
public sealed partial class GameServer
{
    private const int PerceptionTicks = 8;
    private const int PathsPerTick = 2;
    private const float ViewMeters = 90;
    private const float FeelMeters = 2.5f;

    private static readonly string[] m_BotNames =
    [
        "Ada", "Bruno", "Carla", "Dario", "Edda", "Falk", "Greta", "Hugo", "Ida", "Jonte", "Kira", "Lasse", "Mila", "Nils", "Oda", "Pavel",
        "Quirin", "Rosa", "Sami", "Thea", "Udo", "Vera", "Wim", "Xenia", "Yara", "Zeno", "Arne", "Birte", "Cem", "Dunja", "Emil", "Frida",
    ];

    private NavGrid? m_Grid;
    private int m_NextBot = 1;

    /// <summary>Players with a connection.</summary>
    public int PlayerCount => m_Sessions.Values.Count(session => !session.IsBot);

    public int BotCount => m_Sessions.Values.Count(session => session.IsBot);

    /// <summary>Keeps bots even if nobody is there to see them.</summary>
    public bool BotsWithoutPlayers { get; set; }

    /// <summary>Adds or removes at most one bot at a time, so the teams stay balanced in between.</summary>
    private void ManageBots()
    {
        int players = PlayerCount;
        int wanted = players == 0 && !BotsWithoutPlayers ? 0
            : Settings.BotsFillUp ? Math.Max(0, Settings.Bots - players) : Settings.Bots;
        wanted = m_Mode.Bots ? Math.Min(wanted, Settings.MaxPlayers - players) : 0;
        int bots = BotCount;
        if (bots < wanted)
        {
            AddBot();
        }
        else if (bots > wanted)
        {
            // From the larger team, and rather one that is out of the round anyway.
            Remove(m_Sessions.Values.Where(session => session.IsBot).OrderByDescending(session => TeamSize(session.Team)).ThenBy(session => session.Alive).First());
        }
    }

    private void AddBot()
    {
        m_Grid ??= new NavGrid(m_Map);
        if (m_Grid.Places.Count == 0)
        {
            return;
        }

        int number = m_NextBot++;
        // An address that never exists. Nothing is ever sent there.
        var endPoint = new IPEndPoint(IPAddress.None, number % ushort.MaxValue);
        string name = m_BotNames.OrderBy(_ => m_Random.Next()).FirstOrDefault(candidate => m_Sessions.Values.All(session => session.Name != candidate)) ?? $"Bot {number}";
        var bot = new Session(this, endPoint, 0, Protocol.RandomId(), NextPlayerId(), UniqueName(name))
        {
            Team = m_Mode.HasTeams ? SmallerTeam() : (byte)0,
            Brain = new BotBrain(m_Grid, m_Map, m_Weapons, BotSkill.For(Settings.BotSkill, number), m_Random.Next(1, 10000)) { HeadsOnly = Settings.HeadshotOnly },
            BotNumber = number,
        };
        m_Sessions[endPoint] = bot;
        bot.WantedPrimary = RandomWeapon(1);
        bot.WantedSecondary = RandomWeapon(2);
        bot.WantedMelee = RandomWeapon(3);
        bot.Cosmetics = new Cosmetics((byte)m_Random.Next(Math.Clamp(Content.Characters.Count, 1, byte.MaxValue)), []);

        m_RosterChanged = true;
        Welcome(bot);
    }

    private byte RandomWeapon(int slot)
    {
        List<Weapon> choice = m_Weapons.All.Where(weapon => weapon.Slot == slot && !weapon.IsThrown && !(weapon.Party && !m_Mode.PartyWeapons) && !m_Banned.Contains(m_Weapons.NumberOf(weapon.Id))).ToList();
        return choice.Count == 0 ? byte.MaxValue : m_Weapons.NumberOf(choice[m_Random.Next(choice.Count)].Id);
    }

    private void ThinkBots()
    {
        if (Tick % (uint)Settings.TickRate == 0)
        {
            ManageBots();
        }

        List<Session> bots = m_Sessions.Values.Where(session => session.IsBot).ToList();
        int paths = PathsPerTick;
        double time = Tick * (double)m_TickSeconds;
        for (int i = 0; i < bots.Count; i++)
        {
            // Every tick another one begins, so that all get their turn.
            Session bot = bots[(i + (int)(Tick % (uint)bots.Count)) % bots.Count];
            if (!bot.Alive || m_Phase == MatchPhase.Result)
            {
                continue;
            }

            BotBrain brain = bot.Brain!;
            // The host may have changed it in the meantime. That should not wait for the next round like other rules.
            brain.Skill = BotSkill.For((Volatile.Read(ref m_NewSettings) ?? Settings).BotSkill, bot.BotNumber);
            brain.HeadsOnly = Settings.HeadshotOnly;
            if (bot.ThinkingLife != bot.Life)
            {
                bot.ThinkingLife = bot.Life;
                brain.Restart();
                bot.Seen.Clear();
            }

            if ((Tick + (uint)bot.BotNumber) % PerceptionTicks == 0)
            {
                Perceive(bot);
            }

            List<BotEnemy> enemies = bot.Seen.Where(enemy => enemy.Alive)
                .Select(enemy => new BotEnemy(enemy.PlayerId, enemy.State.Position, enemy.State.Crouching, IsShielded(enemy, bot.State.EyePosition))).ToList();
            BotCommand command = brain.Think(new BotView(time, bot.State, enemies, time < bot.BlindUntil));
            if (brain.WantsPath && paths > 0)
            {
                paths--;
                brain.SearchPath(bot.State, time);
            }

            bot.Inputs.Enqueue(new PlayerInput(++bot.LastQueuedInput, command.Buttons, command.Yaw, command.Pitch, Tick, command.Slot).Normalized());
        }
    }

    /// <summary>Finds out whom a bot can really see: in its field of view, not behind walls and not in smoke.</summary>
    private void Perceive(Session bot)
    {
        bot.Seen.Clear();
        Vector3 eye = bot.State.EyePosition;
        Vector3 view = PlayerState.DirectionFromAngles(bot.State.Yaw, bot.State.Pitch);
        float limit = MathF.Cos(bot.Brain!.Skill.ViewDegrees * MathF.PI / 360);
        foreach (Session other in m_Sessions.Values)
        {
            if (other == bot || !other.Alive || (m_Mode.HasTeams && other.Team == bot.Team))
            {
                continue;
            }

            Vector3 way = other.State.Position + new Vector3(0, other.State.Height * 0.6f, 0) - eye;
            float distance = way.Length();
            bool inView = distance < FeelMeters || (distance < BotSight && Vector3.Dot(view, way / distance) > limit);
            if (inView && (IsVisible(eye, other, 0.6f) || IsVisible(eye, other, 0.92f)))
            {
                bot.Seen.Add(other);
            }
        }
    }

    /// <summary>Whether neither body nor head can be hit from here.</summary>
    private bool IsShielded(Session target, Vector3 eye)
    {
        PlayerPose pose = PoseOf(target);
        return pose.Shield.Exists && new[] { 0.62f, 0.9f }.All(height =>
        {
            Vector3 way = Vector3.Normalize(target.State.Position + new Vector3(0, target.State.Height * height, 0) - eye);
            return pose.Shield.Intersect(pose.Position, pose.Yaw, eye, way) is not null;
        });
    }

    private bool IsVisible(Vector3 eye, Session target, float height)
    {
        Vector3 way = target.State.Position + new Vector3(0, target.State.Height * height, 0) - eye;
        return m_Map.IsFreeLine(eye, way) && !m_Smokes.Any(smoke => smoke.EndTick > Tick && Crosses(eye, way, smoke));
    }

    private static bool Crosses(Vector3 from, Vector3 way, Smoke smoke)
    {
        Vector3 middle = smoke.Position + new Vector3(0, smoke.Radius * 0.45f, 0);
        float nearest = Math.Clamp(Vector3.Dot(middle - from, way) / MathF.Max(way.LengthSquared(), 0.001f), 0, 1);
        return Vector3.Distance(from + (way * nearest), middle) < smoke.Radius * 0.85f;
    }

    private void TellBots(Vector3 position, float distance, Session? source)
    {
        double time = Tick * (double)m_TickSeconds;
        foreach (Session bot in m_Sessions.Values)
        {
            bool friend = source is not null && (source == bot || (m_Mode.HasTeams && source.Team == bot.Team));
            if (bot.IsBot && bot.Alive && !friend && Vector3.Distance(bot.State.Position, position) < distance)
            {
                bot.Brain!.Hear(position, time);
            }
        }
    }
}
