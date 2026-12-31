using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace SubnetZero.Game;

/// <summary>
/// Finds the boards, legs and bars a model is made of and writes into its corners in which direction their grain runs, so that
/// <see cref="DamagedSurface"/> can split each of them lengthwise. CUSTOM0 is the direction and a number of its own for each board,
/// CUSTOM1 is where its middle lies along this direction and half of its length, or 0 if it is no board.
/// </summary>
public static class BoardGrain
{
    /// <summary>So many times longer than wide is a board.</summary>
    private const float Longer = 2;

    /// <summary>What is flatter than this has its grain along the longer side.</summary>
    private const float FlatShare = 0.2f;

    /// <summary>Share of all boards whose picture has to run the same way before it says something about the rest.</summary>
    private const float SureShare = 0.75f;

    private sealed class Board
    {
        public readonly List<int> Corners = [];
        public Vector3 Way;
        public float Middle, Half;
    }

    public static ImporterMesh Add(ImporterMesh shape)
    {
        var result = new ImporterMesh { ResourceName = shape.ResourceName };
        for (int i = 0; i < shape.GetSurfaceCount(); i++)
        {
            Godot.Collections.Array arrays = shape.GetSurfaceArrays(i);
            long format = (long)shape.GetSurfaceFormat(i);
            if (shape.GetSurfacePrimitiveType(i) == Mesh.PrimitiveType.Triangles && Describe(arrays) is (float[] grain, float[] length))
            {
                // Without a copy the shape it came from would change as well.
                arrays = arrays.Duplicate();
                arrays[(int)Mesh.ArrayType.Custom0] = grain;
                arrays[(int)Mesh.ArrayType.Custom1] = length;
                format |= (long)Mesh.ArrayFormat.FormatCustom0 | (long)Mesh.ArrayFormat.FormatCustom1
                    | ((long)Mesh.ArrayCustomFormat.RgbaFloat << (int)Mesh.ArrayFormat.FormatCustom0Shift) | ((long)Mesh.ArrayCustomFormat.RgFloat << (int)Mesh.ArrayFormat.FormatCustom1Shift);
            }

            result.AddSurface(shape.GetSurfacePrimitiveType(i), arrays, null, null, shape.GetSurfaceMaterial(i), shape.GetSurfaceName(i), (ulong)format);
        }

        return result;
    }

    private static (float[] Grain, float[] Length)? Describe(Godot.Collections.Array arrays)
    {
        Vector3[] places = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        if (arrays[(int)Mesh.ArrayType.Index].VariantType != Variant.Type.PackedInt32Array)
        {
            return null;
        }

        int[] order = arrays[(int)Mesh.ArrayType.Index].AsInt32Array();
        Vector2[] pictures = arrays[(int)Mesh.ArrayType.TexUV].VariantType == Variant.Type.PackedVector2Array ? arrays[(int)Mesh.ArrayType.TexUV].AsVector2Array() : [];
        List<Board> boards = Separate(places, order, out Board[] owners);
        boards.ForEach(board => Measure(board, places));

        // Whether the grain runs along the picture or across it. The boards tell, and all the rest follows them.
        float along = 0, across = 0;
        var pictured = new (Vector3 Along, Vector3 Across)[pictures.Length > 0 ? order.Length / 3 : 0];
        for (int i = 0; i < pictured.Length; i++)
        {
            int one = order[i * 3], two = order[(i * 3) + 1], three = order[(i * 3) + 2];
            Vector3 first = places[two] - places[one], second = places[three] - places[one];
            Vector2 right = pictures[two] - pictures[one], down = pictures[three] - pictures[one];
            float turned = (right.X * down.Y) - (down.X * right.Y);
            if (MathF.Abs(turned) < 1e-9f)
            {
                continue;
            }

            pictured[i] = ((((first * down.Y) - (second * right.Y)) / turned).Normalized(), (((second * right.X) - (first * down.X)) / turned).Normalized());
            if (owners[one].Half > 0)
            {
                float area = first.Cross(second).Length();
                along += area * MathF.Abs(pictured[i].Along.Dot(owners[one].Way));
                across += area * MathF.Abs(pictured[i].Across.Dot(owners[one].Way));
            }
        }

        bool sure = MathF.Max(along, across) > SureShare * (along + across) && along + across > 0;
        float[] grain = new float[places.Length * 4], length = new float[places.Length * 2];
        for (int i = 0; i < boards.Count; i++)
        {
            foreach (int corner in boards[i].Corners)
            {
                Write(corner, boards[i].Way);
                grain[(corner * 4) + 3] = (i * 0.618034f % 1) + 0.01f;
                (length[corner * 2], length[(corner * 2) + 1]) = (boards[i].Middle, boards[i].Half);
            }
        }

        for (int i = 0; sure && i < order.Length; i++)
        {
            if (owners[order[i]].Half <= 0)
            {
                Write(order[i], along > across ? pictured[i / 3].Along : pictured[i / 3].Across);
            }
        }

        return (grain, length);

        void Write(int corner, Vector3 way) => (grain[corner * 4], grain[(corner * 4) + 1], grain[(corner * 4) + 2]) = (way.X, way.Y, way.Z);
    }

