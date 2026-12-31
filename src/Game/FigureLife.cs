using System;
using Godot;

namespace SubnetZero.Game;

/// <summary>
/// What a body does all the time without a clip for it: it breathes, shifts its weight, leans into a start and against a stop, gives way
/// in the knees after a jump, sets its feet on the steps it stands on, and only moves them when it has turned far enough.
/// The head stays within a few centimeters of where the clips have it, because the server counts hits there.
/// </summary>
public sealed partial class FigureLife : SkeletonModifier3D
{
    private const float MostTurn = 0.75f, StepSeconds = 0.34f, StepHeight = 0.07f;
    private const float MostSink = 0.24f;
    private const float FootReach = 0.35f;
    private const float KickSeconds = 0.16f;

    private readonly float m_Own = GD.Randf() * 100;
    private float m_Time, m_Breath, m_Effort;
    private float m_Yaw, m_StepAge = 1, m_StepFrom;
    private float m_Squash, m_SquashSpeed;
    private float m_Kick;
    private bool m_Stands;
    private Vector3 m_Before, m_Lean;
    private Vector2 m_Drops, m_Wanted;
    private Leg? m_Right, m_Left;
    private int m_Hips = -1, m_Spine = -1, m_Chest = -1, m_Head = -1, m_ShoulderRight = -1, m_ShoulderLeft = -1;

    /// <summary>The place on the ground below a point close above it.</summary>
    public Func<Vector3, Vector3>? GroundBelow { get; set; }

    /// <summary>How far the feet still look into another direction than the player, positive to the left.</summary>
    public float FeetTurn { get; private set; }

    /// <summary>Back from a shot, 1 at the moment it goes off.</summary>
    public float Kick => m_Kick;

    /// <summary>The figure has come down from this height in meters.</summary>
    public void Land(float fall) => m_SquashSpeed = Mathf.Min(3, 1 + (fall * 0.7f));

    public void Shoot(float strength) => m_Kick = Mathf.Max(m_Kick, strength);

    /// <summary>Tells once in every picture what the figure does.</summary>
    /// <param name="velocity">In the world, in meters per second.</param>
    public void Follow(Node3D figure, float yaw, Vector3 velocity, bool walks, bool inAir, float delta)
    {
        m_Time += delta;
        float speed = new Vector2(velocity.X, velocity.Z).Length();
        // Out of breath after a few seconds of running, and calm again after a few more
        m_Effort = Mathf.MoveToward(m_Effort, speed > 3 ? 1 : 0, delta / (speed > 3 ? 5 : 8));
        m_Breath += delta * Mathf.Tau * Mathf.Lerp(0.24f, 0.62f, m_Effort);
        m_Kick = Mathf.Max(0, m_Kick - (delta / KickSeconds));

        Vector3 pull = ((velocity - m_Before) / Mathf.Max(delta, 0.001f)) with { Y = 0 };
        m_Before = velocity;
        Vector3 wanted = new Basis(Vector3.Up, -yaw) * (pull * 0.006f + (velocity with { Y = 0 } * 0.008f));
        m_Lean = m_Lean.Lerp(wanted.LimitLength(0.075f), 1 - Mathf.Exp(-7 * delta));

        // A damped spring, in small steps so that it stays calm with few pictures in a second
        for (float rest = Mathf.Min(delta, 0.1f); rest > 0; rest -= 0.01f)
        {
            float step = Mathf.Min(rest, 0.01f);
            m_SquashSpeed += ((-150 * m_Squash) - (17 * m_SquashSpeed)) * step;
            m_Squash += m_SquashSpeed * step;
        }

        TurnFeet(yaw, walks || inAir, delta);
        bool stands = !walks && !inAir;
        if (!stands)
        {
            m_Wanted = Vector2.Zero;
        }
        else if ((!m_Stands || m_StepAge < 1) && GroundBelow is not null)
        {
            m_Wanted = new Vector2(DropAt(figure, m_Right), DropAt(figure, m_Left));
        }

        m_Stands = stands && m_Right is not null;
        m_Drops = m_Drops.Lerp(m_Wanted, 1 - Mathf.Exp(-12 * delta));
    }

