using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace SubnetZero.Core;

/// <summary>What a wall is made of where it can be blown open. Decides how much it takes and how the hole looks.</summary>
public enum BreachKind : byte
{
    Concrete,
    Brick,
    Sheet,
    Wood,
}

public enum BreachStage : byte
{
    Whole,

    /// <summary>Cracks and a hole to look and shoot through, but nobody fits in.</summary>
    Cracked,

    /// <summary>Just large enough for one to walk through.</summary>
    Open,

    /// <summary>More explosions make it larger, see <see cref="Breach.Largest"/>.</summary>
    Wide,

    /// <summary>Everything that can fall is gone.</summary>
    Full,
}

/// <summary>
/// A place where a wall or a ceiling can be blown open. The shape of the hole depends only on these numbers, so server and
/// clients cut exactly the same piece out of the wall and only the stage has to travel over the network.
/// </summary>
/// <param name="Bounds">The piece of the wall that disappears at most. Its shortest side is the way through.</param>
/// <param name="Variant">Holes with another number look different.</param>
public sealed record Breach(BreachKind Kind, Aabb Bounds, int Variant)
{
    public const int Variants = 3;

    /// <summary>
    /// Height of one layer of bricks with its joint, and half the length of a brick. The joints of every brick wall lie at
    /// multiples of them, counted from the origin of the map, and so do those in the picture of base:brick_photo.
    /// </summary>
    public const float CourseHeight = 0.07f;
    public const float HalfBrick = 1.4f / 12;

    /// <summary>Width of a plank.</summary>
    public const float PlankWidth = 0.14f;

    private const float RowHeight = 0.3f;

    /// <summary>Half the width of the first hole that somebody fits through, and how high the first two are above the ground.</summary>
    private const float OpenHalfWidth = 0.7f;
    private const float OpenHeight = 2.3f;
    private const float WideHeight = 2.35f;
    private const float HighWall = 1.3f;

    private Vector2[][]? m_Outlines;

    /// <summary>Direction through the wall: 0 for x, 1 for y (a ceiling), 2 for z.</summary>
    public int Axis { get; } = ShortestSide(Bounds.Max - Bounds.Min);

    public bool IsCeiling => Axis == 1;

    /// <summary>A narrow wall has fewer sizes, because nobody would see the difference.</summary>
    public BreachStage Largest => (MathF.Min(HalfSize.X, IsCeiling ? HalfSize.Y : HalfSize.X) - OpenHalfWidth) switch
    {
        >= 0.33f => BreachStage.Full,
        >= 0.12f => BreachStage.Wide,
        _ => BreachStage.Open,
    };

    /// <summary>Damage it takes until it is open. A strong grenade right next to it does about 100.</summary>
    public float Health => Kind switch
    {
        BreachKind.Concrete => 170,
        BreachKind.Brick => 125,
        BreachKind.Sheet => 90,
        _ => 70,
    };

    /// <summary>Share of the damage of a bullet. Only wood can be shot to pieces.</summary>
    public float BulletShare => Kind == BreachKind.Wood ? 0.12f : 0;

    public Vector3 Center => (Bounds.Min + Bounds.Max) / 2;

    /// <summary>Along the wall and upwards, or both along the ceiling.</summary>
    public Vector2 HalfSize
    {
        get
        {
            Vector3 half = (Bounds.Max - Bounds.Min) / 2;
            return new Vector2(half[Along], half[Across]);
        }
    }

    public float HalfDepth => (Bounds.Max[Axis] - Bounds.Min[Axis]) / 2;

    private int Along => Axis == 0 ? 2 : 0;
    private int Across => Axis == 1 ? 2 : 1;

    /// <summary>From the middle of the hole into the map.</summary>
    /// <param name="depth">Along <see cref="Axis"/>.</param>
    public Vector3 ToMap(Vector2 point, float depth)
    {
        Vector3 result = Center;
        result[Along] += point.X;
        result[Across] += point.Y;
        result[Axis] += depth;
        return result;
    }

    public (Vector2 Point, float Depth) FromMap(Vector3 point)
    {
        Vector3 way = point - Center;
        return (new Vector2(way[Along], way[Across]), way[Axis]);
    }

