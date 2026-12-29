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
public readonly record struct ViewFrame(PlayerState State, Weapon Weapon, int TickRate, float Alpha, Vector2 Look, bool Hidden);

/// <summary>
/// The own weapon with both arms. All movement is calculated here from the state of the player, there are no clips.
/// Parts that a model does not have are simply not moved, so every model of a mod works.
/// </summary>
public sealed partial class ViewModel : Node3D
{
    private const float RaiseSeconds = 0.32f;
    private const float StepMeters = 2.1f;
    private const float NormalRunSpeed = 5.5f;

    private static readonly Vector3 m_Hip = new(0.17f, -0.2f, -0.5f);
    private static readonly Vector3 m_HipTurn = new(0, 0.03f, 0);

    // A blade stands up in front of the fist and leans to the middle of the picture.
    private static readonly Vector3 m_Fist = new(0.18f, -0.17f, -0.42f);
    // The upper edge of a lowered shield is at the bottom of the picture.
    private static readonly Vector3 m_LoweredShield = new(0.12f, -0.62f, -0.5f);
    private static readonly Vector3 m_FistTurn = new(0.84f, 0.35f, 0);

    private readonly MuzzleFlash m_Flash = new();
    private readonly Node3D m_Weapon = new();
    private MeshInstance3D? m_Cartridge;
    private WeaponModel? m_Model;
    private Node3D? m_Left;
    private Node3D? m_Right;
    private MeshInstance3D? m_Dot;
    private Weapon? m_Shown;
    private CloseUp? m_CloseUp;
    private CloseUp? m_ArmsCloseUp;
    private Node3D? m_Arms;
    private bool m_InFist;
    private int m_ShieldDamage;
    private Vector3 m_LeftRest;
    private Vector3 m_RightRest;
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
    private float m_ReloadShare = -1;
    private bool m_ReloadedEmpty;
    private float m_BlowAge = 10;
    private bool m_OtherSide;
    private float m_ThrowAge = 10;

    /// <summary>An empty magazine leaves the weapon: a copy of it, its place, its middle and half of its thickness.</summary>
    public event Action<Node3D, Transform3D, Vector3, float>? MagazineFell;

    /// <summary>Several cases at once out of an opened weapon.</summary>
    public event Action<CaseKind, int, Vector3, Vector3>? CasesPoured;

    public WeaponModel? Model => m_Model;

    /// <summary>A bullet has hit the own shield.</summary>
    public void Shake(float strength) => (m_Kick, m_KickSide) = (Mathf.Min(m_Kick + strength, 1.6f), (GD.Randf() * 2) - 1);

    /// <summary>Dents and cracks of the own shield.</summary>
    public int ShieldDamage
    {
        set
        {
            if (m_Model?.Body is Node3D body && value != m_ShieldDamage)
            {
                m_ShieldDamage = value;
                ShieldView.ShowDamage(body, value);
            }
        }
    }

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
        m_Model?.QueueFree();
        m_Cartridge?.QueueFree();
        (m_Left, m_Right, m_Dot, m_Cartridge) = (null, null, null, null);
        m_Shown = weapon;
        m_Model = new WeaponModel(assets, weapon, skin) { KicksItself = false };
        m_Weapon.AddChild(m_Model);
        m_CloseUp = sharp ? assets.CloseUpOf(weapon.Model) : null;
        m_ArmsCloseUp = sharp && arms is not null ? assets.CloseUpOf(armsModel) : null;
        m_Arms = arms;
        // Arms of older mods only know the grip of a pistol. For them everything stays as it was.
        m_InFist = weapon.Slot == 3 && arms?.HasNode("right_melee") == true;
        if (weapon.CanAim && weapon.Aim?.Dot == true)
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

        if (arms is not null)
        {
            AddArms(m_Model, weapon, arms);
        }

        ShowCloseUp();

