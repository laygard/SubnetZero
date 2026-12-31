using Godot;
using SubnetZero.Core;
using SubnetZero.ModApi;

namespace SubnetZero.Game;

/// <summary>
/// Puts the hands of a figure onto its weapon. The clips only know a few kinds of weapons. This runs after them: it moves the weapon so that its
/// stock sits in the shoulder, bends both arms until the hands lie where they belong, and closes the fingers. It also shows how others reload.
/// </summary>
public sealed partial class FigureHold : SkeletonModifier3D
{
    /// <summary>Length of the stock and height of the sights the clips are made for.</summary>
    private const float UsualStock = 0.335f;
    private const float UsualSights = 0.106f;
    private const float ShortestStock = 0.24f;

    private WeaponHands? m_Hands;
    private HandMoves? m_Moves;
    private WeaponModel? m_Model;
    private Weapon? m_Weapon;
    private Style m_Style = Style.Rifle;
    private Vector3 m_Shift;
    private Quaternion m_Axes = Quaternion.Identity;
    private Limb? m_Right;
    private Limb? m_Left;
    private float m_ReloadAge = -1;
    private float m_Share;

    /// <summary>The weapon has to get past the edge of the raised shield. Beside a lowered one the arm is bent, because no other hand holds it up.</summary>
    private static readonly Vector3 m_PastShield = new(0.2f, 0, 0.02f), m_BesideShield = new(0.07f, -0.05f, 0.15f);

    /// <summary>Behind the shield the other hand can reach the weapon.</summary>
    private static readonly Vector3 m_BehindShield = new(-0.02f, -0.1f, 0.17f);

    /// <summary>How the clip for blades turns the weapon, see hold_melee in motion.py.</summary>
    private static readonly Basis m_ClipTurn = new Basis(Vector3.Up, Mathf.DegToRad(16)) * new Basis(Vector3.Right, Mathf.DegToRad(46));

    /// <summary>The eyes, seen from the joint of the right shoulder.</summary>
    private static readonly Vector3 m_EyesFromShoulder = new(-0.19f, 0.2f, 0.02f);

    /// <summary>The player holds a blade high to see it. From outside it is carried in front of the chest, and blows go out from there.</summary>
    private static readonly Vector3 m_Lower = new(0.02f, -0.12f, 0.06f);

    private const float MostReach = 0.97f;

    private static readonly Vector3 m_ShieldElbow = new(-0.75f, -0.6f, 0.2f), m_EdgeElbow = new(0.7f, -0.7f, 0.2f);

    private Node3D? m_Figure;
    private ShieldModel? m_Shield;
    private float m_Raised;
    private bool m_OnlyShield;

    /// <summary>0 while the arms do something else, for example throw.</summary>
    public float Strength { get; set; } = 1;

    /// <summary>The player reloads at the moment.</summary>
    public bool Reloading { get; set; }

    /// <summary>Factor for the time of a reload, see <see cref="Core.MovementSettings.ReloadTime"/>.</summary>
    public float ReloadTime { get; set; } = 1;

    public HandMoves? Moves => m_Moves;

    /// <summary>What the right arm strikes with a blade or a tool.</summary>
    public BlowModifier? Blow { get; init; }

    /// <summary>Only for the check of the grips: this share of a reload, whatever the time says.</summary>
    public float? FixedReload { get; set; }

    /// <summary>How far a shot has thrown the weapon back.</summary>
    public FigureLife? Life { get; init; }

    /// <param name="ElbowRight">Where the elbows point to: right, up, backwards.</param>
    /// <param name="Shift">Moves the weapon away from its usual place.</param>
    /// <param name="Lean">The upper body leans this far forward.</param>
    private sealed record Style(Vector3 ElbowRight, Vector3 ElbowLeft, Vector3 Shift, float Lean)
    {
        public static readonly Style Rifle = new(new(0.42f, -0.88f, 0.1f), new(-0.3f, -0.95f, 0.05f), Vector3.Zero, 0);

