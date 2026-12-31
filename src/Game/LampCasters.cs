using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SubnetZero.Core;

namespace SubnetZero.Game;

/// <summary>
/// What throws the shadows of lamps in rooms. A map model consists of few large shapes, and most of them have leaves or water in them.
/// Those move in the shader, so the engine would draw every lamp that touches such a shape in every picture once more, with hundreds of
/// thousands of triangles. So walls and ceilings around the lamps exist a second time: in small pieces, without anything that
/// moves, and only for the shadows of lamps. Nobody ever sees them.
/// </summary>
public static class LampCasters
{
    /// <summary>Length of the pieces in meters. The engine leaves out those that are not on a side of a lamp.</summary>
    private const float PieceSize = 4;

    /// <summary>In meters, see <see cref="Split"/>.</summary>
    private const float LongestEdge = 1.5f;

    /// <summary>A shadow reaches as far as the light, and a wall a bit further away does no harm.</summary>
    private const float Spare = 0.2f;

    /// <summary>Longest side in meters. Cups and books would be drawn six times per lamp for a spot that the corners darken anyway.</summary>
    private const float Smallest = 0.3f;
    private static readonly StringName StillName = "still";
    private static readonly ConcurrentDictionary<ulong, bool> m_Moving = [];

    /// <summary>Glass, pictures on walls and everything that moves or shines. None of it holds back light.</summary>
    private static readonly HashSet<string> m_Open =
    [
        Foliage.Leaves, Foliage.Fronds, Foliage.Weeds, WaterSurface.Name, LandscapeSurface.Name, PaintedSurface.Name, WindowSurface.Name, CableSurface.Name,
        "decals", "markings", "scars", "pane", "lamp", "led", "monitor", "glow", "daylight", "wire",
    ];

    private static readonly StandardMaterial3D m_Material = new() { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, CullMode = BaseMaterial3D.CullModeEnum.Disabled };

    /// <summary>Runs in the background.</summary>
    public static List<ArrayMesh> Create(IEnumerable<(ImporterMesh Shape, Transform3D Place)> shapes, IReadOnlyList<MapLamp> lamps)
    {
        (Vector3 Center, float Range)[] lights = [.. lamps.Select(lamp => (new Vector3(lamp.Position[0], lamp.Position[1], lamp.Position[2]), lamp.Range + Spare))];
        Dictionary<Vector3I, Piece> pieces = [];
        foreach ((ImporterMesh shape, Transform3D place) in lights.Length == 0 ? [] : shapes)
        {
            for (int surface = 0; surface < shape.GetSurfaceCount(); surface++)
            {
                if (shape.GetSurfacePrimitiveType(surface) == Mesh.PrimitiveType.Triangles && !m_Open.Contains(shape.GetSurfaceMaterial(surface)?.ResourceName ?? ""))
                {
                    Add(shape.GetSurfaceArrays(surface), place, lights, pieces);
                }
            }
        }

        return [.. pieces.Values.Select(piece => piece.ToMesh())];
    }

    /// <summary>
    /// For all furniture and loose things, and for players who are disguised as such: nobody may tell them apart by a shadow.
    /// A plant keeps its shadow, but it does not move with the leaves. Very small things have none in the light of lamps.
    /// </summary>
    public static void Prepare(Node3D thing)
    {
        foreach (MeshInstance3D mesh in ModAssets.FindAll<MeshInstance3D>(thing).ToList())
        {
            Vector3 size = mesh.GetAabb().Size * mesh.Scale.Abs();
            if (Mathf.Max(size.X, Mathf.Max(size.Y, size.Z)) < Smallest)
            {
                mesh.Layers = WorldView.MovingLayer;
            }
            else
            {
                HoldStill(mesh);
            }
        }
    }

    /// <summary>Walls that can break are parts of their own in the model. A bush in front of them breaks with them.</summary>
    public static void PrepareWalls(Node3D model)
    {
        foreach (MeshInstance3D mesh in ModAssets.FindAll<MeshInstance3D>(model).Where(mesh => mesh.Layers == WorldView.WorldLayer).ToList())
        {
            HoldStill(mesh);
        }
    }

    private static void HoldStill(MeshInstance3D mesh)
    {
        int count = mesh.Mesh?.GetSurfaceCount() ?? 0;
        if (!Enumerable.Range(0, count).Any(index => IsMoving(mesh.GetActiveMaterial(index))))
        {
            return;
        }

        var copy = new MeshInstance3D { Mesh = mesh.Mesh };
        for (int i = 0; i < count; i++)
        {
            if (mesh.GetActiveMaterial(i) is Material material)
            {
                copy.SetSurfaceOverrideMaterial(i, IsMoving(material) ? StillOf((ShaderMaterial)material) : material);
            }
        }

        mesh.Layers = WorldView.MovingLayer;
        mesh.AddChild(OnlyForLamps(copy));
    }

    public static MeshInstance3D CreateNode(ArrayMesh piece) => OnlyForLamps(new MeshInstance3D { Mesh = piece, MaterialOverride = m_Material });

