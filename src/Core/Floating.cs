using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace SubnetZero.Core;

/// <summary>Standing water of a map, such as a basin. Its upper side is the surface.</summary>
public sealed record MapPool(Aabb Area)
{
    public float Level => Area.Max.Y;

    public bool Holds(Vector3 point) =>
        point.X > Area.Min.X && point.X < Area.Max.X && point.Z > Area.Min.Z && point.Z < Area.Max.Z && point.Y > Area.Min.Y && point.Y < Level;
}

/// <summary>
/// How one thing floats. Its place follows from the height of the water and the clock alone, never from where it was before.
/// So everybody sees it at the same place, whoever joins late too, and nothing has to travel over the network.
/// </summary>
internal sealed class FloatPlan
{
    /// <summary>
    /// Within so many meters above an obstacle it leaves the way straight up, and more for each meter it goes aside: water that runs
    /// off falls fast, and nothing should rush back to its place. A pool can be shallow.
    /// </summary>
    private const float LetGoMeters = 0.5f;
    private const float LetGoPerMeter = 0.6f;
    private const float LetGoInPool = 0.05f;

    /// <summary>Radians per second of the slow ways it drifts.</summary>
    private const double DriftX = 0.13, DriftZ = 0.097, DriftTurn = 0.071;
    private const float TurnRadians = 0.55f;

    /// <summary>Things next to each other drift nearly the same way, so they seldom touch.</summary>
    private const float DriftPhasePerMeter = 0.12f;

    /// <summary>Waves lift and rock it.</summary>
    private const double BobSpeed = 1.7, RockSpeed = 1.3;
    private const float BobMeters = 0.018f;
    private const float RockRadians = 0.045f;

    /// <summary>Not quite a right angle, that would look placed by hand.</summary>
    private const float LyingRadians = 1.5f;

    /// <summary>So much deeper it lies in the water with a load as high as itself, but never below the surface.</summary>
    private const float LoadShare = 0.25f;
    private const float Deepest = 0.95f;

    /// <summary>Things on different storeys do not meet.</summary>
    private const float SameStorey = 3;

    private static readonly float[] m_Drifts = [1.2f, 0.8f, 0.5f, 0.25f, 0];
    private static readonly Vector2[] m_Shifts = [Vector2.Zero, .. new[] { 0.4f, 0.8f, 1.3f, 1.9f }.SelectMany(far =>
        Enumerable.Range(0, 12).Select(step => new Vector2(MathF.Cos(step * MathF.Tau / 12), MathF.Sin(step * MathF.Tau / 12)) * far))];

    private readonly DecorPiece m_Piece;
    private readonly float m_Share;
    private readonly MapPool? m_Pool;

    /// <summary>Highest place of its upper side.</summary>
    private readonly float m_Ceiling;

    /// <summary>How much the things on it stick out above it.</summary>
    private readonly float m_Load;

    /// <summary>The axis it falls over, or zero if it stays upright, and its height once it lies.</summary>
    private readonly Vector3 m_Tip;
    private readonly float m_Flat;

    /// <summary>Of the circle it needs, however it turns.</summary>
    private readonly float m_Reach;

    /// <summary>Where it drifts around, seen from its place on the ground, and how far.</summary>
    private Vector2 m_Shift;
    private float m_Drift;

    /// <summary>Between these heights of its lower side something is in the way, so it stays above its place there.</summary>
    private List<(float From, float To)> m_Blocked = [];

    private FloatPlan(DecorPiece piece, float share, MapPool? pool, float load, float ceiling)
    {
        Vector3 size = piece.Type.Extent;
        // What stands on it presses it down.
        share = MathF.Max(share, MathF.Min(Deepest, share + (load / size.Y * LoadShare)));
        (m_Piece, m_Share, m_Pool, m_Load, m_Ceiling) = (piece, share, pool, load, ceiling);
        bool lies = piece.Type.LiesInWater && load <= 0;
        m_Tip = !lies ? Vector3.Zero : size.X <= size.Z ? Vector3.UnitZ : Vector3.UnitX;
        m_Flat = lies ? MathF.Min(size.X, size.Z) : size.Y;
        m_Reach = new Vector2(lies ? size.Y : size.X, lies ? MathF.Max(size.X, size.Z) : size.Z).Length() / 2;
    }