    /// <summary>
    /// Edge of the hole as a closed line around its first point, the middle: every ray from there meets the line exactly once.
    /// Counted from the center of <see cref="Bounds"/>.
    /// </summary>
    public (Vector2 Middle, IReadOnlyList<Vector2> Line) Outline(BreachStage stage)
    {
        m_Outlines ??= CreateOutlines();
        return (Middle(stage >= BreachStage.Open), m_Outlines[Math.Clamp((int)stage, 1, m_Outlines.Length) - 1]);
    }

    /// <summary>The hole as boxes for the collision, never larger than what can be seen.</summary>
    public IReadOnlyList<Aabb> Openings(BreachStage stage)
    {
        List<Aabb> result = [];
        if (stage == BreachStage.Whole)
        {
            return result;
        }

        (Vector2 middle, IReadOnlyList<Vector2> line) = Outline(stage);
        float bottom = line.Min(point => point.Y), top = line.Max(point => point.Y);
        int rows = Math.Max(3, (int)MathF.Round((top - bottom) / RowHeight));
        float depth = HalfDepth + 0.01f;
        for (int row = 0; row < rows; row++)
        {
            float low = bottom + ((top - bottom) * row / rows), high = bottom + ((top - bottom) * (row + 1) / rows);
            float left = float.MinValue, right = float.MaxValue;
            for (int i = 0; i <= 6; i++)
            {
                float height = Math.Clamp(low + ((high - low) * i / 6), bottom + 0.004f, top - 0.004f);
                (float from, float to) = WidthAt(line, middle, height);
                (left, right) = (MathF.Max(left, from), MathF.Min(right, to));
            }

            if (right - left > 0.08f)
            {
                Vector3 one = ToMap(new Vector2(left, low), -depth), two = ToMap(new Vector2(right, high), depth);
                result.Add(new Aabb(Vector3.Min(one, two), Vector3.Max(one, two)));
            }
        }

        return result;
    }

    private static (float From, float To) WidthAt(IReadOnlyList<Vector2> line, Vector2 middle, float height)
    {
        float left = float.MinValue, right = float.MaxValue;
        for (int i = 0; i < line.Count; i++)
        {
            Vector2 a = line[i], b = line[(i + 1) % line.Count];
            if (a.Y <= height == b.Y <= height)
            {
                continue;
            }

            float x = a.X + ((b.X - a.X) * (height - a.Y) / (b.Y - a.Y));
            (left, right) = x < middle.X ? (MathF.Max(left, x), right) : (left, MathF.Min(right, x));
        }

        return left == float.MinValue || right == float.MaxValue ? (0, 0) : (left, right);
    }

    private static float RadiusOf(Vector2[] line, Vector2 middle, Vector2 way)
    {
        float result = float.MaxValue;
        for (int i = 0; i < line.Length; i++)
        {
            Vector2 from = line[i] - middle, edge = line[(i + 1) % line.Length] - line[i];
            float across = (way.X * edge.Y) - (way.Y * edge.X);
            if (MathF.Abs(across) < 1e-7f)
            {
                continue;
            }

            float far = ((from.X * edge.Y) - (from.Y * edge.X)) / across, share = ((from.X * way.Y) - (from.Y * way.X)) / across;
            result = far > 0 && share is >= -0.001f and <= 1.001f ? MathF.Min(result, far) : result;
        }

        return result;
    }

    private Vector2 Middle(bool open) => IsCeiling ? Vector2.Zero : open ? new Vector2(Shift, HalfSize.Y * -0.12f) : new Vector2(0, HalfSize.Y * 0.05f);

    /// <summary>How far the first hole lies beside the middle of the wall: there where bots walk, because little room is left beside them.</summary>
    private float Shift
    {
        get
        {
            float middle = Center[Along], room = MathF.Max(0, HalfSize.X - OpenHalfWidth);
            return Largest == BreachStage.Open ? 0 : Math.Clamp((MathF.Round(middle / NavGrid.CellSize) * NavGrid.CellSize) - middle, -room, room);
        }
    }

    private Vector2[][] CreateOutlines()
    {
        var result = new Vector2[(int)Largest][];
        for (int i = result.Length; i > 0; i--)
        {
            result[i - 1] = CreateOutline((BreachStage)i, i > 1 && i < result.Length ? result[i] : null);
        }

        return result;
    }

