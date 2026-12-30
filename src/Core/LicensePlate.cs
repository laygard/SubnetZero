using System;
using System.Collections.Generic;
using System.Linq;

namespace SubnetZero.Core;

/// <summary>Form of a number plate.</summary>
public enum PlateKind
{
    /// <summary>One line, for cars and lorries.</summary>
    Long,

    /// <summary>Two lines of small signs, for tractors.</summary>
    Small,

    /// <summary>Two lines and nearly square, for motorcycles and mopeds.</summary>
    Bike,
}

/// <summary>
/// An invented German number, such as H AB 123, from Hanover or one of the districts around it. The same vehicle on the same map
/// gets the same one on every computer, without a byte in the network.
/// </summary>
/// <param name="District">Where the vehicle is registered.</param>
/// <param name="Letters">One or two.</param>
/// <param name="Digits">One to four, never with a zero in front.</param>
public readonly record struct LicensePlate(string District, string Letters, string Digits)
{
    /// <summary>
    /// Region of Hanover (H), then the districts that touch it: Hildesheim, Peine, Celle, Schaumburg, Nienburg, Hameln-Pyrmont,
    /// Heidekreis and Gifhorn. The number says how many of 100 vehicles come from there.
    /// </summary>
    public static IReadOnlyList<(string Code, int Share)> Districts { get; } =
        [("H", 34), ("HI", 12), ("PE", 10), ("CE", 9), ("SHG", 9), ("NI", 9), ("HM", 9), ("HK", 4), ("GF", 4)];

    // Not given out in Lower Saxony or elsewhere in Germany because of the time of the Nazis, and what neo-Nazis use instead.
    private static readonly HashSet<string> m_BlockedLetters = ["HJ", "KZ", "NS", "SA", "SS", "SD", "AH", "HH", "IS", "NN", "WP", "BH", "RH", "JG", "HG"];
    private static readonly string[] m_BlockedDigits = ["14", "18", "28", "88", "33", "1312", "1919", "1939", "1945", "444", "420"];

    // District and letters read together
    private static readonly string[] m_BlockedWords = ["HJ", "KZ", "NSD", "HITL", "HIMM", "NIG", "NIX", "PENI", "PEDO", "CEKZ", "HISS", "HASS", "HUR", "HIV", "GFKZ"];

    private static readonly string m_Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ";

    public override string ToString() => $"{District} {Letters} {Digits}";

    /// <summary>Whether an office would give it out, apart from the question whether somebody already has it.</summary>
    public bool IsAllowed
    {
        get
        {
            string word = District + Letters, digits = Digits;
            return Letters.Length is 1 or 2 && Digits.Length is >= 1 and <= 4 && Digits[0] != '0' && word.Length + Digits.Length <= 8
                && !m_BlockedLetters.Contains(Letters) && !m_BlockedLetters.Contains(word)
                && !m_BlockedWords.Any(blocked => word.Contains(blocked, StringComparison.Ordinal))
                && !m_BlockedDigits.Any(blocked => digits.Contains(blocked, StringComparison.Ordinal));
        }
    }

    /// <summary>Whether it is short enough for this form.</summary>
    public bool Fits(PlateKind kind) => kind switch
    {
        PlateKind.Bike => District.Length <= 2 && Letters.Length + Digits.Length <= 4,
        PlateKind.Small => Letters.Length + Digits.Length <= 5,
        _ => true,
    };

    /// <summary>One number for every vehicle of a map, all different.</summary>
    /// <param name="mapId">Decides which ones.</param>
    /// <param name="vehicles">The forms of the plates of every vehicle, in the order of the map.</param>
    public static IReadOnlyList<LicensePlate> Assign(string mapId, IEnumerable<IReadOnlyCollection<PlateKind>> vehicles)
    {
        // Not GetHashCode: it is another one in every process.
        uint state = 2166136261;
        foreach (char sign in mapId)
        {
            state = (state ^ sign) * 16777619;
        }

        List<LicensePlate> plates = [];
        HashSet<LicensePlate> used = [];
        foreach (IReadOnlyCollection<PlateKind> kinds in vehicles)
        {
            LicensePlate plate;
            do
            {
                plate = Invent(ref state);
            }
            while (!plate.IsAllowed || !kinds.All(plate.Fits) || !used.Add(plate));

            plates.Add(plate);
        }

        return plates;
    }

    private static LicensePlate Invent(ref uint state)
    {
        int share = Next(ref state, Districts.Sum(district => district.Share)), place = 0;
        while (share >= Districts[place].Share)
        {
            share -= Districts[place++].Share;
        }

        // Most have two letters and three or four digits.
        string letters = "";
        for (int i = Next(ref state, 6) == 0 ? 1 : 2; i > 0; i--)
        {
            letters += m_Alphabet[Next(ref state, m_Alphabet.Length)];
        }

        (int low, int high) = Next(ref state, 10) switch { 0 => (1, 10), 1 or 2 => (10, 100), < 7 => (100, 1000), _ => (1000, 10000) };
        return new LicensePlate(Districts[place].Code, letters, (low + Next(ref state, high - low)).ToString(System.Globalization.CultureInfo.InvariantCulture));
    }

    /// <summary>A number from 0 up to, but not including, the limit (splitmix).</summary>
    private static int Next(ref uint state, int limit)
    {
        state += 0x9E3779B9;
        uint value = (state ^ (state >> 16)) * 0x85EBCA6B;
        value = (value ^ (value >> 13)) * 0xC2B2AE35;
        return (int)((value ^ (value >> 16)) % (uint)limit);
    }
}
