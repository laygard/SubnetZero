using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace SubnetZero.Core;

/// <summary>How well a bot plays. All of them only know what a player could see and hear.</summary>
/// <param name="HeadShare">How often it goes for the head of an opponent instead of the chest, 0 to 1. More kills than that are headshots, because one hit there is enough.</param>
public sealed record BotSkill(float ReactionSeconds, float AimErrorDegrees, float TurnDegreesPerSecond, float HeadShare, float ViewDegrees)
{
    /// <summary>Settings of the host: 0 to 2 are the usual levels, the others are special.</summary>
    public const int Mixed = 3;
    public const int Hardcore = 4;

    /// <summary>Below easy. It came later, so it has the highest number: those in settings and server files keep their meaning.</summary>
    public const int Beginner = 5;

    private static readonly BotSkill m_Beginner = new(2.5f, 26, 75, 0, 70) { Clumsy = true, GrenadeShare = 0.08f, GrenadePauseSeconds = 30 };

    public static IReadOnlyList<BotSkill> Levels { get; } =
    [
        new(1.1f, 7.5f, 190, 0, 95) { GrenadeShare = 0.1f, GrenadeMissMeters = 5, GrenadePauseSeconds = 25 },
        new(0.75f, 5, 340, 0.05f, 110) { Lead = 0.3f, GrenadeShare = 0.15f, GrenadeMissMeters = 3.5f, GrenadePauseSeconds = 18 },
        new(0.3f, 1.7f, 560, 0.12f, 120) { Lead = 0.75f, GrenadeShare = 0.25f, GrenadeMissMeters = 2, GrenadePauseSeconds = 10 },
        // Faster and more exact than most people, but nobody gets shots without any time to react.
        new(0.11f, 0.4f, 900, 0.3f, 150) { Fearless = true, Lead = 1, GrenadeShare = 0.6f, GrenadeMissMeters = 0.5f, GrenadePauseSeconds = 4 },
    ];

    /// <summary>Goes after everybody it has seen and does not stop to wait.</summary>
    public bool Fearless { get; init; }

    /// <summary>Walks around without a plan, rarely pulls the trigger and does not look for anybody who got out of sight.</summary>
    public bool Clumsy { get; init; }

    /// <summary>How much of the movement of a target is taken into account, 0 to 1.</summary>
    public float Lead { get; init; }

    /// <summary>How often a grenade follows somebody who got out of sight, 0 to 1.</summary>
    public float GrenadeShare { get; init; }

    /// <summary>A grenade is aimed at most this far beside the place where somebody was seen last.</summary>
    public float GrenadeMissMeters { get; init; }

    /// <summary>So long nobody of a team throws after a grenade of a team mate. Several at once leave no way out.</summary>
    public float GrenadePauseSeconds { get; init; }

    /// <param name="number">Running number of the bot.</param>
    public static BotSkill For(int setting, int number) => setting switch
    {
        Mixed => Levels[number % 3],
        Hardcore => Levels[^1],
        Beginner => m_Beginner,
        _ => Levels[Math.Clamp(setting, 0, 2)],
    };
}

/// <summary>An opponent the bot currently sees.</summary>
/// <param name="Shielded">A shield is between the bot and the body of the opponent.</param>
public readonly record struct BotEnemy(ushort PlayerId, Vector3 Position, bool Crouching, bool Shielded = false);

/// <param name="Use">Stand still there and hold the key for using things.</param>
/// <param name="Hold">Stay there and fight, without going after anybody who gets out of sight.</param>
/// <param name="Hurry">Runs there whatever happens and only shoots on the way. Without <paramref name="Hold"/> it means nothing.</param>
public sealed record BotGoal(Vector3 Position, float Radius, bool Use, bool Hold = false, bool Hurry = false);

/// <summary>Everything a bot knows in one moment.</summary>
public readonly record struct BotView(double Time, PlayerState State, IReadOnlyList<BotEnemy> Enemies, bool Blind);

public readonly record struct BotCommand(InputButtons Buttons, float Yaw, float Pitch, byte Slot);

/// <summary>Turns what a bot perceives into the same inputs a player would give. Has no other influence on the game.</summary>
public sealed class BotBrain(NavGrid grid, GameMap map, WeaponCatalog weapons, BotSkill skill, int seed)
{
    private NavGrid m_Grid = grid;
    private GameMap m_Map = map;

    /// <summary>A wall was blown open, or stands again. The way is searched again.</summary>
    public void UseMap(NavGrid ways, GameMap changed)
    {
        (m_Grid, m_Map, m_Replan) = (ways, changed, true);
    }

    /// <summary>The host can change it at any time.</summary>
    public BotSkill Skill { get; set; } = skill;

    /// <summary>Only hits at the head count.</summary>
    public bool HeadsOnly { get; set; }

    /// <summary>Explosions of grenades and launchers reach so many times further than usual.</summary>
    public float BlastFactor { get; set; } = 1;

    /// <summary>Dropped magazines are lost with their rounds, so nobody reloads that early.</summary>
    public bool SavesRounds { get; set; }

    /// <summary>Places of the living team mates. Nobody throws fire at their feet.</summary>
    public IReadOnlyList<Vector3> Friends { get; set; } = [];

    /// <summary>When this bot last decided to throw a grenade.</summary>
    public double GrenadeAt { get; private set; } = double.NegativeInfinity;

    /// <summary>The same for its whole team, or only for itself if there are none.</summary>
    public double TeamGrenadeAt { get; set; } = double.NegativeInfinity;

    /// <summary>What lies lower is under water or soon will be. Nobody goes there on purpose.</summary>
    public float DryFrom { get; set; } = float.NegativeInfinity;

    /// <summary>A swimmer has to dive for a way that is so far below the surface, for example through a door.</summary>
    private const float DiveMeters = 2.2f;
    // One of so many ways leads through the crawlways of a map, if there is one near.
    private const int CrawlChance = 4;
    private const float CrawlAhead = 0.7f;

