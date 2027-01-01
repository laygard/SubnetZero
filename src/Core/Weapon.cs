using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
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
    Grenade,
    Special,
}

[JsonConverter(typeof(JsonStringEnumConverter<GrenadeEffect>))]
public enum GrenadeEffect
{
    Explosion,
    Flash,
    Smoke,

    /// <summary>Burns on the ground for a while. The damage of the weapon is meant per second.</summary>
    Fire,

    /// <summary>Sounds like the weapon of the one who threw it.</summary>
    Decoy,
}

/// <summary>How a shot looks. The effect of the shot does not depend on it.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<ShotLook>))]
public enum ShotLook
{
    Bullet,

    /// <summary>Neither flash nor trail.</summary>
    Hidden,
    Flame,
    Spark,
    Confetti,
    Paint,

    /// <summary>A cord that lashes out to the place of the hit and comes back.</summary>
    Whip,
}

/// <summary>What a thrown weapon does.</summary>
public sealed record GrenadeInfo
{
    public required GrenadeEffect Effect { get; init; }
    public float FuseSeconds { get; init; } = 1.6f;
    public float ThrowSpeed { get; init; } = 17;

    /// <summary>Meters around the grenade where it has an effect. The damage is that of the weapon.</summary>
    public required float Radius { get; init; }

    /// <summary>For smoke, fire, decoys and for the longest possible flash.</summary>
    public float DurationSeconds { get; init; }

    /// <summary>Stays at the first wall or player it touches.</summary>
    public bool Sticky { get; init; }
}

/// <summary>For weapons whose shots need time to arrive and fall on their way.</summary>
public sealed record ProjectileInfo
{
    public required float Speed { get; init; }

    /// <summary>Share of the normal gravity.</summary>
    public float Gravity { get; init; } = 1;

    /// <summary>Explodes with this radius on contact. 0 hurts only the player that is hit.</summary>
    public float Radius { get; init; }

    /// <summary>Reference to a model file.</summary>
    public string? Model { get; init; }

    /// <summary>Ids of grenades that can be fired instead of the usual shot. The key for the fire mode changes between them.</summary>
    public IReadOnlyList<string> Loads { get; init; } = [];
}

/// <summary>Whoever is hit goes on burning for a moment.</summary>
public sealed record BurnInfo
{
    public required float DamagePerSecond { get; init; }
    public required float Seconds { get; init; }
}

/// <summary>All values of one weapon. Pure data: a normal new weapon needs no code.</summary>
public sealed record Weapon
{
    public required string Id { get; init; }
    public required string NameKey { get; init; }
    public required WeaponClass Class { get; init; }

    /// <summary>1 = primary, 2 = secondary, 3 = melee, 4 = grenades. Different grenades can be carried together.</summary>
    public required int Slot { get; init; }

    /// <summary>Used by everybody who has not chosen a weapon for this slot.</summary>
    public bool Default { get; init; }

    /// <summary>Digit inside its class in the weapon menu. Never changes, so players can learn it by heart.</summary>
    public required int MenuPosition { get; init; }

    public required int Damage { get; init; }

    /// <summary>Share of the damage that passes armor.</summary>
    public float ArmorPenetration { get; init; } = 0.75f;

    public int Price { get; init; }

    /// <summary>Money for a kill, if it differs from the rule of the mode.</summary>
    public int? KillReward { get; init; }

    /// <summary>Only for weapons that are thrown.</summary>
    public GrenadeInfo? Grenade { get; init; }

    /// <summary>Only for weapons that shoot something slower than a bullet.</summary>
    public ProjectileInfo? Projectile { get; init; }

    public BurnInfo? Burn { get; init; }

    /// <summary>Only for shields. They are in slot 1, and the weapon itself is a blow with them.</summary>
    public ShieldInfo? Shield { get; init; }

    /// <summary>Weapons of slot 2 and 3 that need both hands cannot be used together with a shield.</summary>
    public bool TwoHanded { get; init; }

    /// <summary>The trigger has to be held this long before the first shot.</summary>
    public float SpinUpSeconds { get; init; }

    public ShotLook Look { get; init; }

    /// <summary>Not meant seriously. Only available in modes that allow such weapons.</summary>
    public bool Party { get; init; }

    /// <summary>Hardly does any damage, its use is another one. Bots do not take it, and Gun Game leaves it out.</summary>
    public bool Harmless { get; init; }

    /// <summary>Only for scripts, which give it to somebody. Nobody can choose or buy it.</summary>
    public bool Reserved { get; init; }

    /// <summary>"attackers" or "defenders" if only one side can buy it, null for both. Everybody can pick it up.</summary>
    public string? Side { get; init; }

