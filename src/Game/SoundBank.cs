using System;
using System.Collections.Generic;
using Godot;
using SubnetZero.Core;

namespace SubnetZero.Game;

/// <summary>Placeholder sounds, calculated at the start. Real recordings can replace them without other changes.</summary>
public static class SoundBank
{
    private const int MixRate = 32000;
    private const float QuietestDistance = 12;
    private const float LoudestDistance = 140;

    private static readonly Dictionary<string, AudioStreamWav> m_Shots = [];

    public static AudioStreamWav Footstep { get; } = Noise(0.09f, 70, 0.12f, 0.35f, 90, 0.5f, seed: 3);
    public static AudioStreamWav Hit { get; } = Tone(0.05f, 1900, 0.35f);
    public static AudioStreamWav Kill { get; } = Tone(0.16f, 950, 0.45f);
    public static AudioStreamWav Hurt { get; } = Noise(0.12f, 40, 0.1f, 0.6f, 120, 0.8f, seed: 5);
    public static AudioStreamWav Reload { get; } = Noise(0.05f, 90, 0.8f, 0.35f, 0, 0, seed: 7);

    public static AudioStreamWav ShotOf(Weapon weapon)
    {
        if (!m_Shots.TryGetValue(weapon.Id, out AudioStreamWav? sound))
        {
            uint seed = 17;
            foreach (char letter in weapon.Id)
            {
                seed = (seed * 31) + letter;
            }

            m_Shots[weapon.Id] = sound = weapon.Class switch
            {
                WeaponClass.Melee or WeaponClass.Shield => Noise(0.14f, 22, 0.25f, 0.35f, 0, 0, seed),
                WeaponClass.Pistol => Noise(0.28f, 24, 0.55f, 0.8f, 170 - weapon.Damage, 0.6f, seed),
                WeaponClass.Shotgun => Noise(0.5f, 11, 0.35f, 1f, 75, 0.9f, seed),
                WeaponClass.Sniper => Noise(0.8f, 7, 0.45f, 1f, 65, 0.9f, seed),
                WeaponClass.MachineGun => Noise(0.36f, 16, 0.42f, 1f, 105 - weapon.Damage, 0.9f, seed),
                WeaponClass.Smg => Noise(0.18f, 32, 0.6f, 0.75f, 150, 0.5f, seed),
                _ => Noise(0.34f, 19, 0.5f, 0.95f, 125 - weapon.Damage, 0.75f, seed),
            };
        }

        return sound;
    }

    /// <summary>Many weapons at once are louder than the output can be. A limiter turns that down for a moment instead of cutting it off.</summary>
    public static void PrepareOutput()
    {
        if (AudioServer.GetBusEffectCount(0) == 0)
        {
            AudioServer.AddBusEffect(0, new AudioEffectHardLimiter { CeilingDb = -0.5f, Release = 0.12f });
        }
    }

    public static float DistanceOf(Weapon weapon) => Mathf.Lerp(QuietestDistance, LoudestDistance, weapon.Loudness);

    /// <param name="decay">Higher values end the sound faster.</param>
    /// <param name="brightness">0 to 1, how much of the high frequencies stays.</param>
    /// <param name="thump">Frequency of the low hit below the noise.</param>
    private static AudioStreamWav Noise(float seconds, float decay, float brightness, float volume, float thump, float thumpVolume, uint seed)
    {
        var random = new Random((int)seed);
        float smooth = 0;
        double phase = 0;
        return Create(seconds, time =>
        {
            float white = (random.NextSingle() * 2) - 1;
            // The sound gets duller while it fades, like an echo.
            float openness = brightness * MathF.Exp(-time * decay * 0.35f);
            smooth += (white - smooth) * Math.Clamp(openness, 0.02f, 1f);
            phase += Math.Tau * thump * Math.Exp(-time * 9) / MixRate;
            float low = (float)Math.Sin(phase) * thumpVolume * MathF.Exp(-time * decay * 0.6f);
            return Math.Clamp(((smooth * 1.6f) + low) * MathF.Exp(-time * decay), -1, 1) * volume;
        });
    }

    private static AudioStreamWav Tone(float seconds, float frequency, float volume) =>
        Create(seconds, time => MathF.Sin(MathF.Tau * frequency * time) * MathF.Exp(-time * 5 / seconds) * volume);

    private static AudioStreamWav Create(float seconds, Func<float, float> sample)
    {
        int count = (int)(seconds * MixRate);
        byte[] data = new byte[count * 2];
        for (int i = 0; i < count; i++)
        {
            short value = (short)(sample(i / (float)MixRate) * short.MaxValue);
            BitConverter.TryWriteBytes(data.AsSpan(i * 2), value);
        }

        return new AudioStreamWav { Format = AudioStreamWav.FormatEnum.Format16Bits, MixRate = MixRate, Data = data };
    }
}
