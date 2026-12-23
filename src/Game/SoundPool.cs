using System;
using Godot;

namespace SubnetZero.Game;

/// <summary>
/// Plays sounds at places of the world with a fixed number of players. If all are busy, the one that has played longest stops:
/// it is only the end of an echo then.
/// </summary>
public sealed partial class SoundPool : Node3D
{
    private const int Voices = 64;

    /// <summary>Level of a sound within its unit size, a little below what the own weapon has.</summary>
    private const float NearDecibel = -5;

    private readonly AudioStreamPlayer3D[] m_Players = new AudioStreamPlayer3D[Voices];
    private readonly double[] m_Started = new double[Voices];
    private double m_Now;

    public SoundPool()
    {
        for (int i = 0; i < Voices; i++)
        {
            m_Players[i] = new AudioStreamPlayer3D
            {
                // By itself the engine makes near sounds up to 3 dB louder than the file. Together with a file close to full scale
                // that is cut off, and all weapons end in the same crackle.
                MaxDb = NearDecibel,
                // Far sounds lose their high frequencies, but not so much that all sound alike.
                AttenuationFilterCutoffHz = 7000,
                AttenuationFilterDb = -14,
            };
            AddChild(m_Players[i]);
        }
    }

    /// <param name="maxDistance">Nothing is heard beyond it.</param>
    /// <param name="volume">1 is normal.</param>
    /// <param name="unit">Up to this distance the sound has its full level, or 0 for a tenth of the largest one.</param>
    public void Play(Vector3 position, AudioStream sound, float maxDistance, float pitch = 1, float volume = 1, float unit = 0)
    {
        int index = Next();
        AudioStreamPlayer3D player = m_Players[index];
        m_Started[index] = m_Now;
        float level = NearDecibel + Mathf.LinearToDb(Mathf.Clamp(volume, 0.001f, 1));
        player.Stream = sound;
        player.Position = position;
        player.MaxDistance = maxDistance;
        player.UnitSize = unit > 0 ? unit : maxDistance / 10;
        player.PitchScale = pitch;
        player.VolumeDb = level;
        player.MaxDb = level;
        player.Play();
    }

    public override void _Process(double delta) => m_Now += delta;

    private int Next()
    {
        int oldest = 0;
        for (int i = 0; i < Voices; i++)
        {
            if (!m_Players[i].Playing)
            {
                return i;
            }

            oldest = m_Started[i] < m_Started[oldest] ? i : oldest;
        }

        return oldest;
    }
}
