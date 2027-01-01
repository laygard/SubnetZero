using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using Godot;

namespace SubnetZero.Game;

/// <summary>
/// The models of the own arms end with a ragged edge around the elbow. This cuts them off straight before it and lets the same sleeve go on up to the
/// shoulder: the cloth of the forearm is mirrored at the cut, so folds, seams and picture run on without a gap, and one more bone bends the elbow.
/// </summary>
public sealed class ArmMesh
{
    private const int Corners = 3, Influences = 4;

    /// <summary>The cuff belongs only to the hand and is not repeated.</summary>
    private const float Cuff = 0.065f;
    private const float LeastSleeve = 0.05f;

    /// <summary>Distance of the cut from the highest gap of the ragged edge.</summary>
    private const float Safe = 0.006f;

    /// <summary>The bend of the elbow is spread this far to both sides.</summary>
    private const float Softness = 0.055f;
    private const float RingStep = 0.02f;
    private const float RingMeters = 0.018f;
    private const int Sectors = 12;

    /// <summary>
    /// How thick a sleeve is at most, along the way from the wrist: the jackets of the figures are wide, and so close to the eyes they would look like
    /// sausages.
    /// </summary>
    private static readonly (float Along, float Radius)[] m_Slim = [(0, 0.03f), (0.03f, 0.0315f), (0.06f, 0.034f), (0.1f, 0.0385f), (0.15f, 0.043f), (0.2f, 0.0465f), (0.27f, 0.0495f), (0.33f, 0.0505f)];

    /// <summary>What is left of the height of a fold in a sleeve that got thinner. The light still shows all of it.</summary>
    private const float Folds = 0.55f;

    /// <summary>A glove ends this far inside of the sleeve, so that it never comes through the cloth.</summary>
    private const float Inside = 0.03f;

    /// <summary>Bare arms have no triangles that are turned to the inside, or only a few by mistake.</summary>
    private const int LeastHem = 40;

    /// <summary>What is left of the thickness of a bare arm below the end of a glove.</summary>
    private const float Tucked = 0.88f;

    /// <summary>The end of a sleeve is rolled in. Along the arm and to the inside in meters, and how much this part looks to the outside and to the hand.</summary>
    private static readonly (float Along, float In, float Out, float Ahead)[] m_Roll = [(0, 0, 1, 0), (-0.0014f, 0.0006f, 0.7f, 0.7f), (-0.002f, 0.002f, 0, 1), (-0.0012f, 0.0034f, -0.7f, 0.7f), (0.008f, 0.0065f, -1, 0)];

    /// <summary>The same for every copy of a model. Forgotten together with the model.</summary>
    private static readonly ConditionalWeakTable<Mesh, ArmMesh> m_Known = [];

    private readonly Vector3 m_Wrist;
    private readonly Vector3 m_Way;
    private readonly Vector3 m_Side;
    private readonly Vector3 m_Up;
    private readonly float m_Elbow;
    private readonly float m_Length;

    private ArmMesh(ArrayMesh mesh, Vector3 wrist, Vector3 elbow, float length, int bone)
    {
        m_Wrist = wrist;
        m_Way = (elbow - wrist).Normalized();
        m_Side = m_Way.Cross(Mathf.Abs(m_Way.Y) < 0.9f ? Vector3.Up : Vector3.Right).Normalized();
        m_Up = m_Side.Cross(m_Way);
        m_Elbow = (elbow - wrist).Length();
        m_Length = length;
        Mesh = Build(mesh, bone);
    }

    /// <summary>Null if there is no closed sleeve at the elbow.</summary>
    private ArrayMesh? Mesh { get; }