        /// <summary>Wooden stock: the elbow of the firing hand is almost level.</summary>
        public static readonly Style Wood = new(new(0.95f, -0.28f, 0.15f), new(-0.18f, -0.98f, 0.0f), Vector3.Zero, 0);
        public static readonly Style Shotgun = new(new(0.8f, -0.58f, 0.15f), new(-0.32f, -0.94f, 0.05f), new(0, 0, -0.01f), 0.1f);
        public static readonly Style Pistol = new(new(0.62f, -0.76f, 0.1f), new(-0.6f, -0.78f, 0.1f), Vector3.Zero, 0.03f);
        public static readonly Style Hip = new(new(0.7f, -0.45f, 0.6f), new(-0.85f, -0.5f, 0.1f), new(0.09f, -0.36f, 0.12f), -0.04f);
        public static readonly Style Blade = new(new(0.55f, -0.75f, 0.35f), new(-0.5f, -0.85f, 0), Vector3.Zero, 0);

        public static Style Of(Weapon weapon, WeaponModel model) => weapon.Slot == 3 || weapon.IsGrenade ? Blade : weapon.Slot == 2 ? Pistol
            : weapon.Aim?.Enabled == false ? Hip : weapon.Class == WeaponClass.Shotgun ? Shotgun : weapon.Cycle is WeaponCycle.Bolt or WeaponCycle.Lever ? Wood : Rifle;
    }

    /// <summary>Another weapon is in the hands.</summary>
    public void Equip(ModAssets assets, Weapon? weapon, WeaponModel? model)
    {
        (m_Hands, m_Moves, m_Weapon, m_Model, m_ReloadAge) = (null, null, weapon, model, -1);
        if (Blow is not null)
        {
            Blow.OnlyBody = false;
        }

        if (weapon is null || model is null || WeaponHands.Load(assets, weapon, model) is not WeaponHands hands)
        {
            return;
        }

        m_Hands = hands;
        m_Moves = new HandMoves(model, weapon, hands) { Layers = WorldView.WorldLayer | WorldView.FigureLayer };
        m_Style = Style.Of(weapon, model);
        m_Shift = m_Style.Shift;
        if (Blow is not null)
        {
            Blow.OnlyBody = LeadsBlade;
        }

        if (weapon.Slot == 1 && m_Style != Style.Hip && model.Stock > ShortestStock)
        {
            m_Shift += new Vector3(0, Mathf.Clamp(UsualSights - model.Sight.Y, -0.045f, 0.03f), UsualStock - model.Stock);
        }
    }

    /// <summary>A shield is on the left arm, or null. The hands follow it wherever the rules put it.</summary>
    /// <param name="figure">The parent of the shield.</param>
    /// <param name="raised">0 to 1.</param>
    /// <param name="alone">Nothing else is in the hands.</param>
    public void Carry(Node3D figure, ShieldModel? shield, float raised, bool alone) => (m_Figure, m_Shield, m_Raised, m_OnlyShield) = (figure, shield, raised, alone);

    public override void _ProcessModificationWithDelta(double delta)
    {
        Skeleton3D skeleton = GetSkeleton();
        m_Right ??= Limb.Find(skeleton, "_r");
        m_Left ??= Limb.Find(skeleton, "_l");
        WeaponHands? shield = m_Shield is not null && IsInstanceValid(m_Shield) ? m_Shield.Hands : null;
        if (shield is null)
        {
            HoldWeapon(skeleton, null, (float)delta);
            return;
        }

        Transform3D body = skeleton.GlobalTransform.AffineInverse() * m_Figure!.GlobalTransform;
        Transform3D place = body * m_Shield!.Transform;
        if (m_OnlyShield)
        {
            Bend(skeleton, m_Right, place, shield.Grip, body.Basis * m_EdgeElbow);
        }

        if (shield.Support is HandPose left && (m_OnlyShield || !HoldWeapon(skeleton, left.Moved(place), (float)delta)))
        {
            Bend(skeleton, m_Left, place, left, body.Basis * m_ShieldElbow);
        }
    }