    /// <summary>Usual value. Bots shoot a little too high or low if the host changes it.</summary>
    private const float Gravity = 15;
    /// <summary>Share of the missing way a hand makes in a second.</summary>
    private const float HandSpeed = 14;
    private const double LongestStandSeconds = 6;
    private const double ShieldNoticeSeconds = 0.6;
    private const double ShieldRaisedSeconds = 4;
    private const float ShinHeight = 0.32f;

    /// <summary>With a shield a bot goes up to this distance, because its pistol is weak further away.</summary>
    private const float ShieldApproach = 7;

    /// <summary>Further than this nobody gets while reloading beside a shield.</summary>
    private const float CoverMeters = 6;
    private const float ForgetSeconds = 6;

    /// <summary>Fire spreads a little, grenades roll, and people walk on.</summary>
    private const float FireMargin = 3;

    /// <summary>With walls so close on half of the sides a place is narrow, and fire closes it.</summary>
    private const float NarrowMeters = 2.5f;
    private const int NarrowSides = 4;

    /// <summary>How much rather fire is taken where it does the most.</summary>
    private const int FireShare = 3;
    private const float StuckSeconds = 0.7f;
    private const float LongestIdleSeconds = 6;
    private const float CornerReached = 0.45f;

    // Parts of the height of a target: where the chest is, and how far above it the aim may wander.
    private const float ChestShare = 0.62f;
    private const float AboveChestShare = 0.08f;

    /// <summary>A place that moves less than this is still roughly in the same direction.</summary>
    private const float NearbyMeters = 12;

    private readonly Random m_Random = new(seed);
    private List<Vector3>? m_Path;
    private int m_Corner;
    private bool m_Replan;
    private Vector3? m_Destination;
    private BotGoal? m_Goal;
    private Vector3? m_LastSeen;
    private double m_LastSeenAt = double.MinValue;
    private ushort m_Target;
    private double m_TargetSince;
    private bool m_AimAtHead;
    private double m_StrafeUntil;
    private int m_Strafe;
    private double m_BurstUntil;
    private double m_PauseUntil;
    private double m_NextPath;
    private double m_ProgressAt;
    private Vector3 m_ProgressPosition;
    private int m_StuckCount;
    private Vector3 m_Place;
    private double m_PlaceSince;
    private double m_TravelledAt;
    private double m_FreeUntil;
    private float m_FreeYaw;
    private double m_StoodSince;

    // Where the target would be hit exactly, and how fast this direction turns.
    private Vector2 m_ExactAim;
    private Vector2 m_AimSpeed;
    private ushort m_AimedAt;
    private double m_DetourUntil;
    private double m_CenterUntil;
    private Vector3 m_Center;
    private Vector3 m_StoodPosition;
    private double m_JumpUntil;

    /// <summary>Where the opponent cannot see a bot whose shield is down for reloading, or null if there is nothing like that nearby.</summary>
    private Vector3? m_Cover;
    private bool m_CoverSearched;
    private double m_WatchUntil;
    private float m_WatchYaw;
    private double m_CrouchUntil;
    private bool m_Crawls;
    private double m_GrenadeUntil;
    private byte m_GrenadeSlot;
    private Vector3 m_GrenadeMiss;
    private bool m_FirePressed;
    private double m_LastTime;
    private float m_Yaw;
    private float m_Pitch;
    private bool m_Started;

    /// <summary>Order of the mode. Without one the bot walks around looking for opponents.</summary>
    public BotGoal? Goal
    {
        get => m_Goal;
        set
        {
            if (value != m_Goal)
            {
                // Somebody who follows another one walks on until the new way is known, instead of standing still each time.
                m_Replan = value is not null && m_Goal is not null && Vector3.Distance(value.Position, m_Goal.Position) < NearbyMeters;
                m_Goal = value;
                m_Destination = null;
                m_Path = m_Replan ? m_Path : null;
                m_NextPath = m_Replan ? m_NextPath : 0;
            }
        }
    }

    /// <summary>True if the bot needs a new way. Searching is expensive, so the server spreads it over several ticks.</summary>
    public bool WantsPath { get; private set; }

    /// <summary>A new life at another place.</summary>
    public void Restart()
    {
        m_Path = null;
        m_Destination = null;
        m_LastSeen = null;
        m_Target = 0;
        m_Started = false;
        m_GrenadeUntil = 0;
        m_StuckCount = 0;
        (m_Cover, m_CoverSearched) = (null, false);
    }

    /// <summary>Shots and explosions make bots curious.</summary>
    public void Hear(Vector3 position, double time)
    {
        if (!Skill.Clumsy && m_Target == 0 && (m_LastSeen is null || time - m_LastSeenAt > 2) && (Skill.Fearless || m_Random.Next(3) > 0))
        {
            m_LastSeen = position;
            m_LastSeenAt = time - (ForgetSeconds / 2);
        }
    }

    /// <summary>Takes every crawlway there is, for tests.</summary>
    public bool AlwaysCrawls { get; init; }

    public void SearchPath(in PlayerState state, double time)
    {
        WantsPath = false;
        m_Replan = false;
        m_NextPath = time + 0.6 + (m_Random.NextDouble() * 0.6);
        if (m_Destination is null && m_Grid.HasCrawlways)
        {
            m_Crawls = AlwaysCrawls || m_Random.Next(CrawlChance) == 0;
        }

        Vector3 destination = m_Destination ?? ChooseDestination(state, time);
        m_Destination = destination;
        m_Path = m_Grid.FindPath(state.Position, destination, m_Crawls);
        m_Corner = 1;
        if (m_Path is null)
        {
            m_Destination = null;
        }
    }