    /// <summary>Gives an arm its upper half. Returns the new bone, which lies in the elbow with Y towards the shoulder, or -1 if the model does not fit.</summary>
    /// <param name="wrist">Both in the rest pose.</param>
    /// <param name="length">Of the upper arm.</param>
    public static int Complete(Skeleton3D skeleton, MeshInstance3D skin, Vector3 wrist, Vector3 elbow, float length, string name)
    {
        if (skin.Mesh is not ArrayMesh mesh || skin.Skin is not Skin binds)
        {
            return -1;
        }

        if (!m_Known.TryGetValue(mesh, out ArmMesh? arm))
        {
            arm = new ArmMesh(mesh, wrist, elbow, length, binds.GetBindCount());
            m_Known.Add(mesh, arm);
        }

        if (arm.Mesh is null)
        {
            return -1;
        }

        int bone = skeleton.AddBone(name);
        var rest = new Transform3D(new Basis(arm.m_Side, arm.m_Way, arm.m_Side.Cross(arm.m_Way)), elbow);
        skeleton.SetBoneRest(bone, rest);
        var more = (Skin)binds.Duplicate();
        more.AddNamedBind(name, rest.AffineInverse());
        skin.Skin = more;
        // Skins and team colors belong to the copy and not to the model.
        Material?[] materials = [.. Enumerable.Range(0, mesh.GetSurfaceCount()).Select(skin.GetSurfaceOverrideMaterial)];
        skin.Mesh = arm.Mesh;
        for (int i = 0; i < materials.Length; i++)
        {
            skin.SetSurfaceOverrideMaterial(i, materials[i]);
        }

        return bone;
    }

    // ---------- Building ----------

    private ArrayMesh? Build(ArrayMesh mesh, int bone)
    {
        List<Point>[] surfaces = [.. Enumerable.Range(0, mesh.GetSurfaceCount()).Select(i => Read(mesh.SurfaceGetArrays(i)))];
        // The sleeve is what reaches furthest up.
        int sleeve = Enumerable.Range(0, surfaces.Length).Where(i => surfaces[i].Count > 0).OrderByDescending(i => surfaces[i].Max(Along)).FirstOrDefault(-1);
        if (sleeve < 0)
        {
            return null;
        }

        // A wide sleeve gets a new end. The one of the model is ragged and turned in so closely that it comes through the cloth.
        List<Point> outer = WithoutHem(surfaces[sleeve]), slim, roll = [];
        if (surfaces[sleeve].Count - outer.Count > LeastHem * Corners)
        {
            slim = Slimmed(outer);
            float front = FrontOf(slim) + 0.002f;
            slim = Clip(slim, front, below: false);
            roll = Rolled(slim, front);
        }
        else
        {
            slim = Slimmed(surfaces[sleeve]);
            int glove = Enumerable.Range(0, surfaces.Length).FirstOrDefault(i => surfaces[i].Count > 0 && mesh.SurfaceGetMaterial(i)?.ResourceName == "glove", -1);
            slim = glove < 0 ? slim : TuckedIn(slim, surfaces[glove].Max(Along));
        }

        surfaces[sleeve] = slim;
        List<Point> cloth = slim;
        float cut = EdgeOf(cloth) - Safe, start = cloth.Min(Along) + Cuff;
        if (cut - start < LeastSleeve || cut < m_Elbow * 0.6f)
        {
            return null;
        }

        cut = Mathf.Min(cut, m_Elbow);
        var rings = new Rings(this, cloth, start, cut);
        List<Point> piece = Clip(Clip(cloth, cut, below: true), start, below: false);
        float whole = m_Elbow + m_Length - cut;
        int pieces = Math.Max(1, Mathf.RoundToInt(whole / (cut - start)));
        float stretch = whole / (pieces * (cut - start));
        var result = new ArrayMesh();
        for (int i = 0; i < surfaces.Length; i++)
        {
            List<Point> points = surfaces[i];
            if (i != sleeve && points.Count > 0)
            {
                float hidden = cloth.Min(Along) + Inside;
                points = points.Min(Along) < hidden - 0.05f && points.Max(Along) > hidden ? Clip(points, hidden, below: true) : points;
            }

            if (points.Count > 0 && points.Max(Along) > cut)
            {
                points = Clip(points, cut, below: true);
            }

            if (i == sleeve)
            {
                // Without this the mirrored cloth would have an edge in its light.
                points = [.. points.Select(point => point with { Normal = Flattened(point.Normal, Along(point) - cut) })];
                for (int number = 0; number < pieces; number++)
                {
                    points.AddRange(Continue(piece, rings, start, cut, number, pieces, stretch));
                }

                points = [.. points.Select(point => Weighted(point, bone)), .. roll];
            }

            if (points.Count == 0)
            {
                // Every surface keeps its number, the materials follow it.
                points = [.. Enumerable.Repeat(surfaces[i].FirstOrDefault() ?? Point.Empty, Corners)];
            }

            Godot.Collections.Array arrays = Write(points);
            Mesh.ArrayFormat more = FigureSurface.Remember(arrays);
            result.AddSurfaceFromArrays(Godot.Mesh.PrimitiveType.Triangles, arrays, flags: more);
            result.SurfaceSetMaterial(i, mesh.SurfaceGetMaterial(i));
            result.SurfaceSetName(i, mesh.SurfaceGetName(i));
        }

        return result;
    }

