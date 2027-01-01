using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;

namespace SubnetZero.Core;

/// <summary>How a part of the collision behaves when a bullet hits it.</summary>
public enum BoxBuild : byte
{
    /// <summary>A wall. Its thickness decides.</summary>
    Wall,

    /// <summary>Hollow, with metal around it, like the lower half of a car.</summary>
    Sheet,

    /// <summary>Hollow, with windows and thin pillars around it.</summary>
    Glass,

    /// <summary>Nothing gets through, however strong it is: the engine and the wheels of a car.</summary>
    Block,
}

/// <param name="Visible">False for collision that is drawn by the model of the map.</param>
/// <param name="Build">Anything but <see cref="BoxBuild.Wall"/> belongs to a vehicle or something like it.</param>
/// <param name="Boards">Thickness of the boards around a hollow wall, such as a wooden crate, or 0 if it is solid.</param>
/// <param name="Density">Meters of an ordinary wall that one meter of it counts for.</param>
/// <param name="ShellShare">Less than 1 for a piece of something that lies askew, see <see cref="MapThing.AddBoxes"/>.</param>
public sealed record MapBox(Aabb Bounds, string Material, bool Visible, BoxBuild Build = BoxBuild.Wall, float Boards = 0, float Density = 1, float ShellShare = 1)
{
    /// <summary>Meters of a wall that one side of a hollow part counts for, or 0.</summary>
    public float Shell => ShellShare * Build switch
    {
        BoxBuild.Sheet => 0.035f,
        BoxBuild.Glass => 0.012f,
        _ => Boards,
    };
}

/// <summary>Something large that stands on the map for the whole match and never disappears, such as a car.</summary>
/// <param name="Type">Has at least one part in <see cref="DecorInfo.Solids"/>.</param>
/// <param name="Yaw">Always a multiple of 90 degrees, in radians.</param>
/// <param name="Paint">Another color than the one of the model, or null.</param>
public sealed record MapFixture(DecorInfo Type, Vector3 Position, float Yaw, string? Paint = null);

/// <summary>An area that scripts are told about when somebody enters or leaves it.</summary>
public sealed record MapZone(string Name, Aabb Bounds);

/// <param name="Group">Optional name of a side, such as "attack". The mode decides who starts where.</param>
public sealed record SpawnPoint(Vector3 Position, float Yaw, string Group = "");

/// <summary>A picture laid on the ground, such as a hole in the road. Only for the eyes.</summary>
/// <param name="Look">Name of a material with "sheet", its whole picture is shown.</param>
/// <param name="Size">Width and length in meters.</param>
public sealed record MapOverlay(string Look, Vector3 Position, Vector2 Size, float Yaw);

/// <summary>
/// A small thing that is only there for the eyes, such as weeds along a wall. It stops nobody and no bullet, cannot break, and scripts
/// do not know of it. Everybody sees it, at every quality.
/// </summary>
/// <param name="Part">Name of one part of the model, or empty for the whole model.</param>
public sealed record MapDetail(string Model, string Part, Vector3 Position, float Yaw, float Scale, float Lean = 0, float Stretch = 1)
{
    /// <summary>It leans first and is turned afterwards.</summary>
    public Quaternion Turn => Quaternion.CreateFromAxisAngle(Vector3.UnitY, Yaw) * Quaternion.CreateFromAxisAngle(Vector3.UnitX, Lean);
}

/// <summary>Blades of grass that grow out of the ground of a map. Only for the eyes, everybody sees them at the same height.</summary>
/// <param name="Picture">Where grass grows, how high and in which color, written by tools/assets/lawn.py.</param>
/// <param name="Look">Name of a material with "sheet": short grass in the upper half, long grass in the lower one.</param>
/// <param name="Reach">The picture goes from minus this to plus this in x and z, in meters.</param>
public sealed record MapLawn(string Picture, string Look, float Reach)
{
    /// <summary>Length of a blade where the picture is brightest, in meters. Nobody can hide in that.</summary>
    public const float Longest = 0.16f;
}

/// <summary>Ivy on the wall of a house. Only for the eyes.</summary>
/// <param name="Position">Where it leaves the ground, on the surface of the wall.</param>
/// <param name="Yaw">Where the wall looks, in radians like the direction of a starting point.</param>
/// <param name="Seed">Another number makes another plant.</param>
public sealed record MapClimber(Vector3 Position, float Yaw, float Width, float Height, int Seed);

/// <summary>What wind and time bring to a map: leaves, small stones and grass in the joints, and plants on walls.</summary>
/// <param name="Litter">0 for a clean place, 1 for an old street.</param>
public sealed record MapGrowth(float Litter, IReadOnlyList<MapClimber> Climbers)
{
    /// <summary>So many fit on a map.</summary>
    public const int Most = 32;

    public static MapGrowth None { get; } = new(0, []);
}

/// <summary>Trees on the hills around a map, far beyond its border. They are pictures that turn to the eye, nothing collides with them.</summary>
/// <param name="Look">Name of a material with "sheet": every kind of tree has a row with pictures from eight sides, see tools/assets/photo_far_trees.py.</param>
public sealed record MapForest(string Look, IReadOnlyList<MapTree> Trees)
{
    /// <summary>So many fit on a map.</summary>
    public const int Most = 6000;
}

/// <param name="Position">Where the trunk leaves the ground.</param>
/// <param name="Size">Height and width of the picture in meters.</param>
/// <param name="Kind">Row in the picture, from 0.</param>
/// <param name="Yaw">In radians.</param>
/// <param name="Tint">Color of the leaves, as #rrggbb.</param>
public readonly record struct MapTree(Vector3 Position, float Size, int Kind, float Yaw, string Tint);

/// <summary>
/// Collision geometry and spawn points. Phase 1 maps consist of boxes only;
/// the final format (glTF plus JSON markers) follows with the mod loader.
/// </summary>
public sealed class GameMap
{
    public const int MaxOverlays = 64;
    public const int MaxThings = 255;