    public BotCommand Think(in BotView view)
    {
        PlayerState state = view.State;
        double time = view.Time;
        float delta = (float)Math.Clamp(time - m_LastTime, 0.001, 0.1);
        m_LastTime = time;
        if (!m_Started)
        {
            m_Started = true;
            (m_Yaw, m_Pitch) = (state.Yaw, 0);
            (m_ProgressAt, m_ProgressPosition) = (time, state.Position);
        }

        Weapon weapon = weapons[state.Active.Weapon];
        if (m_CoverSearched && !ReloadsBesideShield(state))
        {
            LeaveCover(time);
        }

        BotEnemy? enemy = view.Blind ? null : ChooseTarget(view, state);
        if (enemy is not null && time - m_StoodSince > LongestStandSeconds * 1.5 && Vector3.Distance(state.Position, m_StoodPosition) <= 1)
        {
            // The opponent is behind a window or a pit, the straight way does not lead there. Take the real one for a moment.
            m_DetourUntil = time + 2.5;
            (m_StoodSince, m_Path, m_Destination, m_NextPath) = (time, null, enemy.Value.Position, time);
        }

        enemy = time < m_DetourUntil ? null : enemy;
        BotCommand command = m_GrenadeUntil > time ? ThrowGrenade(state, time, delta)
            : enemy is BotEnemy target ? Fight(state, weapon, target, time, delta)
            : Travel(state, weapon, time, delta);
        if (state.Frozen)
        {
            command = command with { Buttons = command.Buttons & InputButtons.Reload };
        }

        if (ShieldHandling.Of(state, weapons) is not null && !state.ShieldKeyHeld)
        {
            // Lowered it is quicker to walk with.
            bool danger = enemy is not null || view.Blind || time - m_LastSeenAt < ShieldRaisedSeconds;
            // During a reload the key breaks it off. That is only worth it with rounds left to shoot with.
            bool changes = danger == state.ShieldLowered && (state.ReloadTicks == 0 || (danger && state.Active.Magazine > 0));
            command = command with { Buttons = command.Buttons | (changes ? InputButtons.Shield : InputButtons.None) };
        }

        if (state.Swims)
        {
            command = command with { Buttons = Swim(state, command.Buttons) };
        }

        if (IsCrawlwayNear(state))
        {
            command = command with { Buttons = (command.Buttons | InputButtons.Crouch) & ~InputButtons.Jump };
        }

        return view.Blind ? command with { Buttons = command.Buttons & ~InputButtons.Fire } : command;
    }

    // ---------- Fighting ----------

    private BotEnemy? ChooseTarget(in BotView view, in PlayerState state)
    {
        BotEnemy? best = null;
        float bestDistance = float.MaxValue;
        foreach (BotEnemy enemy in view.Enemies)
        {
            // Rather stay with one opponent than jump between two at the same distance.
            float distance = Vector3.Distance(enemy.Position, state.Position) * (enemy.PlayerId == m_Target ? 0.7f : 1);
            if (distance < bestDistance)
            {
                (best, bestDistance) = (enemy, distance);
            }
        }

        if (best is BotEnemy target)
        {
            if (target.PlayerId != m_Target)
            {
                m_Target = target.PlayerId;
                // Quicker if something was expected there.
                bool expected = view.Time - m_LastSeenAt < 1.5;
                m_TargetSince = view.Time + (Skill.ReactionSeconds * (expected ? 0.5f : 1) * (0.8 + (m_Random.NextDouble() * 0.5)));
                m_AimAtHead = HeadsOnly || m_Random.NextDouble() < Skill.HeadShare;
            }

            m_LastSeen = target.Position;
            m_LastSeenAt = view.Time;
        }
        else if (m_Target != 0)
        {
            m_Target = 0;
            MaybeThrowGrenade(state, view.Time);
            m_LastSeen = Skill.Clumsy && m_GrenadeUntil <= view.Time ? null : m_LastSeen;
        }

        return best;
    }

