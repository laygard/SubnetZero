using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using SubnetZero.Core;
using Flat = System.Numerics.Vector2;

namespace SubnetZero.Game;

/// <summary>
/// All glass of a map that can break. Whole sheets are drawn together at once. A sheet with cracks or an empty frame is a small
/// mesh of its own, and its shards are one more, which stay on the ground until the next round or only for a moment.
/// </summary>
public sealed partial class GlassPanes : Node3D
{
    private const double StrikeMilliseconds = 2;

    private const int MaxHits = 4;
    private const int MaxHeaps = 60;
    private const int MaxShards = 170;
    private const float ShardLength = 0.21f;
    internal const float RoomWidth = 4.4f;
    internal const float RoomHeight = 3.2f;

    /// <summary>Nobody sees single shards from farther away.</summary>
    private const float HeapDistance = 55;

    /// <summary>Shards lie flat, so this hides all of them.</summary>
    private const float SinkDepth = 0.05f;

    /// <summary>Finds where something comes to rest that flies in a direction and falls, or null.</summary>
    /// <param name="out">The way out of a wall that it may start in, no longer than it can be deep.</param>
    public delegate Vector3? Ground(Vector3 from, Vector3 way, Vector3 @out);

    private readonly IReadOnlyList<MapPane> m_Panes;
    private readonly GlassCutter.Paint[] m_Paints;
    private readonly (MultiMesh Mesh, int Index)[] m_Whole;
    private readonly PaneStage[] m_Shown;
    private readonly MeshInstance3D?[] m_Damaged;
    private readonly List<GlassFracture>?[] m_Hits;
    private readonly List<Heap> m_Heaps = [];
    private readonly Ground m_Ground;
    private readonly Queue<Task<Cloud?>> m_Flying = [];
    private readonly Queue<(int Index, PaneStage Stage, Flat Place, Vector3 Direction)> m_Waiting = [];
    private Task m_Last = Task.CompletedTask;
    private PaneField? m_Field;
    private int m_Version;

    /// <summary>For pictures: all shards that fly stop at this second.</summary>
    public static float? FixedAge { get; set; }

    /// <summary>All shards of one sheet, calculated beside the pictures.</summary>
    private sealed record Cloud(Func<Material, ArrayMesh> Shards, Vector3 Start, Vector3 Ground, float Seconds, long Since);

    private sealed class Heap(MeshInstance3D node, ShaderMaterial material, Vector3 middle, float seconds)
    {
        public readonly MeshInstance3D Node = node;
        public readonly ShaderMaterial Material = material;
        public readonly Vector3 Middle = middle;
        public readonly float Seconds = seconds;
        public float Age;

        /// <summary>Seconds on the ground, counted only while shards have to leave.</summary>
        public float Lying;
    }

    /// <summary>Whether shards stay on the ground. Otherwise they sink into it soon, also those that lie there already.</summary>
    public bool Stays { get; set; } = true;

