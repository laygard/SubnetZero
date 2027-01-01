using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SubnetZero.Core;

namespace SubnetZero.Game;

/// <summary>
/// Shows where the large things of a map are: crates and parasols that were cut out of its model, vehicles and fences.
/// At home all of them look exactly as if they were a part of the map.
/// </summary>
public sealed partial class ThingView : Node3D
{
    private sealed class Shown
    {
        /// <summary>Everything that moves, with its place while the thing is at home.</summary>
        public List<(Node3D Node, Transform3D Home)> Nodes { get; } = [];

        /// <summary>Dirt on the ground around it. It does not go along, and as soon as the thing is gone, nobody sees it any more.</summary>
        public Node3D? Hem { get; set; }
        public ThingPose Pose { get; set; }
        public bool Moves { get; set; }
        public double HeardFrom { get; set; } = -1;
        public int Heard { get; set; }
        public bool WasLeaning { get; set; }

        /// <summary>Its materials before there was soot on them.</summary>
        public List<Material?>? Clean { get; set; }
        public int Wear { get; set; }

        public float Burnt { get; set; }

        /// <summary>Smoke and flames of a vehicle that has taken too much.</summary>
        public VehicleFire? Fire { get; set; }

        /// <summary>A vehicle with a flat tire does not stand straight.</summary>
        public Transform3D Lean { get; set; } = Transform3D.Identity;
    }

    private readonly Shown[] m_Shown;
    private readonly MapFixtures m_Fixtures;
    private readonly SwingingThings m_Swinging;
    private readonly GameMap m_Map;

    /// <summary>It leaves the place where it was. What stuck to it there has to go. The space is where it was before.</summary>
    public event Action<MapThing, Core.Aabb>? Left;

    /// <summary>A vehicle and its windows are seen a little beside where the server knows them.</summary>
    public event Action<int, Transform3D>? Settled;

    /// <summary>A vehicle begins to burn.</summary>
    public event Action<Vector3>? CaughtFire;

    /// <summary>How bright the day is for smoke, and how much of the sun reaches a place. Comes from the map.</summary>
    public Func<Vector3, Color> SmokeLight { get; set; } = _ => Colors.White;

    public AudioStream? FireSound { get; set; }

    /// <summary>It hits the ground or a wall.</summary>
    public event Action<MapThing, TumbleImpact>? Landed;

    /// <param name="map">As the map was built, with everything at home.</param>
    /// <param name="shapes">See <see cref="ModAssets.MapModel.Things"/>.</param>
    public ThingView(GameMap map, IReadOnlyDictionary<int, ArrayMesh> shapes, MapFixtures fixtures, SwingingThings swinging)
    {
        (m_Map, m_Fixtures, m_Swinging) = (map, fixtures, swinging);
        m_Shown = [.. map.Things.Select(thing => new Shown { Pose = thing.Home })];
        for (int i = 0; i < m_Shown.Length; i++)
        {
            if (shapes.TryGetValue(i, out ArrayMesh? shape))
            {
                var node = new MeshInstance3D { Mesh = shape };
                AddChild(node);
                m_Shown[i].Nodes.Add((node, Transform3D.Identity));
                fixtures.AddThing(i, map.Things[i], shape);
            }

            if (shapes.TryGetValue(ThingCutter.HemOf(i), out ArrayMesh? dirt))
            {
                AddChild(m_Shown[i].Hem = new MeshInstance3D { Mesh = dirt });
            }

            if (map.Things[i].Fixture >= 0 && fixtures.ModelOf(map.Things[i].Fixture) is Node3D vehicle)
            {
                LetMove(vehicle);
                m_Shown[i].Nodes.Add((vehicle, vehicle.Transform));
            }
        }
    }

    /// <summary>After the materials are there.</summary>
    public void Prepare()
    {
        LetMove(this);
        LampCasters.PrepareWalls(this);
    }

