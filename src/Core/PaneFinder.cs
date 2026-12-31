using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;

namespace SubnetZero.Core;

/// <summary>
/// Finds the glass in the model of a map (glTF). Server and clients have the same file, so both number the sheets in the same
/// way, and nobody has to list the windows of a map by hand. Only reads the few parts of the file that it needs.
/// </summary>
public static class PaneFinder
{
    /// <summary>Material of windows in front of a wall. They are not transparent.</summary>
    public const string Window = "window";

    /// <summary>Material of glass that can be seen through.</summary>
    public const string Clear = "pane";

    /// <summary>Material of windows with a light behind them.</summary>
    public const string Lit = "glow";

    /// <summary>Material of glass bricks and other windows that only let the day in.</summary>
    public const string Daylight = "daylight";

    public static bool IsGlass(string? material) => material is Window or Clear or Lit or Daylight;

    /// <summary>
    /// Whole windows with their frames, and shutters, can be painted on one flat piece of the material <see cref="Window"/>.
    /// Nothing in them breaks. The corners of such a piece have this little opacity, which nobody sees, because the material has none.
    /// </summary>
    public static bool IsPicture(float alpha) => alpha < 0.5f;

    /// <summary>Pictures without any opacity are shutters and doors. They are wood, also for bullets.</summary>
    public static bool IsBoard(float alpha) => alpha < 0.05f;

    public const int MaxPanes = 6000;

    /// <summary>Smaller things are lamps and bottles, larger ones roofs.</summary>
    private const float MinSide = 0.18f;
    private const float MaxSide = 6;

    /// <summary>Thin or painted things that a bullet flies through, and the glass itself.</summary>
    private static readonly HashSet<string> m_Thin = [Window, Clear, Lit, Daylight, "decals", "markings", "wear", "scars", "leaves", "fronds", "cloth", "wire", "far", "lamp", "led"];

    /// <summary>Everything solid beyond the border of a map. Empty if the file cannot be read.</summary>
    /// <param name="reach">In meters from the border.</param>
    public static Outskirts ReadOutskirts(string path, Vector3 edgeMin, Vector3 edgeMax, float reach)
    {
        var result = new Outskirts();
        try
        {
            using FileStream file = File.OpenRead(path);
            using JsonDocument? document = Open(file, out long start);
            if (document is null)
            {
                return result;
            }

            // A wall right at the border counts as well.
            Vector3 inside = new(0.5f, 0, 0.5f), wide = new(reach, 0, reach), low = edgeMin + inside, high = edgeMax - inside, first = edgeMin - wide, last = edgeMax + wide;
            var model = new Model(document.RootElement, file, start);
            foreach ((JsonElement mesh, Matrix4x4 place) in model.Meshes())
            {
                foreach (JsonElement part in mesh.GetProperty("primitives").EnumerateArray())
                {
                    if (m_Thin.Contains(model.MaterialOf(part)) || (part.TryGetProperty("mode", out JsonElement mode) && mode.GetInt32() != 4) || !part.TryGetProperty("indices", out JsonElement indices))
                    {
                        continue;
                    }

                    Vector3[] points = [.. model.Points(part.GetProperty("attributes").GetProperty("POSITION").GetInt32()).Select(point => Vector3.Transform(point, place))];
                    int[] order = model.Numbers(indices.GetInt32());
                    for (int i = 0; i + 2 < order.Length; i += 3)
                    {
                        (Vector3 a, Vector3 b, Vector3 c) = (points[order[i]], points[order[i + 1]], points[order[i + 2]]);
                        Vector3 min = Vector3.Min(a, Vector3.Min(b, c)), max = Vector3.Max(a, Vector3.Max(b, c));
                        bool within = min.X > low.X && max.X < high.X && min.Z > low.Z && max.Z < high.Z;
                        if (!within && max.X > first.X && min.X < last.X && max.Z > first.Z && min.Z < last.Z)
                        {
                            // The ground of the whole surroundings may be two triangles, they do not have to be known everywhere.
                            result.Add(a, b, c, first, last);
                        }
                    }
                }
            }
        }
        catch (Exception exception) when (IsBroken(exception))
        {
        }

        return result;
    }

    private static bool IsBroken(Exception exception) => exception is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException or KeyNotFoundException
        or ArgumentException or FormatException or OverflowException or IndexOutOfRangeException or InvalidDataException;

    /// <summary>All upright rectangles made of glass. Empty if the file cannot be read, whoever draws the model reports that.</summary>
    public static List<MapPane> Read(string path)
    {
        try
        {
            using FileStream file = File.OpenRead(path);
            return Read(file);
        }
        catch (Exception exception) when (IsBroken(exception))
        {
            return [];
        }
    }

