using System;
using Godot;

namespace SubnetZero.Game;

/// <summary>
/// Flat pictures on walls and on the ground, such as bullet holes. All of one kind are drawn at once, and there is a fixed
/// number of them: a new one takes the place of the oldest. In the end they fade.
/// </summary>
public sealed partial class MarkLayer : MultiMeshInstance3D
{
    private const double FadeSeconds = 4;

    /// <summary>Above what is painted on the maps, which lies up to 8 mm in front of its wall. Different for neighbours, so that marks on top of each other do not flicker.</summary>
    private const float Lift = 0.0085f;
    private const int Lifts = 24;

    private readonly double m_Seconds;
    private readonly double m_GrowSeconds;
    private readonly bool m_HasGrain;
    private readonly float m_Spacing;
    /// <summary>
    /// What is painted on a solid thing comes before everything else that is transparent. The engine sorts by the middle of
    /// each part, and a stripe on the ground of a lake would often be drawn on top of the water.
    /// </summary>
    public const int PaintedOrder = -2;

    /// <summary>Bullet holes and stains lie on top of what is painted.</summary>
    internal const int MarkOrder = -1;

    private readonly Mark[] m_Marks;
    private double m_Now;
    private bool m_Stays = true;
    private int m_Next;

    /// <param name="growSeconds">A new mark starts small and has its full size after this time.</param>
    /// <param name="isOnGlass">Glass is transparent itself and must not cover its own marks.</param>
    /// <param name="stain">Only turns what is below darker, without a surface of its own.</param>
    public MarkLayer(Texture2D picture, int capacity, double seconds, float roughness = 1, double growSeconds = 0, Texture2D? normal = null, bool isOnGlass = false, bool stain = false)
        : this(stain && WorldSurface.IsPossible ? PaintedSurface.CreateStain(picture) : new StandardMaterial3D
            {
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                RenderPriority = isOnGlass ? 0 : MarkOrder,
                VertexColorUseAsAlbedo = true,
                AlbedoTexture = picture,
                Roughness = roughness,
                NormalEnabled = normal is not null,
                NormalTexture = normal,
                NormalScale = 1.6f,
                TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic,
            }, capacity, seconds, growSeconds)
    {
    }

    /// <summary>Holes and broken places that take the color and the light of what they are in.</summary>
    /// <param name="hasGrain">The picture lies along the boards, such as torn fibers. All others are turned by chance.</param>
    /// <param name="spacing">Share of its size. A new mark replaces those that are closer, because each one would make the wall brighter and darker once more.</param>
    public MarkLayer(HolePicture picture, int capacity, double seconds, bool hasGrain = false, float spacing = 0)
        : this(HoleSurface.Create(picture.Surface, picture.Cells), capacity, seconds, 0)
    {
        m_HasGrain = hasGrain;
        m_Spacing = spacing;
        if (picture.Bare is not null)
        {
            // The same marks once more
            AddChild(new MultiMeshInstance3D { Multimesh = Multimesh, MaterialOverride = HoleSurface.CreateBare(picture.Surface, picture.Bare, picture.Cells), CastShadow = ShadowCastingSetting.Off, GIMode = GIModeEnum.Disabled, CustomAabb = CustomAabb });
        }
    }

