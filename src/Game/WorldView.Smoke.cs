using System.Linq;
using Godot;

namespace SubnetZero.Game;

/// <summary>What the smoke of grenades, barrels and explosions has to know about the light of the map.</summary>
public sealed partial class WorldView
{
    private static readonly Vector3[] m_SkyWays = [Vector3.Up, new Vector3(0.8f, 1, 0).Normalized(), new Vector3(-0.8f, 1, 0).Normalized(), new Vector3(0, 1, 0.8f).Normalized(), new Vector3(0, 1, -0.8f).Normalized()];

    private SmokeLight m_SmokeLight;

    /// <summary>From the light that the map has now, without what only the higher qualities calculate.</summary>
    private void KeepLightForSmoke()
    {
        static Vector3 Linear(Color color)
        {
            Color linear = color.SrgbToLinear();
            return new Vector3(linear.R, linear.G, linear.B);
        }

        Vector3 haze = Linear(m_Environment!.FogLightColor);
        // The color of the haze is that of the sky near the ground. Its strength does not count, by night it is nearly black.
        Vector3 even = Linear(m_Environment.AmbientLightColor);
        // By night the even light is stronger than the sky, so that players stay visible. White smoke would shine in it.
        Vector3 sky = (m_IsNight ? even * 0.45f : even.Lerp(haze, 0.6f)) * m_Environment.AmbientLightEnergy;
        m_SmokeLight = new SmokeLight(m_Sun.Basis.Z.Normalized(), Linear(m_Sun.LightColor) * m_Sun.LightEnergy, sky, sky * new Vector3(0.55f, 0.52f, 0.47f));
        EffectMaterials.SetLight(m_SmokeLight);
    }

    /// <summary>For measurements.</summary>
    public void ShowClouds(bool shown) => m_Clouds.ForEach(cloud => cloud.Visible = shown);

    private float SunAt(Vector3 place) => m_Impacts.IsInShade(place, m_Sun.Basis.Z) ? 0 : 1;

    private float OpenSkyAt(Vector3 place) => m_SkyWays.Count(way => !m_Impacts.IsInShade(place, way)) / (float)m_SkyWays.Length;
}
