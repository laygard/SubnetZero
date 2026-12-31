using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SubnetZero.Core;
using SubnetZero.ModApi;

namespace SubnetZero.Game;

/// <summary>
/// What bullets and explosions do to their surroundings: holes, dust, sparks, splinters, splashes, soot and blood.
/// Nothing of it changes the map, so the server does not have to know about it. Everything is limited in number.
/// </summary>
public sealed partial class Impacts : Node3D
{
    private const float PartsDistance = 45;
    private const float MarksDistance = 110;
    private const float HoleSize = 0.12f;
    private const int BurstsAtOnce = 10;
    private const float WearCell = 0.42f;

    // The round ends before these are gone. Then everything is cleared.
    private const double MarkSeconds = 900;

    /// <summary>So many hits close together, then the next larger piece breaks out.</summary>
    private static readonly (float Wear, float Size)[] m_Steps = [(3, 0.30f), (7, 0.48f), (14, 0.72f), (26, 1.0f)];

    private static readonly Dictionary<SurfaceKind, Color> m_ChunkColors = new()
    {
        [SurfaceKind.Concrete] = new Color(0.50f, 0.47f, 0.43f),
        [SurfaceKind.Wood] = new Color(0.52f, 0.37f, 0.21f),
        [SurfaceKind.Metal] = new Color(0.30f, 0.30f, 0.31f),
        [SurfaceKind.Tiles] = new Color(0.72f, 0.72f, 0.69f),
        [SurfaceKind.Plastic] = new Color(0.34f, 0.36f, 0.38f),
        [SurfaceKind.Sand] = new Color(0.52f, 0.42f, 0.28f),
        [SurfaceKind.Grass] = new Color(0.20f, 0.14f, 0.08f),
    };

    private static readonly Color m_BloodColor = new(0.30f, 0.012f, 0.012f);

    private static readonly Dictionary<SurfaceKind, BurstLook[]> m_Looks = new()
    {
        [SurfaceKind.Concrete] =
        [
            new(new Color(0.66f, 0.63f, 0.58f, 0.5f), Vector3.One * 0.2f, 6, 0.8f, 0.4f, 1.6f, 32, -0.5f, Soft: true),
            new(new Color(0.55f, 0.53f, 0.49f), new Vector3(0.016f, 0.012f, 0.02f), 8, 0.8f, 1.2f, 4, 50, -9),
        ],
        [SurfaceKind.Wood] =
        [
            new(new Color(0.66f, 0.54f, 0.38f, 0.32f), Vector3.One * 0.14f, 3, 0.5f, 0.3f, 1, 30, -0.4f, Soft: true),
            new(new Color(0.62f, 0.45f, 0.27f), new Vector3(0.007f, 0.055f, 0.009f), 10, 0.9f, 1, 3.6f, 48, -8),
        ],
        [SurfaceKind.Metal] =
        [
            new(new Color(1, 0.62f, 0.2f), new Vector3(0.006f, 0.10f, 0.006f), 12, 0.38f, 3, 9, 42, -9, Glow: true),
            new(new Color(0.5f, 0.5f, 0.5f, 0.2f), Vector3.One * 0.12f, 2, 0.4f, 0.3f, 0.8f, 30, 0.2f, Soft: true),
        ],
        [SurfaceKind.Sand] =
        [
            new(new Color(0.76f, 0.63f, 0.42f, 0.55f), Vector3.One * 0.26f, 8, 0.9f, 0.8f, 2.6f, 24, -2.2f, Soft: true),
            new(new Color(0.72f, 0.58f, 0.38f), Vector3.One * 0.007f, 16, 0.8f, 1.5f, 4.5f, 26, -9),
        ],
        [SurfaceKind.Grass] =
        [
            new(new Color(0.24f, 0.42f, 0.13f), new Vector3(0.007f, 0.045f, 0.014f), 9, 1.1f, 1, 3.2f, 40, -5),
            new(new Color(0.2f, 0.14f, 0.08f), Vector3.One * 0.014f, 9, 0.8f, 1.2f, 3.8f, 36, -9),
        ],
        [SurfaceKind.Tiles] =
        [
            new(new Color(0.84f, 0.82f, 0.78f, 0.4f), Vector3.One * 0.16f, 4, 0.6f, 0.4f, 1.4f, 32, -0.5f, Soft: true),
            new(new Color(0.88f, 0.86f, 0.82f), new Vector3(0.024f, 0.006f, 0.018f), 10, 0.9f, 1.2f, 4.2f, 52, -9),
        ],
        [SurfaceKind.Plastic] =
        [
            new(new Color(0.6f, 0.62f, 0.64f, 0.25f), Vector3.One * 0.12f, 3, 0.5f, 0.3f, 1, 32, -0.4f, Soft: true),
            new(new Color(0.34f, 0.36f, 0.38f), new Vector3(0.022f, 0.005f, 0.014f), 11, 0.8f, 1.2f, 4.4f, 50, -9),
        ],
        [SurfaceKind.Glass] = [new(new Color(0.8f, 0.92f, 0.95f, 0.99f), new Vector3(0.024f, 0.003f, 0.018f), 14, 0.9f, 1, 3.8f, 55, -9)],
        [SurfaceKind.Water] =
        [
            new(new Color(0.86f, 0.93f, 0.96f, 0.6f), Vector3.One * 0.05f, 16, 0.7f, 1.8f, 4.4f, 18, -9, Soft: true),
            new(new Color(0.86f, 0.93f, 0.96f, 0.3f), Vector3.One * 0.3f, 4, 0.5f, 0.4f, 1.2f, 40, -1.5f, Soft: true),
        ],
    };

    private readonly Dictionary<SurfaceKind, BurstPool[]> m_Bursts = [];
    private readonly Dictionary<SurfaceKind, MarkLayer> m_Holes = [];
    private readonly Dictionary<SurfaceKind, MarkLayer> m_Breaks = [];

