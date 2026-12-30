using System;
using System.Collections.Generic;
using System.Linq;
using SubnetZero.Core;

namespace SubnetZero.Tests;

/// <summary>Number plates: invented, different on every vehicle, and none that Germany does not give out.</summary>
internal static class LicensePlateTests
{
    private static readonly string[] m_Around = ["H", "HI", "PE", "CE", "SHG", "NI", "HM", "HK", "GF"];

    [Test]
    public static void EveryVehicleOfAllMapsHasItsOwnNumber()
    {
        List<LicensePlate> all = [];
        foreach (GameMap map in TestMatch.BaseContent.Maps.Values)
        {
            List<DecorInfo> vehicles = [.. map.Fixtures.Select(fixture => fixture.Type).Concat(map.Scenery.Select(thing => TestMatch.BaseContent.Decor.First(type => type.Id == thing.Type)))];
            Check.That(vehicles.All(type => type.NameKey.StartsWith("vehicle.", StringComparison.Ordinal) == type.Plates is { Count: > 0 }), $"{map.Id}: every vehicle carries plates");
            IReadOnlyList<IReadOnlyCollection<PlateKind>> kinds = [.. vehicles.Select(type => (IReadOnlyCollection<PlateKind>)[.. type.Plates!.Select(plate => plate.Form)])];
            IReadOnlyList<LicensePlate> plates = LicensePlate.Assign(map.Id, kinds);
            Check.That(plates.SequenceEqual(LicensePlate.Assign(map.Id, kinds)), "the same on every computer");
            Check.That(plates.Zip(kinds).All(pair => pair.Second.All(pair.First.Fits)), "short enough for a moped");
            all.AddRange(plates);
        }

        Check.That(all.Count > 40, $"vehicles on the maps: {all.Count}");
        Check.That(all.Distinct().Count() == all.Count, "no number twice, not even on different maps");
        Check.That(all.Select(plate => plate.District).Distinct().Count() >= 7, "from many districts");
    }

    [Test]
    public static void OnlyNumbersThatAnOfficeWouldGiveOut()
    {
        IReadOnlyList<LicensePlate> many = LicensePlate.Assign("test:many", Enumerable.Repeat<IReadOnlyCollection<PlateKind>>([PlateKind.Long], 20_000));
        Check.That(many.All(plate => m_Around.Contains(plate.District)), "from Hanover and around it");
        Check.That(many.All(plate => plate.Letters.Length is 1 or 2 && plate.Letters.All(char.IsAsciiLetterUpper)), "one or two letters");
        Check.That(many.All(plate => int.Parse(plate.Digits) is >= 1 and <= 9999 && plate.Digits[0] != '0'), "a number without a zero in front");
        Check.That(many.All(plate => plate.District.Length + plate.Letters.Length + plate.Digits.Length <= 8), "at most eight signs");
        Check.That(!many.Any(plate => plate.Letters is "HJ" or "KZ" or "NS" or "SA" or "SS" or "AH" or "HH" || plate.District + plate.Letters is "HJ" or "HH"
            || plate.Digits.Contains("88") || plate.Digits.Contains("18") || plate.Digits is "1933" or "1945"), "nothing from the time of the Nazis");
        Check.That(!new LicensePlate("H", "J", "5").IsAllowed && !new LicensePlate("H", "KZ", "123").IsAllowed && !new LicensePlate("PE", "AB", "88").IsAllowed, "these are blocked");
        Check.That(new LicensePlate("SHG", "AB", "123").IsAllowed && !new LicensePlate("SHG", "AB", "1234").IsAllowed, "nine signs are too many");
    }
}
