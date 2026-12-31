using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace SubnetZero.Core;

/// <summary>
/// Places where somebody can stand, and how they are connected. Calculated from the collision boxes when a map is loaded,
/// so every map from a mod works with bots without any preparation.
/// </summary>
public sealed class NavGrid
{
    public const float CellSize = 0.5f;

    private const float Skin = 0.01f;
    private const float MaxClimb = 0.55f;
    private const float MaxJump = 0.95f;
    private const float MaxDrop = 3;
    private const float JumpCost = 3;
    private const float NarrowCost = 0.6f;
    private const float TightCost = 1.5f;
    // Share of the length that is added for crawling. Whoever likes crawling gets some of the way for free.
    private const float CrawlCost = 1.2f;
    private const float CrawlShare = 0.35f;
    private const int MaxCells = 400_000;

    private static readonly (int X, int Z)[] m_Directions = [(1, 0), (-1, 0), (0, 1), (0, -1), (1, 1), (1, -1), (-1, 1), (-1, -1)];

    private readonly Dictionary<(int, int), List<int>> m_Cells = [];
    private readonly List<Vector3> m_Nodes = [];

    // Places without a finger's breadth between body and wall. One can stand there, but only just get in.
    private readonly List<bool> m_Tight = [];

    // Places where one only fits in crouching, on maps with crawlways.
    private readonly List<bool> m_Low = [];

    // Places right beside a drop that nobody climbs back from, such as a shaft. No way may cut the corner there.
    private readonly bool[] m_Edge;
    private readonly List<(int Node, float Cost)[]> m_Links = [];
    private readonly bool[] m_Reachable;
    private readonly List<int> m_Starts = [];

    // Reused for every search.
    private readonly float[] m_Costs;
    private readonly int[] m_From;
    private readonly int[] m_Visited;
    private readonly PriorityQueue<int, float> m_Open = new();
    private int m_Search;

    public NavGrid(GameMap map)
    {
        var boxes = new BoxFinder(map);
        FindPlaces(map, boxes);
        HasCrawlways = m_Low.Contains(true);
        m_Edge = Enumerable.Range(0, m_Nodes.Count).Select(node => IsBesideDrop(boxes, m_Nodes[node])).ToArray();
        for (int i = 0; i < m_Nodes.Count; i++)
        {
            m_Links.Add(FindLinks(boxes, i).ToArray());
        }

        m_Costs = new float[m_Nodes.Count];
        m_From = new int[m_Nodes.Count];
        m_Visited = new int[m_Nodes.Count];
        m_Reachable = FindReachable(map.Spawns);
        Places = Enumerable.Range(0, m_Nodes.Count).Where(IsPlace).Select(i => m_Nodes[i]).ToList();
    }

    /// <summary>Everything that can be reached from a starting point and where one can stand upright.</summary>
    public IReadOnlyList<Vector3> Places { get; }

    public bool HasCrawlways { get; }

    /// <summary>Whether somebody only fits in crouching at a point of a crawlway.</summary>
    public bool IsLow(Vector3 position)
    {
        int best = -1;
        foreach (int node in At(position))
        {
            best = MathF.Abs(m_Nodes[node].Y - position.Y) < MaxClimb && (best < 0 || MathF.Abs(m_Nodes[node].Y - position.Y) < MathF.Abs(m_Nodes[best].Y - position.Y)) ? node : best;
        }

        return best >= 0 && m_Low[best];
    }

    private bool IsPlace(int node) => m_Reachable[node] && !m_Low[node];

    // Whether one gets from there to a starting point. Only calculated when somebody asks.
    private bool[]? m_Returns;

    /// <summary>What a change of the map has done to the ways.</summary>
    /// <param name="before">The ways before that.</param>
    /// <returns>How many places are still there but out of reach, and how many one can get into but not out of.</returns>
    public (int Lost, int Traps) CompareWith(NavGrid before)
    {
        bool[] returns = Returns, backBefore = before.Returns;
        int lost = 0, traps = 0;
        for (int i = 0; i < m_Nodes.Count; i++)
        {
            int old = before.SamePlace(m_Nodes[i]);
            if (!m_Reachable[i])
            {
                lost += old >= 0 && before.m_Reachable[old] ? 1 : 0;
            }
            else if (!returns[i] && (old < 0 || !before.m_Reachable[old] || backBefore[old]))
            {
                traps++;
            }
        }

        return (lost, traps);
    }

