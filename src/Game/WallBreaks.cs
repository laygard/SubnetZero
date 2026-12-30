using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using SubnetZero.Core;

namespace SubnetZero.Game;

/// <summary>Shows which walls of the map are cracked or open. Their pieces were cut out of the model when it was read.</summary>
public sealed partial class WallBreaks : Node3D
{
    /// <summary>What can be seen inside of broken walls, in the order of <see cref="HoleBuilder.Materials"/>.</summary>
    public static readonly string[] MaterialNames = ["base:concrete", "base:brick", "base:broken_concrete", "base:broken_grain", "base:brick_rubble"];

    private readonly GameMap m_Map;
    private readonly WallCutter.Parts m_Walls;
    private readonly HoleBuilder.Materials m_Materials;
    private readonly MeshInstance3D?[] m_Holes;
    private readonly byte[] m_Shown;
    private readonly float[] m_Away;
    private readonly bool[] m_Pushed;

    /// <summary>All holes that may be needed. Whoever asks first calculates it, usually the thread in the background.</summary>
    private readonly ConcurrentDictionary<(int Index, byte Stage, bool Forward), Lazy<HoleBuilder.Shape>> m_Shapes = [];
    private readonly List<Flight> m_Flights = [];
    private volatile bool m_Closed;

    /// <param name="map">Without any holes.</param>
    /// <param name="walls">Parts of the model, already with their materials.</param>
    public WallBreaks(GameMap map, WallCutter.Parts walls, SurfaceMap surfaces, Func<string, Material> wall, Lazy<Color[]> bricks)
    {
        (m_Map, m_Walls) = (map, walls);
        int count = map.Breaches.Count;
        (m_Holes, m_Shown, m_Away, m_Pushed) = (new MeshInstance3D?[count], new byte[count], new float[count], new bool[count]);
        m_Materials = new HoleBuilder.Materials(wall(MaterialNames[0]), wall(MaterialNames[1]), wall(MaterialNames[2]), wall(MaterialNames[3]), wall(MaterialNames[4]), bricks);
        for (int i = 0; i < count; i++)
        {
            WallCutter.Skin? skin = i < walls.Skins.Length ? walls.Skins[i] : null;
            HoleBuilder.Paint? paint = skin is null ? null : new(wall(skin.Name), WorldSurface.IsPossible ? skin.Tint : skin.Tint.SrgbToLinear());
            foreach (byte stage in new byte[] { 1, 2 })
            {
                foreach (bool forward in new[] { true, false })
                {
                    int index = i;
                    m_Shapes[(i, stage, forward)] = new(() => HoleBuilder.Create(map.Breaches[index], (BreachStage)stage, map, surfaces, m_Materials, paint, forward ? 1 : -1, index));
                }
            }
        }
    }

    public override void _Ready()
    {
        List<Lazy<HoleBuilder.Shape>> shapes = [.. m_Shapes.OrderBy(entry => entry.Key).Select(entry => entry.Value)];
        Task.Run(() =>
        {
            foreach (Lazy<HoleBuilder.Shape> shape in shapes)
            {
                if (m_Closed)
                {
                    return;
                }

                _ = shape.Value;
            }
        });
    }

    public override void _Process(double delta) => m_Flights.RemoveAll(flight => flight.Advance((float)delta));

    public override void _ExitTree() => m_Closed = true;

    /// <summary>A tiny piece of every material that a hole can have, or null if no wall can break.</summary>
    public MeshInstance3D? CreateSamples() => m_Map.Breaches.Count == 0 ? null : new MeshInstance3D { Mesh = HoleBuilder.CreateSamples(m_Materials) };

    /// <summary>The next change of this wall comes from there.</summary>
    public void Push(int index, Vector3 direction)
    {
        if (index < m_Away.Length)
        {
            (m_Away[index], m_Pushed[index]) = (direction[m_Map.Breaches[index].Axis], true);
        }
    }

