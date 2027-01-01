using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SubnetZero.Core;
using Aabb = Godot.Aabb;

namespace SubnetZero.Game;

/// <summary>
/// What both hands do at a weapon: hold it, work its action between two shots and reload it. Everything is calculated from the share of the time
/// that has passed, and the moments fit the sounds. Used for the own arms and for the figures of the others.
/// </summary>
public sealed class HandMoves
{
    /// <summary>A magazine is pulled this far out of the weapon before it goes to the side.</summary>
    private const float MostPull = 0.13f;

    // How long the palm stays at the catch of the bolt, as a share of the reload.
    private const float SlapShare = 0.02f;
    private const float RifleTravel = 0.045f;
    private const float PistolTravel = 0.03f;

    /// <summary>Hands do not go straight through the weapon but around it.</summary>
    private static readonly Vector3 m_LeftAround = new(-0.8f, -0.55f, 0.2f);
    private static readonly Vector3 m_RightAround = new(0.8f, -0.35f, 0.45f);

    private readonly WeaponModel m_Model;
    private readonly Weapon m_Weapon;
    private readonly WeaponHands m_Hands;
    private readonly HandPose m_Support;
    private Node3D? m_Cartridge;
    private float m_Before = -1;

    public HandMoves(WeaponModel model, Weapon weapon, WeaponHands hands)
    {
        (m_Model, m_Weapon, m_Hands) = (model, weapon, hands);
        m_Support = hands.Support ?? hands.Grip;
        (Right, Left) = (hands.Grip, hands.Support);
    }

    /// <summary>Several cases at once out of an opened weapon: kind, count, place and direction in the space of the weapon.</summary>
    public event Action<CaseKind, int, Vector3, Vector3>? CasesPoured;

    /// <summary>The empty magazine falls out of the weapon.</summary>
    public event Action<MovingPart>? MagazineDropped;

    /// <summary>Something hits the weapon.</summary>
    public event Action<float>? Bumped;

    public HandPose Right { get; private set; }

    /// <summary>Null for weapons held with one hand.</summary>
    public HandPose? Left { get; private set; }

    /// <summary>How the weapon itself is moved meanwhile, for the first person.</summary>
    public Vector3 Place { get; private set; }

    public Vector3 Turn { get; private set; }

    /// <summary>True as long as a reload is shown.</summary>
    public bool IsReloading => m_Before >= 0;

    /// <summary>The weapon was empty when the reload began.</summary>
    public bool FromEmpty { get; private set; }

    /// <summary>The hand waits, because the drum still has a grenade for this moment. The sound knows only a full reload, so nothing of it should be heard now.</summary>
    public bool SkipsStep { get; private set; }

    /// <summary>What was in the magazine when the reload began.</summary>
    private int m_Left;

    /// <summary>From this share on nothing happens any more, because a round is still in the chamber: no handle is pulled, and nothing should be heard of it.</summary>
    public static float QuietFrom(Weapon weapon) => weapon.ReloadStyle switch
    {
        ReloadStyle.Shells when weapon.Cycle != WeaponCycle.None => 0.83f,
        ReloadStyle.Magazine when weapon.Cycle == WeaponCycle.Self => 0.67f,
        _ => 1,
    };

    /// <summary>Only a weapon that was shot empty needs its handle.</summary>
    private bool NeedsHandle => FromEmpty || QuietFrom(m_Weapon) >= 1;

    /// <summary>Both hands at rest. Call it first in every frame.</summary>
    public void Hold()
    {
        (Right, Left) = (m_Hands.Grip, m_Hands.Support);
        (Place, Turn) = (Vector3.Zero, Vector3.Zero);
    }

    /// <summary>Pump, bolt and lever between two shots.</summary>
    /// <param name="gentle">Less movement of the weapon while aiming.</param>
    public void Work(float gentle)
    {
        if (!m_Model.CyclesByHand || m_Model.Handle is null)
        {
            return;
        }

        float pull = m_Model.Pull;
        switch (m_Weapon.Cycle)
        {
            case WeaponCycle.Pump:
                Turn += new Vector3(0.05f, 0, -0.07f) * pull * gentle;
                Place += new Vector3(0, -0.006f, 0.012f) * pull * gentle;
                Left = IsReloading ? Left : m_Support.Moved(m_Model.HandleOffset(pull));
                break;
            case WeaponCycle.Bolt when !IsReloading && m_Hands.Handle is { } bolt:
                Turn += new Vector3(0.03f, 0.02f, 0.13f) * pull * gentle;
                Right = Between(m_Hands.Grip, AtBolt(bolt.Pose, pull), m_Model.Reach, m_RightAround);
                break;
            case WeaponCycle.Lever:
                Turn += new Vector3(0.09f, 0, -0.04f) * pull * gentle;
                Right = IsReloading && pull <= 0 ? Right : AtLever(pull);
                break;
        }
    }

    /// <summary>A look into the chamber: the hand at the handle pulls it a little way back.</summary>
    public void CheckChamber(float share, float pull)
    {
        if (m_Hands.Handle is not { } handle)
        {
            return;
        }

        HandPose rest = handle.Right ? m_Hands.Grip : m_Support;
        HandPose at = m_Weapon.Cycle == WeaponCycle.Bolt && m_Model.Handle is not null ? AtBolt(handle.Pose, pull) : handle.Pose.Moved(m_Model.HandleOffset(pull));
        HandPose hand = Follow(share, handle.Right ? m_RightAround : m_LeftAround, (0.08f, rest), (0.27f, at), (0.7f, at), (0.9f, rest));
        (Right, Left) = handle.Right ? (hand, Left) : (Right, hand);
    }

    /// <summary>Everything back to its place.</summary>
    public void Rest()
    {
        m_Before = -1;
        FromEmpty = false;
        SkipsStep = false;
        (m_Model.PulledByHand, m_Model.Opened, m_Model.CoverOpened, m_Model.HeldOpen) = (0, 0, 0, false);
        if (m_Model.Magazine is MovingPart magazine)
        {
            magazine.Move(Vector3.Zero);
            magazine.Node.Visible = !magazine.IsGenerated;
            m_Model.HasRounds = true;
        }

        m_Model.EmptyBarrel(0, false);
        m_Model.EmptyBarrel(1, false);
        m_Model.IsDrumEmpty = false;
        if (m_Cartridge is not null)
        {
            m_Cartridge.Visible = false;
        }
    }