    private MarkLayer(Material material, int capacity, double seconds, double growSeconds)
    {
        m_Seconds = seconds;
        m_GrowSeconds = growSeconds;
        m_Marks = new Mark[capacity];
        // The colors have to be switched on before the number is set.
        Multimesh = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            UseColors = true,
            Mesh = new QuadMesh { Size = Vector2.One, Material = material },
            InstanceCount = capacity,
            VisibleInstanceCount = 0,
        };
        CastShadow = ShadowCastingSetting.Off;
        // The marks are spread over the whole map, and the engine would have to measure them again for each new one.
        CustomAabb = new Aabb(new Vector3(-500, -200, -500), new Vector3(1000, 400, 1000));
    }

    /// <summary>Whether marks stay for their full time. Otherwise they fade soon, also those that are there already.</summary>
    public bool Stays
    {
        get => m_Stays;
        set
        {
            if (m_Stays == value)
            {
                return;
            }

            m_Stays = value;
            for (int i = 0; !value && i < Multimesh.VisibleInstanceCount; i++)
            {
                m_Marks[i] = m_Marks[i] with { End = Math.Min(m_Marks[i].End, m_Now + FadeSeconds) };
            }
        }
    }

    private double LifeSeconds => m_Stays ? m_Seconds : Math.Min(m_Seconds, m_GrowSeconds + Leftovers.MarkSeconds);

    /// <param name="normal">Direction the surface faces.</param>
    /// <param name="grain">Which way the boards run there. Without it they lie.</param>
    public void Add(Vector3 position, Vector3 normal, float size, Color color, Vector3? grain = null)
    {
        if (m_Spacing > 0)
        {
            RemoveAround(position, size * m_Spacing);
        }

        int index = m_Next;
        m_Next = (m_Next + 1) % m_Marks.Length;
        // A quad looks along its positive Z axis.
        Basis basis = Basis.LookingAt(-normal, Mathf.Abs(normal.Y) > 0.9f ? Vector3.Right : Vector3.Up);
        if (m_HasGrain && grain is Vector3 along)
        {
            basis = new Basis(along, normal.Cross(along), normal);
        }

        basis = new Basis(normal, m_HasGrain ? ((GD.Randf() - 0.5f) * 0.12f) + (GD.Randi() % 2 * Mathf.Pi) : GD.Randf() * Mathf.Tau) * basis;
        m_Marks[index] = new Mark(new Transform3D(basis, position + (normal * (Lift + (index % Lifts * 0.0002f)))), size, color, m_Now, m_Now + LifeSeconds);
        Multimesh.VisibleInstanceCount = Math.Max(Multimesh.VisibleInstanceCount, index + 1);
        Show(index, m_GrowSeconds > 0 ? 0.25f : 1);
        Multimesh.SetInstanceColor(index, color);
    }

    /// <summary>All marks that reach into a place.</summary>
    public void Remove(Aabb place)
    {
        for (int i = 0; i < Multimesh.VisibleInstanceCount; i++)
        {
            Mark mark = m_Marks[i];
            if (mark.Size > 0 && place.Grow(mark.Size * 0.35f).HasPoint(mark.Place.Origin))
            {
                Hide(i);
            }
        }
    }

    public void RemoveAround(Vector3 place, float distance)
    {
        for (int i = 0; i < Multimesh.VisibleInstanceCount; i++)
        {
            if (m_Marks[i].Size > 0 && m_Marks[i].Place.Origin.DistanceSquaredTo(place) < distance * distance)
            {
                Hide(i);
            }
        }
    }

    private void Hide(int index)
    {
        m_Marks[index] = m_Marks[index] with { Size = 0, End = double.MinValue };
        Multimesh.SetInstanceTransform(index, new Transform3D(Basis.FromScale(Vector3.One * 0.0001f), m_Marks[index].Place.Origin));
    }

    public void Clear()
    {
        Multimesh.VisibleInstanceCount = 0;
        m_Next = 0;
        Array.Clear(m_Marks);
    }

    public override void _Process(double delta)
    {
        m_Now += delta;
        for (int i = 0; i < Multimesh.VisibleInstanceCount; i++)
        {
            Mark mark = m_Marks[i];
            double left = mark.End - m_Now;
            if (left < -1)
            {
                continue;
            }

            if (left < FadeSeconds)
            {
                Multimesh.SetInstanceColor(i, mark.Color with { A = mark.Color.A * (float)Math.Clamp(left / FadeSeconds, 0, 1) });
            }

            double age = m_Now - mark.Born;
            if (age < m_GrowSeconds + 0.1)
            {
                float share = (float)Math.Clamp(age / m_GrowSeconds, 0, 1);
                Show(i, m_GrowSeconds > 0 ? 0.25f + (0.75f * Mathf.Sqrt(share)) : 1);
            }
        }
    }

    private void Show(int index, float share)
    {
        Mark mark = m_Marks[index];
        Multimesh.SetInstanceTransform(index, new Transform3D(mark.Place.Basis.Scaled(Vector3.One * mark.Size * share), mark.Place.Origin));
    }

    private readonly record struct Mark(Transform3D Place, float Size, Color Color, double Born, double End);
}
