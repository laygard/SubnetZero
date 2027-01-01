using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace SubnetZero.Core;

/// <summary>A lamp that lights up a room. It shines through walls, so its range should end near them.</summary>
public sealed record MapLamp
{
    /// <summary>x, y and z in metres.</summary>
    public IReadOnlyList<float> Position { get; init; } = [];

    public string Color { get; init; } = "#ffe2b8";
    public float Energy { get; init; } = 1;
    public float Range { get; init; } = 7;
}

/// <summary>A fire that burns all the time, in a fireplace or a barrel. It hurts nobody, and it needs a lamp for its light.</summary>
public sealed record MapFire
{
    /// <summary>x, y and z in metres, where the flames begin.</summary>
    public IReadOnlyList<float> Position { get; init; } = [];

    /// <summary>In metres, the flames are about four times as high.</summary>
    public float Radius { get; init; } = 0.3f;
}

/// <summary>A machine, a stream or something else that is heard all the time at one place. The recording has to fit to its own beginning.</summary>
public sealed record MapSound
{
    /// <summary>The file with the id of its mod, such as "base:assets/sounds/lift.ogg".</summary>
    public string File { get; init; } = "";

    /// <summary>x, y and z in metres.</summary>
    public IReadOnlyList<float> Position { get; init; } = [];

    /// <summary>In metres, farther away nothing is heard.</summary>
    public float Range { get; init; } = 18;

    /// <summary>1 is as loud as the file.</summary>
    public float Volume { get; init; } = 0.5f;
}

/// <summary>
/// Weather and time of day of a map. Everything is optional.
/// The limits keep a map from becoming so dark, bright or foggy that nobody can be seen.
/// </summary>
public sealed record MapLight
{
    public const int MaxLamps = 64;
    public const int MaxFires = 8;
    public const int MaxSounds = 8;

