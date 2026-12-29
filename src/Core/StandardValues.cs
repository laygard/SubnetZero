using System;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;

namespace SubnetZero.Core;

/// <summary>Compares single settings with those of a fresh installation and takes them back. Everything else stays untouched.</summary>
public static class StandardValues
{
    private const float Tolerance = 0.0001f;

    public static bool IsStandard<T>(T values, T standard, string name)
        where T : class
    {
        PropertyInfo property = PropertyOf<T>(name);
        return (property.GetValue(values), property.GetValue(standard)) switch
        {
            // A slider does not always hit the number exactly.
            (float value, float other) => MathF.Abs(value - other) < Tolerance,
            var (value, other) => Equals(value, other),
        };
    }

    public static void Reset<T>(T values, T standard, string name)
        where T : class
    {
        PropertyInfo property = PropertyOf<T>(name);
        property.SetValue(values, property.GetValue(standard));
    }

    /// <summary>
    /// The setting that is read in a piece of code, for example Volume in "m_Settings.Volume".
    /// Null if there is none or more than one, because then nobody knows what to take back.
    /// </summary>
    public static string? NameIn(string code, string owner)
    {
        string[] names = [.. Regex.Matches(code, $@"\b{Regex.Escape(owner)}\.(\w+)").Select(match => match.Groups[1].Value).Distinct()];
        return names.Length == 1 ? names[0] : null;
    }

    private static PropertyInfo PropertyOf<T>(string name) => typeof(T).GetProperty(name) ?? throw new ArgumentException($"{typeof(T).Name} has no setting {name}");
}