    private List<Point> Slimmed(List<Point> cloth)
    {
        float low = cloth.Min(Along), high = cloth.Max(Along);
        int count = Mathf.CeilToInt((high - low) / RingStep) + 1;
        var rings = new (Vector2 Middle, float Radius, float Share)[count];
        for (int i = 0; i < count; i++)
        {
            float along = low + (i * RingStep);
            Vector2[] ring = [.. cloth.Where(point => Mathf.Abs(Along(point) - along) < RingMeters).Select(point => Flat(point.Place))];
            Vector2 middle = Middle(ring);
            float radius = ring.GroupBy(point => Mathf.FloorToInt((point - middle).Angle() / Mathf.Tau * Sectors)).Select(sector => sector.Max(point => (point - middle).Length())).DefaultIfEmpty(0).Average();
            int next = Math.Clamp(Array.FindIndex(m_Slim, entry => entry.Along > along), 1, m_Slim.Length - 1);
            float most = Mathf.Lerp(m_Slim[next - 1].Radius, m_Slim[next].Radius, Mathf.Clamp((along - m_Slim[next - 1].Along) / (m_Slim[next].Along - m_Slim[next - 1].Along), 0, 1));
            rings[i] = (middle, radius, radius <= most ? 1 : most / radius);
        }

        // An arm in its own skin is never too thick.
        return rings.All(ring => ring.Share > 0.97f) ? cloth : [.. cloth.Select(point =>
        {
            float place = Mathf.Clamp((Along(point) - low) / RingStep, 0, count - 1);
            int i = Math.Min((int)place, count - 1), k = Math.Min(i + 1, count - 1);
            Vector2 middle = rings[i].Middle.Lerp(rings[k].Middle, place - i), flat = Flat(point.Place);
            float share = Mathf.Lerp(rings[i].Share, rings[k].Share, place - i), radius = Mathf.Lerp(rings[i].Radius, rings[k].Radius, place - i), far = (flat - middle).Length();
            far = Mathf.Lerp(far, radius + ((far - radius) * Folds), Mathf.Clamp((1 - share) * 10, 0, 1));
            // The cloth lies all around the bone, so that the sleeve is as straight as the arm.
            Vector2 moved = (flat - middle).Normalized() * share * far;
            return point with { Place = point.Place + (m_Side * (moved.X - flat.X)) + (m_Up * (moved.Y - flat.Y)) };
        })];
    }

    /// <summary>Leaves out the cloth at the wrist that is turned to the inside.</summary>
    private List<Point> WithoutHem(List<Point> cloth)
    {
        float end = cloth.Min(Along) + Inside;
        Vector2 middle = Middle(cloth.Where(point => Along(point) < end).Select(point => Flat(point.Place)));
        List<Point> result = [];
        for (int i = 0; i < cloth.Count; i += Corners)
        {
            Point[] corners = [cloth[i], cloth[i + 1], cloth[i + 2]];
            float outside = corners.Sum(point => (Flat(point.Place) - middle).Normalized().Dot(new Vector2(point.Normal.Dot(m_Side), point.Normal.Dot(m_Up))));
            if (outside > 0 || corners.Average(Along) > end)
            {
                result.AddRange(corners);
            }
        }

        return result;
    }

    /// <summary>A bare arm goes into the glove that ends there, instead of coming through it.</summary>
    private List<Point> TuckedIn(List<Point> skin, float end)
    {
        Vector2 middle = Middle(skin.Where(point => Mathf.Abs(Along(point) - end) < RingMeters).Select(point => Flat(point.Place)));
        return [.. skin.Select(point =>
        {
            Vector2 flat = Flat(point.Place), moved = (flat - middle) * (Mathf.Lerp(Tucked, 1, Mathf.SmoothStep(end - 0.002f, end + 0.02f, Along(point))) - 1);
            return point with { Place = point.Place + (m_Side * moved.X) + (m_Up * moved.Y) };
        })];
    }

