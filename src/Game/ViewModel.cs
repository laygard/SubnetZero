using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SubnetZero.Core;
using SubnetZero.ModApi;
using Aabb = Godot.Aabb;

namespace SubnetZero.Game;

/// <summary>What the view model needs to know in every frame.</summary>
/// <param name="Alpha">Share of the current tick that has already passed.</param>
/// <param name="Look">How far the view has turned since the last frame (yaw, pitch), without the recoil.</param>
/// <param name="Hidden">Nothing is held, for example after death or as an object.</param>
public readonly record struct ViewFrame(PlayerState State, Weapon Weapon, int TickRate, float Alpha, Vector2 Look, bool Hidden, MovementSettings? Rules = null)
{
    /// <summary>How long the reload takes that is going on.</summary>
    public float ReloadTicks => Mathf.Max(1, WeaponHandling.ReloadTicksOf(Weapon, State.Active.Magazine, Rules ?? new MovementSettings(), TickRate));
}

/// <summary>
/// The own weapon with both arms. All movement is calculated here from the state of the player, there are no clips.
/// Parts that a model does not have are simply not moved, so every model of a mod works.
/// </summary>
public sealed partial class ViewModel : Node3D
{
    private const float RaiseSeconds = 0.32f;
    private const float StepMeters = 2.1f;
    private const float NormalRunSpeed = 5.5f;
    private const float FurthestBack = 0.17f;

    private static readonly Vector3 m_Hip = new(0.17f, -0.2f, -0.5f);
    private static readonly Vector3 m_HipTurn = new(0, 0.03f, 0);

    /// <summary>Long weapons are held close to the eyes and near the middle, so that the arm at the front comes from below and only a short piece of it is seen.</summary>
    private static readonly Vector3 m_Close = new(0.105f, -0.175f, 0);
    private static readonly Vector3 m_CloseTurn = new(0.02f, 0.05f, -0.03f);

    /// <summary>How far away the wrist at the front is then, and how near the sights come at most. A scope would fill the picture otherwise.</summary>
    private const float CloseWrist = 0.48f;
    private const float CloseSight = 0.21f;

    // Weapons far in front of the eye would otherwise be blurred almost as a whole while aiming.
    private const float FarthestBlur = 0.34f;

    /// <summary>Hands that hold a weapon at a handle on top of it cannot come from below.</summary>
    private const float HighestSupport = 0.06f;

    private readonly MuzzleFlash m_Flash = new(isOwn: true);
    private readonly Node3D m_Weapon = new();
    private WeaponModel? m_Model;
    private HandMoves? m_Moves;
    private OwnArms? m_Bent;
    private MeshInstance3D? m_Dot;
    private Weapon? m_Shown;
    private CloseUp? m_CloseUp;
    private CloseUp? m_ArmsCloseUp;
    private Node3D? m_Arms;
    private bool m_InFist;
    private Vector3 m_Held = m_Hip;
    private Vector3? m_HeldClose;
    private float m_Closeness;
    private ArmPose? m_OtherArm;
    private Vector3 m_ArmsPlace, m_ArmsTurn;
    private ArmPose m_Arm;
    private Vector3? m_Forearm;
    private float m_Raise;
    private float m_Aim;
    private float m_Kick;
    private float m_KickShown;
    private float m_KickSide;
    private float m_Walked;
    private float m_Pace;
    private float m_Fall;
    private float m_Time;
    private float m_Bump;
    private Vector2 m_Sway;
    private float m_FreeHand;
    private float m_AtWeapon;
    private float m_BlowAge = 10;
    private bool m_OtherSide;
    private float m_ThrowAge = 10;

    /// <summary>An empty magazine leaves the weapon: a copy of it, its place, its middle and half of its thickness.</summary>
    public event Action<Node3D, Transform3D, Vector3, float>? MagazineFell;

    /// <summary>Several cases at once out of an opened weapon.</summary>
    public event Action<CaseKind, int, Vector3, Vector3>? CasesPoured;

    public WeaponModel? Model => m_Model;