    /// <summary>False for somebody who stands where no way leads back to a starting point.</summary>
    public bool CanReturn(Vector3 position)
    {
        int node = SamePlace(position);
        return node < 0 || Returns[node];
    }

    /// <summary>The closest place from which one gets everywhere.</summary>
    public Vector3? NearestOpenPlace(Vector3 position)
    {
        Vector3? best = null;
        float closest = float.MaxValue;
        for (int i = 0; i < m_Nodes.Count; i++)
        {
            float distance = Vector3.DistanceSquared(m_Nodes[i], position);
            if (distance < closest && m_Reachable[i] && Returns[i] && !m_Tight[i] && !m_Low[i])
            {
                (best, closest) = (m_Nodes[i], distance);
            }
        }

        return best;
    }

    private bool[] Returns
    {
        get
        {
            if (m_Returns is not null)
            {
                return m_Returns;
            }

            var back = new List<int>[m_Nodes.Count];
            for (int i = 0; i < m_Links.Count; i++)
            {
                foreach ((int next, _) in m_Links[i])
                {
                    (back[next] ??= []).Add(i);
                }
            }

            var returns = new bool[m_Nodes.Count];
            // Only the first one counts, so that a starting point that is walled in is noticed.
            var open = new Stack<int>(m_Starts.Take(1));
            m_Starts.Take(1).ToList().ForEach(start => returns[start] = true);
            while (open.TryPop(out int node))
            {
                foreach (int previous in back[node] ?? [])
                {
                    if (!returns[previous])
                    {
                        returns[previous] = true;
                        open.Push(previous);
                    }
                }
            }

            return m_Returns = returns;
        }
    }

    private int SamePlace(Vector3 position)
    {
        foreach (int node in At(position))
        {
            if (MathF.Abs(m_Nodes[node].Y - position.Y) < PlayerState.StepHeight)
            {
                return node;
            }
        }

        return -1;
    }

    /// <summary>Way from one point to another as a list of corners, or null if there is none.</summary>
    /// <param name="crawls">Rather through the crawlways than around them.</param>
    public List<Vector3>? FindPath(Vector3 from, Vector3 to, bool crawls = false)
    {
        int start = Nearest(from);
        int goal = Nearest(to);
        if (start < 0 || goal < 0)
        {
            return null;
        }

        m_Search++;
        m_Open.Clear();
        m_Costs[start] = 0;
        m_From[start] = -1;
        m_Visited[start] = m_Search;
        m_Open.Enqueue(start, 0);
        while (m_Open.TryDequeue(out int node, out _))
        {
            if (node == goal)
            {
                return Straighten(node);
            }

            foreach ((int next, float cost) in m_Links[node])
            {
                float total = m_Costs[node] + (crawls && m_Low[next] ? cost * CrawlShare / (1 + CrawlCost) : cost);
                if (m_Visited[next] != m_Search || total < m_Costs[next] - 0.001f)
                {
                    m_Visited[next] = m_Search;
                    m_Costs[next] = total;
                    m_From[next] = node;
                    m_Open.Enqueue(next, total + Vector3.Distance(m_Nodes[next], m_Nodes[goal]));
                }
            }
        }

        return null;
    }