    /// <param name="now">Share of the reload, 0 to 1.</param>
    /// <param name="left">Rounds in the magazine at the start.</param>
    /// <param name="pouch">Where the new ammunition comes from, seen from the weapon.</param>
    public void Reload(float now, int left, Vector3 pouch)
    {
        if (m_Before < 0)
        {
            Rest();
            FromEmpty = left == 0;
            m_Left = left;
        }

        // A correction by the server never plays anything twice.
        float before = m_Before;
        m_Before = now = Mathf.Clamp(Mathf.Max(before, now), 0, 1);
        bool Passed(float moment) => before < moment && now >= moment;
        switch (m_Weapon.ReloadStyle)
        {
            case ReloadStyle.Shells:
                Shells(now, Passed, pouch);
                break;
            case ReloadStyle.Cylinder:
                Cylinder(now, Passed, pouch);
                break;
            case ReloadStyle.Break:
                Break(now, Passed, pouch);
                break;
            case ReloadStyle.Front:
                Front(now, Passed, pouch);
                break;
            default:
                if (m_Model.LeftMuzzle is not null)
                {
                    Pair(now, Passed);
                }
                else
                {
                    Magazine(now, Passed, pouch);
                }

                break;
        }
    }

    // ---------- Magazines, drums and boxes ----------

    /// <summary>Moments of a reload as shares of its time. They fit the sounds, which play over the whole time.</summary>
    private readonly record struct Moments(float Catch, float Out, float In, float Ready, float PullFrom, float Pulled, float Home);

    private Moments MomentsOf() => m_Weapon.ReloadStyle switch
    {
        ReloadStyle.Belt when m_Weapon.Class == WeaponClass.Special => new(0.12f, 0.2f, 0.5f, 0.81f, 0.83f, 0.84f, 0.95f),
        ReloadStyle.Belt => new(0.2f, 0.24f, 0.43f, 0.72f, 0.825f, 0.865f, 0.93f),
        _ when m_Weapon.Cycle == WeaponCycle.Bolt => new(0.19f, 0.25f, 0.585f, 0.66f, 0.8f, 0.86f, 0.92f),
        _ when m_Weapon.Slot == 2 => new(0.09f, 0.155f, 0.565f, 0.62f, 0.765f, 0.83f, 0.86f),
        _ => new(0.09f, 0.155f, 0.565f, 0.62f, 0.75f, 0.8f, 0.885f),
    };

    private void Magazine(float now, Func<float, bool> passed, Vector3 pouch)
    {
        Moments moments = MomentsOf();
        bool belt = m_Weapon.ReloadStyle == ReloadStyle.Belt;
        bool small = m_Weapon.Slot == 2;
        bool covered = m_Model.Cover is not null;
        bool heavy = belt || m_Model.Magazine is { } large && large.Bounds.Size.X > 0.055f;
        // An empty magazine just falls. One with rounds in it, and everything heavy, is taken out by hand.
        bool falls = FromEmpty && !heavy && m_Weapon.Cycle == WeaponCycle.Self;

        float tilt = Track(now, (0, 0), (moments.Catch, 1), (moments.Ready, 1), (moments.Ready + 0.12f, 0));
        float reach = Track(now, (0.17f, 0), (0.34f, 1), (moments.In - 0.12f, 1), (moments.In, 0));
        Turn += (belt ? new Vector3(0.13f, 0.12f, 0.16f) : small ? new Vector3(0.42f, 0.26f, -0.34f) : new Vector3(0.24f, 0.2f, -0.5f)) * tilt;
        Place += (belt ? new Vector3(-0.03f, 0.06f, 0.02f) : small ? new Vector3(-0.07f, 0.125f, 0.0f) : new Vector3(-0.05f, 0.07f, 0.03f)) * tilt;
        Turn += new Vector3(-0.05f, 0.05f, 0.07f) * reach;
        if (falls)
        {
            // A flick of the wrist throws the empty one out.
            Turn += new Vector3(0.1f, -0.06f, -0.34f) * Track(now, (moments.Catch - 0.02f, 0), (moments.Out, 1), (moments.Out + 0.1f, 0));
        }

        HandPose? hand = null;
        if (m_Model.Magazine is MovingPart magazine)
        {
            hand = Swap(magazine, moments, falls, covered, now, passed, pouch);
        }

        if (passed(moments.In))
        {
            Bumped?.Invoke(heavy ? 1.3f : 1);
        }

        Turn += new Vector3(0.09f, 0, 0) * Track(now, (moments.In - 0.02f, 0), (moments.In, 1), (moments.In + 0.05f, 0));
        if (covered)
        {
            m_Model.CoverOpened = Track(now, (0.08f, 0), (0.14f, 1), (0.675f, 1), (0.72f, 0));
            if (passed(0.72f))
            {
                Bumped?.Invoke(1.2f);
            }
        }

        Handle(now, moments, passed, hand);
    }