    /// <summary>Weapon that the other side gets for this one when a loadout is bought.</summary>
    public string? Counterpart { get; init; }

    public float HeadMultiplier { get; init; } = 4;
    public int Pellets { get; init; } = 1;
    public required float FireRateRpm { get; init; }
    public bool Automatic { get; init; }

    /// <summary>Shots for one pull of the trigger. FireRateRpm then counts the pause after the last of them.</summary>
    public int Burst { get; init; } = 1;

    /// <summary>Rate of fire inside a burst.</summary>
    public float BurstRpm { get; init; } = 900;

    /// <summary>0 means the weapon needs no ammunition.</summary>
    public int Magazine { get; init; }

    public int Reserve { get; init; }
    public float ReloadSeconds { get; init; }
    public required float Range { get; init; }

    /// <summary>Share of the damage that is left after every 25 meters.</summary>
    public float DamageKeptPer25m { get; init; } = 1;

    /// <summary>
    /// Pairs of meters and share of the damage. In between it changes evenly, before the first and after the last pair it stays the same.
    /// Takes the place of <see cref="DamageKeptPer25m"/>.
    /// </summary>
    public IReadOnlyList<float[]>? DamageFalloff { get; init; }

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

    /// <summary>How quickly the view comes back after the last shot: 8 needs about 0.4 seconds, 4 about twice as long.</summary>
    public float RecoilRecoveryPerSecond { get; init; } = 8;

    /// <summary>Time after a shot before the return starts.</summary>
    public float? RecoilHoldSeconds { get; init; }

    /// <summary>Random part of every kick as a share of its step in the pattern.</summary>
    public float? RecoilRandom { get; init; }

    /// <summary>Degrees of additional spread for every shot of a long burst.</summary>
    public float? BloomPerShot { get; init; }

    public float? BloomMax { get; init; }

    /// <summary>Fixed pattern: total offset in degrees (right, up) after 0, 1, 2 ... shots.</summary>
    public IReadOnlyList<float[]> Recoil { get; init; } = [[0, 0]];

    /// <summary>The first one is active in a new weapon. Without a list they follow from "automatic" and "burst".</summary>
    public IReadOnlyList<FireMode>? FireModes { get; init; }

    public AimInfo? Aim { get; init; }

    public WeaponCycle Cycle { get; init; }

    public ReloadStyle ReloadStyle { get; init; }

    /// <summary>What flies out of the weapon.</summary>
    public CaseKind? Cases { get; init; }

    public SwingStyle Swing { get; init; }

    /// <summary>Size of the fire at the muzzle, 1 is that of a rifle.</summary>
    public float? Flash { get; init; }

    /// <summary>Reference to a model file, or null for a placeholder.</summary>
    public string? Model { get; init; }

    /// <summary>
    /// Sound files for "shot", "shot_far", "reload", "dry", "spin_up" and "spin_down". Several files for the same sound are used in turn.
    /// In JSON a single file can be written without a list.
    /// </summary>
    [JsonConverter(typeof(SoundFilesConverter))]
    public IReadOnlyDictionary<string, IReadOnlyList<string>> Sounds { get; init; } = new Dictionary<string, IReadOnlyList<string>>();

    /// <summary>Share of the damage that is left at a distance.</summary>
    public float DamageShareAt(float meters)
    {
        if (DamageFalloff is not { Count: > 0 } falloff)
        {
            return MathF.Pow(DamageKeptPer25m, meters / 25);
        }

        if (meters <= falloff[0][0])
        {
            return falloff[0][1];
        }

        for (int i = 1; i < falloff.Count; i++)
        {
            if (meters < falloff[i][0])
            {
                float way = (meters - falloff[i - 1][0]) / (falloff[i][0] - falloff[i - 1][0]);
                return falloff[i - 1][1] + ((falloff[i][1] - falloff[i - 1][1]) * way);
            }
        }

        return falloff[^1][1];
    }

    /// <summary>From here on less than half of the damage is left. Endless for weapons that never lose so much.</summary>
    [JsonIgnore]
    public float HalfDamageMeters
    {
        get
        {
            for (float meters = 1; meters <= Range; meters++)
            {
                if (DamageShareAt(meters) < 0.5f)
                {
                    return meters;
                }
            }

            return float.PositiveInfinity;
        }
    }

    [JsonIgnore]
    public bool HasValidFalloff => DamageFalloff is null || (DamageFalloff.Count is >= 1 and <= 16
        && DamageFalloff.All(point => point is { Length: 2 } && point[0] >= 0 && point[1] is > 0 and <= 1)
        && DamageFalloff.Skip(1).Zip(DamageFalloff, (next, point) => next[0] > point[0] && next[1] <= point[1]).All(right => right));