    /// <summary>Holes that the map has from the start. Only what tears down their wall takes them away.</summary>
    private readonly List<(MarkLayer Layer, SeatedHole[] Holes)> m_Old = [];
    private readonly Dictionary<(int, int, int, int), float> m_Wear = [];
    private readonly ChunkLayer m_Chunks = new(700);
    private readonly MarkLayer m_Soot = new(MarkPictures.Scorch, 40, MarkSeconds, stain: true);
    private WaterSurface? m_Water;
    private readonly MarkLayer[] m_Splashes = [.. MarkPictures.Splashes.Select(picture => new MarkLayer(picture, 40, 30, 0.35f))];
    private readonly MarkLayer m_Pools = new(MarkPictures.Pool, 24, 30, 0.15f, growSeconds: 7);
    private readonly BurstPool m_Drops = new(new BurstLook(m_BloodColor with { A = 0.9f }, Vector3.One * 0.045f, 9, 0.55f, 0.8f, 3, 30, -7, Soft: true), BurstsAtOnce);
    private readonly BurstPool m_Mist = new(new BurstLook(m_BloodColor with { A = 0.35f }, Vector3.One * 0.24f, 4, 0.4f, 0.4f, 1.6f, 35, -1, Soft: true), BurstsAtOnce);
    private readonly BurstPool m_Rubble = new(new BurstLook(new Color(0.16f, 0.15f, 0.14f), new Vector3(0.05f, 0.035f, 0.06f), 22, 1.7f, 4, 11, 65, -11), 4);
    private readonly BurstPool[] m_EarthJets = CreateJets(new Color(0.21f, 0.155f, 0.1f));
    private readonly BurstPool[] m_SandJets = CreateJets(new Color(0.66f, 0.54f, 0.36f));
    private readonly BurstPool[] m_WaterJets =
    [
        new(new BurstLook(new Color(0.88f, 0.94f, 0.97f), new Vector3(0.018f, 0.055f, 0.018f), 90, 1.4f, 2.5f, 8, 28, -10, Wet: true), 3),
        new(new BurstLook(new Color(0.88f, 0.94f, 0.97f), new Vector3(0.013f, 0.035f, 0.013f), 60, 0.9f, 1.8f, 4.6f, 68, -10, Wet: true), 3),
    ];
    private readonly BurstPool m_Ring = new(new BurstLook(new Color(0.5f, 0.47f, 0.43f, 0.3f), Vector3.One * 1.3f, 14, 1.8f, 2.5f, 6, 85, 0.1f, Soft: true), 4);
    /// <summary>Dust of broken stone that stays in the air for a while.</summary>
    private readonly BurstPool m_Cloud = new(new BurstLook(new Color(0.6f, 0.56f, 0.5f, 0.34f), Vector3.One * 1.5f, 20, 3.4f, 0.4f, 2.8f, 75, -0.12f, Soft: true), 6);
    private GameMap? m_Map;
    private SurfaceMap? m_Surfaces;
    private ModContent? m_Content;
    private MapFixtures? m_Fixtures;

    public Impacts()
    {
        foreach ((SurfaceKind kind, BurstLook[] looks) in m_Looks)
        {
            m_Bursts[kind] = [.. looks.Select(look => new BurstPool(look, BurstsAtOnce))];
            foreach (BurstPool pool in m_Bursts[kind])
            {
                AddChild(pool);
            }

            MarkLayer? holes = kind == SurfaceKind.Glass ? new MarkLayer(MarkPictures.GlassHole, 250, MarkSeconds, 0.35f, isOnGlass: true)
                : HolePictures.Of(kind) is HolePicture hole ? new MarkLayer(hole, kind == SurfaceKind.Concrete ? 500 : 250, MarkSeconds, hasGrain: kind == SurfaceKind.Wood, spacing: 0.3f) : null;
            MarkLayer? breaks = BreakPictures.SurfaceOf(kind) is HolePicture broken ? new MarkLayer(broken, 120, MarkSeconds, hasGrain: kind == SurfaceKind.Wood, spacing: 0.45f)
                : BreakPictures.Of(kind) is (ImageTexture color, ImageTexture normal) ? new MarkLayer(color, 120, MarkSeconds, normal: normal) : null;
            foreach ((MarkLayer? layer, Dictionary<SurfaceKind, MarkLayer> layers) in new[] { (holes, m_Holes), (breaks, m_Breaks) })
            {
                if (layer is not null)
                {
                    layers[kind] = layer;
                    AddChild(layer);
                }
            }
        }

        foreach (Node node in (Node[])[m_Chunks, m_Soot, .. m_Splashes, m_Pools, m_Drops, m_Mist, m_Rubble, .. m_EarthJets, .. m_SandJets, .. m_WaterJets, m_Ring, m_Cloud])
        {
            AddChild(node);
        }
    }

    /// <summary>Loose earth: lumps, and what trickles down between them.</summary>
    private static BurstPool[] CreateJets(Color color) =>
    [
        new(new BurstLook(color, new Vector3(0.07f, 0.05f, 0.06f), 34, 1.6f, 3.5f, 10.5f, 32, -11), 3),
        new(new BurstLook(color with { A = 0.75f }, Vector3.One * 0.75f, 18, 1.3f, 3, 11, 20, -9, Soft: true), 3),
    ];

    public void UseMap(GameMap map, SurfaceMap surfaces, ModContent content, WaterSurface water, MapFixtures fixtures, IReadOnlyList<OldShot> old)
    {
        m_Fixtures = fixtures;
        (m_Map, m_Surfaces, m_Content, m_Water) = (map, surfaces, content, water);
        m_Old.ForEach(layer => layer.Layer.QueueFree());
        m_Old.Clear();
        foreach (IGrouping<SurfaceKind, OldShot> shots in old.GroupBy(shot => surfaces.At(ToCore(shot.Place), ToCore(shot.Normal)) ?? SurfaceKind.Concrete))
        {
            if (HolePictures.Of(shots.Key) is HolePicture picture)
            {
                var layer = new MarkLayer(picture, shots.Count(), double.MaxValue, hasGrain: shots.Key == SurfaceKind.Wood);
                m_Old.Add((layer, [.. shots.Select(shot => Seated(shots.Key, shot.Place, shot.Normal, shot.Size * HolePictures.SizeOf(shots.Key)))]));
                AddChild(layer);
            }
        }

        Clear();
    }

    /// <summary>What stays where it fell or hit, as the player wants it. May be called all the time.</summary>
    public void Keep(bool debris, bool marks, bool blood)
    {
        m_Chunks.Stays = debris;
        m_Soot.Stays = marks;
        m_Pools.Stays = blood;
        foreach (MarkLayer layer in m_Holes.Values)
        {
            layer.Stays = marks;
        }

        foreach (MarkLayer layer in m_Breaks.Values)
        {
            layer.Stays = marks;
        }

        foreach (MarkLayer layer in m_Splashes)
        {
            layer.Stays = blood;
        }
    }

