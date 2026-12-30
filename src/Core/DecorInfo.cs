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

/// <summary>One solid part of a vehicle or something like it.</summary>
public sealed record SolidInfo
{
    /// <summary>"sheet", "glass" or "block", see <see cref="BoxBuild"/>.</summary>
    public required string Kind { get; init; }

    /// <summary>In meters, seen from the origin of the model.</summary>
    public required IReadOnlyList<float> Center { get; init; }

    /// <summary>Wide, high and deep in meters.</summary>
    public required IReadOnlyList<float> Size { get; init; }

    [JsonIgnore]
    public BoxBuild Build => Enum.Parse<BoxBuild>(Kind, ignoreCase: true);
}

/// <summary>A window that breaks on its own.</summary>
public sealed record PaneInfo
{
    public required string Id { get; init; }
    public required string Model { get; init; }

    /// <summary>Middle of the lower edge, seen from the origin of the whole thing.</summary>
    public required IReadOnlyList<float> Position { get; init; }

    /// <summary>Wide, high and deep in meters.</summary>
    public required IReadOnlyList<float> Size { get; init; }

    /// <summary>Direction away from the vehicle.</summary>
    public required IReadOnlyList<float> Out { get; init; }

    public int Health { get; init; } = 8;
}

/// <summary>Where a vehicle carries a number plate. The game writes another number on every vehicle, see <see cref="LicensePlate"/>.</summary>
public sealed record PlateInfo
{
    /// <summary>"long" (52 x 11 cm), "small" (25.5 x 13 cm, two lines) or "bike" (18 x 20 cm, two lines).</summary>
    public required string Kind { get; init; }

    /// <summary>Middle of its front side in meters, seen from the origin of the model.</summary>
    public required IReadOnlyList<float> Position { get; init; }

    /// <summary>At the rear of the vehicle: it looks backwards and carries the sticker of the inspection.</summary>
    public bool Rear { get; init; }

    /// <summary>Degrees by which it looks upwards.</summary>
    public float Tilt { get; init; }

    /// <summary>Degrees by which it hangs askew, clockwise for somebody who reads it.</summary>
    public float Roll { get; init; }

    /// <summary>Black from a fire.</summary>
    public bool Burnt { get; init; }

    [JsonIgnore]
    public PlateKind Form => Enum.Parse<PlateKind>(Kind, ignoreCase: true);
}

