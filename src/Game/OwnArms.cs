using System.Collections.Generic;
using System.Linq;
using Godot;
using SubnetZero.Core;
using Aabb = Godot.Aabb;

namespace SubnetZero.Game;

/// <summary>
/// The arms of the player in front of the eyes. Arms with joints are bent for every weapon and every movement: the hands get their places,
/// the elbows follow from the shoulders. Arms of older mods are stiff models, one for each kind of weapon, and can only be moved.
/// </summary>
public sealed class OwnArms
{
    private const float UpperLength = 0.285f;
    private const string UpperArm = "upper_arm";
    private const float EndRadius = 0.065f;

    /// <summary>Distance of the elbow from the line between shoulder and wrist: up to the first one an arm is shown straight, from the second one on it is bent.</summary>
    private const float StretchedBeside = 0.06f;
    private const float BentBeside = 0.13f;

    /// <summary>From the shoulder to the wrist with an elbow that is still a little bent.</summary>
    private const float Reach = 0.535f;

    /// <summary>A shoulder comes ahead for a hand that is far away, but never so far that it could be seen, not even with the widest field of view.</summary>
    private const float FurthestShoulder = -0.17f;

    /// <summary>Shoulders seen from the eyes, and where the elbows point to.
    /// The right one is further back than in reality, so that a weapon close to the body does not push the elbow out and bend the wrist.</summary>
    private static readonly Vector3 m_RightShoulder = new(0.2f, -0.27f, 0.3f);
    private static readonly Vector3 m_LeftShoulder = new(-0.21f, -0.29f, 0.06f);
    private static readonly Vector3 m_LeftShoulderClose = new(-0.15f, -0.32f, -0.06f);
    private static readonly Vector3 m_RightPole = new(0.62f, -0.76f, 0.1f);
    private static readonly Vector3 m_LeftPole = new(-0.55f, -0.82f, 0.05f);

    private static readonly string[] m_Fingers = ["thumb", "index", "middle", "ring", "pinky"];

    private readonly Skeleton3D? m_Skeleton;
    private readonly Limb? m_RightLimb;
    private readonly Limb? m_LeftLimb;
    private readonly (Node3D Node, Vector3 Start)? m_StiffRight;
    private readonly (Node3D Node, Vector3 Start)? m_StiffLeft;
    private readonly HandPose? m_Grip;
    private readonly HandPose? m_Support;

    public OwnArms(WeaponModel model, Weapon weapon, WeaponHands? hands, Node3D arms)
    {
        model.AddChild(arms);
        (m_Grip, m_Support) = (hands?.Grip, hands?.Support);
        m_Skeleton = ModAssets.FindAll<Skeleton3D>(arms).FirstOrDefault();
        if (m_Skeleton is not null)
        {
            m_RightLimb = CreateLimb(m_Skeleton, arms, "right", "_r");
            m_LeftLimb = CreateLimb(m_Skeleton, arms, "left", "_l");
            return;
        }

        // Arms of older mods only know the grip of a pistol. For them everything stays as it was.
        IsStiff = true;
        bool fist = weapon.Slot == 3 && arms.HasNode("right_melee");
        bool compact = model.SupportHand is { Z: > -PlayerFigure.CompactReach } && arms.HasNode("left_compact");
        string left = model.LeftMuzzle is not null && arms.HasNode("left_dual") ? "left_dual" : weapon.Slot != 1 ? "left_short" : compact ? "left_compact" : "left_long";
        string right = fist ? "right_melee" : "right";
        KnowsBlades = weapon.Slot != 3 || fist;
        foreach (Node3D part in arms.GetChildren().OfType<Node3D>())
        {
            part.Visible = part.Name == right || (part.Name == left && model.SupportHand is not null);
            if (part.Name == left && model.SupportHand is Vector3 support)
            {
                part.Position = support;
                // A hand that holds the other pistol never leaves it.
                m_StiffLeft = model.LeftMuzzle is null ? (part, support) : null;
            }
            else if (part.Name == right)
            {
                m_StiffRight = (part, part.Position);
            }

            if (part.Visible)
            {
                ArmSleeve.Extend(part);
            }
        }
    }

