using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text.Json;
using SubnetZero.Core;
using SubnetZero.ModApi;

namespace SubnetZero.Tests;

/// <summary>The model of a map is only drawn, so it has to fit the boxes that players and shots collide with.</summary>
internal static class MapModelTests
{
    private const float Reach = 0.2f;

    // 1.80 m tall, and a jump lifts the head by 5.6² / (2 * 15) = 1.05 m.
    private const float HeightOfPlayers = 2.86f;

    [Test]
    public static void ModelsOfTheMapsFitTheirCollision()
    {
        foreach (string id in new[] { "base:arena", "base:power_plant", "base:freibad", "base:karawanserei", "base:fischerdorf", "base:switch", "base:wadi", "base:pegelturm", "base:borgo", "base:freight_yard", "base:skigebiet", "base:flugzeughalle" })
        {
            if (TestMatch.BaseContent.Maps.TryGetValue(id, out GameMap? map))
            {
                CheckModel(map);
            }
        }
    }

    private static void CheckModel(GameMap map)
    {
        // Where somebody can stand, by cells of one meter. A part only matters if a player can get close to it.
        Dictionary<(int, int), List<float>> places = new NavGrid(map).Places.GroupBy(place => ((int)MathF.Floor(place.X), (int)MathF.Floor(place.Z)))
            .ToDictionary(group => group.Key, group => group.Select(place => place.Y).Distinct().ToList());
        string file = TestMatch.BaseContent.Locate(map.Model!);
        Check.That(new FileInfo(file).Length < 18_000_000, "the model is small enough to send it to other players");
        Check.That(ModFileRules.CheckContent(file, file) is null, "the model may be sent to other players");
        byte[] data = File.ReadAllBytes(file);
        int length = BitConverter.ToInt32(data, 12);
        using JsonDocument document = JsonDocument.Parse(data.AsMemory(20, length));
        JsonElement root = document.RootElement;
        int body = 20 + length + 8;

        List<string> materials = root.GetProperty("materials").EnumerateArray().Select(material => material.GetProperty("name").GetString()!).ToList();
        string? unknown = materials.FirstOrDefault(name => name.Contains(':') && !TestMatch.BaseContent.Materials.ContainsKey(name));
        Check.That(unknown is null, $"the material {unknown} exists");
        Check.That(materials.Count <= 24, $"{materials.Count} materials are few enough");

        int triangles = 0;
        var loose = new HashSet<string>();
        foreach (JsonElement mesh in root.GetProperty("meshes").EnumerateArray())
        {
            foreach (JsonElement part in mesh.GetProperty("primitives").EnumerateArray())
            {
                triangles += root.GetProperty("accessors")[part.GetProperty("indices").GetInt32()].GetProperty("count").GetInt32() / 3;
                // Leaves may hang lower than walls, one can walk through them. Water has no collision on purpose.
                string surface = materials[part.GetProperty("material").GetInt32()];
                if (surface == "water")
                {
                    continue;
                }

                float height = surface is "leaves" or "fronds" ? 2.4f : HeightOfPlayers;
                foreach (Vector3 point in Positions(root, data, body, part.GetProperty("attributes").GetProperty("POSITION").GetInt32()))
                {
                    bool reachable = places.TryGetValue(((int)MathF.Floor(point.X), (int)MathF.Floor(point.Z)), out List<float>? floors)
                        && floors.Any(floor => point.Y > floor + 0.02f && point.Y < floor + height);
                    if (reachable && !map.Boxes.Any(box => Distance(box.Bounds, point) < Reach))
                    {
                        loose.Add($"{surface} at {point.X:F1}, {point.Y:F1}, {point.Z:F1}");
                    }
                }
            }
        }

        Check.That(loose.Count == 0, $"{map.Id}: parts without collision: {string.Join("; ", loose.Take(12))}");
        Check.That(triangles is > 1000 and < 450_000, $"{map.Id}: {triangles} triangles");
    }

    private static Vector3[] Positions(JsonElement root, byte[] data, int body, int number)
    {
        JsonElement accessor = root.GetProperty("accessors")[number];
        JsonElement view = root.GetProperty("bufferViews")[accessor.GetProperty("bufferView").GetInt32()];
        return MemoryMarshal.Cast<byte, Vector3>(data.AsSpan(body + view.GetProperty("byteOffset").GetInt32(), accessor.GetProperty("count").GetInt32() * 12)).ToArray();
    }

    private static float Distance(Aabb box, Vector3 point) =>
        Vector3.Distance(point, Vector3.Clamp(point, box.Min, box.Max));
}