    /// <summary>Returns false if there is nothing that can be held.</summary>
    /// <param name="atShield">What the left hand holds instead of the weapon, in the space of the skeleton.</param>
    private bool HoldWeapon(Skeleton3D skeleton, HandPose? atShield, float delta)
    {
        if (m_Hands is null || m_Moves is null || m_Model is null || !IsInstanceValid(m_Model) || Strength <= 0)
        {
            return false;
        }

        int weapon = skeleton.FindBone("weapon");
        if (weapon < 0)
        {
            return false;
        }

        // The body leans, but the weapon still shows where the player looks.
        Basis looks = skeleton.GetBoneGlobalPose(weapon).Basis;
        if (m_Style.Lean != 0 && skeleton.FindBone("chest") is int chest and >= 0)
        {
            Transform3D pose = skeleton.GetBoneGlobalPose(chest);
            skeleton.SetBoneGlobalPose(chest, new Transform3D(new Basis(Vector3.Right, -m_Style.Lean) * pose.Basis, pose.Origin));
        }

        Reload(delta);
        // The bone points somewhere else than the weapon, which hangs on it without its direction.
        m_Axes = skeleton.GetBoneGlobalRest(weapon).Basis.GetRotationQuaternion();
        Transform3D bone = skeleton.GetBoneGlobalPose(weapon);
        var turned = new Basis((looks.GetRotationQuaternion() * m_Axes.Inverse()).Normalized());
        float free = atShield is null ? 1 : m_Moves.IsReloading ? ViewModel.FromShield(m_Share) : 0;
        Vector3 beside = atShield is null ? Vector3.Zero : m_BesideShield.Lerp(m_PastShield, m_Raised).Lerp(m_BehindShield, free);
        var held = new Transform3D(turned, bone.Origin + (turned * (m_Shift + beside)));
        held *= new Transform3D(Basis.FromEuler(m_Moves.Turn * 0.6f), m_Moves.Place * 0.6f);
        if (Life is { Kick: > 0 } life)
        {
            held *= new Transform3D(new Basis(Vector3.Right, life.Kick * 0.03f), new Vector3(0, 0, life.Kick * 0.022f));
        }

        Vector3 pole = m_Style.ElbowRight;
        if (LeadsBlade && m_Right is not null)
        {
            held = HoldBlade(skeleton, m_Right, turned * m_ClipTurn.Transposed(), beside, out pole);
        }

        skeleton.SetBoneGlobalPose(weapon, new Transform3D(held.Basis * new Basis(m_Axes), held.Origin));
        Bend(skeleton, m_Right, held, m_Moves.Right, pole);
        if (atShield is null && LeadsBlade && BladeMoves.UsesBothArms(m_Weapon!) && m_Left is not null)
        {
            HoldOtherArm(skeleton, m_Left, turned * m_ClipTurn.Transposed());
            return true;
        }

        HandPose? left = atShield is null ? m_Moves.Left : HandPose.At(atShield.Moved(held.AffineInverse()), m_Moves.Left, free);
        if (left is not null)
        {
            Bend(skeleton, m_Left, held, left, atShield is null ? m_Style.ElbowLeft : m_ShieldElbow.Lerp(m_Style.ElbowLeft, free));
        }

        return true;
    }

    /// <summary>Blades and tools do not hang on the chest: the arm leads them, in the same way as before the eyes of the player.</summary>
    private bool LeadsBlade => m_Hands is not null && m_Weapon?.Slot == 3;

