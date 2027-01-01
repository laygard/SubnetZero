using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using SubnetZero.Core;

namespace SubnetZero.Game;

/// <summary>
/// The parts of things that have broken: cut from the model itself, they fly away, fall and stay where they are until the next round.
/// Only for the eye, every player calculates them alone, in the background.
/// </summary>
public sealed partial class ShardPile : Node3D
{
    /// <summary>More than these are never there. The oldest ones leave first.</summary>
    private const int Most = 160;

    /// <summary>The rest of a large explosion comes one picture later.</summary>
    private const int MostPerPicture = 14;

    /// <summary>Shards of a cup are not seen from farther away than this many times their size.</summary>
    private const float SeenSizes = 260;
    private const float SearchMeters = 5;
    private const float LiftMeters = 0.004f;

    /// <param name="Lying">How far it has to sink until nobody sees it.</param>
    private sealed record Flying(MeshInstance3D Node, TumblePath Path, float Lying)
    {
        public float Age { get; set; }
        public bool Rests { get; set; }
        public float RestAge { get; set; }
        public Vector3 End { get; set; }
    }

    private sealed record Batch(DecorInfo Type, List<(ShardCutter.Shard Shard, TumblePath Path)> Parts)
    {
        public int Shown { get; set; }
        public float Age { get; set; }
    }

    private readonly ConcurrentDictionary<string, Lazy<List<ShardCutter.Shard>>> m_Cut = [];
    private readonly Dictionary<(string Model, int Surface), Material> m_Looks = [];
    private readonly List<Task<Batch>> m_Coming = [];
    private readonly List<Batch> m_Ready = [];
    private readonly List<Flying> m_Parts = [];
    private readonly Dictionary<DecorMaterial, StandardMaterial3D> m_Ends = [];
    private readonly Random m_Random = new();
    private ModAssets? m_Assets;

    /// <summary>Whether they stay. Otherwise they sink into the ground soon.</summary>
    public bool Stays { get; set; } = true;

    public int Count => m_Parts.Count;

    /// <summary>Returns false if the model of this thing cannot be cut. Then there are only crumbs.</summary>
    /// <param name="direction">Of what has broken it.</param>
    /// <param name="strength">0 for something that falls apart, 1 for a grenade.</param>
    public bool Break(DecorPiece piece, Vector3 direction, float strength, GameMap map, ModAssets assets)
    {
        if (assets.SourcesOf(piece.Type.Model) is not IReadOnlyList<ShardCutter.Source> sources)
        {
            return false;
        }

        m_Assets = assets;
        DecorInfo type = piece.Type;
        System.Numerics.Vector3 position = piece.Position, center = piece.Center, velocity = piece.Velocity, way = WorldView.ToCore(direction);
        System.Numerics.Quaternion turn = piece.Rotation;
        int seed = m_Random.Next();
        m_Coming.Add(BackgroundWork.Start(() =>
        {
            List<ShardCutter.Shard> shards = m_Cut.GetOrAdd(type.Model, _ => new(() => ShardCutter.Cut(sources, type))).Value;
            var random = new Random(seed);
            var reach = new System.Numerics.Vector3(SearchMeters, 0, SearchMeters);
            var around = new SubnetZero.Core.Aabb(center - reach - new System.Numerics.Vector3(0, 200, 0), center + reach + new System.Numerics.Vector3(0, 3, 0));
            List<TumbleObstacle> solid = [.. map.Boxes.Where(box => box.Bounds.Overlaps(around)).Select(box => TumbleObstacle.Of(box.Bounds))];
            List<(ShardCutter.Shard, TumblePath)> parts = [];
            float kilos = MathF.Max(type.TumbleShape.Kilos, 0.1f);
            foreach (ShardCutter.Shard shard in shards)
            {
                System.Numerics.Vector3 place = position + System.Numerics.Vector3.Transform(WorldView.ToCore(shard.Center), turn);
                System.Numerics.Vector3 away = place - center;
                away = away.LengthSquared() > 0.0001f ? System.Numerics.Vector3.Normalize(away) : System.Numerics.Vector3.UnitY;
                float speed = 0.5f + (1.3f * Next()) + (strength * (1.5f + (2.5f * Next())));
                System.Numerics.Vector3 flies = velocity + (away * speed) + (way * ((0.4f + (3.2f * strength)) * (0.5f + Next()))) + new System.Numerics.Vector3(0, 0.3f + (strength * 1.6f * Next()), 0);
                System.Numerics.Vector3 spin = new System.Numerics.Vector3(Next() - 0.5f, Next() - 0.5f, Next() - 0.5f) * (7 + (18 * strength));
                var shape = new TumbleShape(System.Numerics.Vector3.Max(WorldView.ToCore(shard.Size), new System.Numerics.Vector3(0.03f)), -1, MathF.Max(0.02f, kilos * shard.Share), type.TumbleShape.Bounce, [.. shard.Tips.Select(tip => WorldView.ToCore(tip))]);
                parts.Add((shard, Tumble.Run(shape, place, turn, flies, spin, solid)));
            }

            return new Batch(type, parts);

            float Next() => (float)random.NextDouble();
        }));
        return true;
    }

    public void Clear()
    {
        m_Coming.Clear();
        m_Ready.Clear();
        m_Parts.ForEach(part => part.Node.QueueFree());
        m_Parts.Clear();
    }