    /// <summary>A map without a model consists of simple boxes.</summary>
    /// <param name="box">Its number in the map.</param>
    public void TakeBox(int box, MeshInstance3D node)
    {
        for (int i = 0; i < m_Shown.Length; i++)
        {
            if (m_Map.Things[i].Boxes.Contains(box) && m_Map.Things[i].Fixture < 0)
            {
                node.MaterialOverride = ModAssets.OnTheShape(node.MaterialOverride);
                LetMove(node);
                m_Shown[i].Nodes.Add((node, node.Transform));
            }
        }
    }

    /// <summary>A part of a fence is a detail of the map like a plant, somebody else has made it.</summary>
    /// <param name="detail">Its number in the map.</param>
    public void Take(int detail, Node3D node)
    {
        for (int i = 0; i < m_Shown.Length; i++)
        {
            if (m_Map.Things[i].Details?.Contains(detail) == true)
            {
                LetMove(node);
                m_Shown[i].Nodes.Add((node, node.Transform));
            }
        }
    }

    /// <summary>Otherwise the light of the surroundings would keep it at its first place, and whatever comes there later would be black.</summary>
    private static void LetMove(Node3D node)
    {
        foreach (GeometryInstance3D mesh in ModAssets.FindAll<GeometryInstance3D>(node))
        {
            mesh.GIMode = GeometryInstance3D.GIModeEnum.Dynamic;
        }

        if (node is GeometryInstance3D self)
        {
            self.GIMode = GeometryInstance3D.GIModeEnum.Dynamic;
        }
    }

    /// <summary>From the place at home to the one in a pose.</summary>
    public static Transform3D MotionOf(MapThing thing, in ThingPose pose)
    {
        var turn = new Basis(new Quaternion(pose.Turn.X, pose.Turn.Y, pose.Turn.Z, pose.Turn.W));
        return pose == thing.Home ? Transform3D.Identity : new Transform3D(turn, WorldView.ToGodot(pose.Center) - (turn * WorldView.ToGodot(thing.Pivot)));
    }

    /// <summary>Once for every picture.</summary>
    /// <param name="seconds">On the clock of the server.</param>
    public void Show(ThingField field, double seconds)
    {
        if (field.Count != m_Shown.Length)
        {
            // The next map is loading.
            return;
        }

        for (int i = 0; i < m_Shown.Length; i++)
        {
            Shown shown = m_Shown[i];
            ThingPiece piece = field[i];
            if (shown.Pose != piece.Pose || shown.Moves != piece.IsMoving)
            {
                Move(i, shown, piece);
            }

            if (shown.Wear != piece.Wear)
            {
                shown.Wear = piece.Wear;
                if (piece.Thing.Fixture >= 0)
                {
                    shown.Lean = m_Fixtures.ShowWear(piece);
                    Move(i, shown, piece);
                }
                else
                {
                    ShowSoot(shown, piece);
                }
            }

            if (piece.Thing.Fixture >= 0)
            {
                ShowFire(shown, piece, seconds);
            }

            if (piece.IsMoving)
            {
                Listen(shown, piece, seconds);
            }
        }
    }

    private void ShowFire(Shown shown, ThingPiece piece, double seconds)
    {
        VehicleStage stage = piece.StageAt(seconds);
        float burnt = piece.BurntAt(seconds);
        if (shown.Burnt != burnt)
        {
            shown.Burnt = burnt;
            m_Fixtures.Burn(piece.Thing.Fixture, burnt);
        }

        if (stage < VehicleStage.Smoking || shown.Nodes is not [(Node3D model, _), ..])
        {
            shown.Fire?.QueueFree();
            shown.Fire = null;
            return;
        }

        double burns = piece.BurnsFrom is double from ? seconds - from : -1;
        if (shown.Fire is null)
        {
            AddChild(shown.Fire = new VehicleFire(m_Fixtures.EngineOf(piece.Thing.Fixture), SmokeLight, FireSound));
        }

        if (shown.Fire.Show(model.GlobalTransform, piece.Damage, burns))
        {
            CaughtFire?.Invoke(model.GlobalPosition);
        }
    }