    /// <summary>The old magazine leaves and the new one comes. Returns the left hand until it is done.</summary>
    private HandPose Swap(MovingPart magazine, Moments moments, bool falls, bool covered, float now, Func<float, bool> passed, Vector3 pouch)
    {
        HandPose grip = m_Hands.Magazine ?? m_Support.Shifted(LowerEnd(magazine) - (m_Model.SupportHand ?? Vector3.Zero));
        Aabb box = magazine.Bounds;
        bool belt = m_Weapon.ReloadStyle == ReloadStyle.Belt;
        // The magazine of a pistol leaves along its grip.
        Vector3 down = m_Weapon.Slot == 2 ? new Vector3(0, -0.96f, 0.28f) : Vector3.Down;
        float length = belt ? 0.09f : m_Weapon.Slot == 2 ? 0.115f : Mathf.Min(MostPull, box.Size.Y * 0.75f);
        // Some rifles hook the magazine in at its front edge and rock it back.
        bool rocks = !belt && m_Weapon.Class == WeaponClass.Rifle && m_Hands.Handle is { Right: true };
        var front = new Vector3(0, box.End.Y, box.Position.Z);
        Transform3D outside = Offset(down * length);
        Transform3D hooked = rocks ? Around(front, Vector3.Right, 0.42f, down * 0.012f) : Offset(down * length * 0.55f);
        Transform3D beside = Around(box.GetCenter(), new Vector3(0.6f, 0.3f, 0.7f).Normalized(), 0.34f, (down * length * 1.15f) + new Vector3(-0.035f, 0, 0.03f));
        Transform3D away = Around(grip.Place.Origin, Vector3.Right, -0.7f, pouch - grip.Place.Origin);
        float fetched = moments.In - ((moments.In - moments.Out) * 0.46f);
        float beforeHook = Mathf.Lerp(fetched, moments.In, 0.52f), atHook = Mathf.Lerp(fetched, moments.In, 0.74f);

        Transform3D place;
        if (now < moments.Out + 0.03f && falls)
        {
            // It falls faster and faster.
            float share = Mathf.Clamp((now - moments.Catch) / (moments.Out + 0.03f - moments.Catch), 0, 1);
            place = Offset(down * length * 1.1f * share * share);
        }
        else
        {
            place = Track(now, (moments.Catch, Transform3D.Identity), (moments.Out + 0.03f, outside), ((moments.Out + fetched) / 2, away), (fetched, away), (beforeHook, beside), (atHook, hooked), (moments.In, Transform3D.Identity));
        }

        magazine.Place(place);
        // The old one is out of sight before the new one comes.
        m_Model.HasRounds = !FromEmpty || now > (moments.Out + fetched) / 2;
        magazine.Node.Visible = !magazine.IsGenerated || (now > moments.Catch && now < moments.In);
        if (falls)
        {
            if (passed(moments.Out + 0.03f))
            {
                MagazineDropped?.Invoke(magazine);
            }

            magazine.Node.Visible &= now < moments.Out + 0.03f || now > (moments.Out + fetched) / 2;
        }

        if (falls && now < (moments.Out + fetched) / 2)
        {
            return Follow(now, m_LeftAround, (0.03f, m_Support), (((moments.Out + fetched) / 2) - 0.02f, grip.Moved(away)));
        }

        HandPose held = grip.Moved(place);
        if (now < moments.Catch)
        {
            HandPose first = covered && m_Hands.Cover is HandPose lid
                ? Follow(now, m_LeftAround, (0, m_Support), (0.07f, lid), (0.14f, lid.Moved(m_Model.CoverOffset(1))), (moments.Catch, grip))
                // Out of a handle on top the hand goes upwards first.
                : m_Support.Place.Origin.Y > grip.Place.Origin.Y + 0.15f
                ? Follow(now, m_LeftAround, (0, m_Support), (0.045f, m_Support.Shifted(new Vector3(-0.07f, 0.06f, 0)).Opened(0.8f)), (moments.Catch - 0.015f, grip))
                : Follow(now, m_LeftAround, (0, m_Support), (moments.Catch - 0.015f, grip));
            return first;
        }

        if (now <= moments.In + 0.004f)
        {
            return held;
        }

        if (belt && m_Weapon.Class == WeaponClass.Special)
        {
            // The tank is screwed tight.
            float twist = Mathf.Sin(Mathf.Clamp((now - 0.6f) / 0.2f, 0, 1) * Mathf.Tau * 4) * 0.07f;
            return Follow(now, m_LeftAround, (moments.Ready, grip.Moved(Around(box.GetCenter(), Vector3.Back, twist, Vector3.Zero))), (moments.PullFrom + 0.05f, m_Support));
        }

        if (covered && m_Hands.Cover is HandPose cover)
        {
            // The belt goes in, then the lid is slammed.
            HandPose open = cover.Moved(m_Model.CoverOffset(1));
            HandPose feeding = cover.Shifted(new Vector3(-0.065f, 0.018f, 0.04f));
            return now < 0.675f ? Follow(now, m_LeftAround, (moments.In, grip), (0.53f, feeding), (0.6f, feeding.Shifted(new Vector3(0.012f, 0, 0))), (0.63f, feeding.Shifted(new Vector3(0.006f, -0.006f, 0))), (0.65f, open.Shifted(new Vector3(-0.04f, 0.02f, -0.05f))), (0.675f, open))
                : now < 0.725f ? cover.Moved(m_Model.CoverOffset(m_Model.CoverOpened)) : Follow(now, m_LeftAround, (0.735f, cover), (0.8f, m_Support));
        }

        // A slap from below, to be sure.
        float slap = belt ? 0.72f : moments.In + 0.036f;
        HandPose slapped = Follow(now, m_LeftAround, (moments.In, grip), (slap - 0.018f, grip.Shifted(down * 0.035f).Opened(0.35f)), (slap, grip.Shifted(down * 0.002f)), (slap + 0.015f, grip));
        if (passed(slap))
        {
            Bumped?.Invoke(0.8f);
        }

        return slapped;
    }

