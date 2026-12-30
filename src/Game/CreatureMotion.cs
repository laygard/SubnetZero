using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace SubnetZero.Game;

/// <summary>
/// Lets an animal of a script walk, peck, look around and flap. Everything follows from the way it moves and from the names of the
/// parts of its model, see docs/MODS.md. It is only shown, so every computer may show other small movements.
/// </summary>
public sealed class CreatureMotion
{
    /// <summary>Meters per second and per meter of leg from which on it runs with open wings.</summary>
    private const float RunPace = 11;

    private const float FlyingSpeed = 0.5f;

    /// <summary>Radians per second. With more of them the legs of a small animal would seem to stand still.</summary>
    private const float MostSteps = 60;

    private readonly Node3D m_Root;
    private readonly List<(Node3D Node, Transform3D Home, float Phase)> m_Legs = [];
    private readonly (Node3D Node, Transform3D Home)? m_Body;
    private readonly (Node3D Node, Transform3D Home)? m_Head;
    private readonly (Node3D Node, Transform3D Home)? m_Neck;
    private readonly List<(Node3D Node, Transform3D Home, float Side)> m_Wings = [];
    private readonly float m_LegLength;

    /// <summary>The same in the world, for a model that was made larger.</summary>
    private readonly float m_LegInWorld;
    private Vector3 m_Last;
    private Vector3 m_Speed;
    private float m_Yaw;
    private float m_Step;
    private float m_Flap;
    private float m_Time = GD.Randf() * 10;
    private float m_Bend;
    private float m_Look;
    private float m_WantedLook;
    private float m_NextIdea;
    private float m_PecksUntil;

    private CreatureMotion(Node3D root, Dictionary<string, Node3D> parts)
    {
        m_Root = root;
        (m_Last, m_Yaw) = (root.Position, root.Rotation.Y);
        foreach ((string name, float phase) in new[] { ("leg_l", 0f), ("leg_r", Mathf.Pi), ("leg_back_l", Mathf.Pi), ("leg_back_r", 0f) })
        {
            if (parts.TryGetValue(name, out Node3D? leg))
            {
                m_Legs.Add((leg, leg.Transform, phase));
            }
        }

        m_Body = parts.TryGetValue("body", out Node3D? body) ? (body, body.Transform) : null;
        m_Head = parts.TryGetValue("head", out Node3D? head) ? (head, head.Transform) : null;
        m_Neck = parts.TryGetValue("neck", out Node3D? neck) ? (neck, neck.Transform) : null;
        foreach ((string name, float side) in new[] { ("wing_l", 1f), ("wing_r", -1f) })
        {
            if (parts.TryGetValue(name, out Node3D? wing))
            {
                m_Wings.Add((wing, wing.Transform, side));
            }
        }

        // From the hip down to the lowest point of the foot
        m_LegLength = Math.Max(0.02f, m_Legs.Max(leg => leg.Node is MeshInstance3D { Mesh: Mesh mesh } ? -mesh.GetAabb().Position.Y : 0.1f));
        m_LegInWorld = m_LegLength * root.Scale.Y;
    }

    /// <summary>The movement for a model, or null if it is not an animal.</summary>
    public static CreatureMotion? Find(Node3D root)
    {
        var parts = new Dictionary<string, Node3D>();
        Collect(root, parts);
        return HasLegs(parts) ? new CreatureMotion(root, parts) : null;
    }

    public static bool IsAnimal(Node3D root)
    {
        var parts = new Dictionary<string, Node3D>();
        Collect(root, parts);
        return HasLegs(parts);
    }

    private static bool HasLegs(Dictionary<string, Node3D> parts) => parts.Keys.Any(name => name is "leg_l" or "leg_r" or "leg_back_l" or "leg_back_r");

