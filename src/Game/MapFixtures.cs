using System.Collections.Generic;
using System.Linq;
using Godot;
using SubnetZero.Core;

namespace SubnetZero.Game;

/// <summary>
/// The vehicles of a map. Their collision consists of a few boxes, but holes and dust have to sit on the bent metal, so this
/// class also finds the place on the model that a bullet really hits.
/// </summary>
public sealed partial class MapFixtures : Node3D
{
    /// <param name="Thing">Which of the <see cref="GameMap.Things"/> it belongs to.</param>
    /// <param name="Home">Its place as the map was built, and <paramref name="Place"/> where it is now.</param>
    /// <param name="Counts">Crates are a part of the map until they move.</param>
    private readonly record struct Shape(int Thing, Transform3D Home, Vector3 HomeMiddle, Transform3D Place, Transform3D Back, Vector3 Middle, float Radius, TriangleMesh Mesh, (int End, SurfaceKind Kind)[] Kinds, bool Counts)
    {
        public static Shape At(int thing, Transform3D place, Vector3 middle, float radius, TriangleMesh mesh, (int End, SurfaceKind Kind)[] kinds, bool counts = true) =>
            new(thing, place, middle, place, place.AffineInverse(), middle, radius, mesh, kinds, counts);

        public Shape Moved(Transform3D motion, bool counts) => this with { Place = motion * Home, Back = (motion * Home).AffineInverse(), Middle = motion * HomeMiddle, Counts = counts };
    }

    private static readonly StringName PlateMark = "plate";
    private readonly Dictionary<int, Node3D> m_Models = [];
    private readonly Dictionary<int, (Transform3D Motion, MapThing Thing)> m_Away = [];
    private readonly IReadOnlyList<MapThing> m_Things;

    private readonly List<Shape> m_Shapes = [];

    /// <summary>Shards of glass look for the ground beside the game, while things may be moving.</summary>
    private readonly System.Threading.Lock m_Lock = new();

    /// <param name="types">All kinds of decoration, for what stands beyond the border.</param>
    public MapFixtures(GameMap map, ModAssets assets, IReadOnlyList<DecorInfo> types)
    {
        (m_Things, m_Fixtures) = (map.Things, map.Fixtures);
        int[] things = [.. map.Fixtures.Select((_, index) => map.Things.ToList().FindIndex(thing => thing.Fixture == index))];
        var known = new Dictionary<string, List<(Transform3D Place, TriangleMesh Mesh, (int End, SurfaceKind Kind)[] Kinds)>>();
        // In a fixed order, so that every computer writes the same numbers.
        DecorInfo?[] behind = [.. map.Scenery.Select(thing => types.FirstOrDefault(type => type.Id == thing.Type))];
        IReadOnlyList<LicensePlate> numbers = LicensePlate.Assign(map.Id, map.Fixtures.Select(fixture => (DecorInfo?)fixture.Type).Concat(behind)
            .Select(type => (IReadOnlyCollection<PlateKind>)[.. (type?.Plates ?? []).Select(plate => plate.Form)]));
        int turn = -1;
        foreach (MapFixture fixture in map.Fixtures)
        {
            turn++;
            if (assets.CreateModel(fixture.Type.Model) is not Node3D model)
            {
                continue;
            }

            m_Models[turn] = model;
            if (!known.TryGetValue(fixture.Type.Id, out var parts))
            {
                known[fixture.Type.Id] = parts = [.. ShapesOf(model)];
            }

            Vector3 size = WorldView.ToGodot(fixture.Type.Extent);
            Transform3D place = Show(model, fixture.Type, fixture.Position, fixture.Yaw, fixture.Paint);
            foreach ((Transform3D inside, TriangleMesh mesh, (int End, SurfaceKind Kind)[] kinds) in parts)
            {
                Transform3D whole = place * inside;
                m_Shapes.Add(Shape.At(things[turn], whole, place.Origin + (Vector3.Up * (size.Y / 2)), (size.Length() / 2) + 0.3f, mesh, kinds));
            }

            // Bullets leave their holes on the plate, not behind it.
            if (AddPlates(model, fixture.Type, assets, numbers[turn])?.GenerateTriangleMesh() is TriangleMesh sheet)
            {
                m_Shapes.Add(Shape.At(things[turn], place, place.Origin + (Vector3.Up * (size.Y / 2)), (size.Length() / 2) + 0.3f, sheet, []));
            }
        }

        foreach ((MapDecor thing, DecorInfo? kind) in map.Scenery.Zip(behind))
        {
            turn++;
            if (kind is not DecorInfo type || assets.CreateModel(type.Model) is not Node3D model)
            {
                continue;
            }

            Show(model, type, thing.Position, thing.Yaw, thing.Paint);
            AddPlates(model, type, assets, numbers[turn]);
            foreach (PaneInfo pane in type.Panes ?? [])
            {
                if (assets.CreateModel(pane.Model) is Node3D glass)
                {
                    glass.Position = new Vector3(pane.Position[0], pane.Position[1], pane.Position[2]);
                    model.AddChild(glass);
                }
            }
        }
    }