    /// <summary>Arms with joints that hold a shield instead of a weapon.</summary>
    public OwnArms(ShieldModel shield, Node3D arms)
    {
        shield.AddChild(arms);
        m_Skeleton = ModAssets.FindAll<Skeleton3D>(arms).FirstOrDefault();
        if (m_Skeleton is not null)
        {
            m_RightLimb = CreateLimb(m_Skeleton, arms, "right", "_r");
            m_LeftLimb = CreateLimb(m_Skeleton, arms, "left", "_l");
            return;
        }

        IsStiff = true;
        foreach (Node3D part in arms.GetChildren().OfType<Node3D>())
        {
            part.Visible = part.Name == "left_short";
            if (part.Visible)
            {
                part.Position = shield.Grip;
                ArmSleeve.Extend(part);
            }
        }
    }

    /// <summary>Gives the arms of a freshly read model their upper halves, which takes too long for the moment in which a weapon is drawn.</summary>
    public static void Prepare(Node3D arms)
    {
        if (ModAssets.FindAll<Skeleton3D>(arms).FirstOrDefault() is not Skeleton3D skeleton)
        {
            return;
        }

        foreach ((string name, string tail) in new[] { ("right", "_r"), ("left", "_l") })
        {
            int hand = skeleton.FindBone("hand" + tail), lower = skeleton.FindBone("lower_arm" + tail);
            if (hand >= 0 && lower >= 0 && ModAssets.FindAll<MeshInstance3D>(arms).FirstOrDefault(mesh => mesh.Name == name) is MeshInstance3D skin)
            {
                ArmMesh.Complete(skeleton, skin, skeleton.GetBoneGlobalRest(hand).Origin, skeleton.GetBoneGlobalRest(lower).Origin, UpperLength, UpperArm + tail);
            }
        }
    }

    public bool IsStiff { get; }

    /// <summary>1 while a long weapon is held close to the eyes: the upper body turns a little, and the left shoulder comes ahead and to the middle.</summary>
    public float Closeness { get; set; }

    /// <summary>False for arms of mods that hold a knife like a pistol.</summary>
    public bool KnowsBlades { get; } = true;

    /// <summary>The longer arm from the shoulder over the elbow to the wrist, in meters.</summary>
    public float Longest => new[] { m_RightLimb, m_LeftLimb }.Max(limb => limb is null || !limb.Skin.Visible ? 0 : limb.Shoulder.DistanceTo(limb.Elbow) + limb.Forearm.Length());

    /// <summary>How deep the upper end of an arm reaches into the picture, in shares of its half height. 0 if it is outside, which it should always be.</summary>
    public float EndShown(Camera3D camera, float fov, float aspect)
    {
        float most = 0, half = Mathf.Tan(Mathf.DegToRad(fov) / 2);
        foreach (Limb? limb in new[] { m_RightLimb, m_LeftLimb })
        {
            if (limb is null || !limb.Skin.Visible)
            {
                continue;
            }

            Vector3 way = (limb.Shoulder - limb.Elbow).Normalized();
            var end = new Transform3D(new Basis(ArmBend.Arc(Vector3.Up, way)), limb.Shoulder);
            Transform3D seen = camera.GlobalTransform.AffineInverse() * m_Skeleton!.GlobalTransform * end;
            for (int i = 0; i < 12; i++)
            {
                float angle = i * Mathf.Tau / 12;
                Vector3 point = seen * new Vector3(Mathf.Cos(angle) * EndRadius, 0, Mathf.Sin(angle) * EndRadius);
                if (point.Z > -camera.Near)
                {
                    continue;
                }

                float inside = Mathf.Min((half * aspect) - Mathf.Abs(point.X / point.Z), half - Mathf.Abs(point.Y / point.Z)) / half;
                most = Mathf.Max(most, inside);
            }
        }

        return most;
    }

    /// <summary>Puts both hands to their places, seen from the weapon. An arm without a place is hidden.</summary>
    /// <param name="eyes">The camera, seen from the weapon.</param>
    /// <param name="forearm">From the right elbow to the wrist, seen from the eyes, if it is known. Otherwise it follows from the shoulder.</param>
    public void Show(HandPose? right, HandPose? left, Transform3D eyes, Vector3? forearm = null)
    {
        if (m_Skeleton is not null)
        {
            Bend(m_RightLimb, right, eyes, m_RightShoulder, eyes.Basis * m_RightPole, forearm is Vector3 way ? eyes.Basis * way : null);
            Bend(m_LeftLimb, left, eyes, m_LeftShoulder.Lerp(m_LeftShoulderClose, Closeness), eyes.Basis * m_LeftPole);
            return;
        }

        if (m_StiffRight is { } firing && m_Grip is not null && right is not null)
        {
            firing.Node.Position = firing.Start + right.Place.Origin - m_Grip.Place.Origin;
        }

        if (m_StiffLeft is { } other && m_Support is not null)
        {
            other.Node.Visible = left is not null;
            if (left is null)
            {
                return;
            }

            other.Node.Position = other.Start + left.Place.Origin - m_Support.Place.Origin;
        }
    }