    private BotCommand Fight(in PlayerState state, Weapon weapon, in BotEnemy enemy, double time, float delta)
    {
        float height = enemy.Crouching ? PlayerState.CrouchingHeight : PlayerState.StandingHeight;
        // Bullets do not get through a shield, but most of the legs are below it. It takes a moment to notice that.
        bool shielded = enemy.Shielded && time - m_TargetSince > ShieldNoticeSeconds;
        float aimHeight = shielded && !enemy.Crouching && !HeadsOnly ? ShinHeight : m_AimAtHead ? height - 0.17f : height * ChestShare;
        Vector3 point = enemy.Position + new Vector3(0, aimHeight, 0);
        Vector3 way = point - state.EyePosition;
        float distance = MathF.Max(way.Length(), 0.1f);
        if (weapon.Projectile is ProjectileInfo thrown)
        {
            // It flies in an arc. What explodes only has to land at the feet.
            point = thrown.Radius > 0 ? enemy.Position + new Vector3(0, 0.3f, 0) : point;
            float seconds = distance / thrown.Speed;
            way = point - state.EyePosition + new Vector3(0, 0.5f * Gravity * thrown.Gravity * seconds * seconds, 0);
            distance = MathF.Max(way.Length(), 0.1f);
        }

        // The aim wanders around the target and gets steadier the longer it is in view.
        float calm = Skill.Clumsy ? 1 : 1 / (1 + (MathF.Max(0, (float)(time - m_TargetSince)) * 0.9f));
        float error = Skill.AimErrorDegrees * (0.35f + (0.65f * calm)) * MathF.PI / 180;
        float t = (float)(time % 1000);
        // Following a moving target the hand is always a little late. The better a bot is, the more it aims ahead.
        var exact = new Vector2(MathF.Atan2(-way.X, -way.Z), MathF.Asin(Math.Clamp(way.Y / distance, -1, 1)));
        var moved = new Vector2(MathF.IEEERemainder(exact.X - m_ExactAim.X, MathF.Tau), exact.Y - m_ExactAim.Y);
        m_AimSpeed = m_AimedAt == enemy.PlayerId && moved.Length() < 0.2f ? Vector2.Lerp(m_AimSpeed, moved / delta, 0.2f) : Vector2.Zero;
        (m_ExactAim, m_AimedAt) = (exact, enemy.PlayerId);
        exact += m_AimSpeed * ((1 / HandSpeed) + delta) * Skill.Lead;
        float yaw = exact.X + (error * ((0.7f * MathF.Sin((t * 2.3f) + seed)) + (0.3f * MathF.Sin((t * 5.9f) + (seed * 2)))));
        float pitch = exact.Y + (error * 0.6f * MathF.Sin((t * 3.1f) + (seed * 3)));
        Vector2 recoil = state.RecoilOffset * 0.7f;
        if (!m_AimAtHead && !HeadsOnly)
        {
            // Whoever goes for the chest does not let the weapon climb to the head: most headshots of bots were such accidents.
            pitch = MathF.Min(pitch, exact.Y + (height * AboveChestShare / distance));
            recoil.Y = state.RecoilOffset.Y;
        }

        float off = TurnTowards(yaw - recoil.X, pitch - recoil.Y, delta, 1);

        InputButtons buttons = InputButtons.None;
        byte slot = BestSlot(state, distance);
        bool melee = weapon.Class == WeaponClass.Melee;
        if (((weapon.HasZoom && distance > 7) || (weapon.CanAim && distance > 14)) && state.ReloadTicks == 0)
        {
            buttons |= InputButtons.Zoom;
        }

        bool ready = time >= m_TargetSince && off < MathF.Atan(0.42f / distance) + 0.01f && (!weapon.HasZoom || state.Zoomed || distance <= 7);
        if (melee ? distance < weapon.Range + 0.3f : ready && !weapon.IsGrenade && distance < weapon.Range)
        {
            buttons |= PullTrigger(weapon, WeaponHandling.FireModeOf(state, weapon), distance, time);
        }
        else
        {
            m_FirePressed = false;
        }

        if (Vector3.Distance(state.Position, m_StoodPosition) > 1)
        {
            (m_StoodSince, m_StoodPosition) = (time, state.Position);
        }

        // Whoever has to be somewhere needs to know the way, also while shooting.
        WantsPath |= m_Goal is { Hold: true } place && (m_Path is null || m_Replan) && time >= m_NextPath && Vector3.Distance(place.Position, state.Position) > place.Radius;
        Vector3? hurry = m_Goal is { Hurry: true } ? NextStepToGoal(state) : null;

        // Two who cannot hit each other from where they are would otherwise stand there forever.
        bool stands = time - m_StoodSince > LongestStandSeconds;
        // With a shotgun only close shots count. Whoever guards a place lets the others come.
        bool guards = m_Goal is { Hold: true };
        if (hurry is Vector3 ahead)
        {
            m_CrouchUntil = 0;
            buttons |= Towards(state, ahead) | CheckProgress(state, ahead, time);
        }
        else if (melee || stands || distance > 45 || distance > weapon.Range * 0.8f || (weapon.Class == WeaponClass.Shotgun && !guards && distance > weapon.HalfDamageMeters))
        {
            buttons |= Towards(state, enemy.Position);
        }
        else if (ReloadsBesideShield(state) && StepToCover(state, enemy, time) is Vector3 cover)
        {
            m_CrouchUntil = 0;
            buttons |= Towards(state, cover);
        }
        else if (ShieldHandling.Of(state, weapons) is not null && distance > ShieldApproach && state.ReloadTicks == 0)
        {
            buttons |= Towards(state, enemy.Position);
        }
        else
        {
            if (shielded && enemy.Crouching)
            {
                // Nothing is open from the front, so around it, always in the same direction.
                (m_Strafe, m_StrafeUntil, m_CrouchUntil) = (seed % 2 == 0 ? 1 : -1, time + 0.5, 0);
                buttons |= distance > 5 ? InputButtons.Forward : InputButtons.None;
            }

            if (time > m_StrafeUntil)
            {
                m_StrafeUntil = time + 0.35 + (m_Random.NextDouble() * 0.8);
                // Accurate shots at a distance need a stand, close ones a moving target.
                m_Strafe = Skill.Clumsy || (distance > 14 && m_Random.Next(3) > 0) ? 0 : m_Random.Next(3) - 1;
                m_CrouchUntil = !Skill.Clumsy && distance > 12 && m_Random.Next(4) == 0 ? m_StrafeUntil : 0;
            }

            // Whoever has a place to take goes on while shooting, only now and then with a step aside.
            if (m_Strafe >= 0 && NextStepToGoal(state) is Vector3 step)
            {
                (m_CrouchUntil, buttons) = (0, buttons | Towards(state, step));
            }
            else
            {
                buttons |= m_Strafe < 0 ? InputButtons.Left : m_Strafe > 0 ? InputButtons.Right : InputButtons.None;
            }

            buttons |= time < m_CrouchUntil ? InputButtons.Crouch : InputButtons.None;
        }

        if (hurry is null)
        {
            (m_ProgressAt, m_ProgressPosition) = (time, state.Position);
        }

        return new BotCommand(buttons, m_Yaw, m_Pitch, slot);
    }

    private bool ReloadsBesideShield(in PlayerState state) => state.ReloadTicks > 0 && ShieldHandling.Of(state, weapons) is not null;

    /// <summary>Next corner on the way out of sight while the shield is down, or null if nothing is near enough.</summary>
    private Vector3? StepToCover(in PlayerState state, in BotEnemy enemy, double time)
    {
        // Arrived and still in sight: the opponent has moved, so another place is needed.
        bool arrived = m_Cover is not null && m_Path is not null && m_Corner >= m_Path.Count && time >= m_NextPath;
        if (!m_CoverSearched || arrived)
        {
            m_CoverSearched = true;
            m_Cover = FindCover(state, enemy);
            if (m_Cover is not null)
            {
                (m_Destination, m_Path, m_NextPath) = (m_Cover, null, time);
            }
        }

        if (m_Cover is null || (m_Path is null && m_Destination != m_Cover))
        {
            return null;
        }

        WantsPath |= m_Path is null && time >= m_NextPath;
        // The last step is what counts here, half a meter earlier the bot is still in sight.
        while (m_Path is not null && m_Corner < m_Path.Count
            && Vector3.Distance(m_Path[m_Corner] with { Y = state.Position.Y }, state.Position) < (m_Corner + 1 < m_Path.Count ? CornerReached : 0.12f))
        {
            m_Corner++;
        }

        return m_Path is not null && m_Corner < m_Path.Count ? m_Path[m_Corner] : null;
    }