/// <summary>
/// A kind of loose decoration, such as a chair. Nobody can stand on it or gets stopped by it, but it breaks.
/// With <see cref="Solids"/> it is the other way round: it stands there for the whole match, and only its panes break.
/// </summary>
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

    /// <summary>Share of its height that is below the surface when it floats, or 0 if it sinks. Things that sink stay where they are.</summary>
    public float Floats { get; init; }

    /// <summary>True for something tall that does not fall over on the water, such as a stack.</summary>
    public bool FloatsUpright { get; init; }

    /// <summary>Whether it falls over once it floats, because it is taller than wide.</summary>
    [JsonIgnore]
    public bool LiesInWater => !FloatsUpright && Size[1] > MathF.Min(Size[0], Size[2]) * 1.3f;

    /// <summary>What it weighs. Without it the game takes what is usual for the material and the size.</summary>
    public float? Kilos { get; init; }

    /// <summary>The axis it is round about, so that it rolls: "x", "y" or "z". "y" for a barrel that stands upright.</summary>
    public string? Round { get; init; }

    /// <summary>True for something that is fastened: it breaks at its place, but no shot and no explosion moves it.</summary>
    public bool Fastened { get; init; }

    /// <summary>Whether a push can move it.</summary>
    [JsonIgnore]
    public bool CanMove => IsLoose && !Fastened;

    /// <summary>Metal does not fall to pieces. It stays, bent and full of holes.</summary>
    [JsonIgnore]
    public bool StaysAsWreck => CanMove && Kind == DecorMaterial.Metal && Explosive is null;

    /// <summary>Meters per second at which it breaks when it hits the ground, or infinity.</summary>
    [JsonIgnore]
    public float BreaksAtSpeed => !CanMove || Explosive is not null ? float.PositiveInfinity : Kind switch
    {
        DecorMaterial.Glass => 2.2f,
        DecorMaterial.Ceramic => 2.8f,
        _ => float.PositiveInfinity,
    };

    [JsonIgnore]
    public TumbleShape TumbleShape => m_Shape ??= new TumbleShape(Extent, Round switch { "x" => 0, "y" => 1, "z" => 2, _ => -1 }, Kilos ?? UsualKilos, Kind switch
    {
        DecorMaterial.Plastic => 0.35f,
        DecorMaterial.Metal => 0.25f,
        DecorMaterial.Wood => 0.2f,
        DecorMaterial.Cardboard or DecorMaterial.Plant => 0.05f,
        _ => 0.12f,
    });

    private TumbleShape? m_Shape;

    /// <summary>Most things are hollow or have legs, so they weigh far less than a block of their size.</summary>
    private float UsualKilos => Math.Clamp(Extent.X * Extent.Y * Extent.Z * Kind switch
    {
        DecorMaterial.Metal => 90,
        DecorMaterial.Glass => 350,
        DecorMaterial.Ceramic => 250,
        DecorMaterial.Wood => 60,
        DecorMaterial.Plastic => 30,
        _ => 40,
    }, 0.1f, 80);

    /// <summary>What players and bullets collide with. Only for things that stand on a map, scripts cannot add them.</summary>
    public IReadOnlyList<SolidInfo>? Solids { get; init; }

    /// <summary>Only together with <see cref="Solids"/>.</summary>
    public IReadOnlyList<PaneInfo>? Panes { get; init; }

    /// <summary>
    /// For something solid whose model has a surface named "paint": the color this surface was painted with, such as "#2d5f7a".
    /// Then a map can choose another one, and dirt and rust stay what they are.
    /// </summary>
    public string? Paint { get; init; }

    /// <summary>Number plates of a vehicle, only together with <see cref="Solids"/>. They all show the same number.</summary>
    public IReadOnlyList<PlateInfo>? Plates { get; init; }

    /// <summary>For a pane of something solid: where its outside is. Scripts do not see panes, they are neither loose nor a hiding place.</summary>
    [JsonIgnore]
    public Vector3? Outside { get; init; }

    [JsonIgnore]
    public bool IsSolid => Solids is { Count: > 0 };

    /// <summary>Whether scripts may use it.</summary>
    [JsonIgnore]
    public bool IsLoose => !IsSolid && Outside is null;

    public string PaneId(PaneInfo pane) => $"{Id}/{pane.Id}";

    /// <summary>The panes as things of their own, for the list of everything that can break.</summary>
    public IEnumerable<DecorInfo> PaneTypes() => (Panes ?? []).Select(pane => new DecorInfo
    {
        Id = PaneId(pane),
        NameKey = NameKey,
        Model = pane.Model,
        Size = pane.Size,
        Health = pane.Health,
        Material = "glass",
        Outside = new Vector3(pane.Out[0], pane.Out[1], pane.Out[2]),
    });

    /// <summary>From the directions of a model to those of the map.</summary>
    public static Vector3 Turn(Vector3 way, float yaw)
    {
        (float sine, float cosine) = MathF.SinCos(yaw);
        return new Vector3((way.X * cosine) + (way.Z * sine), way.Y, (way.Z * cosine) - (way.X * sine));
    }

    [JsonIgnore]
    public Vector3 Extent => new(Size[0], Size[1], Size[2]);

    [JsonIgnore]
    public DecorMaterial Kind => Enum.Parse<DecorMaterial>(Material, ignoreCase: true);

    /// <summary>Explains to the author of a mod what is wrong, or returns null.</summary>
    public string? FindProblem()
    {
        if (Size is not { Count: 3 } || Size.Any(side => !float.IsFinite(side) || side < 0.02f || side > (IsSolid ? 10 : 5)))
        {
            return $"'size' needs three numbers between 0.02 and {(IsSolid ? 10 : 5)}: wide, high and deep in meters";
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

        if (Kilos is not null && !(Kilos is >= 0.05f and <= 2000))
        {
            return "'kilos' must be between 0.05 and 2000";
        }

        if (Round is not (null or "x" or "y" or "z"))
        {
            return "'round' must be 'x', 'y' or 'z'";
        }

        if (!(Floats is >= 0 and <= 1) || (Floats > 0 && IsSolid))
        {
            return "'floats' must be between 0 and 1, and does not work together with 'solids'";
        }

        if (FindSolidProblem() is string wrong)
        {
            return wrong;
        }

        return Explosive is null || (Explosive.Radius is >= 0.5f and <= 50 && Explosive.Damage is >= 0 and <= 10_000) ? null
            : "'explosive' needs a 'radius' between 0.5 and 50 and a 'damage' between 0 and 10000";
    }

    private string? FindSolidProblem()
    {
        if (!IsSolid)
        {
            return Panes is { Count: > 0 } ? "'panes' only work together with 'solids'" : Paint is not null ? "'paint' only works together with 'solids'"
                : Plates is { Count: > 0 } ? "'plates' only work together with 'solids'" : null;
        }

        if (Paint is not null && !MapLight.IsColor(Paint))
        {
            return "'paint' needs a color such as '#2d5f7a'";
        }

        if (Explosive is not null)
        {
            return "something with 'solids' never breaks, so it cannot be 'explosive'";
        }

        if (Solids!.Count > 40 || Solids.Any(part => part.Kind is not ("sheet" or "glass" or "block") || !IsPlace(part.Center) || !IsSize(part.Size)))
        {
            return "'solids' needs up to 40 parts with a 'kind' (sheet, glass or block), a 'center' and a 'size' in meters";
        }

        if (Plates is not null && (Plates.Count > 4 || Plates.Any(plate => plate.Kind is not ("long" or "small" or "bike") || !IsPlace(plate.Position)
            || !(MathF.Abs(plate.Tilt) <= 90) || !(MathF.Abs(plate.Roll) <= 180))))
        {
            return "'plates' needs up to 4 parts with a 'kind' (long, small or bike) and a 'position' in meters";
        }

        return Panes is null || (Panes.Count <= 16 && Panes.DistinctBy(pane => pane.Id).Count() == Panes.Count
            && Panes.All(pane => IsPlace(pane.Position) && IsSize(pane.Size) && IsPlace(pane.Out) && pane.Health is >= 1 and <= 100_000)) ? null
            : "'panes' needs up to 16 parts with different ids, each with a 'position', a 'size' and a direction 'out'";

        static bool IsPlace(IReadOnlyList<float>? values) => values is { Count: 3 } && values.All(value => MathF.Abs(value) <= 10);
        static bool IsSize(IReadOnlyList<float>? values) => values is { Count: 3 } && values.All(value => value is >= 0.02f and <= 10);
    }
}

/// <summary>One thing standing on a map.</summary>
/// <param name="Type">Id of a <see cref="DecorInfo"/>.</param>
/// <param name="Position">Middle of the lower side.</param>
/// <param name="Yaw">Direction of the front in radians, 0 looks towards -Z.</param>
/// <param name="Paint">Another color for the paint of a vehicle, or null. See <see cref="DecorInfo.Paint"/>.</param>
/// <param name="Sink">Meters by which it is drawn lower, because what it stands on looks lower than its collision.</param>
public sealed record MapDecor(string Type, Vector3 Position, float Yaw, string? Paint = null, float Sink = 0);