    private void Bend(Limb? limb, HandPose? pose, Transform3D eyes, Vector3 rest, Vector3 pole, Vector3? forearm = null)
    {
        if (limb is null)
        {
            return;
        }

        limb.Skin.Visible = pose is not null;
        if (pose is null)
        {
            return;
        }

        Skeleton3D skeleton = m_Skeleton!;
        Vector3 wrist = pose.Place.Origin;
        Quaternion hand = pose.Place.Basis.GetRotationQuaternion();
        float length = limb.Forearm.Length();
        float upper;
        Vector3 elbow, shoulder;
        if (forearm is Vector3 known)
        {
            elbow = wrist - (known * length);
            shoulder = Lean(eyes, rest, elbow, UpperLength);
            upper = elbow.DistanceTo(shoulder);
        }
        else
        {
            // Some weapons are held further away than a real arm reaches. What is missing makes the upper arm longer, most of it is out of the picture.
            shoulder = Lean(eyes, rest, wrist, (UpperLength + length) * ArmBend.Straight);
            upper = Mathf.Max(UpperLength, (wrist.DistanceTo(shoulder) / ArmBend.Straight) - length + 0.001f);
            elbow = ArmBend.Elbow(ref shoulder, wrist, upper, length, pole);
            (elbow, upper) = Straightened(shoulder, elbow, wrist);
        }

        (limb.Shoulder, limb.Elbow) = (shoulder, elbow);
        // The forearm bends away at the wrist without turning, so that the sleeve stays smooth.
        Quaternion lower = ArmBend.Arc(hand * limb.Forearm, elbow - wrist) * hand;
        Put(skeleton, limb.Hand, hand, wrist);
        Put(skeleton, limb.Lower, lower, wrist + (lower * limb.Forearm));
        if (limb.Twist >= 0)
        {
            // Half of the sleeve belongs to this bone. If it followed the hand, the forearm would be curved.
            Put(skeleton, limb.Twist, lower, wrist + (lower * (skeleton.GetBoneGlobalRest(limb.Twist).Origin - limb.Wrist)));
        }

        limb.BendFingers(skeleton, hand, wrist, pose.Fingers);
        float stretched = upper / UpperLength;
        if (limb.UpperBone >= 0)
        {
            // Turns away at the elbow without twisting the sleeve.
            Put(skeleton, limb.UpperBone, ArmBend.Arc(lower * limb.Forearm, shoulder - elbow) * lower, elbow);
            skeleton.SetBonePoseScale(limb.UpperBone, new Vector3(1, stretched, 1));
        }
        else if (limb.Upper is not null)
        {
            Vector3 way = (shoulder - elbow).Normalized();
            limb.Upper.Transform = new Transform3D(new Basis(ArmBend.Arc(Vector3.Up, way)) * Basis.FromScale(new Vector3(1, stretched, 1)), elbow + (way * upper / 2));
        }
    }

    /// <summary>A stretched arm still bends a little at the elbow, and close to the eyes that looks like a hose. So it becomes a straight line, and the
    /// upper arm a little shorter. An arm that is really bent stays as it is.</summary>
    private static (Vector3 Elbow, float Upper) Straightened(Vector3 shoulder, Vector3 elbow, Vector3 wrist)
    {
        Vector3 whole = (shoulder - wrist).Normalized(), forearm = elbow - wrist;
        float beside = (forearm - (whole * forearm.Dot(whole))).Length();
        Vector3 way = whole.Slerp(forearm.Normalized(), Mathf.SmoothStep(StretchedBeside, BentBeside, beside));
        elbow = wrist + (way * forearm.Length());
        return (elbow, elbow.DistanceTo(shoulder));
    }