    private Vector3? FindCover(in PlayerState state, in BotEnemy enemy)
    {
        Vector3 from = state.Position;
        Vector3 eye = enemy.Position + new Vector3(0, PlayerState.StandingHeight - PlayerState.EyeBelowTop, 0);
        var chest = new Vector3(0, PlayerState.StandingHeight * 0.6f, 0);
        var head = new Vector3(0, PlayerState.StandingHeight * 0.92f, 0);
        // With a little room, because neither of the two stands still.
        Vector3 way = from - enemy.Position;
        Vector3 aside = new Vector3(way.Z, 0, -way.X) * (0.5f / MathF.Max(0.1f, new Vector2(way.X, way.Z).Length()));
        foreach (Vector3 place in m_Grid.Places
            .Where(place => place.Y > DryFrom && MathF.Abs(place.Y - from.Y) < 1.5f && Vector3.DistanceSquared(place, from) < CoverMeters * CoverMeters)
            .OrderBy(place => Vector3.DistanceSquared(place, from)))
        {
            if (IsHidden(eye - aside, place) && IsHidden(eye + aside, place))
            {
                return place;
            }
        }

        return null;

        bool IsHidden(Vector3 viewer, Vector3 place) => !m_Map.IsFreeLine(viewer, place + chest - viewer) && !m_Map.IsFreeLine(viewer, place + head - viewer);
    }

    /// <summary>The weapon is loaded, so the usual plans count again.</summary>
    private void LeaveCover(double time)
    {
        if (m_Cover is not null)
        {
            (m_Path, m_Destination, m_NextPath) = (null, null, time);
        }

        (m_Cover, m_CoverSearched) = (null, false);
    }

    /// <summary>Next corner on the way to a place that has to be held, or null if the bot is there already or knows no way.</summary>
    private Vector3? NextStepToGoal(in PlayerState state)
    {
        if (m_Goal is not { Hold: true } goal || m_Path is null || Vector3.Distance(goal.Position, state.Position) <= goal.Radius)
        {
            return null;
        }

        while (m_Corner < m_Path.Count && Vector3.Distance(m_Path[m_Corner] with { Y = state.Position.Y }, state.Position) < CornerReached)
        {
            m_Corner++;
        }

        return m_Corner < m_Path.Count ? m_Path[m_Corner] : null;
    }

    private InputButtons PullTrigger(Weapon weapon, FireMode mode, float distance, double time)
    {
        if (Skill.Clumsy)
        {
            // One or two shots, then a long look at what happened.
            if (time >= m_PauseUntil)
            {
                m_BurstUntil = time + weapon.SpinUpSeconds + 0.15;
                m_PauseUntil = m_BurstUntil + 2 + (m_Random.NextDouble() * 3);
            }

            if (time > m_BurstUntil)
            {
                m_FirePressed = false;
                return InputButtons.None;
            }
        }

        if (mode != FireMode.Automatic)
        {
            // Released for one tick between two shots.
            m_FirePressed = !m_FirePressed;
            return m_FirePressed ? InputButtons.Fire : InputButtons.None;
        }

        if (!Skill.Clumsy && time > m_BurstUntil && time > m_PauseUntil)
        {
            float shots = distance < 9 ? 14 : distance < 22 ? 5 : 3;
            m_BurstUntil = time + weapon.SpinUpSeconds + (shots * 60 / weapon.FireRateRpm * (0.7 + (m_Random.NextDouble() * 0.6)));
            m_PauseUntil = m_BurstUntil + (distance < 9 ? 0.12 : 0.3 + (m_Random.NextDouble() * 0.25));
        }

        return time <= m_BurstUntil ? InputButtons.Fire : InputButtons.None;
    }

    /// <summary>Best weapon that still has ammunition. Changing is quicker than reloading when somebody is close.</summary>
    private byte BestSlot(in PlayerState state, float distance)
    {
        WeaponSlot primary = state.Primary;
        if (ShieldHandling.Of(state, weapons) is not null)
        {
            bool canShoot = WeaponHandling.CanHold(state, weapons, 2) && state.Secondary.Magazine + state.Secondary.Reserve > 0;
            return canShoot && distance > weapons[primary.Weapon].Range * 0.9f ? (byte)2 : (byte)1;
        }

        // Not with something that explodes when somebody is right in front.
        bool tooClose = !primary.IsEmpty && weapons[primary.Weapon].Projectile is { Radius: > 0 } blast && distance < (blast.Radius * BlastFactor) + 1.5f;
        // From far away a shotgun only scratches. The way back is shorter, otherwise the hands would never rest.
        bool tooFar = !primary.IsEmpty && weapons[primary.Weapon] is { Class: WeaponClass.Shotgun } shotgun && !state.Secondary.IsEmpty && state.Secondary.Magazine > 0
            && distance > shotgun.HalfDamageMeters * (state.ActiveSlot == 2 ? 1.5f : 2);
        if (!primary.IsEmpty && !tooClose && !tooFar && (primary.Magazine > 0 || (primary.Reserve > 0 && distance > 12)))
        {
            return 1;
        }

        return !state.Secondary.IsEmpty && state.Secondary.Magazine + state.Secondary.Reserve > 0 ? (byte)2 : (byte)3;
    }