    /// <summary>While somebody only looks around, the feet stay. Then they follow with a step.</summary>
    private void TurnFeet(float yaw, bool moves, float delta)
    {
        if (moves)
        {
            // The legs of a walk have their own direction.
            FeetTurn = Mathf.Lerp(FeetTurn, 0, 1 - Mathf.Exp(-12 * delta));
            (m_Yaw, m_StepAge) = (yaw + FeetTurn, 1);
            return;
        }

        float off = Mathf.Wrap(m_Yaw - yaw, -Mathf.Pi, Mathf.Pi);
        if (m_StepAge >= 1 && Mathf.Abs(off) > MostTurn)
        {
            (m_StepAge, m_StepFrom) = (0, m_Yaw);
        }

        if (m_StepAge < 1)
        {
            m_StepAge = Mathf.Min(1, m_StepAge + (delta / StepSeconds));
            m_Yaw = m_StepFrom + (Mathf.Wrap(yaw - m_StepFrom, -Mathf.Pi, Mathf.Pi) * Mathf.SmoothStep(0, 1, m_StepAge));
            off = Mathf.Wrap(m_Yaw - yaw, -Mathf.Pi, Mathf.Pi);
        }

        // Whoever turns around at once takes the feet along.
        FeetTurn = Mathf.Clamp(off, -1.2f, 1.2f);
        m_Yaw = yaw + FeetTurn;
    }

    /// <summary>How far the ground is below one foot, or above it.</summary>
    private float DropAt(Node3D figure, Leg? leg)
    {
        if (leg is null)
        {
            return 0;
        }

        Vector3 foot = figure.ToGlobal(new Basis(Vector3.Up, FeetTurn) * (leg.Stands with { Y = 0 }));
        foot.Y = figure.GlobalPosition.Y;
        float drop = GroundBelow!(foot + (Vector3.Up * FootReach)).Y - foot.Y;
        // Over an edge the foot stays level instead of reaching into the air.
        return drop < -MostSink || drop > FootReach - 0.02f ? 0 : drop;
    }

    public override void _ProcessModificationWithDelta(double delta)
    {
        Skeleton3D skeleton = GetSkeleton();
        if (m_Hips < 0)
        {
            (m_Hips, m_Spine, m_Chest, m_Head) = (skeleton.FindBone("hips"), skeleton.FindBone("spine"), skeleton.FindBone("chest"), skeleton.FindBone("head"));
            (m_ShoulderRight, m_ShoulderLeft) = (skeleton.FindBone("shoulder_r"), skeleton.FindBone("shoulder_l"));
            (m_Right, m_Left) = (Leg.Find(skeleton, "_r"), Leg.Find(skeleton, "_l"));
        }

        if (m_Hips < 0 || m_Spine < 0 || m_Chest < 0)
        {
            return;
        }

        if (m_Right is not null && m_Left is not null)
        {
            MoveLegs(skeleton, m_Right, m_Left);
        }

        float air = Mathf.Sin(m_Breath), much = Mathf.Lerp(1, 2.6f, m_Effort);
        // Forward is -Z, so a pull ahead turns the back around -X.
        var lean = new Basis(Vector3.Right, m_Lean.Z) * new Basis(Vector3.Back, -m_Lean.X);
        Turn(skeleton, m_Spine, lean * new Basis(Vector3.Right, -Mathf.Max(0, m_Squash) * 0.5f));
        Turn(skeleton, m_Chest, new Basis(Vector3.Right, (air * 0.007f * much) + (m_Kick * 0.022f)));
        Lift(skeleton, m_ShoulderRight, air * 0.0025f * much);
        Lift(skeleton, m_ShoulderLeft, air * 0.0025f * much);
        if (m_Head >= 0)
        {
            // The eyes stay on their goal.
            Turn(skeleton, m_Head, lean.Transposed() * new Basis(Vector3.Right, -air * 0.007f * much));
        }
    }