    /// <summary>How far a weapon has to come back so that the left hand reaches it with a real arm.</summary>
    /// <param name="wrist">Of the left hand, seen from the eyes.</param>
    public static float TooFar(Vector3 wrist)
    {
        Vector3 way = wrist - new Vector3(m_LeftShoulder.X, m_LeftShoulder.Y, FurthestShoulder);
        float beside = (way.X * way.X) + (way.Y * way.Y);
        return Mathf.Max(0, -way.Z - Mathf.Sqrt(Mathf.Max(0, (Reach * Reach) - beside)));
    }

    /// <summary>The upper body turns behind the hand: the shoulder comes ahead until the arm is long enough.</summary>
    private static Vector3 Lean(in Transform3D eyes, Vector3 shoulder, Vector3 goal, float reach)
    {
        Vector3 way = (eyes.AffineInverse() * goal) - shoulder;
        float beside = (way.X * way.X) + (way.Y * way.Y);
        if (beside + (way.Z * way.Z) > reach * reach && way.Z < 0)
        {
            float ahead = shoulder.Z + way.Z + Mathf.Sqrt(Mathf.Max(0, (reach * reach) - beside));
            shoulder.Z = Mathf.Clamp(ahead, FurthestShoulder, shoulder.Z);
        }

        return eyes * shoulder;
    }

    internal static void Put(Skeleton3D skeleton, int bone, Quaternion turned, Vector3 place)
    {
        skeleton.SetBonePoseRotation(bone, (turned * skeleton.GetBoneGlobalRest(bone).Basis.GetRotationQuaternion()).Normalized());
        skeleton.SetBonePosePosition(bone, place);
    }

    private static Limb? CreateLimb(Skeleton3D skeleton, Node3D arms, string name, string tail)
    {
        int hand = skeleton.FindBone("hand" + tail), lower = skeleton.FindBone("lower_arm" + tail);
        if (hand < 0 || lower < 0 || ModAssets.FindAll<MeshInstance3D>(arms).FirstOrDefault(mesh => mesh.Name == name) is not MeshInstance3D skin)
        {
            return null;
        }

        // The box around the rest pose is somewhere else.
        skin.CustomAabb = new Aabb(new Vector3(-2, -2, -2), new Vector3(4, 4, 4));
        Vector3 wrist = skeleton.GetBoneGlobalRest(hand).Origin, elbow = skeleton.GetBoneGlobalRest(lower).Origin;
        int upper = skeleton.FindBone(UpperArm + tail);
        upper = upper < 0 ? ArmMesh.Complete(skeleton, skin, wrist, elbow, UpperLength, UpperArm + tail) : upper;
        return new Limb(skin, hand, lower, skeleton.FindBone("lower_arm_twist" + tail), wrist, elbow - wrist, FingersOf(skeleton, tail), upper, upper < 0 ? ArmSleeve.UpperArm(skin, wrist, elbow, UpperLength) : null);
    }

    /// <summary>The bones of the fingers in the order of <see cref="HandPose.Fingers"/>, -1 for missing ones.</summary>
    internal static int[] FingersOf(Skeleton3D skeleton, string tail) => [.. m_Fingers.SelectMany(finger => Enumerable.Range(1, 3).Select(i => skeleton.FindBone($"hand_{finger}_{i}{tail}")))];

    private sealed record Limb(MeshInstance3D Skin, int Hand, int Lower, int Twist, Vector3 Wrist, Vector3 Forearm, int[] Fingers, int UpperBone, MeshInstance3D? Upper)
    {
        public Vector3 Shoulder { get; set; }

        public Vector3 Elbow { get; set; }

        public void BendFingers(Skeleton3D skeleton, Quaternion hand, Vector3 wrist, IReadOnlyList<Quaternion> turns)
        {
            Vector3 place = wrist, start = Wrist;
            Quaternion above = hand;
            for (int i = 0; i < Fingers.Length; i++)
            {
                if (Fingers[i] < 0)
                {
                    continue;
                }

                if (i % 3 == 0)
                {
                    (place, start, above) = (wrist, Wrist, hand);
                }

                Vector3 rest = skeleton.GetBoneGlobalRest(Fingers[i]).Origin;
                place += above * (rest - start);
                above = hand * turns[i];
                start = rest;
                Put(skeleton, Fingers[i], above, place);
            }
        }
    }
}