    private static Mesh? AddPlates(Node3D model, DecorInfo type, ModAssets assets, LicensePlate number)
    {
        if (type.Plates is not { Count: > 0 } plates || assets.NumberPlates?.Build(plates, number) is not MeshInstance3D sheet)
        {
            return null;
        }

        sheet.SetMeta(PlateMark, true);
        model.AddChild(sheet);
        return sheet.Mesh;
    }

    private Transform3D Show(Node3D model, DecorInfo type, System.Numerics.Vector3 position, float yaw, string? paint)
    {
        var place = new Transform3D(new Basis(Vector3.Up, yaw), WorldView.ToGodot(position));
        model.Transform = place;
        if (paint is not null && type.Paint is string before)
        {
            VehiclePaint.Apply(model, Color.FromHtml(before), Color.FromHtml(paint));
        }

        AddChild(model);
        return place;
    }

    /// <summary>What shows one of <see cref="GameMap.Fixtures"/>.</summary>
    public Node3D? ModelOf(int fixture) => m_Models.GetValueOrDefault(fixture);

    /// <summary>A crate or a parasol. Its picture counts for holes as soon as it lies somewhere else.</summary>
    public void AddThing(int index, MapThing thing, ArrayMesh shape)
    {
        if (shape.GenerateTriangleMesh() is TriangleMesh mesh)
        {
            Vector3 size = WorldView.ToGodot(thing.Size);
            SurfaceKind kind = thing.Material switch { DecorMaterial.Metal => SurfaceKind.Metal, DecorMaterial.Plant => SurfaceKind.Sand, _ => SurfaceKind.Wood };
            using var held = m_Lock.EnterScope();
            m_Shapes.Add(Shape.At(index, Transform3D.Identity, WorldView.ToGodot((thing.Bounds.Min + thing.Bounds.Max) / 2), (size.Length() / 2) + 0.3f, mesh, [(int.MaxValue, kind)], counts: false));
        }
    }

    /// <param name="index">One of <see cref="GameMap.Things"/>.</param>
    /// <param name="motion">From its place at home to where it is now.</param>
    public void Move(int index, Transform3D motion, bool away)
    {
        using var held = m_Lock.EnterScope();
        if (away)
        {
            m_Away[index] = (motion, m_Things[index]);
        }
        else
        {
            m_Away.Remove(index);
        }

        for (int i = 0; i < m_Shapes.Count; i++)
        {
            if (m_Shapes[i].Thing == index)
            {
                m_Shapes[i] = m_Shapes[i].Moved(motion, away || m_Things[index].Fixture >= 0);
            }
        }
    }