    private static MeshInstance3D OnlyForLamps(MeshInstance3D mesh)
    {
        mesh.Layers = WorldView.LampLayer;
        mesh.CastShadow = GeometryInstance3D.ShadowCastingSetting.ShadowsOnly;
        mesh.GIMode = GeometryInstance3D.GIModeEnum.Disabled;
        return mesh;
    }

    private static bool IsMoving(Material? material) => material is ShaderMaterial { Shader: Shader shader } && m_Moving.GetOrAdd(shader.GetInstanceId(), _ => IsMoving(shader.Code));

    /// <summary>Rain needs the time, too, but the walls below it stay where they are.</summary>
    private static bool IsMoving(string code) => code.Replace(Rain.Code, "", StringComparison.Ordinal).Contains("TIME", StringComparison.Ordinal);

    /// <summary>For <see cref="ShaderPrograms"/>. Plants, parasols, flags and fences with a tarp are the things that move in the wind and keep a shadow.</summary>
    public static IEnumerable<string> Programs => Foliage.Programs.Concat(ClothSurface.Programs).Concat(TarpSurface.Programs).Concat(FlagCloth.Programs).Where(IsMoving).Select(StillOf);

    private static string StillOf(string code) => code.Replace("TIME", "0.0", StringComparison.Ordinal).Replace(Wind.Blasts, "", StringComparison.Ordinal);

    private static Material StillOf(ShaderMaterial moving)
    {
        // Kept with the material itself, all copies of a plant share it.
        if (moving.HasMeta(StillName))
        {
            return (Material)moving.GetMeta(StillName).AsGodotObject();
        }

        var copy = (ShaderMaterial)moving.Duplicate();
        copy.Shader = ShaderPrograms.Get(StillOf(ShaderPrograms.CodeOf(moving.Shader)));
        moving.SetMeta(StillName, copy);
        return copy;
    }

    private static void Add(Godot.Collections.Array arrays, Transform3D place, (Vector3 Center, float Range)[] lights, Dictionary<Vector3I, Piece> pieces)
    {
        Vector3[] points = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        for (int i = 0; i < points.Length; i++)
        {
            points[i] = place * points[i];
        }

        int[] indices = arrays[(int)Mesh.ArrayType.Index].VariantType == Variant.Type.PackedInt32Array ? arrays[(int)Mesh.ArrayType.Index].AsInt32Array() : [.. Enumerable.Range(0, points.Length)];
        for (int i = 0; i + 2 < indices.Length; i += 3)
        {
            (Vector3 a, Vector3 b, Vector3 c) = (points[indices[i]], points[indices[i + 1]], points[indices[i + 2]]);
            (Vector3 min, Vector3 max) = (a.Min(b).Min(c), a.Max(b).Max(c));
            if (!IsLit(min, max, lights))
            {
                continue;
            }

            var cell = (Vector3I)((min + max) / 2 / PieceSize).Floor();
            if (!pieces.TryGetValue(cell, out Piece? piece))
            {
                pieces[cell] = piece = new Piece();
            }

            Split(a, b, c, piece);
        }
    }

    /// <summary>The shadows of lamps with an area are drawn through a kind of fisheye lens that only bends corners. Long edges would stay straight and the shadow would be wrong.</summary>
    private static void Split(Vector3 a, Vector3 b, Vector3 c, Piece piece)
    {
        (float ab, float bc, float ca) = (a.DistanceSquaredTo(b), b.DistanceSquaredTo(c), c.DistanceSquaredTo(a));
        float longest = Mathf.Max(ab, Mathf.Max(bc, ca));
        if (longest <= LongestEdge * LongestEdge)
        {
            piece.Add(a);
            piece.Add(b);
            piece.Add(c);
            return;
        }

        // Always the longest edge, so the neighbour on its other side is cut at the same place.
        (a, b, c) = longest == ab ? (a, b, c) : longest == bc ? (b, c, a) : (c, a, b);
        Vector3 middle = (a + b) / 2;
        Split(a, middle, c, piece);
        Split(middle, b, c, piece);
    }

    private static bool IsLit(Vector3 min, Vector3 max, (Vector3 Center, float Range)[] lights)
    {
        foreach ((Vector3 center, float range) in lights)
        {
            if (center.Clamp(min, max).DistanceSquaredTo(center) < range * range)
            {
                return true;
            }
        }

        return false;
    }

    private sealed class Piece
    {
        private readonly Dictionary<Vector3, int> m_Known = [];
        private readonly List<int> m_Indices = [];

        public void Add(Vector3 point)
        {
            if (!m_Known.TryGetValue(point, out int index))
            {
                m_Known[point] = index = m_Known.Count;
            }

            m_Indices.Add(index);
        }

        public ArrayMesh ToMesh()
        {
            var arrays = new Godot.Collections.Array();
            arrays.Resize((int)Mesh.ArrayType.Max);
            arrays[(int)Mesh.ArrayType.Vertex] = m_Known.OrderBy(entry => entry.Value).Select(entry => entry.Key).ToArray();
            arrays[(int)Mesh.ArrayType.Index] = m_Indices.ToArray();
            var mesh = new ArrayMesh();
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
            return mesh;
        }
    }
}
