using System;
using Godot;

namespace SubnetZero.Game;

/// <summary>Short-lived particles for shots that do not look like bullets, and burning ground.</summary>
public static class Effects
{
    public const double FlameSeconds = 0.5;
    public const double ConfettiSeconds = 2.6;
    public const double DustSeconds = 0.6;
    private const float FlameSpeed = 17;

    private static readonly StandardMaterial3D m_Flame = new()
    {
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        BlendMode = BaseMaterial3D.BlendModeEnum.Add,
        BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles,
        BillboardKeepScale = true,
        VertexColorUseAsAlbedo = true,
        AlbedoTexture = SmokeCloud.Puff,
    };

    private static readonly StandardMaterial3D m_Paper = new()
    {
        CullMode = BaseMaterial3D.CullModeEnum.Disabled,
        VertexColorUseAsAlbedo = true,
        Roughness = 0.8f,
    };

    private static readonly Gradient m_FlameColors = new()
    {
        Colors = [new Color(1, 0.9f, 0.55f, 0.75f), new Color(1, 0.55f, 0.12f, 0.6f), new Color(0.75f, 0.16f, 0.03f, 0.3f), new Color(0.1f, 0.06f, 0.05f, 0)],
        Offsets = [0, 0.3f, 0.7f, 1],
    };

    private static readonly Gradient m_PartyColors = new()
    {
        InterpolationMode = Gradient.InterpolationModeEnum.Constant,
        Colors = [new Color(0.95f, 0.25f, 0.3f), new Color(1, 0.8f, 0.15f), new Color(0.2f, 0.75f, 0.35f), new Color(0.2f, 0.5f, 0.95f), new Color(0.95f, 0.45f, 0.8f), Colors.White],
        Offsets = [0, 0.17f, 0.33f, 0.5f, 0.67f, 0.83f],
    };

    private static readonly StandardMaterial3D m_DustMaterial = new()
    {
        Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles,
        BillboardKeepScale = true,
        VertexColorUseAsAlbedo = true,
        AlbedoTexture = SmokeCloud.Puff,
        Roughness = 1,
    };

    private static readonly Gradient m_DustColors = new()
    {
        Colors = [new Color(0.66f, 0.63f, 0.58f, 0.55f), new Color(0.62f, 0.6f, 0.56f, 0)],
        Offsets = [0, 1],
    };

    /// <summary>Broken plaster where a bullet has hit.</summary>
    public static CpuParticles3D Dust(Vector3 position, Vector3 normal) => new()
    {
        Position = position + (normal * 0.03f),
        Amount = 5,
        Lifetime = DustSeconds,
        OneShot = true,
        Explosiveness = 1,
        Emitting = true,
        Direction = normal,
        Spread = 35,
        InitialVelocityMin = 0.3f,
        InitialVelocityMax = 1.2f,
        Gravity = new Vector3(0, -0.6f, 0),
        ScaleAmountMin = 0.5f,
        ScaleAmountMax = 1.4f,
        ColorRamp = m_DustColors,
        Mesh = new QuadMesh { Size = Vector2.One * 0.16f, Material = m_DustMaterial },
        CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
    };

    public static Color PartyColor(uint seed) => m_PartyColors.Colors[(int)(seed / 7 % (uint)m_PartyColors.Colors.Length)];

    /// <summary>One push of burning gas. It ends where the shot has ended.</summary>
    public static CpuParticles3D Jet(Vector3 from, Vector3 to)
    {
        float length = Mathf.Max(0.5f, from.DistanceTo(to));
        CpuParticles3D jet = Flames(9, Mathf.Clamp(length / FlameSpeed, 0.08f, (float)FlameSeconds), 0.55f);
        jet.Position = from;
        jet.OneShot = true;
        jet.Explosiveness = 0.6f;
        jet.Direction = (to - from).Normalized();
        jet.Spread = 5;
        jet.Gravity = new Vector3(0, 1.5f, 0);
        (jet.InitialVelocityMin, jet.InitialVelocityMax) = (FlameSpeed * 0.85f, FlameSpeed);
        jet.EmissionShape = CpuParticles3D.EmissionShapeEnum.Point;
        return jet;
    }