    private Vector2 Home => new Vector2(m_Piece.Rest.X, m_Piece.Rest.Z) + m_Shift;

    /// <param name="solid">Everything that stands still.</param>
    /// <param name="others">What was planned before and should not be in the same place.</param>
    /// <param name="load">Height of the things on it, above its upper side.</param>
    public static FloatPlan Create(DecorPiece piece, GameMap map, IReadOnlyList<Aabb> solid, IReadOnlyList<FloatPlan> others, float load)
    {
        Aabb ground = piece.RestBounds;
        float top = ground.Max.Y + load;
        var column = new Aabb(ground.Min + new Vector3(0.03f, 0, 0.03f), ground.Max - new Vector3(0.03f, 0, 0.03f));
        float ceiling = solid.Where(box => box.Min.Y > top - 0.05f && OverlapFlat(box, column)).Select(box => box.Min.Y).DefaultIfEmpty(float.PositiveInfinity).Min();
        ceiling = MathF.Max(ceiling, top);
        MapPool? pool = map.Pools.FirstOrDefault(entry => entry.Holds(piece.Rest + new Vector3(0, 0.01f, 0)));
        var plan = new FloatPlan(piece, piece.Type.Floats, pool, load, ceiling);
        plan.Choose(map, solid, others);
        return plan;
    }

    /// <summary>Looks for the place nearby with the most room.</summary>
    private void Choose(GameMap map, IReadOnlyList<Aabb> solid, IReadOnlyList<FloatPlan> others)
    {
        Aabb ground = m_Piece.RestBounds;
        float far = m_Reach + m_Drifts[0] + 2;
        Vector2 rest = new(m_Piece.Rest.X, m_Piece.Rest.Z);
        Vector3 low = m_Pool?.Area.Min ?? map.EdgeMin, high = m_Pool?.Area.Max ?? map.EdgeMax;
        Aabb[] near = [.. solid.Where(box => box.Min.Y < m_Ceiling - 0.01f && box.Max.Y > m_Piece.Rest.Y - 0.01f && OverlapFlat(box, new Aabb(m_Piece.Rest - new Vector3(far, 0, far), m_Piece.Rest + new Vector3(far, 0, far))))];
        FloatPlan[] beside = [.. others.Where(other => MathF.Abs(other.m_Piece.Rest.Y - m_Piece.Rest.Y) < SameStorey && Vector2.Distance(other.Home, rest) < far + other.m_Reach + m_Drifts[0])];
        float height = MathF.Max(m_Piece.Type.Extent.Y + m_Load, m_Flat), span = MathF.Min(m_Ceiling - m_Piece.Rest.Y, 5);
        float best = float.NegativeInfinity;
        foreach (float drift in m_Drifts)
        {
            foreach (Vector2 shift in m_Shifts)
            {
                Vector2 home = rest + shift;
                float room = m_Reach + drift;
                var roam = new Aabb(Vector3.Min(ground.Min, new Vector3(home.X - room, 0, home.Y - room)), Vector3.Max(ground.Max, new Vector3(home.X + room, 0, home.Y + room)));
                if (drift + shift.Length() > 0 && (roam.Min.X < low.X || roam.Min.Z < low.Z || roam.Max.X > high.X || roam.Max.Z > high.Z))
                {
                    continue;
                }

                List<(float From, float To)> blocked = Merge(near.Where(box => OverlapFlat(box, roam)).Select(box => (box.Min.Y - height, box.Max.Y)));
                float closed = blocked.Sum(part => MathF.Max(0, MathF.Min(part.To, m_Piece.Rest.Y + span) - MathF.Max(part.From, m_Piece.Rest.Y)));
                float score = ((1 - (closed / span)) * (0.4f + drift)) - (shift.Length() * 0.1f);
                foreach (FloatPlan other in beside)
                {
                    float need = m_Reach + other.m_Reach + MathF.Abs(drift - other.m_Drift);
                    score -= 0.8f * MathF.Max(0, 1 - (Vector2.Distance(home, other.Home) / need));
                }

                if (score > best)
                {
                    (best, m_Shift, m_Drift, m_Blocked) = (score, shift, drift, blocked);
                }
            }
        }
    }