    /// <summary>The smooth end of a sleeve that is cut off straight at the wrist.</summary>
    private List<Point> Rolled(List<Point> cloth, float plane)
    {
        bool AtEnd(Point point) => Mathf.Abs(Along(point) - plane) < 0.00002f;
        Vector2 middle = Middle(cloth.Where(AtEnd).Select(point => Flat(point.Place)));
        Point At(Point point, int step)
        {
            (float along, float inside, float outside, float ahead) = m_Roll[step];
            Vector2 way = (Flat(point.Place) - middle).Normalized();
            Vector3 radial = (m_Side * way.X) + (m_Up * way.Y);
            return point with { Place = point.Place + (m_Way * along) - (radial * inside), Normal = step == 0 ? point.Normal : ((radial * outside) - (m_Way * ahead)).Normalized() };
        }

        List<Point> result = [];
        for (int i = 0; i < cloth.Count; i++)
        {
            Point a = cloth[i], b = cloth[i - (i % Corners) + ((i + 1) % Corners)];
            if (!AtEnd(a) || !AtEnd(b) || a.Place.IsEqualApprox(b.Place))
            {
                continue;
            }

            for (int step = 1; step < m_Roll.Length; step++)
            {
                Point c = At(a, step - 1), d = At(b, step - 1), e = At(a, step), f = At(b, step);
                result.AddRange([d, c, e, d, e, f]);
            }
        }

        return result;
    }

    private float Along(Point point) => (point.Place - m_Wrist).Dot(m_Way);

    /// <summary>One more piece of the sleeve, every second one the other way round.</summary>
    private IEnumerable<Point> Continue(List<Point> piece, Rings rings, float start, float cut, int number, int pieces, float stretch)
    {
        float size = cut - start;
        bool mirrored = number % 2 == 0;
        for (int i = 0; i < piece.Count; i++)
        {
            // Mirrored triangles are wound the other way.
            int corner = i % Corners;
            Point point = piece[mirrored ? i - corner + (Corners - 1 - corner) : i];
            float from = Along(point);
            float far = (number * size) + (mirrored ? cut - from : from - start);
            float share = far / (size * pieces);
            Vector2 flat = rings.Fit(Flat(point.Place), from, share);
            float along = m_Elbow + m_Length - ((1 - share) * size * pieces * stretch);
            Vector3 place = m_Wrist + (m_Way * along) + (m_Side * flat.X) + (m_Up * flat.Y);
            Vector3 normal = Flattened(point.Normal, Mathf.Min(from - start, cut - from));
            Vector4 tangent = point.Tangent;
            if (mirrored)
            {
                normal -= m_Way * (2 * normal.Dot(m_Way));
                var line = new Vector3(tangent.X, tangent.Y, tangent.Z);
                line -= m_Way * (2 * line.Dot(m_Way));
                tangent = new Vector4(line.X, line.Y, line.Z, -tangent.W);
            }

            yield return point with { Place = place, Normal = normal, Tangent = tangent };
        }
    }

    private Vector2 Flat(Vector3 place) => new((place - m_Wrist).Dot(m_Side), (place - m_Wrist).Dot(m_Up));

    /// <summary>Close to a mirror the cloth looks straight to the side.</summary>
    private Vector3 Flattened(Vector3 normal, float distance)
    {
        float share = 1 - Mathf.SmoothStep(0, 0.025f, Mathf.Abs(distance));
        Vector3 flat = normal - (m_Way * (normal.Dot(m_Way) * share));
        return flat.LengthSquared() < 0.01f ? normal : flat.Normalized();
    }

    /// <summary>Around the elbow the cloth follows both halves of the arm.</summary>
    private Point Weighted(Point point, int bone)
    {
        float share = Mathf.SmoothStep(-Softness, Softness, Along(point) - m_Elbow);
        if (share <= 0)
        {
            return point;
        }

        int[] bones = [.. point.Bones];
        float[] weights = [.. point.Weights];
        int least = Array.IndexOf(weights, weights.Min());
        weights[least] = 0;
        float sum = Mathf.Max(0.0001f, weights.Sum());
        for (int i = 0; i < weights.Length; i++)
        {
            weights[i] *= (1 - share) / sum;
        }

        (bones[least], weights[least]) = (bone, share);
        return point with { Bones = bones, Weights = weights };
    }