    /// <summary>All open ones have the same middle.</summary>
    /// <param name="next">The next larger hole. This one stays inside of it.</param>
    private Vector2[] CreateOutline(BreachStage stage, Vector2[]? next)
    {
        bool open = stage >= BreachStage.Open;
        Vector2 half = HalfSize, middle = Middle(open);
        // To the left and to the right of the middle
        (float left, float right) = (half.X + middle.X, half.X - middle.X);
        if (open && stage < Largest)
        {
            float share = stage == BreachStage.Open ? 0 : 0.5f;
            (left, right) = (float.Lerp(MathF.Min(OpenHalfWidth, left), left, share), float.Lerp(MathF.Min(OpenHalfWidth, right), right, share));
            half.Y = IsCeiling ? float.Lerp(MathF.Min(OpenHalfWidth, half.Y), half.Y, share) : half.Y;
        }

        // Walls that fall higher than usual have something on them that must not be cut in the middle.
        float lower = !open || IsCeiling || stage == Largest || half.Y > HighWall ? 0 : MathF.Max(0, (half.Y * 2) - (stage == BreachStage.Open ? OpenHeight : WideHeight));
        if (!open)
        {
            left = right = MathF.Min(0.32f, half.X * 0.4f);
        }

        float up = open ? half.Y - middle.Y - lower : 0.27f, down = up + lower;
        float floor = -half.Y;
        var random = new Random((Variant * 7919) + ((int)Kind * 131) + (open ? 1 : 0));
        float[] turns = [.. Enumerable.Range(0, 5).Select(_ => (float)random.NextDouble() * MathF.Tau)];
        // The smaller it is the more it has to look like a door, or nobody could walk upright through it.
        float power = !open || IsCeiling ? 2.1f : stage == BreachStage.Open && stage < Largest ? 8 : stage < Largest || half.Y < 1.1f ? 5 : 3.4f;
        float uneven = power > 7 ? 0.025f : 0.055f;
        if (Kind is BreachKind.Brick or BreachKind.Wood)
        {
            return CreateSteps();
        }

        int corners = power > 7 ? 72 : 44;
        var line = new Vector2[corners];
        for (int i = 0; i < corners; i++)
        {
            float angle = (i + (((float)random.NextDouble() - 0.5f) * 0.55f)) * MathF.Tau / corners;
            var way = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
            float length = Reach(way) * (1 - ((float)random.NextDouble() * (power > 7 ? 0.015f : 0.03f)));
            line[i] = middle + (way * ToFloor(way, next is null ? length : MathF.Min(length, RadiusOf(next, middle, way))));
        }

        return line;

        // Large bulges, different ones in every variant
        float Reach(Vector2 way)
        {
            float angle = MathF.Atan2(way.Y, way.X);
            float bulge = (MathF.Sin((angle * 2) + turns[0]) * 0.4f) + (MathF.Sin((angle * 3) + turns[1]) * 0.35f) + (MathF.Sin((angle * 5) + turns[2]) * 0.25f);
            float x = MathF.Abs(way.X) / (way.X < 0 ? left : right), y = MathF.Abs(way.Y) / (way.Y < 0 ? down : up);
            return MathF.Pow(MathF.Pow(x, power) + MathF.Pow(y, power), -1 / power) * (1 - uneven + (bulge * uneven));
        }

        float ToFloor(Vector2 way, float length) => open && !IsCeiling && way.Y < -0.001f ? MathF.Min(length, (floor - middle.Y) / way.Y) : length;

        // Bricks break along their joints and boards along their edges: steps instead of a curve. They only ever get
        // narrower away from the widest place, so the line stays simple.
        Vector2[] CreateSteps()
        {
            bool bricks = Kind == BreachKind.Brick;
            // In layers from bottom to top
            float from = open && !IsCeiling ? floor : middle.Y - up, to = middle.Y + up;
            List<float> levels = bricks ? Courses(from, to) : [.. Enumerable.Range(0, Math.Max(3, (int)MathF.Round((to - from) / PlankWidth)) + 1).Select(i => from + ((to - from) * i / Math.Max(3, (int)MathF.Round((to - from) / PlankWidth))))];
            int count = levels.Count - 1;
            var low = new float[count];
            var high = new float[count];
            for (int i = 0; i < count; i++)
            {
                float beside = ((levels[i] + levels[i + 1]) / 2) - middle.Y, off = MathF.Abs(beside) / (beside < 0 ? down : up);
                float share = MathF.Pow(MathF.Max(0.02f, 1 - MathF.Pow(MathF.Min(off, 1), power)), 1 / power);
                // Boards end wherever they were weak.
                float least = bricks ? 0.9f : 0.78f;
                low[i] = Round(-1, left * share * (least + ((float)random.NextDouble() * (1 - least))));
                high[i] = Round(1, right * share * (least + ((float)random.NextDouble() * (1 - least))));
                foreach (float height in next is null ? [] : new[] { levels[i] + 0.002f, levels[i + 1] - 0.002f })
                {
                    (float start, float end) = WidthAt(next!, middle, height);
                    (low[i], high[i]) = (MathF.Min(low[i], middle.X - start), MathF.Min(high[i], end - middle.X));
                }
            }

            // A standing hole stays wide down to the ground.
            int widest = Math.Clamp(levels.FindLastIndex(level => level <= middle.Y), 0, count - 1);
            for (int i = widest + 1; i < count; i++)
            {
                (low[i], high[i]) = (MathF.Min(low[i], low[i - 1]), MathF.Min(high[i], high[i - 1]));
            }

            for (int i = widest - 1; i >= 0; i--)
            {
                (low[i], high[i]) = (MathF.Min(low[i], low[i + 1]), MathF.Min(high[i], high[i + 1]));
            }

            List<Vector2> steps = [];
            for (int i = 0; i < count; i++)
            {
                steps.Add(Place(levels[i], high[i]));
                steps.Add(Place(levels[i + 1], high[i]));
            }

            for (int i = count - 1; i >= 0; i--)
            {
                steps.Add(Place(levels[i + 1], -low[i]));
                steps.Add(Place(levels[i], -low[i]));
            }

            List<Vector2> result = [];
            foreach (Vector2 step in steps)
            {
                if (result.Count == 0 || Vector2.Distance(result[^1], step) > 0.001f)
                {
                    result.Add(step);
                }
            }

            return [.. result];

            Vector2 Place(float height, float side) => new(middle.X + side, height);

            // To the next joint of the wall
            float Round(int side, float value)
            {
                if (!bricks)
                {
                    return MathF.Max(0.06f, value);
                }

                float start = Center[Along] + middle.X;
                float result = ((MathF.Round((start + (side * value)) / HalfBrick) * HalfBrick) - start) * side;
                return result > (side < 0 ? left : right) + 0.001f ? result - HalfBrick : result < HalfBrick / 2 ? result + HalfBrick : result;
            }

            List<float> Courses(float low, float high)
            {
                float start = Center[Across];
                List<float> lines = [];
                for (float number = MathF.Ceiling((start + low - 0.001f) / CourseHeight); (number * CourseHeight) - start < high + 0.001f; number++)
                {
                    lines.Add((number * CourseHeight) - start);
                }

                // The lowest layer goes down to the ground.
                if (open && !IsCeiling && lines[0] > low + 0.001f)
                {
                    lines.Insert(0, low);
                }

                return lines;
            }
        }
    }