    /// <summary>The windows of the map.</summary>
    public GlassPanes? Glass { get; set; }

    /// <summary>Glitter where glass is hit.</summary>
    public void ShowGlass(Vector3 point, Vector3 direction, Vector3 eye) => Burst(SurfaceKind.Glass, point, direction, eye);

    /// <summary>Dust and splinters without a hole.</summary>
    public void ShowDust(SurfaceKind kind, Vector3 point, Vector3 direction, Vector3 eye) => Burst(kind, point, direction, eye);

    /// <summary>Where a small thing comes to rest that flies in a direction and falls, or null if there is no ground.</summary>
    /// <param name="way">Without its height.</param>
    /// <param name="out">Windows sit a little inside the box of their wall. A ray from there would end where it starts, so it begins in front of the box.</param>
    public Vector3? RestOf(Vector3 from, Vector3 way, Vector3 @out)
    {
        float length = way.Length();
        if (m_Map is null)
        {
            return null;
        }

        if (m_Map.IsOutside(ToCore(from)))
        {
            // Beyond the border there are only the things that one sees.
            if (length > 0.01f && m_Map.Outskirts.FirstHit(ToCore(from), ToCore(way / length), length) is (float free, _))
            {
                way *= Mathf.Clamp((free - 0.04f) / length, 0, 1);
            }

            Vector3 above = from + way;
            return m_Map.Outskirts.FirstHit(ToCore(above), -System.Numerics.Vector3.UnitY, 30) is (float height, { Y: > 0.6f }) ? above + (Vector3.Up * (0.006f + (GD.Randf() * 0.008f) - height)) : new Vector3(above.X, Mathf.Min(0, above.Y - 4), above.Z);
        }

        Vector3 inside = from;
        for (int i = 1; i <= 6 && m_Map.BoxAt(ToCore(from)) is not null; i++)
        {
            from = inside + (@out * i / 6);
        }

        if (m_Map.BoxAt(ToCore(from)) is not null)
        {
            return null;
        }

        if (length > 0.01f && Surface(from, way / length, length) is (Vector3 wall, _))
        {
            way *= Mathf.Clamp((from.DistanceTo(wall) - 0.04f) / length, 0, 1);
        }

        return Surface(from + way, Vector3.Down, 14) is (Vector3 ground, { Y: > 0.8f }) ? ground + (Vector3.Up * (0.004f + (GD.Randf() * 0.008f))) : null;
    }

    /// <summary>Vehicles and everything that was moved. Their collision is only roughly where their picture is.</summary>
    private bool HasOwnShape(Vector3 point) => m_Map?.BoxAt(ToCore(point)) is MapBox box && (box.Build != BoxBuild.Wall || m_Fixtures?.IsMovedAt(point) == true);

    /// <summary>Something large leaves its place. What was on it goes, soot on the ground stays.</summary>
    public void Leave(Godot.Aabb space)
    {
        foreach (MarkLayer layer in (MarkLayer[])[.. m_Holes.Values, .. m_Breaks.Values, .. m_Old.Select(old => old.Layer), .. m_Splashes, m_Soot])
        {
            layer.Remove(space);
        }

        m_Chunks.Drop(space, from => Surface(from, Vector3.Down, 9)?.Point);
    }

    /// <summary>The same map with other holes in its walls.</summary>
    public void UseState(GameMap map) => m_Map = map;

    /// <summary>Takes away everything on a wall that is gone now.</summary>
    /// <param name="place">The hole.</param>
    /// <param name="wall">The whole part that can break. The hole has soot and broken edges of its own, those of the explosion would only cover them.</param>
    /// <param name="below">Where to begin to look for the ground below a piece.</param>
    public void Forget(Godot.Aabb place, Godot.Aabb wall, Func<Vector3, Vector3> below)
    {
        foreach (MarkLayer layer in (MarkLayer[])[.. m_Holes.Values, .. m_Old.Select(old => old.Layer), .. m_Splashes])
        {
            layer.Remove(place);
        }

        foreach (MarkLayer layer in (MarkLayer[])[.. m_Breaks.Values, m_Soot])
        {
            layer.Remove(wall);
        }

        // Splinters that lay on the wall or in the small hole fall down.
        m_Chunks.Drop(wall.Grow(0.15f), from => Surface(below(from), Vector3.Down, 9)?.Point);
    }

    /// <summary>Everything once, tiny and in one place, so that the graphics card knows it before the first shot.</summary>
    public void ShowSamples(Vector3 place)
    {
        foreach (BurstPool pool in GetChildren().OfType<BurstPool>())
        {
            pool.ShowSample(place);
        }

        foreach (MarkLayer layer in GetChildren().OfType<MarkLayer>())
        {
            layer.Add(place, Vector3.Up, 0.001f, Colors.White);
        }

        m_Chunks.Add(place, place, Vector3.One * 0.001f, Colors.White);
    }

    public void HideSamples()
    {
        foreach (BurstPool pool in GetChildren().OfType<BurstPool>())
        {
            pool.HideSample();
        }

        Clear();
    }

    /// <summary>A part of a wall falls: dust that rolls to both sides and pieces that fly.</summary>
    public void ShowBreak(Vector3 middle, Vector3 direction, float reach, SurfaceKind kind, Color color, bool open)
    {
        Vector3 across = Mathf.Abs(direction.Y) > 0.7f ? Vector3.Right : direction.Cross(Vector3.Up).Normalized();
        BurstPool[] pools = m_Bursts[kind];
        for (int i = 0; i < (open ? 7 : 3); i++)
        {
            Vector3 place = middle + (across * reach * (GD.Randf() - 0.5f) * 2) + (Vector3.Up * reach * (GD.Randf() - 0.5f) * 1.4f);
            Vector3 way = (direction * (i % 3 == 2 ? -1 : 1)) + new Vector3(GD.Randf() - 0.5f, GD.Randf() * 0.5f, GD.Randf() - 0.5f);
            pools[i % pools.Length].Play(place, way.Normalized(), open ? 2.6f : 1.5f);
        }

        // Bricks and lumps of concrete fly as what they are.
        if (kind is SurfaceKind.Metal or SurfaceKind.Wood)
        {
            m_Rubble.Play(middle, direction);
        }
        else
        {
            m_Cloud.Play(middle, direction, open ? 1 : 0.4f);
        }

        if (open && kind == SurfaceKind.Concrete)
        {
            m_Cloud.Play(middle + (Vector3.Down * reach * 0.8f), Vector3.Up, 0.7f);
        }

        if (open)
        {
            m_Ring.Play(middle, direction);
            m_Ring.Play(middle + (Vector3.Down * 0.5f), -direction);
        }

        Litter(middle + (direction * 0.5f), 1.4f, open ? 14 : 5, kind == SurfaceKind.Wood ? new Vector3(0.03f, 0.02f, 0.2f) : Vector3.One * 0.07f, color * 0.72f);
    }