    /// <summary>Corners at the same place belong to the same part, whatever their pictures are.</summary>
    private static List<Board> Separate(Vector3[] places, int[] order, out Board[] owners)
    {
        int[] parents = [.. Enumerable.Range(0, places.Length)];
        Dictionary<Vector3I, int> known = [];
        for (int i = 0; i < places.Length; i++)
        {
            var key = (Vector3I)(places[i] * 1000).Round();
            if (!known.TryAdd(key, i))
            {
                parents[i] = known[key];
            }
        }

        for (int i = 0; i + 2 < order.Length; i += 3)
        {
            parents[Root(order[i + 1])] = Root(order[i]);
            parents[Root(order[i + 2])] = Root(order[i]);
        }

        Dictionary<int, Board> boards = [];
        owners = new Board[places.Length];
        for (int i = 0; i < places.Length; i++)
        {
            int root = Root(i);
            if (!boards.TryGetValue(root, out Board? board))
            {
                boards[root] = board = new Board();
            }

            board.Corners.Add(i);
            owners[i] = board;
        }

        return [.. boards.Values];

        int Root(int index)
        {
            while (parents[index] != index)
            {
                index = parents[index] = parents[parents[index]];
            }

            return index;
        }
    }

    private static void Measure(Board board, Vector3[] places)
    {
        Vector3 low = Vector3.Inf, high = -Vector3.Inf, middle = Vector3.Zero;
        foreach (int corner in board.Corners)
        {
            (low, high) = (low.Min(places[corner]), high.Max(places[corner]));
            middle += places[corner];
        }

        middle /= board.Corners.Count;
        Vector3 straight = Vector3.Zero;
        straight[(int)(high - low).MaxAxisIndex()] = 1;

        // The direction in which it reaches farthest, also for a leg that leans
        Vector3 way = straight;
        for (int round = 0; round < 8; round++)
        {
            Vector3 sum = Vector3.Zero;
            foreach (int corner in board.Corners)
            {
                Vector3 here = places[corner] - middle;
                sum += here * here.Dot(way);
            }

            if (sum.LengthSquared() < 1e-14f)
            {
                return;
            }

            way = sum.Normalized();
        }

        way = MathF.Abs(way.Dot(straight)) > 0.97f ? straight : way;
        (float from, float to, float wide) = (float.MaxValue, float.MinValue, 0);
        foreach (int corner in board.Corners)
        {
            float along = places[corner].Dot(way);
            (from, to) = (MathF.Min(from, along), MathF.Max(to, along));
            Vector3 here = places[corner] - middle;
            wide = MathF.Max(wide, 2 * (here - (way * here.Dot(way))).Length());
        }

        if (to - from > wide * Longer)
        {
            (board.Way, board.Middle, board.Half) = (way, (from + to) / 2, (to - from) / 2);
        }
        else if (MathF.Min(high.X - low.X, MathF.Min(high.Y - low.Y, high.Z - low.Z)) < FlatShare * (high - low).Dot(straight))
        {
            // The top of a table or a door
            board.Way = straight;
        }
    }
}
