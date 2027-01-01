using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SubnetZero.Core;

namespace SubnetZero.Game;

/// <summary>Water that rises over the whole map, how it looks from below, and the lamps that show the way up.</summary>
public sealed partial class WorldView
{
    /// <summary>Zones of the map with this name say where a red lamp hangs, usually above a stair.</summary>
    private const string AlarmZone = "alarm";

    /// <summary>Only lamps near the surface are lit, so there are never too many lights at once.</summary>
    private const float AlarmBelow = 1.5f;
    private const float AlarmAbove = 9.5f;
    private const float AlarmTurnsPerSecond = 0.9f;
    private const float EyeGap = 0.07f;
    private const float WaterFog = 0.1f;

    private static readonly Color m_WaterHaze = new(0.11f, 0.31f, 0.3f);

    /// <summary>The haze alone leaves the own hands and near walls as they are in dry air.</summary>
    private static readonly Color m_TintBelow = new(0.62f, 1, 0.95f);

    private static readonly Color m_Veil = new(0.12f, 0.42f, 0.4f, 0.14f);

    /// <summary>What the surface mirrors inside of a building, by day and at night.</summary>
    private static readonly Color m_RoomByDay = new(0.6f, 0.74f, 0.74f);
    private static readonly Color m_RoomAtNight = new(0.27f, 0.33f, 0.37f);

    /// <summary>Only for the own hands, which are nearly black below the surface otherwise.</summary>
    private readonly OmniLight3D m_HandLight = new() { LightColor = new Color(0.75f, 1, 0.96f), LightEnergy = 1.1f, LightSpecular = 0.2f, OmniRange = 2.5f, OmniAttenuation = 0.6f, LightCullMask = ViewLayer, LightVolumetricFogEnergy = 0, Visible = false };
    private readonly CanvasLayer m_WaterTint = CreateTint();
    private MeshInstance3D? m_Flood;
    private readonly List<(OmniLight3D Light, StandardMaterial3D Glass)> m_Alarms = [];
    private (Color Color, float Density, float Scatter, float Sky)? m_DryAir;
    private double m_AlarmTime;

    /// <summary>Whether the camera is below the surface.</summary>
    public bool IsUnderWater => m_DryAir is not null;