    public void Clear()
    {
        foreach (MarkLayer layer in (MarkLayer[])[.. m_Holes.Values, .. m_Breaks.Values, m_Soot, .. m_Splashes, m_Pools])
        {
            layer.Clear();
        }

        m_Chunks.Clear();
        m_Wear.Clear();
        ShowOldShots();
    }

    /// <summary>With every new round the walls are whole again, and so are the holes in them.</summary>
    private void ShowOldShots()
    {
        foreach ((MarkLayer layer, SeatedHole[] holes) in m_Old)
        {
            layer.Clear();
            foreach (SeatedHole hole in holes)
            {
                layer.Add(hole.Place, hole.Normal, hole.Size, Colors.White, hole.Grain);
            }
        }
    }

    public override void _Process(double delta) => m_Water?.Advance((float)delta);

    /// <summary>Somebody walks or lands in water.</summary>
    /// <param name="strength">1 for a step.</param>
    public void Wade(Vector3 feet, float strength, Vector3 eye, float age = 0)
    {
        if (m_Surfaces?.WaterAbove(ToCore(feet) + new System.Numerics.Vector3(0, 0.06f, 0), 1.6f) is not float level)
        {
            return;
        }

        var place = new Vector3(feet.X, level, feet.Z);
        m_Water!.AddRing(place, strength, age);
        if (place.DistanceTo(eye) < PartsDistance)
        {
            for (int i = 0; i < (strength > 2 ? 3 : 1); i++)
            {
                Vector3 way = new Vector3(0.55f, 1, 0).Rotated(Vector3.Up, GD.Randf() * Mathf.Tau).Normalized();
                m_Bursts[SurfaceKind.Water][0].Play(place + (way * 0.15f), way, 0.5f * strength);
            }
        }
    }

    /// <summary>Material below the feet. Water counts if it is at least ankle-deep.</summary>
    public SurfaceKind GroundAt(Vector3 feet) =>
        m_Surfaces?.WaterAbove(ToCore(feet) + new System.Numerics.Vector3(0, 0.06f, 0), 1.6f) is null ? KindAt(feet, Vector3.Up) ?? (m_Map?.BoxAt(ToCore(feet)) is { Build: not BoxBuild.Wall } ? SurfaceKind.Metal : SurfaceKind.Concrete) : SurfaceKind.Water;

    /// <summary>How a step sounds here, or null for swimmers.</summary>
    public StepKind? StepsAt(Vector3 feet)
    {
        System.Numerics.Vector3 place = ToCore(feet);
        if (m_Surfaces?.WaterAbove(place + new System.Numerics.Vector3(0, 0.06f, 0), 100) is float level)
        {
            float depth = level - place.Y;
            return depth > StepKinds.Swimming ? null : depth > StepKinds.DeepWater ? StepKind.Deep : StepKind.Water;
        }

        if (m_Surfaces?.StepsAt(place) is StepKind steps)
        {
            return steps;
        }

        // Boxes without a picture of their own, as in maps that have no model.
        return m_Map?.BoxAt(place) is { Build: BoxBuild.Wall } box && m_Content!.Materials.TryGetValue(box.Material, out MaterialInfo? info)
            ? info.StepKind : StepKinds.Of(GroundAt(feet));
    }

    /// <summary>
    /// Holes in vehicles and wooden walls on the way of a bullet: where it goes in and, if it was strong enough, where it comes out.
    /// Returns what it has hit first, or null if nothing was in the way.
    /// </summary>
    public (SurfaceKind Kind, Vector3 Place)? ShowPassed(Vector3 from, Vector3 to, Vector3 eye)
    {
        // The metal may be a little behind the collision that has stopped the bullet.
        Vector3 direction = (to - from).Normalized();
        (SurfaceKind Kind, Vector3 Place)? wood = ShowBoards(from, to, direction, eye);
        if (m_Fixtures?.Hit(from, to + (direction * DecorPiece.PaneDepth)) is not (Vector3 point, Vector3 normal, SurfaceKind kind))
        {
            return wood;
        }

        Pierce(point, normal, kind);
        Burst(kind, point + (normal * 0.02f), (normal + (direction.Bounce(normal) * 0.6f)).Normalized(), eye);
        if (m_Fixtures?.Hit(to, from) is (Vector3 back, Vector3 outside, SurfaceKind other) && back.DistanceTo(point) > 0.3f)
        {
            Pierce(back, outside, other);
            Burst(other, back + (outside * 0.02f), direction, eye);
        }

        return wood is (_, Vector3 first) && first.DistanceTo(from) < point.DistanceTo(from) ? wood : (kind, point);

        void Pierce(Vector3 place, Vector3 side, SurfaceKind what) => AddHole(place, side, what, 0.55f + (GD.Randf() * 0.3f), eye);
    }

