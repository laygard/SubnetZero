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
    private readonly Remains?[] m_Remains;

    /// <summary>Whether rubble stays on the ground. Otherwise it sinks into it soon. The hole itself stays in any case.</summary>
    public bool Stays { get; set; } = true;
    private volatile bool m_Closed;

    /// <summary>The thread in the background gives the holes the same materials as the walls around them.</summary>
    private readonly ThreadShared m_Held = new();

    /// <param name="map">Without any holes.</param>
    /// <param name="walls">Parts of the model, already with their materials.</param>
    public WallBreaks(GameMap map, WallCutter.Parts walls, SurfaceMap surfaces, Func<string, Material> wall, Lazy<Color[]> bricks)
    {
        (m_Map, m_Walls) = (map, walls);
        int count = map.Breaches.Count;
        m_Remains = new Remains?[count];
        (m_Holes, m_Shown, m_Away, m_Pushed) = (new MeshInstance3D?[count], new byte[count], new float[count], new bool[count]);
        m_Materials = new HoleBuilder.Materials(Held(MaterialNames[0]), Held(MaterialNames[1]), Held(MaterialNames[2]), Held(MaterialNames[3]), Held(MaterialNames[4]), bricks);
        for (int i = 0; i < count; i++)
        {
            WallCutter.Skin? skin = i < walls.Skins.Length ? walls.Skins[i] : null;
            HoleBuilder.Paint? paint = skin is null ? null : new(Held(skin.Name), WorldSurface.IsPossible ? skin.Tint : skin.Tint.SrgbToLinear());
            for (byte number = 1; number <= (byte)map.Breaches[i].Largest; number++)
            {
                foreach (bool forward in new[] { true, false })
                {
                    int index = i;
                    byte stage = number;
                    m_Shapes[(i, stage, forward)] = new(() => HoleBuilder.Create(map.Breaches[index], (BreachStage)stage, map, surfaces, m_Materials, paint, forward ? 1 : -1, index));
                }
            }
        }

        Material Held(string name) => m_Held.Hold(wall(name));
    }

    /// <summary>
    /// The bounced light keeps every fixed part of the map until the camera moves far away. Torn sheets hang where the wall was, so for it
    /// they would be inside of the wall and black in the shade. That is why sheet walls only take this light. Thick walls stay part of it,
    /// otherwise light would come through them into rooms.
    /// </summary>
    private static GeometryInstance3D.GIModeEnum LightOf(Breach breach) =>
        breach.Kind == BreachKind.Sheet ? GeometryInstance3D.GIModeEnum.Dynamic : GeometryInstance3D.GIModeEnum.Static;

    /// <summary>To be called before the model is shown for the first time.</summary>
    public static void PrepareLight(GameMap map, WallCutter.Parts walls)
    {
        for (int i = 0; i < walls.Rings.GetLength(0); i++)
        {
            for (int ring = 0; ring < walls.Rings.GetLength(1); ring++)
            {
                if (walls.Rings[i, ring] is MeshInstance3D part)
                {
                    part.GIMode = LightOf(map.Breaches[i]);
                }
            }
        }
    }

    public override void _Ready()
    {
        List<Lazy<HoleBuilder.Shape>> shapes = [.. m_Shapes.OrderBy(entry => entry.Key).Select(entry => entry.Value)];
        BackgroundWork.Start(() =>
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

    public override void _Process(double delta)
    {
        m_Flights.RemoveAll(flight => flight.Advance((float)delta));
        foreach (Remains? remains in m_Remains)
        {
            remains?.Advance((float)delta, Stays);
        }
    }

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
            byte stage = i < stages.Count ? Math.Min(stages[i], (byte)m_Map.Breaches[i].Largest) : (byte)0;
            if (stage == m_Shown[i])
            {
                continue;
            }

            m_Shown[i] = stage;
            changed.Add(i);
            m_Holes[i]?.QueueFree();
            m_Holes[i] = null;
            m_Remains[i] = null;
            for (int ring = 0; i < m_Walls.Rings.GetLength(0) && ring < m_Walls.Rings.GetLength(1); ring++)
            {
                m_Walls.Rings[i, ring]?.Visible = stage <= ring;
            }

            if (stage != 0)
            {
                HoleBuilder.Shape shape = m_Shapes[(i, stage, m_Away[i] >= 0)].Value;
                AddChild(m_Holes[i] = new MeshInstance3D { Mesh = HoleBuilder.ToMesh(shape.Parts), GIMode = LightOf(m_Map.Breaches[i]) });
                var loose = new MeshInstance3D { Mesh = HoleBuilder.ToMesh(shape.Loose), GIMode = GeometryInstance3D.GIModeEnum.Static };
                var ground = new Node3D();
                ground.AddChild(loose);
                ground.AddChild(new MeshInstance3D { Mesh = HoleBuilder.ToMesh(shape.Rubble), GIMode = GeometryInstance3D.GIModeEnum.Static });
                m_Holes[i]!.AddChild(ground);
                m_Remains[i] = new Remains(ground, loose, m_Pushed[i]);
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

    /// <summary>Everything that lies below a hole.</summary>
    /// <param name="loose">Not visible as long as its pieces still fly.</param>
    /// <param name="isNew">Otherwise it has been there for a while.</param>
    private sealed class Remains(Node3D ground, Node3D loose, bool isNew)
    {
        /// <summary>As high as a heap with a large piece on it.</summary>
        private const float Height = 0.5f;

        private float m_Lying = isNew ? 0 : Leftovers.Seconds + Leftovers.SinkSeconds;

        public void Advance(float seconds, bool stays)
        {
            if (stays)
            {
                m_Lying = 0;
            }
            else if (loose.Visible)
            {
                m_Lying += seconds;
            }

            ground.Visible = !Leftovers.IsGoneAt(m_Lying);
            ground.Position = Vector3.Down * Height * Leftovers.SunkAt(m_Lying);
        }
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
