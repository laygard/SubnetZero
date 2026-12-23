using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace SubnetZero.Core;

/// <summary>
/// Weather and time of day of a map. Everything is optional.
/// The limits keep a map from becoming so dark, bright or foggy that nobody can be seen.
/// </summary>
public sealed record MapLight
{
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

    /// <summary>0 is a clear sky, 1 a closed one.</summary>
    public float Clouds { get; init; } = 0.5f;

    public string HazeColor { get; init; } = "#adb5bf";

    /// <summary>1 is a normal day.</summary>
    public float Haze { get; init; } = 1;

    public static MapLight Read(string map, JsonElement element)
    {
        MapLight light = element.Deserialize<MapLight>(m_Options) ?? new MapLight();
        return light.FindProblem() is string problem ? throw new InvalidDataException($"The light of map '{map}': {problem}.") : light;
    }

    private static bool IsColor(string color) => color.Length == 7 && color[0] == '#' && color.Skip(1).All(char.IsAsciiHexDigit);

    private string? FindProblem()
    {
        foreach ((string name, float value, float min, float max) in new[]
        {
            ("sunHeight", SunHeight, 8f, 90f), ("sunYaw", SunYaw, -360f, 360f), ("sunEnergy", SunEnergy, 0f, 3f),
            ("ambient", Ambient, 0.4f, 2f), ("clouds", Clouds, 0f, 1f), ("haze", Haze, 0f, 5f),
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

        return null;
    }
}