    private void MoveLegs(Skeleton3D skeleton, Leg right, Leg left)
    {
        Transform3D hips = skeleton.GetBoneGlobalPose(m_Hips);
        Vector3 rightFoot = skeleton.GetBoneGlobalPose(right.Foot).Origin, leftFoot = skeleton.GetBoneGlobalPose(left.Foot).Origin;
        // First one foot, then the other one
        float first = Mathf.Sin(Mathf.Clamp(m_StepAge * 2, 0, 1) * Mathf.Pi) * StepHeight, second = Mathf.Sin(Mathf.Clamp((m_StepAge * 2) - 1, 0, 1) * Mathf.Pi) * StepHeight;
        rightFoot.Y += m_Drops.X + (FeetTurn < 0 ? second : first);
        leftFoot.Y += m_Drops.Y + (FeetTurn < 0 ? first : second);
        Vector3 shift = Vector3.Down * (Mathf.Max(0, m_Squash) + Mathf.Max(0, -Mathf.Min(m_Drops.X, m_Drops.Y)));
        if (m_Stands)
        {
            // Two slow waves that never meet the same way again
            float side = (Mathf.Sin((m_Time * 0.53f) + m_Own) * 0.6f) + (Mathf.Sin((m_Time * 0.31f) + (m_Own * 1.7f)) * 0.4f);
            shift += new Vector3(side * 0.014f, -Mathf.Abs(side) * 0.004f, Mathf.Sin((m_Time * 0.41f) + m_Own) * 0.006f);
        }

        if (shift.LengthSquared() < 1e-8f && m_StepAge >= 1 && m_Drops.LengthSquared() < 1e-6f)
        {
            return;
        }

        skeleton.SetBoneGlobalPose(m_Hips, new Transform3D(hips.Basis, hips.Origin + shift));
        right.Reach(skeleton, rightFoot);
        left.Reach(skeleton, leftFoot);
    }

    private static void Turn(Skeleton3D skeleton, int bone, Basis turn)
    {
        Transform3D pose = skeleton.GetBoneGlobalPose(bone);
        skeleton.SetBoneGlobalPose(bone, new Transform3D(turn * pose.Basis, pose.Origin));
    }

    private static void Lift(Skeleton3D skeleton, int bone, float height)
    {
        if (bone >= 0)
        {
            Transform3D pose = skeleton.GetBoneGlobalPose(bone);
            skeleton.SetBoneGlobalPose(bone, new Transform3D(pose.Basis, pose.Origin + (Vector3.Up * height)));
        }
    }

    private sealed record Leg(int Upper, int Lower, int Foot, Vector3 Stands)
    {
        public static Leg? Find(Skeleton3D skeleton, string tail)
        {
            int upper = skeleton.FindBone("upper_leg" + tail), lower = skeleton.FindBone("lower_leg" + tail), foot = skeleton.FindBone("foot" + tail);
            return upper < 0 || lower < 0 || foot < 0 ? null : new Leg(upper, lower, foot, skeleton.GetBoneGlobalPose(foot).Origin);
        }

        /// <summary>Bends the knee, in the direction it already has, until the ankle is there. The foot keeps its angle.</summary>
        public void Reach(Skeleton3D skeleton, Vector3 ankle)
        {
            Transform3D upper = skeleton.GetBoneGlobalPose(Upper), lower = skeleton.GetBoneGlobalPose(Lower), foot = skeleton.GetBoneGlobalPose(Foot);
            Vector3 hip = upper.Origin, thigh = lower.Origin - upper.Origin, shin = foot.Origin - lower.Origin;
            Vector3 middle = (upper.Origin + foot.Origin) / 2;
            Vector3 pole = lower.Origin - middle;
            pole = pole.LengthSquared() < 0.0004f ? skeleton.GetBoneGlobalPose(Foot).Basis.GetRotationQuaternion() * Vector3.Up : pole;
            Vector3 joint = hip;
            Vector3 knee = ArmBend.Elbow(ref joint, ankle, thigh.Length(), shin.Length(), pole);
            // A leg that is too short does not pull the hip out of the body, its foot stays a little above the ground.
            Vector3 missing = hip - joint;
            skeleton.SetBoneGlobalPose(Upper, new Transform3D(new Basis(ArmBend.Arc(thigh, knee - joint)) * upper.Basis, hip));
            skeleton.SetBoneGlobalPose(Lower, new Transform3D(new Basis(ArmBend.Arc(shin, ankle - knee)) * lower.Basis, knee + missing));
            skeleton.SetBoneGlobalPose(Foot, new Transform3D(foot.Basis, ankle + missing));
        }
    }
}
