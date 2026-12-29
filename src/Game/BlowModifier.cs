using Godot;
using SubnetZero.Core;

namespace SubnetZero.Game;

/// <summary>Lets the upper body of a figure stab or strike. The figures have no clips for it, so the bones are turned directly.</summary>
public sealed partial class BlowModifier : SkeletonModifier3D
{
    private float m_Age = 10;
    private float m_Seconds = 0.5f;
    private SwingStyle m_Style;
    private bool m_OtherSide;

    public void Start(SwingStyle style, float seconds)
    {
        m_Age = 0;
        m_Style = style;
        m_Seconds = Mathf.Clamp(seconds, 0.25f, 0.8f);
        m_OtherSide = !m_OtherSide;
    }

    public override void _ProcessModificationWithDelta(double delta)
    {
        if (m_Age >= m_Seconds)
        {
            return;
        }

        m_Age += (float)delta;
        float share = Mathf.Clamp(m_Age / m_Seconds, 0, 1);
        // From the rest back to the start of the blow, through the target and slowly to the rest again.
        float back = Bump(share, 0, 0.14f, 0.32f);
        float through = Bump(share, 0.14f, 0.36f, 1);
        float side = m_OtherSide && m_Style is SwingStyle.Slash or SwingStyle.Slap ? -1 : 1;
        Skeleton3D skeleton = GetSkeleton();
        (float twist, float lift, float reach) = m_Style switch
        {
            SwingStyle.Stab => (0.6f, 0.15f, 0.95f),
            SwingStyle.Chop => (0.25f, 1.5f, 0.4f),
            SwingStyle.Swing => (0.6f, 1.1f, 0.4f),
            _ => (0.75f * side, 0.4f, 0.35f),
        };
        // The weapon hangs on the chest, so that long ones stay level. During a blow it goes where the hand goes.
        int hand = skeleton.FindBone("hand_r"), weapon = skeleton.FindBone("weapon");
        Transform3D held = hand < 0 || weapon < 0 ? Transform3D.Identity : skeleton.GetBoneGlobalPose(hand).AffineInverse() * skeleton.GetBoneGlobalPose(weapon);
        Turn(skeleton, "chest", new Basis(Vector3.Up, (through - (back * 0.7f)) * twist) * new Basis(Vector3.Right, -through * 0.12f));
        Turn(skeleton, "upper_arm_r", new Basis(Vector3.Right, (back * lift) + (through * reach) - (through * lift * 0.35f)));
        Turn(skeleton, "lower_arm_r", new Basis(Vector3.Right, (back * 0.4f) - (through * reach * 0.6f)));
        // The blade stands up at rest and points at the target in the middle of the blow.
        Turn(skeleton, "hand_r", new Basis(Vector3.Right, (back * 0.35f) - (through * (m_Style == SwingStyle.Stab ? 0.75f : 0.95f))));
        if (hand >= 0 && weapon >= 0)
        {
            skeleton.SetBoneGlobalPose(weapon, skeleton.GetBoneGlobalPose(hand) * held);
        }
    }

    private static float Bump(float share, float from, float top, float to) =>
        share <= from || share >= to ? 0 : share < top ? Mathf.SmoothStep(0, 1, (share - from) / (top - from)) : 1 - Mathf.SmoothStep(0, 1, (share - top) / (to - top));

    private static void Turn(Skeleton3D skeleton, string name, Basis turn)
    {
        int bone = skeleton.FindBone(name);
        if (bone >= 0)
        {
            Transform3D pose = skeleton.GetBoneGlobalPose(bone);
            skeleton.SetBoneGlobalPose(bone, new Transform3D(turn * pose.Basis, pose.Origin));
        }
    }
}