    /// <summary>Length of the shortest way from any of some points to each of the <see cref="Places"/>, in the same order.</summary>
    public IReadOnlyList<float> WalkingDistances(IEnumerable<Vector3> from)
    {
        m_Search++;
        m_Open.Clear();
        foreach (int start in from.Select(Nearest).Where(node => node >= 0).Distinct())
        {
            m_Costs[start] = 0;
            m_Visited[start] = m_Search;
            m_Open.Enqueue(start, 0);
        }

        while (m_Open.TryDequeue(out int node, out float distance))
        {
            if (distance > m_Costs[node])
            {
                continue;
            }

            foreach ((int next, float cost) in m_Links[node])
            {
                float total = distance + cost;
                if (m_Visited[next] != m_Search || total < m_Costs[next])
                {
                    m_Visited[next] = m_Search;
                    m_Costs[next] = total;
                    m_Open.Enqueue(next, total);
                }
            }
        }

        return Enumerable.Range(0, m_Nodes.Count).Where(IsPlace)
            .Select(i => m_Visited[i] == m_Search ? m_Costs[i] : float.PositiveInfinity).ToList();
    }

    /// <summary>Share of a circle on the ground where somebody can stand at about the same height, 0 to 1.</summary>
    public float FreeShare(Vector3 center, float radius)
    {
        (int x, int z) = CellOf(center);
        int cells = (int)(radius / CellSize);
        int all = 0;
        int free = 0;
        for (int dx = -cells; dx <= cells; dx++)
        {
            for (int dz = -cells; dz <= cells; dz++)
            {
                if ((dx * dx) + (dz * dz) > cells * cells)
                {
                    continue;
                }

                all++;
                foreach (int node in m_Cells.GetValueOrDefault((x + dx, z + dz)) ?? [])
                {
                    if (m_Reachable[node] && MathF.Abs(m_Nodes[node].Y - center.Y) < 0.7f)
                    {
                        free++;
                        break;
                    }
                }
            }
        }

        return (float)free / all;
    }

    /// <summary>The standing place closest to a point.</summary>
    public Vector3? NearestPlace(Vector3 position) => Nearest(position) is int node and >= 0 ? m_Nodes[node] : null;

    /// <summary>Whether one can walk straight from one point to another without falling or bumping into something.</summary>
    public bool CanWalkStraight(Vector3 from, Vector3 to)
    {
        Vector3 way = to - from;
        int steps = Math.Max(1, (int)(new Vector2(way.X, way.Z).Length() / (CellSize * 0.5f)));
        float height = from.Y;
        for (int i = 1; i <= steps; i++)
        {
            Vector3 point = from + (way * i / steps);
            float? next = null;
            foreach (int node in At(point))
            {
                float difference = m_Nodes[node].Y - height;
                if (!m_Tight[node] && !m_Edge[node] && difference is < 0.3f and > -0.6f && (next is null || m_Nodes[node].Y > next))
                {
                    next = m_Nodes[node].Y;
                }
            }

            if (next is null || !HasRoomBeside(point, next.Value))
            {
                return false;
            }

            height = next.Value;
        }

        return MathF.Abs(height - to.Y) < 0.6f;
    }

    /// <summary>Between two cells the body reaches into both, so the other one must not be a wall either.</summary>
    private bool HasRoomBeside(Vector3 point, float height)
    {
        (int x, int z) = CellOf(point);
        float right = (point.X / CellSize) - x;
        float back = (point.Z / CellSize) - z;
        int sideX = MathF.Abs(right) > 0.15f ? MathF.Sign(right) : 0;
        int sideZ = MathF.Abs(back) > 0.15f ? MathF.Sign(back) : 0;
        return (sideX == 0 || IsLowEnough(x + sideX, z, height)) && (sideZ == 0 || IsLowEnough(x, z + sideZ, height))
            && (sideX == 0 || sideZ == 0 || IsLowEnough(x + sideX, z + sideZ, height));
    }

    private bool IsLowEnough(int x, int z, float height)
    {
        foreach (int node in m_Cells.GetValueOrDefault((x, z)) ?? [])
        {
            // A floor further down belongs to another storey and says nothing about a wall up here.
            if (m_Nodes[node].Y - height is < 0.3f and > -MaxDrop - 0.1f)
            {
                return true;
            }
        }

        return false;
    }

