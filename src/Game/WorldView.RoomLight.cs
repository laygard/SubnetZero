using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SubnetZero.Core;

namespace SubnetZero.Game;

/// <summary>
/// Lamps that shine with their whole area, and daylight that comes in through windows. The engine calculates such light for every
/// point of the picture, so only the few nearest ones have it. They take over slowly from the simple light of their lamp, which
/// is always there and keeps the ceiling and far walls as bright as at the lower levels.
/// </summary>
public sealed partial class WorldView
{
    /// <summary>What the area shines, compared to the lamp as a point, and how much of the point it replaces. Measured so that a room is as bright as before.</summary>
    private const float AreaShare = 1.2f;
    private const float PointLoss = 0.35f;
    private const float AreaShadow = 0.9f;

    /// <summary>Glossy floors show both the area and the point behind it, so the area gets less of it.</summary>
    private const float LampSpecular = 0.4f;
    private const float AreaSpecular = 0.25f;

    /// <summary>
    /// For the lamps whose body is not known. A size would be more exact, but the engine then shows a ball of that size in glossy walls,
    /// and one right next to a lamp becomes white.
    /// </summary>
    private const float SoftBlur = 3;
    private const float UsualBlur = 1.5f;

    private const int MostWindows = 3;
    /// <summary>"--window-light 8" tries another strength.</summary>
    private static readonly float m_WindowEnergy = float.TryParse(AutoTest.Argument("--window-light"), System.Globalization.CultureInfo.InvariantCulture, out float energy) ? energy : 5;
    private const float WindowFadeSeconds = 0.7f;

    /// <summary>One for each of <see cref="m_RoomLamps"/>, or null where no body is known.</summary>
    private readonly List<AreaLight3D?> m_SoftLamps = [];

    /// <summary>0 to 1, how far the area has taken over.</summary>
    private readonly List<float> m_SoftShares = [];
    private readonly List<float> m_LampEnergies = [];
    private readonly List<(AreaLight3D Light, float Strength, float Share)> m_Windows = [];
    private readonly List<System.Numerics.Vector3> m_WindowPlaces = [];
    private List<int> m_ShiningWindows = [];
    private float m_UntilWindowChoice;
    private bool m_HasLampShadows;

    private bool HasSoftLamps => HasEverything && m_Graphics[GraphicsParts.SoftLamps] > 0;
    private bool HasWindowLight => HasEverything && m_Graphics[GraphicsParts.SoftLamps] > 1 && !m_IsNight;

    /// <summary>
    /// Areas draw their shadows in a curved way of their own. The engine only prepares the programs for it once a point has used it, otherwise
    /// the picture stops as soon as the first shape gets near such a lamp. So a point that nobody ever sees asks for it.
    /// </summary>
    private void PrepareSoftLamps()
    {
        if (HasSoftLamps)
        {
            Rid point = RenderingServer.OmniLightCreate();
            RenderingServer.LightOmniSetShadowMode(point, RenderingServer.LightOmniShadowMode.DualParaboloid);
            RenderingServer.FreeRid(point);
        }
    }

    private void AddSoftLights(GameMap map, IReadOnlyList<Core.Aabb> bodies)
    {
        m_SoftLamps.Clear();
        m_SoftShares.Clear();
        m_LampEnergies.Clear();
        m_Windows.Clear();
        m_WindowPlaces.Clear();
        m_ShiningWindows = [];
        for (int i = 0; i < m_RoomLamps.Count; i++)
        {
            OmniLight3D lamp = m_RoomLamps[i];
            AreaLight3D? light = null;
            if (RoomLight.BodyOf(m_RoomLampPlaces[i], bodies) is ShiningArea body)
            {
                light = CreateArea(body);
                light.LightColor = lamp.LightColor;
                light.LightSpecular = AreaSpecular;
                light.AreaRange = lamp.OmniRange;
                light.AreaAttenuation = lamp.OmniAttenuation;
                light.LightSize = Mathf.Clamp(Mathf.Sqrt(body.Width * body.Height), 0.25f, 0.6f);
                light.ShadowEnabled = true;
                light.ShadowOpacity = AreaShadow;
                light.ShadowCasterMask = lamp.ShadowCasterMask;
                m_Map.AddChild(light);
            }

            m_SoftLamps.Add(light);
            m_SoftShares.Add(0);
            m_LampEnergies.Add(lamp.LightEnergy);
        }

        ShareRoomLamps();

        foreach (ShiningArea window in RoomLight.Windows(map))
        {
            AreaLight3D light = CreateArea(window);
            float size = Mathf.Max(window.Width, window.Height);
            // No shadow, so it has to end before it reaches the next room.
            light.AreaRange = Mathf.Min(3.5f + (size * 0.8f), 7);
            light.AreaAttenuation = 1;
            light.LightSpecular = 0.3f;
            m_Map.AddChild(light);
            m_Windows.Add((light, Mathf.Sqrt(window.Width * window.Height), 0));
            m_WindowPlaces.Add(window.Center + (window.Way * 0.5f));
        }
    }

