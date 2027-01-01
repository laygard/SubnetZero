using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SubnetZero.Core;

namespace SubnetZero.Game;

/// <summary>
/// Empty cases and old magazines on their way to the ground. Only for the eye and the ear: every computer has its own.
/// The nodes of cases are used again, so a long fight does not create new ones.
/// </summary>
public sealed partial class LooseParts : Node3D
{
    private const int MostCases = 400;
    private const int MostMagazines = 6;
    private const float ShortestSeconds = 4;
    private const float MagazineSeconds = 14;
    private const float Gravity = 9.8f;
    private const float SoundDistance = 9;
    private const float SoundPauseSeconds = 0.045f;

    private static readonly string[] m_CaseSounds = ["base:assets/sounds/case_1.wav", "base:assets/sounds/case_2.wav", "base:assets/sounds/case_3.wav"];
    private static readonly string[] m_ShellSounds = ["base:assets/sounds/case_shell_1.wav", "base:assets/sounds/case_shell_2.wav"];
    private static readonly string[] m_MagazineSounds = ["base:assets/sounds/magazine_falls_1.wav", "base:assets/sounds/magazine_falls_2.wav"];

    private static readonly StandardMaterial3D m_Brass = new() { AlbedoColor = new Color(0.86f, 0.62f, 0.24f), Metallic = 0.9f, Roughness = 0.3f };
    private static readonly StandardMaterial3D m_Aluminium = new() { AlbedoColor = new Color(0.62f, 0.63f, 0.62f), Metallic = 0.85f, Roughness = 0.42f };
    private static readonly StandardMaterial3D m_Olive = new() { AlbedoColor = new Color(0.2f, 0.24f, 0.12f), Roughness = 0.55f };
    private static readonly StandardMaterial3D m_Gold = new() { AlbedoColor = new Color(0.8f, 0.6f, 0.2f), Metallic = 0.7f, Roughness = 0.35f };
    private static readonly StandardMaterial3D m_Plastic = new() { AlbedoColor = new Color(0.62f, 0.07f, 0.05f), Roughness = 0.5f };

    private static readonly Dictionary<CaseKind, Mesh> m_Meshes = new()
    {
        [CaseKind.Pistol] = Tube(0.0052f, 0.0048f, 0.021f, m_Brass),
        [CaseKind.Rifle] = Tube(0.0058f, 0.0042f, 0.043f, m_Brass),
        [CaseKind.Large] = Tube(0.0072f, 0.005f, 0.06f, m_Brass),
        [CaseKind.Shell] = Turned(m_Plastic, (-0.031f, 0), (-0.031f, 0.0098f), (0.029f, 0.0098f), (0.0304f, 0.0091f), (0.031f, 0.0078f), (0.0296f, 0.0062f), (0.029f, 0)),
    };

    private static readonly Mesh m_ShellBase = Turned(m_Brass, (-0.0072f, 0), (-0.0072f, 0.0036f), (-0.0066f, 0.0037f), (-0.0066f, 0.011f), (-0.0052f, 0.011f), (-0.0052f, 0.0102f), (0.0074f, 0.0102f), (0.0074f, 0.0098f));

    private readonly Action<Vector3, IReadOnlyList<string>, float> m_Play;
    private readonly List<Loose> m_Cases = [];

    /// <summary>How long cases stay, chosen by the player.</summary>
    public float CaseSeconds
    {
        get;
        set
        {
            if (field == value)
            {
                return;
            }

            field = value;
            m_Cases.ForEach(item => item.Seconds = MathF.Min(item.Seconds, ShortestSeconds + value));
            m_Magazines.ForEach(item => item.Seconds = MathF.Min(item.Seconds, MagazineStay));
        }
    } = 60;

    /// <summary>Magazines never stay longer than cases.</summary>
    private float MagazineStay => MathF.Min(MagazineSeconds, ShortestSeconds + CaseSeconds);

    private readonly List<Loose> m_Magazines = [];
    private readonly List<(WeaponModel Model, Loose Case, Vector3 Carried, float Left, float Aimed)> m_Waiting = [];
    private int m_NextCase;
    private float m_SoundPause;

    /// <param name="play">Plays one of several files at a place, up to a distance.</param>
    public LooseParts(Action<Vector3, IReadOnlyList<string>, float> play)
    {
        m_Play = play;
    }

    /// <summary>Everything falls onto the surfaces of this map.</summary>
    public GameMap? Map { get; set; }

