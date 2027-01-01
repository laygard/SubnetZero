using System;
using Godot;
using SubnetZero.Core;

namespace SubnetZero.Game;

/// <summary>
/// One moment of the right arm with a blade or a tool, seen from the eyes. It is described the way a body moves and not the way the weapon does:
/// the weapon follows from the hand that holds it, so the wrist can never break.
/// </summary>
/// <param name="Wrist">Right, up, backwards.</param>
/// <param name="Rise">How steeply the forearm goes up from the elbow to the wrist, in degrees.</param>
/// <param name="Inward">How far it points to the left.</param>
/// <param name="Roll">0 with the thumb on top, 90 with the back of the hand on top, -90 with the palm on top.</param>
/// <param name="Bend">Of the wrist towards the thumb. A real one reaches about 20 to there and 35 to the other side.</param>
public readonly record struct ArmPose(Vector3 Wrist, float Rise, float Inward, float Roll, float Bend)
{
    /// <summary>Direction of the middle finger while the arms hang down in the rest pose of the body, see hands.py.</summary>
    private static readonly Vector3 m_RestAlong = new Vector3(0.525f, -0.594f, -0.609f).Normalized();

    /// <summary>From the elbow to the wrist.</summary>
    public Vector3 Forearm
    {
        get
        {
            (float rise, float inward) = (Mathf.DegToRad(Rise), Mathf.DegToRad(Inward));
            return new Vector3(-Mathf.Sin(inward) * Mathf.Cos(rise), Mathf.Sin(rise), -Mathf.Cos(inward) * Mathf.Cos(rise));
        }
    }

    /// <summary>Where the weapon is, if the hand has this grip.</summary>
    public Transform3D Weapon(HandPose grip)
    {
        Vector3 arm = Forearm;
        // Sideways from the arm and level, so nothing jumps while it goes straight up.
        float inward = Mathf.DegToRad(Inward);
        var level = new Vector3(Mathf.Cos(inward), 0, -Mathf.Sin(inward));
        Vector3 thumb = level.Cross(arm).Rotated(arm, -Mathf.DegToRad(Roll));
        Vector3 palm = thumb.Cross(arm);
        Vector3 along = arm.Rotated(palm, -Mathf.DegToRad(Bend));
        Basis held = Axes(grip.Place.Basis * m_RestAlong, grip.Place.Basis * grip.Palm);
        Basis turned = (Axes(along, palm) * held.Transposed()).Orthonormalized();
        return new Transform3D(turned, Wrist - (turned * grip.Place.Origin));
    }

    /// <summary>The same movement with the other arm, seen from the same eyes. The body is symmetric, also in its rest pose.</summary>
    /// <param name="grip">Of the right hand.</param>
    public HandPose Mirrored(HandPose grip)
    {
        Transform3D hand = Weapon(grip) * grip.Place;
        return HandPose.Of(new Transform3D(new Basis(Mirror(hand.Basis.GetRotationQuaternion())), Mirror(hand.Origin)), [.. System.Linq.Enumerable.Select(grip.Fingers, Mirror)], right: false);
    }

    public static Vector3 Mirror(Vector3 place) => new(-place.X, place.Y, place.Z);

    private static Quaternion Mirror(Quaternion turn) => new(turn.X, -turn.Y, -turn.Z, turn.W);

    public static ArmPose Between(in ArmPose a, in ArmPose b, float share) => new(
        a.Wrist.Lerp(b.Wrist, share), Mathf.Lerp(a.Rise, b.Rise, share), Mathf.Lerp(a.Inward, b.Inward, share), Mathf.Lerp(a.Roll, b.Roll, share), Mathf.Lerp(a.Bend, b.Bend, share));

    private static Basis Axes(Vector3 along, Vector3 palm)
    {
        along = along.Normalized();
        palm = (palm - (along * palm.Dot(along))).Normalized();
        return new Basis(along, palm, along.Cross(palm));
    }
}

/// <summary>
/// How blades and tools are held and used, for the own eyes and for the figures of the others. Knives are pushed ahead with the arm behind them, a
/// machete is drawn through at an angle and led by the elbow, axe and crowbar come down out of the shoulder with the wrist straightening last.
/// </summary>
public static class BladeMoves
{
    /// <summary>The moment of the hit as a share of the blow.</summary>
    private const float Hit = 0.33f;

    private static readonly ArmPose m_KnifeRest = new(new(0.14f, -0.18f, -0.41f), 22, 52, -8, -16);
    private static readonly ArmPose m_LongRest = new(new(0.2f, -0.23f, -0.44f), 14, 50, -10, -28);
    private static readonly ArmPose m_ToolRest = new(new(0.24f, -0.24f, -0.44f), 16, 30, 16, -24);

    private static readonly ArmPose m_ClawRest = new(new(0.17f, -0.17f, -0.5f), 10, 8, 74, -24);

    /// <summary>Whether the other arm does the same as the right one instead of staying at the side.</summary>
    public static bool UsesBothArms(Weapon weapon) => weapon.Swing == SwingStyle.Claw && !weapon.IsThrown;

    /// <summary>The other arm in a blow, described as if it was the right one. Without a share: at rest.</summary>
    public static ArmPose Other(Weapon weapon, bool other, float? share) => share is float now ? Claw(!other, now) : m_ClawRest;

    private static ArmPose Claw(bool strikes, float share) => strikes
        // Up beside the head, down across the body and out at the other hip.
        ? Along(share, m_ClawRest, 0.18f, new(new(0.27f, 0.05f, -0.34f), 58, -4, 40, 16), new(new(0.05f, -0.07f, -0.62f), 12, 20, 62, -20), 0.52f, new(new(-0.1f, -0.27f, -0.48f), -14, 42, 74, -34))
        : Along(share, m_ClawRest, 0.18f, new(new(0.19f, -0.2f, -0.44f), 4, 6, 74, -20), new(new(0.2f, -0.24f, -0.38f), 0, 6, 74, -16), 0.52f, new(new(0.2f, -0.23f, -0.4f), 2, 6, 74, -18));