    private static AreaLight3D CreateArea(ShiningArea area)
    {
        // It shines along its own -Z.
        Vector3 back = -ToGodot(area.Way), right = ToGodot(area.Right).Normalized();
        return new AreaLight3D
        {
            Transform = new Transform3D(new Basis(right, back.Cross(right), back), ToGodot(area.Center) - (back * 0.02f)),
            AreaSize = new Vector2(area.Width, area.Height),
            LightVolumetricFogEnergy = 0,
            // The point in its lamp already does that.
            LightBakeMode = Light3D.BakeMode.Disabled,
            LightEnergy = 0,
            Visible = false,
        };
    }

    /// <summary>Lets the area of a lamp take over from its point, or the other way round.</summary>
    /// <returns>Whether the lamp has an area now. Its point has no shadows of its own then.</returns>
    private bool ShowSoftLamp(int index, bool wanted, bool isGone, float delta)
    {
        if (m_SoftLamps[index] is not AreaLight3D area)
        {
            float blur = HasSoftLamps ? SoftBlur : UsualBlur;
            if (m_RoomLamps[index].ShadowBlur != blur)
            {
                m_RoomLamps[index].ShadowBlur = blur;
            }

            return false;
        }

        wanted &= HasSoftLamps;
        float before = m_SoftShares[index], share = isGone || !HasSoftLamps ? 0 : Mathf.MoveToward(before, wanted ? 1 : 0, delta / LampFadeSeconds);
        if (share != before)
        {
            m_SoftShares[index] = share;
            float left = 1 - (PointLoss * share);
            // Glossy ceilings only shine because of it, the area looks away from them.
            m_RoomLamps[index].LightSpecular = LampSpecular / left;
            // The light that walls throw back stays the same.
            m_RoomLamps[index].LightIndirectEnergy = 1 / left;
            area.Visible = share > 0;
            ShareLampLight(index);
        }

        return wanted || share > 0;
    }

    /// <summary>Divides the energy of a lamp between its point and its area.</summary>
    private void ShareLampLight(int index)
    {
        float share = m_SoftShares[index];
        m_RoomLamps[index].LightEnergy = m_LampEnergies[index] * (1 - (PointLoss * share));
        if (m_SoftLamps[index] is AreaLight3D area)
        {
            area.LightEnergy = m_LampEnergies[index] * AreaShare * share;
        }
    }

    /// <summary>The nearest windows let the day in.</summary>
    private void UpdateWindows(float delta)
    {
        if (m_Windows.Count == 0 || m_GameMap is null || GetViewport().GetCamera3D() is not Godot.Camera3D camera)
        {
            return;
        }

        m_UntilWindowChoice -= delta;
        if (m_UntilWindowChoice <= 0)
        {
            m_UntilWindowChoice = LampChoiceSeconds;
            m_ShiningWindows = HasWindowLight ? LampChoice.Near(m_GameMap, m_WindowPlaces, ToCore(camera.GlobalPosition), m_ShiningWindows, MostWindows) : [];
        }

        for (int i = 0; i < m_Windows.Count; i++)
        {
            (AreaLight3D light, float strength, float before) = m_Windows[i];
            float share = Mathf.MoveToward(before, m_ShiningWindows.Contains(i) ? 1 : 0, delta / WindowFadeSeconds);
            if (share == before && share == 0)
            {
                continue;
            }

            m_Windows[i] = (light, strength, share);
            // Follows the weather, lightning is seen in rooms as well.
            light.LightColor = m_Environment!.AmbientLightColor.Lerp(m_Environment.FogLightColor, 0.7f);
            light.LightEnergy = m_WindowEnergy * strength * share * m_Environment.AmbientLightEnergy;
            light.Visible = share > 0;
        }
    }
}