        m_PlayAge = NoTrick;
        m_ShieldDamage = 0;
        m_Raise = 1;
        (m_Kick, m_KickShown, m_Aim, m_Bump) = (0, 0, 0, 0);
        (m_ReloadShare, m_BlowAge, m_ThrowAge) = (-1, 10, 10);
    }

    private void ShowCloseUp()
    {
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
    }

    /// <summary>Everything that starts with an own shot, blow or throw.</summary>
    public void Shoot(Weapon weapon)
    {
        StopPlaying();
        if (weapon.Strikes)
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

    /// <summary>Fire at the muzzle of the next shot. Returns its place in the world.</summary>
    public Vector3 Flash(float size)
    {
        if (m_Model is null)
        {
            return GlobalPosition;
        }

        Vector3 muzzle = m_Model.NextMuzzle();
        m_Flash.Fire(m_Model.Transform * muzzle, size);
        return m_Model.ToGlobal(muzzle);
    }

    public void Update(in ViewFrame frame, float delta)
    {
        PlayerState state = frame.State;
        // Looking through a scope hides the weapon. Until then it moves to the eye.
        Visible = !frame.Hidden && !state.Zoomed;
        if (m_Model is null || m_Shown != frame.Weapon || delta <= 0)
        {
            return;
        }

        ShowCloseUp();
        m_Time += delta;
        m_Aim = Mathf.Lerp(m_Aim, Mathf.SmoothStep(0, 1, state.AimShare), Approach(45, delta));
        m_Raise = Mathf.Max(0, m_Raise - (delta / RaiseSeconds));
        float loose = 1 - (m_Aim * 0.85f);

        bool fist = m_InFist;
        Vector3 rest = frame.Weapon.Shield is null ? m_Hip : m_LoweredShield;
        Vector3 position = fist ? m_Fist : rest.Lerp(AimPosition(frame.Weapon), m_Aim);
        Vector3 turn = fist ? m_FistTurn : m_HipTurn * (1 - m_Aim);
        Walk(state, delta, loose, ref position, ref turn);
        Sway(frame.Look, delta, loose, ref position, ref turn);
        Kick(delta, ref position, ref turn);
        float raise = m_Raise * m_Raise;
        position.Y -= raise * 0.3f;
        turn.X -= raise * 0.9f;

        m_Model.Spin = frame.Weapon.SpinUpSeconds > 0 ? state.SpinTicks / (float)frame.Weapon.SpinUpTicks(frame.TickRate) : 0;
        Reload(frame, ref position, ref turn);
        CycleByHand(frame.Weapon, ref position, ref turn);
        Blow(frame.Weapon, delta, ref position, ref turn);
        Throw(frame, delta, ref position, ref turn);
        Fidget(frame, delta, ref position, ref turn);
        m_Weapon.Position = position;
        m_Weapon.Rotation = turn;
        if (m_Dot is not null)
        {
            m_Dot.Visible = m_Aim > 0.7f;
        }
    }

    private static float Approach(float speed, float delta) => 1f - Mathf.Exp(-speed * delta);

    /// <summary>The point of the sights lies exactly on the axis of the camera.</summary>
    private Vector3 AimPosition(Weapon weapon)
    {
        Vector3 sight = m_Model!.Sight;
        float eye = weapon.Aim?.Eye ?? (weapon.HasZoom ? 0.09f : weapon.Slot == 2 ? 0.34f : 0.16f);
        return new Vector3(-sight.X, -sight.Y, -eye - sight.Z);
    }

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
        position += new Vector3(m_KickSide * 0.003f, 0.005f, 0.055f) * strength;
        turn += new Vector3(0.06f, m_KickSide * 0.014f, m_KickSide * 0.03f) * strength;
        position.Y += m_Bump * 0.014f;
        turn.X += m_Bump * 0.03f;
    }

    /// <summary>Pump, bolt and lever between two shots.</summary>
    private void CycleByHand(Weapon weapon, ref Vector3 position, ref Vector3 turn)
    {
        if (!m_Model!.CyclesByHand || m_Model.Handle is not MovingPart handle)
        {
            return;
        }

        float pull = m_Model.Pull;
        float gentle = pull * (1 - (m_Aim * 0.5f));
        switch (weapon.Cycle)
        {
            case WeaponCycle.Pump:
                turn += new Vector3(0.05f, 0, -0.07f) * gentle;
                position += new Vector3(0, -0.006f, 0.012f) * gentle;
                if (m_ReloadShare < 0)
                {
                    MoveLeft(m_LeftRest + new Vector3(0, 0, pull * 0.085f));
                }

                break;
            case WeaponCycle.Bolt:
                turn += new Vector3(0.03f, 0.02f, 0.13f) * gentle;
                MoveRight(handle.Bounds.GetCenter() + new Vector3(handle.Bounds.Size.X * 0.4f, 0.02f, pull * 0.075f), Mathf.Clamp(pull * 4, 0, 1));
                break;
            case WeaponCycle.Lever:
                turn += new Vector3(0.09f, 0, -0.04f) * gentle;
                MoveRight(m_RightRest + (new Vector3(0, -0.05f, -0.045f) * pull), 1);
                break;
        }
    }

    // ---------- Close combat and throwing ----------

    private void Blow(Weapon weapon, float delta, ref Vector3 position, ref Vector3 turn)
    {
        if (!weapon.Strikes || weapon.IsThrown)
        {
            return;
        }

        m_BlowAge += delta;
        float share = m_BlowAge / Mathf.Min(weapon.Swing == SwingStyle.Chop ? 0.85f : 0.55f, 60 / weapon.FireRateRpm * 0.95f);
        if (share >= 1)
        {
            return;
        }

        if (weapon.Shield is not null)
        {
            // The whole plate goes forward.
            float push = Mathf.Sin(Mathf.Min(1, share * 1.4f) * Mathf.Pi);
            position += new Vector3(0, 0.06f * (1 - m_Aim), -0.24f) * push;
            turn += new Vector3(-0.12f * push, 0, 0);
            return;
        }

        bool other = m_OtherSide;
        if (m_InFist)
        {
            (Vector3 way, Vector3 bend) = FistBlow(weapon.Swing, other, share);
            position += way;
            turn += bend;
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

    /// <summary>
    /// Blows out of the fist. The blade stands up at rest, so every blow first has to lay it down towards the target. All of them come from
    /// the right, and none turns further down, because the forearm turns along and would come out of the sky.
    /// </summary>
    private static (Vector3 Place, Vector3 Turn) FistBlow(SwingStyle style, bool other, float share) => style switch
    {
        // Straight ahead with the point first, every second time with the edge to the side.
        SwingStyle.Stab => other
            ? Along(share, (0.15f, new(0.07f, 0.03f, 0.1f), new(-0.15f, -0.2f, -0.35f)), (0.33f, new(-0.13f, 0.05f, -0.27f), new(-0.55f, 0.1f, -0.7f)), (0.45f, new(-0.15f, 0.04f, -0.23f), new(-0.55f, 0.2f, -0.75f)))
            : Along(share, (0.15f, new(0.03f, 0.01f, 0.13f), new(-0.15f, -0.1f, -0.15f)), (0.33f, new(-0.1f, 0.03f, -0.32f), new(-0.52f, 0.05f, -0.5f)), (0.45f, new(-0.11f, 0.02f, -0.27f), new(-0.52f, 0.08f, -0.52f))),
        // The edge ahead: once flat, once from above to the other side.
        SwingStyle.Slash => other
            ? Along(share, (0.17f, new(0.05f, 0.15f, 0.06f), new(0.35f, -0.35f, -0.3f)), (0.37f, new(-0.13f, 0.03f, -0.24f), new(-0.55f, 0.1f, -0.6f)), (0.52f, new(-0.24f, -0.14f, -0.14f), new(-0.85f, 0.55f, -0.7f)))
            : Along(share, (0.17f, new(0.08f, 0.1f, 0.06f), new(0.1f, -0.55f, -0.7f)), (0.37f, new(-0.14f, 0.04f, -0.22f), new(-0.5f, 0.15f, -1.1f)), (0.52f, new(-0.3f, -0.06f, -0.1f), new(-0.55f, 0.9f, -1.15f))),
        // With weight, and further through
        SwingStyle.Swing => other
            ? Along(share, (0.19f, new(0.1f, 0.08f, 0.08f), new(0.15f, -0.5f, -0.8f)), (0.38f, new(-0.14f, 0.03f, -0.22f), new(-0.5f, 0.1f, -1.1f)), (0.53f, new(-0.28f, -0.08f, -0.1f), new(-0.6f, 0.8f, -1.15f)))
            : Along(share, (0.19f, new(0.06f, 0.15f, 0.08f), new(0.5f, -0.35f, -0.4f)), (0.38f, new(-0.15f, 0.04f, -0.22f), new(-0.6f, 0, -0.6f)), (0.53f, new(-0.22f, -0.14f, -0.12f), new(-0.95f, 0.45f, -0.65f))),
        SwingStyle.Chop => Along(share, (0.2f, new(-0.03f, 0.16f, 0.06f), new(0.55f, -0.1f, 0.05f)), (0.36f, new(-0.12f, 0.03f, -0.24f), new(-0.5f, 0, -0.45f)), (0.52f, new(-0.14f, -0.14f, -0.18f), new(-0.82f, 0.15f, -0.5f))),
        _ => Along(share, (0.16f, new(0.08f, 0.1f, 0.05f), new(0.2f, -0.5f, other ? -0.3f : -0.8f)),
            (0.36f, new(-0.13f, 0.04f, -0.2f), new(-0.5f, 0.05f, other ? -0.6f : -1.1f)), (0.52f, new(-0.28f, other ? -0.12f : -0.05f, -0.1f), new(-0.6f, 0.8f, other ? -0.7f : -1.15f))),
    };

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
                // Over the shoulder and forward, the hand opens when the blade points at the target.
                position += new Vector3((0.03f * back) - (0.12f * forward), (0.14f * back) + (0.08f * forward), (0.06f * back) - (0.26f * forward));
                turn += new Vector3((0.6f * back) - (0.5f * forward), 0, -0.4f * forward);
                m_Weapon.Visible = true;
                return;
            }

            position += new Vector3(-0.1f * forward, (0.09f * back) + (0.12f * forward), (0.08f * back) - (0.34f * forward));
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

    /// <summary>Moments of a reload as shares of its time. They fit the sounds, which play over the whole time.</summary>
    private readonly record struct Moments(float Out, float In, float Ready, float PullFrom, float Pulled, float Home);

    private static Moments MomentsOf(Weapon weapon) => weapon.ReloadStyle switch
    {
        ReloadStyle.Belt => new(0.2f, 0.43f, 0.68f, 0.82f, 0.865f, 0.93f),
        _ when weapon.Cycle == WeaponCycle.Bolt => new(0.19f, 0.585f, 0.66f, 0.8f, 0.82f, 0.92f),
        _ when weapon.Slot == 2 => new(0.1f, 0.565f, 0.62f, 0.78f, 0.83f, 0.86f),
        _ => new(0.1f, 0.565f, 0.62f, 0.755f, 0.805f, 0.885f),
    };

    private void Reload(in ViewFrame frame, ref Vector3 position, ref Vector3 turn)
    {
        PlayerState state = frame.State;
        Weapon weapon = frame.Weapon;
        WeaponModel model = m_Model!;
        bool empty = weapon.Magazine > 0 && state.Active.Magazine == 0;
        if (state.ReloadTicks == 0 || weapon.IsGrenade)
        {
            if (m_ReloadShare >= 0)
            {
                m_ReloadShare = -1;
                m_ReloadedEmpty = false;
                Rest();
            }

            model.HeldOpen = empty && weapon.Slot == 2 && weapon.Cycle == WeaponCycle.Self && weapon.Class == WeaponClass.Pistol;
            if (model.Round is not null)
            {
                model.Round.Node.Visible = !empty;
            }

            return;
        }

        float total = Mathf.Max(1, Mathf.Ceil(weapon.ReloadSeconds * frame.TickRate));
        float before = m_ReloadShare;
        float now = Mathf.Clamp(1 - ((state.ReloadTicks - frame.Alpha) / total), 0, 1);
        if (before < 0)
        {
            m_ReloadedEmpty = empty;
            Rest();
        }

        // A correction by the server never plays anything twice.
        m_ReloadShare = now = Mathf.Max(before, now);
        bool Passed(float moment) => before < moment && now >= moment;
        switch (weapon.ReloadStyle)
        {
            case ReloadStyle.Shells:
                ReloadShells(weapon, model, now, ref position, ref turn);
                break;
            case ReloadStyle.Cylinder:
                ReloadCylinder(model, now, Passed(0.24f), ref position, ref turn);
                break;
            case ReloadStyle.Break:
                ReloadBreak(weapon, model, now, Passed(0.29f), ref position, ref turn);
                break;
            case ReloadStyle.Front:
                ReloadFront(model, now, Passed(0.16f), ref position, ref turn);
                break;
            default:
                ReloadMagazine(weapon, model, now, Passed, ref position, ref turn);
                break;
        }
    }

    /// <summary>Everything back to its place.</summary>
    private void Rest()
    {
        WeaponModel model = m_Model!;
        (model.PulledByHand, model.Opened, model.HeldOpen) = (0, 0, false);
        if (model.Magazine is MovingPart magazine)
        {
            magazine.Move(Vector3.Zero);
            magazine.Node.Visible = !magazine.IsGenerated;
        }

        if (m_Cartridge is not null)
        {
            m_Cartridge.Visible = false;
        }

        MoveLeft(m_LeftRest);
        MoveRight(Vector3.Zero, 0);
    }

    private void ReloadMagazine(Weapon weapon, WeaponModel model, float now, Func<float, bool> passed, ref Vector3 position, ref Vector3 turn)
    {
        Moments moments = MomentsOf(weapon);
        bool belt = weapon.ReloadStyle == ReloadStyle.Belt;
        // Two pistols are changed one after the other.
        bool pair = model.LeftMuzzle is not null;
        float tilt = Track(now, (0, 0), (moments.Out * 0.8f, 1), (moments.Ready, 1), (moments.Ready + 0.1f, 0));
        Vector3 tilted = belt ? new Vector3(0.16f, 0.22f, 0.1f) : pair ? new Vector3(0.5f, 0, 0) : new Vector3(0.16f, 0.16f, -0.42f);
        turn += tilted * tilt;
        position += (belt ? new Vector3(-0.02f, 0.05f, 0) : pair ? new Vector3(0, -0.05f, 0.03f) : new Vector3(-0.045f, 0.055f, 0.02f)) * tilt;

        if (model.Magazine is MovingPart magazine)
        {
            float fetched = moments.In - ((moments.In - moments.Out) * 0.45f);
            if (passed(moments.Out + 0.05f))
            {
                LoseMagazine(magazine, new Vector3(0, -0.1f, 0));
            }

            if (now < moments.Out)
            {
                magazine.Move(Vector3.Zero);
            }
            else if (now < moments.Out + 0.05f)
            {
                magazine.Node.Visible = true;
                magazine.Move(new Vector3(0, -0.1f * (now - moments.Out) / 0.05f, 0));
            }
            else if (now < fetched)
            {
                magazine.Node.Visible = false;
            }
            else
            {
                float up = Mathf.Clamp((now - fetched) / (moments.In - fetched), 0, 1);
                Vector3 below = new Vector3(-0.05f, -0.34f, 0.07f).Lerp(new Vector3(0, -0.1f, 0), Mathf.SmoothStep(0, 1, Mathf.Min(1, up / 0.7f)));
                magazine.Node.Visible = !magazine.IsGenerated || up < 1;
                magazine.Move(up < 0.7f ? below : below.Lerp(Vector3.Zero, (up - 0.7f) / 0.3f));
            }

            Vector3 grip = LowerEnd(magazine);
            Vector3 pouch = grip + new Vector3(-0.09f, -0.4f, 0.1f);
            bool pulls = weapon.Slot != 2 && weapon.Cycle == WeaponCycle.Self && model.Handle is not null;
            Vector3 handle = pulls ? model.Handle!.Bounds.GetCenter() + new Vector3(-0.01f, 0.005f, 0) : m_LeftRest;
            Vector3 pulled = handle + (pulls ? new Vector3(0, 0, 0.045f) : Vector3.Zero);
            MoveLeft(Track(now, (0, m_LeftRest), (moments.Out - 0.02f, grip), (moments.Out + 0.05f, grip + new Vector3(0, -0.1f, 0)), ((moments.Out + fetched) / 2, pouch), (fetched, grip + new Vector3(-0.05f, -0.34f, 0.07f)),
                (Mathf.Lerp(fetched, moments.In, 0.7f), grip + new Vector3(0, -0.1f, 0)), (moments.In, grip), (moments.Ready, grip), (moments.PullFrom, handle), (moments.Pulled, pulled), (moments.Home, handle), (0.985f, m_LeftRest)));
        }

        if (passed(moments.In) || (pair && passed(0.77f)))
        {
            m_Bump = 1;
        }

        float pull = Track(now, (moments.PullFrom, 0), (moments.Pulled, 1), (moments.Home - 0.015f, 1), (moments.Home, 0));
        if (weapon.Cycle == WeaponCycle.Bolt)
        {
            // Open during the whole time, the hand is needed below.
            pull = Track(now, (0.02f, 0), (0.09f, 1), (moments.PullFrom, 1), (moments.Home, 0));
        }
        else if (weapon.Slot == 2)
        {
            model.HeldOpen = m_ReloadedEmpty && now < moments.Home - 0.02f;
            pull = m_ReloadedEmpty ? 0 : pull * 0.6f;
        }

        model.PulledByHand = pull;
        float hands = Track(now, (moments.PullFrom - 0.06f, 0), (moments.PullFrom, 1), (moments.Home, 1), (1, 0));
        turn += new Vector3(0.05f, 0.05f, -0.1f) * hands;
        if (passed(moments.Home))
        {
            m_Bump = 0.7f;
        }
    }

    private void ReloadShells(Weapon weapon, WeaponModel model, float now, ref Vector3 position, ref Vector3 turn)
    {
        bool drum = model.Cylinder is not null;
        int count = drum ? Math.Clamp(weapon.Magazine, 1, 6) : weapon.Cycle == WeaponCycle.Lever ? 7 : 6;
        float first = drum ? 0.12f : 0.06f;
        const float last = 0.75f;
        float gap = (last - first) / Math.Max(1, count - 1);
        float tilt = Track(now, (0, 0), (0.05f, 1), (last + 0.05f, 1), (last + 0.12f, 0));
        turn += (drum ? new Vector3(0.3f, 0.15f, 0.1f) : new Vector3(0.2f, 0.12f, -0.55f)) * tilt;
        position += new Vector3(-0.04f, 0.05f, 0.02f) * tilt;
        model.Opened = drum ? Track(now, (0.02f, 0), (0.08f, 1), (0.82f, 1), (0.87f, 0)) : 0;

        Vector3 gate = drum ? model.Cylinder!.Bounds.GetCenter() + new Vector3(-model.Cylinder.Bounds.Size.X * 0.85f, 0, (model.Cylinder.Bounds.Size.Z / 2) + 0.02f)
            : weapon.Cycle == WeaponCycle.Lever ? new Vector3(0.026f, 0.028f, -0.045f) : new Vector3(0, -0.012f, -0.035f);
        Vector3 inside = new(0, drum || weapon.Cycle == WeaponCycle.Lever ? 0 : 0.016f, -0.05f);
        Vector3 pouch = gate + new Vector3(-0.08f, -0.24f, 0.1f);
        // -0.5 to 0.5 around the moment in which one cartridge reaches the weapon.
        float place = (now - first) / gap;
        float share = place - Mathf.Round(Mathf.Clamp(place, 0, count - 1));
        Vector3 hand = place < -0.5f || place > count - 0.5f ? pouch
            : Track(share, (-0.5f, pouch), (-0.05f, gate), (0.2f, gate + inside), (0.5f, pouch));
        Node3D cartridge = Cartridge(weapon);
        cartridge.Visible = share is > -0.4f and < 0.2f && place > -0.5f && place < count - 0.5f;
        cartridge.Position = hand + new Vector3(0, 0.012f, -0.02f);
        if (now > last + (gap * 0.3f))
        {
            hand = Track(now, (last + (gap * 0.3f), hand), (0.86f, EndOfReload(weapon, model)), (0.95f, EndOfReload(weapon, model)), (1, m_LeftRest));
        }
        else if (now < first - (gap * 0.5f))
        {
            hand = Track(now, (0, m_LeftRest), (first - (gap * 0.5f), pouch));
        }

        float pull = drum ? 0 : Track(now, (0.86f, 0), (0.895f, 1), (0.92f, 1), (0.95f, 0));
        model.PulledByHand = pull;
        MoveLeft(hand + (weapon.Cycle == WeaponCycle.Lever ? Vector3.Zero : new Vector3(0, 0, pull * (weapon.Cycle == WeaponCycle.Pump ? 0.085f : 0.045f))));
    }

    /// <summary>What the left hand does last: pump, bolt or just the usual place.</summary>
    private Vector3 EndOfReload(Weapon weapon, WeaponModel model) =>
        weapon.Cycle == WeaponCycle.Self && model.Handle is MovingPart handle ? handle.Bounds.GetCenter() + new Vector3(-0.01f, 0.005f, 0) : m_LeftRest;

    private void ReloadCylinder(WeaponModel model, float now, bool falls, ref Vector3 position, ref Vector3 turn)
    {
        model.Opened = Track(now, (0.03f, 0), (0.08f, 1), (0.79f, 1), (0.84f, 0));
        // First the muzzle up so that the cases fall out, then down for the new ones.
        turn += new Vector3(Track(now, (0.05f, 0), (0.18f, 0.95f), (0.3f, 0.95f), (0.42f, -0.35f), (0.7f, -0.35f), (0.84f, 0.1f), (1, 0)), 0.15f * model.Opened, Track(now, (0.02f, 0), (0.1f, 0.35f), (0.76f, 0.35f), (0.84f, -0.3f), (1, 0)));
        position += new Vector3(-0.06f, 0.05f, 0.04f) * model.Opened;
        Vector3 drum = (model.Cylinder?.Bounds.GetCenter() ?? new Vector3(0, 0.04f, -0.01f)) + new Vector3(-0.036f, -0.01f, 0);
        if (falls)
        {
            CasesPoured?.Invoke(CaseKind.Pistol, 6, model.ToGlobal(drum + new Vector3(0, 0, 0.04f)), model.GlobalBasis.Z.Normalized());
        }

        Vector3 behind = drum + new Vector3(0, -0.03f, 0.08f);
        MoveLeft(Track(now, (0, m_LeftRest), (0.08f, drum + new Vector3(-0.02f, -0.03f, 0)), (0.26f, drum + new Vector3(-0.02f, -0.03f, 0)), (0.4f, drum + new Vector3(-0.08f, -0.35f, 0.1f)), (0.55f, behind), (0.66f, behind + new Vector3(0, 0, -0.03f)), (0.78f, drum + new Vector3(-0.03f, 0, 0)), (0.84f, drum + new Vector3(0.02f, 0, 0)), (1, m_LeftRest)));
    }

    private void ReloadBreak(Weapon weapon, WeaponModel model, float now, bool falls, ref Vector3 position, ref Vector3 turn)
    {
        model.Opened = Track(now, (0.06f, 0), (0.14f, 1), (0.83f, 1), (0.88f, 0));
        turn += new Vector3(0.28f, 0.12f, 0.12f) * model.Opened;
        position += new Vector3(-0.05f, 0.03f, 0.02f) * model.Opened;
        Vector3 chamber = model.Barrels is MovingPart barrels ? new Vector3(0, barrels.Bounds.End.Y + 0.012f, barrels.Bounds.End.Z + 0.03f) : new Vector3(0, 0.08f, 0.02f);
        if (falls)
        {
            CasesPoured?.Invoke(CaseKind.Shell, weapon.Magazine, model.ToGlobal(chamber), (model.GlobalBasis.Z + (model.GlobalBasis.Y * 0.8f)).Normalized());
        }

        Vector3 pouch = chamber + new Vector3(-0.16f, -0.38f, 0.08f);
        Vector3 hand = Track(now, (0, m_LeftRest), (0.14f, m_LeftRest), (0.36f, pouch), (0.5f, chamber), (0.54f, chamber + new Vector3(0, -0.008f, -0.045f)), (0.6f, chamber + new Vector3(-0.03f, 0.01f, 0.04f)), (0.65f, chamber), (0.69f, chamber + new Vector3(0, -0.008f, -0.045f)), (0.82f, m_LeftRest), (1, m_LeftRest));
        Node3D cartridge = Cartridge(weapon);
        cartridge.Visible = now is > 0.4f and < 0.54f or > 0.6f and < 0.69f;
        cartridge.Position = hand + new Vector3(now < 0.57f ? -0.012f : 0.012f, 0.008f, -0.03f);
        MoveLeft(hand);
        m_Bump = now is > 0.88f and < 0.9f ? 1 : m_Bump;
    }

    /// <summary>One thing is put into the front: cartridge of a shock device, bolt of a crossbow, potato.</summary>
    private void ReloadFront(WeaponModel model, float now, bool falls, ref Vector3 position, ref Vector3 turn)
    {
        float tilt = Track(now, (0, 0), (0.12f, 1), (0.84f, 1), (0.97f, 0));
        turn += new Vector3(0.24f, 0.3f, -0.12f) * tilt;
        position += new Vector3(-0.06f, 0.03f, 0.06f) * tilt;
        if (model.Magazine is MovingPart front)
        {
            var ahead = new Vector3(0, 0, -0.06f);
            if (falls)
            {
                LoseMagazine(front, ahead);
            }

            float fetched = Mathf.Clamp((now - 0.42f) / 0.2f, 0, 1);
            front.Node.Visible = now is < 0.16f or > 0.42f;
            front.Move(now < 0.16f ? ahead * Mathf.Clamp((now - 0.12f) / 0.04f, 0, 1)
                : new Vector3(-0.08f, -0.3f, 0.05f).Lerp(ahead, Mathf.SmoothStep(0, 1, Mathf.Min(1, fetched / 0.7f))).Lerp(Vector3.Zero, Mathf.Clamp((fetched - 0.7f) / 0.3f, 0, 1)));
            Vector3 grip = LowerEnd(front);
            MoveLeft(Track(now, (0, m_LeftRest), (0.11f, grip), (0.16f, grip + ahead), (0.3f, grip + new Vector3(-0.1f, -0.4f, 0.1f)), (0.42f, grip + new Vector3(-0.08f, -0.3f, 0.05f)), (0.56f, grip + ahead), (0.62f, grip), (0.7f, grip), (0.9f, m_LeftRest)));
            return;
        }

        bool pulls = model.Round is not null;
        Vector3 muzzle = pulls ? model.Round!.Bounds.GetCenter() + new Vector3(0, 0.02f, 0) : model.Muzzle + new Vector3(0, -0.02f, -0.05f);
        Vector3 pouch = m_LeftRest + new Vector3(-0.08f, -0.36f, 0.1f);
        if (pulls)
        {
            // First the string to the lock, then the new bolt.
            model.Round!.Node.Visible = now > 0.86f;
            var cord = new Vector3(0, model.Round.Bounds.End.Y + 0.01f, model.Round.Bounds.End.Z);
            MoveLeft(Track(now, (0, m_LeftRest), (0.13f, cord + new Vector3(0, 0, -0.2f)), (0.54f, cord), (0.7f, pouch), (0.86f, muzzle), (1, m_LeftRest)));
            position.Z += 0.03f * Track(now, (0.13f, 0), (0.5f, 1), (0.56f, 0));
            return;
        }

        MoveLeft(Track(now, (0, m_LeftRest), (0.3f, pouch), (0.55f, muzzle + new Vector3(0, 0, -0.05f)), (0.68f, muzzle), (0.74f, muzzle + new Vector3(0, 0, -0.04f)), (0.8f, muzzle), (1, m_LeftRest)));
    }

    private void LoseMagazine(MovingPart magazine, Vector3 offset)
    {
        magazine.Node.Visible = true;
        magazine.Move(offset);
        if (IsVisibleInTree() && magazine.Node.Duplicate() is Node3D copy)
        {
            Aabb box = magazine.Bounds;
            float thickness = Mathf.Min(box.Size.X, Mathf.Min(box.Size.Y, box.Size.Z)) / 2;
            // Duplicates of the generated shape and of nodes in models both keep their own place, so the middle is taken without it.
            Vector3 center = magazine.Node.GlobalTransform.AffineInverse() * (m_Model!.GlobalTransform * (box.GetCenter() + offset));
            MagazineFell?.Invoke(copy, magazine.Node.GlobalTransform, center, thickness);
        }

        magazine.Node.Visible = false;
    }

    private Node3D Cartridge(Weapon weapon)
    {
        if (m_Cartridge is null)
        {
            m_Cartridge = LooseParts.CreateCartridge(weapon.Class == WeaponClass.Sniper ? CaseKind.Large : CaseKind.Shell);
            // The tip shows to the muzzle.
            m_Cartridge.Rotation = new Vector3(-Mathf.Pi / 2, 0, 0);
            m_Model!.AddChild(m_Cartridge);
        }

        return m_Cartridge;
    }

    private static Vector3 LowerEnd(MovingPart part)
    {
        Aabb box = part.Bounds;
        return new Vector3(box.GetCenter().X, box.Position.Y + Mathf.Min(0.05f, box.Size.Y * 0.4f), box.GetCenter().Z);
    }

    // ---------- Arms ----------

    private void AddArms(WeaponModel weaponModel, Weapon weapon, Node3D arms)
    {
        weaponModel.AddChild(arms);
        bool compact = weaponModel.SupportHand is { Z: > -PlayerFigure.CompactReach } && arms.HasNode("left_compact");
        string left = weaponModel.LeftMuzzle is not null && arms.HasNode("left_dual") ? "left_dual"
            : weapon.Slot != 1 ? "left_short" : compact ? "left_compact" : "left_long";
        string right = m_InFist ? "right_melee" : "right";
        m_LeftRest = weaponModel.SupportHand ?? Vector3.Zero;
        foreach (Node3D part in arms.GetChildren().OfType<Node3D>())
        {
            part.Visible = part.Name == right || (part.Name == left && weaponModel.SupportHand is not null);
            if (part.Name == left && weaponModel.SupportHand is Vector3 support)
            {
                part.Position = support;
                // A hand that holds the other pistol never leaves it.
                m_Left = weaponModel.LeftMuzzle is null ? part : null;
            }
            else if (part.Name == right)
            {
                (m_Right, m_RightRest) = (part, part.Position);
            }

            if (part.Visible)
            {
                ArmSleeve.Extend(part);
            }
        }
    }

    private void MoveLeft(Vector3 place)
    {
        if (m_Left is not null)
        {
            m_Left.Position = place;
        }
    }

    /// <param name="share">0 at the grip, 1 at the place.</param>
    private void MoveRight(Vector3 place, float share)
    {
        if (m_Right is not null)
        {
            m_Right.Position = m_RightRest.Lerp(place, Mathf.SmoothStep(0, 1, share));
        }
    }

    // ---------- Ways ----------

    /// <summary>Value on a soft line through points in time. Before the first and after the last one it stays.</summary>
    private static float Track(float now, params ReadOnlySpan<(float Time, float Value)> points)
    {
        for (int i = 0; i < points.Length; i++)
        {
            if (now < points[i].Time)
            {
                return i == 0 ? points[0].Value : Mathf.Lerp(points[i - 1].Value, points[i].Value, Mathf.SmoothStep(points[i - 1].Time, points[i].Time, now));
            }
        }

        return points[^1].Value;
    }

    private static Vector3 Track(float now, params ReadOnlySpan<(float Time, Vector3 Value)> points)
    {
        for (int i = 0; i < points.Length; i++)
        {
            if (now < points[i].Time)
            {
                return i == 0 ? points[0].Value : points[i - 1].Value.Lerp(points[i].Value, Mathf.SmoothStep(points[i - 1].Time, points[i].Time, now));
            }
        }

        return points[^1].Value;
    }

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