    public static ArmPose Rest(Weapon weapon) => weapon.IsThrown ? m_KnifeRest : weapon.Swing switch
    {
        SwingStyle.Stab => m_KnifeRest,
        SwingStyle.Slash => m_LongRest,
        SwingStyle.Claw => m_ClawRest,
        _ => m_ToolRest,
    };

    /// <param name="other">Every second blow comes from somewhere else.</param>
    /// <param name="share">Of the whole blow.</param>
    public static ArmPose Blow(Weapon weapon, bool other, float share)
    {
        ArmPose rest = Rest(weapon);
        return weapon.Swing switch
        {
            // Straight ahead with the back of the hand on top, or from below with the thumb on top.
            SwingStyle.Stab => other
                ? Along(share, rest, 0.15f, new(new(0.2f, -0.17f, -0.32f), 16, 22, 4, -14), new(new(0.05f, -0.09f, -0.58f), 26, 22, 4, -34), 0.45f, new(new(0.035f, -0.07f, -0.6f), 29, 22, 4, -34))
                : Along(share, rest, 0.15f, new(new(0.2f, -0.13f, -0.31f), 16, 24, 52, -12), new(new(0.055f, -0.1f, -0.59f), 14, 24, 56, -26), 0.45f, new(new(0.04f, -0.09f, -0.61f), 14, 24, 60, -27)),
            // From the right shoulder down to the left, and back out of the left side.
            SwingStyle.Slash => other
                ? Along(share, rest, 0.18f, new(new(-0.07f, -0.08f, -0.46f), 26, 62, 44, 8), new(new(0.08f, -0.1f, -0.58f), 10, 16, 58, -30), 0.52f, new(new(0.3f, -0.24f, -0.44f), -8, -22, 66, -30))
                : Along(share, rest, 0.18f, new(new(0.3f, 0.02f, -0.3f), 62, 2, -22, 15), new(new(0.08f, -0.09f, -0.58f), 10, 18, -40, -30), 0.52f, new(new(-0.16f, -0.27f, -0.46f), -10, 46, -52, -30)),
            SwingStyle.Claw => Claw(other, share),
            SwingStyle.Chop => Along(share, rest, 0.2f, new(new(0.2f, 0.05f, -0.27f), 74, 6, other ? -14 : 4, 15), new(new(0.11f, -0.13f, -0.55f), 18, 24, other ? -16 : 6, -35), 0.5f, new(new(other ? -0.02f : 0.06f, -0.27f, -0.5f), -2, 26, other ? -24 : 4, -35)),
            // Like an axe over the shoulder, but it stops on the right, so that the cord is seen on its way from there to the middle.
            SwingStyle.Lash => Along(share, rest, 0.2f, new(new(0.24f, 0.05f, -0.27f), 74, 2, 4, 15), new(new(0.27f, -0.17f, -0.55f), 20, 10, 4, -30), 0.5f, new(new(0.28f, -0.25f, -0.5f), 4, 14, 4, -33)),
            _ => other
                ? Along(share, rest, 0.18f, new(new(-0.05f, -0.08f, -0.46f), 30, 60, 38, 8), new(new(0.1f, -0.13f, -0.56f), 16, 22, 46, -34), 0.52f, new(new(0.28f, -0.26f, -0.44f), -10, -18, 58, -35))
                : Along(share, rest, 0.18f, new(new(0.28f, 0.04f, -0.29f), 66, 0, -16, 15), new(new(0.09f, -0.12f, -0.56f), 14, 22, -34, -34), 0.52f, new(new(-0.12f, -0.27f, -0.46f), -12, 40, -44, -35)),
        };
    }

    /// <summary>Over the shoulder and ahead until the hand opens.</summary>
    public static ArmPose Throw(Weapon weapon, float share)
    {
        ArmPose back = new(new(0.23f, 0.02f, -0.26f), 72, 4, 6, 12), ahead = new(new(0.07f, -0.05f, -0.6f), 12, 12, 10, -28);
        return share < 0.4f ? ArmPose.Between(Rest(weapon), back, Mathf.SmoothStep(0, 0.4f, share)) : ArmPose.Between(back, ahead, Mathf.Pow((share - 0.4f) / 0.6f, 1.5f));
    }

    /// <summary>Slowly back, faster and faster up to the hit, running out behind it, and calmly to the rest.</summary>
    private static ArmPose Along(float share, in ArmPose rest, float back, in ArmPose drawn, in ArmPose hit, float end, in ArmPose through)
    {
        if (share < back)
        {
            return ArmPose.Between(rest, drawn, Mathf.SmoothStep(0, back, share));
        }

        if (share < Hit)
        {
            return ArmPose.Between(drawn, hit, Mathf.Pow((share - back) / (Hit - back), 1.7f));
        }

        if (share < end)
        {
            float left = 1 - ((share - Hit) / (end - Hit));
            return ArmPose.Between(hit, through, 1 - (left * left));
        }

        return ArmPose.Between(through, rest, Mathf.SmoothStep(end, 1, share));
    }

    /// <summary>How long a blow is shown.</summary>
    public static float SecondsOf(Weapon weapon) => Math.Min(weapon.Swing is SwingStyle.Chop or SwingStyle.Lash ? 0.85f : 0.6f, 60 / weapon.FireRateRpm * 0.95f);
}
