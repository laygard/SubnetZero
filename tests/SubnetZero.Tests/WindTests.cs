using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using SubnetZero.Core;

namespace SubnetZero.Tests;

/// <summary>Cloth in the wind, and what swings after an explosion.</summary>
internal static class WindTests
{
    [Test]
    public static void LaundryIsHeldAtTheLine()
    {
        // The right end hangs 10 cm lower.
        (Vector3[] points, Vector3[] normals, int[] order) = Grid(4, 4, (u, v) => new Vector3(u * 0.8f, 5 - (u * 0.1f) - (v * 0.7f), 2), Vector3.UnitZ);
        ClothSheet sheet = ClothFinder.Find(points, normals, order, out ClothCorner[] corners).Single();
        Check.That(sheet.Kind == ClothKind.Hanging && !sheet.OneWay && MathF.Abs(sheet.Way.Z) > 0.99f, $"{sheet}");
        for (int i = 0; i < points.Length; i++)
        {
            bool top = i % 5 == 0;
            Check.That(top ? corners[i].Wind == 0 && corners[i].Blast == 0 : corners[i].Wind > 0, $"corner {i}: {corners[i]}");
        }

        Check.That(corners.Max(corner => corner.Wind) < 0.2f && corners.Max(corner => corner.Blast) < 0.6f, "it stays close to its place");
    }

    [Test]
    public static void AwningsAreHeldAllAround()
    {
        (Vector3[] points, Vector3[] normals, int[] order) = Grid(8, 6, (u, v) => new Vector3(u * 2.4f, 3 - (v * 0.4f), v * 1.4f), Vector3.UnitY);
        ClothSheet sheet = ClothFinder.Find(points, normals, order, out ClothCorner[] corners).Single();
        Check.That(sheet.Kind == ClothKind.Spread, $"{sheet}");
        for (int i = 0; i < points.Length; i++)
        {
            bool border = i / 7 is 0 or 8 || i % 7 is 0 or 6;
            Check.That(border == (corners[i].Blast == 0), $"corner {i}: {corners[i]}");
        }

        (points, normals, order) = Grid(8, 6, (u, v) => new Vector3(u * 2.4f, 0.01f, v * 1.4f), Vector3.UnitY);
        Check.That(ClothFinder.Find(points, normals, order, out corners).Count == 0 && corners.All(corner => corner == default), "a carpet stays where it is");
    }

    [Test]
    public static void TheMapsHaveClothThatMoves()
    {
        Dictionary<string, (int Hanging, int Spread, int Parasols)> expected = new()
        {
            ["borgo"] = (20, 6, 0), ["fischerdorf"] = (15, 0, 0), ["freibad"] = (1, 0, 6), ["karawanserei"] = (8, 10, 0), ["wadi"] = (10, 8, 0),
        };
        foreach (string path in Directory.GetFiles(Path.Combine(TestMatch.ModsFolder, "base", "assets", "maps"), "*.glb").Order())
        {
            List<ClothSheet> sheets = SheetsOf(path);
            string name = Path.GetFileNameWithoutExtension(path);
            Console.WriteLine($"    {name}: {string.Join(", ", sheets.GroupBy(sheet => (sheet.Kind, sheet.OneWay)).Select(group => $"{group.Count()} {group.Key}"))}");
            if (Environment.GetEnvironmentVariable("SHOW_CLOTH") is not null)
            {
                sheets.ForEach(sheet => Console.WriteLine($"      {sheet.Kind} {sheet.OneWay} at {sheet.Min:0.00} size {sheet.Size:0.00}"));
            }

            (int hanging, int spread, int parasols) = expected.GetValueOrDefault(name);
            Check.That(sheets.Count(sheet => sheet.Kind == ClothKind.Hanging) >= hanging, $"{name}: hanging cloth");
            Check.That(sheets.Count(sheet => sheet.Kind == ClothKind.Spread) >= spread, $"{name}: awnings");
            Check.That(sheets.Count(sheet => sheet.Kind == ClothKind.Parasol) >= parasols, $"{name}: parasols");
        }
    }