    private static int ShortestSide(Vector3 size) => size.X <= size.Y && size.X <= size.Z ? 0 : size.Z <= size.Y ? 2 : 1;
}

/// <summary>How much every breakable wall of a map has taken. Only the server has one.</summary>
public sealed class BreachField(GameMap map)
{
    /// <summary>A bomb right behind the wall counts, one behind the next house does not.</summary>
    public const float CrackedShare = 0.55f;

    /// <summary>What it takes until the hole is larger, and as large as possible.</summary>
    public const float WideShare = 1.9f;
    public const float FullShare = 2.8f;

    private readonly float[] m_Damage = new float[map.Breaches.Count];

    public BreachStage StageOf(int index)
    {
        BreachStage stage = (m_Damage[index] / map.Breaches[index].Health) switch
        {
            >= FullShare => BreachStage.Full,
            >= WideShare => BreachStage.Wide,
            >= 1 => BreachStage.Open,
            >= CrackedShare => BreachStage.Cracked,
            _ => BreachStage.Whole,
        };
        BreachStage largest = map.Breaches[index].Largest;
        return stage < largest ? stage : largest;
    }

    /// <summary>Returns true if there is something new to see.</summary>
    public bool Hurt(int index, float points)
    {
        BreachStage before = StageOf(index);
        m_Damage[index] += MathF.Max(0, points);
        return StageOf(index) != before;
    }

    public byte[] Describe() => [.. Enumerable.Range(0, m_Damage.Length).Select(index => (byte)StageOf(index))];

    public void Reset() => Array.Clear(m_Damage);
}