    public const int MaxDetails = 600;

    private GameMap(string id, IReadOnlyList<MapBox> boxes, IReadOnlyList<SpawnPoint> spawns, IReadOnlyList<MapZone> zones, IReadOnlyList<MapDecor> decor, string? model, string nameKey, MapLight light, WaterPlan? water)
    {
        Id = id;
        Boxes = boxes;
        Spawns = spawns;
        Zones = zones;
        Decor = decor;
        Model = model;
        NameKey = nameKey;
        Light = light;
        Water = water;
        (EdgeMin, EdgeMax) = FindEdge(boxes, spawns);
    }

    /// <summary>Nobody gets further than this, however high somebody jumps. Only x and z count.</summary>
    public Vector3 EdgeMin { get; }

    public Vector3 EdgeMax { get; }

    /// <summary>Inside of the invisible border if there is one, otherwise the outer edge of everything.</summary>
    private static (Vector3 Min, Vector3 Max) FindEdge(IReadOnlyList<MapBox> boxes, IReadOnlyList<SpawnPoint> spawns)
    {
        if (boxes.Count == 0)
        {
            return (new Vector3(float.MinValue), new Vector3(float.MaxValue));
        }

        Vector3 min = boxes[0].Bounds.Min, max = boxes[0].Bounds.Max;
        float top = max.Y;
        foreach (MapBox box in boxes)
        {
            (min, max, top) = (Vector3.Min(min, box.Bounds.Min), Vector3.Max(max, box.Bounds.Max), MathF.Max(top, box.Bounds.Max.Y));
        }

        Vector3 inside = spawns[0].Position, whole = max - min;
        foreach (MapBox box in boxes)
        {
            Vector3 size = box.Bounds.Max - box.Bounds.Min;
            if (box.Visible || box.Bounds.Max.Y < top || size.Y < 5 || (size.X < whole.X * 0.8f && size.Z < whole.Z * 0.8f))
            {
                continue;
            }

            // A long upright box on one side of the starting points
            if (size.X > size.Z)
            {
                (min.Z, max.Z) = box.Bounds.Max.Z < inside.Z ? (MathF.Max(min.Z, box.Bounds.Max.Z), max.Z) : (min.Z, box.Bounds.Min.Z > inside.Z ? MathF.Min(max.Z, box.Bounds.Min.Z) : max.Z);
            }
            else
            {
                (min.X, max.X) = box.Bounds.Max.X < inside.X ? (MathF.Max(min.X, box.Bounds.Max.X), max.X) : (min.X, box.Bounds.Min.X > inside.X ? MathF.Min(max.X, box.Bounds.Min.X) : max.X);
            }
        }

        return (min, max);
    }

    public string Id { get; }
    public IReadOnlyList<MapBox> Boxes { get; }
    public IReadOnlyList<SpawnPoint> Spawns { get; }

    public IReadOnlyList<MapZone> Zones { get; }

    /// <summary>Loose things that can break. They are not part of the collision.</summary>
    public IReadOnlyList<MapDecor> Decor { get; }

    /// <summary>Cars and the like. Their collision is part of <see cref="Boxes"/>, their windows are the last entries of <see cref="Decor"/>.</summary>
    public IReadOnlyList<MapFixture> Fixtures { get; private init; } = [];

    /// <summary>
    /// Cars and the like where nobody gets to, only for the picture: they have no collision, stay whole and may stand in any direction.
    /// </summary>
    public IReadOnlyList<MapDecor> Scenery { get; private init; } = [];

    /// <summary>Where walls and ceilings can be blown open, in the order of the file.</summary>
    public IReadOnlyList<Breach> Breaches { get; private init; } = [];

    /// <summary>Glass in the model that can break. Found when somebody asks for it the first time.</summary>
    public IReadOnlyList<MapPane> Panes => m_Panes.Value;

    private Lazy<IReadOnlyList<MapPane>> m_Panes = new([]);

    /// <summary>Windows farther away from the border stay whole.</summary>
    public const float OutskirtsReach = 45;

    /// <summary>What stands beyond the border, for the windows there.</summary>
    public Outskirts Outskirts => m_Outskirts.Value;

    private Lazy<Outskirts> m_Outskirts = new(() => new Outskirts());

    /// <param name="find">Finds the glass in the model. Only called for maps that are played.</param>
    /// <param name="surroundings">Finds what stands beyond the border.</param>
    public GameMap WithPanes(Func<IReadOnlyList<MapPane>> find, Func<GameMap, Outskirts>? surroundings = null)
    {
        m_Panes = new(() => [.. find().Where(CanBreak)]);
        m_Outskirts = new(() => surroundings?.Invoke(this) ?? new Outskirts());
        return this;
    }

    /// <summary>Beyond the invisible border.</summary>
    public bool IsOutside(Vector3 point) => point.X <= EdgeMin.X || point.X >= EdgeMax.X || point.Z <= EdgeMin.Z || point.Z >= EdgeMax.Z;

    /// <summary>How far it is to the border in a direction, 0 if the point is beyond it.</summary>
    public float ToBorder(Vector3 from, Vector3 direction)
    {
        return IsOutside(from) ? 0 : MathF.Min(Along(from.X, direction.X, EdgeMin.X, EdgeMax.X), Along(from.Z, direction.Z, EdgeMin.Z, EdgeMax.Z));

        static float Along(float at, float way, float low, float high) => MathF.Abs(way) < 1e-6f ? float.PositiveInfinity : ((way > 0 ? high : low) - at) / way;
    }

    /// <summary>True if one can see a window beyond the border from here.</summary>
    public bool SeesOutside(Vector3 from, MapPane pane, Vector3 point)
    {
        Vector3 way = point - from;
        float length = way.Length() - 0.12f;
        if (length <= 0 || (!pane.IsClear && Vector3.Dot(way, pane.Normal) >= 0))
        {
            return false;
        }

        way = Vector3.Normalize(way);
        float border = ToBorder(from, way), start = MathF.Max(0, MathF.Min(border, length) - 0.1f);
        return IsFreeLine(from, way * start) && Outskirts.FirstHit(from + (way * start), way, length - start) is null;
    }