    [Test]
    public static void ALampSwingsAndComesToRest()
    {
        foreach (float seconds in new[] { 1 / 240f, 1 / 60f, 1 / 20f })
        {
            var lamp = new Swing(Swing.PaceOf(1), 0.55f, 0.5f);
            Check.That(lamp.IsResting, "nothing moves without a push");
            lamp.Push(new Vector2(0.4f, 0));
            float most = 0, least = 0, time = 0;
            for (; !lamp.IsResting && time < 60; time += seconds)
            {
                lamp.Step(seconds);
                most = MathF.Max(most, lamp.Tilt.X);
                least = MathF.Min(least, lamp.Tilt.X);
            }

            Check.That(most is > 0.3f and < 0.41f && least < -0.2f, $"{seconds}: from {least} to {most}");
            Check.That(time is > 5 and < 30, $"{seconds}: rests after {time} seconds");
            Check.That(lamp.Tilt == Vector2.Zero, "back at its place");
        }

        var pushed = new Swing(3, 0.5f, 0.5f);
        for (int i = 0; i < 200; i++)
        {
            pushed.Push(new Vector2(3, 3));
            pushed.Step(0.02f);
            Check.That(pushed.Tilt.Length() <= 0.501f, "never through the ceiling");
        }
    }

    [Test]
    public static void APictureHangsAskewUntilTheNextRound()
    {
        var picture = new Swing(9, 3, 0.3f) { Home = new Vector2(0.1f, 0) };
        picture.Push(new Vector2(0.2f, 0));
        for (int i = 0; i < 1200 && !picture.IsResting; i++)
        {
            picture.Step(1 / 60f);
        }

        Check.That(picture.IsResting && picture.Tilt == new Vector2(0.1f, 0), $"it stays askew: {picture.Tilt}");
        picture.Stop();
        Check.That(picture.Tilt == Vector2.Zero && picture.Home == Vector2.Zero, "straight again");
    }

    [Test]
    public static void CablesSwingBetweenTheirHolds()
    {
        // Two spans that hang through, held at 0, 5 and 10 m
        (Vector3[] points, _, int[] order) = Grid(20, 2, (u, v) => new Vector3(u * 10, 5 - (1.2f * (u * 2 % 1) * (1 - (u * 2 % 1))) + (v * 0.02f), 3 + (v * 0.01f)), Vector3.UnitY);
        Cable cable = CableFinder.Find(points, order, out float[] sags).Single();
        Check.That(MathF.Abs(cable.Way.Z) > 0.99f && MathF.Abs(cable.Sag - 0.3f) < 0.03f, $"{cable}");
        for (int i = 0; i < points.Length; i++)
        {
            Check.That(i / 3 % 10 == 0 ? sags[i] < 0.001f : sags[i] > 0.05f, $"corner {i}: {sags[i]}");
        }

        (points, _, order) = Grid(20, 2, (u, v) => new Vector3(u * 10, 1 + (u * 3) + (v * 0.02f), v * 0.01f), Vector3.UnitY);
        Check.That(CableFinder.Find(points, order, out sags).Count == 0 && sags.All(sag => sag == 0), "a handrail stays where it is");
        Dictionary<string, int> expected = new() { ["arena"] = 3, ["borgo"] = 6, ["fischerdorf"] = 6, ["freibad"] = 2, ["karawanserei"] = 6, ["wadi"] = 8, ["power_plant"] = 3 };
        foreach (string path in Directory.GetFiles(Path.Combine(TestMatch.ModsFolder, "base", "assets", "maps"), "*.glb").Order())
        {
            (points, _, order) = SurfaceOf(path, "base:metal");
            var watch = System.Diagnostics.Stopwatch.StartNew();
            List<Cable> cables = CableFinder.Find(points, order, out _);
            string name = Path.GetFileNameWithoutExtension(path);
            Console.WriteLine($"    {name}: {cables.Count} cables, {points.Length} points in {watch.ElapsedMilliseconds} ms");
            if (Environment.GetEnvironmentVariable("SHOW_CLOTH") is not null)
            {
                cables.ForEach(found => Console.WriteLine($"      {found.Sag:0.00} at {found.Min:0.00} size {found.Max - found.Min:0.00}, {found.Triangles.Count}"));
            }

            Check.That(cables.Count >= expected.GetValueOrDefault(name), $"{name}: {cables.Count} cables");
        }
    }

