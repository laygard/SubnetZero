using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SubnetZero.Core;

namespace SubnetZero.Game;

/// <summary>
/// Draws the loose decoration and the parts that fly around when something breaks.
/// Every piece is a normal copy of its model, just like a disguised player. Any trick to save work, such as hiding small
/// things far away, would show in Prop Hunt who is real.
/// </summary>
public sealed partial class DecorView : Node3D
{
    private const double DebrisSeconds = 1.3;
    private const int MaxBursts = 24;
    public const double WeightPerPiece = 15_000;

    private sealed class Shown(DecorPiece piece, Node3D node)
    {
        public DecorPiece Piece { get; } = piece;
        public Node3D Node { get; } = node;
        public System.Numerics.Vector3 Position { get; set; } = piece.Position;
        public System.Numerics.Quaternion Turn { get; set; } = piece.Rotation;
        public bool WasPushed { get; set; } = piece.WasPushed;
        public bool Moves { get; set; }
        public int Wear { get; set; }
        public float Damage { get; set; }

        /// <summary>The materials it has now and those it had before it was damaged.</summary>
        public List<(MeshInstance3D Mesh, int Surface, Material? Before, ShaderMaterial Look, Transform3D ToShape)> Looks { get; } = [];
        public double HeardFrom { get; set; } = -1;
        public int Heard { get; set; }
    }

    private readonly List<Shown> m_Shown = [];
    private readonly List<(Node3D Node, double Left)> m_Bursts = [];
    private readonly Dictionary<string, StandardMaterial3D> m_Materials = [];
    private static readonly StringName m_LayersName = "layers";
    private DecorField? m_Field;
    private int m_Version;

    /// <summary>Something hits the ground or a wall while it falls.</summary>
    public event Action<DecorPiece, TumbleImpact>? Landed;

    /// <summary>It cannot get any worse, but stays there.</summary>
    public event Action<DecorPiece>? Ruined;

    /// <summary>In modes in which nothing moves, things are part of the light around them for good.</summary>
    public bool IsStill { get; set; }

    public static string SoundOf(DecorInfo type) => $"base:assets/sounds/break_{type.Material}.wav";

    /// <summary>Large things are heard from farther away.</summary>
    public static float DistanceOf(DecorInfo type) => 18 + (EdgeOf(type) * 30);

    /// <summary>Follows what the client knows. Does nothing as long as nothing changes.</summary>
    public void ShowField(DecorField field, ModAssets assets)
    {
        if (m_Field != field || m_Version != field.Version)
        {
            foreach (LoadStep _ in Build(field, assets, null))
            {
            }
        }
    }

    /// <summary>The same in small steps, while loading.</summary>
    public IEnumerable<LoadStep> Build(DecorField field, ModAssets assets, LoadingJob? job)
    {
        if (m_Field != field)
        {
            m_Settled.Clear();
        }

        m_Field = field;
        m_Version = field.Version;
        while (m_Shown.Count > field.Count)
        {
            RemoveLast();
        }

        for (int i = 0; i < field.Count; i++)
        {
            if (i < m_Shown.Count && m_Shown[i].Piece != field[i])
            {
                // Another map, or other things from a script. What comes after it does not fit any more, either.
                while (m_Shown.Count > i)
                {
                    RemoveLast();
                }
            }

            if (i == m_Shown.Count)
            {
                Node3D node = Create(field[i], assets, !IsStill && (field[i].Type.CanMove || (field.HasWater && field[i].Type.Floats > 0)));
                AddChild(node);
                m_Shown.Add(new Shown(field[i], node));
            }

            m_Shown[i].Node.Visible = !field[i].Gone;
            job?.Finish(WeightPerPiece);
            yield return LoadStep.Next;
        }
    }

    /// <summary>Once for every picture, after the field has moved what floats or falls.</summary>
    /// <param name="seconds">On the clock of the server.</param>
    public void ShowChanges(double seconds)
    {
        for (int i = 0; i < m_Shown.Count; i++)
        {
            Shown shown = m_Shown[i];
            DecorPiece piece = shown.Piece;
            if (piece.Gone)
            {
                continue;
            }

            bool moves = piece.Afloat || piece.IsMoving;
            if (moves != shown.Moves)
            {
                shown.Moves = moves;
                HoldBackLamps(shown.Node, !moves);
            }

            if (moves || shown.Position != piece.Position || shown.Turn != piece.Rotation || shown.WasPushed != piece.WasPushed)
            {
                Place(shown);
            }

            if (shown.Wear != piece.Wear)
            {
                ShowWear(shown);
            }

            if (piece.IsMoving)
            {
                Listen(shown, seconds);
            }
        }
    }