    private void MaybeThrowGrenade(in PlayerState state, double time)
    {
        if (m_LastSeen is not Vector3 seen || time - TeamGrenadeAt < Skill.GrenadePauseSeconds || m_Random.NextDouble() >= Skill.GrenadeShare)
        {
            return;
        }

        (float sin, float cos) = MathF.SinCos((float)m_Random.NextDouble() * MathF.Tau);
        Vector3 miss = new Vector3(sin, 0, cos) * (Skill.GrenadeMissMeters * MathF.Sqrt((float)m_Random.NextDouble()));
        Vector3 place = seen + miss;
        float distance = Vector3.Distance(place, state.Position);
        if (distance is <= 9 or >= 26)
        {
            return;
        }

        byte chosen = 0;
        int chances = 0;
        for (byte slot = WeaponHandling.FirstGrenadeSlot; slot <= WeaponHandling.LastSlot; slot++)
        {
            WeaponSlot content = state.SlotAt(slot);
            if (content.IsEmpty || content.Magazine == 0 || weapons[content.Weapon].Grenade is not GrenadeInfo grenade || grenade.Effect is GrenadeEffect.Smoke or GrenadeEffect.Decoy)
            {
                continue;
            }

            if (grenade.Effect == GrenadeEffect.Explosion && distance <= (grenade.Radius * BlastFactor) + 0.5f)
            {
                // It would reach the bot itself.
                continue;
            }

            bool fire = grenade.Effect == GrenadeEffect.Fire;
            if (fire && !IsGoodForFire(place, grenade.Radius))
            {
                continue;
            }

            int share = fire && (IsNarrow(place) || IsGuarded(place, grenade.Radius)) ? FireShare : 1;
            chances += share;
            chosen = m_Random.Next(chances) < share ? slot : chosen;
        }

        if (chosen > 0)
        {
            (m_GrenadeSlot, m_GrenadeUntil, m_GrenadeMiss) = (chosen, time + 1.4, miss);
            GrenadeAt = TeamGrenadeAt = time;
        }
    }

    /// <summary>Not where team mates are, and not where the bot itself has something to do.</summary>
    private bool IsGoodForFire(Vector3 place, float radius) =>
        Friends.All(friend => Vector3.Distance(friend, place) > radius + FireMargin)
        && (m_Goal is not { Use: true } goal || Vector3.Distance(goal.Position, place) > radius + FireMargin);

    /// <summary>Somebody is at the place that the bot keeps an eye on, for example at the charge.</summary>
    private bool IsGuarded(Vector3 place, float radius) => m_Goal is { Hold: true, Use: false } goal && Vector3.Distance(goal.Position, place) < radius + goal.Radius;

    private bool IsNarrow(Vector3 place)
    {
        int walls = 0;
        for (int i = 0; i < 8; i++)
        {
            (float sin, float cos) = MathF.SinCos(i * MathF.PI / 4);
            walls += m_Map.IsFreeLine(place + new Vector3(0, 1, 0), new Vector3(sin, 0, cos) * NarrowMeters) ? 0 : 1;
        }

        return walls >= NarrowSides;
    }

    private BotCommand ThrowGrenade(in PlayerState state, double time, float delta)
    {
        if (m_LastSeen + m_GrenadeMiss is Vector3 place && weapons[state.SlotAt(m_GrenadeSlot).Weapon].Grenade is { Effect: GrenadeEffect.Fire } burning && !IsGoodForFire(place, burning.Radius))
        {
            // Somebody walked in there in the meantime.
            m_GrenadeUntil = 0;
            return new BotCommand(InputButtons.None, m_Yaw, m_Pitch, BestSlot(state, Vector3.Distance(place, state.Position)));
        }

        Vector3 way = (m_LastSeen + m_GrenadeMiss ?? state.Position + new Vector3(0, 0, 1)) - state.EyePosition;
        float distance = new Vector2(way.X, way.Z).Length();
        float miss = Skill.Clumsy ? Skill.AimErrorDegrees * MathF.PI / 180 * (seed % 2 == 0 ? 1 : -1) : 0;
        float off = TurnTowards(MathF.Atan2(-way.X, -way.Z) + miss, Math.Clamp(distance * 0.014f, 0.05f, 0.5f), delta, 1);
        bool holds = state.ActiveSlot == m_GrenadeSlot;
        bool fire = holds && state.CooldownTicks == 0 && off < 0.08f;
        if (fire || state.SlotAt(m_GrenadeSlot).IsEmpty)
        {
            m_GrenadeUntil = 0;
        }

        return new BotCommand(fire ? InputButtons.Fire : InputButtons.None, m_Yaw, m_Pitch, m_GrenadeSlot);
    }

    // ---------- Moving ----------

    /// <summary>In a crawlway, or right in front of one that the way leads into.</summary>
    private bool IsCrawlwayNear(in PlayerState state)
    {
        if (!m_Grid.HasCrawlways)
        {
            return false;
        }

        if (m_Grid.IsLow(state.Position))
        {
            return true;
        }

        if (m_Path is null || m_Corner >= m_Path.Count)
        {
            return false;
        }

        Vector3 way = m_Path[m_Corner] - state.Position;
        float length = new Vector2(way.X, way.Z).Length();
        return m_Grid.IsLow(length < CrawlAhead ? m_Path[m_Corner] : state.Position + (way * (CrawlAhead / length)));
    }

    /// <summary>At the surface, unless the way leads through something below it.</summary>
    private InputButtons Swim(in PlayerState state, InputButtons buttons)
    {
        buttons &= ~(InputButtons.Crouch | InputButtons.Jump | InputButtons.Walk);
        bool dives = m_Path is not null && m_Corner < m_Path.Count && state.WaterLevel - m_Path[m_Corner].Y > DiveMeters
            && !m_Map.IsFreeLine(state.EyePosition, m_Path[m_Corner] with { Y = state.EyePosition.Y } - state.EyePosition);
        float height = dives ? state.Position.Y - m_Path![m_Corner].Y : 0;
        return !dives || height < 0.2f ? buttons | InputButtons.Jump : height > 0.6f ? buttons | InputButtons.Crouch : buttons;
    }

    private Vector3 ChooseDestination(in PlayerState state, double time)
    {
        bool remembers = m_LastSeen is not null && time - m_LastSeenAt < ForgetSeconds && m_LastSeen.Value.Y > DryFrom;
        if (m_Goal is BotGoal goal && (goal.Use || goal.Hold || !remembers))
        {
            return goal.Position;
        }

        if (remembers)
        {
            return m_LastSeen!.Value;
        }

        // Far places are more interesting, otherwise bots would stay in their corner.
        Vector3 best = state.Position;
        for (int i = 0; i < 4; i++)
        {
            Vector3 candidate = m_Grid.Places[m_Random.Next(m_Grid.Places.Count)];
            if (candidate.Y > DryFrom && Vector3.DistanceSquared(candidate, state.Position) > Vector3.DistanceSquared(best, state.Position))
            {
                best = candidate;
            }
        }

        return best;
    }

