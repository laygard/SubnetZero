using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace SubnetZero.Core;

public enum WaterPhase : byte
{
    /// <summary>Nothing happens for now.</summary>
    Still = 0,

    /// <summary>It rises in a moment. The siren howls and lamps show the stairs.</summary>
    Warning = 1,
    Rising = 2,
    Draining = 3,
}

/// <summary>The water at one moment.</summary>
/// <param name="Level">Height of the surface.</param>
/// <param name="Speed">Meters per second, positive while it rises.</param>
/// <param name="Next">Seconds until the phase changes. 0 if it stays like this.</param>
public readonly record struct WaterMoment(float Level, float Speed, WaterPhase Phase, float Next);

/// <summary>Water that rises over a map step by step. It covers the whole area, so only the height counts.</summary>
public sealed record WaterPlan
{
    private static readonly JsonSerializerOptions m_Options = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, RespectNullableAnnotations = true };

    /// <summary>Height at the beginning, usually just below the lowest floor.</summary>
    public float Start { get; init; }

    /// <summary>Heights it stops at, from low to high.</summary>
    public IReadOnlyList<float> Steps { get; init; } = [];

    /// <summary>One more step for modes in which nobody comes back during a round. Without it the last place stays dry.</summary>
    public float? Last { get; init; }

    /// <summary>Seconds before the first step.</summary>
    public float Dry { get; init; } = 60;

    /// <summary>Seconds for one step.</summary>
    public float Rise { get; init; } = 40;

    /// <summary>Seconds between two steps.</summary>
    public float Wait { get; init; } = 35;

    /// <summary>Seconds of warning before each step.</summary>
    public float Warn { get; init; } = 15;

    /// <summary>Seconds at the highest step before it drains.</summary>
    public float Stay { get; init; } = 80;

    /// <summary>Seconds for draining, then everything begins again.</summary>
    public float Drain { get; init; } = 60;

    public static WaterPlan Read(string map, JsonElement element)
    {
        WaterPlan plan = element.Deserialize<WaterPlan>(m_Options) ?? new WaterPlan();
        return plan.FindProblem() is string problem ? throw new InvalidDataException($"The water of map '{map}': {problem}.") : plan;
    }

    /// <param name="seconds">Since it began.</param>
    /// <param name="toTheEnd">The mode has no new lives: the last step comes too, and nothing drains.</param>
    public WaterMoment At(double seconds, bool toTheEnd)
    {
        double round = Dry + (Steps.Count * (Rise + Wait)) - Wait + Stay + Drain;
        seconds = Math.Max(0, toTheEnd ? seconds : seconds % round);
        IReadOnlyList<float> steps = toTheEnd && Last is float last ? [.. Steps, last] : Steps;
        float level = Start;
        double begin = Dry;
        foreach (float step in steps)
        {
            if (seconds < begin)
            {
                double left = begin - seconds;
                return left > Warn ? new WaterMoment(level, 0, WaterPhase.Still, (float)(left - Warn)) : new WaterMoment(level, 0, WaterPhase.Warning, (float)left);
            }

            if (seconds < begin + Rise)
            {
                float speed = (step - level) / Rise;
                return new WaterMoment(level + (speed * (float)(seconds - begin)), speed, WaterPhase.Rising, (float)(begin + Rise - seconds));
            }

            level = step;
            begin += Rise + Wait;
        }

        if (toTheEnd)
        {
            return new WaterMoment(level, 0, WaterPhase.Still, 0);
        }

        double drains = round - Drain;
        return seconds < drains ? new WaterMoment(level, 0, WaterPhase.Still, (float)(drains - seconds))
            : new WaterMoment(level + ((Start - level) * (float)((seconds - drains) / Drain)), (Start - level) / Drain, WaterPhase.Draining, (float)(round - seconds));
    }

    private string? FindProblem()
    {
        foreach ((string name, float value, float min) in new[] { ("dry", Dry, 0f), ("rise", Rise, 1f), ("wait", Wait, 0f), ("warn", Warn, 0f), ("stay", Stay, 0f), ("drain", Drain, 1f) })
        {
            if (!(value >= min && value <= 3600))
            {
                return $"'{name}' must be between {min} and 3600";
            }
        }

        float[] all = [Start, .. Steps, .. Last is float last ? new[] { last } : []];
        return Steps.Count is 0 or > 40 ? "'steps' needs 1 to 40 heights"
            : !all.All(value => float.IsFinite(value) && MathF.Abs(value) < 1000) || all.Zip(all.Skip(1)).Any(pair => pair.Second <= pair.First) ? "every step must be higher than the one before"
            : null;
    }
}