    /// <summary>Up to where the sleeve is closed all around.</summary>
    private float EdgeOf(List<Point> points) => EdgeOf(points, 1);

    /// <summary>From where on the sleeve is closed all around.</summary>
    private float FrontOf(List<Point> points)
    {
        float low = points.Min(Along);
        return Mathf.Min(low + (Inside / 2), -EdgeOf([.. points.Where(point => Along(point) < low + (Inside * 2))], -1));
    }

    /// <param name="end">1 for the end at the elbow, -1 for the one at the wrist.</param>
    private float EdgeOf(List<Point> points, int end)
    {
        float[] ends = [.. Enumerable.Repeat(float.MinValue, Sectors * 2)];
        Vector2 middle = Middle(points.Where(point => end < 0 || Mathf.Abs(Along(point) - (m_Elbow * 0.75f)) < RingMeters).Select(point => Flat(point.Place)));
        foreach (Point point in points)
        {
            int sector = Mathf.PosMod(Mathf.FloorToInt((Flat(point.Place) - middle).Angle() / Mathf.Tau * ends.Length), ends.Length);
            ends[sector] = Mathf.Max(ends[sector], Along(point) * end);
        }

        return ends.Min();
    }

    private static Vector2 Middle(IEnumerable<Vector2> points)
    {
        Vector2 low = Vector2.Inf, high = -Vector2.Inf;
        foreach (Vector2 point in points)
        {
            (low, high) = (low.Min(point), high.Max(point));
        }

        return low.IsFinite() ? (low + high) / 2 : Vector2.Zero;
    }

    /// <summary>Cuts triangles at a plane across the arm.</summary>
    private List<Point> Clip(List<Point> points, float plane, bool below)
    {
        List<Point> result = [];
        List<Point> kept = [];
        for (int i = 0; i < points.Count; i += Corners)
        {
            kept.Clear();
            for (int k = 0; k < Corners; k++)
            {
                Point a = points[i + k], b = points[i + ((k + 1) % Corners)];
                float before = below ? plane - Along(a) : Along(a) - plane, after = below ? plane - Along(b) : Along(b) - plane;
                if (before >= 0)
                {
                    kept.Add(a);
                }

                if (before >= 0 != after >= 0)
                {
                    kept.Add(Point.Between(a, b, before / (before - after)));
                }
            }

            for (int k = 2; k < kept.Count; k++)
            {
                result.AddRange([kept[0], kept[k - 1], kept[k]]);
            }
        }

        return result;
    }

    // ---------- Arrays ----------

    /// <summary>All corners of all triangles, or nothing if something is missing that every arm should have.</summary>
    private static List<Point> Read(Godot.Collections.Array arrays)
    {
        Vector3[] places = arrays[(int)Godot.Mesh.ArrayType.Vertex].AsVector3Array();
        Vector3[] normals = arrays[(int)Godot.Mesh.ArrayType.Normal].AsVector3Array();
        float[] tangents = arrays[(int)Godot.Mesh.ArrayType.Tangent].AsFloat32Array();
        Vector2[] pictures = arrays[(int)Godot.Mesh.ArrayType.TexUV].AsVector2Array();
        int[] bones = arrays[(int)Godot.Mesh.ArrayType.Bones].AsInt32Array();
        float[] weights = arrays[(int)Godot.Mesh.ArrayType.Weights].AsFloat32Array();
        int[] order = arrays[(int)Godot.Mesh.ArrayType.Index].AsInt32Array();
        if (normals.Length != places.Length || bones.Length != places.Length * Influences || weights.Length != bones.Length)
        {
            return [];
        }

        Point[] all = [.. places.Select((place, i) => new Point(
            place, normals[i], tangents.Length == places.Length * 4 ? new Vector4(tangents[i * 4], tangents[(i * 4) + 1], tangents[(i * 4) + 2], tangents[(i * 4) + 3]) : new Vector4(1, 0, 0, 1),
            pictures.Length == places.Length ? pictures[i] : Vector2.Zero, bones[(i * Influences)..((i + 1) * Influences)], weights[(i * Influences)..((i + 1) * Influences)]))];
        return order.Length > 0 ? [.. order.Select(i => all[i])] : [.. all];
    }

