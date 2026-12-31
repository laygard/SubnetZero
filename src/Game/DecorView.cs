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

    private readonly List<(DecorPiece Piece, Node3D Node)> m_Shown = [];
    private readonly List<(Node3D Node, double Left)> m_Bursts = [];
    private readonly Dictionary<string, StandardMaterial3D> m_Materials = [];
    private static readonly StringName m_LayersName = "layers";
    private readonly HashSet<DecorPiece> m_Afloat = [];
    private DecorField? m_Field;
    private int m_Version;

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
                Node3D node = Create(field[i], assets, field.HasWater);
                AddChild(node);
                m_Shown.Add((field[i], node));
            }

            m_Shown[i].Node.Visible = !field[i].Gone;
            job?.Finish(WeightPerPiece);
            yield return LoadStep.Next;
        }
    }

    /// <summary>Once for every picture, after the field has moved what floats.</summary>
    public void ShowFloating()
    {
        foreach (int index in m_Field?.Floating ?? [])
        {
            if (index >= m_Shown.Count)
            {
                continue;
            }

            (DecorPiece piece, Node3D node) = m_Shown[index];
            bool moved = m_Afloat.Contains(piece);
            if (!piece.Afloat && !moved)
            {
                continue;
            }

            if (piece.Afloat != moved)
            {
                HoldBackLamps(node, !piece.Afloat);
                _ = piece.Afloat ? m_Afloat.Add(piece) : m_Afloat.Remove(piece);
            }

            Place(node, piece);
        }
    }

    /// <summary>
    /// Whatever moves in the light of a lamp makes the engine draw the shadows of that lamp again in every picture. So things
    /// throw no shadow there as long as they float, only in the sun.
    /// </summary>
    private static void HoldBackLamps(Node3D node, bool on)
    {
        foreach (MeshInstance3D mesh in ModAssets.FindAll<MeshInstance3D>(node))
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

    private static void Place(Node3D node, DecorPiece piece)
    {
        System.Numerics.Quaternion turn = piece.Rotation;
        node.Position = WorldView.ToGodot(piece.Position) - new Vector3(0, piece.Afloat ? 0 : piece.Sink, 0);
        node.Quaternion = new Quaternion(turn.X, turn.Y, turn.Z, turn.W);
    }

    /// <summary>Returns false if so much is flying around already that one more would not be noticed.</summary>
    public bool Burst(DecorPiece piece, Vector3 direction)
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
            Amount = amount,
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
            Mesh = new BoxMesh { Size = shape * EdgeOf(piece.Type), Material = MaterialOf(piece.Type) },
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

    private static Node3D Create(DecorPiece piece, ModAssets assets, bool water)
    {
        Vector3 size = WorldView.ToGodot(piece.Type.Extent);
        Node3D node;
        if (assets.CreateModel(piece.Type.Model) is Node3D model)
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
        if (water && piece.Type.Floats > 0)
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
        m_Afloat.Remove(m_Shown[^1].Piece);
        m_Shown[^1].Node.QueueFree();
        m_Shown.RemoveAt(m_Shown.Count - 1);
    }
}