    public static List<MapPane> Read(Stream file)
    {
        using JsonDocument? document = Open(file, out long start);
        if (document is null)
        {
            return [];
        }

        var model = new Model(document.RootElement, file, start);
        List<MapPane> result = [];
        foreach ((JsonElement mesh, Matrix4x4 place) in model.Meshes())
        {
            foreach (JsonElement part in mesh.GetProperty("primitives").EnumerateArray())
            {
                string name = model.MaterialOf(part);
                if (IsGlass(name) && (!part.TryGetProperty("mode", out JsonElement mode) || mode.GetInt32() == 4) && part.TryGetProperty("indices", out JsonElement indices))
                {
                    Vector3[] points = [.. model.Points(part.GetProperty("attributes").GetProperty("POSITION").GetInt32()).Select(point => Vector3.Transform(point, place))];
                    int[] order = model.Numbers(indices.GetInt32());
                    if (name == Window && part.GetProperty("attributes").TryGetProperty("COLOR_0", out JsonElement colors) && model.Opacities(colors.GetInt32()) is { Length: > 0 } alphas)
                    {
                        order = [.. order.Chunk(3).Where(three => !IsPicture(alphas[three[0]])).SelectMany(three => three)];
                    }

                    result.AddRange(Sheets(points, order, name == Clear));
                }
            }
        }

        return result.Count > MaxPanes ? result[..MaxPanes] : result;
    }

    /// <summary>The description at the start of the file, or null if it is something else.</summary>
    /// <param name="start">Where the numbers begin.</param>
    private static JsonDocument? Open(Stream file, out long start)
    {
        const uint magic = 0x46546C67;
        start = 0;
        using var reader = new BinaryReader(file, System.Text.Encoding.UTF8, leaveOpen: true);
        if (reader.ReadUInt32() != magic)
        {
            return null;
        }

        file.Position = 12;
        long length = reader.ReadUInt32();
        if (length > file.Length - 20)
        {
            return null;
        }

        file.Position = 20;
        start = 28 + length;
        return JsonDocument.Parse(reader.ReadBytes((int)length));
    }

    /// <summary>Triangles that share corners belong together. They are glass to break if they fill an upright rectangle.</summary>
    public static IEnumerable<MapPane> Sheets(Vector3[] points, int[] order, bool isClear)
    {
        int[] parents = [.. Enumerable.Range(0, points.Length)];
        for (int i = 0; i + 2 < order.Length; i += 3)
        {
            int root = Root(order[i]);
            parents[Root(order[i + 1])] = root;
            parents[Root(order[i + 2])] = root;
        }

        List<List<int>> groups = [];
        Dictionary<int, List<int>> known = [];
        for (int i = 0; i + 2 < order.Length; i += 3)
        {
            int root = Root(order[i]);
            if (!known.TryGetValue(root, out List<int>? group))
            {
                groups.Add(known[root] = group = []);
            }

            group.AddRange([order[i], order[i + 1], order[i + 2]]);
        }

        foreach (List<int> group in groups)
        {
            if (group.Count <= 3 * 64 && SheetOf(points, group, isClear) is MapPane pane)
            {
                yield return pane;
            }
        }

        int Root(int index)
        {
            while (parents[index] != index)
            {
                index = parents[index] = parents[parents[index]];
            }

            return index;
        }
    }

    private static MapPane? SheetOf(Vector3[] points, List<int> corners, bool isClear)
    {
        Vector3 sum = Vector3.Zero, middle = Vector3.Zero;
        float area = 0;
        for (int i = 0; i < corners.Count; i += 3)
        {
            Vector3 cross = Vector3.Cross(points[corners[i + 1]] - points[corners[i]], points[corners[i + 2]] - points[corners[i]]) / 2;
            sum += cross;
            area += cross.Length();
        }

        // Folded or curved things are no sheets.
        if (area < MinSide * MinSide || sum.Length() < area * 0.995f || MathF.Abs(sum.Y) > area * 0.35f)
        {
            return null;
        }

        Vector3 normal = Vector3.Normalize(sum), right = Vector3.Normalize(Vector3.Cross(Vector3.UnitY, normal)), up = Vector3.Cross(normal, right);
        Vector3 low = new(float.MaxValue), high = new(float.MinValue);
        foreach (int corner in corners)
        {
            var local = new Vector3(Vector3.Dot(points[corner], right), Vector3.Dot(points[corner], up), Vector3.Dot(points[corner], normal));
            (low, high) = (Vector3.Min(low, local), Vector3.Max(high, local));
        }

        Vector3 size = high - low, center = (low + high) / 2;
        middle = (right * center.X) + (up * center.Y) + (normal * center.Z);
        return size.X is >= MinSide and <= MaxSide && size.Y is >= MinSide and <= MaxSide && size.Z < 0.05f && area > size.X * size.Y * 0.95f
            ? new MapPane(middle, right * size.X / 2, up * size.Y / 2, isClear) : null;
    }