    public static CpuParticles3D Confetti(Vector3 from, Vector3 direction) => new()
    {
        Position = from,
        Amount = 60,
        Lifetime = ConfettiSeconds,
        OneShot = true,
        Explosiveness = 1,
        Emitting = true,
        Direction = direction,
        Spread = 16,
        InitialVelocityMin = 5,
        InitialVelocityMax = 15,
        DampingMin = 5,
        DampingMax = 9,
        Gravity = new Vector3(0, -2.2f, 0),
        AngleMin = 0,
        AngleMax = 360,
        AngularVelocityMin = -360,
        AngularVelocityMax = 360,
        ParticleFlagRotateY = true,
        ScaleAmountMin = 0.6f,
        ScaleAmountMax = 1.3f,
        ColorInitialRamp = m_PartyColors,
        Mesh = new QuadMesh { Size = new Vector2(0.055f, 0.032f), Material = m_Paper },
        CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
    };

    public static CpuParticles3D Flames(int amount, float seconds, float size) => new()
    {
        Amount = amount,
        Lifetime = seconds,
        Emitting = true,
        Direction = Vector3.Up,
        Spread = 12,
        Gravity = new Vector3(0, 1.2f, 0),
        InitialVelocityMin = 0.7f,
        InitialVelocityMax = 1.7f,
        AngleMin = 0,
        AngleMax = 360,
        ScaleAmountMin = 0.6f,
        ScaleAmountMax = 1.2f,
        ColorRamp = m_FlameColors,
        Mesh = new QuadMesh { Size = Vector2.One * size, Material = m_Flame },
        CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
    };
}

/// <summary>Burning ground of a fire grenade.</summary>
public sealed partial class FirePatch : Node3D
{
    private const float FadeSeconds = 0.8f;

    private readonly CpuParticles3D m_Flames;
    private readonly OmniLight3D m_Light;
    private readonly AudioStreamPlayer3D? m_Sound;
    private float m_Left;
    private float m_Age;

    public FirePatch(float radius, float seconds, AudioStream? sound)
    {
        m_Left = seconds;
        m_Flames = Effects.Flames((int)Mathf.Clamp(radius * radius * 9, 20, 160), 0.75f, 0.95f);
        m_Flames.EmissionShape = CpuParticles3D.EmissionShapeEnum.Box;
        m_Flames.EmissionBoxExtents = new Vector3(radius * 0.72f, 0.03f, radius * 0.72f);
        m_Flames.Position = new Vector3(0, 0.15f, 0);
        AddChild(m_Flames);
        m_Light = new OmniLight3D { Position = new Vector3(0, 0.9f, 0), LightColor = new Color(1, 0.5f, 0.16f), OmniRange = radius * 2.4f, ShadowEnabled = false };
        AddChild(m_Light);
        if (sound is not null)
        {
            m_Sound = new AudioStreamPlayer3D { Stream = sound, MaxDistance = 25, UnitSize = 4, VolumeDb = -4 };
            AddChild(m_Sound);
            m_Sound.Finished += () => m_Sound.Play();
            m_Sound.Ready += () => m_Sound.Play();
        }
    }

    public bool IsOver => m_Left <= -FadeSeconds;

    public void Extinguish() => m_Left = Mathf.Min(m_Left, 0);

    public override void _Process(double delta)
    {
        m_Left -= (float)delta;
        m_Age += (float)delta;
        float share = Mathf.Clamp(1 + (Mathf.Min(m_Left, 0) / FadeSeconds), 0, 1) * Mathf.Clamp(m_Age * 3, 0, 1);
        m_Flames.Emitting = m_Left > 0;
        m_Light.LightEnergy = share * (2.4f + (0.5f * MathF.Sin(m_Age * 17)) + (0.4f * MathF.Sin(m_Age * 29)));
        if (m_Sound is not null)
        {
            m_Sound.VolumeDb = -4 - ((1 - share) * 40);
        }

        if (IsOver)
        {
            QueueFree();
        }
    }
}