    private BotCommand Travel(in PlayerState state, Weapon weapon, double time, float delta)
    {
        m_FirePressed = false;
        InputButtons buttons = InputButtons.None;
        WeaponSlot active = state.Active;
        if (weapon.Magazine > 0 && !weapon.IsGrenade && active.Magazine < weapon.Magazine * (SavesRounds ? 0.2f : 0.45f) && active.Reserve > 0 && time - m_LastSeenAt > 1.2)
        {
            buttons |= InputButtons.Reload;
        }

        byte slot = BestSlot(state, 100);
        if (m_Goal is BotGoal goal && Vector3.Distance(goal.Position with { Y = state.Position.Y }, state.Position) <= goal.Radius
            && MathF.Abs(goal.Position.Y - state.Position.Y) < 1.5f && (goal.Use || goal.Hold || time - m_LastSeenAt > 2))
        {
            if (goal.Hold && m_LastSeen is Vector3 lost && time - m_LastSeenAt < 2)
            {
                // Whoever got out of sight will most likely come back there.
                (m_WatchYaw, m_WatchUntil) = (MathF.Atan2(state.Position.X - lost.X, state.Position.Z - lost.Z), time + 1.5);
            }

            m_Path = null;
            m_Destination = null;
            (m_ProgressAt, m_ProgressPosition) = (time, state.Position);
            return goal.Use ? UseSomething(state, goal, buttons, slot, delta) : KeepWatch(state, buttons, slot, time, delta);
        }

        if (BreakFree(state, buttons, slot, time) is BotCommand free)
        {
            return free;
        }

        if (time < m_CenterUntil && MathF.Abs(m_Center.Y - state.Position.Y) < 0.6f)
        {
            float off = new Vector2(m_Center.X - state.Position.X, m_Center.Z - state.Position.Z).Length();
            if (off > 0.04f)
            {
                // Slowly at the end: in a narrow opening a few centimeters decide.
                return new BotCommand(buttons | Towards(state, m_Center) | (off < 0.3f ? InputButtons.Walk : InputButtons.None), m_Yaw, m_Pitch, slot);
            }

            (m_CenterUntil, m_Path, m_NextPath) = (0, null, time);
        }

        if (m_Cover is not null && m_Path is not null && m_Corner >= m_Path.Count)
        {
            // Out of sight, and the shield is still down.
            (m_PlaceSince, m_ProgressAt, m_ProgressPosition) = (time, time, state.Position);
            return KeepWatch(state, buttons, slot, time, delta);
        }

        if (m_Path is null || m_Corner >= m_Path.Count)
        {
            m_Destination = m_Path is not null ? null : m_Destination;
            if (m_Path is not null && m_LastSeen is not null && time - m_LastSeenAt > 1)
            {
                // Nobody there any more.
                m_LastSeen = null;
            }

            m_Path = null;
            WantsPath = time >= m_NextPath;
            return KeepWatch(state, buttons, slot, time, delta);
        }

        WantsPath |= m_Replan && time >= m_NextPath;
        Vector3 corner = m_Path[m_Corner];
        var way = new Vector2(corner.X - state.Position.X, corner.Z - state.Position.Z);
        // Somebody who turns too early misses the lower end of a stair, or stays on the edge from which the way leads down.
        bool climbs = m_Corner + 1 < m_Path.Count && m_Path[m_Corner + 1].Y > corner.Y + 0.1f;
        bool drops = state.OnGround && state.Position.Y - corner.Y > 0.6f;
        bool last = m_Corner + 1 >= m_Path.Count;
        if (way.Length() < (drops ? 0.08f : climbs ? 0.2f : CornerReached))
        {
            if (drops || last || way.Length() < 0.08f || m_Grid.CanWalkStraight(state.Position, m_Path[m_Corner + 1]))
            {
                m_Corner++;
                return new BotCommand(buttons | InputButtons.Forward, m_Yaw, m_Pitch, slot);
            }

            // A tight turn, for example into a door: slowly to the exact place.
            buttons |= InputButtons.Walk;
        }

        // Look where it goes next, or to the place where somebody disappeared.
        Vector3 ahead = m_LastSeen is Vector3 seen && time - m_LastSeenAt < 2.5 ? seen + new Vector3(0, 1.2f, 0)
            : m_Path[Math.Min(m_Corner + 1, m_Path.Count - 1)] + new Vector3(0, 1.5f, 0);
        Vector3 look = ahead - state.EyePosition;
        if (new Vector2(look.X, look.Z).Length() < 1.5f)
        {
            look = new Vector3(way.X, 0, way.Y);
        }

        TurnTowards(MathF.Atan2(-look.X, -look.Z), Math.Clamp(MathF.Atan2(look.Y, new Vector2(look.X, look.Z).Length()), -0.5f, 0.5f), delta, 0.45f);
        buttons |= Towards(state, corner);
        buttons |= CheckProgress(state, corner, time);

        return new BotCommand(buttons, m_Yaw, m_Pitch, slot);
    }

    /// <summary>The last resort of a bot that has been at one place for a long time without a reason: off into any free direction, then a new plan.</summary>
    private BotCommand? BreakFree(in PlayerState state, InputButtons buttons, byte slot, double time)
    {
        if (time - m_TravelledAt > 1 || Vector3.Distance(state.Position with { Y = 0 }, m_Place with { Y = 0 }) > 1)
        {
            (m_PlaceSince, m_Place) = (time, state.Position);
        }

        m_TravelledAt = time;
        if (time - m_PlaceSince > LongestIdleSeconds)
        {
            (m_PlaceSince, m_FreeUntil, m_FreeYaw) = (time - (LongestIdleSeconds / 2), time + 0.9, m_Random.NextSingle() * MathF.Tau);
            (m_Path, m_Destination, m_LastSeen, m_CenterUntil, m_NextPath) = (null, null, null, 0, time + 0.9);
        }

        if (time >= m_FreeUntil)
        {
            return null;
        }

        buttons |= Towards(state, state.Position + PlayerState.DirectionFromAngles(m_FreeYaw, 0));
        return new BotCommand(time < m_FreeUntil - 0.6 ? buttons | InputButtons.Jump : buttons, m_Yaw, m_Pitch, slot);
    }