    /// <summary>Only glass that a bullet can reach. What falls together with a wall belongs to the wall.</summary>
    private bool CanBreak(MapPane pane)
    {
        if (IsOutside(pane.Center))
        {
            Vector3 middle = (EdgeMin + EdgeMax) / 2, way = Vector3.Max(Vector3.Zero, Vector3.Max(EdgeMin - pane.Center, pane.Center - EdgeMax));
            // Not those on the far side of a house. The nearest corner of the map decides.
            Vector3 near = new(pane.Normal.X > 0 ? EdgeMax.X : EdgeMin.X, middle.Y, pane.Normal.Z > 0 ? EdgeMax.Z : EdgeMin.Z);
            return MathF.Max(way.X, way.Z) <= OutskirtsReach && (pane.IsClear || Vector3.Dot(near - pane.Center, pane.Normal) > 0.1f);
        }

        foreach (float side in pane.IsClear ? new[] { 1f, -1f } : [1f])
        {
            Vector3 front = pane.Center + (pane.Normal * side * (MapPane.Depth + 0.02f));
            if (front.X > EdgeMin.X && front.X < EdgeMax.X && front.Z > EdgeMin.Z && front.Z < EdgeMax.Z && IsFree(new Aabb(front, front)))
            {
                return !Breaches.Any(breach => breach.Bounds.Overlaps(new Aabb(pane.Bounds.Min - new Vector3(0.1f), pane.Bounds.Max + new Vector3(0.1f))));
            }
        }

        return false;
    }

    /// <summary>One for each of <see cref="Breaches"/>, or empty if everything is whole.</summary>
    public IReadOnlyList<byte> Stages { get; private init; } = [];

    /// <summary>Crates, vehicles, parasols and fences that explosions push around.</summary>
    public IReadOnlyList<MapThing> Things { get; private init; } = [];

    /// <summary>Where they are, one for each of <see cref="Things"/>, or empty if all of them are at home.</summary>
    public IReadOnlyList<ThingPlace> Places { get; private init; } = [];

    /// <summary>The same map before anything was blown open or pushed away. Two states of a match have the same one.</summary>
    public GameMap Original => m_Original ?? this;

    private readonly GameMap? m_Original;

    /// <summary>Without the windows of the fixtures.</summary>
    public IEnumerable<MapDecor> LooseDecor => Decor.Take(Decor.Count - Fixtures.Sum(fixture => fixture.Type.Panes?.Count ?? 0));

    public string NameKey { get; }

    /// <summary>Optional model that is only drawn. Collision always comes from the boxes.</summary>
    public string? Model { get; }

    /// <summary>Only for the picture, it changes nothing in the game.</summary>
    public MapLight Light { get; }

    /// <summary>
    /// Only for the picture: draws a surface with another material than the one that the model and the boxes name. The original
    /// still decides about steps, marks and what a bullet gets through.
    /// </summary>
    public IReadOnlyDictionary<string, string> Looks { get; private init; } = new Dictionary<string, string>();

    public IReadOnlyList<MapOverlay> Overlays { get; private init; } = [];

    /// <summary>Small things for the eyes.</summary>
    public IReadOnlyList<MapDetail> Details { get; private init; } = [];

    /// <summary>Blades of grass on the ground, or null.</summary>
    public MapLawn? Lawn { get; private init; }
    public MapGrowth Growth { get; private init; } = MapGrowth.None;

    /// <summary>Trees far away, or null.</summary>
    public MapForest? Forest { get; private init; }

    /// <summary>The material that is drawn for the name of one.</summary>
    public string LookOf(string material) => Looks.GetValueOrDefault(material, material);

    /// <summary>Heights of the storeys from low to high, for a plan of each one. Empty on maps that lie mostly on one level.</summary>
    public IReadOnlyList<float> Floors { get; private init; } = [];

    /// <summary>There are ways through which one only gets crouching, and bots use them. Costs time while loading, therefore only where a map says so.</summary>
    public bool HasCrawlways { get; private init; }

    /// <summary>Buttons that switch the red alarm on and off, for maps with <see cref="MapLight.RedAlert"/>.</summary>
    public IReadOnlyList<Vector3> AlarmButtons { get; private init; } = [];

    /// <summary>The storey somebody at this height is on, or null if the map has only one plan.</summary>
    public float? FloorAt(float height)
    {
        float? floor = null;
        foreach (float next in Floors)
        {
            // On the last steps of a stair the next storey counts already.
            if (floor is null || next < height + 0.8f)
            {
                floor = next;
            }
        }

        return floor;
    }

    /// <summary>Water that rises during a match, or null on most maps.</summary>
    public WaterPlan? Water { get; }

    /// <summary>Basins and the sea. What is loose floats on them, nobody swims there.</summary>
    public IReadOnlyList<MapPool> Pools { get; private init; } = [];

