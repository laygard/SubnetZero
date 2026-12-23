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
    private const float Reach = 0.15f;
    private const float HeightOfPlayers = 3.1f;

    [Test]
    public static void ModelOfTheTacticalMapFitsItsCollision()
    {
        GameMap map = TestMatch.BaseContent.Maps["base:power_plant"];
        string file = TestMatch.BaseContent.Locate(map.Model!);
        Check.That(new FileInfo(file).Length < 12_000_000, "the model is small enough to send it to other players");
        Check.That(ModFileRules.CheckContent(file, file) is null, "the model may be sent to other players");
        byte[] data = File.ReadAllBytes(file);
        int length = BitConverter.ToInt32(data, 12);
        using JsonDocument document = JsonDocument.Parse(data.AsMemory(20, length));
        JsonElement root = document.RootElement;
        int body = 20 + length + 8;

        List<string> materials = root.GetProperty("materials").EnumerateArray().Select(material => material.GetProperty("name").GetString()!).ToList();
        string? unknown = materials.FirstOrDefault(name => name.Contains(':') && !TestMatch.BaseContent.Materials.ContainsKey(name));
        Check.That(unknown is null, $"the material {unknown} exists");
        Check.That(materials.Count <= 16, $"{materials.Count} materials are few enough");

        int triangles = 0;
        foreach (JsonElement mesh in root.GetProperty("meshes").EnumerateArray())
        {
            foreach (JsonElement part in mesh.GetProperty("primitives").EnumerateArray())
            {
                triangles += root.GetProperty("accessors")[part.GetProperty("indices").GetInt32()].GetProperty("count").GetInt32() / 3;
                foreach (Vector3 point in Positions(root, data, body, part.GetProperty("attributes").GetProperty("POSITION").GetInt32()))
                {
                    bool reachable = MathF.Abs(point.X) < 38 && MathF.Abs(point.Z) < 32 && point.Y is > 0.02f and < HeightOfPlayers;
                    Check.That(!reachable || map.Boxes.Any(box => Distance(box.Bounds, point) < Reach), $"something without collision stands at {point}");
                }
            }
        }

        Check.That(triangles is > 1000 and < 250_000, $"{triangles} triangles");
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
