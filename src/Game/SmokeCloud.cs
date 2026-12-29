using System;
using System.Collections.Generic;
using Godot;

namespace SubnetZero.Game;

/// <summary>
/// A cloud made of many soft pictures. It is equally thick on every graphics setting,
/// otherwise low settings would allow to look through it.
/// </summary>
public sealed partial class SmokeCloud : Node3D
{
    private const float GrowSeconds = 1.1f;
    private const float FadeSeconds = 2.2f;
    private const int Puffs = 46;

    /// <summary>Soft round picture, also used for flames.</summary>
    public static GradientTexture2D Puff { get; } = new()
    {
        Width = 128,
        Height = 128,
        Gradient = new Gradient { Colors = [Colors.White, new Color(1, 1, 1, 0.92f), new Color(1, 1, 1, 0)], Offsets = [0, 0.45f, 1] },
        Fill = GradientTexture2D.FillEnum.Radial,
        FillFrom = new Vector2(0.5f, 0.5f),
        FillTo = new Vector2(1, 0.5f),
    };

    private readonly List<(MeshInstance3D Node, Vector3 Target, float Phase)> m_Puffs = [];
    private readonly StandardMaterial3D[] m_Materials;
    private readonly float m_Radius;
    private readonly float m_Seconds;
    private readonly float m_Opacity;
    private float m_Age;

    public SmokeCloud(float radius, float seconds, bool dark = false, float light = 1)
    {
        m_Radius = radius;
        m_Seconds = seconds;
        m_Opacity = dark ? 0.55f : 1;
        m_Materials = new StandardMaterial3D[4];
        for (int i = 0; i < m_Materials.Length; i++)
        {
            float tone = (dark ? 0.2f + (i * 0.05f) : 0.6f + (i * 0.045f)) * light;
            m_Materials[i] = new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                BillboardMode = BaseMaterial3D.BillboardModeEnum.Enabled,
                BillboardKeepScale = true,
                AlbedoColor = new Color(tone, tone, tone * 1.01f, m_Opacity),
                AlbedoTexture = Puff,
            };
        }

        var random = new Random(7);
        for (int i = 0; i < Puffs; i++)
        {
            // Evenly spread directions, more of them near the surface.
            float height = 1 - (2 * (i + 0.5f) / Puffs);
            float angle = i * 2.39996f;
            float flat = MathF.Sqrt(1 - (height * height));
            float distance = radius * 0.72f * MathF.Pow(random.NextSingle(), 0.4f);
            var target = new Vector3(MathF.Cos(angle) * flat * distance, MathF.Max(0.1f, (height * distance * 0.8f) + (radius * 0.45f)), MathF.Sin(angle) * flat * distance);
            var puff = new MeshInstance3D
            {
                Mesh = new QuadMesh { Size = Vector2.One * radius * (0.85f + (random.NextSingle() * 0.35f)) },
                MaterialOverride = m_Materials[i % m_Materials.Length],
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            };
            AddChild(puff);
            m_Puffs.Add((puff, target, random.NextSingle() * MathF.Tau));
        }
    }

    public bool IsOver => m_Age >= m_Seconds;

    public float DensityAt(Vector3 position)
    {
        Vector3 middle = Position + new Vector3(0, m_Radius * 0.45f, 0);
        float share = position.DistanceTo(middle) / (m_Radius * Grown);
        return share >= 1 ? 0 : Mathf.Clamp((1 - share) * 3, 0, 0.97f) * Visibility;
    }

    private float Grown => Mathf.Clamp(0.25f + (m_Age / GrowSeconds * 0.75f), 0, 1);

    private float Visibility => Mathf.Clamp((m_Seconds - m_Age) / Mathf.Min(FadeSeconds, m_Seconds), 0, 1);

    public override void _Process(double delta)
    {
        m_Age += (float)delta;
        if (IsOver)
        {
            QueueFree();
            return;
        }

        foreach ((MeshInstance3D node, Vector3 target, float phase) in m_Puffs)
        {
            node.Position = (target * Grown) + (new Vector3(MathF.Sin((m_Age * 0.5f) + phase), MathF.Cos((m_Age * 0.4f) + phase), 0) * 0.08f);
            node.Scale = Vector3.One * Grown;
        }

        foreach (StandardMaterial3D material in m_Materials)
        {
            material.AlbedoColor = material.AlbedoColor with { A = m_Opacity * Visibility };
        }
    }
}