    private void FindPlaces(GameMap map, BoxFinder boxes)
    {
        // Every surface that somebody could stand on, looked up by cell.
        var tops = new Dictionary<(int, int), HashSet<float>>();
        foreach (Aabb box in map.Boxes.Select(box => box.Bounds))
        {
            int minX = (int)MathF.Ceiling((box.Min.X - PlayerState.HalfWidth) / CellSize);
            int maxX = (int)MathF.Floor((box.Max.X + PlayerState.HalfWidth) / CellSize);
            int minZ = (int)MathF.Ceiling((box.Min.Z - PlayerState.HalfWidth) / CellSize);
            int maxZ = (int)MathF.Floor((box.Max.Z + PlayerState.HalfWidth) / CellSize);
            if ((long)(maxX - minX + 1) * (maxZ - minZ + 1) > MaxCells)
            {
                continue;
            }

            for (int x = minX; x <= maxX; x++)
            {
                for (int z = minZ; z <= maxZ; z++)
                {
                    if (!tops.TryGetValue((x, z), out HashSet<float>? heights))
                    {
                        tops[(x, z)] = heights = [];
                    }

                    heights.Add(box.Max.Y);
                }
            }
        }

        foreach (((int x, int z), HashSet<float> heights) in tops)
        {
            foreach (float height in heights)
            {
                var place = new Vector3(x * CellSize, height, z * CellSize);
                bool stands = boxes.IsFree(PlayerState.BoundsAt(place + new Vector3(0, Skin, 0), PlayerState.StandingHeight));
                if (stands || (map.HasCrawlways && boxes.IsFree(PlayerState.BoundsAt(place + new Vector3(0, Skin, 0), PlayerState.CrouchingHeight))))
                {
                    if (!m_Cells.TryGetValue((x, z), out List<int>? nodes))
                    {
                        m_Cells[(x, z)] = nodes = [];
                    }

                    nodes.Add(m_Nodes.Count);
                    m_Nodes.Add(place);
                    m_Low.Add(!stands);
                    // From above the next step, so that stairs do not count as walls. In a crawlway there is no room for that.
                    var margin = new Vector3(0.05f, 0, 0.05f);
                    Aabb body = PlayerState.BoundsAt(place + new Vector3(0, stands ? PlayerState.StepHeight + 0.02f : Skin, 0), PlayerState.CrouchingHeight);
                    m_Tight.Add(!boxes.IsFree(new Aabb(body.Min - margin, body.Max + margin)));
                }
            }
        }
    }

    private IEnumerable<(int Node, float Cost)> FindLinks(BoxFinder boxes, int node)
    {
        Vector3 here = m_Nodes[node];
        (int x, int z) = CellOf(here);
        int neighbours = m_Directions.Count(direction => Level(x + direction.X, z + direction.Z, here.Y) >= 0);
        float narrow = neighbours < m_Directions.Length ? NarrowCost : 0;
        foreach ((int dx, int dz) in m_Directions)
        {
            bool diagonal = dx != 0 && dz != 0;
            if (diagonal && (Level(x + dx, z, here.Y) < 0 || Level(x, z + dz, here.Y) < 0))
            {
                continue;
            }

            foreach (int next in m_Cells.GetValueOrDefault((x + dx, z + dz)) ?? [])
            {
                float climb = m_Nodes[next].Y - here.Y;
                if (climb is > MaxJump or < -MaxDrop || (diagonal && MathF.Abs(climb) > 0.3f))
                {
                    continue;
                }

                // The ceiling of the storey below lies in between, or the one above is too low to jump.
                if (MathF.Abs(climb) > MaxClimb && !IsOpen(boxes, climb < 0 ? m_Nodes[next] : here, MathF.Max(here.Y, m_Nodes[next].Y)))
                {
                    continue;
                }

                float length = CellSize * (diagonal ? 1.4142f : 1);
                yield return (next, (length * (1 + narrow + (m_Low[next] ? CrawlCost : 0))) + (climb > MaxClimb ? JumpCost : MathF.Abs(climb)) + (m_Tight[next] || m_Edge[next] ? TightCost : 0));
            }
        }
    }

