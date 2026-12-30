using Godot;

namespace SubnetZero.Game;

/// <summary>
/// Brings the hands of a figure to its shield: the left one to the grip, the right one with its weapon past the edge. The figures have no
/// clips for it, and like this it fits to shields of every size.
/// </summary>
public sealed partial class ShieldModifier : SkeletonModifier3D
{
    /// <summary>The hand is at the wrist, the grip is in the palm.</summary>
    private const float PalmLength = 0.085f;

    public Node3D? Figure { get; init; }

    /// <summary>Null without a shield. In the space of the figure.</summary>
    public Transform3D? Shield { get; set; }

    public Vector3 Grip { get; set; }

    /// <summary>For the right hand if it holds nothing else, otherwise null.</summary>
    public Vector3? Edge { get; set; }

    /// <summary>How far the weapon moves to the right, so that it does not go through the shield.</summary>
    public float Aside { get; set; }

    public override void _ProcessModificationWithDelta(double delta)
    {
        if (Shield is not Transform3D shield || Figure is null)
        {
            return;
        }

        Skeleton3D skeleton = GetSkeleton();
        Transform3D into = skeleton.GlobalTransform.AffineInverse() * Figure.GlobalTransform;
        Vector3 forward = (into.Basis * -shield.Basis.Z).Normalized();
        Vector3 right = (into.Basis * Vector3.Right).Normalized();
        Vector3 up = (into.Basis * shield.Basis.Y).Normalized();

        // The wrist is behind the grip and a little outside of it.
        Vector3 grip = into * (shield * Grip);
        Vector3 across = up.Cross(forward).Normalized();
        Reach(skeleton, "l", grip - (forward * PalmLength * 0.45f) + (across * PalmLength * 0.8f), -(into.Basis * Vector3.Up) + (across * 0.7f));

        if (Edge is Vector3 edge)
        {
            Reach(skeleton, "r", (into * (shield * edge)) - (forward * PalmLength), -(into.Basis * Vector3.Up) + right);
            return;
        }

        int hand = skeleton.FindBone("hand_r"), weapon = skeleton.FindBone("weapon");
        if (hand < 0 || Aside <= 0.001f)
        {
            return;
        }

        Vector3 way = right * Aside;
        Reach(skeleton, "r", skeleton.GetBoneGlobalPose(hand).Origin + way, -(into.Basis * Vector3.Up) + right);
        if (weapon >= 0)
        {
            Transform3D held = skeleton.GetBoneGlobalPose(weapon);
            skeleton.SetBoneGlobalPose(weapon, held with { Origin = held.Origin + way });
        }
    }

    /// <summary>Bends an arm so that its wrist is at a place. The hand keeps its direction.</summary>
    /// <param name="elbow">Where the elbow points to.</param>
    private static void Reach(Skeleton3D skeleton, string side, Vector3 target, Vector3 elbow)
    {
        int upper = skeleton.FindBone($"upper_arm_{side}"), lower = skeleton.FindBone($"lower_arm_{side}"), hand = skeleton.FindBone($"hand_{side}");
        if (upper < 0 || lower < 0 || hand < 0)
        {
            return;
        }

        Transform3D shoulder = skeleton.GetBoneGlobalPose(upper), middle = skeleton.GetBoneGlobalPose(lower), wrist = skeleton.GetBoneGlobalPose(hand);
        float first = shoulder.Origin.DistanceTo(middle.Origin), second = middle.Origin.DistanceTo(wrist.Origin);
        Vector3 way = target - shoulder.Origin;
        float distance = Mathf.Clamp(way.Length(), Mathf.Abs(first - second) + 0.01f, first + second - 0.002f);
        way = way.Normalized();
        Vector3 bend = (elbow - (way * elbow.Dot(way))).Normalized();
        float along = ((first * first) - (second * second) + (distance * distance)) / (2 * distance);
        Vector3 joint = shoulder.Origin + (way * along) + (bend * Mathf.Sqrt(Mathf.Max(0, (first * first) - (along * along))));
        Vector3 end = shoulder.Origin + (way * distance);

        Turn(skeleton, upper, middle.Origin - shoulder.Origin, joint - shoulder.Origin);
        Transform3D moved = skeleton.GetBoneGlobalPose(lower);
        Turn(skeleton, lower, skeleton.GetBoneGlobalPose(hand).Origin - moved.Origin, end - moved.Origin);
        skeleton.SetBoneGlobalPose(hand, new Transform3D(wrist.Basis, skeleton.GetBoneGlobalPose(hand).Origin));
    }

    private static void Turn(Skeleton3D skeleton, int bone, Vector3 from, Vector3 to)
    {
        (from, to) = (from.Normalized(), to.Normalized());
        Vector3 axis = from.Cross(to);
        if (axis.Length() > 1e-5f)
        {
            Transform3D pose = skeleton.GetBoneGlobalPose(bone);
            skeleton.SetBoneGlobalPose(bone, new Transform3D(new Basis(axis.Normalized(), from.AngleTo(to)) * pose.Basis, pose.Origin));
        }
    }
}