    /// <summary>Calls out when something hits the ground on its way.</summary>
    private void Listen(Shown shown, double seconds)
    {
        DecorPiece piece = shown.Piece;
        if (shown.HeardFrom != piece.PushedAt)
        {
            (shown.HeardFrom, shown.Heard) = (piece.PushedAt, 0);
        }

        for (; shown.Heard < piece.Impacts.Count && piece.PushedAt + piece.Impacts[shown.Heard].Seconds <= seconds; shown.Heard++)
        {
            // Whoever joins or comes back from a menu does not hear everything at once.
            if (seconds - piece.PushedAt - piece.Impacts[shown.Heard].Seconds < 0.25)
            {
                Landed?.Invoke(piece, piece.Impacts[shown.Heard]);
            }
        }
    }

    /// <summary>Holes, dents and cracks. Only what is damaged has a material of its own.</summary>
    private void ShowWear(Shown shown)
    {
        DecorPiece piece = shown.Piece;
        if (piece.Damage >= 1 && shown.Damage is > 0 and < 1)
        {
            Ruined?.Invoke(piece);
        }

        (shown.Wear, shown.Damage) = (piece.Wear, piece.Damage);
        if (piece.Damage <= 0 && piece.Hits.Count == 0)
        {
            foreach ((MeshInstance3D mesh, int surface, Material? before, _, _) in shown.Looks)
            {
                mesh.SetSurfaceOverrideMaterial(surface, before);
            }

            shown.Looks.Clear();
            return;
        }

        if (shown.Looks.Count == 0)
        {
            float seed = GD.Randf() * 50;
            foreach (MeshInstance3D mesh in ModAssets.FindAll<MeshInstance3D>(shown.Node).Where(mesh => mesh.Mesh is not null && mesh.MaterialOverride is null))
            {
                Transform3D toShape = ToRoot(mesh, shown.Node).AffineInverse();
                for (int i = 0; i < mesh.Mesh.GetSurfaceCount(); i++)
                {
                    if (mesh.GetActiveMaterial(i) is StandardMaterial3D original && DamagedSurface.Knows(original))
                    {
                        ShaderMaterial look = DamagedSurface.Create(original, piece.Type.Kind, mesh.Mesh.GetAabb(), seed);
                        shown.Looks.Add((mesh, i, mesh.GetSurfaceOverrideMaterial(i), look, toShape));
                        mesh.SetSurfaceOverrideMaterial(i, look);
                    }
                }
            }
        }

        foreach ((_, _, _, ShaderMaterial look, Transform3D toShape) in shown.Looks)
        {
            DamagedSurface.Show(look, piece.Hits, piece.Damage, toShape);
        }
    }

    internal static Transform3D ToRoot(Node3D node, Node3D root)
    {
        Transform3D place = Transform3D.Identity;
        for (Node3D? here = node; here is not null && here != root; here = here.GetParent() as Node3D)
        {
            place = here.Transform * place;
        }

        return place;
    }

    /// <summary>
    /// A tiny damaged thing in front of the camera while the map is loading, so that the first shot at a thing does not have to wait for its shader.
    /// </summary>
    public static MeshInstance3D CreateSample()
    {
        var plain = new StandardMaterial3D();
        var shape = new BoxMesh { Size = Vector3.One * 0.004f, Material = DamagedSurface.Create(plain, DecorMaterial.Metal, new Godot.Aabb(-Vector3.One, Vector3.One * 2), 0) };
        return new MeshInstance3D { Mesh = shape, Layers = WorldView.MovingLayer };
    }

    /// <summary>A single chip, for the same reason.</summary>
    public static CpuParticles3D CreateDebrisSample() => new()
    {
        Amount = 1,
        Mesh = new BoxMesh { Size = Vector3.One * 0.004f, Material = new StandardMaterial3D { CullMode = BaseMaterial3D.CullModeEnum.Disabled } },
        CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
    };