    /// <summary>The rest of a reload with a magazine: the handle, and both hands back to their places.</summary>
    private void Handle(float now, Moments moments, Func<float, bool> passed, HandPose? left)
    {
        bool belt = m_Weapon.ReloadStyle == ReloadStyle.Belt;
        float done = belt ? (m_Model.Cover is not null ? 0.8f : 0.735f) : moments.In + 0.052f;
        HandPose last = left ?? m_Support;
        if (m_Weapon.Cycle == WeaponCycle.Bolt && m_Hands.Handle is { } bolt)
        {
            // Open during the whole time, the hand is needed below.
            m_Model.PulledByHand = Track(now, (0.022f, 0), (0.05f, 0.3f), (0.09f, 1), (moments.PullFrom, 1), (moments.Pulled, 0.3f), (moments.Home, 0));
            HandPose held = AtBolt(bolt.Pose, m_Model.PulledByHand);
            Right = Follow(now, m_RightAround, (0, m_Hands.Grip), (0.022f, held), (0.1f, held), (0.19f, m_Hands.Grip), (0.66f, m_Hands.Grip), (moments.PullFrom - 0.02f, held), (moments.Home + 0.005f, held), (0.99f, m_Hands.Grip));
            Left = now < done ? last : Follow(now, m_LeftAround, (done, last), (0.76f, m_Support));
            Turn += new Vector3(0.02f, 0.03f, 0.16f) * (Track(now, (0, 0), (0.05f, 1), (0.12f, 0)) + Track(now, (0.74f, 0), (0.82f, 1), (0.96f, 0)));
            Bump(passed(moments.Home), 0.7f);
            return;
        }

        if (!NeedsHandle || m_Hands.Handle is not { } handle || (m_Weapon.Cycle != WeaponCycle.Self))
        {
            // Nothing to pull. The hand finds back, and the weapon settles with a short shake.
            Left = now < done ? last : Follow(now, m_LeftAround, (done, last), (Mathf.Max(done + 0.1f, 0.79f), m_Support));
            float settled = belt ? moments.Home : 0.82f;
            Turn += new Vector3(0.05f, 0, -0.05f) * Track(now, (settled - 0.06f, 0), (settled, 1), (settled + 0.1f, 0));
            Bump(passed(settled), 0.5f);
            return;
        }

        bool pistol = m_Weapon.Slot == 2;
        bool pulls = m_Model.Handle is not null;
        float pull = pulls ? Track(now, (moments.PullFrom, 0), (moments.Pulled, 1), (moments.Home - 0.022f, 1), (moments.Home, 0)) : 0;
        m_Model.HeldOpen = pistol && now < moments.Pulled;
        m_Model.PulledByHand = pull;
        float back = pistol ? Mathf.Max(pull, m_Model.HeldOpen ? 0.9f : 0) * PistolTravel : pull * RifleTravel;
        HandPose at = handle.Pose.Shifted(new Vector3(0, 0, back));
        if (!pulls)
        {
            // The flat hand hits the catch.
            at = handle.Pose.Shifted(new Vector3(-0.055f, -0.01f, 0.01f) * Track(now, (moments.Pulled - 0.03f, 1), (moments.Pulled, 0), (moments.Pulled + SlapShare, 0), (moments.Pulled + SlapShare + 0.04f, 0.8f)));
            Bump(passed(moments.Pulled), 0.8f);
        }

        // After a hit the hand goes on to its place at once. Resting there it would look as if it held on to nothing.
        float letGo = pulls ? moments.Home - 0.018f : moments.Pulled + SlapShare;
        float free = pulls ? moments.Home + 0.01f : letGo + 0.03f;
        // The hand flies on a little when the handle slips out of it.
        // A knob in the middle sits on the top, so the hand has to lift off before it goes around the weapon.
        bool onTop = !pistol && pulls && Mathf.Abs(m_Model.Handle!.Bounds.GetCenter().X) < 0.004f;
        HandPose released = handle.Pose.Shifted(new Vector3(onTop ? -0.09f : handle.Right ? 0.03f : -0.03f, onTop ? 0.05f : 0.005f, (pistol ? PistolTravel : RifleTravel) + 0.03f)).Opened(0.4f);
        if (handle.Right)
        {
            Left = now < done ? last : Follow(now, m_LeftAround, (done, last), (0.74f, m_Support));
            Right = now < letGo ? Follow(now, m_RightAround, (moments.PullFrom - 0.11f, m_Hands.Grip), (moments.PullFrom - 0.01f, at)) : Follow(now, m_RightAround, (letGo, at), (moments.Home + 0.01f, released), (0.985f, m_Hands.Grip));
        }
        else
        {
            Left = now < done ? last : now < letGo ? Follow(now, m_LeftAround, (done, last), (moments.PullFrom - 0.01f, at)) : Follow(now, m_LeftAround, (letGo, at), (free, pulls ? released : at), (pulls ? 0.985f : 0.94f, m_Support));
        }

        float hands = Track(now, (moments.PullFrom - 0.07f, 0), (moments.PullFrom, 1), (pulls ? moments.Home : letGo, 1), (pulls ? 1 : 0.96f, 0));
        Turn += (pistol ? new Vector3(0.1f, 0.2f, 0.1f) : onTop ? new Vector3(0.03f, -0.03f, 0.6f) : handle.Right ? new Vector3(0.04f, 0.06f, 0.3f) : new Vector3(0.05f, -0.03f, -0.2f)) * hands;
        // Turned to the left and lower, the arm to a knob on the top stays out of the view.
        Place += (onTop ? new Vector3(0.02f, -0.06f, -0.03f) : pistol ? new Vector3(-0.05f, 0.03f, 0.05f) : new Vector3(-0.02f, 0.02f, 0.02f)) * hands;
        Turn += new Vector3(0.05f, 0, 0) * pull;
        Place += new Vector3(0, 0, 0.014f) * pull;
        Bump(pulls && passed(moments.Home), 0.8f);
    }

    /// <summary>The fingers go down with a lever, the thumb leaves the stock for it and the palm slides to the side.</summary>
    private HandPose AtLever(float pull)
    {
        float open = Mathf.Sqrt(pull);
        return m_Hands.Grip.Moved(m_Model.HandleOffset(pull)).Shifted(new Vector3(0.05f * open, 0, 0)).ThumbOpened(open);
    }

    /// <summary>The handle of a bolt goes up and back. The hand follows the ball at its end and turns only a little with it.</summary>
    private HandPose AtBolt(HandPose pose, float pull)
    {
        Transform3D moved = m_Model.HandleOffset(pull);
        Aabb box = m_Model.Handle!.Bounds;
        var ball = new Vector3(box.End.X - 0.008f, box.Position.Y + 0.008f, box.GetCenter().Z);
        var turn = new Basis(Quaternion.Identity.Slerp(moved.Basis.GetRotationQuaternion(), 0.35f));
        return pose.Moved(new Transform3D(turn, (moved * ball) - (turn * ball)));
    }