    private static readonly JsonSerializerOptions m_Options = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, RespectNullableAnnotations = true };

    /// <summary>Degrees above the horizon.</summary>
    public float SunHeight { get; init; } = 43;

    /// <summary>Direction the light shines to in degrees, 0 is -Z like the direction of a starting point.</summary>
    public float SunYaw { get; init; } = -37;

    public string SunColor { get; init; } = "#ffedd1";
    public float SunEnergy { get; init; } = 1.5f;

    /// <summary>Brightness of the shade.</summary>
    public float Ambient { get; init; } = 0.8f;

    public string ZenithColor { get; init; } = "#2b5499";
    public string HorizonColor { get; init; } = "#b5c4d4";

    /// <summary>A photographed sky for the day instead of the calculated one, or null. See docs/MODS.md for its form.</summary>
    public string? Sky { get; init; }

    /// <summary>How strongly the photographed sky lights the map, 1 is as bright as it looks. Below 1 the shade gets darker.</summary>
    public float SkyLight { get; init; } = 1;

    /// <summary>0 is a clear sky, 1 a closed one.</summary>
    public float Clouds { get; init; } = 0.5f;

    public string HazeColor { get; init; } = "#adb5bf";

    /// <summary>1 is a normal day.</summary>
    public float Haze { get; init; } = 1;

    /// <summary>Puddles and damp places on the ground, 0 is dry and 1 is after heavy rain.</summary>
    public float Wet { get; init; }

    /// <summary>
    /// For a map in winter: snow falls there instead of rain. The number is how much of it comes down in dry weather too, from 0.05 for single
    /// flakes to 1. 0 is a map where it rains.
    /// </summary>
    public float Snow { get; init; }

    public IReadOnlyList<MapLamp> Lamps { get; init; } = [];
    public IReadOnlyList<MapFire> Fires { get; init; } = [];
    public IReadOnlyList<MapSound> Sounds { get; init; } = [];

    /// <summary>
    /// True for a map that lies almost completely inside of a building. Bounced light is then left out at every quality:
    /// hardly any of the sun gets in, so it would only make the rooms darker for those with high quality.
    /// </summary>
    public bool Indoors { get; init; }

    /// <summary>
    /// True if all shadows of the sun shall have equally soft edges. Otherwise they become softer with the distance to what throws them,
    /// which the graphics card has to look for in every point, in a large hall also in all those that never see the sun.
    /// </summary>
    public bool EvenShadows { get; init; }

    /// <summary>True if all lamps turn red and a siren sounds as soon as a charge ticks.</summary>
    public bool RedAlert { get; init; }

    /// <summary>What comes from the sky unless the host wants something else.</summary>
    [JsonConverter(typeof(JsonStringEnumConverter<Weather>))]
    public Weather Weather { get; init; }

    /// <summary>False for places without a sky, where the host cannot order rain either.</summary>
    public bool HasWeather { get; init; } = true;

    /// <summary>False where no sun shines, for example below the sea. Day and night are the same there.</summary>
    [JsonIgnore]
    public bool HasDaylight => SunEnergy > 0;

    /// <summary>True for a map that takes place at night unless the host wants something else.</summary>
    public bool IsNight { get; init; }

    /// <summary>How it looks at night, or null for the usual night.</summary>
    public NightLight? Night { get; init; }

    public static MapLight Read(string map, JsonElement element)
    {
        MapLight light = element.Deserialize<MapLight>(m_Options) ?? new MapLight();
        return light.FindProblem() is string problem ? throw new InvalidDataException($"The light of map '{map}': {problem}.") : light;
    }

    internal static bool IsColor(string color) => color.Length == 7 && color[0] == '#' && color.Skip(1).All(char.IsAsciiHexDigit);

    private string? FindProblem()
    {
        foreach ((string name, float value, float min, float max) in new[]
        {
            ("sunHeight", SunHeight, 8f, 90f), ("sunYaw", SunYaw, -360f, 360f), ("sunEnergy", SunEnergy, 0f, 3f), ("skyLight", SkyLight, 0f, 4f),
            ("ambient", Ambient, 0.4f, 2f), ("clouds", Clouds, 0f, 1f), ("haze", Haze, 0f, 5f), ("wet", Wet, 0f, 1f), ("snow", Snow, 0f, 1f),
        })
        {
            if (!(value >= min && value <= max))
            {
                return string.Create(CultureInfo.InvariantCulture, $"'{name}' must be between {min} and {max}");
            }
        }

        foreach ((string name, string color) in new[] { ("sunColor", SunColor), ("zenithColor", ZenithColor), ("horizonColor", HorizonColor), ("hazeColor", HazeColor) })
        {
            if (!IsColor(color))
            {
                return $"'{name}' must be a color such as #ffcc88";
            }
        }

        if (Fires.Count > MaxFires || Fires.Any(fire => fire.Position.Count != 3 || !fire.Position.All(float.IsFinite) || !(fire.Radius is >= 0.1f and <= 1)))
        {
            return $"'fires' can be up to {MaxFires}, each with a 'position' of three numbers and a 'radius' between 0.1 and 1";
        }

        if (Sounds.Count > MaxSounds || Sounds.Any(sound => sound.Position.Count != 3 || !sound.Position.All(float.IsFinite) || !(sound.Range is >= 1 and <= 60) || !(sound.Volume is >= 0 and <= 1)))
        {
            return $"'sounds' can be up to {MaxSounds}, each with a 'position' of three numbers, a 'range' between 1 and 60 and a 'volume' between 0 and 1";
        }

        return FindProblem(Lamps) ?? (Night?.FindProblem() is string problem ? $"night: {problem}" : null);
    }

    internal static string? FindProblem(IReadOnlyList<MapLamp> lamps) =>
        lamps.Count > MaxLamps ? $"there are {lamps.Count} lamps, {MaxLamps} are possible" : lamps.Select(FindProblem).FirstOrDefault(problem => problem is not null);

    private static string? FindProblem(MapLamp lamp) =>
        lamp.Position.Count != 3 || !lamp.Position.All(float.IsFinite) ? "the 'position' of a lamp needs three numbers"
        : !(lamp.Energy is >= 0 and <= 4) ? "the 'energy' of a lamp must be between 0 and 4"
        : !(lamp.Range is >= 1 and <= 20) ? "the 'range' of a lamp must be between 1 and 20"
        : !IsColor(lamp.Color) ? "the 'color' of a lamp must be a color such as #ffcc88"
        : null;
}