    private static Godot.Collections.Array Write(List<Point> corners)
    {
        // Corners of neighbors are the same objects or at least equal, so most of them are needed only once.
        var numbers = new Dictionary<(Vector3, Vector3, Vector2, float), int>();
        List<Point> points = [];
        var order = new int[corners.Count];
        for (int i = 0; i < corners.Count; i++)
        {
            Point corner = corners[i];
            var key = (corner.Place, corner.Normal, corner.Picture, corner.Tangent.W);
            if (!numbers.TryGetValue(key, out int number))
            {
                numbers[key] = number = points.Count;
                points.Add(corner);
            }

            order[i] = number;
        }

        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Godot.Mesh.ArrayType.Max);
        arrays[(int)Godot.Mesh.ArrayType.Vertex] = points.Select(point => point.Place).ToArray();
        arrays[(int)Godot.Mesh.ArrayType.Normal] = points.Select(point => point.Normal).ToArray();
        arrays[(int)Godot.Mesh.ArrayType.Tangent] = points.SelectMany(point => new[] { point.Tangent.X, point.Tangent.Y, point.Tangent.Z, point.Tangent.W }).ToArray();
        arrays[(int)Godot.Mesh.ArrayType.TexUV] = points.Select(point => point.Picture).ToArray();
        arrays[(int)Godot.Mesh.ArrayType.Bones] = points.SelectMany(point => point.Bones).ToArray();
        arrays[(int)Godot.Mesh.ArrayType.Weights] = points.SelectMany(point => point.Weights).ToArray();
        arrays[(int)Godot.Mesh.ArrayType.Index] = order;
        return arrays;
    }

    private sealed record Point(Vector3 Place, Vector3 Normal, Vector4 Tangent, Vector2 Picture, int[] Bones, float[] Weights)
    {
        public static Point Empty { get; } = new(Vector3.Zero, Vector3.Up, new Vector4(1, 0, 0, 1), Vector2.Zero, new int[Influences], [1, 0, 0, 0]);

        /// <summary>The bones come from the nearer one.</summary>
        public static Point Between(Point a, Point b, float share)
        {
            Point near = share < 0.5f ? a : b;
            return near with
            {
                Place = a.Place.Lerp(b.Place, share), Normal = a.Normal.Lerp(b.Normal, share).Normalized(), Picture = a.Picture.Lerp(b.Picture, share),
            };
        }
    }

    /// <summary>Middle and thickness of the sleeve along the forearm. The upper arm does not get thinner towards its other end.</summary>
    private sealed class Rings
    {
        private readonly float m_Start;
        private readonly (Vector2 Middle, float Radius)[] m_All;
        private readonly (Vector2 Middle, float Radius) m_Last;

        public Rings(ArmMesh arm, List<Point> cloth, float start, float cut)
        {
            m_Start = start;
            m_All = [.. Enumerable.Range(0, Mathf.CeilToInt((cut - start) / RingStep) + 1).Select(i =>
            {
                float along = Mathf.Min(start + (i * RingStep), cut);
                Vector2[] ring = [.. cloth.Where(point => Mathf.Abs(arm.Along(point) - along) < RingMeters).Select(point => arm.Flat(point.Place))];
                Vector2 middle = Middle(ring);
                return (middle, ring.Length == 0 ? 0.05f : Mathf.Max(0.01f, ring.Average(point => (point - middle).Length())));
            })];
            m_Last = At(cut);
        }

        /// <param name="share">Of the way from the cut to the shoulder.</param>
        public Vector2 Fit(Vector2 flat, float from, float share)
        {
            (Vector2 middle, float radius) = At(from);
            // The cloth begins exactly where the other one ends, and hangs around the bone at the shoulder.
            return (m_Last.Middle * (1 - Mathf.SmoothStep(0, 1, share))) + ((flat - middle) * (m_Last.Radius / radius));
        }

        private (Vector2 Middle, float Radius) At(float along)
        {
            float place = Mathf.Clamp((along - m_Start) / RingStep, 0, m_All.Length - 1);
            int i = Math.Min((int)place, Math.Max(0, m_All.Length - 2));
            (Vector2 Middle, float Radius) a = m_All[i], b = m_All[Math.Min(i + 1, m_All.Length - 1)];
            return (a.Middle.Lerp(b.Middle, place - i), Mathf.Lerp(a.Radius, b.Radius, place - i));
        }
    }
}
