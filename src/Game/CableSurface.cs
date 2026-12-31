using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SubnetZero.Core;

namespace SubnetZero.Game;

/// <summary>
/// Cables and overhead lines. In a map model they belong to the metal of the walls. They get a surface of their own, so that
/// no wall has to ask whether it is moving.
/// </summary>
public static class CableSurface
{
    public const string Name = "cable";
    private const string Metal = "base:metal";
    private const int Points = (int)Mesh.ArrayType.Vertex, Normals = (int)Mesh.ArrayType.Normal, Colors = (int)Mesh.ArrayType.Color, Order = (int)Mesh.ArrayType.Index;

    private const string Code = """
        shader_type spatial;

        """ + Wind.Code + """

        // UV.x is how far it can swing, UV2 the side to which it swings.
        void vertex() {
            vec3 place = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
            vec3 side = vec3(UV2.x, 0.0, UV2.y);
            vec3 push = blast_wind(place);
            float swing = wind.z * (0.09 * dot(wind.xy, UV2) + 0.11 * sin(TIME * 1.7 + dot(place.xz, vec2(0.13, 0.21))));
            swing = clamp(swing + dot(push, side) * 1.2, -1.0, 1.0);
            VERTEX += to_model((side * swing + vec3(0.0, 0.4 * swing * swing + 0.3 * push.y, 0.0)) * UV.x, MODEL_MATRIX);
        }

        void fragment() {
            ALBEDO = COLOR.rgb;
            ROUGHNESS = 0.7;
            SPECULAR = 0.3;
        }
        """;

    /// <summary>For <see cref="ShaderPrograms"/>.</summary>
    public static IEnumerable<string> Programs => [Code];

    private static ShaderMaterial? m_Material;

    public static ShaderMaterial Material => m_Material ??= new ShaderMaterial { ResourceName = Name, Shader = ShaderPrograms.Get(Code) };

    /// <summary>Runs in the background. A line can go across several shapes of a map, so all of them are looked at together.</summary>
    /// <returns>New shapes for those with cables.</returns>
    public static Dictionary<ImporterMesh, ImporterMesh> Cut(IReadOnlyList<(ImporterMesh Shape, Transform3D Place)> shapes)
    {
        List<(ImporterMesh Shape, int Surface, Godot.Collections.Array Arrays, int Start, int First, int End)> metals = [];
        List<System.Numerics.Vector3> points = [];
        List<int> order = [];
        foreach ((ImporterMesh shape, Transform3D place) in shapes)
        {
            for (int i = 0; i < shape.GetSurfaceCount(); i++)
            {
                if (shape.GetSurfaceMaterial(i)?.ResourceName != Metal || shape.GetSurfacePrimitiveType(i) != Mesh.PrimitiveType.Triangles)
                {
                    continue;
                }

                Godot.Collections.Array arrays = shape.GetSurfaceArrays(i);
                if (arrays[Order].VariantType == Variant.Type.PackedInt32Array && arrays[Normals].VariantType == Variant.Type.PackedVector3Array && arrays[Colors].VariantType == Variant.Type.PackedColorArray)
                {
                    int start = points.Count, first = order.Count;
                    points.AddRange(arrays[Points].AsVector3Array().Select(point => WorldView.ToCore(place * point)));
                    order.AddRange(arrays[Order].AsInt32Array().Select(corner => corner + start));
                    metals.Add((shape, i, arrays, start, first, order.Count));
                }
            }
        }

        Dictionary<int, Vector2> ways = [];
        List<Cable> cables = CableFinder.Find([.. points], [.. order], out float[] sags);
        foreach (Cable cable in cables)
        {
            foreach (int triangle in cable.Triangles)
            {
                ways[triangle] = new Vector2(cable.Way.X, cable.Way.Z);
            }
        }

        Dictionary<ImporterMesh, ImporterMesh> result = [];
        foreach (var parts in metals.Where(metal => ways.Keys.Any(triangle => triangle >= metal.First && triangle < metal.End)).GroupBy(metal => metal.Shape))
        {
            var fresh = new ImporterMesh();
            List<Godot.Collections.Array> loose = [];
            for (int i = 0; i < parts.Key.GetSurfaceCount(); i++)
            {
                Godot.Collections.Array arrays = parts.Key.GetSurfaceArrays(i);
                if (parts.FirstOrDefault(part => part.Surface == i) is { Shape: not null } metal)
                {
                    // The array belongs to the model, and the uncut one is still asked for its surfaces.
                    arrays = arrays.Duplicate();
                    int[] all = arrays[Order].AsInt32Array();
                    List<int> stiff = [];
                    List<(int Corner, Vector2 Way)> swinging = [];
                    for (int k = 0; k + 2 < all.Length; k += 3)
                    {
                        if (ways.TryGetValue(metal.First + k, out Vector2 way))
                        {
                            swinging.AddRange([(all[k], way), (all[k + 1], way), (all[k + 2], way)]);
                        }
                        else
                        {
                            stiff.AddRange([all[k], all[k + 1], all[k + 2]]);
                        }
                    }

                    if (swinging.Count > 0)
                    {
                        loose.Add(Cables(arrays, swinging, corner => sags[metal.Start + corner]));
                    }

                    if (stiff.Count == 0)
                    {
                        continue;
                    }

                    arrays[Order] = stiff.ToArray();
                }

                fresh.AddSurface(parts.Key.GetSurfacePrimitiveType(i), arrays, null, null, parts.Key.GetSurfaceMaterial(i), parts.Key.GetSurfaceName(i), parts.Key.GetSurfaceFormat(i));
            }

            foreach (Godot.Collections.Array arrays in loose)
            {
                fresh.AddSurface(Mesh.PrimitiveType.Triangles, arrays, null, null, new StandardMaterial3D { ResourceName = Name }, Name);
            }

            result[parts.Key] = fresh;
        }

        return result;
    }

    /// <summary>Long loops swing less than short ones for their size, otherwise they would go through the wall beside them.</summary>
    private static float ReachOf(float sag) => sag / (1 + (sag * 0.8f));

    private static Godot.Collections.Array Cables(Godot.Collections.Array from, List<(int Corner, Vector2 Way)> corners, Func<int, float> sagOf)
    {
        Vector3[] points = from[Points].AsVector3Array(), normals = from[Normals].AsVector3Array();
        Color[] colors = from[Colors].AsColorArray();
        (int Corner, Vector2 Way)[] used = [.. corners.DistinctBy(corner => corner.Corner)];
        Dictionary<int, int> places = used.Select((corner, place) => (corner.Corner, place)).ToDictionary();
        var result = new Godot.Collections.Array();
        result.Resize((int)Mesh.ArrayType.Max);
        result[Points] = Array.ConvertAll(used, corner => points[corner.Corner]);
        result[Normals] = Array.ConvertAll(used, corner => normals[corner.Corner]);
        result[Colors] = Array.ConvertAll(used, corner => colors[corner.Corner]);
        result[(int)Mesh.ArrayType.TexUV] = Array.ConvertAll(used, corner => new Vector2(ReachOf(sagOf(corner.Corner)), 0));
        result[(int)Mesh.ArrayType.TexUV2] = Array.ConvertAll(used, corner => corner.Way);
        result[Order] = corners.Select(corner => places[corner.Corner]).ToArray();
        return result;
    }
}