    /// <summary>Returns the numbers of all walls that look different now.</summary>
    public List<int> Show(IReadOnlyList<byte> stages)
    {
        List<int> changed = [];
        for (int i = 0; i < m_Shown.Length; i++)
        {
            byte stage = i < stages.Count ? stages[i] : (byte)0;
            if (stage == m_Shown[i])
            {
                continue;
            }

            m_Shown[i] = stage;
            changed.Add(i);
            m_Holes[i]?.QueueFree();
            m_Holes[i] = null;
            if (i < m_Walls.Rings.GetLength(0))
            {
                m_Walls.Rings[i, 0].Visible = stage == 0;
                m_Walls.Rings[i, 1].Visible = stage < (byte)BreachStage.Open;
            }

            if (stage != 0)
            {
                HoleBuilder.Shape shape = m_Shapes[(i, stage, m_Away[i] >= 0)].Value;
                AddChild(m_Holes[i] = new MeshInstance3D { Mesh = HoleBuilder.ToMesh(shape.Parts), GIMode = GeometryInstance3D.GIModeEnum.Static });
                var loose = new MeshInstance3D { Mesh = HoleBuilder.ToMesh(shape.Loose), GIMode = GeometryInstance3D.GIModeEnum.Static };
                m_Holes[i]!.AddChild(loose);
                // Whoever joins later sees everything where it lies.
                if (m_Pushed[i])
                {
                    m_Flights.Add(new Flight(m_Holes[i]!, loose, shape));
                }
            }

            m_Pushed[i] = false;
        }

        return changed;
    }

    /// <summary>The larger pieces on their way from the wall to the ground.</summary>
    private sealed class Flight
    {
        private const float Gravity = 9.8f;

        /// <summary>After the first hit a piece jumps once more.</summary>
        private const float HopSeconds = 0.24f;

        private readonly Node3D m_Hole;
        private readonly MeshInstance3D m_Resting;
        private readonly List<(MeshInstance3D Node, HoleBuilder.Piece Piece, Vector3 Speed, float Seconds, Vector3 Axis, float Turns)> m_Pieces = [];
        private float m_Age;

        public Flight(Node3D hole, MeshInstance3D resting, HoleBuilder.Shape shape)
        {
            (m_Hole, m_Resting) = (hole, resting);
            resting.Visible = false;
            foreach (HoleBuilder.Piece piece in shape.Pieces)
            {
                var node = new MeshInstance3D { Mesh = HoleBuilder.ToMesh(shape, piece), Position = piece.From };
                hole.AddChild(node);
                Vector3 way = piece.Middle - piece.From;
                float fall = Mathf.Sqrt(2 * Mathf.Max(0.1f, -way.Y) / Gravity);
                float seconds = fall * (0.95f + (GD.Randf() * 0.35f));
                Vector3 speed = (way * 0.93f / seconds) + (Vector3.Up * ((Gravity * seconds / 2) + (way.Y * 0.07f / seconds)));
                var axis = new Vector3(GD.Randf() - 0.5f, GD.Randf() - 0.5f, GD.Randf() - 0.5f);
                m_Pieces.Add((node, piece, speed, seconds, axis.LengthSquared() < 0.01f ? Vector3.Right : axis.Normalized(), 3 + (GD.Randf() * 8)));
            }
        }

        /// <summary>Returns true as soon as everything lies still.</summary>
        public bool Advance(float seconds)
        {
            if (!IsInstanceValid(m_Hole) || m_Hole.IsQueuedForDeletion())
            {
                return true;
            }

            m_Age += seconds;
            bool over = true;
            foreach ((MeshInstance3D node, HoleBuilder.Piece piece, Vector3 speed, float flying, Vector3 axis, float turns) in m_Pieces)
            {
                float age = Mathf.Max(0, m_Age - piece.Delay);
                over &= age >= flying + HopSeconds;
                Vector3 place = piece.From + (speed * age) + (Vector3.Down * Gravity * age * age / 2);
                if (age > flying)
                {
                    float share = Mathf.Min((age - flying) / HopSeconds, 1);
                    Vector3 landed = piece.From.Lerp(piece.Middle, 0.93f) with { Y = piece.Middle.Y };
                    place = landed.Lerp(piece.Middle, share) + (Vector3.Up * 0.24f * share * (1 - share));
                }

                float left = Mathf.Max(0, 1 - (age / (flying + HopSeconds)));
                node.Transform = new Transform3D(new Basis(axis, turns * left), place);
            }

            if (over)
            {
                m_Resting.Visible = true;
                m_Pieces.ForEach(piece => piece.Node.QueueFree());
            }

            return over;
        }
    }
}