    /// <summary>Every wooden box that the bullet left again gets a hole on both sides. The last hole of its way comes from <see cref="ShowBullet"/>.</summary>
    private (SurfaceKind Kind, Vector3 Place)? ShowBoards(Vector3 from, Vector3 to, Vector3 direction, Vector3 eye)
    {
        (SurfaceKind Kind, Vector3 Place)? first = null;
        float length = from.DistanceTo(to), nearest = float.MaxValue;
        foreach (MapBox box in m_Map?.Boxes ?? [])
        {
            if (box.Boards <= 0 || (box.ShellShare < 1 && m_Fixtures?.IsMovedAt(WorldView.ToGodot((box.Bounds.Min + box.Bounds.Max) / 2)) == true) || box.Bounds.Intersect(ToCore(from), ToCore(direction)) is not (float near, float far) || near <= 0 || far >= length - 0.02f)
            {
                continue;
            }

            Vector3 middle = WorldView.ToGodot((box.Bounds.Min + box.Bounds.Max) / 2);
            foreach ((float way, bool enters) in new[] { (near, true), (far, false) })
            {
                Vector3 place = from + (direction * way);
                // Two crates that touch have no holes that anybody could see between them.
                Vector3 normal = SideOf(box, place, middle);
                if (m_Map!.BoxAt(ToCore(place + (normal * 0.04f))) is MapBox other && other != box)
                {
                    continue;
                }

                (place, SurfaceKind kind) = Drawn(place, normal, direction, KindAt(place, normal) ?? SurfaceKind.Wood);
                // It tears out more than it pushes in.
                AddHole(place, normal, kind, enters ? 0.8f + (GD.Randf() * 0.3f) : 1.2f + (GD.Randf() * 0.6f), eye);
                Burst(kind, place + (normal * 0.02f), enters ? (normal + (direction.Bounce(normal) * 0.6f)).Normalized() : direction, eye);
                if (enters && near < nearest)
                {
                    (nearest, first) = (near, (kind, place));
                }
            }
        }

        return first;

        static Vector3 SideOf(MapBox box, Vector3 place, Vector3 middle)
        {
            Vector3 half = WorldView.ToGodot((box.Bounds.Max - box.Bounds.Min) / 2).Abs(), away = place - middle;
            Vector3 share = away / half;
            int axis = (int)share.Abs().MaxAxisIndex();
            Vector3 normal = Vector3.Zero;
            normal[axis] = Mathf.Sign(share[axis]);
            return normal;
        }
    }

    private void AddHole(Vector3 place, Vector3 normal, SurfaceKind kind, float size, Vector3 eye)
    {
        if (place.DistanceTo(eye) < MarksDistance && m_Holes.TryGetValue(kind, out MarkLayer? holes))
        {
            AddSeated(holes, kind, place, normal, HoleSize * size * HolePictures.SizeOf(kind));
        }
    }

    /// <summary>Shows where a bullet has ended. Returns what it has hit and where, or null if it was a player or nothing.</summary>
    /// <param name="eye">Where the picture is seen from.</param>
    public (SurfaceKind Kind, Vector3 Place)? ShowBullet(Vector3 from, Vector3 to, Vector3 eye)
    {
        if (m_Map is null || from.DistanceTo(to) < 0.05f)
        {
            return null;
        }

        Vector3? splash = m_Surfaces!.WaterHit(ToCore(from), ToCore(to)) is System.Numerics.Vector3 wet ? WorldView.ToGodot(wet) : null;
        if (splash is Vector3 surface)
        {
            Burst(SurfaceKind.Water, surface, Vector3.Up, eye);
            m_Water!.AddRing(surface, 0.9f);
        }

        Vector3 direction = (to - from).Normalized();
        // Starts shortly before the end. In front of it there may be thin walls that the bullet went through.
        Vector3 start = to - (direction * Mathf.Min(0.4f, from.DistanceTo(to)));
        if (HasOwnShape(to))
        {
            // Holes in vehicles are already there.
            return splash is Vector3 before ? (SurfaceKind.Water, before) : null;
        }

        if (Surface(start, direction, 0.7f) is not (Vector3 point, Vector3 normal) || point.DistanceTo(to) > 0.25f)
        {
            return splash is Vector3 only ? (SurfaceKind.Water, only) : null;
        }

        PaneStage? glass = Glass?.StageAt(point);
        if (glass == PaneStage.Broken)
        {
            // Through the empty frame into the dark
            return splash is Vector3 dark ? (SurfaceKind.Water, dark) : null;
        }

        if (KindAt(point, normal) is not SurfaceKind kind)
        {
            return splash is Vector3 other ? (SurfaceKind.Water, other) : null;
        }

        if (glass is null)
        {
            (point, kind) = Drawn(point, normal, direction, kind);
        }

        WearOff(kind, point, normal, 1);
        // Glass that can break gets real cracks instead.
        if (point.DistanceTo(eye) < MarksDistance && glass is null && m_Holes.TryGetValue(kind, out MarkLayer? holes))
        {
            AddSeated(holes, kind, point, normal, HoleSize * (0.8f + (GD.Randf() * 0.5f)) * HolePictures.SizeOf(kind));
        }

        if (splash is Vector3 hit)
        {
            return (SurfaceKind.Water, hit);
        }

        // Half away from the wall, half the way a ball would bounce.
        Burst(kind, point + (normal * 0.02f), (normal + (direction.Bounce(normal) * 0.6f)).Normalized(), eye);
        return (kind, point);
    }

    /// <summary>Many hits at one place break the surface, more and more of it.</summary>
    private void WearOff(SurfaceKind kind, Vector3 point, Vector3 normal, float amount)
    {
        if (!m_Breaks.TryGetValue(kind, out MarkLayer? layer))
        {
            return;
        }

        int side = Mathf.Abs(normal.Y) > 0.7f ? 0 : Mathf.Abs(normal.X) > 0.7f ? 1 : 2;
        var cell = (Mathf.FloorToInt(point.X / WearCell), Mathf.FloorToInt(point.Y / WearCell), Mathf.FloorToInt(point.Z / WearCell), side);
        float before = m_Wear.GetValueOrDefault(cell);
        float now = before + amount;
        m_Wear[cell] = now;
        (float Wear, float Size) = m_Steps.LastOrDefault(step => step.Wear <= now);
        if (Size == 0 || before >= Wear)
        {
            return;
        }

        float size = AddFitting(layer, point, normal, Size * (0.9f + (GD.Randf() * 0.25f)), Tone(1), kind);
        if (kind != SurfaceKind.Metal && m_Holes.TryGetValue(kind, out MarkLayer? holes))
        {
            // The broken place is where they were. Sheet metal only gets dents around them.
            holes.RemoveAround(point, size * 0.3f);
        }

        Scatter(kind, point, normal, 2 + (int)(Size * 7), Size);
    }