    public static GameMap Parse(string id, string json)
    {
        using JsonDocument document = JsonDocument.Parse(json);
        var boxes = new List<MapBox>();
        foreach (JsonElement box in document.RootElement.GetProperty("boxes").EnumerateArray())
        {
            Vector3 center = ReadVector(box.GetProperty("center"));
            Vector3 half = ReadVector(box.GetProperty("size")) / 2f;
            if (half.X <= 0f || half.Y <= 0f || half.Z <= 0f)
            {
                throw new InvalidDataException($"Map '{id}' contains a box without volume.");
            }

            boxes.Add(new MapBox(new Aabb(center - half, center + half), box.GetProperty("material").GetString() ?? "",
                !box.TryGetProperty("visible", out JsonElement visible) || visible.GetBoolean()));
        }

        var spawns = new List<SpawnPoint>();
        foreach (JsonElement spawn in document.RootElement.GetProperty("spawns").EnumerateArray())
        {
            float degrees = spawn.GetProperty("yaw").GetSingle();
            string group = spawn.TryGetProperty("group", out JsonElement name) ? name.GetString() ?? "" : "";
            spawns.Add(new SpawnPoint(ReadVector(spawn.GetProperty("position")), degrees * MathF.PI / 180f, group));
        }

        if (spawns.Count == 0)
        {
            throw new InvalidDataException($"Map '{id}' has no spawn points.");
        }

        var zones = new List<MapZone>();
        if (document.RootElement.TryGetProperty("zones", out JsonElement zoneList))
        {
            foreach (JsonElement zone in zoneList.EnumerateArray())
            {
                Vector3 center = ReadVector(zone.GetProperty("center"));
                Vector3 half = ReadVector(zone.GetProperty("size")) / 2f;
                zones.Add(new MapZone(zone.GetProperty("name").GetString() ?? "", new Aabb(center - half, center + half)));
            }
        }

        List<MapDecor> decor = ReadThings(document.RootElement, "decor");
        if (decor.Count > DecorField.MaxPieces)
        {
            throw new InvalidDataException($"Map '{id}' has {decor.Count} pieces of decoration. {DecorField.MaxPieces} are possible.");
        }

        string? model = document.RootElement.TryGetProperty("model", out JsonElement file) ? file.GetString() : null;
        string nameKey = document.RootElement.TryGetProperty("nameKey", out JsonElement key) ? key.GetString() ?? id : id;
        MapLight light = document.RootElement.TryGetProperty("light", out JsonElement weather) ? MapLight.Read(id, weather) : new MapLight();
        Dictionary<string, string> looks = [];
        if (document.RootElement.TryGetProperty("looks", out JsonElement others))
        {
            foreach (JsonProperty entry in others.EnumerateObject())
            {
                looks[entry.Name] = entry.Value.GetString() ?? entry.Name;
            }
        }

        List<MapOverlay> overlays = [];
        if (document.RootElement.TryGetProperty("overlays", out JsonElement pictures))
        {
            foreach (JsonElement picture in pictures.EnumerateArray())
            {
                JsonElement size = picture.GetProperty("size");
                float degrees = picture.TryGetProperty("yaw", out JsonElement yaw) ? yaw.GetSingle() : 0;
                overlays.Add(new MapOverlay(picture.GetProperty("look").GetString() ?? "", ReadVector(picture.GetProperty("position")), new Vector2(size[0].GetSingle(), size[1].GetSingle()), degrees * MathF.PI / 180f));
            }

            if (overlays.Count > MaxOverlays)
            {
                throw new InvalidDataException($"Map '{id}' has {overlays.Count} overlays. {MaxOverlays} are possible.");
            }
        }

        List<MapDetail> details = [];
        if (document.RootElement.TryGetProperty("details", out JsonElement small))
        {
            foreach (JsonElement detail in small.EnumerateArray())
            {
                float degrees = detail.TryGetProperty("yaw", out JsonElement yaw) ? yaw.GetSingle() : 0;
                float scale = detail.TryGetProperty("scale", out JsonElement size) ? size.GetSingle() : 1;
                string part = detail.TryGetProperty("part", out JsonElement name) ? name.GetString() ?? "" : "";
                float lean = detail.TryGetProperty("lean", out JsonElement tip) ? tip.GetSingle() : 0;
                float stretch = detail.TryGetProperty("stretch", out JsonElement length) ? length.GetSingle() : 1;
                if (!(scale is >= 0.1f and <= 10 && stretch is >= 0.1f and <= 10))
                {
                    throw new InvalidDataException($"Map '{id}': 'scale' and 'stretch' of a detail must be between 0.1 and 10.");
                }

                details.Add(new MapDetail(detail.GetProperty("model").GetString() ?? "", part, ReadVector(detail.GetProperty("position")), degrees * MathF.PI / 180f, scale, lean * MathF.PI / 180f, stretch));
            }

            if (details.Count > MaxDetails)
            {
                throw new InvalidDataException($"Map '{id}' has {details.Count} details. {MaxDetails} are possible.");
            }
        }

        WaterPlan? water = document.RootElement.TryGetProperty("water", out JsonElement flood) ? WaterPlan.Read(id, flood) : null;
        List<MapPool> pools = [];
        if (document.RootElement.TryGetProperty("pools", out JsonElement basins))
        {
            foreach (JsonElement basin in basins.EnumerateArray())
            {
                Vector3 center = ReadVector(basin.GetProperty("center"));
                Vector3 half = ReadVector(basin.GetProperty("size")) / 2f;
                if (!(half.X > 0 && half.Y > 0 && half.Z > 0))
                {
                    throw new InvalidDataException($"Map '{id}' contains a pool without volume.");
                }

                pools.Add(new MapPool(new Aabb(center - half, center + half)));
            }
        }

        return new GameMap(id, boxes, spawns, zones, decor, model, nameKey, light, water)
        {
            Pools = pools,
            Looks = looks,
            Overlays = overlays,
            Details = details,
            Lawn = ReadLawn(id, document.RootElement),
            Growth = ReadGrowth(id, document.RootElement),
            Forest = ReadForest(id, document.RootElement),
            Breaches = ReadBreaches(id, document.RootElement),
            Things = Counted(id, [.. ReadThings(id, document.RootElement, boxes), .. FindFences(details)]),
            Scenery = ReadThings(document.RootElement, "scenery"),
            Floors = document.RootElement.TryGetProperty("floors", out JsonElement floors) ? [.. floors.EnumerateArray().Select(floor => floor.GetSingle()).Order()] : [],
            AlarmButtons = document.RootElement.TryGetProperty("alarmButtons", out JsonElement buttons) ? [.. buttons.EnumerateArray().Select(ReadVector)] : [],
            HasCrawlways = document.RootElement.TryGetProperty("crawlways", out JsonElement crawlways) && crawlways.GetBoolean(),
        };
    }

