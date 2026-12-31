using System;
using Godot;

namespace SubnetZero.Game;

/// <summary>How small parts look that fly away for a moment.</summary>
/// <param name="Shape">Size of one part in meters. For soft ones only X counts.</param>
/// <param name="Soft">Dust, smoke and spray instead of solid parts.</param>
/// <param name="Glow">Bright by itself and stretched along the way, for sparks.</param>
/// <param name="Wet">Round drops, longer along their way.</param>
public sealed record BurstLook(Color Color, Vector3 Shape, int Amount, float Seconds, float Slowest, float Fastest, float Spread, float Gravity, bool Soft = false, bool Glow = false, bool Wet = false)
{
    /// <summary>Turned along the way it flies instead of tumbling.</summary>
    public bool IsAlong => Glow || Wet;
}

/// <summary>
/// A few particle nodes of one kind that are used again and again. If all are busy, the oldest one starts anew: with 32
/// players shooting nobody misses it, but new nodes for every bullet would cost time.
/// </summary>
public sealed partial class BurstPool : Node3D
{
    private static readonly Curve m_Shrinking = CreateCurve((0, 1), (0.7f, 0.9f), (1, 0));
    private static readonly Curve m_Growing = CreateCurve((0, 0.35f), (0.3f, 0.8f), (1, 1));

    /// <summary>Torn at its edge and uneven inside, unlike the round puff.</summary>
    private static readonly ImageTexture m_Dust = CreateDust();

    private readonly CpuParticles3D[] m_Nodes;
    private readonly BurstLook m_Look;
    private int m_Next;

    public BurstPool(BurstLook look, int count)
    {
        m_Look = look;
        m_Nodes = new CpuParticles3D[count];
        Mesh mesh = CreateMesh(look);
        Color clear = look.Color with { A = 0 };
        var colors = look.Glow
            ? new Gradient { Colors = [Colors.White, look.Color, look.Color.Darkened(0.5f), clear], Offsets = [0, 0.25f, 0.8f, 1] }
            : new Gradient { Colors = [look.Color, look.Color, clear], Offsets = [0, look.Soft ? 0.1f : 0.9f, 1] };
        for (int i = 0; i < count; i++)
        {
            m_Nodes[i] = new CpuParticles3D
            {
                Emitting = false,
                OneShot = true,
                Amount = look.Amount,
                Lifetime = look.Seconds,
                Explosiveness = look.Soft ? 0.9f : 1,
                Randomness = 0.4f,
                LifetimeRandomness = 0.4f,
                Spread = look.Spread,
                Gravity = new Vector3(0, look.Gravity, 0),
                DampingMin = look.Soft ? 1.5f : 0,
                DampingMax = look.Soft ? 3 : 0,
                AngleMin = 0,
                AngleMax = look.IsAlong ? 0 : 360,
                AngularVelocityMin = look.Soft || look.IsAlong ? 0 : -600,
                AngularVelocityMax = look.Soft || look.IsAlong ? 0 : 600,
                ParticleFlagAlignY = look.IsAlong,
                ParticleFlagRotateY = !look.Soft && !look.IsAlong,
                ScaleAmountCurve = look.Soft ? m_Growing : m_Shrinking,
                ColorRamp = colors,
                Mesh = mesh,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            };
            AddChild(m_Nodes[i]);
        }
    }

    /// <param name="power">Factor for speed and size, more than 1 for explosions.</param>
    public void Play(Vector3 position, Vector3 direction, float power = 1)
    {
        CpuParticles3D node = m_Nodes[m_Next];
        m_Next = (m_Next + 1) % m_Nodes.Length;
        node.Visible = true;
        node.Position = position;
        node.Direction = direction;
        node.InitialVelocityMin = m_Look.Slowest * power;
        node.InitialVelocityMax = m_Look.Fastest * power;
        float size = Mathf.Sqrt(power);
        node.ScaleAmountMin = 0.5f * size;
        node.ScaleAmountMax = 1.3f * size;
        node.Restart();
        node.Emitting = true;
    }

    /// <summary>A few parts that are much too small to see. Everything else about them is as usual.</summary>
    public void ShowSample(Vector3 position)
    {
        Play(position, Vector3.Up, 0.0001f);
    }

    public void HideSample()
    {
        foreach (CpuParticles3D node in m_Nodes)
        {
            node.Emitting = false;
            node.Visible = false;
        }
    }

    private static Mesh CreateMesh(BurstLook look)
    {
        if (look.Soft)
        {
            return new QuadMesh
            {
                Size = Vector2.One * look.Shape.X,
                Material = new StandardMaterial3D
                {
                    Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                    BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles,
                    BillboardKeepScale = true,
                    VertexColorUseAsAlbedo = true,
                    AlbedoTexture = look.Shape.X >= 0.2f ? m_Dust : SmokeCloud.Puff,
                    Roughness = 1,
                },
            };
        }

        if (look.Wet)
        {
            return new SphereMesh
            {
                Radius = look.Shape.X / 2,
                Height = look.Shape.Y,
                RadialSegments = 6,
                Rings = 3,
                Material = new StandardMaterial3D { VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, Roughness = 0.15f },
            };
        }

        return new BoxMesh
        {
            Size = look.Shape,
            Material = look.Glow
                ? new StandardMaterial3D
                {
                    ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                    Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                    BlendMode = BaseMaterial3D.BlendModeEnum.Add,
                    VertexColorUseAsAlbedo = true,
                }
                : new StandardMaterial3D { VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, Roughness = look.Color.A < 1 ? 0.1f : 0.8f, Metallic = look.Color.A < 1 ? 0.4f : 0 },
        };
    }

    private static ImageTexture CreateDust()
    {
        const int size = 128;
        var image = Image.CreateEmpty(size, size, true, Image.Format.Rgba8);
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                var place = new Vector3((x + 0.5f) / size, (y + 0.5f) / size, 0);
                float cloud = (0.55f * Fracture.Noise(place * 4.5f)) + (0.3f * Fracture.Noise(place * 10)) + (0.15f * Fracture.Noise(place * 22));
                float inside = Mathf.Clamp(1 - (new Vector2(place.X - 0.5f, place.Y - 0.5f).Length() * 2), 0, 1);
                float alpha = Mathf.SmoothStep(0, 1, Mathf.Clamp((inside * 1.5f) + (cloud * 0.6f) - 0.12f, 0, 1)) * Mathf.Min(1, inside * 5);
                float light = 0.88f + (0.12f * cloud);
                image.SetPixel(x, y, new Color(light, light, light, alpha));
            }
        }

        image.GenerateMipmaps();
        return ImageTexture.CreateFromImage(image);
    }

    private static Curve CreateCurve(params (float Time, float Value)[] points)
    {
        var curve = new Curve();
        foreach ((float time, float value) in points)
        {
            curve.AddPoint(new Vector2(time, value));
        }

        return curve;
    }
}