    private void Move(int index, Shown shown, ThingPiece piece)
    {
        MapThing thing = piece.Thing;
        if (shown.Moves != piece.IsMoving)
        {
            foreach ((Node3D node, _) in shown.Nodes)
            {
                DecorView.HoldBackLamps(node, !piece.IsMoving);
            }
        }

        if (!shown.Moves && shown.Pose != piece.Pose)
        {
            Left?.Invoke(thing, ThingField.SpaceAt(thing, new ThingPlace(shown.Pose == thing.Home ? ThingWhere.Home : ThingWhere.Moved, shown.Pose)));
        }

        (shown.Pose, shown.Moves) = (piece.Pose, piece.IsMoving);
        Transform3D motion = MotionOf(thing, piece.Pose);
        shown.Hem?.SetVisible(!piece.WasPushed);
        foreach ((Node3D node, Transform3D home) in shown.Nodes)
        {
            if (thing.Kind == ThingKind.Fence)
            {
                m_Swinging.Hold(node, piece.WasPushed);
            }

            node.Transform = motion * home;
        }

        // Only what stands on its wheels goes down with them.
        if (thing.Fixture >= 0 && shown.Lean != Transform3D.Identity && shown.Nodes is [(Node3D model, Transform3D parked), ..])
        {
            bool stands = !piece.IsMoving && motion.Basis.Y.Y > 0.9f;
            model.Transform = stands ? motion * parked * shown.Lean : motion * parked;
            Settled?.Invoke(thing.Fixture, stands ? motion * parked * shown.Lean * (motion * parked).AffineInverse() : Transform3D.Identity);
        }
        else if (thing.Fixture >= 0 && shown.WasLeaning)
        {
            Settled?.Invoke(thing.Fixture, Transform3D.Identity);
        }

        shown.WasLeaning = shown.Lean != Transform3D.Identity;

        m_Fixtures.Move(index, motion, piece.WasPushed);
    }

    /// <summary>An explosion blackens a crate where it has hit it.</summary>
    private static void ShowSoot(Shown shown, ThingPiece piece)
    {
        if (shown.Nodes is not [(MeshInstance3D mesh, _), ..])
        {
            return;
        }

        int count = mesh.Mesh.GetSurfaceCount();
        if (piece.Hits.Count == 0)
        {
            for (int i = 0; shown.Clean is not null && i < count; i++)
            {
                mesh.SetSurfaceOverrideMaterial(i, shown.Clean[i]);
            }

            shown.Clean = null;
            return;
        }

        if (shown.Clean is null)
        {
            shown.Clean = [.. Enumerable.Range(0, count).Select(mesh.GetSurfaceOverrideMaterial)];
            for (int i = 0; i < count; i++)
            {
                // All crates share their materials, this one needs its own from now on.
                if (shown.Clean[i] is ShaderMaterial shared && WorldSurface.IsLoose(shared))
                {
                    mesh.SetSurfaceOverrideMaterial(i, WorldSurface.Copy(shared));
                }
            }
        }

        for (int i = 0; i < count; i++)
        {
            if (mesh.GetSurfaceOverrideMaterial(i) is ShaderMaterial own && WorldSurface.IsLoose(own))
            {
                WorldSurface.Blacken(own, piece.Thing, piece.Hits);
            }
        }
    }

    private void Listen(Shown shown, ThingPiece piece, double seconds)
    {
        if (shown.HeardFrom != piece.PushedAt)
        {
            (shown.HeardFrom, shown.Heard) = (piece.PushedAt, 0);
        }

        for (; shown.Heard < piece.Impacts.Count && piece.PushedAt + piece.Impacts[shown.Heard].Seconds <= seconds; shown.Heard++)
        {
            if (seconds - piece.PushedAt - piece.Impacts[shown.Heard].Seconds < 0.25)
            {
                Landed?.Invoke(piece.Thing, piece.Impacts[shown.Heard]);
            }
        }
    }
}