    /// <summary>
    /// Whatever moves in the light of a lamp makes the engine draw the shadows of that lamp again in every picture. So things
    /// throw no shadow there as long as they float, only in the sun.
    /// </summary>
    internal static void HoldBackLamps(Node3D node, bool on)
    {
        foreach (MeshInstance3D mesh in ModAssets.FindAll<MeshInstance3D>(node).Concat(node is MeshInstance3D self ? [self] : []).ToList())
        {
            if (on && mesh.HasMeta(m_LayersName))
            {
                mesh.Layers = mesh.GetMeta(m_LayersName).AsUInt32();
            }
            else if (!on)
            {
                mesh.SetMeta(m_LayersName, mesh.Layers);
                mesh.Layers = mesh.Layers == WorldView.LampLayer ? 0 : WorldView.MovingLayer;
            }
        }
    }

    /// <summary>The windows of vehicles go down with them when a tire has no air.</summary>
    private readonly Dictionary<DecorPiece, Transform3D> m_Settled = [];

    /// <param name="change">From where the server knows them to where they are seen.</param>
    public void Settle(IEnumerable<DecorPiece> panes, Transform3D change)
    {
        foreach (DecorPiece pane in panes)
        {
            m_Settled[pane] = change;
            if (m_Shown.Find(shown => shown.Piece == pane) is Shown shown)
            {
                Place(shown);
            }
        }
    }

    private void Place(Shown shown)
    {
        (shown.Position, shown.Turn, shown.WasPushed) = (shown.Piece.Position, shown.Piece.Rotation, shown.Piece.WasPushed);
        Place(shown.Node, shown.Piece);
        if (m_Settled.TryGetValue(shown.Piece, out Transform3D change))
        {
            shown.Node.Transform = change * shown.Node.Transform;
        }
    }

    private static void Place(Node3D node, DecorPiece piece)
    {
        System.Numerics.Quaternion turn = piece.Rotation;
        // Only where the map has put it, the ground is a little lower than the collision.
        node.Position = WorldView.ToGodot(piece.Position) - new Vector3(0, piece.Afloat || piece.WasPushed ? 0 : piece.Sink, 0);
        node.Quaternion = new Quaternion(turn.X, turn.Y, turn.Z, turn.W);
    }

