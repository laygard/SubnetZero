using Godot;

namespace SubnetZero.Game;

/// <summary>A part that hangs from the weapon and swings when it moves, such as the end of a cable. The model has it pointing down.</summary>
public sealed partial class WeaponModel
{
    private const float Gravity = 9.8f;
    private const float LooseDamping = 5;

    private MovingPart? m_Loose;
    private Vector3 m_LooseEnd;
    private Vector3 m_LooseSpeed;
    private Vector3 m_LastRoot;
    private bool m_LooseHangs;
    private float m_LooseHidden;

    public MovingPart? Loose => m_Loose;

    private Vector3 LooseTop => new(m_Loose!.Bounds.GetCenter().X, m_Loose.Bounds.End.Y, m_Loose.Bounds.GetCenter().Z);

    /// <summary>Where it is tied to the weapon, in the world.</summary>
    public Vector3? LooseRoot => m_Loose is null ? null : ToGlobal(LooseTop);

    /// <summary>Something else is shown in its place, see <see cref="WhipCord"/>.</summary>
    public void HideLoose(float seconds) => m_LooseHidden = seconds;

    private void SwingLoose(float delta)
    {
        if (m_Loose is null)
        {
            return;
        }

        m_LooseHidden -= delta;
        m_Loose.Node.Visible = m_LooseHidden <= 0;
        Vector3 root = ToGlobal(LooseTop);
        float length = m_Loose.Bounds.Size.Y * GlobalBasis.Scale.Y;
        // It starts to hang again where it has just come back to, and also after every jump of the weapon.
        if (!m_LooseHangs || m_LooseHidden > 0 || root.DistanceTo(m_LastRoot) > 0.6f || delta > 0.1f)
        {
            (m_LooseHangs, m_LooseEnd, m_LooseSpeed) = (true, root + (Vector3.Down * length), Vector3.Zero);
        }
        else
        {
            // Half of the way of the weapon goes along, otherwise running would tear it back all the time.
            Vector3 moved = root - m_LastRoot;
            Vector3 before = m_LooseEnd + (moved * 0.5f);
            m_LooseSpeed = (m_LooseSpeed * Mathf.Exp(-LooseDamping * delta)) + (Vector3.Down * Gravity * delta);
            Vector3 way = before + (m_LooseSpeed * delta) - root;
            m_LooseEnd = root + (way.LengthSquared() > 1e-6f ? way.Normalized() : Vector3.Down) * length;
            m_LooseSpeed = (m_LooseEnd - before) / delta;
        }

        m_LastRoot = root;
        Vector3 down = (GlobalBasis.Inverse() * (m_LooseEnd - root)).Normalized();
        Basis turned = down.Dot(Vector3.Down) < -0.999f ? new Basis(Vector3.Right, Mathf.Pi) : new Basis(new Quaternion(Vector3.Down, down));
        m_Loose.Place(new Transform3D(turned, LooseTop - (turned * LooseTop)));
    }
}