    private static MapGrowth ReadGrowth(string id, JsonElement root)
    {
        if (!root.TryGetProperty("growth", out JsonElement growth))
        {
            return MapGrowth.None;
        }

        float litter = growth.TryGetProperty("litter", out JsonElement amount) ? amount.GetSingle() : 0;
        List<MapClimber> climbers = [];
        foreach (JsonElement climber in growth.TryGetProperty("climbers", out JsonElement all) ? all.EnumerateArray() : default)
        {
            climbers.Add(new MapClimber(ReadVector(climber.GetProperty("position")), climber.GetProperty("yaw").GetSingle() * MathF.PI / 180, climber.GetProperty("width").GetSingle(), climber.GetProperty("height").GetSingle(), climber.TryGetProperty("seed", out JsonElement seed) ? seed.GetInt32() : climbers.Count));
        }

        return litter is >= 0 and <= 2 && climbers.Count <= MapGrowth.Most && climbers.TrueForAll(climber => climber.Width is > 0 and <= 12 && climber.Height is > 0 and <= 12) ? new MapGrowth(litter, climbers)
            : throw new InvalidDataException($"Map '{id}': 'litter' must be between 0 and 2, and a map can have {MapGrowth.Most} climbers of up to 12 m.");
    }

    private static MapLawn? ReadLawn(string id, JsonElement root)
    {
        if (!root.TryGetProperty("lawn", out JsonElement lawn))
        {
            return null;
        }

        float reach = lawn.GetProperty("reach").GetSingle();
        return reach is >= 1 and <= 100 ? new MapLawn(lawn.GetProperty("picture").GetString() ?? "", lawn.GetProperty("look").GetString() ?? "", reach)
            : throw new InvalidDataException($"Map '{id}': 'reach' of the lawn must be between 1 and 100 m.");
    }

    private static MapForest? ReadForest(string id, JsonElement root)
    {
        if (!root.TryGetProperty("forest", out JsonElement forest))
        {
            return null;
        }

        // Many of them, so every tree is only a row of numbers: x, y, z, size, kind, yaw, number of the tint.
        string[] tints = [.. forest.GetProperty("tints").EnumerateArray().Select(tint => tint.GetString() ?? "")];
        List<MapTree> trees = [];
        foreach (JsonElement row in forest.GetProperty("trees").EnumerateArray())
        {
            float[] numbers = [.. row.EnumerateArray().Select(number => number.GetSingle())];
            if (numbers.Length != 7 || !numbers.All(float.IsFinite) || numbers[3] is < 0.5f or > 60 || numbers[4] is < 0 or > 15 || numbers[6] < 0 || numbers[6] >= tints.Length)
            {
                throw new InvalidDataException($"Map '{id}': a tree of the forest needs x, y, z, size (0.5 to 60 m), kind (from 0), yaw and the number of a tint.");
            }

            trees.Add(new MapTree(new Vector3(numbers[0], numbers[1], numbers[2]), numbers[3], (int)numbers[4], numbers[5] * MathF.PI / 180, tints[(int)numbers[6]]));
        }

        if (trees.Count > MapForest.Most || tints.Any(tint => tint.Length != 7 || tint[0] != '#' || !tint.Skip(1).All(char.IsAsciiHexDigit)))
        {
            throw new InvalidDataException($"Map '{id}': at most {MapForest.Most} trees are possible in the forest, and tints look like #5c6e3e.");
        }

        return new MapForest(forest.GetProperty("look").GetString() ?? "", trees);
    }

    private static List<MapDecor> ReadThings(JsonElement root, string name)
    {
        List<MapDecor> result = [];
        if (root.TryGetProperty(name, out JsonElement things))
        {
            foreach (JsonElement thing in things.EnumerateArray())
            {
                float degrees = thing.TryGetProperty("yaw", out JsonElement yaw) ? yaw.GetSingle() : 0;
                result.Add(new MapDecor(thing.GetProperty("type").GetString() ?? "", ReadVector(thing.GetProperty("position")), degrees * MathF.PI / 180f, thing.TryGetProperty("paint", out JsonElement paint) ? paint.GetString() : null,
                    thing.TryGetProperty("sink", out JsonElement sink) ? sink.GetSingle() : 0));
            }
        }

        return result;
    }

    /// <summary>Panels of a construction fence and what they stand in are details. Those of the same place belong together.</summary>
    private const string FencePanel = "/site_fence.glb";

    /// <summary>How wide, high and thick a panel is, and how high its lower edge is above the ground.</summary>
    private static readonly Vector3 m_FenceSize = new(3.48f, 1.97f, 0.06f);
    private const float FenceGap = 0.03f;
    private static readonly Vector3 m_FootSize = new(0.24f, 0.13f, 0.72f);

    private static List<MapThing> ReadThings(string id, JsonElement root, IReadOnlyList<MapBox> boxes)
    {
        List<MapThing> things = [];
        if (!root.TryGetProperty("things", out JsonElement list))
        {
            return things;
        }

        HashSet<int> taken = [];
        foreach (JsonElement entry in list.EnumerateArray())
        {
            if (!Enum.TryParse(entry.GetProperty("kind").GetString(), ignoreCase: true, out ThingKind kind) || kind is not (ThingKind.Crate or ThingKind.Parasol))
            {
                throw new InvalidDataException($"Map '{id}': a movable thing needs a 'kind': crate or parasol.");
            }

            if (!Enum.TryParse(entry.TryGetProperty("material", out JsonElement name) ? name.GetString() : "wood", ignoreCase: true, out DecorMaterial material) || !Enum.IsDefined(material))
            {
                throw new InvalidDataException($"Map '{id}': the 'material' of a movable thing does not exist.");
            }

            Vector3 center = ReadVector(entry.GetProperty("center")), half = ReadVector(entry.GetProperty("size")) / 2, spare = new(0.01f);
            var bounds = new Aabb(center - half, center + half);
            Aabb around = new(bounds.Min - spare, bounds.Max + spare);
            List<int> own = [.. Enumerable.Range(0, boxes.Count).Where(index => Vector3.Min(boxes[index].Bounds.Min, around.Min) == around.Min && Vector3.Max(boxes[index].Bounds.Max, around.Max) == around.Max)];
            if (own.Count == 0 || own.Exists(index => !taken.Add(index)) || MathF.Min(half.X, MathF.Min(half.Y, half.Z)) < 0.1f || half.Length() > 5)
            {
                throw new InvalidDataException($"Map '{id}': the movable thing at {center} needs a box of its own inside of it.");
            }

            things.Add(new MapThing(kind, bounds, material, own).Weighed(boxes));
        }

        return things;
    }

