using System.Collections.Generic;
using Godot;
using SubnetZero.Core;

namespace SubnetZero.Game;

/// <summary>Rain and storm: closed clouds, wet ground, drops, lightning. The same for everybody, only the number of drops is a matter of quality.</summary>
public sealed partial class WorldView
{
    private const float FlashSun = 1.5f;
    private const float FlashShade = 0.8f;

    /// <summary>How soft the shadows of the sun are, and those below closed clouds.</summary>
    private const float SunBlur = 1.2f;
    private const float CloudBlur = 3;

    /// <summary>For <see cref="MapLight.EvenShadows"/>.</summary>
    private const float EvenBlur = 1.6f;
    private const float EvenNormalBias = 0.8f;
    private const float UsualNormalBias = 2;

    private static readonly Color m_FlashColor = new(0.8f, 0.87f, 1);

    private readonly RainView m_RainView = new();
    private readonly RainSounds m_RainSounds = new();
    private Weather m_Weather;
    private RainCover? m_Cover;

    /// <summary>What the lightning adds to, see <see cref="KeepCalmLight"/>.</summary>
    private (float Sun, Color SunColor, float Shade) m_CalmLight;
    private float m_FlashLight;

    /// <summary>Files for automatic tests and for loading ahead.</summary>
    public static IEnumerable<string> RainFiles => RainSounds.Files;

    /// <summary>Time of the server, see <see cref="Net.GameClient.WorldSeconds"/>.</summary>
    public double WorldSeconds { get; set; }

    /// <summary>Above 0 on a map in winter, see <see cref="MapLight.Snow"/>.</summary>
    private float Snow => m_GameMap?.Light.Snow ?? 0;

    /// <summary>Snow falls without lightning.</summary>
    private bool HasLightning => m_Weather == Weather.Storm && Snow == 0;

    private bool HasSoftSun => m_GameMap?.Light.EvenShadows == true || (m_Weather != Weather.Dry && !Rain.Without("shadows"));

    /// <summary>The light of the map as the weather makes it.</summary>
    private MapLight LightOfNow => Rain.Without("sky") ? RainLight.Of(m_GameMap?.Light ?? new MapLight(), m_Weather) with { Sky = m_GameMap?.Light.Sky } : RainLight.Of(m_GameMap?.Light ?? new MapLight(), m_Weather);

    /// <summary>Can change at any time. Nothing happens if it is already like that.</summary>
    public void SetWeather(Weather weather)
    {
        if (m_Weather == weather)
        {
            return;
        }

        m_Weather = weather;
        Rain.Set(weather, Snow > 0);
        if (m_GameMap is not null)
        {
            SetLight();
        }

        ShowRain();
    }

    private void UseCover(RainCover cover)
    {
        m_Cover = cover;
        Rain.SetCover(cover);
        // The next map can lie in winter.
        Rain.Set(m_Weather, Snow > 0);
        ShowRain();
    }

    /// <summary>Drops have no color, they carry the light of the sky.</summary>
    private void ShowRain() => m_RainView.Show(m_Weather, Snow, m_IsDark ? new Color(0.01f, 0.012f, 0.015f) : m_IsNight ? new Color(0.06f, 0.075f, 0.1f) : m_Weather == Weather.Storm ? new Color(0.5f, 0.54f, 0.58f) : new Color(0.62f, 0.66f, 0.69f));

    /// <summary>After everything that sets the light of the map.</summary>
    private void KeepCalmLight()
    {
        m_CalmLight = (m_Sun.LightEnergy, m_Sun.LightColor, m_Environment!.AmbientLightEnergy);
        m_FlashLight = 0;
    }

    private void UpdateRain(float delta)
    {
        if (m_Assets is not null)
        {
            m_RainSounds.Update(m_Assets, m_Cover, m_Weather, Snow, Eye, WorldSeconds, Settings.RainVolume, delta);
        }

        if (m_Environment is null || (!HasLightning && m_FlashLight == 0))
        {
            return;
        }

        Lightning flash = StormPlan.Around(WorldSeconds);
        float light = HasLightning ? flash.At(WorldSeconds, calm: m_Graphics[GraphicsParts.Lightning] == 0) : 0;
        light = light < 0.004f ? 0 : light;
        if (light == m_FlashLight)
        {
            return;
        }

        m_FlashLight = light;
        Rain.Flash(flash, light);
        // The sun or the moon lends its shadows, so no room gets light through its walls.
        m_Sun.LightEnergy = m_CalmLight.Sun + (light * FlashSun);
        m_Sun.LightColor = m_CalmLight.SunColor.Lerp(m_FlashColor, Mathf.Min(1, light * 1.5f));
        m_Environment.AmbientLightEnergy = m_CalmLight.Shade + (light * FlashShade);
    }
}
