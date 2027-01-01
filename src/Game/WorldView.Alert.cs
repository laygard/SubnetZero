using System.Collections.Generic;
using System.Linq;
using Godot;
using SubnetZero.Core;

namespace SubnetZero.Game;

/// <summary>On maps that want it all lamps turn red as long as the charge ticks.</summary>
public sealed partial class WorldView
{
    private const float AlertFadeSeconds = 0.5f;
    // Bright flashes above three in a second are dangerous for some people, therefore far below that.
    private const float AlertPulsesPerSecond = 1.1f;
    private const float AlertBright = 1.75f;
    private const float AlertDark = 0.22f;
    private const float EmergencyMeters = 6.5f;
    private const float EmergencyRest = 0.1f;
    private const float EmergencyDark = 0.3f;
    private const float EmergencyBright = 1.5f;
    // Red carries less light than white, so there has to be more of it to see somebody in dark clothes.
    private static readonly (float Dark, float Bright) m_AlertAmbient = (0.65f, 1);
    private static readonly (float Dark, float Bright) m_EmergencyAmbient = (0.66f, 0.9f);
    private const string RedMaterial = "lamp_red";
    internal const string LampMaterial = "lamp_";

    /// <summary>See the part about the night in docs/MODS.md.</summary>
    private const string NightLampMaterial = "lamp";

    private static readonly Color m_AlertColor = new(1, 0.2f, 0.13f);
    private static readonly Color m_AlertShade = new(1, 0.42f, 0.34f);
    private static readonly Color m_AlertGlass = new(0.3f, 0.12f, 0.1f);

    // The glowing glass of the lamps, with its usual color.
    private readonly List<(MeshInstance3D Mesh, int Surface, Material? Before, StandardMaterial3D Glass, Color Usual)> m_LampGlass = [];
    private float m_Alert;
    private double m_AlertTime;
    private (Color Color, float Sky) m_CalmShade;

    // How far the usual lamps are off, and which of them are left as emergency light.
    private float m_Emergency;
    private readonly HashSet<int> m_EmergencyLamps = [];

    /// <summary>Once for every picture. The lamps turn red and blink. Between two flashes enough light stays to see everybody.</summary>
    /// <param name="emergency">Only every few meters a lamp is left, the others are off.</param>
    public void ShowAlert(bool on, float delta, bool emergency = false)
    {
        if (m_GameMap?.Light.RedAlert != true || (!on && m_Alert <= 0))
        {
            return;
        }

        if (m_Alert <= 0)
        {
            m_AlertTime = 0;
            m_CalmShade = (m_Environment!.AmbientLightColor, m_Environment.AmbientLightSkyContribution);
            FindLampGlass();
            FindEmergencyLamps();
        }

        m_AlertTime += delta;
        m_Alert = Mathf.MoveToward(m_Alert, on ? 1 : 0, delta / AlertFadeSeconds);
        m_Emergency = Mathf.MoveToward(m_Emergency, on && emergency ? 1 : 0, delta / AlertFadeSeconds);
        // Mostly on or off, with short soft edges like a real lamp.
        float wave = Mathf.SmoothStep(-0.45f, 0.45f, Mathf.Sin((float)m_AlertTime * AlertPulsesPerSecond * Mathf.Tau));
        float swell = Mathf.Lerp(1, Mathf.Lerp(AlertDark, AlertBright, wave), m_Alert);
        m_Rays.LampTint = Colors.White.Lerp(m_AlertColor * swell, m_Alert);
        for (int i = 0; i < m_RoomLamps.Count; i++)
        {
            Color color = Color.FromHtml(m_GameMap.Light.Lamps[i].Color).Lerp(m_AlertColor, m_Alert);
            m_RoomLamps[i].LightColor = color;
            // With soft lamps the near ones shine from their whole tube.
            if (m_SoftLamps[i] is AreaLight3D area)
            {
                area.LightColor = color;
            }

            float left = m_EmergencyLamps.Contains(i) ? Mathf.Lerp(EmergencyDark, EmergencyBright, wave) : EmergencyRest;
            m_LampEnergies[i] = m_GameMap.Light.Lamps[i].Energy * RoomLampShare * Mathf.Lerp(swell, left, m_Emergency * m_Alert);
            ShareLampLight(i);
        }

        m_Environment!.AmbientLightEnergy = CalmAmbient * Mathf.Lerp(1, Mathf.Lerp(Mathf.Lerp(m_AlertAmbient.Dark, m_AlertAmbient.Bright, wave), Mathf.Lerp(m_EmergencyAmbient.Dark, m_EmergencyAmbient.Bright, wave), m_Emergency), m_Alert);
        // Walls that no lamp reaches turn red too.
        m_Environment.AmbientLightColor = m_CalmShade.Color.Lerp(m_AlertShade, m_Alert);
        m_Environment.AmbientLightSkyContribution = m_CalmShade.Sky * (1 - m_Alert);

        foreach ((_, _, _, StandardMaterial3D glass, Color usual) in m_LampGlass)
        {
            float shine = glass.ResourceName == RedMaterial ? swell : Mathf.Lerp(swell, EmergencyRest + (EmergencyDark * wave), m_Emergency);
            glass.Emission = usual.Lerp(m_AlertColor * shine, m_Alert);
        }

        if (m_Alert <= 0)
        {
            PutLampGlassBack();
        }
    }