    /// <param name="flood">Height of the water that covers the whole map.</param>
    /// <param name="still">It only lies on the water and never moves.</param>
    public (Vector3 Position, Quaternion Turn, bool Afloat) At(float flood, double seconds, bool still)
    {
        Vector3 rest = m_Piece.Rest, size = m_Piece.Type.Extent;
        Quaternion yaw = Quaternion.CreateFromAxisAngle(Vector3.UnitY, m_Piece.RestYaw);
        float level = MathF.Max(flood, m_Pool?.Level ?? float.NegativeInfinity);
        float highest = m_Ceiling - m_Load;
        float upright = MathF.Min(level - (m_Share * size.Y), highest - size.Y);
        if (!(upright > rest.Y))
        {
            return (rest, yaw, false);
        }

        if (still)
        {
            return (rest with { Y = upright }, yaw, false);
        }

        float free = 1;
        float letGo = m_Pool is null ? MathF.Max(LetGoMeters, (m_Shift.Length() + m_Drift) * LetGoPerMeter) : LetGoInPool;
        foreach ((float from, float to) in m_Blocked)
        {
            free = MathF.Min(free, MathF.Max(from - upright, upright - to) / letGo);
        }

        free = Math.Clamp(free, 0, 1);
        free = free * free * (3 - (2 * free));
        float tip = m_Tip == Vector3.Zero ? 0 : LyingRadians * free;
        (float sine, float cosine) = MathF.SinCos(tip);
        float height = (cosine * size.Y) + (sine * m_Flat);
        float bottom = MathF.Max(rest.Y, MathF.Min(level - (m_Share * height), highest - height));

        // On the ground and below a ceiling there are no waves.
        float loose = Math.Clamp(MathF.Min(bottom - rest.Y, highest - height - bottom) / 0.15f, 0, 1);
        double phaseX = (rest.X + (rest.Y * 0.7)) * DriftPhasePerMeter, phaseZ = (rest.Z - (rest.Y * 0.4)) * DriftPhasePerMeter;
        // Its own beat, because two things never rock together.
        double beat = (rest.X * 12.9) + (rest.Z * 78.2);
        float small = 1 / (1 + (m_Reach * 1.5f));
        Vector2 way = (m_Shift + (new Vector2((float)Math.Sin((seconds * DriftX) + phaseX), (float)Math.Sin((seconds * DriftZ) + phaseZ + 1)) * m_Drift)) * free;
        float turn = TurnRadians * free * (float)Math.Sin((seconds * DriftTurn) + beat);
        Quaternion rock = Quaternion.CreateFromYawPitchRoll(0, loose * small * RockRadians * (float)Math.Sin((seconds * RockSpeed) + beat), loose * small * RockRadians * (float)Math.Sin((seconds * RockSpeed * 0.83) + (beat * 1.7)));
        Quaternion whole = rock * Quaternion.CreateFromAxisAngle(Vector3.UnitY, m_Piece.RestYaw + turn) * Quaternion.CreateFromAxisAngle(m_Tip == Vector3.Zero ? Vector3.UnitX : m_Tip, tip);
        var center = new Vector3(rest.X + way.X, bottom + (height / 2) + (loose * small * BobMeters * (float)Math.Sin((seconds * BobSpeed) + (beat * 0.6))), rest.Z + way.Y);
        return (center - Vector3.Transform(new Vector3(0, size.Y / 2, 0), whole), whole, true);
    }

    private static bool OverlapFlat(in Aabb one, in Aabb other) => one.Min.X < other.Max.X && one.Max.X > other.Min.X && one.Min.Z < other.Max.Z && one.Max.Z > other.Min.Z;

    private static List<(float From, float To)> Merge(IEnumerable<(float From, float To)> parts)
    {
        List<(float From, float To)> merged = [];
        foreach ((float from, float to) in parts.OrderBy(part => part.From))
        {
            if (merged.Count > 0 && from <= merged[^1].To)
            {
                merged[^1] = (merged[^1].From, MathF.Max(merged[^1].To, to));
            }
            else
            {
                merged.Add((from, to));
            }
        }

        return merged;
    }
}