    /// <summary>Pieces fall down and stay there.</summary>
    private void Scatter(SurfaceKind kind, Vector3 point, Vector3 normal, int count, float reach)
    {
        Color color = m_ChunkColors.GetValueOrDefault(kind, m_ChunkColors[SurfaceKind.Concrete]);
        for (int i = 0; i < count; i++)
        {
            Vector3 aside = new(GD.Randf() - 0.5f, 0, GD.Randf() - 0.5f);
            Vector3 start = point + (normal * 0.06f);
            Vector3 way = (normal * (0.15f + (GD.Randf() * 0.7f))) + (aside * (0.6f + (reach * 1.6f)));
            // Not through a wall
            way *= Surface(start, way.Normalized(), way.Length()) is null ? 1 : 0;
            if (Surface(start + way + (Vector3.Up * 0.1f), Vector3.Down, 6) is not (Vector3 ground, Vector3 up) || up.Y < 0.9f || GroundAt(ground) == SurfaceKind.Water)
            {
                continue;
            }

            float size = 0.02f + (0.075f * GD.Randf() * GD.Randf() * (0.7f + reach));
            Vector3 shape = kind == SurfaceKind.Wood ? new Vector3(size * 0.5f, size * 0.35f, size * 3.4f) : kind is SurfaceKind.Tiles or SurfaceKind.Plastic ? new Vector3(size * 1.5f, size * 0.3f, size * 1.2f) : new Vector3(size * 1.3f, size, size);
            m_Chunks.Add(start, ground, shape, color * Tone(1));
        }
    }

    /// <summary>Parts of something that has broken fall to the ground around it.</summary>
    /// <param name="shape">Size of the largest part.</param>
    public void Litter(Vector3 middle, float radius, int count, Vector3 shape, Color color)
    {
        for (int i = 0; i < count && m_Map is not null; i++)
        {
            Vector3 way = new Vector3(0, 0, radius * (0.2f + (GD.Randf() * 1.3f))).Rotated(Vector3.Up, GD.Randf() * Mathf.Tau);
            way *= Surface(middle, way.Normalized(), way.Length()) is null ? 1 : 0.1f;
            if (Surface(middle + way, Vector3.Down, 6) is (Vector3 ground, Vector3 up) && up.Y > 0.9f && GroundAt(ground) != SurfaceKind.Water)
            {
                m_Chunks.Add(middle, ground, shape * (0.35f + (GD.Randf() * 0.6f)), color * Tone(1));
            }
        }
    }

    /// <summary>What an explosion breaks open is full of soot.</summary>
    private static readonly Color BurntTone = new(0.45f, 0.43f, 0.41f);

    private static Color Tone(float alpha)
    {
        float tone = 0.86f + (GD.Randf() * 0.14f);
        return new Color(tone, tone, tone, alpha);
    }

    /// <summary>What an explosion tears out of the ground: loose earth in the open, grey dust of everything built.</summary>
    private static readonly Dictionary<SurfaceKind, Color> m_Torn = new()
    {
        [SurfaceKind.Sand] = new(0.62f, 0.5f, 0.34f),
        [SurfaceKind.Grass] = new(0.27f, 0.2f, 0.13f),
        [SurfaceKind.Wood] = new(0.5f, 0.42f, 0.32f),
    };

    private static readonly Color m_StoneDust = new(0.52f, 0.49f, 0.45f);

    /// <summary>Soot on everything close by, parts of the ground and rolling dust.</summary>
    public BlastGround ShowExplosion(Vector3 position, float radius)
    {
        if (m_Map is null)
        {
            return default;
        }

        float reach = Mathf.Clamp(radius * 0.3f, 0.8f, 2.2f);
        SurfaceKind? ground = null;
        float? water = null;
        if (m_Surfaces!.WaterAbove(ToCore(position) - new System.Numerics.Vector3(0, 0.5f, 0), 1.8f) is float level)
        {
            var surface = new Vector3(position.X, level, position.Z);
            m_Water!.AddRing(surface, 5);
            water = level - position.Y;
            Array.ForEach(m_WaterJets, pool => pool.Play(surface, Vector3.Up, Mathf.Clamp(radius / 6, 0.8f, 1.7f)));
            for (int i = 0; i < 5; i++)
            {
                Vector3 way = new Vector3(0.3f, 1, 0).Rotated(Vector3.Up, i * Mathf.Tau / 5).Normalized();
                m_Bursts[SurfaceKind.Water][i % 2].Play(surface, way, 3.5f);
            }
        }

        Vector3 middle = position + (Vector3.Up * 0.05f);
        foreach (Vector3 direction in (Vector3[])[Vector3.Down, Vector3.Left, Vector3.Right, Vector3.Forward, Vector3.Back, Vector3.Up])
        {
            if (Surface(middle, direction, reach) is not (Vector3 point, Vector3 normal))
            {
                continue;
            }

            if (KindAt(point, normal) is SurfaceKind behind && Drawn(point, normal, direction, behind) is (Vector3 seen, SurfaceKind kind) && m_Breaks.TryGetValue(kind, out MarkLayer? broken))
            {
                float share = 1.1f - (middle.DistanceTo(point) / reach * 0.7f);
                AddFitting(broken, seen, normal, Mathf.Clamp(reach * share, 0.35f, 1.6f), Tone(1) * BurntTone, kind);
                Scatter(kind, seen, normal, 5 + (int)(9 * share), reach);
            }

            AddFitting(m_Soot, point, normal, reach * 2 * (1.15f - (middle.DistanceTo(point) / reach * 0.6f)), Colors.White);
            if (direction == Vector3.Down)
            {
                ground = GroundAt(point);
                BurstPool[] pools = m_Bursts[ground.Value];
                for (int i = 0; i < 4; i++)
                {
                    Vector3 way = new Vector3(0.7f, 1, 0).Rotated(Vector3.Up, (i + GD.Randf()) * Mathf.Pi / 2).Normalized();
                    pools[i % pools.Length].Play(point + (way * 0.2f), way, 3);
                }
            }
        }

        if (water is not null || ground == SurfaceKind.Water)
        {
            return new BlastGround(null, water);
        }

        if (ground is SurfaceKind.Sand or SurfaceKind.Grass)
        {
            // Earth goes up steeply and falls back in lumps.
            BurstPool[] earth = ground == SurfaceKind.Sand ? m_SandJets : m_EarthJets;
            float power = Mathf.Clamp(radius / 8, 0.6f, 1.5f);
            Array.ForEach(earth, pool => pool.Play(position + (Vector3.Up * 0.1f), Vector3.Up, power));
        }
        else
        {
            m_Rubble.Play(position + (Vector3.Up * 0.15f), Vector3.Up);
        }

        return new BlastGround(ground is SurfaceKind kindBelow ? m_Torn.GetValueOrDefault(kindBelow, m_StoneDust) : null, null);
    }