    private static IEnumerable<MapThing> FindFences(List<MapDetail> details)
    {
        // Two panels share a clamp, and the one that is the first in the list takes it along.
        HashSet<int> clamps = [.. Enumerable.Range(0, details.Count).Where(i => details[i].Model.EndsWith(FencePanel, StringComparison.Ordinal) && details[i].Part == "clamp")];
        for (int i = 0; i < details.Count; i++)
        {
            MapDetail panel = details[i];
            if (!panel.Model.EndsWith(FencePanel, StringComparison.Ordinal) || !panel.Part.StartsWith("panel", StringComparison.Ordinal))
            {
                continue;
            }

            Vector3 size = m_FenceSize * new Vector3(panel.Stretch, 1, 1) * panel.Scale;
            Quaternion turn = panel.Turn;
            Vector3 center = panel.Position + Vector3.Transform(new Vector3(0, (size.Y / 2) + FenceGap, 0), turn);
            Vector3 reach = (Vector3.Abs(Vector3.Transform(Vector3.UnitX, turn)) * size.X) + (Vector3.Abs(Vector3.Transform(Vector3.UnitY, turn)) * size.Y) + (Vector3.Abs(Vector3.Transform(Vector3.UnitZ, turn)) * size.Z);
            int[] own = [i, .. Enumerable.Range(0, details.Count).Where(other => details[other].Model == panel.Model && details[other].Part.StartsWith("tarp", StringComparison.Ordinal) && Vector3.DistanceSquared(details[other].Position, panel.Position) < 0.01f)
                .Concat(clamps.Where(clamp => MathF.Abs(Vector3.Distance(details[clamp].Position, panel.Position) - (size.X / 2)) < 0.15f).ToList())];
            clamps.ExceptWith(own);
            yield return new MapThing(ThingKind.Fence, new Aabb(center - (reach / 2), center + (reach / 2)), DecorMaterial.Metal, [], -1, own) { Slant = turn }.Weighed([], size);
        }

        for (int i = 0; i < details.Count; i++)
        {
            MapDetail foot = details[i];
            if (foot.Model.EndsWith(FencePanel, StringComparison.Ordinal) && foot.Part == "foot")
            {
                Vector3 size = m_FootSize * foot.Scale, center = foot.Position + Vector3.Transform(new Vector3(0, size.Y / 2, 0), foot.Turn);
                Vector3 reach = (Vector3.Abs(Vector3.Transform(Vector3.UnitX, foot.Turn)) * size.X) + (Vector3.Abs(Vector3.Transform(Vector3.UnitY, foot.Turn)) * size.Y) + (Vector3.Abs(Vector3.Transform(Vector3.UnitZ, foot.Turn)) * size.Z);
                yield return new MapThing(ThingKind.Foot, new Aabb(center - (reach / 2), center + (reach / 2)), DecorMaterial.Ceramic, [], -1, [i]) { Slant = foot.Turn }.Weighed([], size);
            }
        }
    }

    private static List<Breach> ReadBreaches(string id, JsonElement root)
    {
        List<Breach> breaches = [];
        if (!root.TryGetProperty("breaches", out JsonElement list))
        {
            return breaches;
        }

        foreach (JsonElement entry in list.EnumerateArray())
        {
            if (!Enum.TryParse(entry.GetProperty("kind").GetString(), ignoreCase: true, out BreachKind kind) || !Enum.IsDefined(kind))
            {
                throw new InvalidDataException($"Map '{id}': a breakable wall needs a 'kind': concrete, brick, sheet or wood.");
            }

            Vector3 center = ReadVector(entry.GetProperty("center"));
            Vector3 half = ReadVector(entry.GetProperty("size")) / 2f;
            int variant = entry.TryGetProperty("variant", out JsonElement number) ? number.GetInt32() : breaches.Count % Breach.Variants;
            var breach = new Breach(kind, new Aabb(center - half, center + half), variant);
            Vector2 size = breach.HalfSize * 2;
            if (half.X <= 0 || half.Y <= 0 || half.Z <= 0 || size.X is < 1.4f or > 6 || size.Y < (breach.IsCeiling ? 1.4f : 2.1f) || size.Y > 6 || breach.HalfDepth > 0.6f)
            {
                throw new InvalidDataException($"Map '{id}': a breakable wall has to be 1.4 to 6 m wide, 2.1 to 6 m high and at most 1.2 m thick.");
            }

            breaches.Add(breach);
        }

        return breaches.Count <= MaxBreaches ? breaches : throw new InvalidDataException($"Map '{id}' has {breaches.Count} breakable walls. {MaxBreaches} are possible.");
    }

    public const int MaxBreaches = 200;

    /// <summary>
    /// The map with holes in some of its walls. A map never changes, so everybody who still uses the old one is safe,
    /// also in another thread.
    /// </summary>
    /// <param name="stages">One for each of <see cref="Breaches"/>. Missing ones are whole.</param>
    public GameMap WithStages(IReadOnlyList<byte> stages) => With(stages, Places);

