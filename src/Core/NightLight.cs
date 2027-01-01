using System.Collections.Generic;
using System.Globalization;

namespace SubnetZero.Core;

/// <summary>Values of the rule "time of day".</summary>
public static class TimeOfDay
{
    public const int AsMap = 0;
    public const int Day = 1;
    public const int Night = 2;
    public const int Random = 3;
}

/// <summary>
/// How a map looks at night. Everything is optional.
/// The lower limits of the light keep players visible in every corner, also far away from the lamps.
/// </summary>
public sealed record NightLight
{
    /// <summary>Degrees above the horizon.</summary>
    public float MoonHeight { get; init; } = 48;

    /// <summary>Direction the light shines to in degrees, or null for the same one as the sun.</summary>
    public float? MoonYaw { get; init; }

    public string MoonColor { get; init; } = "#b8ccff";
    public float MoonEnergy { get; init; } = 0.11f;

    /// <summary>Brightness of the shade.</summary>
    public float Ambient { get; init; } = 0.6f;

    public string ZenithColor { get; init; } = "#04070f";
    public string HorizonColor { get; init; } = "#0b1220";
    public float Clouds { get; init; } = 0.4f;
    public string HazeColor { get; init; } = "#0b1019";
    public float Haze { get; init; } = 0.6f;

    /// <summary>0 for a sky without stars and moon, for example the ceiling of a room, 1 for a clear night.</summary>
    public float Stars { get; init; } = 1;

    /// <summary>Share of the windows with light behind them.</summary>
    public float Windows { get; init; } = 0.12f;

    /// <summary>Hangs lamps on walls wherever there is none close by.</summary>
    public bool AutoLamps { get; init; } = true;

    /// <summary>Lamps that are only on at night, in addition to those of the day.</summary>
    public IReadOnlyList<MapLamp> Lamps { get; init; } = [];

    internal string? FindProblem()
    {
        foreach ((string name, float value, float min, float max) in new[]
        {
            ("moonHeight", MoonHeight, 20f, 90f), ("moonYaw", MoonYaw ?? 0, -360f, 360f), ("moonEnergy", MoonEnergy, 0f, 1f), ("ambient", Ambient, 0.3f, 1f),
            ("clouds", Clouds, 0f, 1f), ("haze", Haze, 0f, 2f), ("stars", Stars, 0f, 1f), ("windows", Windows, 0f, 1f),
        })
        {
            if (!(value >= min && value <= max))
            {
                return string.Create(CultureInfo.InvariantCulture, $"'{name}' must be between {min} and {max}");
            }
        }

        foreach ((string name, string color) in new[] { ("moonColor", MoonColor), ("zenithColor", ZenithColor), ("horizonColor", HorizonColor), ("hazeColor", HazeColor) })
        {
            if (!MapLight.IsColor(color))
            {
                return $"'{name}' must be a color such as #ffcc88";
            }
        }

        return MapLight.FindProblem(Lamps);
    }
}