    /// <summary>The hands have finished a reload early, because a round was still in the chamber. The rest of its sound does not fit any more.</summary>
    public bool HandsAreQuiet { get; private set; }

    /// <summary>The sound of the reload has a step here that the hands leave out.</summary>
    public bool HandsSkipStep => m_Moves?.SkipsStep == true;

    /// <summary>Where the hands are, for the check of the grips.</summary>
    public HandMoves? Moves => m_Moves;

    /// <summary>For the check of the arms.</summary>
    public OwnArms? Arms => m_Bent;

    /// <summary>For a shield on the other arm: the weapon moves to the side by this, and the left hand is not on it.</summary>
    public Vector3? Beside { get; set; }

    /// <summary>The shield on the other arm.</summary>
    public ShieldModel? Shield { get; set; }

    public override void _Ready()
    {
        AddChild(m_Weapon);
        m_Weapon.AddChild(m_Flash);
    }

    /// <summary>Another weapon comes from below.</summary>
    /// <param name="arms">Arms of the own figure, or null.</param>
    /// <param name="armsModel">The file they come from.</param>
    /// <param name="sharp">With the large pictures, as soon as they are loaded.</param>
    public void Equip(ModAssets assets, Weapon weapon, SkinInfo? skin, Node3D? arms, string? armsModel, bool sharp)
    {
        ulong start = Time.GetTicksUsec();
        m_Model?.QueueFree();
        (m_Bent, m_Moves, m_Dot) = (null, null, null);
        m_Shown = weapon;
        Heat = 0;
        m_Model = new WeaponModel(assets, weapon, skin) { KicksItself = false };
        m_Weapon.AddChild(m_Model);
        ShaderWarmUp.MarkWork(ref start, "the model of a weapon");
        m_CloseUp = sharp ? assets.CloseUpOf(weapon.Model) : null;
        m_ArmsCloseUp = sharp && arms is not null ? assets.CloseUpOf(armsModel) : null;
        m_Arms = arms;
        if (weapon.CanAim && weapon.Aim is { Dot: true, Lens: null })
        {
            m_Dot = new MeshInstance3D
            {
                Mesh = new SphereMesh { Radius = 0.0007f, Height = 0.0014f, RadialSegments = 8, Rings = 4 },
                MaterialOverride = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = new Color(1, 0.12f, 0.06f) },
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                Position = m_Model.Sight,
                Visible = false,
            };
            m_Model.AddChild(m_Dot);
        }

        ShaderWarmUp.MarkWork(ref start, "the large pictures of a weapon");
        WeaponHands? hands = WeaponHands.Load(assets, weapon, m_Model);
        ShaderWarmUp.MarkWork(ref start, "the grips of a weapon");
        if (hands is not null)
        {
            m_Moves = new HandMoves(m_Model, weapon, hands) { Layers = WorldView.ViewLayer };
            m_Moves.MagazineDropped += LoseMagazine;
            m_Moves.Bumped += strength => m_Bump = strength;
            m_Moves.CasesPoured += (kind, count, place, way) => CasesPoured?.Invoke(kind, count, m_Model.ToGlobal(place), (m_Model.GlobalBasis * way).Normalized());
        }

        m_Bent = arms is null ? null : new OwnArms(m_Model, weapon, hands, arms);
        ShaderWarmUp.MarkWork(ref start, "the arms at a weapon");
        // Arms of older mods only know the grip of a pistol. For them everything stays as it was.
        m_InFist = weapon.Slot == 3 && m_Bent?.KnowsBlades == true;
        // The stock of a long weapon lies at the shoulder, so the hand in front is never further away than an arm is long.
        m_Held = m_Hip + new Vector3(0, 0, m_Bent is null || hands?.Support is not HandPose support ? 0 : Mathf.Min(FurthestBack, OwnArms.TooFar(m_Hip + support.Place.Origin)));

        bool close = weapon.Slot == 1 && m_Bent is { IsStiff: false } && hands?.Support is { Place.Origin.Y: < HighestSupport };
        m_HeldClose = close ? m_Close with { Z = Mathf.Min(-CloseWrist - hands!.Support!.Place.Origin.Z, -CloseSight - m_Model.Sight.Z) } : null;
        m_Closeness = close ? 1 : 0;

