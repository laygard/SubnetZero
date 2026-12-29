using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using SubnetZero.Core;
using SubnetZero.ModApi;

namespace SubnetZero.DedicatedServer;

internal sealed record RuleValue(string Name, double Value, double Default, double Min, double Max);

/// <summary>
/// Finds out names, defaults and limits of all settings from the places where they are defined,
/// so that nothing has to be written down here a second time.
/// </summary>
internal static class RuleBook
{
    private static readonly GameSettings m_Default = new();

    /// <summary>These only count when the server starts.</summary>
    private static readonly string[] m_Fixed = [nameof(GameSettings.TickRate), nameof(GameSettings.SnapshotEveryTicks), nameof(GameSettings.MaxRewindSeconds)];

    public static IReadOnlyList<PropertyInfo> GameProperties { get; } = typeof(GameSettings).GetProperties(BindingFlags.Public | BindingFlags.Instance);

    /// <summary>Some rules exist under two names: "maxHealth" in the settings is the same as "max_health" in the rules.</summary>
    public static IReadOnlyDictionary<string, SettingInfo> RuleOfProperty { get; } = FindTwins();

    public static bool IsFixed(PropertyInfo property) => m_Fixed.Contains(property.Name);

    public static bool IsNumber(PropertyInfo property) => property.PropertyType == typeof(int) || property.PropertyType == typeof(float) || property.PropertyType == typeof(bool);

    public static double Number(PropertyInfo property, GameSettings settings) => Convert.ToDouble(property.GetValue(settings), CultureInfo.InvariantCulture);

    public static GameSettings With(GameSettings settings, PropertyInfo property, object value)
    {
        GameSettings copy = settings with { };
        property.SetValue(copy, value);
        return copy;
    }

    // Without the casts the compiler would turn whole numbers into float.
    public static object ToType(double value, Type type) => type == typeof(bool) ? value >= 0.5
        : type == typeof(int) ? (object)(int)Math.Clamp(Math.Round(value), int.MinValue, int.MaxValue) : (object)(float)value;

    /// <summary>The range the game accepts. Asks the check of the game itself by trying the extremes.</summary>
    public static (double Min, double Max) Limits(PropertyInfo property, GameSettings settings)
    {
        if (property.PropertyType == typeof(bool))
        {
            return (0, 1);
        }

        if (RuleOfProperty.TryGetValue(property.Name, out SettingInfo? rule))
        {
            return (rule.Min, rule.Max);
        }

        double extreme = property.PropertyType == typeof(int) ? int.MaxValue : float.MaxValue;
        double At(double value) => Number(property, With(settings, property, ToType(value, property.PropertyType)).Sanitized());
        return (At(-extreme), At(extreme));
    }

    /// <summary>Everything that can be changed while the server is running, with the values that count from the next round on.</summary>
    public static IReadOnlyList<RuleValue> List(GameSettings settings, GameModeInfo mode)
    {
        var result = new List<RuleValue>();
        foreach (SettingInfo rule in mode.CommonRules.Concat(mode.Settings))
        {
            PropertyInfo? twin = GameProperties.FirstOrDefault(property => RuleOfProperty.GetValueOrDefault(property.Name)?.Id == rule.Id);
            double standard = twin is null || Number(twin, settings) == Number(twin, m_Default) ? rule.Default : Number(twin, settings);
            result.Add(new RuleValue(rule.Id, settings.Rules.GetValueOrDefault(rule.Id, standard), rule.Default, rule.Min, rule.Max));
        }

        foreach (PropertyInfo property in GameProperties.Where(property => IsNumber(property) && !IsFixed(property) && !RuleOfProperty.ContainsKey(property.Name)))
        {
            (double min, double max) = Limits(property, settings);
            result.Add(new RuleValue(ConfigReader.NameOf(property), Number(property, settings), Number(property, m_Default), min, max));
        }

        return result;
    }

    /// <summary>Settings with one changed value. The value has to be inside of the limits.</summary>
    public static GameSettings Change(GameSettings settings, string name, double value)
    {
        if (GameProperties.FirstOrDefault(property => ConfigReader.NameOf(property) == name) is PropertyInfo property)
        {
            return With(settings, property, ToType(value, property.PropertyType));
        }

        return settings with { Rules = new Dictionary<string, double>(settings.Rules) { [name] = value } };
    }

    private static Dictionary<string, SettingInfo> FindTwins()
    {
        var twins = new Dictionary<string, SettingInfo>();
        foreach (SettingInfo rule in CommonRules.All)
        {
            GameSettings changed = CommonRules.Apply(m_Default, new Dictionary<string, double> { [rule.Id] = rule.Max });
            if (GameProperties.FirstOrDefault(property => IsNumber(property) && Number(property, changed) != Number(property, m_Default)) is PropertyInfo property)
            {
                twins[property.Name] = rule;
            }
        }

        return twins;
    }
}
