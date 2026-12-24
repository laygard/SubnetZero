using System.Linq;
using Godot;
using SubnetZero.Core;

namespace SubnetZero.Game;

/// <summary>Counts the way of one player and says when a foot touches the ground.</summary>
public sealed class Footsteps
{
    /// <summary>Slower players are silent: walking with Shift and crouching.</summary>
    private const float AudibleSpeed = 3.2f;
    private const float StepLength = 2.1f;

    /// <summary>Everybody else is heard up to this distance.</summary>
    public const float Distance = 34;

    /// <summary>Up to here steps have their full level.</summary>
    public const float NearDistance = 5;

    private static readonly string[] m_Concrete = [.. Enumerable.Range(1, 6).Select(take => $"base:assets/sounds/step_{take}.wav")];
    private static readonly string[][] m_Files = [.. System.Enum.GetValues<SurfaceKind>().Select(FilesFor)];

    // The first step of somebody who starts to run comes soon.
    private float m_Way = StepLength * 0.6f;

    public static string[] FilesOf(SurfaceKind kind) => m_Files[(int)kind];

    /// <summary>Returns true if there is a step to hear.</summary>
    public bool Move(Vector3 from, Vector3 to, bool crouching, float delta)
    {
        float distance = new Vector2(to.X - from.X, to.Z - from.Z).Length();
        // Faster changes of the height are a jump or a fall, longer ways a new start.
        bool onGround = Mathf.Abs(to.Y - from.Y) < 0.05f + (delta * 1.5f);
        if (distance >= 1 || !onGround)
        {
            return false;
        }

        if (crouching || distance / Mathf.Max(delta, 0.0001f) < AudibleSpeed)
        {
            m_Way = StepLength * 0.6f;
            return false;
        }

        m_Way += distance;
        if (m_Way < StepLength)
        {
            return false;
        }

        m_Way -= StepLength;
        return true;
    }

    private static string[] FilesFor(SurfaceKind kind)
    {
        // Glass on the ground is a pane in a frame, that sounds like tiles, and so does hard plastic.
        string name = (kind is SurfaceKind.Glass or SurfaceKind.Plastic ? SurfaceKind.Tiles : kind).ToString().ToLowerInvariant();
        return kind == SurfaceKind.Concrete ? m_Concrete : [.. Enumerable.Range(1, 4).Select(take => $"base:assets/sounds/step_{name}_{take}.ogg")];
    }
}
