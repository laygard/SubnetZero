using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using Godot;

namespace SubnetZero.Game;

/// <summary>
/// The models of the own arms end behind the elbow, which nobody sees while a weapon is held still. Blows and throws would show the open end,
/// so a plain sleeve in the same color goes on from there.
/// </summary>
public static class ArmSleeve
{
    private const float Length = 0.7f;
    private const float HiddenStart = 0.02f;
    private const float RingFromEnd = 0.05f;
    private const float DirectionFromEnd = 0.14f;
    private const float RingMeters = 0.015f;

    /// <summary>The same for every copy of a model. Forgotten together with the model.</summary>
    private static readonly ConditionalWeakTable<Mesh, ArmEnd> m_Known = [];

    public static void Extend(Node3D arm)
    {
        if (arm is not MeshInstance3D { Mesh: ArrayMesh mesh } shown)
        {
            return;
        }

        if (!m_Known.TryGetValue(mesh, out ArmEnd? end))
        {
            end = FindEnd(mesh);
            m_Known.Add(mesh, end);
        }

        if (end.Radius <= 0)
        {
            return;
        }

        // Skins and team colors replace the material of the arm, not the one in the mesh.
        Material? material = shown.GetActiveMaterial(end.Surface);
        if (material is StandardMaterial3D active)
        {
            var copy = (StandardMaterial3D)active.Duplicate();
            // One point of the picture for the whole sleeve.
            copy.Uv1Triplanar = false;
            copy.Uv1Scale = Vector3.Zero;
            copy.Uv1Offset = end.Picture;
            copy.NormalEnabled = false;
            copy.VertexColorUseAsAlbedo = false;
            material = copy;
        }

        shown.AddChild(new MeshInstance3D
        {
            Mesh = new CylinderMesh { TopRadius = end.Radius * 1.15f, BottomRadius = end.Radius, Height = Length, RadialSegments = 20, Rings = 1 },
            MaterialOverride = material,
            CastShadow = shown.CastShadow,
            Transform = end.Place,
        });
    }

    private static ArmEnd FindEnd(ArrayMesh mesh)
    {
        List<Vector3> corners = [];
        int surface = 0;
        float last = float.MinValue;
        for (int i = 0; i < mesh.GetSurfaceCount(); i++)
        {
            Vector3[] points = mesh.SurfaceGetArrays(i)[(int)Mesh.ArrayType.Vertex].AsVector3Array();
            corners.AddRange(points);
            float most = points.Length == 0 ? float.MinValue : points.Max(point => point.Z);
            if (most > last)
            {
                (last, surface) = (most, i);
            }
        }

        if (corners.Count == 0)
        {
            return ArmEnd.None;
        }

        // Along the lower arm, better with every round. The open end itself is ragged, so the place a little before it counts.
        Vector3 way = corners.MaxBy(point => point.LengthSquared()).Normalized();
        Vector3 center = Vector3.Zero;
        List<Vector3> ring = [];
        for (int round = 0; round < 4; round++)
        {
            float end = corners.Max(point => point.Dot(way));
            ring = Around(corners, way, end - RingFromEnd);
            List<Vector3> before = Around(corners, way, end - DirectionFromEnd);
            if (ring.Count < 3 || before.Count < 3)
            {
                return ArmEnd.None;
            }

            center = Middle(ring);
            way = (center - Middle(before)).Normalized();
        }

        float radius = ring.Average(point => (point - center - (way * (point - center).Dot(way))).Length()) * 1.04f;
        // A cylinder stands along Y.
        Vector3 side = way.Cross(Vector3.Up).Normalized();
        var turn = new Basis(side, way, side.Cross(way));
        return !turn.IsFinite() || radius < 0.01f ? ArmEnd.None : new ArmEnd(surface, new Transform3D(turn, center + (way * ((Length / 2) + HiddenStart))), radius, SleevePoint(mesh, surface));
    }

    private static List<Vector3> Around(List<Vector3> corners, Vector3 way, float place) =>
        corners.Where(point => Mathf.Abs(point.Dot(way) - place) < RingMeters).ToList();

    private static Vector3 Middle(List<Vector3> points)
    {
        Vector3 low = points.Aggregate((a, b) => a.Min(b));
        Vector3 high = points.Aggregate((a, b) => a.Max(b));
        return (low + high) / 2;
    }

    /// <summary>Where the picture shows the cloth close to the end.</summary>
    private static Vector3 SleevePoint(ArrayMesh mesh, int surface)
    {
        Godot.Collections.Array arrays = mesh.SurfaceGetArrays(surface);
        Vector3[] points = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        Variant places = arrays[(int)Mesh.ArrayType.TexUV];
        if (places.VariantType != Variant.Type.PackedVector2Array)
        {
            return Vector3.Zero;
        }

        Vector2[] picture = places.AsVector2Array();
        float near = points.Max(point => point.Z) - 0.03f;
        int best = Enumerable.Range(0, points.Length).MinBy(i => Mathf.Abs(points[i].Z - near));
        return new Vector3(picture[best].X, picture[best].Y, 0);
    }

    /// <param name="Surface">Number of the surface that reaches the end.</param>
    /// <param name="Place">Middle of the sleeve in the space of the arm.</param>
    /// <param name="Picture">Coordinates of the cloth in the picture of the surface.</param>
    private sealed record ArmEnd(int Surface, Transform3D Place, float Radius, Vector3 Picture)
    {
        public static ArmEnd None { get; } = new(0, Transform3D.Identity, 0, Vector3.Zero);
    }
}