    /// <param name="view">Where the player looks.</param>
    private Transform3D HoldBlade(Skeleton3D skeleton, Limb limb, Basis view, Vector3 beside, out Vector3 pole)
    {
        ArmPose arm = Blow?.Arm ?? BladeMoves.Rest(m_Weapon!);
        Vector3 shoulder = skeleton.GetBoneGlobalPose(limb.Upper).Origin;
        Vector3 way = view * (m_EyesFromShoulder + m_Lower + beside + arm.Wrist);
        Vector3 wrist = shoulder + way.LimitLength((limb.UpperWay.Length() + limb.LowerWay.Length()) * MostReach);
        pole = wrist - (view * arm.Forearm * limb.LowerWay.Length()) - shoulder;
        Transform3D weapon = arm.Weapon(m_Moves!.Right);
        return new Transform3D(view * weapon.Basis, wrist + (view * (weapon.Origin - arm.Wrist)));
    }

    private void HoldOtherArm(Skeleton3D skeleton, Limb limb, Basis view)
    {
        ArmPose arm = Blow?.OtherArm ?? BladeMoves.Other(m_Weapon!, false, null);
        Vector3 shoulder = skeleton.GetBoneGlobalPose(limb.Upper).Origin;
        Vector3 wished = m_EyesFromShoulder + m_Lower + arm.Wrist;
        Vector3 wrist = shoulder + (view * ArmPose.Mirror(wished)).LimitLength((limb.UpperWay.Length() + limb.LowerWay.Length()) * MostReach);
        HandPose hand = arm.Mirrored(m_Moves!.Right);
        var place = new Transform3D(view * hand.Place.Basis, wrist);
        Bend(skeleton, limb, Transform3D.Identity, hand with { Place = place }, wrist - (view * ArmPose.Mirror(arm.Forearm) * limb.LowerWay.Length()) - shoulder);
    }

    private void Reload(float delta)
    {
        m_Moves!.Hold();
        if (FixedReload is null && !Reloading || m_Weapon!.ReloadSeconds <= 0 || m_Weapon.IsGrenade)
        {
            if (m_Moves.IsReloading)
            {
                m_Moves.Rest();
            }

            m_ReloadAge = -1;
        }
        else
        {
            m_ReloadAge = m_ReloadAge < 0 ? 0 : m_ReloadAge + delta;
            m_Share = FixedReload ?? Mathf.Min(1, m_ReloadAge / (m_Weapon.ReloadSeconds * ReloadTime));
            // Nobody tells whether the weapon was empty, so the whole movement is shown.
            m_Moves.Reload(m_Share, 0, new Vector3(-0.2f, -0.3f, 0.12f));
        }

        m_Moves.Work(1);
    }