    /// <summary>To be called after the model has been moved.</summary>
    public void Update(float delta)
    {
        if (delta <= 0)
        {
            return;
        }

        m_Time += delta;
        // Larger jumps are a new start and not a movement.
        Vector3 moved = m_Root.Position - m_Last;
        moved = moved.Length() > 2 ? Vector3.Zero : moved;
        m_Last = m_Root.Position;
        m_Speed = m_Speed.Lerp(moved / delta, 1 - Mathf.Exp(-14 * delta));
        var way = new Vector2(m_Speed.X, m_Speed.Z);
        float speed = way.Length(), pace = speed / m_LegInWorld;
        bool flying = Mathf.Abs(m_Speed.Y) > FlyingSpeed;
        if (speed > 0.06f)
        {
            m_Yaw = Mathf.LerpAngle(m_Yaw, Mathf.Atan2(-way.X, -way.Y), 1 - Mathf.Exp(-9 * delta));
        }

        // A step is as long as the legs allow, so the feet hardly slide.
        float swing = flying ? 0.35f : Mathf.Clamp(pace * 0.16f, 0, 0.8f);
        m_Step += delta * (flying ? 22 : Mathf.Min(MostSteps, speed / (m_LegInWorld * Mathf.Max(0.35f, Mathf.Sin(swing) * 2)) * Mathf.Pi));
        foreach ((Node3D leg, Transform3D rest, float phase) in m_Legs)
        {
            leg.Transform = Turned(rest, Vector3.Right, (Mathf.Sin(m_Step + phase) * swing) - (flying ? 0.5f : 0));
        }

        Think(standing: speed < 0.1f && !flying);
        float dip = m_PecksUntil > m_Time ? 0.75f + (0.25f * Mathf.Sin(m_Time * 15)) : 0;
        m_Bend = Mathf.Lerp(m_Bend, dip, 1 - Mathf.Exp(-11 * delta));
        m_Look = Mathf.Lerp(m_Look, m_WantedLook, 1 - Mathf.Exp(-16 * delta));
        float open = flying ? 1 : Mathf.Clamp((pace - RunPace) / RunPace, 0, 0.7f);
        m_Flap = Mathf.Lerp(m_Flap, open, 1 - Mathf.Exp(-12 * delta));
        if (m_Body is (Node3D body, Transform3D bodyRest))
        {
            float bob = Mathf.Abs(Mathf.Sin(m_Step)) * Mathf.Min(1, pace * 0.2f) * m_LegLength * 0.06f;
            body.Transform = Turned(bodyRest, Vector3.Right, (m_Bend * -0.5f) - (m_Flap * 0.12f)).Translated(new Vector3(0, bob, 0));
        }

        if (m_Head is (Node3D head, Transform3D headRest))
        {
            // The head stays behind and jumps forward with every step.
            float thrust = Mathf.Sin(m_Step * 2) * Mathf.Min(1, pace * 0.3f) * m_LegLength * 0.09f;
            Transform3D pose = Turned(headRest, Vector3.Right, m_Bend * -1.25f);
            Vector3 place = pose.Origin;
            if (m_Neck is (Node3D neck, Transform3D neckRest))
            {
                // The neck bends about half as far and takes the head along.
                neck.Transform = Turned(neckRest, Vector3.Right, m_Bend * -0.7f).Translated(new Vector3(0, 0, thrust * 0.5f));
                place = neckRest.Origin + (new Basis(Vector3.Right, m_Bend * -0.7f) * (headRest.Origin - neckRest.Origin));
            }

            head.Transform = new Transform3D(pose.Basis * new Basis(Vector3.Up, m_Look), place + new Vector3(0, 0, thrust));
        }

        foreach ((Node3D wing, Transform3D rest, float side) in m_Wings)
        {
            float angle = m_Flap * (1.0f + (0.75f * Mathf.Sin(m_Time * 42)));
            wing.Transform = Turned(rest, Vector3.Back, -side * angle);
        }

        m_Root.Rotation = new Vector3(0, m_Yaw, 0);
    }

    /// <summary>Whoever stands pecks a few times or looks somewhere else.</summary>
    private void Think(bool standing)
    {
        if (!standing)
        {
            (m_PecksUntil, m_WantedLook) = (0, 0);
            m_NextIdea = m_Time + 0.4f;
            return;
        }

        if (m_Time < m_NextIdea)
        {
            return;
        }

        if (GD.Randf() < 0.55f)
        {
            m_PecksUntil = m_Time + (float)GD.RandRange(0.5, 1.6);
            m_WantedLook = 0;
            m_NextIdea = m_PecksUntil + (float)GD.RandRange(0.3, 1.2);
        }
        else
        {
            // Birds turn their heads in jerks.
            m_WantedLook = (float)GD.RandRange(-1.1, 1.1);
            m_NextIdea = m_Time + (float)GD.RandRange(0.35, 1.3);
        }
    }

    private static Transform3D Turned(Transform3D rest, Vector3 axis, float angle) => new(new Basis(axis, angle) * rest.Basis, rest.Origin);

    private static void Collect(Node node, Dictionary<string, Node3D> parts)
    {
        foreach (Node child in node.GetChildren())
        {
            if (child is Node3D part)
            {
                parts.TryAdd(part.Name.ToString(), part);
            }

            Collect(child, parts);
        }
    }
}
