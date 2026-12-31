using System.Collections.Generic;
using Godot;

namespace SubnetZero.Game;

/// <summary>On maps that want it all lamps turn red as long as the charge ticks.</summary>
public sealed partial class WorldView
{
    private const float AlertFadeSeconds = 0.5f;
    private const float AlertPulsesPerSecond = 0.7f;
    private const string LampMaterial = "lamp_";

    private static readonly Color m_AlertColor = new(1, 0.2f, 0.13f);

    // The glowing glass of the lamps, with its usual color.
    private readonly List<(MeshInstance3D Mesh, int Surface, Material? Before, StandardMaterial3D Glass, Color Usual)> m_LampGlass = [];
    private float m_Alert;
    private double m_AlertTime;

    /// <summary>Once for every picture. Changes the color and lets the light swell, but never makes it darker than usual.</summary>
    public void ShowAlert(bool on, float delta)
    {
        if (m_GameMap?.Light.RedAlert != true || (!on && m_Alert <= 0))
        {
            return;
        }

        if (m_Alert <= 0)
        {
            m_AlertTime = 0;
            FindLampGlass();
        }

        m_AlertTime += delta;
        m_Alert = Mathf.MoveToward(m_Alert, on ? 1 : 0, delta / AlertFadeSeconds);
        float swell = 1 + (m_Alert * (0.45f - (0.35f * Mathf.Cos((float)m_AlertTime * AlertPulsesPerSecond * Mathf.Tau))));
        for (int i = 0; i < m_RoomLamps.Count; i++)
        {
            m_RoomLamps[i].LightColor = Color.FromHtml(m_GameMap.Light.Lamps[i].Color).Lerp(m_AlertColor, m_Alert);
            m_RoomLamps[i].LightEnergy = m_GameMap.Light.Lamps[i].Energy * swell;
        }

        foreach ((_, _, _, StandardMaterial3D glass, Color usual) in m_LampGlass)
        {
            glass.Emission = usual.Lerp(m_AlertColor, m_Alert);
        }

        if (m_Alert <= 0)
        {
            foreach ((MeshInstance3D mesh, int surface, Material? before, _, _) in m_LampGlass)
            {
                mesh.SetSurfaceOverrideMaterial(surface, before);
            }

            m_LampGlass.Clear();
        }
    }

    private void ForgetAlert()
    {
        m_LampGlass.Clear();
        m_Alert = 0;
    }

    private void FindLampGlass()
    {
        foreach (MeshInstance3D mesh in ModAssets.FindAll<MeshInstance3D>(m_Map))
        {
            for (int i = 0; i < (mesh.Mesh?.GetSurfaceCount() ?? 0); i++)
            {
                if (mesh.GetActiveMaterial(i) is StandardMaterial3D usual && usual.ResourceName.StartsWith(LampMaterial, System.StringComparison.Ordinal))
                {
                    var glass = (StandardMaterial3D)usual.Duplicate();
                    m_LampGlass.Add((mesh, i, mesh.GetSurfaceOverrideMaterial(i), glass, usual.Emission));
                    mesh.SetSurfaceOverrideMaterial(i, glass);
                }
            }
        }
    }
}