    /// <summary>A hit on a player.</summary>
    /// <param name="direction">Where the bullet goes.</param>
    /// <param name="damage">Share of the full health.</param>
    /// <param name="level">0 = none, 1 = little, 2 = normal, 3 = much, 4 = extreme.</param>
    public void ShowBlood(Vector3 point, Vector3 direction, float damage, int level, Vector3 eye)
    {
        if (level <= 0 || m_Map is null)
        {
            return;
        }

        float power = 0.7f + Mathf.Clamp(damage, 0, 1);
        if (point.DistanceTo(eye) < PartsDistance)
        {
            m_Drops.Play(point, direction, level == 1 ? power * 0.8f : power * 1.2f);
            if (level > 1)
            {
                m_Drops.Play(point, -direction, 0.6f);
                m_Mist.Play(point, direction, power);
            }

            // Two or six more jets in all directions
            for (int i = 0; i < (level - 2) * (level - 1); i++)
            {
                Vector3 aside = (direction + new Vector3(GD.Randf() - 0.5f, GD.Randf() * 0.9f, GD.Randf() - 0.5f)).Normalized();
                m_Drops.Play(point, aside, power * (1.1f + (0.3f * i)));
                m_Mist.Play(point, aside, power * 1.3f);
            }
        }

        // More stains around the first one
        for (int i = 0; i < (level - 2) * 3; i++)
        {
            Vector3 aside = (direction + new Vector3(GD.Randf() - 0.5f, (GD.Randf() * 0.8f) - 0.5f, GD.Randf() - 0.5f) * 1.3f).Normalized();
            if (Surface(point, aside, 5) is (Vector3 place, Vector3 away))
            {
                AddFitting(m_Splashes[GD.Randi() % (uint)m_Splashes.Length], Drawn(place, away, aside).Point, away, (0.3f + (0.5f * GD.Randf())) * power * (level - 1) * 0.6f, BloodTone());
            }
        }

        // Behind the player, as far as it can fly.
        float range = level == 1 ? 1.8f : 3.5f;
        if (Surface(point, direction, range) is (Vector3 wall, Vector3 normal))
        {
            float size = (level == 1 ? 0.3f : 0.55f) * power * (0.7f + (0.5f * point.DistanceTo(wall) / range));
            AddFitting(m_Splashes[GD.Randi() % (uint)m_Splashes.Length], Drawn(wall, normal, direction).Point, normal, size, BloodTone());
        }

        if (level > 1 && Surface(point + (direction * 0.3f), Vector3.Down, 3) is (Vector3 ground, Vector3 up))
        {
            AddFitting(m_Splashes[GD.Randi() % (uint)m_Splashes.Length], ground, up, 0.35f * power, BloodTone());
        }
    }

    /// <summary>Spreads slowly below somebody who lies on the ground.</summary>
    public void ShowPool(Vector3 position, float size = 1)
    {
        if (m_Map is not null && Surface(position + (Vector3.Up * 0.3f), Vector3.Down, 0.7f) is (Vector3 ground, Vector3 normal))
        {
            AddFitting(m_Pools, ground, normal, (0.8f + (GD.Randf() * 0.35f)) * size, BloodTone());
        }
    }

    /// <summary>A little lighter or darker each time.</summary>
    public static Color BloodTone() => m_BloodColor.Lightened(GD.Randf() * 0.06f) with { A = 0.92f };