    private bool IsBesideDrop(BoxFinder boxes, Vector3 place)
    {
        (int x, int z) = CellOf(place);
        return m_Directions.Any(way => !(m_Cells.GetValueOrDefault((x + way.X, z + way.Z)) ?? []).Any(node => m_Nodes[node].Y - place.Y is < MaxJump and > -MaxDrop - 0.1f)
            && boxes.IsFree(PlayerState.BoundsAt(place + new Vector3(way.X * CellSize, Skin, way.Z * CellSize), PlayerState.CrouchingHeight)));
    }

    /// <summary>Whether a body fits everywhere between a place and a height above it.</summary>
    private static bool IsOpen(BoxFinder boxes, Vector3 place, float top)
    {
        Aabb body = PlayerState.BoundsAt(place + new Vector3(0, Skin, 0), PlayerState.CrouchingHeight);
        return boxes.IsFree(new Aabb(body.Min, body.Max with { Y = top + Skin + PlayerState.CrouchingHeight }));
    }

    /// <summary>Node of a cell at about the same height, or -1.</summary>
    private int Level(int x, int z, float height)
    {
        foreach (int node in m_Cells.GetValueOrDefault((x, z)) ?? [])
        {
            if (MathF.Abs(m_Nodes[node].Y - height) < MaxClimb)
            {
                return node;
            }
        }

        return -1;
    }

    private bool[] FindReachable(IReadOnlyList<SpawnPoint> spawns)
    {
        var reachable = new bool[m_Nodes.Count];
        var open = new Stack<int>();
        foreach (SpawnPoint spawn in spawns)
        {
            int node = Nearest(spawn.Position);
            if (node >= 0)
            {
                m_Starts.Add(node);
            }

            if (node >= 0 && !reachable[node])
            {
                reachable[node] = true;
                open.Push(node);
            }

            while (open.TryPop(out int current))
            {
                foreach ((int next, _) in m_Links[current])
                {
                    if (!reachable[next])
                    {
                        reachable[next] = true;
                        open.Push(next);
                    }
                }
            }
        }

        return reachable;
    }

    private List<Vector3> Straighten(int goal)
    {
        var nodes = new List<Vector3>();
        for (int node = goal; node >= 0; node = m_From[node])
        {
            nodes.Add(m_Nodes[node]);
        }

        nodes.Reverse();
        var corners = new List<Vector3> { nodes[0] };
        int current = 0;
        while (current < nodes.Count - 1)
        {
            int next = current + 1;
            // Large steps first, so long straight ways need only a few tests.
            for (int step = Math.Min(nodes.Count - 1 - current, 24); step > 1; step /= 2)
            {
                if (CanWalkStraight(nodes[current], nodes[current + step]))
                {
                    next = current + step;
                    break;
                }
            }

            corners.Add(nodes[next]);
            current = next;
        }

        return corners;
    }

    private int Nearest(Vector3 position)
    {
        (int x, int z) = CellOf(position);
        int best = -1;
        float bestDistance = float.MaxValue;
        for (int ring = 0; ring <= 8; ring++)
        {
            for (int dx = -ring; dx <= ring; dx++)
            {
                for (int dz = -ring; dz <= ring; dz++)
                {
                    if (Math.Max(Math.Abs(dx), Math.Abs(dz)) != ring)
                    {
                        continue;
                    }

                    foreach (int node in m_Cells.GetValueOrDefault((x + dx, z + dz)) ?? [])
                    {
                        // Another floor is much further away than it looks. Places nobody gets to are no use.
                        Vector3 way = m_Nodes[node] - position;
                        float distance = new Vector2(way.X, way.Z).LengthSquared() + (way.Y * way.Y * 9);
                        if (distance < bestDistance && (m_Reachable is null || m_Reachable[node]))
                        {
                            bestDistance = distance;
                            best = node;
                        }
                    }
                }
            }

            if (best >= 0 && bestDistance < 1 + (ring * ring * CellSize * CellSize))
            {
                break;
            }
        }

        return best;
    }

    private IReadOnlyList<int> At(Vector3 position) => (IReadOnlyList<int>?)m_Cells.GetValueOrDefault(CellOf(position)) ?? [];

    private static (int, int) CellOf(Vector3 position) => ((int)MathF.Round(position.X / CellSize), (int)MathF.Round(position.Z / CellSize));
}
