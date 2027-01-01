using Godot;
using SubnetZero.Core;

namespace SubnetZero.Game;

/// <summary>A night in which no lamp shines. Only torches, shots and explosions show where somebody is.</summary>
public sealed partial class WorldView
{
    /// <summary>At night lamps in rooms are weaker too, otherwise they would be the only bright places.</summary>
    private const float RoomLampsAtNight = 0.6f;

    /// <summary>Just enough to tell a wall from the sky.</summary>
    private const float DarkAmbient = 0.03f;

    private bool m_IsDark;
    private bool m_LampsAreOut;

    /// <summary>What shines at night on this map, with everything off if it is pitch dark.</summary>
    private NightLight NightOfNow
    {
        get
        {
            NightLight usual = m_GameMap?.Light.Night ?? new NightLight();
            return !m_IsDark ? usual : usual with
            {
                MoonEnergy = 0, Ambient = DarkAmbient, ZenithColor = "#010102", HorizonColor = "#020304", HazeColor = "#010102", Clouds = 0.9f, Stars = usual.Stars * 0.1f, Windows = 0,
            };
        }
    }

    private float RoomLampShare => m_IsDark ? 0 : m_IsNight ? RoomLampsAtNight : 1;

    private void ShareRoomLamps()
    {
        for (int i = 0; i < m_LampEnergies.Count; i++)
        {
            m_LampEnergies[i] = m_GameMap!.Light.Lamps[i].Energy * RoomLampShare;
            ShareLampLight(i);
        }
    }

    /// <summary>The glass of the lamps stops glowing, as soon as all of the map is there.</summary>
    private void UpdateLampsOut()
    {
        bool wanted = m_IsDark && m_IsWhole;
        if (m_LampsAreOut == wanted)
        {
            return;
        }

        m_LampsAreOut = wanted;
        m_Rays.LampTint = wanted ? Colors.Black : Colors.White;
        if (wanted)
        {
            FindLampGlass();
            m_LampGlass.ForEach(lamp => lamp.Glass.Emission = Colors.Black);
        }
        else
        {
            PutLampGlassBack();
        }
    }
}