    /// <summary>Whether something visible stands between a place and the sun. The invisible border of a map does not count.</summary>
    public bool IsInShade(Vector3 place, Vector3 toSun)
    {
        System.Numerics.Vector3 start = ToCore(place);
        System.Numerics.Vector3 way = ToCore(toSun);
        foreach (MapBox box in m_Map?.Boxes ?? [])
        {
            if (box.Bounds.Intersect(start, way) is (float near, _) && near > 0.02f
                && Surface(place + (toSun * (near - 0.02f)), toSun, 0.1f) is (Vector3 point, Vector3 normal) && KindAt(point, normal) is not null)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Null where nothing can be seen, such as at the border of a map.</summary>
    private SurfaceKind? KindAt(Vector3 point, Vector3 normal)
    {
        if (m_Surfaces?.At(ToCore(point), ToCore(normal)) is SurfaceKind seen && m_Fixtures?.IsGoneFrom(point) != true && !HasOwnShape(point))
        {
            return seen;
        }

        if (HasOwnShape(point))
        {
            return m_Fixtures?.Hit(point + (normal * 0.05f), point - (normal * 0.05f))?.Kind;
        }

        return m_Map?.BoxAt(ToCore(point)) is MapBox box && (box.Visible || m_Surfaces is not { Count: > 0 })
            ? m_Content!.Materials.TryGetValue(box.Material, out MaterialInfo? info) ? info.Kind : SurfaceKind.Concrete : null;
    }

    private void Burst(SurfaceKind kind, Vector3 point, Vector3 direction, Vector3 eye)
    {
        if (point.DistanceTo(eye) < PartsDistance)
        {
            foreach (BurstPool pool in m_Bursts[kind])
            {
                pool.Play(point, direction);
            }
        }
    }

    /// <summary>The nearest surface that can be seen. For a vehicle this is its metal, which is a little behind its collision.</summary>
    private (Vector3 Point, Vector3 Normal)? Surface(Vector3 start, Vector3 direction, float range)
    {
        if (m_Map!.FirstHit(ToCore(start), ToCore(direction), range) is not (float distance, System.Numerics.Vector3 side))
        {
            return null;
        }

        Vector3 point = start + (direction * distance);
        if (HasOwnShape(point))
        {
            return m_Fixtures?.Hit(start, start + (direction.Normalized() * (range + 0.1f))) is (Vector3 metal, Vector3 away, _) ? (metal, away) : null;
        }

        return (point, WorldView.ToGodot(side));
    }

    /// <summary>
    /// A single hole lies on what is drawn, not on the box of the collision. In front of the folds of sheet metal it would float and
    /// throw a shadow. At an edge it moves inwards by as much as it would hang over.
    /// </summary>
    private SeatedHole Seated(SurfaceKind kind, Vector3 point, Vector3 normal, float size)
    {
        if (Seat(point, normal) is not (Vector3 first, Vector3 turned, Vector3 boards))
        {
            return new SeatedHole(point, normal, null, size);
        }

        // Only the hole itself and what is broken around it, the rest of the picture is nearly empty. Splinters reach far along the boards.
        float half = size * 0.27f, reach = kind == SurfaceKind.Wood ? size * 0.43f : half;
        // A ridge that is only a little higher would already cover a flat hole in sheet metal.
        (float ahead, float behind) = kind == SurfaceKind.Metal ? (0.004f, 0.012f) : (0.05f, 0.05f);
        var best = new SeatedHole(first, turned, boards, size);
        int most = FreeSides(best);
        // The narrow slope at the edge of a fold or a panel is no place for a hole either, so it may move to every side.
        Vector3 across = normal.Cross(boards).Normalized();
        for (int i = 0; i < 8 && most < 4; i++)
        {
            Vector3 way = (i % 4) switch { 0 => boards * reach, 1 => boards * -reach, 2 => across * half, _ => across * -half };
            if (Seat(first + (way * (i < 4 ? 0.5f : 1.1f)), normal) is (Vector3 place, Vector3 side, Vector3 grain))
            {
                var other = new SeatedHole(place, side, grain, size);
                if (FreeSides(other) is int sides && sides > most)
                {
                    (best, most) = (other, sides);
                }
            }
        }

        return best;

        int FreeSides(SeatedHole hole)
        {
            Vector3 along = hole.Grain!.Value;
            Vector3 up = hole.Normal.Cross(along);
            return new[] { along * reach, along * -reach, up * half, up * -half }.Count(way => m_Surfaces!.Rest(ToCore(hole.Place + way), ToCore(hole.Normal), ahead, behind) is not null);
        }
    }

    private void AddSeated(MarkLayer layer, SurfaceKind kind, Vector3 point, Vector3 normal, float size)
    {
        SeatedHole hole = Seated(kind, point, normal, size);
        layer.Add(hole.Place, hole.Normal, hole.Size, Colors.White, hole.Grain);
    }

    private readonly record struct SeatedHole(Vector3 Place, Vector3 Normal, Vector3? Grain, float Size);

    /// <summary>Bare metal is solid and must not stand in front of a fold, all others only color what is below.</summary>
    private static float RoomOf(SurfaceKind kind) => kind == SurfaceKind.Metal ? 0.012f : 0.05f;

    /// <summary>
    /// Doors, frames and signs are often drawn up to 20 cm in front of the wall that stops the bullets. A mark on that wall would be hidden
    /// behind them, so it belongs where the way of the bullet meets the picture.
    /// </summary>
    /// <param name="direction">Where the bullet goes, or comes out.</param>
    /// <param name="kind">Of the collision, which stays if nothing is in front of it.</param>
    private (Vector3 Point, SurfaceKind Kind) Drawn(Vector3 point, Vector3 normal, Vector3 direction, SurfaceKind kind = SurfaceKind.Concrete)
    {
        const float reach = 0.24f;
        float slope = direction.Dot(normal);
        if (m_Surfaces is null || Mathf.Abs(slope) < 0.05f || HasOwnShape(point))
        {
            return (point, kind);
        }

        Vector3 back = slope < 0 ? -direction : direction;
        float range = Mathf.Min(reach / Mathf.Abs(slope), 0.6f);
        // Not beyond another wall that the bullet came through
        range = m_Map!.FirstHit(ToCore(point + (normal * 0.02f)), ToCore(back), range) is (float distance, _) ? Mathf.Max(0, distance) : range;
        return m_Surfaces.Front(ToCore(point), ToCore(back), range) is var (place, side, _, front) && WorldView.ToGodot(side).Dot(normal) > 0.5f && m_Fixtures?.IsGoneFrom(WorldView.ToGodot(place)) != true
            ? (WorldView.ToGodot(place), front) : (point, kind);
    }

    /// <summary>The same place on the picture of the map, or null for things that are not part of it.</summary>
    private (Vector3 Point, Vector3 Normal, Vector3 Grain)? Seat(Vector3 point, Vector3 normal) =>
        !HasOwnShape(point) && m_Surfaces?.Rest(ToCore(point), ToCore(normal), 0.06f, 0.12f) is var (place, side, grain, _)
        && WorldView.ToGodot(side).Dot(normal) > 0.2f ? (WorldView.ToGodot(place), WorldView.ToGodot(side), WorldView.ToGodot(grain)) : null;

    /// <summary>Large marks get smaller until nothing of them hangs over an edge.</summary>
    /// <param name="kind">Of a broken place, nothing for stains.</param>
    /// <returns>Its size, 0 if there is no room.</returns>
    private float AddFitting(MarkLayer layer, Vector3 point, Vector3 normal, float size, Color color, SurfaceKind? kind = null)
    {
        Vector3? grain = null;
        bool isFlat = false;
        if (kind is not null && Seat(point, normal) is (Vector3 place, Vector3 side, Vector3 boards))
        {
            (point, normal, grain, isFlat) = (place, side, boards, kind == SurfaceKind.Metal);
        }

        // What stands in front of its collision ends where its picture ends.
        float room = RoomOf(isFlat ? SurfaceKind.Metal : SurfaceKind.Concrete);
        isFlat |= Surface(point + (normal * 0.05f), -normal, 0.1f) is null;
        Vector3 across = Mathf.Abs(normal.Y) > 0.9f ? Vector3.Right : Vector3.Up;
        Vector3 along = normal.Cross(across);
        for (int i = 0; i < 4; i++, size *= 0.65f)
        {
            float half = size * 0.42f;
            if (Behind(across * half) && Behind(across * -half) && Behind(along * half) && Behind(along * -half))
            {
                layer.Add(point, normal, size, color, grain);
                return size;
            }
        }

        return 0;

        bool Behind(Vector3 offset) => isFlat ? m_Surfaces!.Rest(ToCore(point + offset), ToCore(normal), room, room) is not null
            : Surface(point + offset + (normal * 0.1f), -normal, 0.2f) is not null;
    }

    private static System.Numerics.Vector3 ToCore(Vector3 value) => new(value.X, value.Y, value.Z);
}

/// <param name="Dust">Color of what an explosion tears out of the ground, nothing if it is in the air or in water.</param>
/// <param name="Water">Height of the water above it, a little below 0 if it floats, or nothing on land.</param>
public readonly record struct BlastGround(Color? Dust, float? Water)
{
    /// <summary>From here on no fire comes out of the water.</summary>
    public const float Deep = 0.35f;
}
