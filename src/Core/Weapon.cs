using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace SubnetZero.Core;

[JsonConverter(typeof(JsonStringEnumConverter<WeaponClass>))]
public enum WeaponClass
{
    Pistol,
    Shotgun,
    Smg,
    Rifle,
    Sniper,
    MachineGun,
    Melee,
}

/// <summary>All values of one weapon. Pure data: a normal new weapon needs no code.</summary>
public sealed record Weapon
{
    public required string Id { get; init; }
    public required string NameKey { get; init; }
    public required WeaponClass Class { get; init; }

    /// <summary>1 = primary, 2 = secondary, 3 = melee.</summary>
    public required int Slot { get; init; }

    /// <summary>Digit inside its class in the weapon menu. Never changes, so players can learn it by heart.</summary>
    public required int MenuPosition { get; init; }

    public required int Damage { get; init; }
    public float HeadMultiplier { get; init; } = 4;
    public int Pellets { get; init; } = 1;
    public required float FireRateRpm { get; init; }
    public bool Automatic { get; init; }

    /// <summary>0 means the weapon needs no ammunition.</summary>
    public int Magazine { get; init; }

    public int Reserve { get; init; }
    public float ReloadSeconds { get; init; }
    public required float Range { get; init; }

    /// <summary>Share of the damage that is left after every 25 meters.</summary>
    public float DamageKeptPer25m { get; init; } = 1;

    /// <summary>Thickness of cover a bullet can pass.</summary>
    public float PenetrationMeters { get; init; }

    public float SpeedFactor { get; init; } = 1;

    /// <summary>0 to 1, how far the shot can be heard.</summary>
    public float Loudness { get; init; } = 1;

    // Spread as the radius of a cone in degrees.
    public float SpreadStanding { get; init; }
    public float SpreadRunning { get; init; }
    public float SpreadInAir { get; init; }

    /// <summary>Vertical field of view while aiming, 0 if the weapon has no scope.</summary>
    public float ZoomFov { get; init; }

    public float ZoomSpread { get; init; }
    public float ZoomSpeedFactor { get; init; } = 1;
    public float RecoilRecoveryPerSecond { get; init; } = 8;

    /// <summary>Fixed pattern: total offset in degrees (right, up) after 0, 1, 2 ... shots.</summary>
    public IReadOnlyList<float[]> Recoil { get; init; } = [[0, 0]];

    public bool HasZoom => ZoomFov > 0;

    public int FireIntervalTicks(int tickRate) => Math.Max(1, (int)MathF.Round(60f / FireRateRpm * tickRate));

    /// <summary>Recoil offset in radians (yaw, pitch) for a possibly fractional number of shots.</summary>
    public Vector2 RecoilAt(float shots)
    {
        int index = Math.Clamp((int)shots, 0, Recoil.Count - 1);
        int next = Math.Min(index + 1, Recoil.Count - 1);
        float blend = Math.Clamp(shots - index, 0, 1);
        var offset = Vector2.Lerp(new Vector2(Recoil[index][0], Recoil[index][1]), new Vector2(Recoil[next][0], Recoil[next][1]), blend);
        // Turning right means a smaller yaw.
        return new Vector2(-offset.X, offset.Y) * (MathF.PI / 180f);
    }
}

/// <summary>The weapons of a match. Their position in the list is their number in network packets.</summary>
public sealed class WeaponCatalog
{
    private static readonly JsonSerializerOptions m_JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    };

    private WeaponCatalog(IReadOnlyList<Weapon> all, string hash)
    {
        All = all;
        Hash = hash;
    }

    public static WeaponCatalog BuiltIn { get; } = LoadBuiltIn();

    public IReadOnlyList<Weapon> All { get; }

    /// <summary>Client and server must use the same values, or prediction would drift.</summary>
    public string Hash { get; }

    public Weapon this[int number] => All[number];

    public byte NumberOf(string id)
    {
        for (int i = 0; i < All.Count; i++)
        {
            if (All[i].Id == id)
            {
                return (byte)i;
            }
        }

        throw new ArgumentException($"Unknown weapon '{id}'.", nameof(id));
    }

    /// <summary>Returns the wanted weapon if it exists and fits the slot, otherwise the first one that fits.</summary>
    public byte Fitting(byte wanted, int slot)
    {
        if (wanted < All.Count && All[wanted].Slot == slot)
        {
            return wanted;
        }

        return (byte)All.TakeWhile(weapon => weapon.Slot != slot).Count();
    }

    public static WeaponCatalog Parse(string json)
    {
        List<Weapon> weapons = JsonSerializer.Deserialize<List<Weapon>>(json, m_JsonOptions) ?? [];
        foreach (Weapon weapon in weapons)
        {
            bool valid = weapon is { Slot: >= 1 and <= 3, MenuPosition: >= 1, Damage: > 0, Pellets: >= 1 and <= 32, FireRateRpm: > 0, Range: > 0, Magazine: >= 0, Reserve: >= 0 }
                && weapon.Recoil.Count > 0 && weapon.Recoil.All(step => step.Length == 2);
            if (!valid)
            {
                throw new InvalidDataException($"Weapon '{weapon.Id}' has invalid values.");
            }
        }

        if (weapons.Count is 0 or > byte.MaxValue || weapons.Select(weapon => weapon.Id).Distinct().Count() != weapons.Count)
        {
            throw new InvalidDataException("The weapon list is empty, too long or contains an id twice.");
        }

        for (int slot = 1; slot <= 3; slot++)
        {
            if (weapons.All(weapon => weapon.Slot != slot))
            {
                throw new InvalidDataException($"No weapon for slot {slot}.");
            }
        }

        return new WeaponCatalog(weapons, Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(json))));
    }

    private static WeaponCatalog LoadBuiltIn()
    {
        using Stream stream = typeof(WeaponCatalog).Assembly.GetManifestResourceStream("weapons.json")
            ?? throw new FileNotFoundException("weapons.json");
        using var reader = new StreamReader(stream);
        return Parse(reader.ReadToEnd().Replace("\r\n", "\n"));
    }
}
