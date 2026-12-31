using System;

namespace SubnetZero.Core;

/// <summary>What comes from the sky. The server decides, so that everybody sees and hears the same.</summary>
public enum Weather : byte
{
    Dry,
    Rain,

    /// <summary>Heavier rain with lightning and thunder.</summary>
    Storm,
}

/// <summary>Values of the rule "weather". Those from <see cref="Dry"/> to <see cref="Storm"/> are one more than those of <see cref="Weather"/>.</summary>
public static class WeatherChoice
{
    public const int AsMap = 0;
    public const int Dry = 1;
    public const int Rain = 2;
    public const int Storm = 3;
    public const int Random = 4;

    /// <summary>Of 100 matches with random weather so many are dry, and so many of the others have a storm.</summary>
    private const int DryShare = 50;
    private const int StormShare = 20;

    /// <param name="roll">0 to 99.</param>
    public static Weather Throw(int roll) => roll < DryShare ? Weather.Dry : roll < 100 - StormShare ? Weather.Rain : Weather.Storm;

    /// <summary>What a match on a map gets.</summary>
    /// <param name="thrown">What chance has chosen for this match.</param>
    public static Weather Of(int choice, MapLight light, Weather thrown) => !light.HasWeather ? Weather.Dry : choice switch
    {
        AsMap => light.Weather,
        Random => thrown,
        _ => (Weather)Math.Clamp(choice - Dry, 0, (int)Weather.Storm),
    };
}

/// <summary>The same light below closed clouds. It gets softer and greyer, but never so dark that somebody disappears in it.</summary>
public static class RainLight
{
    public static MapLight Of(MapLight light, Weather weather)
    {
        if (weather == Weather.Dry)
        {
            return light;
        }

        bool storm = weather == Weather.Storm;
        NightLight night = light.Night ?? new NightLight();
        return light with
        {
            // The photographed skies are all bright ones.
            Sky = null,
            Clouds = 1,
            SunColor = "#dbe3ea",
            SunEnergy = light.SunEnergy * (storm ? 0.24f : 0.34f),
            // Without a sun the shade is all the light there is.
            Ambient = Math.Min(2, light.Ambient * (storm ? 1.2f : 1.35f)),
            ZenithColor = storm ? "#3f4650" : "#646d77",
            HorizonColor = storm ? "#747d86" : "#99a2a9",
            HazeColor = storm ? "#7b848c" : "#959ea5",
            Haze = Math.Clamp(light.Haze * 2, storm ? 2.2f : 1.8f, 3),
            Night = night with
            {
                Clouds = 1,
                Stars = 0,
                MoonEnergy = night.MoonEnergy * 0.8f,
                Ambient = Math.Min(1, night.Ambient * 1.15f),
                Haze = Math.Min(2, Math.Max(night.Haze * 1.6f, 1)),
            },
        };
    }
}