    private sealed class Model(JsonElement root, Stream file, long start)
    {
        public string MaterialOf(JsonElement part) => part.TryGetProperty("material", out JsonElement number) && root.GetProperty("materials")[number.GetInt32()].TryGetProperty("name", out JsonElement name)
            ? name.GetString() ?? "" : "";

        public IEnumerable<(JsonElement Mesh, Matrix4x4 Place)> Meshes()
        {
            JsonElement nodes = root.GetProperty("nodes");
            int[] parents = [.. Enumerable.Repeat(-1, nodes.GetArrayLength())];
            for (int i = 0; i < parents.Length; i++)
            {
                foreach (JsonElement child in nodes[i].TryGetProperty("children", out JsonElement children) ? [.. children.EnumerateArray()] : Array.Empty<JsonElement>())
                {
                    parents[child.GetInt32()] = i;
                }
            }

            for (int i = 0; i < parents.Length; i++)
            {
                if (nodes[i].TryGetProperty("mesh", out JsonElement mesh))
                {
                    Matrix4x4 place = Matrix4x4.Identity;
                    // Not more steps than there are parts, in case the file goes around in circles.
                    for (int node = i, steps = 0; node >= 0 && steps <= parents.Length; node = parents[node], steps++)
                    {
                        place *= PlaceOf(nodes[node]);
                    }

                    yield return (root.GetProperty("meshes")[mesh.GetInt32()], place);
                }
            }
        }

        public Vector3[] Points(int accessor)
        {
            (byte[] data, int step, int count, int kind) = Open(accessor, 12);
            return kind != 5126 ? throw new InvalidDataException() : [.. Enumerable.Range(0, count).Select(i => new Vector3(BitConverter.ToSingle(data, i * step), BitConverter.ToSingle(data, (i * step) + 4), BitConverter.ToSingle(data, (i * step) + 8)))];
        }

        /// <summary>The fourth part of every color, or nothing if colors are stored in another way than the tools of the game do it.</summary>
        public float[] Opacities(int accessor)
        {
            JsonElement entry = root.GetProperty("accessors")[accessor];
            if (entry.GetProperty("componentType").GetInt32() != 5121 || entry.GetProperty("type").GetString() != "VEC4")
            {
                return [];
            }

            (byte[] data, int step, int count, _) = Open(accessor, 4);
            return [.. Enumerable.Range(0, count).Select(i => data[(i * step) + 3] / 255f)];
        }

        public int[] Numbers(int accessor)
        {
            (byte[] data, int step, int count, int kind) = Open(accessor, 0);
            return [.. Enumerable.Range(0, count).Select(i => kind switch { 5121 => data[i * step], 5123 => BitConverter.ToUInt16(data, i * step), _ => checked((int)BitConverter.ToUInt32(data, i * step)) })];
        }

        private (byte[] Data, int Step, int Count, int Kind) Open(int accessor, int size)
        {
            JsonElement entry = root.GetProperty("accessors")[accessor], view = root.GetProperty("bufferViews")[entry.GetProperty("bufferView").GetInt32()];
            int kind = entry.GetProperty("componentType").GetInt32(), count = entry.GetProperty("count").GetInt32();
            size = size > 0 ? size : kind switch { 5121 => 1, 5123 => 2, 5125 => 4, _ => throw new InvalidDataException() };
            int step = Math.Max(size, Number(view, "byteStride"));
            long length = count == 0 ? 0 : ((long)(count - 1) * step) + size, from = start + Number(view, "byteOffset") + Number(entry, "byteOffset");
            if (count < 0 || from < start || from + length > file.Length)
            {
                throw new InvalidDataException();
            }

            byte[] data = new byte[length];
            file.Position = from;
            file.ReadExactly(data);
            return (data, step, count, kind);
        }

        private static int Number(JsonElement element, string name) => element.TryGetProperty(name, out JsonElement value) ? value.GetInt32() : 0;

        private static Matrix4x4 PlaceOf(JsonElement node)
        {
            if (node.TryGetProperty("matrix", out JsonElement matrix))
            {
                float[] m = [.. matrix.EnumerateArray().Select(value => value.GetSingle())];
                return new Matrix4x4(m[0], m[1], m[2], m[3], m[4], m[5], m[6], m[7], m[8], m[9], m[10], m[11], m[12], m[13], m[14], m[15]);
            }

            float[] move = Values("translation", [0, 0, 0]), turn = Values("rotation", [0, 0, 0, 1]), scale = Values("scale", [1, 1, 1]);
            return Matrix4x4.CreateScale(scale[0], scale[1], scale[2]) * Matrix4x4.CreateFromQuaternion(new Quaternion(turn[0], turn[1], turn[2], turn[3])) * Matrix4x4.CreateTranslation(move[0], move[1], move[2]);

            float[] Values(string name, float[] usual) => node.TryGetProperty(name, out JsonElement list) ? [.. list.EnumerateArray().Select(value => value.GetSingle())] : usual;
        }
    }
}
