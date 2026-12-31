using System;
using System.Collections.Generic;
using Godot;
using SubnetZero.Core;

namespace SubnetZero.Game;

/// <summary>Rain in the open and on the roof above, and thunder as long after the lightning as its way takes.</summary>
public sealed partial class RainSounds : Node
{
    private const string Open = "base:assets/sounds/rain_open.ogg";
    private const string Heavy = "base:assets/sounds/rain_heavy.ogg";
    private const string Roof = "base:assets/sounds/rain_roof.ogg";

    private const string Wind = "base:assets/sounds/wind_winter.ogg";
    private const string Blizzard = "base:assets/sounds/wind_blizzard.ogg";

    /// <summary>Quiet enough that steps behind a corner are still heard.</summary>
    private const float RainDecibel = -14;
    private const float ThunderDecibel = -5;

    /// <summary>What comes in from outside through doors and windows.</summary>
    private const float LeastInside = 0.16f;
    private const float NearMeters = 1500;
    private const float FadeSeconds = 0.8f;

    private static readonly string[] m_Near = ["base:assets/sounds/thunder_near_1.ogg", "base:assets/sounds/thunder_near_2.ogg", "base:assets/sounds/thunder_near_3.ogg"];
    private static readonly string[] m_Far = ["base:assets/sounds/thunder_far_1.ogg", "base:assets/sounds/thunder_far_2.ogg", "base:assets/sounds/thunder_far_3.ogg"];

    private readonly AudioStreamPlayer m_OpenRain = new();
    private readonly AudioStreamPlayer m_RoofRain = new();
    private readonly AudioStreamPlayer m_Thunder = new() { MaxPolyphony = 3 };
    private float m_OpenLevel;
    private float m_RoofLevel;
    private Weather m_Weather;
    private bool m_Snows;
    private long m_Heard = long.MinValue;

    public static IEnumerable<string> Files => [Open, Heavy, Roof, Wind, Blizzard, .. m_Near, .. m_Far];

    public override void _Ready()
    {
        AddChild(m_OpenRain);
        AddChild(m_RoofRain);
        AddChild(m_Thunder);
    }

    /// <param name="snow">See <see cref="MapLight.Snow"/>. Snow makes no sound, but the wind that brings it does.</param>
    /// <param name="ear">Where the picture is seen from.</param>
    /// <param name="second">See <see cref="Net.GameClient.WorldSeconds"/>.</param>
    /// <param name="volume">0 to 1, chosen by the player.</param>
    public void Update(ModAssets assets, RainCover? cover, Weather weather, float snow, Vector3 ear, double second, float volume, float delta)
    {
        bool snows = snow > 0;
        if ((weather == Weather.Dry && !snows) || cover is null)
        {
            if (m_Weather != Weather.Dry || m_Snows)
            {
                m_Snows = false;
                m_Weather = Weather.Dry;
                (m_OpenLevel, m_RoofLevel) = (0, 0);
                foreach (AudioStreamPlayer player in (AudioStreamPlayer[])[m_OpenRain, m_RoofRain, m_Thunder])
                {
                    player.Stop();
                }
            }

            return;
        }

        if (m_Weather != weather || m_Snows != snows)
        {
            (m_Weather, m_Snows) = (weather, snows);
            Start(m_OpenRain, assets.Sound(snows ? weather == Weather.Storm ? Blizzard : Wind : weather == Weather.Storm ? Heavy : Open));
            Start(m_RoofRain, snows ? null : assets.Sound(Roof));
        }

        System.Numerics.Vector3 place = WorldView.ToCore(ear);
        float open = cover.ShareAround(place);
        // On the roof right above it drums, but not through three floors.
        float above = cover.HeightAt(ear.X, ear.Z) - ear.Y;
        float roof = above is > 0.35f and < 12 ? Mathf.Clamp(1.25f - (above / 11), 0.25f, 1) : 0;
        float step = delta / FadeSeconds;
        m_OpenLevel = Mathf.MoveToward(m_OpenLevel, Mathf.Lerp(LeastInside, 1, open), step);
        m_RoofLevel = Mathf.MoveToward(m_RoofLevel, roof * (weather == Weather.Storm ? 1 : 0.7f), step);
        SetLevel(m_OpenRain, m_OpenLevel * volume * (snows && weather == Weather.Dry ? 0.5f : 1), RainDecibel);
        SetLevel(m_RoofRain, m_RoofLevel * volume, RainDecibel);
        if (weather == Weather.Storm && !snows)
        {
            PlayThunder(assets, second, volume * Mathf.Lerp(0.6f, 1, open));
        }
    }

    private void PlayThunder(ModAssets assets, double second, float volume)
    {
        long now = (long)Math.Floor(second / StormPlan.Span);
        // The sound of one far away arrives in the next span.
        for (long number = now - 1; number <= now; number++)
        {
            Lightning flash = StormPlan.Of(number);
            double since = second - flash.Second - flash.Delay;
            if (number <= m_Heard || since is < 0 or > 0.6)
            {
                continue;
            }

            m_Heard = number;
            string[] files = flash.Meters < NearMeters ? m_Near : m_Far;
            if (volume > 0.001f && assets.Sound(files[(int)(flash.Shape * files.Length) % files.Length]) is AudioStream sound)
            {
                float level = volume * (flash.Meters < NearMeters ? 1.1f - (flash.Meters / NearMeters * 0.45f) : 0.8f - (flash.Meters / 4200 * 0.4f));
                m_Thunder.Stream = sound;
                m_Thunder.PitchScale = 0.92f + (flash.Shape * 7 % 1 * 0.14f);
                SetLevel(m_Thunder, level, ThunderDecibel);
                m_Thunder.Play();
            }
        }
    }

    private static void Start(AudioStreamPlayer player, AudioStream? sound)
    {
        if (sound is AudioStreamOggVorbis recording)
        {
            recording.Loop = true;
        }

        player.Stream = sound;
        if (sound is not null)
        {
            player.Play();
        }
    }

    private static void SetLevel(AudioStreamPlayer player, float level, float decibel) => player.VolumeDb = level < 0.001f ? -80 : decibel + Mathf.LinearToDb(level);
}