    /// <param name="holes">Windows that never had glass in this match. Nothing happens to them.</param>
    public GlassPanes(IReadOnlyList<MapPane> panes, GlassCutter.Paint[] paints, IReadOnlyList<MapPane> holes, Ground ground)
    {
        (m_Panes, m_Paints, m_Ground) = (panes, paints, ground);
        m_Whole = new (MultiMesh, int)[panes.Count];
        m_Shown = new PaneStage[panes.Count];
        m_Damaged = new MeshInstance3D?[panes.Count];
        m_Hits = new List<GlassFracture>?[panes.Count];
        foreach (IGrouping<Material, int> group in Enumerable.Range(0, panes.Count).Where(index => paints[index].Material is not null).GroupBy(index => paints[index].Material!))
        {
            var mesh = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                UseColors = true,
                Mesh = new QuadMesh { Size = Vector2.One * 2, Material = GlassMaterials.SheetOf(group.Key.ResourceName, false) ?? group.Key },
                InstanceCount = group.Count(),
            };
            int number = 0;
            foreach (int index in group)
            {
                m_Whole[index] = (mesh, number);
                mesh.SetInstanceTransform(number, WholeAt(panes[index]));
                mesh.SetInstanceColor(number++, paints[index].Tint);
            }

            AddChild(new MultiMeshInstance3D { Multimesh = mesh, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        }

        if (holes.Count > 0)
        {
            var mesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = new QuadMesh { Size = Vector2.One * 2, Material = GlassMaterials.Hole }, InstanceCount = holes.Count };
            for (int i = 0; i < holes.Count; i++)
            {
                mesh.SetInstanceTransform(i, WholeAt(holes[i]));
            }

            AddChild(new MultiMeshInstance3D { Multimesh = mesh, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        }
    }

    /// <summary>What the glass is like at a place on a wall, or null if there is no glass that can break.</summary>
    public PaneStage? StageAt(Vector3 point)
    {
        var place = new System.Numerics.Vector3(point.X, point.Y, point.Z);
        for (int i = 0; i < m_Panes.Count; i++)
        {
            Flat on = m_Panes[i].ToPane(place);
            if (MathF.Abs(on.X) <= 1 && MathF.Abs(on.Y) <= 1 && MathF.Abs(System.Numerics.Vector3.Dot(place - m_Panes[i].Center, m_Panes[i].Normal)) < MapPane.Depth + 0.05f)
            {
                return m_Shown[i];
            }
        }

        return null;
    }

    /// <summary>Whether somebody stands on shards.</summary>
    public bool IsLittered(Vector3 feet) => m_Heaps.Exists(heap => heap.Age > heap.Seconds
        && MathF.Abs(heap.Middle.Y - feet.Y) < 0.4f && new Vector2(heap.Middle.X - feet.X, heap.Middle.Z - feet.Z).Length() < 1.1f);

    /// <summary>Everything at once, for a new round and for guests who come late. Does nothing as long as nothing changes.</summary>
    public void Show(PaneField field)
    {
        if (m_Field == field && m_Version == field.Version)
        {
            return;
        }

        (m_Field, m_Version) = (field, field.Version);
        if (field.IsWhole)
        {
            m_Heaps.ForEach(heap => heap.Node.QueueFree());
            m_Heaps.Clear();
            m_Waiting.Clear();
            m_Flying.Clear();
        }

        HashSet<int> waiting = [.. m_Waiting.Select(blow => blow.Index)];
        for (int i = 0; i < m_Panes.Count && i < field.Panes.Count; i++)
        {
            if (field[i] == PaneStage.Whole)
            {
                m_Hits[i] = null;
            }

            if (field[i] != m_Shown[i] && !waiting.Contains(i))
            {
                // Nobody knows any more where it was hit.
                m_Hits[i] ??= field[i] == PaneStage.Whole ? null : [Fracture(i, new Flat(((i * 37 % 100) / 100f) - 0.5f, ((i * 61 % 100) / 100f) - 0.5f))];
                Draw(i, field[i]);
            }
        }
    }

    /// <summary>Glass is hit right now. An explosion hits many windows at once, they get their turn within the next few pictures.</summary>
    /// <param name="place">-1 to 1 from the middle to the edges.</param>
    public void Hit(int index, PaneStage stage, Flat place, Vector3 direction) => m_Waiting.Enqueue((index, stage, place, direction));

    private void Strike(int index, PaneStage stage, Flat place, Vector3 direction)
    {
        if (m_Shown[index] == PaneStage.Broken)
        {
            return;
        }

        List<GlassFracture> hits = m_Hits[index] ??= [];
        if (hits.Count < MaxHits)
        {
            hits.Add(Fracture(index, place));
        }

        Draw(index, stage);
        if (stage == PaneStage.Broken)
        {
            // Along the cracks that were there first
            Fall(index, hits[0], direction);
        }
    }

    /// <summary>The window of a car: toughened glass that falls into thousands of crumbs.</summary>
    public void Crumble(MapPane pane, Vector3 direction)
    {
        var random = new Random(m_Heaps.Count + m_Flying.Count + 7);
        Throw(pane, () => CrumbsOf(pane, random), Flat.Zero, direction, random, 0.6f);
    }

    private static List<Flat[]> CrumbsOf(MapPane pane, Random random)
    {
        float size = MathF.Max(0.026f, MathF.Sqrt(pane.Area / 420));
        List<Flat[]> crumbs = [];
        for (float x = -pane.HalfSize.X + (size / 2); x < pane.HalfSize.X; x += size)
        {
            for (float y = -pane.HalfSize.Y + (size / 2); y < pane.HalfSize.Y; y += size)
            {
                float turn = random.NextSingle() * MathF.Tau, half = size * (0.28f + (random.NextSingle() * 0.24f));
                var middle = new Flat(x, y);
                crumbs.Add([.. Enumerable.Range(0, 4).Select(corner => middle + (new Flat(MathF.Cos(turn + (corner * MathF.PI / 2)), MathF.Sin(turn + (corner * MathF.PI / 2))) * half * (0.75f + (random.NextSingle() * 0.4f))))]);
            }
        }

        return crumbs;
    }

    public override void _Process(double delta)
    {
        long start = System.Diagnostics.Stopwatch.GetTimestamp();
        while (m_Waiting.TryDequeue(out (int Index, PaneStage Stage, Flat Place, Vector3 Direction) blow))
        {
            Strike(blow.Index, blow.Stage, blow.Place, blow.Direction);
            if (System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds > StrikeMilliseconds)
            {
                break;
            }
        }

        while (m_Flying.TryPeek(out Task<Cloud?>? next) && next.IsCompleted)
        {
            m_Flying.Dequeue();
            if (next.IsFaulted)
            {
                GD.PushWarning($"Glass: {next.Exception?.InnerException?.Message}");
            }
            else if (next.Result is Cloud cloud)
            {
                Show(cloud);
            }

            if (System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds > StrikeMilliseconds)
            {
                break;
            }
        }

        foreach (Heap heap in m_Heaps)
        {
            if (heap.Age <= heap.Seconds)
            {
                heap.Age = FixedAge ?? (heap.Age + (float)delta);
                heap.Material.SetShaderParameter("age", heap.Age > heap.Seconds ? 100 : heap.Age);
            }
            else if (!Stays)
            {
                heap.Lying += (float)delta;
                heap.Node.Position = Vector3.Down * SinkDepth * Leftovers.SunkAt(heap.Lying);
            }
            else if (heap.Lying > 0)
            {
                (heap.Lying, heap.Node.Position) = (0, Vector3.Zero);
            }
        }

        if (m_Heaps.Exists(heap => Leftovers.IsGoneAt(heap.Lying)))
        {
            RemoveSunk();
        }
    }

    private void RemoveSunk()
    {
        foreach (Heap heap in m_Heaps.Where(heap => Leftovers.IsGoneAt(heap.Lying)))
        {
            heap.Node.QueueFree();
        }

        m_Heaps.RemoveAll(heap => Leftovers.IsGoneAt(heap.Lying));
    }

    /// <summary>One tiny window in all states, so that the graphics card knows everything before the first shot.</summary>
    public Node3D CreateSamples()
    {
        var pane = new MapPane(default, new(0.5f, 0, 0), new(0, 0.5f, 0), false);
        GlassFracture hit = new(pane.HalfSize, Flat.Zero, 1);
        ShaderMaterial shards = GlassMaterials.CreateShards();
        shards.SetShaderParameter("age", 0);
        var result = new Node3D { Scale = Vector3.One * 0.002f };
        ArrayMesh[] meshes = [.. m_Paints.Select(paint => paint.Material).OfType<Material>().Distinct().Select(material => GlassShapes.Cracked(pane, [hit], material, Colors.White, RoomOf(pane, material.ResourceName))), GlassShapes.Broken(pane, hit, RoomOf(pane, null)),
            GlassShapes.Flying([new(Vector3.Zero, [new(0, 0), new(1, 0), new(0, 1)], Vector3.Zero, 0, 1, Vector3.Up, 0)], Basis.Identity)(shards)];
        foreach (ArrayMesh mesh in meshes)
        {
            result.AddChild(new MeshInstance3D { Mesh = mesh, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        }

        return result;
    }

    private GlassFracture Fracture(int index, Flat place) => new(m_Panes[index].HalfSize, place * m_Panes[index].HalfSize, (index * 31) + (int)(place.X * 1000) + ((int)(place.Y * 1000) * 7));

    private static Transform3D WholeAt(MapPane pane) => new(new Basis(WorldView.ToGodot(pane.Right), WorldView.ToGodot(pane.Up), WorldView.ToGodot(pane.Normal)), WorldView.ToGodot(pane.Center));

    private static Transform3D PlaceOf(MapPane pane) => new(new Basis(WorldView.ToGodot(pane.Right).Normalized(), WorldView.ToGodot(pane.Up).Normalized(), WorldView.ToGodot(pane.Normal)), WorldView.ToGodot(pane.Center));

    private void Draw(int index, PaneStage stage)
    {
        MapPane pane = m_Panes[index];
        m_Shown[index] = stage;
        m_Damaged[index]?.QueueFree();
        m_Damaged[index] = null;
        if (m_Whole[index].Mesh is not MultiMesh whole)
        {
            // The model has this shape several times, so it stays as it is.
            return;
        }

        Transform3D place = WholeAt(pane);
        whole.SetInstanceTransform(m_Whole[index].Index, stage == PaneStage.Whole ? place : new Transform3D(Basis.FromScale(Vector3.Zero), place.Origin));
        if (stage == PaneStage.Whole)
        {
            return;
        }

        GlassCutter.Paint paint = m_Paints[index];
        List<GlassFracture> hits = m_Hits[index]!;
        AddChild(m_Damaged[index] = new MeshInstance3D
        {
            Mesh = stage == PaneStage.Cracked ? GlassShapes.Cracked(pane, hits, paint.Material, paint.Tint, RoomOf(pane, paint.Material?.ResourceName)) : GlassShapes.Broken(pane, hits[0], pane.IsClear ? null : RoomOf(pane, paint.Material?.ResourceName)),
            Transform = PlaceOf(pane),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });
    }

    /// <summary>Windows next to each other show the same room.</summary>
    private static (Vector4 Walls, Vector4 Look) RoomOf(MapPane pane, string? material)
    {
        if (material == PaneFinder.Daylight)
        {
            // Only as deep as the brick was. One sees its edges and the sky.
            return (new Vector4(-pane.HalfSize.X, -pane.HalfSize.Y, pane.HalfSize.X, pane.HalfSize.Y), new Vector4(0.12f, 0, 1, 2));
        }

        float along = System.Numerics.Vector3.Dot(pane.Center, System.Numerics.Vector3.Normalize(pane.Right)), height = pane.Center.Y;
        float column = MathF.Floor(along / RoomWidth), row = MathF.Floor(height / RoomHeight);
        float left = (column * RoomWidth) - along, low = (row * RoomHeight) - height;
        float luck = ((((int)column * 73) + ((int)row * 151) + ((int)MathF.Round(pane.Normal.X * 2) * 17)) & 63) / 63f;
        const float room = 0.08f;
        return (new Vector4(MathF.Min(left, -pane.HalfSize.X - room), MathF.Min(low, -pane.HalfSize.Y - room), MathF.Max(left + RoomWidth, pane.HalfSize.X + room), MathF.Max(low + RoomHeight, pane.HalfSize.Y + room)),
            new Vector4(3 + (luck * 1.5f), luck, 0.8f, material switch { PaneFinder.Lit => 1, _ => 0 }));
    }

    /// <summary>Nobody can count the shards across the street.</summary>
    private bool IsFar(MapPane pane) => GetViewport().GetCamera3D() is Camera3D camera && camera.GlobalPosition.DistanceTo(WorldView.ToGodot(pane.Center)) > 22;

    private void Fall(int index, GlassFracture hit, Vector3 direction)
    {
        MapPane pane = m_Panes[index];
        var random = new Random(index);
        int most = IsFar(pane) ? MaxShards / 3 : MaxShards;
        // On a wall one part falls into the room behind it.
        Throw(pane, () => [.. hit.Shards(ShardLength).Where(_ => pane.IsClear || random.NextSingle() < 0.7f).OrderByDescending(GlassFracture.AreaOf).Take(most)], hit.Hit, direction, random, 0);
    }

    /// <summary>
    /// Every shard looks for its place on the ground. For the windows of a car this takes longer than a picture may, so it runs
    /// beside the game, one sheet after the other.
    /// </summary>
    private void Throw(MapPane pane, Func<List<Flat[]>> shards, Flat hit, Vector3 direction, Random random, float spray)
    {
        long since = System.Diagnostics.Stopwatch.GetTimestamp();
        Task<Cloud?> work = m_Last.ContinueWith(_ => CloudOf(pane, shards(), hit, direction, random, spray, since), TaskScheduler.Default);
        m_Flying.Enqueue(work);
        m_Last = work;
    }

    /// <summary>The engine must not disappear while something is still being calculated.</summary>
    public override void _ExitTree()
    {
        m_Flying.Clear();
        Task.WaitAny([m_Last], 1000);
    }

    private Cloud? CloudOf(MapPane pane, List<Flat[]> shards, Flat hit, Vector3 direction, Random random, float spray, long since)
    {
        Transform3D place = PlaceOf(pane);
        Vector3 normal = place.Basis.Z;
        float side = direction.Dot(normal) < 0 ? -1 : 1, longest = 0;
        List<GlassShapes.Flight> flights = [];
        foreach (Flat[] shard in shards)
        {
            Flat middle = shard.Aggregate(Flat.Zero, (sum, point) => sum + point) / shard.Length;
            // Through a window most of it flies on with the bullet, from a wall everything has to come out.
            float outside = !pane.IsClear ? 1 : random.NextSingle() < 0.75f ? side : -side;
            float near = MathF.Exp(-(middle - hit).Length() * 2.5f), force = pane.IsClear && outside == side ? 1.6f : 0.7f;
            Vector3 speed = (normal * outside * (0.25f + (random.NextSingle() * (0.7f + (near * 1.6f) + spray)) * force))
                + (place.Basis.X * (random.NextSingle() - 0.5f) * (0.7f + near + spray)) + (Vector3.Up * random.NextSingle() * (0.25f + (near * 1.3f)));
            Vector3 start = place * new Vector3(middle.X, middle.Y, 0.01f * outside);
            float seconds = FallTime(pane.HalfSize.Y + middle.Y + 0.9f, speed.Y);
            Vector3 way = new Vector3(speed.X, 0, speed.Z) * seconds;
            if (m_Ground(start + (normal * outside * 0.05f), way, normal * outside * MapPane.Depth) is not Vector3 rest)
            {
                continue;
            }

            seconds = FallTime(MathF.Max(0.02f, start.Y - rest.Y), speed.Y);
            speed = new Vector3((rest.X - start.X) / seconds, speed.Y, (rest.Z - start.Z) / seconds);
            // Lies flat in the end, turned in any direction and not quite even.
            Basis end = new Basis(Vector3.Up, random.NextSingle() * Mathf.Tau) * new Basis(Vector3.Right, (random.NextSingle() - 0.5f) * 0.16f) * new Basis(normal.Cross(Vector3.Up).Normalized(), (MathF.PI / 2) + (random.Next(2) * MathF.PI));
            Quaternion turn = end.GetRotationQuaternion().Normalized();
            Vector3 axis = turn.GetAxis();
            float angle = turn.GetAngle() + (Mathf.Tau * (random.NextSingle() < 0.6f ? 1 : 0)), wait = (1 - near) * (spray > 0 ? 0.05f : 0.05f + (random.NextSingle() * 0.22f));
            longest = MathF.Max(longest, seconds + wait);
            flights.Add(new GlassShapes.Flight(start, [.. shard.Select(point => point - middle)], speed, wait, seconds, axis.IsZeroApprox() ? Vector3.Up : axis, angle));
        }

        if (flights.Count == 0)
        {
            return null;
        }

        Vector3 ground = flights.Aggregate(Vector3.Zero, (sum, flight) => sum + flight.Middle + (flight.Speed * flight.Seconds) + (Vector3.Down * 4.905f * flight.Seconds * flight.Seconds)) / flights.Count;
        return new Cloud(GlassShapes.Flying(flights, place.Basis), place.Origin, ground, longest, since);
    }

    private void Show(Cloud cloud)
    {
        ShaderMaterial material = GlassMaterials.CreateShards();
        // They have been falling since the hit.
        float age = FixedAge ?? (float)System.Diagnostics.Stopwatch.GetElapsedTime(cloud.Since).TotalSeconds;
        material.SetShaderParameter("age", age);
        var node = new MeshInstance3D
        {
            Mesh = cloud.Shards(material),
            CustomAabb = new Godot.Aabb(cloud.Start, Vector3.Zero).Expand(cloud.Ground).Grow(4),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            VisibilityRangeEnd = HeapDistance,
        };
        AddChild(node);
        m_Heaps.Add(new Heap(node, material, cloud.Ground, cloud.Seconds) { Age = age });
        if (m_Heaps.Count > MaxHeaps)
        {
            m_Heaps[0].Node.QueueFree();
            m_Heaps.RemoveAt(0);
        }
    }

    private static float FallTime(float height, float up) => (up + MathF.Sqrt((up * up) + (2 * 9.81f * height))) / 9.81f;
}
