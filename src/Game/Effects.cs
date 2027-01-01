using System;
using Godot;

namespace SubnetZero.Game;

/// <summary>Short-lived particles for shots that do not look like bullets, and burning ground.</summary>
public static class Effects
{
    public const double FlameSeconds = 0.5;
    public const double ConfettiSeconds = 2.6;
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

    /// <summary>Burning gas in many moments, for the jet of a flamethrower.</summary>
    private static readonly StandardMaterial3D m_Gas = new()
    {
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        BlendMode = BaseMaterial3D.BlendModeEnum.Add,
        BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles,
        BillboardKeepScale = true,
        ParticlesAnimHFrames = 4,
        ParticlesAnimVFrames = 4,
        ParticlesAnimLoop = true,
        VertexColorUseAsAlbedo = true,
        AlbedoTexture = EffectMaterials.Gas,
    };

    private static readonly Gradient m_GasColors = new()
    {
        Colors = [new Color(1.6f, 1.4f, 1.1f, 0.9f), new Color(1.3f, 1, 0.7f, 0.85f), new Color(1, 0.6f, 0.4f, 0.5f), new Color(0.6f, 0.3f, 0.2f, 0)],
        Offsets = [0, 0.3f, 0.75f, 1],
    };

    private static readonly Curve m_Widening = CreateWidening();

    private static Curve CreateWidening()
    {
        var curve = new Curve();
        curve.AddPoint(new Vector2(0, 0.18f));
        curve.AddPoint(new Vector2(1, 1));
        return curve;
    }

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

    public static Color PartyColor(uint seed) => m_PartyColors.Colors[(int)(seed / 7 % (uint)m_PartyColors.Colors.Length)];