    /// <summary>The map with some of its large things somewhere else. The holes in its walls stay.</summary>
    /// <param name="places">One for each of <see cref="Things"/>.</param>
    public GameMap WithPlaces(IReadOnlyList<ThingPlace> places) => With(Stages, places);

    private GameMap With(IReadOnlyList<byte> stages, IReadOnlyList<ThingPlace> places)
    {
        GameMap original = Original;
        List<Breach> broken = [.. original.Breaches.Where((_, index) => index < stages.Count && stages[index] != 0)];
        HashSet<int> away = [.. original.Things.Where((_, index) => index < places.Count && places[index].Where != ThingWhere.Home).SelectMany(thing => thing.Boxes)];
        bool moved = places.Any(place => place.Where != ThingWhere.Home);
        if (broken.Count == 0 && !moved)
        {
            return original;
        }

        List<Aabb> holes = [.. original.Breaches.SelectMany((breach, index) => index < stages.Count ? breach.Openings((BreachStage)Math.Min(stages[index], (byte)BreachStage.Open)) : [])];
        List<MapBox> boxes = [];
        List<Aabb> rest = [], next = [];
        for (int i = 0; i < original.Boxes.Count; i++)
        {
            MapBox box = original.Boxes[i];
            if (away.Contains(i))
            {
                continue;
            }

            // Nearly all of them stay as they are.
            if (box.Build != BoxBuild.Wall || !broken.Exists(breach => breach.Bounds.Overlaps(box.Bounds)))
            {
                boxes.Add(box);
                continue;
            }

            rest.Clear();
            rest.Add(box.Bounds);
            foreach (Aabb hole in holes)
            {
                next.Clear();
                foreach (Aabb part in rest)
                {
                    part.Without(hole, next);
                }

                (rest, next) = (next, rest);
            }

            boxes.AddRange(rest.Select(part => box with { Bounds = part }));
        }

        for (int i = 0; i < original.Things.Count && i < places.Count; i++)
        {
            if (places[i].Where == ThingWhere.Moved)
            {
                original.Things[i].AddBoxes(original.Boxes, places[i].Pose, boxes);
            }
        }

        return new GameMap(original, boxes, broken.Count == 0 ? [] : [.. original.Breaches.Select((_, index) => index < stages.Count ? stages[index] : (byte)0)], moved ? [.. places] : []);
    }

    private GameMap(GameMap original, IReadOnlyList<MapBox> boxes, IReadOnlyList<byte> stages, IReadOnlyList<ThingPlace> places)
    {
        (Id, Boxes, Spawns, Zones, Decor, Model, NameKey, Light) = (original.Id, boxes, original.Spawns, original.Zones, original.Decor, original.Model, original.NameKey, original.Light);
        (EdgeMin, EdgeMax, Fixtures, Breaches) = (original.EdgeMin, original.EdgeMax, original.Fixtures, original.Breaches);
        (Water, Floors, Scenery, Pools, HasCrawlways, AlarmButtons) = (original.Water, original.Floors, original.Scenery, original.Pools, original.HasCrawlways, original.AlarmButtons);
        (Looks, Overlays, Details, Lawn, Forest, Growth) = (original.Looks, original.Overlays, original.Details, original.Lawn, original.Forest, original.Growth);
        (m_Original, Stages, m_Panes, m_Outskirts) = (original, stages, original.m_Panes, original.m_Outskirts);
        (Things, Places) = (original.Things, places);
    }

    /// <summary>Tells the collision what its materials are made of. Server and clients read the same files, so nothing has to be sent.</summary>
    /// <param name="find">Boards and density of a material.</param>
    public GameMap WithMaterials(Func<string, (float Boards, float Density)> find) =>
        new(Id, [.. Boxes.Select(box => box.Build == BoxBuild.Wall && find(box.Material) is (float boards, float density) ? box with { Boards = boards, Density = density } : box)],
            Spawns, Zones, Decor, Model, NameKey, Light, Water) { Fixtures = Fixtures, Looks = Looks, Overlays = Overlays, Details = Details, Lawn = Lawn, Growth = Growth, Forest = Forest, Floors = Floors, Breaches = Breaches, Scenery = Scenery, Pools = Pools, HasCrawlways = HasCrawlways, AlarmButtons = AlarmButtons, Things = Things };