    private void BuildFlood(GameMap map, ModAssets assets, SurfaceMap surfaces)
    {
        m_Flood = null;
        m_Alarms.Clear();
        surfaces.Flood = null;
        assets.Water.SetMurk(map.Water is null ? 0 : 1);
        if (map.Water is null)
        {
            return;
        }

        var size = new Vector2(map.EdgeMax.X - map.EdgeMin.X, map.EdgeMax.Z - map.EdgeMin.Z);
        m_Flood = new MeshInstance3D
        {
            Mesh = new PlaneMesh { Size = size },
            Position = new Vector3((map.EdgeMin.X + map.EdgeMax.X) / 2, map.Water.Start, (map.EdgeMin.Z + map.EdgeMax.Z) / 2),
            MaterialOverride = assets.Water.Material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        m_Map.AddChild(m_Flood);
        ShowRoom(map);
        foreach (MapZone zone in map.Zones.Where(zone => zone.Name == AlarmZone))
        {
            var glass = new StandardMaterial3D { AlbedoColor = new Color(0.45f, 0.03f, 0.02f), Roughness = 0.25f, EmissionEnabled = true, Emission = new Color(1, 0.08f, 0.03f), EmissionEnergyMultiplier = 0 };
            Vector3 place = ToGodot((zone.Bounds.Min + zone.Bounds.Max) / 2);
            var light = new OmniLight3D { Position = place, LightColor = new Color(1, 0.12f, 0.06f), OmniRange = 7, OmniAttenuation = 1.1f, LightEnergy = 0, Visible = false };
            m_Map.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.07f, BottomRadius = 0.09f, Height = 0.16f, RadialSegments = 20, Rings = 1 }, Position = place, MaterialOverride = glass });
            m_Map.AddChild(light);
            m_Alarms.Add((light, glass));
        }
    }

    /// <summary>Once for every picture.</summary>
    /// <param name="level">Height of the surface. Not finite on maps without water.</param>
    /// <param name="eye">Where the picture is seen from.</param>
    public void ShowFlood(float level, WaterPhase phase, Vector3 eye, float delta)
    {
        bool exists = m_Flood is not null && float.IsFinite(level);
        if (m_MapModel is not null)
        {
            m_MapModel.Surfaces.Flood = exists ? level : null;
        }

        if (m_Flood is not null)
        {
            m_Flood.Visible = exists;
            // Right at the eye the camera would cut the surface open. It jumps over that small gap.
            float gap = eye.Y - level;
            float shown = MathF.Abs(gap) < EyeGap ? eye.Y - (gap < 0 ? -EyeGap : EyeGap) : level;
            m_Flood.Position = m_Flood.Position with { Y = exists ? shown : m_Flood.Position.Y };
        }

        ShowAir(exists && eye.Y < level);
        m_HandLight.Position = eye;
        ShowAlarm(exists && phase is WaterPhase.Warning or WaterPhase.Rising, level, delta);
    }

    /// <summary>Below the surface everything disappears in a green haze after a few meters.</summary>
    private void ShowAir(bool under)
    {
        if (m_Environment is null || under == IsUnderWater)
        {
            return;
        }

        m_WaterTint.Visible = m_HandLight.Visible = under;
        if (under)
        {
            m_DryAir = (m_Environment.FogLightColor, m_Environment.FogDensity, m_Environment.FogSunScatter, m_Environment.FogSkyAffect);
            (m_Environment.FogLightColor, m_Environment.FogDensity, m_Environment.FogSunScatter, m_Environment.FogSkyAffect) = (m_WaterHaze, WaterFog, 0, 1);
        }
        else
        {
            (m_Environment.FogLightColor, m_Environment.FogDensity, m_Environment.FogSunScatter, m_Environment.FogSkyAffect) = m_DryAir!.Value;
            m_DryAir = null;
        }
    }

    private static CanvasLayer CreateTint()
    {
        // Below the display, and before the picture gets its last touch.
        var layer = new CanvasLayer { Layer = -2, Visible = false };
        var area = new ColorRect { Color = m_TintBelow, MouseFilter = Control.MouseFilterEnum.Ignore, Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Mul, LightMode = CanvasItemMaterial.LightModeEnum.Unshaded } };
        area.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        layer.AddChild(area);
        // What is in the water between the eye and a dark thing makes it brighter.
        var veil = new ColorRect { Color = m_Veil, MouseFilter = Control.MouseFilterEnum.Ignore };
        veil.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        layer.AddChild(veil);
        return layer;
    }

    private void ShowRoom(GameMap map) => m_Flood?.SetInstanceShaderParameter("room", map.Light.Indoors ? m_IsDark ? Colors.Black : m_IsNight ? m_RoomAtNight : m_RoomByDay : new Color(0, 0, 0, 0));

    private void ShowAlarm(bool on, float level, float delta)
    {
        m_AlarmTime += delta;
        for (int i = 0; i < m_Alarms.Count; i++)
        {
            (OmniLight3D light, StandardMaterial3D glass) = m_Alarms[i];
            bool lit = on && light.Position.Y > level - AlarmBelow && light.Position.Y < level + AlarmAbove;
            if (!lit && !light.Visible)
            {
                continue;
            }

            // Like a mirror that turns around a bulb.
            float strength = lit ? 0.25f + (0.75f * Mathf.Pow(0.5f + (0.5f * Mathf.Sin(((float)m_AlarmTime * AlarmTurnsPerSecond * Mathf.Tau) + (i * 0.8f))), 3)) : 0;
            light.Visible = lit;
            light.LightEnergy = strength * 3.2f;
            glass.EmissionEnergyMultiplier = strength * 6;
        }
    }
}