    private static void Bend(Skeleton3D skeleton, Limb? limb, Transform3D weapon, HandPose pose, Vector3 pole)
    {
        if (limb is null)
        {
            return;
        }

        Transform3D place = weapon * pose.Place;
        Vector3 wrist = place.Origin;
        Quaternion hand = place.Basis.GetRotationQuaternion();
        Vector3 start = skeleton.GetBoneGlobalPose(limb.Upper).Origin;
        Vector3 shoulder = start;
        Vector3 elbow = ArmBend.Elbow(ref shoulder, wrist, limb.UpperWay.Length(), limb.LowerWay.Length(), pole);
        Vector3 hinge = (elbow - shoulder).Cross(wrist - elbow).Normalized();
        Quaternion upper = Limb.Aim(elbow - shoulder, hinge) * limb.UpperRest.Inverse();
        Quaternion lower = Limb.Aim(wrist - elbow, hinge) * limb.LowerRest.Inverse();
        // The sleeve turns along with the hand a little at every place.
        float twist = Limb.Twist(lower.Inverse() * hand, limb.LowerWay.Normalized());
        Put(skeleton, limb.Upper, upper, shoulder);
        if (limb.UpperTwist >= 0)
        {
            Vector3 axis = limb.UpperWay.Normalized();
            Quaternion above = limb.Shoulder < 0 ? Quaternion.Identity : skeleton.GetBoneGlobalPose(limb.Shoulder).Basis.GetRotationQuaternion() * skeleton.GetBoneGlobalRest(limb.Shoulder).Basis.GetRotationQuaternion().Inverse();
            Put(skeleton, limb.UpperTwist, upper * new Quaternion(axis, -Limb.Twist(above.Inverse() * upper, axis) * 0.65f), shoulder + (upper * (Origin(skeleton, limb.UpperTwist) - Origin(skeleton, limb.Upper))));
        }

        Put(skeleton, limb.Lower, lower, elbow);
        if (limb.LowerTwist >= 0)
        {
            Put(skeleton, limb.LowerTwist, lower * new Quaternion(limb.LowerWay.Normalized(), twist * 0.62f), elbow + (lower * (Origin(skeleton, limb.LowerTwist) - Origin(skeleton, limb.Lower))));
        }

        Put(skeleton, limb.Hand, hand, wrist);
        Vector3 joint = wrist, from = Origin(skeleton, limb.Hand);
        Quaternion before = hand;
        for (int i = 0; i < limb.Fingers.Length; i++)
        {
            if (limb.Fingers[i] < 0)
            {
                continue;
            }

            if (i % 3 == 0)
            {
                (joint, from, before) = (wrist, Origin(skeleton, limb.Hand), hand);
            }

            Vector3 rest = Origin(skeleton, limb.Fingers[i]);
            joint += before * (rest - from);
            (before, from) = (hand * pose.Fingers[i], rest);
            Put(skeleton, limb.Fingers[i], before, joint);
        }
    }

    private static Vector3 Origin(Skeleton3D skeleton, int bone) => skeleton.GetBoneGlobalRest(bone).Origin;

    private static void Put(Skeleton3D skeleton, int bone, Quaternion turned, Vector3 place) =>
        skeleton.SetBoneGlobalPose(bone, new Transform3D(new Basis((turned * skeleton.GetBoneGlobalRest(bone).Basis.GetRotationQuaternion()).Normalized()), place));

    /// <summary>The bones of one arm. All turns are away from the rest pose.</summary>
    private sealed record Limb(int Shoulder, int Upper, int UpperTwist, int Lower, int LowerTwist, int Hand, int[] Fingers, Vector3 UpperWay, Vector3 LowerWay, Quaternion UpperRest, Quaternion LowerRest)
    {
        public static Limb? Find(Skeleton3D skeleton, string tail)
        {
            int upper = skeleton.FindBone("upper_arm" + tail), lower = skeleton.FindBone("lower_arm" + tail), hand = skeleton.FindBone("hand" + tail);
            if (upper < 0 || lower < 0 || hand < 0)
            {
                return null;
            }

            Vector3 first = Origin(skeleton, lower) - Origin(skeleton, upper), second = Origin(skeleton, hand) - Origin(skeleton, lower);
            Vector3 hinge = first.Normalized().Dot(second.Normalized()) > 0.9999f ? Vector3.Down : first.Cross(second).Normalized();
            return new Limb(skeleton.FindBone("shoulder" + tail), upper, skeleton.FindBone("upper_arm_twist" + tail), lower, skeleton.FindBone("lower_arm_twist" + tail), hand,
                OwnArms.FingersOf(skeleton, tail), first, second, Aim(first, hinge), Aim(second, hinge));
        }

        public static Quaternion Aim(Vector3 way, Vector3 hinge)
        {
            Vector3 a = way.Normalized();
            Vector3 b = (hinge - (a * hinge.Dot(a))).Normalized();
            return new Basis(a, b, a.Cross(b)).GetRotationQuaternion();
        }

        /// <summary>How far a turn goes around an axis.</summary>
        public static float Twist(Quaternion turn, Vector3 axis) => Mathf.Wrap(2 * Mathf.Atan2(new Vector3(turn.X, turn.Y, turn.Z).Dot(axis), turn.W), -Mathf.Pi, Mathf.Pi);
    }
}