    /// <summary>Whether something that was moved lies at this place. Its collision only consists of steps, so its picture counts.</summary>
    public bool IsMovedAt(Vector3 place)
    {
        using var held = m_Lock.EnterScope();
        foreach ((Transform3D motion, MapThing thing) in m_Away.Values)
        {
            if (Near(thing, motion.AffineInverse() * place, 0.3f))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether something stood here that is somewhere else now.</summary>
    public bool IsGoneFrom(Vector3 place)
    {
        using var held = m_Lock.EnterScope();
        foreach ((_, MapThing thing) in m_Away.Values)
        {
            if (thing.Fixture < 0 && Near(thing, place, 0.04f))
            {
                return true;
            }
        }

        return false;
    }

    private static bool Near(MapThing thing, Vector3 atHome, float spare)
    {
        Vector3 low = WorldView.ToGodot(thing.Bounds.Min), high = WorldView.ToGodot(thing.Bounds.Max);
        return atHome.X > low.X - spare && atHome.X < high.X + spare && atHome.Y > low.Y + (spare < 0.1f ? 0.03f : -spare) && atHome.Y < high.Y + spare && atHome.Z > low.Z - spare && atHome.Z < high.Z + spare;
    }

    /// <summary>First place on a vehicle, or on something else that was moved, that a way meets, or null. Windows do not count, they are things of their own.</summary>
    public (Vector3 Point, Vector3 Normal, SurfaceKind Kind)? Hit(Vector3 from, Vector3 to)
    {
        float length = from.DistanceTo(to);
        if (m_Shapes.Count == 0 || length < 1e-4f)
        {
            return null;
        }

        Vector3 direction = (to - from) / length;
        (Vector3, Vector3, SurfaceKind)? result = null;
        using var held = m_Lock.EnterScope();
        foreach (Shape shape in m_Shapes)
        {
            if (!shape.Counts)
            {
                continue;
            }

            float ahead = Mathf.Clamp((shape.Middle - from).Dot(direction), 0, length);
            if ((from + (direction * ahead)).DistanceTo(shape.Middle) > shape.Radius)
            {
                continue;
            }

            Godot.Collections.Dictionary hit = shape.Mesh.IntersectRay(shape.Back * from, (shape.Back.Basis * direction).Normalized());
            if (hit.Count == 0)
            {
                continue;
            }

            Vector3 point = shape.Place * hit["position"].AsVector3();
            float distance = from.DistanceTo(point);
            if (distance <= length)
            {
                int face = hit["face_index"].AsInt32();
                Vector3 normal = (shape.Place.Basis * hit["normal"].AsVector3()).Normalized();
                length = distance;
                result = (point, normal.Dot(direction) > 0 ? -normal : normal, shape.Kinds.FirstOrDefault(kind => face < kind.End, (End: 0, Kind: SurfaceKind.Metal)).Kind);
            }
        }

        return result;
    }

    private static IEnumerable<(Transform3D, TriangleMesh, (int End, SurfaceKind Kind)[])> ShapesOf(Node3D model)
    {
        IEnumerable<MeshInstance3D> meshes = ModAssets.FindAll<MeshInstance3D>(model);
        foreach (MeshInstance3D mesh in model is MeshInstance3D self ? meshes.Prepend(self) : meshes)
        {
            if (mesh.Mesh?.GenerateTriangleMesh() is not TriangleMesh shape)
            {
                continue;
            }

            Transform3D place = Transform3D.Identity;
            for (Node3D? node = mesh; node is not null && node != model; node = node.GetParent() as Node3D)
            {
                place = node.Transform * place;
            }

            var kinds = new List<(int End, SurfaceKind Kind)>();
            int end = 0;
            for (int i = 0; i < mesh.Mesh.GetSurfaceCount(); i++)
            {
                end += mesh.Mesh is ArrayMesh array ? array.SurfaceGetArrayIndexLen(i) / 3 : 0;
                kinds.Add((end, KindOf(mesh.Mesh.SurfaceGetMaterial(i)?.ResourceName ?? "")));
            }

            yield return (place, shape, [.. kinds]);
        }
    }

    private static SurfaceKind KindOf(string material) => material switch
    {
        "rubber" or "plastic" => SurfaceKind.Plastic,
        "wood" => SurfaceKind.Wood,
        "lens" or "glass" => SurfaceKind.Glass,
        _ => SurfaceKind.Metal,
    };

    private sealed record Wreck(List<(MeshInstance3D Mesh, int Surface, Material? Before, ShaderMaterial Look, Transform3D ToShape)> Looks);

    private readonly Dictionary<int, Wreck> m_Wrecks = [];
    private readonly IReadOnlyList<MapFixture> m_Fixtures;

    /// <summary>
    /// The first dent of a match would stop the picture for up to two seconds, because the graphics card has to translate the damaged look.
    /// One hidden vehicle of each kind has it from the beginning, so that this happens while the map is loading.
    /// </summary>
    public void PrepareWear()
    {
        foreach (IGrouping<string, KeyValuePair<int, Node3D>> kind in m_Models.GroupBy(model => m_Fixtures[model.Key].Type.Id).ToList())
        {
            (int index, Node3D model) = kind.First();
            foreach (MeshInstance3D mesh in PartsOf(model))
            {
                Transform3D toShape = DecorView.ToRoot(mesh, model).AffineInverse();
                var hidden = new MeshInstance3D { Mesh = mesh.Mesh, Visible = false, GIMode = GeometryInstance3D.GIModeEnum.Dynamic };
                for (int i = 0; i < mesh.Mesh.GetSurfaceCount(); i++)
                {
                    hidden.SetSurfaceOverrideMaterial(i, WreckedSurface.Create(mesh.GetActiveMaterial(i), m_Fixtures[index].Type, toShape, index));
                }

                AddChild(hidden);
            }
        }
    }

    private static IEnumerable<MeshInstance3D> PartsOf(Node3D model) =>
        ModAssets.FindAll<MeshInstance3D>(model).Concat(model is MeshInstance3D self ? [self] : []).Where(mesh => mesh.Mesh is not null && !mesh.HasMeta(PlateMark));

    /// <summary>Dents, soot and flat tires. Returns how the vehicle stands now, compared to one with air in its tires.</summary>
    public Transform3D ShowWear(ThingPiece piece)
    {
        int index = piece.Thing.Fixture;
        if (!m_Models.TryGetValue(index, out Node3D? model))
        {
            return Transform3D.Identity;
        }

        if (piece.Hits.Count == 0 && piece.FlatTires == 0 && piece.Damage == 0)
        {
            if (m_Wrecks.Remove(index, out Wreck? old))
            {
                foreach ((MeshInstance3D mesh, int surface, Material? before, _, _) in old.Looks)
                {
                    mesh.SetSurfaceOverrideMaterial(surface, before);
                }
            }

            return Transform3D.Identity;
        }

        DecorInfo type = m_Fixtures[index].Type;
        List<WheelInfo> wheels = WheelInfo.Of(type);
        if (!m_Wrecks.TryGetValue(index, out Wreck? wreck))
        {
            m_Wrecks[index] = wreck = new Wreck([]);
            foreach (MeshInstance3D mesh in PartsOf(model))
            {
                Transform3D toShape = DecorView.ToRoot(mesh, model).AffineInverse();
                for (int i = 0; i < mesh.Mesh.GetSurfaceCount(); i++)
                {
                    if (WreckedSurface.Create(mesh.GetActiveMaterial(i), type, toShape, index) is ShaderMaterial look)
                    {
                        wreck.Looks.Add((mesh, i, mesh.GetSurfaceOverrideMaterial(i), look, toShape));
                    }
                }
            }
        }

        // From the axes of the map, with the middle of its weight as origin, to the model
        Transform3D toModel = PlaceOf(m_Fixtures[index]).AffineInverse();
        Vector3 pivot = WorldView.ToGodot(piece.Thing.Pivot);
        foreach ((MeshInstance3D mesh, int surface, _, ShaderMaterial look, Transform3D toShape) in wreck.Looks)
        {
            Transform3D way = toShape * toModel;
            WreckedSurface.Show(look, [.. piece.Hits.Select(hit => (way * (WorldView.ToGodot(hit.At) + pivot), (way.Basis * WorldView.ToGodot(hit.Way)).Normalized(), hit.Strength))], piece.FlatTires, wheels, piece.Damage);
            // The glass of the lamps only breaks near an explosion.
            bool stays = look.GetShaderParameter("gone").AsBool() && piece.BurnsFrom is null && !piece.Hits.Any(hit => hit.Strength > 0.45f);
            if (!stays)
            {
                mesh.SetSurfaceOverrideMaterial(surface, look);
            }
        }

        return WreckedSurface.LeanOf(wheels, piece.FlatTires);
    }

    /// <param name="share">How far the fire has come, see <see cref="ThingPiece.BurntAt"/>.</param>
    public void Burn(int fixture, float share)
    {
        foreach ((_, _, _, ShaderMaterial look, _) in m_Wrecks.GetValueOrDefault(fixture)?.Looks ?? [])
        {
            WreckedSurface.Burn(look, share);
        }

        // One can still read the number plates, but there is soot on them.
        foreach (MeshInstance3D plate in m_Models.TryGetValue(fixture, out Node3D? model) ? ModAssets.FindAll<MeshInstance3D>(model).Where(mesh => mesh.HasMeta(PlateMark)) : [])
        {
            if (share > 0 && plate.MaterialOverlay is not StandardMaterial3D)
            {
                plate.MaterialOverlay = new StandardMaterial3D { Transparency = BaseMaterial3D.TransparencyEnum.Alpha, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
            }

            if (plate.MaterialOverlay is StandardMaterial3D soot)
            {
                soot.AlbedoColor = new Color(0.02f, 0.017f, 0.015f, share * 0.6f);
            }

            plate.MaterialOverlay = share > 0 ? plate.MaterialOverlay : null;
        }
    }

    /// <summary>Where smoke and fire come out of a vehicle, seen from its model.</summary>
    public Vector3 EngineOf(int fixture) => WreckedSurface.EngineOf(m_Fixtures[fixture].Type);

    private static Transform3D PlaceOf(MapFixture fixture) => new(new Basis(Vector3.Up, fixture.Yaw), WorldView.ToGodot(fixture.Position));
}
