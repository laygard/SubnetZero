using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text.Json.Serialization;

namespace SubnetZero.Core;

/// <summary>What a thing is made of. Decides how it sounds and what flies around when it breaks.</summary>
public enum DecorMaterial
{
    Wood,
    Metal,
    Glass,
    Plastic,
    Ceramic,
    Cardboard,
    Plant,
}

/// <summary>What happens around something that explodes when it breaks.</summary>
public sealed record BlastInfo
{
    /// <summary>In meters.</summary>
    public required float Radius { get; init; }

    /// <summary>In the middle. It decreases towards the edge.</summary>
    public required int Damage { get; init; }
}

/// <summary>A kind of loose decoration, such as a chair. Nobody can stand on it or gets stopped by it, but it breaks.</summary>
public sealed record DecorInfo
{
    public required string Id { get; init; }
    public required string NameKey { get; init; }
    public required string Model { get; init; }

    /// <summary>Wide, high and deep in meters. The origin of the model is on the ground in the middle.</summary>
    public required IReadOnlyList<float> Size { get; init; }

    /// <summary>Damage it survives, on the same scale as for players.</summary>
    public int Health { get; init; } = 40;

    /// <summary>One of <see cref="DecorMaterial"/> in lower case.</summary>
    public string Material { get; init; } = "wood";

    /// <summary>Color of the broken parts, or null for the usual one of the material.</summary>
    public string? Color { get; init; }

    public BlastInfo? Explosive { get; init; }

    [JsonIgnore]
    public Vector3 Extent => new(Size[0], Size[1], Size[2]);

    [JsonIgnore]
    public DecorMaterial Kind => Enum.Parse<DecorMaterial>(Material, ignoreCase: true);

    /// <summary>Explains to the author of a mod what is wrong, or returns null.</summary>
    public string? FindProblem()
    {
        if (Size is not { Count: 3 } || Size.Any(side => !float.IsFinite(side) || side is < 0.02f or > 5))
        {
            return "'size' needs three numbers between 0.02 and 5: wide, high and deep in meters";
        }

        string[] kinds = Enum.GetNames<DecorMaterial>().Select(name => name.ToLowerInvariant()).ToArray();
        if (!kinds.Contains(Material))
        {
            return $"the material '{Material}' does not exist. Possible: {string.Join(", ", kinds)}";
        }

        if (Health is < 1 or > 100_000)
        {
            return "'health' must be between 1 and 100000";
        }

        return Explosive is null || (Explosive.Radius is >= 0.5f and <= 50 && Explosive.Damage is >= 0 and <= 10_000) ? null
            : "'explosive' needs a 'radius' between 0.5 and 50 and a 'damage' between 0 and 10000";
    }
}

/// <summary>One thing standing on a map.</summary>
/// <param name="Type">Id of a <see cref="DecorInfo"/>.</param>
/// <param name="Position">Middle of the lower side.</param>
/// <param name="Yaw">Direction of the front in radians, 0 looks towards -Z.</param>
public sealed record MapDecor(string Type, Vector3 Position, float Yaw);