    [Test]
    public static void NothingMovesAroundDisguisedPlayers()
    {
        Check.That(TestMatch.BaseContent.Modes["base:prop_hunt"].Still, "movement would show who is real");
        Check.That(TestMatch.BaseContent.Modes.Values.Count(mode => mode.Still) == 1, "everywhere else explosions are felt");
    }

    private static (Vector3[] Points, Vector3[] Normals, int[] Order) Grid(int wide, int deep, Func<float, float, Vector3> place, Vector3 normal)
    {
        List<Vector3> points = [];
        List<int> order = [];
        for (int i = 0; i <= wide; i++)
        {
            for (int k = 0; k <= deep; k++)
            {
                points.Add(place(i / (float)wide, k / (float)deep));
                if (i < wide && k < deep)
                {
                    int a = (i * (deep + 1)) + k, b = a + deep + 1;
                    order.AddRange([a, b, b + 1, a, b + 1, a + 1]);
                }
            }
        }

        return ([.. points], [.. points.Select(_ => normal)], [.. order]);
    }

    /// <summary>Reads what the tools of the game write: positions as floats, normals as floats or 16-bit numbers.</summary>
    private static List<ClothSheet> SheetsOf(string path)
    {
        (Vector3[] points, Vector3[] normals, int[] order) = SurfaceOf(path, "cloth");
        return ClothFinder.Find(points, normals, order, out _);
    }

    private static (Vector3[] Points, Vector3[] Normals, int[] Order) SurfaceOf(string path, string material)
    {
        byte[] file = File.ReadAllBytes(path);
        int length = BitConverter.ToInt32(file, 12), start = 28 + length;
        using JsonDocument document = JsonDocument.Parse(file.AsMemory(20, length));
        JsonElement root = document.RootElement;
        // A sheet can go across the border between two shapes.
        List<Vector3> points = [], normals = [];
        List<int> order = [];
        foreach (JsonElement part in root.GetProperty("meshes").EnumerateArray().SelectMany(mesh => mesh.GetProperty("primitives").EnumerateArray()))
        {
            if (root.GetProperty("materials")[part.GetProperty("material").GetInt32()].GetProperty("name").GetString() == material)
            {
                JsonElement attributes = part.GetProperty("attributes");
                int first = points.Count;
                points.AddRange(Vectors(attributes.GetProperty("POSITION").GetInt32()));
                normals.AddRange(Vectors(attributes.GetProperty("NORMAL").GetInt32()));
                order.AddRange(Numbers(part.GetProperty("indices").GetInt32()).Select(number => first + (int)number));
            }
        }

        return ([.. points], [.. normals], [.. order]);

        Vector3[] Vectors(int accessor) => [.. Numbers(accessor).Chunk(3).Select(three => new Vector3((float)three[0], (float)three[1], (float)three[2]))];

        IEnumerable<double> Numbers(int accessor)
        {
            JsonElement entry = root.GetProperty("accessors")[accessor], view = root.GetProperty("bufferViews")[entry.GetProperty("bufferView").GetInt32()];
            int kind = entry.GetProperty("componentType").GetInt32(), count = entry.GetProperty("count").GetInt32(), parts = entry.GetProperty("type").GetString() == "SCALAR" ? 1 : 3;
            int size = kind switch { 5123 or 5122 => 2, 5120 or 5121 => 1, _ => 4 }, from = start + Number(view, "byteOffset") + Number(entry, "byteOffset"), step = Math.Max(size * parts, Number(view, "byteStride"));
            for (int i = 0; i < count; i++)
            {
                for (int k = 0; k < parts; k++)
                {
                    int at = from + (i * step) + (k * size);
                    yield return kind switch { 5126 => BitConverter.ToSingle(file, at), 5125 => BitConverter.ToUInt32(file, at), 5123 => BitConverter.ToUInt16(file, at), 5122 => BitConverter.ToInt16(file, at) / 32767.0, 5121 => file[at], _ => (sbyte)file[at] / 127.0 };
                }
            }
        }

        static int Number(JsonElement element, string name) => element.TryGetProperty(name, out JsonElement value) ? value.GetInt32() : 0;
    }
}