    /// <summary>Two pistols: both magazines fall, then both weapons go down to the belt, one after the other.</summary>
    private void Pair(float now, Func<float, bool> passed)
    {
        float up = Track(now, (0, 0), (0.05f, 1), (0.13f, 1), (0.2f, 0));
        float first = Track(now, (0.13f, 0), (0.22f, 1), (0.3f, 1), (0.39f, 0));
        float second = Track(now, (0.55f, 0), (0.7f, 1), (0.79f, 1), (0.89f, 0));
        Turn += (new Vector3(0.55f, 0, 0) * up) - (new Vector3(0.55f, 0, 0.12f) * first) - (new Vector3(0.5f, 0, -0.12f) * second);
        Place += (new Vector3(0, 0.04f, 0.03f) * up) - (new Vector3(0, 0.1f, 0) * first) - (new Vector3(0, 0.09f, 0) * second);
        m_Model.HeldOpen = FromEmpty && now < 0.4f;
        if (m_Model.Magazine is MovingPart magazine)
        {
            float share = Mathf.Clamp((now - 0.05f) / 0.05f, 0, 1);
            m_Model.HasRounds = !FromEmpty || now > 0.2f;
            magazine.Move(now < 0.1f ? new Vector3(0, -0.1f, 0.03f) * share * share : Vector3.Zero);
            if (passed(0.1f))
            {
                MagazineDropped?.Invoke(magazine);
            }

            magazine.Node.Visible = !magazine.IsGenerated && now is < 0.1f or > 0.26f;
        }

        Bump(passed(0.27f) || passed(0.4f) || passed(0.77f) || passed(0.9f), 0.9f);
    }

    // ---------- Single cartridges ----------

    private void Shells(float now, Func<float, bool> passed, Vector3 pouch)
    {
        bool drum = m_Model.Cylinder is not null;
        bool lever = m_Weapon.Cycle == WeaponCycle.Lever;
        int count = drum ? Math.Clamp(m_Weapon.Magazine, 1, 6) : lever ? 7 : 6;
        float first = drum ? 0.12f : lever ? 0.05f : 0.06f;
        float last = drum ? 0.76f : 0.74f;
        float gap = (last - first) / Math.Max(1, count - 1);
        float tilt = Track(now, (0, 0), (0.045f, 1), (last + 0.04f, 1), (last + 0.11f, 0));
        Turn += (drum ? new Vector3(0.3f, 0.15f, 0.1f) : lever ? new Vector3(0.16f, 0.1f, 0.42f) : new Vector3(0.24f, 0.16f, -0.72f)) * tilt;
        Place += (lever ? new Vector3(-0.08f, 0.05f, 0.02f) : new Vector3(-0.05f, 0.07f, 0.03f)) * tilt;
        m_Model.Opened = drum ? Track(now, (0.02f, 0), (0.08f, 1), (0.82f, 1), (0.87f, 0)) : 0;

        // Behind the chamber at the top of the drum that has swung out, see WeaponModel.
        Vector3 size = m_Model.Cylinder?.Bounds.Size ?? Vector3.Zero;
        Vector3 gate = drum ? m_Model.Cylinder!.Bounds.GetCenter() + new Vector3(-size.X * 0.85f, WeaponModel.ChamberDistance - (size.X * 0.255f), (size.Z / 2) + (LooseParts.GrenadeLength / 2) + 0.012f)
            : lever ? new Vector3(0.052f, 0.026f, -0.02f) : new Vector3(0, -0.03f, -0.035f);
        Vector3 inside = new(lever ? -0.034f : 0, drum || lever ? 0 : 0.038f, drum ? -LooseParts.GrenadeLength - 0.012f : -0.055f);
        // -0.5 to 0.5 around the moment in which one cartridge reaches the weapon.
        float place = (now - first) / gap;
        // Only a drum shows what is still inside. The missing grenades then come at some of the usual moments, the last one always at the end.
        int left = drum ? Math.Clamp(m_Left, 0, count - 1) : 0;
        int missing = count - left;
        int Step(int index) => count - 1 - ((missing - 1 - index) * count / missing);
        int current = 0;
        while (current < missing - 1 && place > (Step(current) + Step(current + 1)) / 2f)
        {
            current++;
        }

        float share = place - Step(current);
        int heard = Mathf.FloorToInt(place + 0.08f);
        SkipsStep = left > 0 && heard >= 0 && heard < count - 1 && !Enumerable.Range(0, missing).Any(index => Step(index) == heard);
        bool right = m_Hands.Shell?.Right ?? false;
        // The right hand has its cartridges at the right side of the belt.
        Vector3 start = right ? gate + new Vector3(0.1f, -0.13f, 0.09f) : pouch.Lerp(gate, 0.25f);
        Vector3 round = Track(share, (-0.5f, start), (-0.06f, gate), (0.06f, gate), (0.24f, gate + inside), (0.5f, gate + inside));
        // The hand only pushes from behind and does not go in.
        Vector3 fingers = Track(share, (-0.5f, start), (-0.06f, gate), (0.06f, gate), (0.24f, gate + new Vector3(0, 0, inside.Z * 0.3f)), (0.5f, start));
        HandPose shell = m_Hands.Shell?.Pose ?? Loose();
        HandPose rest = right ? m_Hands.Grip : m_Support;
        Vector3 around = right ? m_RightAround : m_LeftAround;
        HandPose busy = shell.Shifted(fingers).Opened(Track(share, (0.16f, 0), (0.3f, 0.5f), (0.46f, 0)));
        Node3D cartridge = Cartridge();
        cartridge.Visible = share is > -0.5f and < 0.23f && place > -0.5f && place < count - 0.5f;
        cartridge.Position = round;
        if (drum && now > 0.02f)
        {
            int loaded = left + current + (share >= 0.23f ? 1 : 0);
            // It turns on after a grenade has gone in.
            m_Model.ShowChambers(loaded, share >= 0.23f ? Mathf.Clamp((share - 0.23f) / 0.2f, 0, 1) - 1 : 0);
        }

        // Every shell gives the weapon a small push.
        float push = Track(share, (0, 0), (0.12f, 1), (0.4f, 0));
        Turn += new Vector3(0.02f, 0, 0.03f) * push * tilt;

        float end = last + (gap * 0.3f);
        float begin = Mathf.Max(0.005f, first - (gap * 0.45f));
        HandPose hand = now < begin ? right ? Follow(now, around, (0, rest), (begin * 0.5f, rest.Shifted(new Vector3(0.06f, -0.03f, 0)).Opened(0.6f)), (begin, busy)) : Follow(now, around, (0, rest), (begin, busy)) : busy;
        bool finish = NeedsHandle && !drum;
        bool elsewhere = m_Weapon.Cycle == WeaponCycle.Self && m_Hands.Handle is not null;
        if (now > end)
        {
            // A hand that has to go around the stock takes the way through a point beside it.
            hand = right ? Follow(now, around, (end, shell.Shifted(gate).Opened(0.5f)), (0.81f, rest.Shifted(new Vector3(0.06f, -0.03f, 0)).Opened(0.6f)), (0.855f, rest))
                : Follow(now, around, (end, shell.Shifted(gate).Opened(0.5f)), (0.855f, rest));
        }

        float pull = !finish ? 0 : lever ? Track(now, (0.82f, 0), (0.875f, 1), (0.89f, 1), (0.935f, 0)) : m_Weapon.Cycle == WeaponCycle.Pump ? Track(now, (0.86f, 0), (0.895f, 1), (0.915f, 1), (0.95f, 0))
            : Track(now, (0.865f, 0), (0.9f, 1), (0.925f, 1), (0.945f, 0));
        m_Model.PulledByHand = pull;
        if (right)
        {
            Right = pull > 0 ? AtLever(pull) : hand;
        }
        else
        {
            Left = pull > 0 && m_Weapon.Cycle == WeaponCycle.Pump ? m_Support.Moved(m_Model.HandleOffset(pull)) : hand;
        }

        if (finish && elsewhere && m_Hands.Handle is { } handle && now > end)
        {
            HandPose at = handle.Pose.Shifted(new Vector3(0, 0, pull * RifleTravel));
            HandPose track = Follow(now, handle.Right ? m_RightAround : m_LeftAround, (0.77f, handle.Right ? m_Hands.Grip : m_Support), (0.86f, at), (0.935f, at), (1, handle.Right ? m_Hands.Grip : m_Support));
            (Right, Left) = handle.Right ? (track, Left) : (Right, now < 0.8f ? Left : track);
            Turn += new Vector3(0.04f, 0.05f, 0.28f) * Track(now, (0.78f, 0), (0.86f, 1), (0.94f, 1), (1, 0));
        }

        Turn += new Vector3(0.07f, 0, -0.04f) * pull;
        Bump(finish && passed(0.945f), 0.9f);
        Bump(drum && passed(0.87f), 1.1f);
    }

