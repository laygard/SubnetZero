using System;
using System.Collections.Generic;
using Godot;
using SubnetZero.Core;

namespace SubnetZero.Game;

/// <summary>What a player hears of the water: the siren, the own strokes, the dull world below the surface and the fight for air.</summary>
public sealed partial class WaterSounds : Node
{
    private const string Siren = "base:assets/sounds/siren.ogg";
    private const float HornVolume = -15;
    private const float HornAlwaysVolume = -20;
    private const string Alarm = "base:assets/sounds/alarm.ogg";
    private const string Below = "base:assets/sounds/underwater.ogg";
    private const string Gasp = "base:assets/sounds/gasp.ogg";
    private const double StrokeSeconds = 0.85;
    private const double ChokeSeconds = 1.5;

    /// <summary>Whoever has used more of the breath gasps at the surface.</summary>
    private const float GaspBelow = 0.6f;
    private const float DullHertz = 620;

    private static readonly string[] m_Strokes = ["base:assets/sounds/swim_1.ogg", "base:assets/sounds/swim_2.ogg", "base:assets/sounds/swim_3.ogg"];
    private static readonly string[] m_Chokes = ["base:assets/sounds/choke_1.ogg", "base:assets/sounds/choke_2.ogg"];
    private static AudioEffectLowPassFilter? m_Dull;

    private readonly AudioStreamPlayer m_Siren = new() { VolumeDb = -7 };
    // Quiet enough that steps and the ticking charge stay audible.
    private readonly AudioStreamPlayer m_Horn = new() { VolumeDb = HornVolume };
    private readonly AudioStreamPlayer m_Below = new() { VolumeDb = -10 };
    private readonly AudioStreamPlayer m_Own = new() { VolumeDb = -5 };
    private double m_NextStroke;
    private double m_NextChoke;
    private float m_LeastAir = 1;
    private WaterPhase m_Phase;
    private bool m_Alert;

    public static IEnumerable<string> Files => [Siren, Alarm, Below, Gasp, .. m_Strokes, .. m_Chokes];

    public override void _Ready()
    {
        AddChild(m_Siren);
        AddChild(m_Horn);
        AddChild(m_Below);
        AddChild(m_Own);
    }

    public override void _ExitTree() => SetDull(false);

    public void Update(ModAssets assets, in PlayerState state, bool alive, bool under, float air, WaterPhase phase, double delta)
    {
        if (phase != m_Phase && phase == WaterPhase.Warning)
        {
            Play(m_Siren, assets.Sound(Siren));
        }

        m_Phase = phase;
        SetDull(under);
        if (under && !m_Below.Playing)
        {
            Play(m_Below, assets.Sound(Below));
        }
        else if (!under && m_Below.Playing)
        {
            m_Below.Stop();
        }

        (m_NextStroke, m_NextChoke) = (m_NextStroke - delta, m_NextChoke - delta);
        if (!alive)
        {
            m_LeastAir = 1;
            return;
        }

        bool below = state.HeadUnderWater;
        m_LeastAir = below ? MathF.Min(m_LeastAir, air) : m_LeastAir;
        if (!below && m_LeastAir < 1)
        {
            if (m_LeastAir < GaspBelow)
            {
                Play(m_Own, assets.Sound(Gasp));
                m_NextStroke = 0.6;
            }

            m_LeastAir = 1;
        }

        if (below && air <= 0)
        {
            if (m_NextChoke <= 0)
            {
                m_NextChoke = ChokeSeconds;
                Play(m_Own, assets.AnyOf(m_Chokes));
            }
        }
        else if (state.Swims && m_NextStroke <= 0 && state.Velocity.Length() > 0.9f)
        {
            m_NextStroke = StrokeSeconds;
            Play(m_Own, assets.AnyOf(m_Strokes));
        }
    }

    /// <summary>On a map whose lamps turn red the horn sounds again and again until the alarm is over.</summary>
    public void SoundAlert(ModAssets assets, bool on, bool always)
    {
        // For a whole match it stays behind steps and shots.
        m_Horn.VolumeDb = always ? HornAlwaysVolume : HornVolume;
        if (on && !m_Alert)
        {
            if (assets.Sound(Alarm) is AudioStreamOggVorbis horn)
            {
                horn.Loop = true;
                Play(m_Horn, horn);
            }
        }
        else if (!on && m_Alert)
        {
            m_Horn.Stop();
        }

        m_Alert = on;
    }

    private static void Play(AudioStreamPlayer player, AudioStream? sound)
    {
        if (sound is not null)
        {
            player.Stream = sound;
            player.Play();
        }
    }

    /// <summary>Water swallows everything high.</summary>
    private static void SetDull(bool dull)
    {
        if (m_Dull is null)
        {
            if (!dull)
            {
                return;
            }

            m_Dull = new AudioEffectLowPassFilter { CutoffHz = DullHertz, Resonance = 0.4f };
            AudioServer.AddBusEffect(0, m_Dull, 0);
        }

        AudioServer.SetBusEffectEnabled(0, 0, dull);
    }
}
