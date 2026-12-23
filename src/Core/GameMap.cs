using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Security.Cryptography;
using System.Text.Json;

namespace SubnetZero.Core;

public sealed record MapBox(Aabb Bounds, string Material);

public sealed record SpawnPoint(Vector3 Position, float Yaw);

/// <summary>
/// Collision geometry and spawn points. Phase 1 maps consist of boxes only;
/// the final format (glTF plus JSON markers) follows with the mod loader.
/// </summary>
public sealed class GameMap
{
    private GameMap(string id, IReadOnlyList<MapBox> boxes, IReadOnlyList<SpawnPoint> spawns, string hash)
    {
        Id = id;
        Boxes = boxes;
        Spawns = spawns;
        Hash = hash;
    }

    public string Id { get; }
    public IReadOnlyList<MapBox> Boxes { get; }
    public IReadOnlyList<SpawnPoint> Spawns { get; }

    /// <summary>SHA-256 of the map file. Client and server must match, or prediction would drift.</summary>
    public string Hash { get; }

    /// <summary>Ids of all maps that come with the game.</summary>
    public static IReadOnlyList<string> BuiltInIds { get; } = ["arena", "testhall"];

    public static GameMap LoadBuiltIn(string id)
    {
        using Stream? stream = typeof(GameMap).Assembly.GetManifestResourceStream($"maps/{id}.json");
        if (stream is null)
        {
            throw new FileNotFoundException($"Unknown map '{id}'.");
        }

        using var reader = new StreamReader(stream);
        // Line endings may differ per checkout; the hash must not.
        return Parse(id, reader.ReadToEnd().Replace("\r\n", "\n"));
    }

    public static GameMap Parse(string id, string json)
    {
        using JsonDocument document = JsonDocument.Parse(json);
        var boxes = new List<MapBox>();
        foreach (JsonElement box in document.RootElement.GetProperty("boxes").EnumerateArray())
        {
            Vector3 center = ReadVector(box.GetProperty("center"));
            Vector3 half = ReadVector(box.GetProperty("size")) / 2f;
            if (half.X <= 0f || half.Y <= 0f || half.Z <= 0f)
            {
                throw new InvalidDataException($"Map '{id}' contains a box without volume.");
            }

            boxes.Add(new MapBox(new Aabb(center - half, center + half), box.GetProperty("material").GetString() ?? ""));
        }

        var spawns = new List<SpawnPoint>();
        foreach (JsonElement spawn in document.RootElement.GetProperty("spawns").EnumerateArray())
        {
            float degrees = spawn.GetProperty("yaw").GetSingle();
            spawns.Add(new SpawnPoint(ReadVector(spawn.GetProperty("position")), degrees * MathF.PI / 180f));
        }

        if (spawns.Count == 0)
        {
            throw new InvalidDataException($"Map '{id}' has no spawn points.");
        }

        string hash = Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(json)));
        return new GameMap(id, boxes, spawns, hash);
    }

    public bool IsFree(in Aabb bounds)
    {
        foreach (MapBox box in Boxes)
        {
            if (box.Bounds.Overlaps(bounds))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>True if nothing stands between a point and the end of <paramref name="way"/>.</summary>
    public bool IsFreeLine(Vector3 from, Vector3 way)
    {
        foreach (MapBox box in Boxes)
        {
            // The way is not normalized, so a distance of 1 is its end.
            if (box.Bounds.Intersect(from, way) is (float near, _) && near < 1)
            {
                return false;
            }
        }

        return true;
    }

    private static Vector3 ReadVector(JsonElement element) =>
        new(element[0].GetSingle(), element[1].GetSingle(), element[2].GetSingle());
}