    /// <summary>A revolver: the empty cases fall, then all six come at once with a loader.</summary>
    private void Cylinder(float now, Func<float, bool> passed, Vector3 pouch)
    {
        m_Model.Opened = Track(now, (0.04f, 0), (0.075f, 1), (0.785f, 1), (0.83f, 0));
        float opened = m_Model.Opened;
        // First the muzzle up so that the cases fall out, then down for the new ones, and a flick closes it.
        Turn += new Vector3(Track(now, (0.05f, 0), (0.17f, 0.95f), (0.29f, 0.95f), (0.42f, -0.3f), (0.7f, -0.3f), (0.83f, 0.12f), (1, 0)), 0.15f * opened, Track(now, (0.02f, 0), (0.1f, 0.35f), (0.76f, 0.35f), (0.83f, -0.42f), (1, 0)));
        Place += new Vector3(-0.06f, 0.06f, 0.05f) * opened;
        Aabb box = m_Model.Cylinder?.Bounds ?? new Aabb(-0.02f, 0.02f, -0.04f, 0.04f, 0.04f, 0.06f);
        // The drum swings out to the left, see WeaponModel.
        Vector3 drum = box.GetCenter() + new Vector3(-box.Size.X * 0.85f, -box.Size.X * 0.26f, 0);
        if (passed(0.24f))
        {
            CasesPoured?.Invoke(CaseKind.Pistol, 6, drum + new Vector3(0, 0, 0.04f), Vector3.Back);
        }

        // Nothing is left in it until the loader has pushed the new ones in.
        m_Model.IsDrumEmpty = now is >= 0.24f and < 0.57f;
        Vector3 behind = drum + new Vector3(0, 0, (box.Size.Z / 2) + 0.018f);
        Node3D loader = Cartridge();
        loader.Visible = now is > 0.34f and < 0.7f;
        Vector3 place = Track(now, (0.36f, pouch), (0.5f, behind + new Vector3(-0.01f, 0, 0.05f)), (0.57f, behind), (0.655f, behind), (0.7f, behind + new Vector3(-0.09f, -0.16f, 0.1f)));
        loader.Position = place;
        loader.Rotation = new Vector3(0, 0, Track(now, (0.6f, 0), (0.65f, 0.5f)));
        HandPose hold = m_Hands.Shell?.Pose ?? Loose();
        HandPose side = hold.Shifted(drum + new Vector3(-0.03f, -0.035f, 0.01f)).Opened(0.5f);
        HandPose front = hold.Shifted(drum + new Vector3(-0.02f, -0.02f, -(box.Size.Z / 2) - 0.045f)).Opened(0.3f);
        HandPose loading = hold.Shifted(place);
        Left = now is > 0.36f and < 0.655f ? loading
            : now < 0.5f ? Follow(now, m_LeftAround, (0, m_Support), (0.05f, side), (0.1f, side), (0.165f, front), (0.215f, front.Shifted(new Vector3(0, 0, 0.022f))), (0.25f, front), (0.36f, hold.Shifted(pouch)))
            : Follow(now, m_LeftAround, (0.655f, hold.Shifted(behind)), (0.69f, hold.Shifted(behind + new Vector3(-0.05f, -0.02f, 0.05f)).Opened(0.8f)), (0.775f, side), (0.83f, side.Shifted(new Vector3(box.Size.X * 0.8f, 0.01f, 0))), (0.985f, m_Support));
        Bump(passed(0.215f) || passed(0.57f), 0.7f);
        Bump(passed(0.83f), 1.1f);
    }