    private InputButtons CheckProgress(in PlayerState state, Vector3 corner, double time)
    {
        // Jumping on the spot is no progress.
        if (Vector3.Distance(state.Position with { Y = 0 }, m_ProgressPosition with { Y = 0 }) > 0.5f)
        {
            (m_ProgressAt, m_ProgressPosition) = (time, state.Position);
            m_StuckCount = 0;
        }
        else if (time - m_ProgressAt > StuckSeconds)
        {
            m_ProgressAt = time;
            m_JumpUntil = time + 0.15;
            // Caught on an edge: back to the middle of the nearest free place, and plan again from there.
            m_Center = m_Grid.NearestPlace(state.Position) ?? state.Position;
            m_CenterUntil = time + 0.6;
            if (++m_StuckCount >= 2)
            {
                // Somebody or something is in the way. Try another one.
                m_Path = null;
                m_Destination = m_StuckCount >= 4 ? null : m_Destination;
                m_NextPath = time;
            }
        }

        bool ledge = corner.Y - state.Position.Y > 0.5f && new Vector2(corner.X - state.Position.X, corner.Z - state.Position.Z).Length() < 1.3f;
        return time < m_JumpUntil || (state.OnGround && (ledge || (corner.Y > state.Position.Y + 0.1f && IsLedgeAhead(state, corner)))) ? InputButtons.Jump : InputButtons.None;
    }

    /// <summary>Something that is too high for a step, but low enough for a jump.</summary>
    private bool IsLedgeAhead(in PlayerState state, Vector3 corner)
    {
        var way = new Vector3(corner.X - state.Position.X, 0, corner.Z - state.Position.Z);
        if (way.Length() < 0.05f)
        {
            return false;
        }

        Vector3 next = state.Position + (Vector3.Normalize(way) * 0.3f);
        return !m_Map.IsFree(PlayerState.BoundsAt(next + new Vector3(0, PlayerState.StepHeight + 0.02f, 0), PlayerState.CrouchingHeight))
            && m_Map.IsFree(PlayerState.BoundsAt(next + new Vector3(0, 0.98f, 0), PlayerState.StandingHeight));
    }

    private BotCommand UseSomething(in PlayerState state, BotGoal goal, InputButtons buttons, byte slot, float delta)
    {
        Vector3 way = goal.Position - state.EyePosition;
        if (new Vector2(way.X, way.Z).Length() > 0.3f)
        {
            TurnTowards(MathF.Atan2(-way.X, -way.Z), -0.7f, delta, 0.5f);
        }

        return new BotCommand(buttons | InputButtons.Use | InputButtons.Crouch, m_Yaw, m_Pitch, slot);
    }

    /// <summary>Waits and looks into the directions from where somebody could come.</summary>
    private BotCommand KeepWatch(in PlayerState state, InputButtons buttons, byte slot, double time, float delta)
    {
        if (time > m_WatchUntil)
        {
            m_WatchUntil = time + 1.5 + (m_Random.NextDouble() * 2.5);
            float farthest = 0;
            for (int i = 0; i < 6; i++)
            {
                float yaw = m_Random.NextSingle() * MathF.Tau;
                float free = m_Map.FirstHit(state.EyePosition, PlayerState.DirectionFromAngles(yaw, 0), 60)?.Distance ?? 60;
                if (free > farthest)
                {
                    (farthest, m_WatchYaw) = (free, yaw);
                }
            }

            m_CrouchUntil = m_Random.Next(3) == 0 ? m_WatchUntil : 0;
        }

        TurnTowards(m_WatchYaw, 0, delta, 0.35f);
        return new BotCommand(time < m_CrouchUntil ? buttons | InputButtons.Crouch : buttons, m_Yaw, m_Pitch, slot);
    }

    /// <summary>Keys that lead to a point, whatever the bot is looking at.</summary>
    private InputButtons Towards(in PlayerState state, Vector3 target)
    {
        float angle = MathF.IEEERemainder(MathF.Atan2(state.Position.X - target.X, state.Position.Z - target.Z) - m_Yaw, MathF.Tau);
        int sector = (int)MathF.Round(angle / (MathF.PI / 4));
        return sector switch
        {
            0 => InputButtons.Forward,
            1 => InputButtons.Forward | InputButtons.Left,
            2 => InputButtons.Left,
            3 => InputButtons.Back | InputButtons.Left,
            -1 => InputButtons.Forward | InputButtons.Right,
            -2 => InputButtons.Right,
            -3 => InputButtons.Back | InputButtons.Right,
            _ => InputButtons.Back,
        };
    }

    /// <summary>Returns how far the view is still away from the wanted direction.</summary>
    private float TurnTowards(float yaw, float pitch, float delta, float hurry)
    {
        float yawWay = MathF.IEEERemainder(yaw - m_Yaw, MathF.Tau);
        float pitchWay = pitch - m_Pitch;
        float length = MathF.Sqrt((yawWay * yawWay) + (pitchWay * pitchWay));
        float limit = Skill.TurnDegreesPerSecond * MathF.PI / 180 * hurry * delta;
        // Slows down shortly before the end, like a hand.
        float share = length < 1e-5f ? 1 : MathF.Min(1, MathF.Min(limit / length, HandSpeed * delta));
        m_Yaw = MathF.IEEERemainder(m_Yaw + (yawWay * share), MathF.Tau);
        m_Pitch = Math.Clamp(m_Pitch + (pitchWay * share), -PlayerInput.MaxPitch, PlayerInput.MaxPitch);
        return length * (1 - share);
    }
}
