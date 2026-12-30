using System.Collections.Generic;
using System.Linq;
using SubnetZero.Core;

namespace SubnetZero.Tests;

public static class GraphicsTests
{
    [Test]
    public static void EveryPartHasALevelForEveryQuality()
    {
        GraphicsPart[] parts = [.. GraphicsParts.All];
        Check.That(parts.Select(part => part.Id).Distinct().Count() == parts.Length, "the same id twice");
        foreach (GraphicsPart part in parts)
        {
            Check.That(part.Presets.Length == GraphicsParts.Qualities && part.Names.Length >= 2, $"{part.Id}: wrong number of levels");
            Check.That(part.Presets.All(level => level >= 0 && level < part.Names.Length), $"{part.Id}: level without a name");
            Check.That(part.Presets.SequenceEqual(part.Presets.Order()), $"{part.Id}: a higher quality has less");
        }
    }

    [Test]
    public static void SingleSettingsLieAboveTheQuality()
    {
        var medium = new GraphicsChoice(1);
        Check.That(!medium.IsAdjusted && medium[GraphicsParts.Grass] == 1 && medium[GraphicsParts.Reflections] == 0, "wrong start");
        GraphicsChoice changed = medium.With(GraphicsParts.Grass, 0).With(GraphicsParts.Upscaling, 2);
        Check.That(changed.IsAdjusted && changed[GraphicsParts.Grass] == 0 && changed[GraphicsParts.Shadows] == 1 && changed.SmoothsItself, "change not used");
        Check.That(changed.With(GraphicsParts.Grass, 1).Changes.Count == 1, "the level of the quality is not a change");

        GraphicsChoice high = changed.WithQuality(2);
        Check.That(!high.IsAdjusted && high[GraphicsParts.Grass] == 2, "another quality takes back the changes");
        Check.That(high[GraphicsParts.Upscaling] == 2, "a chosen upscaling stays");
    }

    [Test]
    public static void HighQualityComesWithUpscalingUntilThePlayerDecides()
    {
        var high = new GraphicsChoice(2);
        Check.That(high.SmoothsItself && GraphicsParts.ScaleOf(high[GraphicsParts.Scale]) == 1, "not at full resolution");
        Check.That(!new GraphicsChoice(1).SmoothsItself && !new GraphicsChoice(0).SmoothsItself, "lower qualities stay as they were");
        GraphicsChoice without = high.With(GraphicsParts.Upscaling, 0);
        Check.That(!without.SmoothsItself && !without.WithQuality(1).WithQuality(3).SmoothsItself && !without.Repaired().SmoothsItself, "switched on again");
        Check.That(GraphicsParts.ScaleOf(high.With(GraphicsParts.Upscaling, 1)[GraphicsParts.Scale]) < 1, "FSR 1 without an effect");
    }

    [Test]
    public static void DamagedGraphicsSettingsAreRepaired()
    {
        GraphicsChoice repaired = new GraphicsChoice(9, new Dictionary<string, int> { ["grass"] = -4, ["shadows"] = 99, ["unknown"] = 1 }).Repaired();
        Check.That(repaired.Quality == 3 && repaired[GraphicsParts.Grass] == 0 && repaired[GraphicsParts.Shadows] == 3, "wrong levels");
        Check.That(repaired.Changes.Keys.SequenceEqual(["grass"]), $"left: {string.Join(", ", repaired.Changes.Keys)}");
    }

    [Test]
    public static void UpscalingGetsSharperWithEveryStep()
    {
        float[] scales = [.. Enumerable.Range(0, GraphicsParts.Scale.Names.Length).Select(GraphicsParts.ScaleOf)];
        Check.That(scales.SequenceEqual(scales.Order()) && scales[0] == 0.5f && scales[^1] == 1, "wrong order");
    }
}