    private void Break(float now, Func<float, bool> passed, Vector3 pouch)
    {
        m_Model.Opened = Track(now, (0.07f, 0), (0.13f, 1), (0.83f, 1), (0.88f, 0));
        Turn += new Vector3(0.28f, 0.14f, 0.14f) * m_Model.Opened;
        // Snapped shut with a flick of the wrist.
        Turn += new Vector3(Track(now, (0.78f, 0), (0.84f, -0.22f), (0.885f, 0.16f), (1, 0)), 0, 0);
        Place += new Vector3(-0.06f, 0.04f, 0.03f) * m_Model.Opened;
        Aabb box = m_Model.Barrels?.Bounds ?? new Aabb(-0.03f, 0.03f, -0.2f, 0.06f, 0.05f, 0.2f);
        Transform3D folded = m_Model.BarrelsOffset(1);
        var chamber = new Vector3(0, m_Model.Muzzle.Y, box.End.Z - 0.03f);
        if (passed(0.29f))
        {
            CasesPoured?.Invoke(CaseKind.Shell, m_Weapon.Magazine, folded * (chamber + new Vector3(0, 0.01f, 0.06f)), (folded.Basis * Vector3.Back) + new Vector3(0, 0.6f, 0));
        }

        // Empty from the moment the cases fly out until the new shell is in, each barrel for itself.
        m_Model.EmptyBarrel(0, now is >= 0.29f and < 0.54f);
        m_Model.EmptyBarrel(1, now is >= 0.29f and < 0.68f);
        bool second = now > 0.59f;
        float side = second ? 0.0125f : -0.0125f;
        float at = second ? 0.68f : 0.54f;
        // Seen from the barrels, so that the shell slides straight into its chamber.
        Vector3 before = chamber + new Vector3(side, 0, 0.085f);
        Vector3 start = folded.AffineInverse() * (second ? pouch.Lerp(folded * before, 0.55f) : pouch);
        Vector3 place = Track(now, (at - (second ? 0.08f : 0.2f), start), (at - 0.03f, before), (at, chamber + new Vector3(side, 0, 0)));
        Node3D cartridge = Cartridge();
        cartridge.Visible = now > 0.35f && now < 0.685f;
        cartridge.Transform = folded * new Transform3D(Basis.Identity, place);
        HandPose hold = m_Hands.Shell?.Pose ?? Loose();
        HandPose pushing = hold.Moved(folded * Offset(new Vector3(place.X, place.Y, Mathf.Max(place.Z, chamber.Z + 0.05f)))).Opened(Track(now, (at - 0.02f, 0), (at + 0.01f, 0.35f)));
        HandPose holding = m_Support.Moved(m_Model.BarrelsOffset(m_Model.Opened));
        Left = now < 0.34f ? Follow(now, m_LeftAround, (0.15f, holding), (0.34f, hold.Shifted(pouch)))
            : now < 0.69f ? (now is > 0.55f and < 0.605f ? Follow(now, m_LeftAround, (0.55f, hold.Moved(folded * Offset(chamber + new Vector3(-0.0125f, 0, 0.05f))).Opened(0.35f)), (0.6f, pushing)) : pushing)
            : Follow(now, m_LeftAround, (0.69f, pushing), (0.8f, holding), (0.88f, holding));
        Bump(passed(0.54f) || passed(0.68f), 0.4f);
        Bump(passed(0.88f), 1.3f);
    }

    /// <summary>One thing is put into the front: cartridge of a shock device, bolt of a crossbow, potato.</summary>
    private void Front(float now, Func<float, bool> passed, Vector3 pouch)
    {
        float tilt = Track(now, (0, 0), (0.12f, 1), (0.84f, 1), (0.97f, 0));
        Turn += new Vector3(0.24f, 0.3f, -0.12f) * tilt;
        Place += new Vector3(-0.06f, 0.03f, 0.06f) * tilt;
        if (m_Model.Magazine is MovingPart front)
        {
            var ahead = new Vector3(0, 0, -0.06f);
            HandPose grip = m_Hands.Magazine ?? m_Support.Shifted(LowerEnd(front) - (m_Model.SupportHand ?? Vector3.Zero));
            Transform3D away = Offset(pouch - grip.Place.Origin);
            Transform3D place = Track(now, (0.12f, Transform3D.Identity), (0.17f, Offset(ahead)), (0.3f, away), (0.4f, away), (0.56f, Offset(ahead)), (0.62f, Transform3D.Identity));
            front.Place(place);
            Left = now < 0.12f ? Follow(now, m_LeftAround, (0, m_Support), (0.11f, grip)) : now < 0.63f ? grip.Moved(place) : Follow(now, m_LeftAround, (0.66f, grip), (0.85f, m_Support));
            Bump(passed(0.62f), 0.9f);
            return;
        }

        HandPose hold = m_Hands.Shell?.Pose ?? Loose();
        if (m_Model.Round is MovingPart round)
        {
            // First the string to the lock, then the new bolt.
            var cord = new Vector3(0, round.Bounds.End.Y + 0.004f, round.Bounds.End.Z);
            float drawn = Track(now, (0.13f, 0), (0.5f, 1));
            // In small steps like the ratchet.
            drawn = Mathf.Lerp(drawn, (Mathf.Floor(drawn * 9) + Mathf.SmoothStep(0.2f, 1, (drawn * 9) % 1)) / 9, 0.6f);
            Vector3 center = round.Bounds.GetCenter();
            Vector3 way = Track(now, (0.7f, pouch - center), (0.82f, new Vector3(0, 0.035f, -0.03f)), (0.86f, Vector3.Zero));
            round.Move(now < 0.7f ? Vector3.Zero : way);
            round.Node.Visible = now > 0.7f;
            HandPose hook = m_Hands.Cover ?? hold.Shifted(cord + new Vector3(0, 0.017f, 0));
            Left = now < 0.13f ? Follow(now, m_LeftAround, (0, m_Support), (0.12f, hook.Shifted(new Vector3(0, 0, -0.18f))))
                : now < 0.55f ? hook.Shifted(new Vector3(0, 0, -0.18f * (1 - drawn)))
                : now < 0.7f ? Follow(now, m_LeftAround, (0.55f, hook), (0.7f, hold.Shifted(pouch)))
                : now < 0.865f ? hold.Shifted(center + way) : Follow(now, m_LeftAround, (0.865f, hold.Shifted(center)), (1, m_Support));
            Place += new Vector3(0, 0, 0.03f) * Track(now, (0.13f, 0), (0.5f, 1), (0.56f, 0));
            Bump(passed(0.54f), 0.9f);
            return;
        }

        Vector3 muzzle = m_Model.Muzzle + new Vector3(0, -0.01f, -0.06f);
        Left = Follow(now, m_LeftAround, (0, m_Support), (0.3f, hold.Shifted(pouch)), (0.55f, hold.Shifted(muzzle + new Vector3(0, 0, -0.05f))), (0.68f, hold.Shifted(muzzle)), (0.74f, hold.Shifted(muzzle + new Vector3(0, 0, -0.04f))), (0.8f, hold.Shifted(muzzle)), (1, m_Support));
        Bump(passed(0.68f) || passed(0.8f), 0.6f);
    }