    /// <summary>
    /// Decoration with solid parts becomes a piece of the map: it moves to the fixtures, its parts to the boxes and its panes
    /// to the end of the decoration. Server and clients do the same, so nothing of it has to travel over the network.
    /// </summary>
    public GameMap WithFixtures(IReadOnlyList<DecorInfo> types)
    {
        Dictionary<string, DecorInfo> solid = types.Where(type => type.IsSolid).ToDictionary(type => type.Id);
        if (!Decor.Any(entry => solid.ContainsKey(entry.Type)))
        {
            return this;
        }

        List<MapBox> boxes = [.. Boxes];
        List<MapDecor> decor = [], panes = [];
        List<MapFixture> fixtures = [];
        List<MapThing> things = [.. Things];
        foreach (MapDecor entry in Decor)
        {
            if (!solid.TryGetValue(entry.Type, out DecorInfo? type))
            {
                decor.Add(entry);
                continue;
            }

            float turns = entry.Yaw / (MathF.PI / 2);
            if (MathF.Abs(turns - MathF.Round(turns)) > 0.001f)
            {
                throw new InvalidDataException($"Map '{Id}': '{entry.Type}' is solid, so its 'yaw' has to be a multiple of 90.");
            }

            if (entry.Paint is not null && (type.Paint is null || !MapLight.IsColor(entry.Paint)))
            {
                throw new InvalidDataException($"Map '{Id}': the 'paint' of '{entry.Type}' needs a color such as '#8c2f22', and only works for kinds that have a 'paint' themselves.");
            }

            fixtures.Add(new MapFixture(type, entry.Position, entry.Yaw, entry.Paint));
            int first = boxes.Count;
            foreach (SolidInfo part in type.Solids!)
            {
                Vector3 middle = entry.Position + DecorInfo.Turn(new Vector3(part.Center[0], part.Center[1], part.Center[2]), entry.Yaw);
                Vector3 half = Vector3.Abs(DecorInfo.Turn(new Vector3(part.Size[0], part.Size[1], part.Size[2]), entry.Yaw)) / 2;
                boxes.Add(new MapBox(new Aabb(middle - half, middle + half), "", false, part.Build));
            }

            Vector3 space = Vector3.Abs(DecorInfo.Turn(type.Extent, entry.Yaw)) / 2;
            things.Add(new MapThing(ThingKind.Vehicle, new Aabb(entry.Position - (space with { Y = 0 }), entry.Position + space + new Vector3(0, space.Y, 0)), DecorMaterial.Metal,
                [.. Enumerable.Range(first, boxes.Count - first)], fixtures.Count - 1).Weighed(boxes));
            panes.AddRange((type.Panes ?? []).Select(pane => new MapDecor(type.PaneId(pane), entry.Position + DecorInfo.Turn(new Vector3(pane.Position[0], pane.Position[1], pane.Position[2]), entry.Yaw), entry.Yaw)));
        }

        if (decor.Count + panes.Count > DecorField.MaxPieces)
        {
            throw new InvalidDataException($"Map '{Id}' has too much decoration together with the windows of its vehicles. {DecorField.MaxPieces} pieces are possible.");
        }

        return new GameMap(Id, boxes, Spawns, Zones, [.. decor, .. panes], Model, NameKey, Light, Water) { Fixtures = fixtures, Looks = Looks, Overlays = Overlays, Details = Details, Lawn = Lawn, Growth = Growth, Forest = Forest, Floors = Floors, Breaches = Breaches, Scenery = Scenery, Pools = Pools, HasCrawlways = HasCrawlways, AlarmButtons = AlarmButtons, Things = Counted(Id, things) };
    }

    /// <summary>One byte travels over the network for each of them.</summary>
    private static List<MapThing> Counted(string id, List<MapThing> things) => things.Count <= MaxThings ? things
        : throw new InvalidDataException($"Map '{id}' has {things.Count} movable things, vehicles and fields of a fence. {MaxThings} are possible.");

    public bool IsFree(in Aabb bounds)
    {
        foreach (MapBox box in Boxes)
        {
            if (box.Bounds.Overlaps(bounds))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>True if nothing stands between a point and the end of <paramref name="way"/>.</summary>
    public bool IsFreeLine(Vector3 from, Vector3 way)
    {
        foreach (MapBox box in Boxes)
        {
            // The way is not normalized, so a distance of 1 is its end.
            if (box.Bounds.Intersect(from, way) is (float near, _) && near < 1)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>True if nothing is between an explosion and a thing.</summary>
    /// <param name="near">The place on it that is nearest to the explosion.</param>
    /// <param name="spare">How far before it the way may end.</param>
    public bool IsOpenTo(MapThing thing, in ThingPose pose, Vector3 origin, Vector3 near, float spare)
    {
        if (thing.Boxes.Count > 0)
        {
            return IsOpen(near, float.PositiveInfinity);
        }

        // Fences stand in or behind the border. One cannot see it, so it must not shield them, and they look over a barrier.
        Vector3 high = near with { Y = MathF.Max(near.Y, thing.Place(pose, (thing.Bounds.Min + thing.Bounds.Max) / 2).Y + (pose.Turn == Quaternion.Identity ? thing.Size.Y * 0.4f : 0)) };
        return IsOpen(near, ToBorder(origin, Vector3.Normalize(near - origin))) || IsOpen(high, ToBorder(origin, Vector3.Normalize(high - origin)));

        bool IsOpen(Vector3 to, float border)
        {
            Vector3 way = to - origin;
            float distance = way.Length(), range = MathF.Min(distance - spare, border - 0.01f);
            return distance <= spare || range <= 0 || IsFreeLine(origin, way * (range / distance));
        }
    }

    /// <summary>First surface on a way, with the direction it faces. Null if the way is free.</summary>
    public (float Distance, Vector3 Normal)? FirstHit(Vector3 origin, Vector3 direction, float range)
    {
        float nearest = range;
        MapBox? hit = null;
        foreach (MapBox box in Boxes)
        {
            if (box.Bounds.Intersect(origin, direction) is (float near, float far) && far > 0 && near >= -0.05f && near < nearest)
            {
                nearest = near;
                hit = box;
            }
        }

        if (hit is null)
        {
            return null;
        }

        // The side of the box that is closest to the point of the hit.
        Vector3 point = origin + (direction * nearest);
        Vector3 normal = Vector3.UnitY;
        float best = float.MaxValue;
        for (int axis = 0; axis < 3; axis++)
        {
            foreach ((float surface, float sign) in new[] { (hit.Bounds.Min[axis], -1f), (hit.Bounds.Max[axis], 1f) })
            {
                float distance = MathF.Abs(point[axis] - surface);
                if (distance < best && direction[axis] * sign < 0)
                {
                    best = distance;
                    normal = Vector3.Zero;
                    normal[axis] = sign;
                }
            }
        }

        return (MathF.Max(0, nearest), normal);
    }

    /// <summary>Part of the collision that has a point on its surface, or null.</summary>
    public MapBox? BoxAt(Vector3 point)
    {
        var margin = new Vector3(0.05f);
        foreach (MapBox box in Boxes)
        {
            if (new Aabb(box.Bounds.Min - margin, box.Bounds.Max + margin).Overlaps(new Aabb(point, point)))
            {
                return box;
            }
        }

        return null;
    }

    private static Vector3 ReadVector(JsonElement element) =>
        new(element[0].GetSingle(), element[1].GetSingle(), element[2].GetSingle());
}