    /// <param name="few">Only crumbs, because there are real parts as well.</param>
    /// <summary>Returns false if so much is flying around already that one more would not be noticed.</summary>
    public bool Burst(DecorPiece piece, Vector3 direction, bool few = false)
    {
        if (m_Bursts.Count >= MaxBursts)
        {
            return false;
        }

        Vector3 half = WorldView.ToGodot(piece.Type.Extent) / 2;
        float sine = Mathf.Abs(Mathf.Sin(piece.Yaw));
        float cosine = Mathf.Abs(Mathf.Cos(piece.Yaw));
        (int amount, Vector3 shape) = PartsOf(piece.Type.Kind);
        var parts = new CpuParticles3D
        {
            Position = WorldView.ToGodot(piece.Center),
            Amount = few ? Math.Max(4, amount / 2) : amount,
            Lifetime = DebrisSeconds,
            OneShot = true,
            Explosiveness = 1,
            Emitting = true,
            EmissionShape = CpuParticles3D.EmissionShapeEnum.Box,
            EmissionBoxExtents = new Vector3((cosine * half.X) + (sine * half.Z), half.Y, (sine * half.X) + (cosine * half.Z)) * 0.8f,
            Direction = ((direction * 0.7f) + (Vector3.Up * 0.5f)).Normalized(),
            Spread = 60,
            InitialVelocityMin = 1,
            InitialVelocityMax = 4,
            Gravity = new Vector3(0, -9, 0),
            AngleMin = 0,
            AngleMax = 360,
            AngularVelocityMin = -400,
            AngularVelocityMax = 400,
            ParticleFlagRotateY = true,
            ScaleAmountMin = 0.35f,
            ScaleAmountMax = 1.2f,
            Mesh = new BoxMesh { Size = shape * EdgeOf(piece.Type) * (few ? 0.5f : 1), Material = MaterialOf(piece.Type) },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(parts);
        m_Bursts.Add((parts, DebrisSeconds + 0.2));
        return true;
    }

    public override void _Process(double delta)
    {
        for (int i = m_Bursts.Count - 1; i >= 0; i--)
        {
            (Node3D node, double left) = m_Bursts[i];
            if (left <= delta)
            {
                node.QueueFree();
                m_Bursts.RemoveAt(i);
            }
            else
            {
                m_Bursts[i] = (node, left - delta);
            }
        }
    }

    private static Node3D Create(DecorPiece piece, ModAssets assets, bool moves)
    {
        Vector3 size = WorldView.ToGodot(piece.Type.Extent);
        Node3D node;
        if (assets.CreateModel(piece.Type.Model, keepsShapes: piece.Type.IsLoose) is Node3D model)
        {
            node = model;
        }
        else
        {
            // A broken file still gives something to see. The origin is on the ground.
            node = new Node3D();
            node.AddChild(new MeshInstance3D
            {
                Mesh = new BoxMesh { Size = size },
                Position = new Vector3(0, size.Y / 2, 0),
                MaterialOverride = new StandardMaterial3D { AlbedoColor = ColorOf(piece.Type), Roughness = 0.7f },
            });
        }

        if (piece.Type.Outside is not null)
        {
            // Every car has many windows, and their shadow would hardly be seen.
            foreach (MeshInstance3D pane in ModAssets.FindAll<MeshInstance3D>(node))
            {
                pane.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
            }
        }

        LampCasters.Prepare(node);
        if (moves)
        {
            // Otherwise the light of the surroundings would always keep it at its first place.
            foreach (MeshInstance3D mesh in ModAssets.FindAll<MeshInstance3D>(node).Where(mesh => mesh.GIMode == GeometryInstance3D.GIModeEnum.Static))
            {
                mesh.GIMode = GeometryInstance3D.GIModeEnum.Dynamic;
            }
        }

        Place(node, piece);
        return node;
    }

    /// <summary>Side of a cube with the same volume, within limits.</summary>
    private static float EdgeOf(DecorInfo type)
    {
        System.Numerics.Vector3 size = type.Extent;
        return Mathf.Clamp(MathF.Cbrt(size.X * size.Y * size.Z), 0.08f, 0.8f);
    }

    /// <summary>How many parts, and their shape compared to the whole thing.</summary>
    /// <summary>What stays on the ground: number of pieces, size of the largest and color.</summary>
    public static (int Amount, Vector3 Shape, Color Color) RemainsOf(DecorInfo type)
    {
        (int amount, Vector3 shape) = PartsOf(type.Kind);
        return (amount / 2, shape * EdgeOf(type), ColorOf(type));
    }

    private static (int Amount, Vector3 Shape) PartsOf(DecorMaterial kind) => kind switch
    {
        DecorMaterial.Wood => (20, new Vector3(0.09f, 0.05f, 0.42f)),
        DecorMaterial.Metal => (14, new Vector3(0.24f, 0.04f, 0.2f)),
        DecorMaterial.Glass => (34, new Vector3(0.13f, 0.02f, 0.1f)),
        DecorMaterial.Ceramic => (22, new Vector3(0.17f, 0.07f, 0.14f)),
        DecorMaterial.Cardboard => (16, new Vector3(0.34f, 0.015f, 0.26f)),
        DecorMaterial.Plant => (30, new Vector3(0.07f, 0.01f, 0.24f)),
        _ => (18, new Vector3(0.2f, 0.05f, 0.16f)),
    };

    private static Color ColorOf(DecorInfo type)
    {
        Color usual = type.Kind switch
        {
            DecorMaterial.Wood => new Color(0.5f, 0.34f, 0.2f),
            DecorMaterial.Metal => new Color(0.5f, 0.5f, 0.52f),
            DecorMaterial.Glass => new Color(0.6f, 0.72f, 0.74f),
            DecorMaterial.Ceramic => new Color(0.82f, 0.79f, 0.72f),
            DecorMaterial.Cardboard => new Color(0.63f, 0.47f, 0.3f),
            DecorMaterial.Plant => new Color(0.2f, 0.38f, 0.14f),
            _ => new Color(0.3f, 0.32f, 0.35f),
        };
        return type.Color is string own ? Color.FromString(own, usual) : usual;
    }

    private StandardMaterial3D MaterialOf(DecorInfo type)
    {
        if (!m_Materials.TryGetValue(type.Id, out StandardMaterial3D? material))
        {
            m_Materials[type.Id] = material = new StandardMaterial3D
            {
                AlbedoColor = ColorOf(type),
                Roughness = type.Kind is DecorMaterial.Glass or DecorMaterial.Ceramic ? 0.2f : 0.75f,
                Metallic = type.Kind == DecorMaterial.Metal ? 0.5f : 0,
                CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            };
        }

        return material;
    }

    private void RemoveLast()
    {
        m_Shown[^1].Node.QueueFree();
        m_Shown.RemoveAt(m_Shown.Count - 1);
    }
}