        ShowCloseUp();

        m_PlayAge = NoTrick;
        m_Raise = 1;
        (m_Kick, m_KickShown, m_Aim, m_Bump) = (0, 0, 0, 0);
        (m_BlowAge, m_ThrowAge) = (10, 10);
        HandsAreQuiet = false;
    }

    /// <summary>The large pictures of the weapon and the arms are on, or there are none.</summary>
    public bool IsSharp => m_CloseUp is null && m_ArmsCloseUp is null;

    private void ShowCloseUp()
    {
        ulong start = Time.GetTicksUsec();
        if (m_CloseUp is not null && m_Model?.Body is Node3D body && m_CloseUp.Advance())
        {
            m_CloseUp.Dress(body);
            m_CloseUp = null;
        }

        if (m_ArmsCloseUp is not null && m_Arms is not null && m_ArmsCloseUp.Advance())
        {
            m_ArmsCloseUp.Dress(m_Arms);
            m_ArmsCloseUp = null;
        }

        ShaderWarmUp.MarkWork(ref start, "handing over large pictures");
    }

    /// <summary>Everything that starts with an own shot, blow or throw.</summary>
    public void Shoot(Weapon weapon)
    {
        StopPlaying();
        if (weapon.Class == WeaponClass.Melee)
        {
            m_BlowAge = 0;
            m_OtherSide = !m_OtherSide;
            return;
        }

        if (weapon.IsGrenade || weapon.IsThrown)
        {
            m_ThrowAge = 0;
            return;
        }

        m_Model?.Shoot();
        float degrees = Mathf.RadToDeg(weapon.RecoilAt(1).Length());
        m_Kick = Mathf.Min(m_Kick + Mathf.Clamp(0.5f + (degrees * 0.18f), 0.5f, 1.5f), 1.9f);
        m_KickSide = (GD.Randf() * 2) - 1;
    }

    /// <summary>0 to 1. A long burst makes the barrel hot, then it smokes for a while.</summary>
    public float Heat { get; private set; }

    /// <summary>Where the barrel ends, if it can be seen.</summary>
    public Vector3? Muzzle => m_Model is not null && Visible && m_Model.IsVisibleInTree() ? m_Model.ToGlobal(m_Model.Muzzle) : null;

    /// <summary>Fire at the muzzle of the next shot. Returns its place in the world and where it points.</summary>
    /// <param name="share">Of its usual size.</param>
    public (Vector3 Place, Vector3 Forward) Flash(Weapon weapon, float share = 1)
    {
        if (m_Model is null)
        {
            return (GlobalPosition, -GlobalBasis.Z);
        }

        Vector3 muzzle = m_Model.NextMuzzle();
        // The fire hangs on the same part as the weapon and moves with it.
        Transform3D place = m_Model.Transform;
        EffectMaterials.ClearMiddle(m_Aim);
        m_Flash.Fire(place * muzzle, (place.Basis * Vector3.Forward).Normalized(), weapon.FlashSize * share * (weapon.Look == ShotLook.Hidden ? 1 : 1.2f - (m_Aim * 0.2f)), MuzzleLook.Of(weapon));
        if (weapon.FlashSize > 0)
        {
            Heat = Mathf.Min(1, Heat + (weapon.Class is WeaponClass.Shotgun or WeaponClass.Sniper ? 0.22f : 0.055f));
        }

        return (m_Model.ToGlobal(muzzle), (m_Model.GlobalBasis * Vector3.Forward).Normalized());
    }

    public void Update(in ViewFrame frame, float delta)
    {
        PlayerState state = frame.State;
        // A scope that fills the screen hides the weapon. Until then it moves to the eye.
        Visible = !frame.Hidden && (!state.Zoomed || ShowsGlass) && frame.Weapon.Shield is null;
        if (m_Model is null || m_Shown != frame.Weapon || delta <= 0)
        {
            return;
        }

        ShowCloseUp();
        m_Time += delta;
        Heat = Mathf.Max(0, Heat - (delta * 0.3f));
        m_Aim = Mathf.Lerp(m_Aim, Mathf.SmoothStep(0, 1, state.AimShare), Approach(45, delta));
        m_Raise = Mathf.Max(0, m_Raise - (delta / RaiseSeconds));
        float loose = 1 - (m_Aim * 0.85f);

        // Reloads and tricks need room for both hands in the picture, and so does the hand at a bolt.
        float room = state.ReloadTicks > 0 || IsPlaying ? 1 : frame.Weapon.Cycle == WeaponCycle.Bolt ? m_Model.Reach * 0.8f : 0;
        m_Closeness = Mathf.Lerp(m_Closeness, m_HeldClose is null ? 0 : 1 - room, Approach(9, delta));

        bool fist = m_InFist;
        Vector3 hip = m_Held.Lerp(m_HeldClose ?? m_Held, m_Closeness);
        (Vector3 aimed, float up) = AimPlace(frame.Weapon);
        Vector3 position = fist ? Vector3.Zero : hip.Lerp(aimed, m_Aim);
        Vector3 turn = fist ? Vector3.Zero : m_HipTurn.Lerp(m_CloseTurn, m_Closeness).Lerp(new Vector3(up, 0, 0), m_Aim);
        Walk(state, delta, loose, ref position, ref turn);
        Sway(frame.Look, delta, loose, ref position, ref turn);
        Kick(delta, ref position, ref turn);
        // Until the shield is at the side the weapon goes behind it, where the other hand can reach it.
        float cover = Beside is null ? 0 : LeavesShield(state, frame);
        position += (Beside ?? Vector3.Zero) + (new Vector3(-0.17f, -0.02f, 0.14f) * (cover * state.ShieldRaised));
        m_AtWeapon = cover;
        float raise = m_Raise * m_Raise;
        position.Y -= raise * 0.3f;
        turn.X -= raise * 0.9f;

        m_Model.Spin = frame.Weapon.SpinUpSeconds > 0 ? state.SpinTicks / (float)frame.Weapon.SpinUpTicks(frame.TickRate) : 0;
        m_Moves?.Hold();
        Reload(frame);
        m_Moves?.Work(1 - (m_Aim * 0.5f));
        position += m_Moves?.Place ?? Vector3.Zero;
        turn += m_Moves?.Turn ?? Vector3.Zero;
        m_Arm = BladeMoves.Rest(frame.Weapon);
        m_OtherArm = fist && BladeMoves.UsesBothArms(frame.Weapon) ? BladeMoves.Other(frame.Weapon, false, null) : null;
        Blow(frame.Weapon, delta, ref position, ref turn);
        Throw(frame, delta, ref position, ref turn);
        Fidget(frame, delta, ref position, ref turn);
        if (fist && m_Moves is not null)
        {
            // The arm leads and the weapon follows. Everything else moves both of them together.
            Transform3D held = m_Arm.Weapon(m_Moves.Right);
            var more = Basis.FromEuler(turn);
            m_Weapon.Transform = new Transform3D(more * held.Basis, held.Origin + position);
            (m_ArmsPlace, m_ArmsTurn) = (position, turn);
            m_Forearm = more * m_Arm.Forearm;
        }
        else
        {
            m_Weapon.Position = position;
            m_Weapon.Rotation = turn;
            m_Forearm = null;
        }

        ShowHands();
        if (m_Dot is not null)
        {
            m_Dot.Visible = m_Aim > 0.7f;
        }
    }

    private static float Approach(float speed, float delta) => 1f - Mathf.Exp(-speed * delta);

    /// <summary>The point of the sights lies exactly on the axis of the camera, or with <see cref="AimInfo.Rise"/> the front one alone.</summary>
    private (Vector3 Position, float Up) AimPlace(Weapon weapon)
    {
        Vector3 sight = m_Model!.Sight;
        float rise = weapon.Aim?.Rise ?? 0;
        if (rise <= 0)
        {
            return (new Vector3(-sight.X, -sight.Y, -EyeDistance(weapon) - sight.Z), 0);
        }

        // The front sight stands at the muzzle, as high as the point at the back.
        var front = new Vector3(sight.X, sight.Y, m_Model.Muzzle.Z);
        float distance = EyeDistance(weapon) + sight.Z - front.Z;
        float up = Mathf.Atan(rise / distance);
        return (new Vector3(0, 0, -distance) - (new Basis(Vector3.Right, up) * front), up);
    }

    private static float EyeDistance(Weapon weapon) => weapon.Aim?.Eye ?? (weapon.HasZoom ? 0.09f : weapon.Slot == 2 ? 0.34f : 0.16f);

    /// <summary>0 to 1, how far the sights are at the eye. Without a weapon in the picture nothing is.</summary>
    public float Aimed => Visible && (m_Shown is { CanAim: true } || ShowsGlass) ? m_Aim : 0;

    /// <summary>Whether scopes show their picture only in their glass, see <see cref="GraphicsParts.Scopes"/>.</summary>
    public bool HasRealScopes { get; set; } = true;

    /// <summary>The weapon stays in the picture while somebody looks through its scope.</summary>
    public bool ShowsGlass => HasRealScopes && m_Shown is { HasLens: true };

    /// <summary>The glass of the sight, or null if it has none or shows nothing right now.</summary>
    public SightView? Glass => m_Model is not null && Visible && m_Shown is { Aim.Lens: float radius } weapon && (ShowsGlass || (weapon.CanAim && weapon.Aim.Dot))
        ? new SightView(m_Model.GlobalTransform * m_Model.BodyPlace * new Transform3D(Basis.Identity, m_Model.Sight), radius, EyeDistance(weapon), weapon.ZoomFov, m_Aim) : null;

    /// <summary>From the eye to the sights while aiming, in meters. What is closer gets blurry, so far away sights do not count in full.</summary>
    public float SightDistance => m_Shown is Weapon weapon ? Mathf.Min(EyeDistance(weapon), FarthestBlur) : 0;

    // ---------- Moving with the body ----------

    private void Walk(in PlayerState state, float delta, float loose, ref Vector3 position, ref Vector3 turn)
    {
        float speed = state.OnGround ? new Vector2(state.Velocity.X, state.Velocity.Z).Length() : 0;
        m_Pace = Mathf.Lerp(m_Pace, Mathf.Min(1, speed / NormalRunSpeed), Approach(9, delta));
        m_Walked = Mathf.PosMod(m_Walked + (speed * delta / StepMeters * Mathf.Pi), Mathf.Tau);
        float side = Mathf.Sin(m_Walked) * m_Pace * loose;
        float down = Mathf.Abs(Mathf.Cos(m_Walked)) * m_Pace * loose;
        position += new Vector3(side * 0.013f, -down * 0.012f, 0);
        turn += new Vector3(-down * 0.012f, side * 0.01f, -side * 0.022f);

        // Jumping pulls the arms down, landing pushes them.
        m_Fall = Mathf.Lerp(m_Fall, state.OnGround ? 0 : Mathf.Clamp(state.Velocity.Y * 0.012f, -0.05f, 0.05f), Approach(9, delta));
        position.Y -= m_Fall * loose;
        turn.X -= m_Fall * 0.8f * loose;

        // Breathing
        position.Y += Mathf.Sin(m_Time * 1.7f) * 0.0018f * loose;
        turn.X += Mathf.Sin((m_Time * 1.7f) + 0.8f) * 0.004f * loose;
    }

    private void Sway(Vector2 look, float delta, float loose, ref Vector3 position, ref Vector3 turn)
    {
        // The weapon is heavy and follows the view a little later. Large jumps are a new start and not a movement.
        Vector2 wanted = look.Length() > 0.6f ? Vector2.Zero : (look / delta * -0.011f).LimitLength(0.075f);
        m_Sway = m_Sway.Lerp(wanted, Approach(11, delta));
        turn += new Vector3(m_Sway.Y, m_Sway.X, m_Sway.X * 0.5f) * loose;
        position += new Vector3(-m_Sway.X * 0.22f, m_Sway.Y * 0.18f, 0) * loose;
    }

    private void Kick(float delta, ref Vector3 position, ref Vector3 turn)
    {
        m_Kick = Mathf.Lerp(m_Kick, 0, Approach(13, delta));
        m_KickShown = Mathf.Lerp(m_KickShown, m_Kick, Approach(60, delta));
        m_Bump = Mathf.Lerp(m_Bump, 0, Approach(14, delta));
        float strength = m_KickShown * (1 - (m_Aim * 0.6f));
        position += new Vector3(m_KickSide * 0.003f, 0.005f, 0.055f * (1 - (m_Closeness * (1 - m_Aim) * 0.4f))) * strength;
        turn += new Vector3(0.06f, m_KickSide * 0.014f, m_KickSide * 0.03f) * strength;
        position.Y += m_Bump * 0.014f;
        turn.X += m_Bump * 0.03f;
    }

    // ---------- Close combat and throwing ----------

    private void Blow(Weapon weapon, float delta, ref Vector3 position, ref Vector3 turn)
    {
        if (weapon.Class != WeaponClass.Melee || weapon.IsThrown)
        {
            return;
        }

        m_BlowAge += delta;
        float share = m_BlowAge / BladeMoves.SecondsOf(weapon);
        if (share >= 1)
        {
            return;
        }

        bool other = m_OtherSide;
        if (m_InFist)
        {
            m_Arm = BladeMoves.Blow(weapon, other, share);
            m_OtherArm = m_OtherArm is null ? null : BladeMoves.Other(weapon, other, share);
            Wobble(weapon, share, ref turn);
            return;
        }

        (Vector3 place, Vector3 angles) = weapon.Swing switch
        {
            SwingStyle.Stab => other
                ? Along(share, (0.14f, new(0.03f, 0.03f, 0.1f), new(0.05f, 0.1f, 0.1f)), (0.34f, new(-0.12f, 0.09f, -0.3f), new(0.02f, 0.14f, 0.5f)), (0.46f, new(-0.12f, 0.08f, -0.27f), new(0, 0.14f, 0.6f)))
                : Along(share, (0.14f, new(0.05f, 0.1f, 0.06f), new(0.5f, 0.2f, -0.2f)), (0.34f, new(-0.13f, 0.02f, -0.26f), new(-0.35f, 0.25f, 0.2f)), (0.46f, new(-0.14f, -0.02f, -0.22f), new(-0.5f, 0.25f, 0.2f))),
            SwingStyle.Slash => other
                ? Along(share, (0.15f, new(0.12f, 0.12f, 0.05f), new(0.5f, -0.5f, -0.5f)), (0.36f, new(-0.22f, 0.02f, -0.2f), new(-0.1f, 0.75f, 0.35f)), (0.5f, new(-0.36f, -0.1f, -0.1f), new(-0.2f, 1.15f, 0.3f)))
                : Along(share, (0.16f, new(-0.32f, 0.1f, 0), new(0.3f, 1.1f, 0.9f)), (0.37f, new(-0.05f, 0.02f, -0.2f), new(-0.1f, 0.1f, -1)), (0.5f, new(0.16f, -0.06f, -0.08f), new(-0.3f, -0.8f, -1.2f))),
            SwingStyle.Swing => other
                ? Along(share, (0.17f, new(0.1f, 0.2f, 0.1f), new(1.1f, -0.3f, -0.4f)), (0.38f, new(-0.16f, 0.02f, -0.22f), new(-0.3f, 0.5f, 0.6f)), (0.52f, new(-0.24f, -0.14f, -0.12f), new(-0.9f, 0.8f, 0.8f)))
                : Along(share, (0.17f, new(-0.26f, 0.16f, 0.06f), new(0.9f, 0.7f, 0.6f)), (0.38f, new(-0.04f, 0, -0.22f), new(-0.3f, -0.1f, -0.6f)), (0.52f, new(0.08f, -0.14f, -0.1f), new(-0.8f, -0.5f, -0.8f))),
            SwingStyle.Chop => Along(share, (0.16f, new(-0.02f, 0.26f, 0.12f), new(1.4f, 0.1f, 0)), (0.32f, new(-0.12f, 0, -0.24f), new(-0.55f, 0.15f, 0.1f)), (0.5f, new(-0.12f, -0.14f, -0.2f), new(-0.95f, 0.15f, 0.1f))),
            _ => Along(share, (0.15f, new(other ? 0.12f : -0.32f, 0.12f, 0.03f), new(0.6f, other ? -0.6f : 1.2f, other ? -0.4f : 0.6f)),
                (0.36f, new(-0.12f, 0.03f, -0.2f), new(-0.2f, other ? 0.7f : -0.1f, other ? 0.9f : -0.9f)), (0.52f, new(other ? -0.3f : 0.1f, -0.04f, -0.1f), new(0.15f, other ? 1.1f : -0.7f, other ? 0.6f : -0.4f))),
        };
        position += place;
        turn += angles;
        Wobble(weapon, share, ref turn);
    }

    /// <summary>Rubber</summary>
    private static void Wobble(Weapon weapon, float share, ref Vector3 turn)
    {
        if (weapon.Swing == SwingStyle.Slap)
        {
            turn += new Vector3(0, Mathf.Sin(share * 38), Mathf.Cos(share * 31)) * 0.16f * (1 - share) * Mathf.Clamp((share - 0.3f) * 6, 0, 1);
        }
    }

    private void Throw(in ViewFrame frame, float delta, ref Vector3 position, ref Vector3 turn)
    {
        if (!frame.Weapon.IsGrenade && !frame.Weapon.IsThrown)
        {
            m_Weapon.Visible = true;
            return;
        }

        m_ThrowAge += delta;
        const float release = 0.13f;
        if (m_ThrowAge < release)
        {
            float share = m_ThrowAge / release;
            float back = Mathf.Sin(Mathf.Min(1, share * 2) * Mathf.Pi);
            float forward = Mathf.SmoothStep(0.35f, 1, share);
            if (m_InFist)
            {
                m_Arm = BladeMoves.Throw(weapon: frame.Weapon, share);
                m_Weapon.Visible = true;
                return;
            }

            position += new Vector3(-0.1f * forward, (0.09f * back) + (0.12f * forward), (0.08f * back) - (0.2f * forward));
            turn += new Vector3((0.5f * back) - (0.4f * forward), 0, 0);
            m_Weapon.Visible = true;
            return;
        }

        // The hand is empty until the next one is ready.
        bool gone = m_ThrowAge < 5 && (frame.State.CooldownTicks > 0 || frame.State.Active.Magazine == 0);
        if (m_Weapon.Visible && gone)
        {
            m_Weapon.Visible = false;
        }
        else if (!m_Weapon.Visible && !gone)
        {
            m_Weapon.Visible = true;
            m_Raise = 1;
        }
    }

    // ---------- Reloading ----------

    /// <summary>The camera, seen from the weapon.</summary>
    private Transform3D Eyes => m_Weapon.Transform.AffineInverse();

    private void Reload(in ViewFrame frame)
    {
        PlayerState state = frame.State;
        Weapon weapon = frame.Weapon;
        WeaponModel model = m_Model!;
        bool empty = weapon.Magazine > 0 && state.Active.Magazine == 0;
        if (state.ReloadTicks == 0 || weapon.IsGrenade || m_Moves is null)
        {
            if (m_Moves?.IsReloading == true)
            {
                m_Moves.Rest();
            }

            HandsAreQuiet = false;
            model.HasRounds = !empty;
            model.HeldOpen = empty && weapon.Slot == 2 && weapon.Cycle == WeaponCycle.Self && weapon.Class == WeaponClass.Pistol;
            if (model.Round is not null)
            {
                model.Round.Node.Visible = !empty;
            }

            return;
        }

        float total = frame.ReloadTicks;
        float now = Mathf.Clamp(1 - ((state.ReloadTicks - frame.Alpha) / total), 0, 1);
        // The pouches are below the picture, whatever the weapon does.
        m_Moves.Reload(now, empty ? 0 : Math.Max((int)state.Active.Magazine, 1), Eyes * (weapon.Slot == 2 ? new Vector3(-0.12f, -0.52f, -0.2f) : new Vector3(-0.16f, -0.62f, -0.26f)));
        HandsAreQuiet = !m_Moves.FromEmpty && now > HandMoves.QuietFrom(weapon);
    }

    private void LoseMagazine(MovingPart magazine)
    {
        if (IsVisibleInTree() && magazine.Node.Duplicate() is Node3D copy)
        {
            Aabb box = magazine.Bounds;
            float thickness = Mathf.Min(box.Size.X, Mathf.Min(box.Size.Y, box.Size.Z)) / 2;
            // Duplicates of the generated shape and of nodes in models both keep their own place, so the middle is taken without it.
            Vector3 center = magazine.Node.GlobalTransform.AffineInverse() * (m_Model!.GlobalTransform * (magazine.Offset * box.GetCenter()));
            copy.Visible = true;
            MagazineFell?.Invoke(copy, magazine.Node.GlobalTransform, center, thickness);
        }
    }

    // ---------- Arms ----------

    /// <summary>0 while the left hand holds the shield, 1 while it is at the weapon. Meanwhile the shield hangs on the arm.</summary>
    private static float LeavesShield(in PlayerState state, in ViewFrame frame)
    {
        if (state.ReloadTicks == 0 || frame.Weapon.IsGrenade)
        {
            return 0;
        }

        float total = frame.ReloadTicks;
        return FromShield(Mathf.Clamp(1 - ((state.ReloadTicks - frame.Alpha) / total), 0, 1));
    }

    /// <param name="now">Share of the reload.</param>
    internal static float FromShield(float now) => Mathf.SmoothStep(0, 1, Mathf.Min(now / 0.1f, (1 - now) / 0.12f));

    private void ShowHands()
    {
        if (m_Bent is null || m_Moves is null)
        {
            return;
        }

        HandPose? left = m_Moves.Left;
        if (Shield is not null && Beside is not null)
        {
            Transform3D shield = m_Model!.GlobalTransform.AffineInverse() * Shield.GlobalTransform;
            left = m_Bent.IsStiff ? null : HandPose.At(Shield.Hands?.Support?.Moved(shield), left, m_AtWeapon);
        }
        else if (m_OtherArm is ArmPose arm)
        {
            left = arm.Mirrored(m_Moves.Right).Moved(Eyes * new Transform3D(Basis.FromEuler(m_ArmsTurn), m_ArmsPlace));
        }
        else if (left is not null && m_FreeHand > 0)
        {
            // The hand that has nothing to do goes down.
            Transform3D eyes = Eyes;
            left = HandPose.Between(left, new HandPose(new Transform3D(left.Place.Basis, eyes * new Vector3(-0.2f, -0.55f, -0.3f)), left.Fingers), Mathf.SmoothStep(0, 1, m_FreeHand)).Opened(m_FreeHand * 0.6f);
        }

        m_Bent.Closeness = m_Closeness;
        m_Bent.Show(m_Moves.Right, left, Eyes, m_Forearm);
        m_FreeHand = 0;
    }

    // ---------- Ways ----------

    /// <summary>Place and turn of a blow: from the rest through the points and back to the rest.</summary>
    private static (Vector3 Place, Vector3 Turn) Along(float share, params ReadOnlySpan<(float Time, Vector3 Place, Vector3 Turn)> points)
    {
        (float Time, Vector3 Place, Vector3 Turn) before = (0, Vector3.Zero, Vector3.Zero);
        for (int i = 0; i <= points.Length; i++)
        {
            (float Time, Vector3 Place, Vector3 Turn) next = i < points.Length ? points[i] : (1, Vector3.Zero, Vector3.Zero);
            if (share < next.Time)
            {
                float way = Mathf.SmoothStep(before.Time, next.Time, share);
                return (before.Place.Lerp(next.Place, way), before.Turn.Lerp(next.Turn, way));
            }

            before = next;
        }

        return (Vector3.Zero, Vector3.Zero);
    }
}