    /// <summary>A mesh of one cartridge, for hands that put it into a weapon.</summary>
    public static MeshInstance3D CreateCartridge(CaseKind kind)
    {
        var node = new MeshInstance3D { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        var foot = new MeshInstance3D { Name = "foot", Mesh = m_ShellBase, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        node.AddChild(foot);
        Dress(node, kind);
        return node;
    }

    /// <summary>Length of a grenade for the launcher.</summary>
    public const float GrenadeLength = 0.072f;

    /// <summary>A grenade for the launcher: a case of aluminium with its rim, a body with a groove and a golden tip. It stands along Y like a cartridge.</summary>
    public static Node3D CreateGrenade()
    {
        // The outlines below are those of a real one, the chambers of the launcher are a little smaller.
        var node = new Node3D { Scale = Vector3.One * (GrenadeLength / 0.09f) };
        foreach (Mesh mesh in new[]
        {
            Turned(m_Aluminium, (-0.0441f, 0), (-0.0441f, 0.0042f), (-0.045f, 0.0046f), (-0.045f, 0.0195f), (-0.0425f, 0.0195f), (-0.0425f, 0.0178f), (-0.041f, 0.0178f), (-0.039f, 0.0187f), (0.001f, 0.0187f), (0.002f, 0.0182f)),
            Turned(m_Olive, (0.001f, 0.018f), (0.006f, 0.018f), (0.0068f, 0.0172f), (0.0088f, 0.0172f), (0.0096f, 0.018f), (0.021f, 0.018f), (0.0245f, 0.0172f), (0.0275f, 0.0156f)),
            Turned(m_Gold, (0.0272f, 0.0158f), (0.0285f, 0.0155f), (0.033f, 0.0143f), (0.037f, 0.0124f), (0.0405f, 0.0098f), (0.043f, 0.0066f), (0.0445f, 0.0033f), (0.045f, 0)),
        })
        {
            node.AddChild(new MeshInstance3D { Mesh = mesh, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        }

        return node;
    }

    /// <summary>One of everything that falls out of weapons, to get the graphics card ready.</summary>
    public static IEnumerable<Node3D> Samples()
    {
        foreach (CaseKind kind in m_Meshes.Keys)
        {
            yield return CreateCartridge(kind);
        }

        // Only now, or nobody would free it if the game closes before.
        yield return CreateGrenade();
    }

    /// <summary>One case leaves the weapon at its right side, as soon as the weapon opens.</summary>
    /// <param name="carried">Speed of the one who shoots.</param>
    /// <param name="aimed">0 to 1, how far the weapon is in front of the own eye. The case then flies away from it to the side and ahead.</param>
    public void Eject(WeaponModel model, CaseKind kind, Vector3 carried, float aimed = 0)
    {
        if (kind == CaseKind.None)
        {
            return;
        }

        Loose item = TakeCase(kind);
        item.Node.Visible = false;
        m_Waiting.Add((model, item, carried, model.EjectDelay, aimed));
    }

    /// <summary>All cases at once, out of an opened weapon. Its sound for reloading already lets them fall.</summary>
    public void Pour(CaseKind kind, int count, Vector3 from, Vector3 direction)
    {
        for (int i = 0; i < count; i++)
        {
            Loose item = TakeCase(kind);
            Start(item, from + (Scatter() * 0.02f), RandomTurn(), (direction * (0.8f + (GD.Randf() * 0.5f))) + (Scatter() * 0.35f));
            item.IsSilent = true;
        }
    }

    /// <summary>Takes over a node, for example a copy of an empty magazine.</summary>
    /// <param name="center">Middle of the node in its own space.</param>
    public void Drop(Node3D part, Transform3D place, Vector3 center, float height, Vector3 velocity)
    {
        if (m_Magazines.Count >= MostMagazines)
        {
            m_Magazines[0].Node.QueueFree();
            m_Magazines.RemoveAt(0);
        }

        // The model turns around its middle and not around the grip of the weapon it came from.
        var holder = new Node3D();
        AddChild(holder);
        holder.AddChild(part);
        part.Transform = new Transform3D(Basis.Identity, -center);
        part.Visible = true;
        var item = new Loose(holder) { HalfHeight = height, Seconds = MagazineStay, Sounds = m_MagazineSounds, Volume = 14 };
        m_Magazines.Add(item);
        Start(item, place * center, place.Basis.Orthonormalized(), velocity);
        item.Spin = Scatter() * 3;
    }

    public void Clear()
    {
        m_Waiting.Clear();
        foreach (Loose item in m_Cases)
        {
            (item.Node.Visible, item.IsMoving, item.Age) = (false, false, float.MaxValue);
        }

        m_Magazines.ForEach(item => item.Node.QueueFree());
        m_Magazines.Clear();
    }

    public override void _Process(double delta)
    {
        float seconds = (float)delta;
        m_SoundPause -= seconds;
        for (int i = m_Waiting.Count - 1; i >= 0; i--)
        {
            (WeaponModel model, Loose item, Vector3 carried, float left, float aimed) = m_Waiting[i];
            if (left > seconds)
            {
                m_Waiting[i] = (model, item, carried, left - seconds, aimed);
                continue;
            }

            m_Waiting.RemoveAt(i);
            // Somebody may have changed the weapon or left in the meantime.
            if (IsInstanceValid(model) && model.IsInsideTree() && !model.IsQueuedForDeletion())
            {
                Basis turn = model.GlobalBasis.Orthonormalized();
                Vector3 speed = (turn.X * (1.7f + (GD.Randf() * 0.7f) + (aimed * 0.6f))) + (turn.Y * (1.1f + (GD.Randf() * 0.6f)) * (1 - (aimed * 0.4f))) + (turn.Z * (0.2f + (GD.Randf() * 0.4f) - (aimed * 1.4f)));
                // The case lies along the barrel. A cylinder stands along Y.
                Start(item, model.ToGlobal(model.EjectPoint), turn * new Basis(Vector3.Right, -Mathf.Pi / 2), speed + carried);
            }
        }

        foreach (Loose item in m_Cases)
        {
            Update(item, seconds);
        }

        for (int i = m_Magazines.Count - 1; i >= 0; i--)
        {
            if (!Update(m_Magazines[i], seconds))
            {
                m_Magazines[i].Node.QueueFree();
                m_Magazines.RemoveAt(i);
            }
        }
    }

    private static Mesh Tube(float bottom, float top, float height, Material material) =>
        new CylinderMesh { BottomRadius = bottom, TopRadius = top, Height = height, RadialSegments = 20, Rings = 1, Material = material };

    /// <summary>A round body around Y. Edges stay sharp where its outline bends by more than 35 degrees.</summary>
    /// <param name="outline">Height and radius, from the lower end to the upper one.</param>
    private static ArrayMesh Turned(Material material, params (float Height, float Radius)[] outline)
    {
        const int Sides = 32;
        var tool = new SurfaceTool();
        tool.Begin(Mesh.PrimitiveType.Triangles);
        tool.SetMaterial(material);
        Vector2 Normal(int i) => i < 0 || i > outline.Length - 2 ? Vector2.Zero : new Vector2(outline[i + 1].Height - outline[i].Height, outline[i].Radius - outline[i + 1].Radius).Normalized();
        for (int i = 0; i < outline.Length - 1; i++)
        {
            Vector2 own = Normal(i);
            Vector2 Soft(Vector2 other) => own.Dot(other) > 0.82f ? (own + other).Normalized() : own;
            (Vector2 lower, Vector2 upper) = (Soft(Normal(i - 1)), Soft(Normal(i + 1)));
            void Add(int end, int side)
            {
                (float sin, float cos) = MathF.SinCos(side * MathF.Tau / Sides);
                Vector2 normal = end == 0 ? lower : upper;
                tool.SetNormal(new Vector3(cos * normal.X, normal.Y, sin * normal.X));
                tool.AddVertex(new Vector3(cos * outline[i + end].Radius, outline[i + end].Height, sin * outline[i + end].Radius));
            }

            for (int side = 0; side < Sides; side++)
            {
                Add(0, side);
                Add(0, side + 1);
                Add(1, side + 1);
                Add(0, side);
                Add(1, side + 1);
                Add(1, side);
            }
        }

        return tool.Commit();
    }

    private static void Dress(MeshInstance3D node, CaseKind kind)
    {
        node.Mesh = m_Meshes.GetValueOrDefault(kind, m_Meshes[CaseKind.Rifle]);
        MeshInstance3D foot = node.GetNode<MeshInstance3D>("foot");
        foot.Visible = kind == CaseKind.Shell;
        foot.Position = new Vector3(0, -0.026f, 0);
    }

    private Loose TakeCase(CaseKind kind)
    {
        if (m_Cases.Count < MostCases)
        {
            MeshInstance3D created = CreateCartridge(kind);
            created.Visible = false;
            AddChild(created);
            m_Cases.Add(new Loose(created));
            m_NextCase = m_Cases.Count - 1;
        }

        // The oldest one is used again.
        Loose item = m_Cases[m_NextCase];
        m_NextCase = (m_NextCase + 1) % MostCases;
        m_Waiting.RemoveAll(waiting => waiting.Case == item);
        Dress((MeshInstance3D)item.Node, kind);
        item.HalfHeight = kind == CaseKind.Shell ? 0.011f : 0.006f;
        item.Seconds = ShortestSeconds + CaseSeconds;
        item.Sounds = kind == CaseKind.Shell ? m_ShellSounds : m_CaseSounds;
        item.Volume = SoundDistance;
        item.IsMoving = false;
        return item;
    }

    private static void Start(Loose item, Vector3 place, Basis turn, Vector3 velocity)
    {
        item.Node.GlobalTransform = new Transform3D(turn, place);
        item.Node.Visible = true;
        item.Velocity = velocity;
        item.Spin = new Vector3(GD.Randf() - 0.5f, GD.Randf() - 0.5f, GD.Randf() - 0.5f) * 34;
        item.Age = 0;
        item.IsMoving = true;
        item.IsSilent = false;
    }

    /// <summary>Returns false when its time is over.</summary>
    private bool Update(Loose item, float delta)
    {
        if (!item.Node.Visible)
        {
            return false;
        }

        item.Age += delta;
        if (item.Age > item.Seconds)
        {
            item.Node.Visible = false;
            item.IsMoving = false;
            return false;
        }

        if (!item.IsMoving)
        {
            return true;
        }

        item.Velocity += Vector3.Down * Gravity * delta;
        Vector3 way = item.Velocity * delta;
        float length = way.Length();
        Vector3 from = item.Node.GlobalPosition;
        if (length > 0.00001f && Map?.FirstHit(ToCore(from), ToCore(way / length), length + item.HalfHeight) is (float distance, System.Numerics.Vector3 side))
        {
            Bounce(item, from + (way / length * Mathf.Max(0, distance - item.HalfHeight)), WorldView.ToGodot(side));
        }
        else
        {
            item.Node.GlobalPosition = from + way;
        }

        if (item.IsMoving && item.Spin.LengthSquared() > 0.0001f)
        {
            item.Node.GlobalBasis = (new Basis(item.Spin.Normalized(), item.Spin.Length() * delta) * item.Node.GlobalBasis).Orthonormalized();
        }

        return true;
    }

    private void Bounce(Loose item, Vector3 place, Vector3 side)
    {
        float speed = -item.Velocity.Dot(side);
        item.Node.GlobalPosition = place;
        if (!item.IsSilent && speed > 0.7f && m_SoundPause <= 0)
        {
            // The recording contains the next jumps, too.
            item.IsSilent = true;
            m_SoundPause = SoundPauseSeconds;
            m_Play(place, item.Sounds, item.Volume);
        }

        Vector3 along = item.Velocity + (side * speed);
        item.Velocity = (along * 0.62f) + (side * speed * 0.36f);
        item.Spin = (item.Spin * 0.5f) + (Scatter() * speed * 5);
        if (side.Y > 0.7f && speed < 0.65f)
        {
            // Lies flat from now on.
            item.IsMoving = false;
            item.Node.GlobalBasis = new Basis(Vector3.Up, GD.Randf() * Mathf.Tau) * new Basis(Vector3.Right, Mathf.Pi / 2);
        }
    }

    private static Vector3 Scatter() => new((GD.Randf() * 2) - 1, (GD.Randf() * 2) - 1, (GD.Randf() * 2) - 1);

    private static Basis RandomTurn() => Basis.FromEuler(Scatter() * Mathf.Pi);

    private static System.Numerics.Vector3 ToCore(Vector3 value) => new(value.X, value.Y, value.Z);

    private sealed class Loose(Node3D node)
    {
        public readonly Node3D Node = node;
        public Vector3 Velocity;
        public Vector3 Spin;
        public float Age;
        public float Seconds;
        public float HalfHeight;
        public float Volume;
        public bool IsMoving;
        public bool IsSilent;
        public IReadOnlyList<string> Sounds = [];
    }
}
