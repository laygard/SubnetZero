using Godot;
using SubnetZero.Net;

namespace SubnetZero.Game;

/// <summary>The way of the deadly bullet in a replay, as a colored line in the world.</summary>
public sealed partial class WorldView
{
    /// <summary>From the eye it would be a dot. So it begins about where the weapon ends.</summary>
    private static readonly Vector3 m_ShotLineStart = new(0.13f, -0.15f, -0.7f);

    private const float ShotLineRadius = 0.004f;

    /// <summary>Wider with the distance, so that it looks the same all along for whoever has fired it.</summary>
    private const float ShotLineGrowth = 0.0016f;
    private const float ShotGlowShare = 3.2f;

    private Node3D? m_ShotLine;
    private StandardMaterial3D? m_ShotCore, m_ShotGlow;

    public void PlaceShotLine(in KillShot shot, Color color)
    {
        RemoveShotLine();
        Vector3 eye = ToGodot(shot.From), to = ToGodot(shot.To);
        Vector3 way = (to - eye).Normalized();
        Vector3 up = Mathf.Abs(way.Y) > 0.99f ? Vector3.Right : Vector3.Up;
        // Never past the victim, also from very close.
        Vector3 from = eye + (Basis.LookingAt(way, up) * (m_ShotLineStart * Mathf.Min(1, eye.DistanceTo(to) / 2)));
        float length = from.DistanceTo(to);
        m_ShotCore = LineMaterial(color.Lerp(Colors.White, 0.6f));
        m_ShotGlow = LineMaterial(color);
        m_ShotLine = new Node3D { Visible = false };
        AddChild(m_ShotLine);
        m_ShotLine.LookAtFromPosition(from, to, up);
        float end = ShotLineRadius + (length * ShotLineGrowth);
        foreach ((StandardMaterial3D material, float share) in new[] { (m_ShotGlow, ShotGlowShare), (m_ShotCore, 1f) })
        {
            m_ShotLine.AddChild(new MeshInstance3D
            {
                // The top of a cylinder is turned towards the victim.
                Mesh = new CylinderMesh { TopRadius = end * share, BottomRadius = ShotLineRadius * share, Height = length, RadialSegments = 10, Rings = 0 },
                MaterialOverride = material,
                Position = new Vector3(0, 0, -length / 2),
                RotationDegrees = new Vector3(-90, 0, 0),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            });
            float dot = (end + 0.018f) * share;
            m_ShotLine.AddChild(new MeshInstance3D
            {
                Mesh = new SphereMesh { Radius = dot, Height = dot * 2, RadialSegments = 16, Rings = 8 },
                MaterialOverride = material,
                Position = new Vector3(0, 0, -length),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            });
        }
    }

    /// <param name="strength">0 to 1.</param>
    public void FadeShotLine(float strength)
    {
        if (m_ShotLine is null)
        {
            return;
        }

        m_ShotLine.Visible = strength > 0.01f;
        m_ShotCore!.AlbedoColor = m_ShotCore.AlbedoColor with { A = strength };
        m_ShotGlow!.AlbedoColor = m_ShotGlow.AlbedoColor with { A = strength * 0.6f };
    }

    public void RemoveShotLine()
    {
        m_ShotLine?.QueueFree();
        m_ShotLine = null;
    }

    private static StandardMaterial3D LineMaterial(Color color) => new()
    {
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        AlbedoColor = color,
        DisableFog = true,
    };
}
