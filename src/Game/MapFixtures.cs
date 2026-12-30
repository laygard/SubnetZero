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
    private readonly record struct Shape(Transform3D Place, Transform3D Back, Vector3 Middle, float Radius, TriangleMesh Mesh, (int End, SurfaceKind Kind)[] Kinds);

    private readonly List<Shape> m_Shapes = [];

    /// <param name="types">All kinds of decoration, for what stands beyond the border.</param>
    public MapFixtures(GameMap map, ModAssets assets, IReadOnlyList<DecorInfo> types)
    {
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

            if (!known.TryGetValue(fixture.Type.Id, out var parts))
            {
                known[fixture.Type.Id] = parts = [.. ShapesOf(model)];
            }

            Vector3 size = WorldView.ToGodot(fixture.Type.Extent);
            Transform3D place = Show(model, fixture.Type, fixture.Position, fixture.Yaw, fixture.Paint);
            foreach ((Transform3D inside, TriangleMesh mesh, (int End, SurfaceKind Kind)[] kinds) in parts)
            {
                Transform3D whole = place * inside;
                m_Shapes.Add(new Shape(whole, whole.AffineInverse(), place.Origin + (Vector3.Up * (size.Y / 2)), (size.Length() / 2) + 0.3f, mesh, kinds));
            }

            // Bullets leave their holes on the plate, not behind it.
            if (AddPlates(model, fixture.Type, assets, numbers[turn])?.GenerateTriangleMesh() is TriangleMesh sheet)
            {
                m_Shapes.Add(new Shape(place, place.AffineInverse(), place.Origin + (Vector3.Up * (size.Y / 2)), (size.Length() / 2) + 0.3f, sheet, []));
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

    /// <summary>First place on a vehicle that a way meets, or null. Windows do not count, they are things of their own.</summary>
    public (Vector3 Point, Vector3 Normal, SurfaceKind Kind)? Hit(Vector3 from, Vector3 to)
    {
        float length = from.DistanceTo(to);
        if (m_Shapes.Count == 0 || length < 1e-4f)
        {
            return null;
        }

        Vector3 direction = (to - from) / length;
        (Vector3, Vector3, SurfaceKind)? result = null;
        foreach (Shape shape in m_Shapes)
        {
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
}