    [JsonIgnore]
    public bool IsGrenade => Grenade is not null;

    /// <summary>Takes the place of the knife and flies. The magazine is the number that is carried, afterwards the usual knife is back.</summary>
    [JsonIgnore]
    public bool IsThrown => Slot == 3 && Projectile is not null;

    [JsonIgnore]
    public bool HasZoom => ZoomFov > 0;

    /// <summary>Aims over its sights. Weapons with a scope use <see cref="HasZoom"/>.</summary>
    [JsonIgnore]
    public bool CanAim => !HasZoom && !IsGrenade && Shield is null && Slot != 3 && Aim?.Enabled != false;

    /// <summary>The scope has a glass of its own, so the weapon stays in the picture while aiming.</summary>
    [JsonIgnore]
    public bool HasLens => HasZoom && Aim?.Lens > 0;

    [JsonIgnore]
    public float AimFov => Aim?.Fov ?? WeaponDefaults.AimFov(Class);

    [JsonIgnore]
    public float AimSpreadFactor => Aim?.SpreadFactor ?? WeaponDefaults.AimSpread(Class);

    [JsonIgnore]
    public float AimSpeedFactor => Aim?.SpeedFactor ?? WeaponDefaults.AimSpeed(Class);

    [JsonIgnore]
    public float AimSeconds => Aim?.Seconds ?? WeaponDefaults.AimSeconds(Class);

    /// <summary>What the player can choose from, never empty.</summary>
    [JsonIgnore]
    /// <summary>How many positions the lever has, for fire modes or for kinds of ammunition.</summary>
    public int ModeCount => Projectile is { Loads.Count: > 0 } launcher ? launcher.Loads.Count + 1 : Modes.Count;

    public IReadOnlyList<FireMode> Modes => FireModes is { Count: > 0 } ? FireModes : WeaponDefaults.FireModes(this);

    [JsonIgnore]
    public float RecoilHold => RecoilHoldSeconds ?? WeaponDefaults.RecoilHold(Class);

    [JsonIgnore]
    public float RecoilShake => RecoilRandom ?? WeaponDefaults.RecoilRandom(Class);

    [JsonIgnore]
    public float BloomEachShot => BloomPerShot ?? WeaponDefaults.Bloom(Class).PerShot;

    [JsonIgnore]
    public float MostBloom => BloomMax ?? WeaponDefaults.Bloom(Class).Most;

    [JsonIgnore]
    public CaseKind CaseKind => Cases ?? WeaponDefaults.Cases(this);

    [JsonIgnore]
    public float FlashSize => Flash ?? WeaponDefaults.Flash(this);

    /// <summary>What a new one has besides the magazine. For a shield it is what the glass endures.</summary>
    [JsonIgnore]
    public short FullReserve => (short)(Shield?.WindowHealth ?? Reserve);

    public int FireIntervalTicks(int tickRate) => Ticks(FireRateRpm, tickRate);

    public int SpinUpTicks(int tickRate) => (int)MathF.Ceiling(SpinUpSeconds * tickRate);

    public int BurstIntervalTicks(int tickRate) => Ticks(BurstRpm, tickRate);

    private static int Ticks(float rpm, int tickRate) => Math.Max(1, (int)MathF.Round(60f / rpm * tickRate));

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

/// <summary>Reads both { "shot": "a.wav" } and { "shot": ["a.wav", "b.wav"] }.</summary>
public sealed class SoundFilesConverter : JsonConverter<IReadOnlyDictionary<string, IReadOnlyList<string>>>
{
    public override IReadOnlyDictionary<string, IReadOnlyList<string>> Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.StartObject)
        {
            throw new JsonException("'sounds' needs names and files.");
        }

        var sounds = new Dictionary<string, IReadOnlyList<string>>();
        while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
        {
            string name = reader.GetString()!;
            reader.Read();
            var files = new List<string>();
            if (reader.TokenType == JsonTokenType.StartArray)
            {
                while (reader.Read() && reader.TokenType != JsonTokenType.EndArray)
                {
                    files.Add(ReadFile(ref reader, name));
                }
            }
            else if (reader.TokenType != JsonTokenType.Null)
            {
                files.Add(ReadFile(ref reader, name));
            }

            sounds[name] = files;
        }

