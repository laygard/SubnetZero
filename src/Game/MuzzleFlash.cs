using Godot;
using SubnetZero.Core;

namespace SubnetZero.Game;

/// <summary>Fire at the own muzzle. It hangs on the weapon, so it stays there while the view moves.</summary>
public sealed partial class MuzzleFlash : Node3D
{
    public const float DayRange = 5;
    private const float Seconds = 0.05f;

    private static readonly StandardMaterial3D m_Fire = new()
    {
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        BlendMode = BaseMaterial3D.BlendModeEnum.Add,
        CullMode = BaseMaterial3D.CullModeEnum.Disabled,
        VertexColorUseAsAlbedo = false,
        AlbedoTexture = new GradientTexture2D
        {
            Gradient = new Gradient { Colors = [new Color(1, 0.96f, 0.82f), new Color(1, 0.66f, 0.25f, 0.65f), new Color(1, 0.4f, 0.1f, 0)], Offsets = [0, 0.32f, 1] },
            Fill = GradientTexture2D.FillEnum.Radial,
            FillFrom = new Vector2(0.5f, 0.5f),
            FillTo = new Vector2(1, 0.5f),
        },
    };

    private readonly MeshInstance3D[] m_Tongues = new MeshInstance3D[3];
    private readonly OmniLight3D m_Light = new() { LightColor = new Color(1, 0.75f, 0.4f), OmniRange = DayRange, ShadowEnabled = false };
    private float m_Left;
    private float m_Size;

    /// <summary>How far the fire lights up the surroundings, further at night.</summary>
    public static float Range { get; set; } = DayRange;

    public MuzzleFlash()
    {
        Visible = false;
        AddChild(m_Light);
        for (int i = 0; i < m_Tongues.Length; i++)
        {
            // One flat disc seen from behind, two long flames along the barrel.
            m_Tongues[i] = new MeshInstance3D
            {
                Mesh = new QuadMesh { Size = Vector2.One },
                MaterialOverride = m_Fire,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            };
            AddChild(m_Tongues[i]);
        }
    }

    /// <param name="size">1 for a rifle. Below about 0.3 it is only a faint glow, as behind a suppressor.</param>
    public void Fire(Vector3 muzzle, float size)
    {
        if (size <= 0)
        {
            return;
        }

        m_Left = Seconds;
        m_Light.OmniRange = Range;
        m_Size = size;
        Visible = true;
        Position = muzzle;
        Rotation = new Vector3(0, 0, GD.Randf() * Mathf.Tau);
        float width = size * (0.1f + (GD.Randf() * 0.04f));
        float length = size * (0.16f + (GD.Randf() * 0.08f));
        m_Tongues[0].Transform = new Transform3D(Basis.FromScale(Vector3.One * width * 1.3f), Vector3.Zero);
        for (int i = 1; i < m_Tongues.Length; i++)
        {
            var turn = new Basis(Vector3.Back, i * Mathf.Pi / 2) * new Basis(Vector3.Right, Mathf.Pi / 2);
            m_Tongues[i].Transform = new Transform3D(turn * Basis.FromScale(new Vector3(width * 0.6f, length, 1)), new Vector3(0, 0, -length * 0.35f));
        }
    }

    public override void _Process(double delta)
    {
        m_Left -= (float)delta;
        Visible = m_Left > 0;
        float share = Mathf.Clamp(m_Left / Seconds, 0, 1);
        m_Light.LightEnergy = 2.4f * Mathf.Min(m_Size, 1.5f) * share;
        foreach (MeshInstance3D tongue in m_Tongues)
        {
            tongue.Transparency = 1 - (Mathf.Clamp(m_Size * 1.6f, 0.3f, 1) * (0.4f + (0.6f * share)));
        }
    }
}