    /// <summary>One push of burning gas. It ends where the shot has ended.</summary>
    public static CpuParticles3D Jet(Vector3 from, Vector3 to)
    {
        float length = Mathf.Max(0.5f, from.DistanceTo(to));
        return new CpuParticles3D
        {
            Position = from,
            Amount = 12,
            Lifetime = Mathf.Clamp(length / FlameSpeed, 0.08f, (float)FlameSeconds),
            OneShot = true,
            Emitting = true,
            Explosiveness = 0.6f,
            Direction = (to - from).Normalized(),
            Spread = 5,
            Gravity = new Vector3(0, 1.5f, 0),
            InitialVelocityMin = FlameSpeed * 0.85f,
            InitialVelocityMax = FlameSpeed,
            AngleMin = 0,
            AngleMax = 360,
            // Every flame starts with another moment and burns on from there.
            AnimOffsetMin = 0,
            AnimOffsetMax = 1,
            AnimSpeedMin = 0.5f,
            AnimSpeedMax = 1,
            ScaleAmountMin = 0.7f,
            ScaleAmountMax = 1.3f,
            ScaleAmountCurve = m_Widening,
            ColorRamp = m_GasColors,
            Mesh = new QuadMesh { Size = Vector2.One * 0.95f, Material = m_Gas },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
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

    /// <summary>Glowing bits that rise from a fire.</summary>
    public static CpuParticles3D Embers(float radius) => new()
    {
        Amount = (int)Mathf.Clamp(radius * 7, 4, 28),
        Lifetime = 1.3,
        Direction = Vector3.Up,
        Spread = 25,
        Gravity = new Vector3(0.25f, 0.9f, 0.1f),
        InitialVelocityMin = 0.5f,
        InitialVelocityMax = 1.8f,
        ScaleAmountMin = 0.4f,
        ScaleAmountMax = 1,
        ColorRamp = m_FlameColors,
        EmissionShape = CpuParticles3D.EmissionShapeEnum.Box,
        EmissionBoxExtents = new Vector3(radius * 0.7f, 0.1f, radius * 0.7f),
        Mesh = new QuadMesh { Size = Vector2.One * 0.03f, Material = m_Flame },
        CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
    };
}

/// <summary>Burning ground of a fire grenade, or a fire that belongs to a map.</summary>
public sealed partial class FirePatch : Node3D
{
    private const float FadeSeconds = 0.8f;

    private readonly MultiMeshInstance3D m_Flames;
    private readonly CpuParticles3D m_Embers;
    private readonly (Vector3 Place, float Size, float Phase, float Speed)[] m_Tongues;
    private readonly OmniLight3D m_Light;
    private readonly AudioStreamPlayer3D? m_Sound;
    private float m_Loudness = -4;
    private float m_Left;
    private float m_Age;

    /// <param name="height">How much higher than usual the flames are.</param>
    public FirePatch(float radius, float seconds, AudioStream? sound, float height = 1)
    {
        m_Left = seconds;
        Radius = radius;
        m_Tongues = new (Vector3, float, float, float)[(int)Mathf.Clamp(radius * radius * 6.5f, 8, 84)];
        for (int i = 0; i < m_Tongues.Length; i++)
        {
            // Evenly spread, higher in the middle.
            float far = Mathf.Sqrt((i + 0.5f) / m_Tongues.Length);
            Vector3 place = new Vector3(0, 0, far * radius * 0.92f).Rotated(Vector3.Up, i * 2.39996f);
            m_Tongues[i] = (place, (1.3f - (far * 0.5f)) * (0.75f + (GD.Randf() * 0.5f)) * Mathf.Min(1, radius) * height, GD.Randf(), 0.8f + (GD.Randf() * 0.4f));
        }

        m_Flames = new MultiMeshInstance3D
        {
            Multimesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, UseCustomData = true, Mesh = new QuadMesh { Size = Vector2.One, CenterOffset = new Vector3(0, 0.36f, 0) }, InstanceCount = m_Tongues.Length },
            MaterialOverride = EffectMaterials.Flames,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            GIMode = GeometryInstance3D.GIModeEnum.Disabled,
            CustomAabb = new Godot.Aabb(new Vector3(-radius - 1, -1, -radius - 1), new Vector3((radius * 2) + 2, 4, (radius * 2) + 2)),
        };
        AddChild(m_Flames);
        m_Embers = Effects.Embers(radius);
        AddChild(m_Embers);
        m_Light = new OmniLight3D { Position = new Vector3(0, 0.9f, 0), LightColor = new Color(1, 0.5f, 0.16f), OmniRange = radius * 2.4f, ShadowEnabled = false };
        AddChild(m_Light);
        if (sound is not null)
        {
            m_Sound = new AudioStreamPlayer3D { Stream = sound, MaxDistance = 25, UnitSize = 4, VolumeDb = -40 };
            AddChild(m_Sound);
            m_Sound.Finished += () => m_Sound.Play();
            m_Sound.Ready += () => m_Sound.Play();
        }
    }

    /// <summary>A fire that never goes out. The lamp of the map gives its light, so that it also reaches the walls.</summary>
    public static FirePatch OfMap(float radius, AudioStream? sound)
    {
        var fire = new FirePatch(radius, float.PositiveInfinity, sound);
        fire.m_Light.Visible = false;
        fire.m_Age = 1;
        for (int i = 0; i < fire.m_Tongues.Length; i++)
        {
            // Close together, so they are high for their place
            fire.m_Tongues[i].Size *= 1.7f;
            fire.m_Tongues[i].Phase = i / (float)fire.m_Tongues.Length;
        }

        if (fire.m_Sound is not null)
        {
            fire.m_Sound.MaxDistance = 12;
            fire.m_Loudness = -14;
        }

        return fire;
    }

    public float Radius { get; }

    public bool IsOver => m_Left <= -FadeSeconds;

    public void Extinguish() => m_Left = Mathf.Min(m_Left, 0);

    public override void _Process(double delta)
    {
        m_Left -= (float)delta;
        m_Age += (float)delta;
        float share = Mathf.Clamp(1 + (Mathf.Min(m_Left, 0) / FadeSeconds), 0, 1) * Mathf.Clamp(m_Age * 3, 0, 1);
        m_Embers.Emitting = m_Left > 0;
        ShowFlames(share);
        m_Light.LightEnergy = share * (2.4f + (0.5f * MathF.Sin(m_Age * 17)) + (0.4f * MathF.Sin(m_Age * 29)));
        if (m_Sound is not null)
        {
            m_Sound.VolumeDb = m_Loudness - ((1 - share) * 40);
        }

        if (IsOver)
        {
            QueueFree();
        }
    }

    private void ShowFlames(float share)
    {
        if (!IsInsideTree() || GetViewport().GetCamera3D() is not Camera3D camera)
        {
            return;
        }

        // From back to front, otherwise a flame in front could be covered by one behind it.
        Vector3 eye = ToLocal(camera.GlobalPosition);
        Array.Sort(m_Tongues, (a, b) => b.Place.DistanceSquaredTo(eye).CompareTo(a.Place.DistanceSquaredTo(eye)));
        for (int i = 0; i < m_Tongues.Length; i++)
        {
            (Vector3 place, float size, float phase, float speed) = m_Tongues[i];
            float grown = size * (0.35f + (0.65f * share)) * (0.9f + (0.1f * MathF.Sin((m_Age * 7) + (phase * 40))));
            m_Flames.Multimesh.SetInstanceTransform(i, new Transform3D(Basis.FromScale(new Vector3(grown * 0.95f, grown * 1.5f, 1)), place));
            m_Flames.Multimesh.SetInstanceColor(i, Colors.White);
            // The pictures run in a circle.
            m_Flames.Multimesh.SetInstanceCustomData(i, new Color(((m_Age * 0.75f * speed) + phase) % 1, phase * Mathf.Tau, share, 2.2f));
        }
    }
}