    private void PutLampGlassBack()
    {
        foreach ((MeshInstance3D mesh, int surface, Material? before, _, _) in m_LampGlass.Where(lamp => IsInstanceValid(lamp.Mesh)))
        {
            mesh.SetSurfaceOverrideMaterial(surface, before);
        }

        m_LampGlass.Clear();
    }

    /// <summary>Lamps that are red anyway, and as many others as it takes to have one every few meters on each deck.</summary>
    private void FindEmergencyLamps()
    {
        const float red = 0.9f;
        m_EmergencyLamps.Clear();
        IReadOnlyList<MapLamp> lamps = m_GameMap!.Light.Lamps;
        foreach (int i in Enumerable.Range(0, lamps.Count).OrderBy(i => Color.FromHtml(lamps[i].Color) is { G: < 0.4f, R: > red } ? 0 : 1))
        {
            if (!m_EmergencyLamps.Any(other => m_RoomLamps[other].Position.DistanceTo(m_RoomLamps[i].Position) < EmergencyMeters && Mathf.Abs(m_RoomLamps[other].Position.Y - m_RoomLamps[i].Position.Y) < 2))
            {
                m_EmergencyLamps.Add(i);
            }
        }
    }

    /// <summary>As it is without an alarm, by day or at night.</summary>
    private float CalmAmbient => m_IsNight ? NightOfNow.Ambient * NightAmbient : m_GameMap!.Light.Ambient;

    private void ForgetAlert()
    {
        m_Emergency = 0;
        m_Rays.LampTint = Colors.White;
        m_LampGlass.Clear();
        m_LampsAreOut = false;
        m_Alert = 0;
    }

    private void FindLampGlass()
    {
        foreach (MeshInstance3D mesh in ModAssets.FindAll<MeshInstance3D>(m_Map))
        {
            for (int i = 0; i < (mesh.Mesh?.GetSurfaceCount() ?? 0); i++)
            {
                if (mesh.GetActiveMaterial(i) is StandardMaterial3D usual && (usual.ResourceName == NightLampMaterial || usual.ResourceName.StartsWith(LampMaterial, System.StringComparison.Ordinal)))
                {
                    var glass = (StandardMaterial3D)usual.Duplicate();
                    glass.AlbedoColor = m_AlertGlass;
                    m_LampGlass.Add((mesh, i, mesh.GetSurfaceOverrideMaterial(i), glass, usual.Emission));
                    mesh.SetSurfaceOverrideMaterial(i, glass);
                }
            }
        }
    }
}