    // ---------- Things and ways ----------

    /// <summary>For weapons of mods without a grip for cartridges: the fingers of the second hand around a point.</summary>
    private HandPose Loose() => new HandPose(new Transform3D(m_Support.Place.Basis, new Vector3(-0.06f, -0.06f, 0.06f)), m_Support.Fingers).Opened(0.3f);

    private void Bump(bool now, float strength)
    {
        if (now)
        {
            Bumped?.Invoke(strength);
        }
    }

    private Node3D Cartridge()
    {
        if (m_Cartridge is null)
        {
            m_Cartridge = new Node3D();
            if (m_Weapon.ReloadStyle == ReloadStyle.Cylinder)
            {
                for (int i = 0; i < 6; i++)
                {
                    MeshInstance3D one = LooseParts.CreateCartridge(CaseKind.Pistol);
                    one.Rotation = new Vector3(-Mathf.Pi / 2, 0, 0);
                    one.Position = new Vector3(Mathf.Cos(i * Mathf.Tau / 6), Mathf.Sin(i * Mathf.Tau / 6), 0) * 0.0125f;
                    m_Cartridge.AddChild(one);
                }

                var steel = new StandardMaterial3D { AlbedoColor = new Color(0.12f, 0.12f, 0.13f), Metallic = 0.6f, Roughness = 0.4f };
                foreach ((float radius, float length, float place) in new[] { (0.0175f, 0.007f, 0.011f), (0.007f, 0.02f, 0.022f) })
                {
                    m_Cartridge.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = radius, BottomRadius = radius, Height = length, RadialSegments = 20 }, MaterialOverride = steel, Rotation = new Vector3(Mathf.Pi / 2, 0, 0), Position = new Vector3(0, 0, place) });
                }
            }
            else
            {
                Node3D one = m_Model.Cylinder is not null ? LooseParts.CreateGrenade() : LooseParts.CreateCartridge(m_Weapon.Class == WeaponClass.Sniper ? CaseKind.Large : CaseKind.Shell);
                // The tip shows to the muzzle.
                one.Rotation = new Vector3(-Mathf.Pi / 2, 0, 0);
                m_Cartridge.AddChild(one);
            }

            m_Model.AddChild(m_Cartridge);
            foreach (GeometryInstance3D part in ModAssets.FindAll<MeshInstance3D>(m_Cartridge))
            {
                part.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
                part.Layers = Layers;
            }
        }

        return m_Cartridge;
    }

    /// <summary>What sees the things in the hand.</summary>
    public uint Layers { get; set; } = 1;

    private static Vector3 LowerEnd(MovingPart part)
    {
        Aabb box = part.Bounds;
        return new Vector3(box.GetCenter().X, box.Position.Y + Mathf.Min(0.05f, box.Size.Y * 0.4f), box.GetCenter().Z);
    }

    private static Transform3D Offset(Vector3 way) => new(Basis.Identity, way);

    private static Transform3D Around(Vector3 pivot, Vector3 axis, float angle, Vector3 offset)
    {
        var turn = new Basis(axis, angle);
        return new Transform3D(turn, pivot - (turn * pivot) + offset);
    }

    private static HandPose Between(HandPose a, HandPose b, float share, Vector3 around)
    {
        // The fingers let go before the hand moves, and close after it has come.
        HandPose result = HandPose.Between(a, b, share is > 0 and < 1 && a.Fingers != b.Fingers ? Mathf.SmoothStep(0.1f, 0.9f, share) : share);
        if (share is <= 0 or >= 1 || a.Fingers == b.Fingers)
        {
            return result;
        }

        // On its way to something else the hand opens, lifts its palm off at once and makes a small detour.
        float way = a.Place.Origin.DistanceTo(b.Place.Origin);
        float middle = Mathf.Sin(share * Mathf.Pi), early = Mathf.Sqrt(middle);
        Vector3 palm = (a.Place.Basis * a.Palm).Lerp(b.Place.Basis * b.Palm, share);
        return result.Shifted((around * Mathf.Clamp((way * 0.6f) - 0.05f, Mathf.Min(0.055f, way * 0.3f), 0.18f) * middle) - (palm * Mathf.Min(0.045f, way * 0.4f) * early)).Opened(early * Mathf.Min(0.75f, way * 6));
    }

    private static HandPose Follow(float now, Vector3 around, params ReadOnlySpan<(float Time, HandPose Pose)> points)
    {
        for (int i = 0; i < points.Length; i++)
        {
            if (now < points[i].Time)
            {
                return i == 0 ? points[0].Pose : Between(points[i - 1].Pose, points[i].Pose, Mathf.SmoothStep(points[i - 1].Time, points[i].Time, now), around);
            }
        }

        return points[^1].Pose;
    }

    /// <summary>Value on a soft line through points in time. Before the first and after the last one it stays.</summary>
    internal static float Track(float now, params ReadOnlySpan<(float Time, float Value)> points)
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

    private static Transform3D Track(float now, params ReadOnlySpan<(float Time, Transform3D Value)> points)
    {
        for (int i = 0; i < points.Length; i++)
        {
            if (now < points[i].Time)
            {
                return i == 0 ? points[0].Value : points[i - 1].Value.InterpolateWith(points[i].Value, Mathf.SmoothStep(points[i - 1].Time, points[i].Time, now));
            }
        }

        return points[^1].Value;
    }
}