    public override void _Process(double delta)
    {
        for (int i = m_Coming.Count - 1; i >= 0; i--)
        {
            if (m_Coming[i].IsCompleted)
            {
                if (m_Coming[i].IsCompletedSuccessfully)
                {
                    m_Ready.Add(m_Coming[i].Result);
                }
                else
                {
                    GD.PushWarning($"{m_Coming[i].Exception?.InnerException?.Message}");
                }

                m_Coming.RemoveAt(i);
            }
        }

        int left = MostPerPicture;
        for (int i = 0; i < m_Ready.Count; i++)
        {
            Batch batch = m_Ready[i];
            batch.Age += (float)delta;
            for (; batch.Shown < batch.Parts.Count && left > 0; left--, batch.Shown++)
            {
                (ShardCutter.Shard shard, TumblePath path) = batch.Parts[batch.Shown];
                Add(batch.Type, shard, path, batch.Age);
            }

            if (batch.Shown == batch.Parts.Count)
            {
                m_Ready.RemoveAt(i--);
            }
        }

        for (int i = m_Parts.Count - 1; i >= 0; i--)
        {
            Flying part = m_Parts[i];
            if (!part.Rests)
            {
                part.Age += (float)delta;
                Place(part);
                if (part.Age >= part.Path.Seconds)
                {
                    part.Rests = true;
                    part.End = part.Node.Position;
                    if (part.Path.IsLost)
                    {
                        Remove(i);
                    }
                }
            }
            else if (!Stays)
            {
                part.RestAge += (float)delta;
                if (Leftovers.IsGoneAt(part.RestAge))
                {
                    Remove(i);
                }
                else if (part.RestAge > Leftovers.Seconds)
                {
                    part.Node.Position = part.End + (Vector3.Down * part.Lying * Leftovers.SunkAt(part.RestAge));
                }
            }
            else if (part.RestAge > 0)
            {
                (part.RestAge, part.Node.Position) = (0, part.End);
            }
        }
    }

    private void Remove(int index)
    {
        m_Parts[index].Node.QueueFree();
        m_Parts.RemoveAt(index);
    }

    private static void Place(Flying part)
    {
        (System.Numerics.Vector3 center, System.Numerics.Quaternion turn) = part.Path.At(part.Age);
        // A flat one would lie exactly in the ground.
        part.Node.Position = WorldView.ToGodot(center) + (Vector3.Up * LiftMeters);
        part.Node.Quaternion = ToGodot(turn);
    }

    private static Quaternion ToGodot(System.Numerics.Quaternion turn) => new Quaternion(turn.X, turn.Y, turn.Z, turn.W).Normalized();

    private void Add(DecorInfo type, ShardCutter.Shard shard, TumblePath path, float age)
    {
        if (m_Parts.Count >= Most)
        {
            Remove(0);
        }

        float size = shard.Size.Length();
        var node = new MeshInstance3D
        {
            Mesh = shard.Shape,
            GIMode = GeometryInstance3D.GIModeEnum.Disabled,
            Layers = WorldView.MovingLayer,
            CastShadow = size < 0.12f ? GeometryInstance3D.ShadowCastingSetting.Off : GeometryInstance3D.ShadowCastingSetting.On,
            VisibilityRangeEnd = Mathf.Clamp(size * SeenSizes, 12, 150),
        };
        for (int i = 0; i < shard.Surfaces.Count; i++)
        {
            node.SetSurfaceOverrideMaterial(i, shard.Surfaces[i] < 0 ? EndOf(type.Kind) : LookOf(type, shard.Surfaces[i]));
        }

        AddChild(node);
        var part = new Flying(node, path, size) { Age = age };
        Place(part);
        m_Parts.Add(part);
    }

    private Material LookOf(DecorInfo type, int surface)
    {
        if (!m_Looks.TryGetValue((type.Model, surface), out Material? look))
        {
            Material? original = m_Assets!.MaterialOf(type.Model, surface);
            System.Numerics.Vector3 half = type.Extent / 2;
            look = original is StandardMaterial3D plain && DamagedSurface.Knows(original)
                ? DamagedSurface.Create(plain, type.Kind, new Godot.Aabb(-WorldView.ToGodot(half), WorldView.ToGodot(half * 2)), 1, part: true) : original ?? EndOf(type.Kind);
            m_Looks[(type.Model, surface)] = look;
        }

        return look;
    }

    private StandardMaterial3D EndOf(DecorMaterial kind)
    {
        if (!m_Ends.TryGetValue(kind, out StandardMaterial3D? material))
        {
            m_Ends[kind] = material = CreateEnd(kind);
        }

        return material;
    }

    private static StandardMaterial3D CreateEnd(DecorMaterial kind) => new() { AlbedoColor = DamagedSurface.RawOf(kind), Roughness = 0.9f, CullMode = BaseMaterial3D.CullModeEnum.Disabled };

    /// <summary>A part of a broken thing from its outside and from its inside, to get the graphics card ready.</summary>
    /// <param name="clear">Looks that damage leaves as they are, see <see cref="DamagedSurface.Knows"/>.</param>
    public static IEnumerable<Node3D> Samples(IEnumerable<Material> clear)
    {
        ArrayMesh shape = ShardCutter.CreateSample();
        using var plain = new StandardMaterial3D();
        yield return new MeshInstance3D { Mesh = shape, MaterialOverride = DamagedSurface.Create(plain, DecorMaterial.Wood, new Godot.Aabb(-Vector3.One, Vector3.One * 2), 0, part: true) };
        yield return new MeshInstance3D { Mesh = shape, MaterialOverride = CreateEnd(DecorMaterial.Wood) };
        foreach (Material look in clear)
        {
            yield return new MeshInstance3D { Mesh = shape, MaterialOverride = look };
        }
    }
}