        return sounds;
    }

    public override void Write(Utf8JsonWriter writer, IReadOnlyDictionary<string, IReadOnlyList<string>> value, JsonSerializerOptions options)
    {
        writer.WriteStartObject();
        foreach ((string name, IReadOnlyList<string> files) in value)
        {
            writer.WriteStartArray(name);
            foreach (string file in files)
            {
                writer.WriteStringValue(file);
            }

            writer.WriteEndArray();
        }

        writer.WriteEndObject();
    }

    private static string ReadFile(ref Utf8JsonReader reader, string name) =>
        reader.TokenType == JsonTokenType.String ? reader.GetString()! : throw new JsonException($"The sound '{name}' needs a file or a list of files.");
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

    private WeaponCatalog(IReadOnlyList<Weapon> all)
    {
        All = all;
    }

    public IReadOnlyList<Weapon> All { get; }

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

        Weapon fallback = All.FirstOrDefault(weapon => weapon.Slot == slot && weapon.Default) ?? All.First(weapon => weapon.Slot == slot);
        return NumberOf(fallback.Id);
    }

    public static WeaponCatalog Parse(string json)
    {
        List<Weapon> weapons = JsonSerializer.Deserialize<List<Weapon>>(json, m_JsonOptions) ?? [];
        foreach (Weapon weapon in weapons)
        {
            bool valid = weapon is { Slot: >= 1 and <= 4, HeadMultiplier: > 0, DamageKeptPer25m: > 0 and <= 1, SpeedFactor: > 0, MenuPosition: >= 1, Damage: >= 0, ArmorPenetration: >= 0 and <= 1, Price: >= 0, Pellets: >= 1 and <= 32, Burst: >= 1 and <= 20, BurstRpm: > 0, FireRateRpm: > 0, Range: > 0, Magazine: >= 0, Reserve: >= 0 }
                && weapon is { SpinUpSeconds: >= 0 and <= 10 } && weapon.Projectile is null or { Speed: > 0 and <= 200, Radius: >= 0 and <= 50 } && weapon.Burn is null or { DamagePerSecond: >= 0, Seconds: >= 0 and <= 60 }
                && weapon.Grenade is null or { Radius: >= 0 and <= 100, FuseSeconds: >= 0, DurationSeconds: >= 0 and <= 300 }
                && weapon.Shield is null or { IsValid: true } && (weapon.Shield is null || weapon is { Slot: 1, Magazine: 0, Projectile: null, Grenade: null })
                && weapon.HasValidFalloff
                && weapon.Side is null or "attackers" or "defenders"
                && weapon is { RecoilRecoveryPerSecond: > 0 and <= 100, RecoilHoldSeconds: null or (>= 0 and <= 5), RecoilRandom: null or (>= 0 and <= 2), BloomPerShot: null or (>= 0 and <= 10), BloomMax: null or (>= 0 and <= 20), Flash: null or (>= 0 and <= 5) }
                && weapon.Aim is null or { Fov: null or (>= 10 and <= 90), SpreadFactor: null or (>= 0 and <= 1), SpeedFactor: null or (> 0 and <= 1), Seconds: null or (>= 0 and <= 2), Sight: null or { Length: 3 }, Eye: null or (>= 0.03f and <= 1), Rise: >= 0 and <= 0.1f, Lens: null or (>= 0.003f and <= 0.1f) }
                && (weapon.FireModes is null || (weapon.FireModes.Count > 0 && weapon.FireModes.Distinct().Count() == weapon.FireModes.Count && (weapon.Burst > 1 || !weapon.FireModes.Contains(FireMode.Burst))))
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

        foreach (Weapon weapon in weapons.Where(weapon => weapon.Counterpart is not null))
        {
            Weapon? other = weapons.FirstOrDefault(candidate => candidate.Id == weapon.Counterpart);
            if (weapon.Side is null || other is null || other.Slot != weapon.Slot || other.Side == weapon.Side)
            {
                throw new InvalidDataException($"Weapon '{weapon.Id}' cannot have '{weapon.Counterpart}' as counterpart: it needs a side, and the other one the same slot and not the same side.");
            }
        }

        foreach (Weapon launcher in weapons.Where(weapon => weapon.Projectile is not null))
        {
            string? unfit = launcher.Projectile!.Loads.FirstOrDefault(id => weapons.FirstOrDefault(weapon => weapon.Id == id)?.Grenade is null or { Effect: GrenadeEffect.Decoy });
            if (unfit is not null || launcher.Projectile.Loads.Count > 8)
            {
                throw new InvalidDataException($"Weapon '{launcher.Id}' cannot be loaded with '{unfit}'.");
            }
        }

        for (int slot = 1; slot <= 3; slot++)
        {
            if (weapons.All(weapon => weapon.Slot != slot))
            {
                throw new InvalidDataException($"No weapon for slot {slot}.");
            }
        }

        return new WeaponCatalog(weapons);
    }
}
