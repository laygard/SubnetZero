using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;
using SubnetZero.Core;

namespace SubnetZero.Game;

/// <summary>
/// Moon, stars, lamps and lit windows. Every quality level gets the same moon, the same light in the shade and the same lamps,
/// because nobody may see more in the dark than others.
/// </summary>
public sealed partial class WorldView
{
    private const float LampShadowOpacity = 0.8f;
    private const float LampFadeSeconds = 0.5f;
    private const float LampChoiceSeconds = 0.15f;
    private readonly List<OmniLight3D> m_RoomLamps = [];
    private readonly List<System.Numerics.Vector3> m_RoomLampPlaces = [];

    /// <summary>Indices of those that throw shadows now.</summary>
    private List<int> m_ShadowLamps = [];
    private int m_MostLampShadows;

    /// <summary>When each of them got its shadows.</summary>
    private readonly Dictionary<int, double> m_LampsSince = [];
    private float m_UntilLampChoice;

    private const float DaySkyShare = 0.55f;
    private const float DayContrast = 1.12f;
    private const float DayCorners = 2.8f;
    private const float NightCorners = 1.4f;
    private const float BouncedCorners = 1.2f;
    private const float BouncedEnergy = 3.5f;
    private const float FillEnergy = 0.35f;

    /// <summary>Up to this even light of a map, bounced light is bright enough as it is.</summary>
    private const float UsualAmbient = 1.25f;
    private const float NightFlashRange = 9;

    /// <summary>The model of the map, for its lamps and windows.</summary>
    private ModAssets.MapModel? m_MapModel;
    private Node3D? m_NightThings;
    private readonly List<OmniLight3D> m_NightLamps = [];

    /// <summary>Weak light of the sky against the direction of the sun, which goes everywhere and throws no shadow.</summary>
    private readonly DirectionalLight3D m_Fill = new()
    {
        LightColor = new Color(0.78f, 0.87f, 1), LightSpecular = 0, LightVolumetricFogEnergy = 0, LightBakeMode = Light3D.BakeMode.Disabled, ShadowEnabled = false, Visible = false, SkyMode = DirectionalLight3D.SkyModeEnum.LightOnly,
    };
    private const float NightAmbient = 0.5f;
    private bool m_IsNight;
    private GraphicsChoice m_Graphics = new(1);

    /// <summary>Spray has no shade of its own, by moonlight it would shine.</summary>
    private float WaterLight => m_IsDark ? 0.02f : m_IsNight ? 0.14f : 1;

    /// <summary>Can change at any time. Nothing happens if it is already like that.</summary>
    /// <param name="dark">Without any lamp, see <see cref="NightOfNow"/>.</param>
    public void SetNight(bool night, bool dark = false)
    {
        if (m_IsNight == night && m_IsDark == dark)
        {
            return;
        }

        (m_IsNight, m_IsDark) = (night, dark);
        MuzzleFlash.Range = night ? NightFlashRange : MuzzleFlash.DayRange;
        if (m_GameMap is not null)
        {
            SetLight();
            SetBouncedLight();
            ShowRain();
            ShowRoom(m_GameMap);
            ShowNightThings();
            ShareRoomLamps();
        }
    }

    /// <summary>Bounced light replaces the even light of the shade and would leave rooms black at night, but only for those with high quality.</summary>
    private void SetBouncedLight()
    {
        bool bounced = m_Graphics[GraphicsParts.BouncedLight] > 0 && m_RayShares.Z <= 0 && !m_IsNight && m_GameMap?.Light.Indoors != true;
        m_Environment!.SdfgiEnabled = bounced;
        MapLight light = LightOfNow;
        GlassMaterials.SetReflection(bounced, Color.FromHtml(light.HazeColor), Color.FromHtml(light.ZenithColor), light.Clouds);
        // Little of it gets into narrow lanes. Without help nobody could be seen in their shade, while others with a lower quality see everything.
        // A map with a low sun asks for more light in its shade, and this has to give it, because the even light has no effect here.
        float shade = Mathf.Max(1, light.Ambient / UsualAmbient);
        m_Environment.SdfgiEnergy = BouncedEnergy * shade;
        m_Environment.SsaoIntensity = m_IsNight ? NightCorners : bounced ? BouncedCorners : DayCorners;
        m_Fill.Visible = bounced;
        m_Fill.LightEnergy = FillEnergy * shade;
        m_Fill.Rotation = new Vector3(Mathf.DegToRad(-50), m_Sun.Rotation.Y + Mathf.Pi, 0);
    }

    /// <summary>The sun becomes the moon, so shadows stay as soft and reach as far as by day.</summary>
    private void SetNightLight(MapLight light)
    {
        NightLight night = NightOfNow;
        m_Sun.RotationDegrees = new Vector3(-night.MoonHeight, night.MoonYaw ?? light.SunYaw, 0);
        m_Sun.LightColor = Color.FromHtml(night.MoonColor);
        m_Sun.LightEnergy = night.MoonEnergy * SunStrength;
        SetSunSoftness();
        (m_ViewSun.Rotation, m_ViewSun.LightColor) = (m_Sun.Rotation, m_Sun.LightColor);
        HoleSurface.SetSun(m_Sun.Basis.Z);
        Color haze = Color.FromHtml(night.HazeColor);
        m_Environment!.Sky = CloudySky.Create(Color.FromHtml(night.ZenithColor), Color.FromHtml(night.HorizonColor), night.Clouds, night: true, night.Stars);
        // Nearly all of it comes from one color. The dark sky alone would leave the shade black.
        m_Environment.AmbientLightSkyContribution = 0.1f;
        m_Environment.AmbientLightColor = new Color(0.56f, 0.65f, 0.85f);
        // The colors of the maps are darker in even light than in the sun. Less contrast keeps players visible in the shade.
        m_Environment.AmbientLightEnergy = night.Ambient * NightAmbient;
        m_Environment.AdjustmentContrast = 1;
        m_Environment.SsaoIntensity = NightCorners;
        m_Environment.FogLightColor = haze;
        m_Environment.FogAerialPerspective = 0;
        m_Environment.FogDensity = 0.0016f * night.Haze;
        // Only high quality has it. It must not swallow anybody in the distance.
        m_Environment.VolumetricFogDensity = 0.003f * night.Haze;
        m_Environment.VolumetricFogAlbedo = haze.Lerp(Colors.White, 0.5f);
    }

    /// <summary>
    /// Lamps of rooms throw shadows on the higher levels, otherwise furniture seems to float. Only the nearest ones, see
    /// <see cref="LampChoice"/>, and never quite dark: nobody may see much less than on the lower levels.
    /// "--lamp-shadows 0" leaves them out to measure what they cost, and other numbers are how many lamps have some.
    /// </summary>
    private void SetLampShadows(int sharpness)
    {
        m_MostLampShadows = int.TryParse(AutoTest.Argument("--lamp-shadows"), CultureInfo.InvariantCulture, out int most) ? most : sharpness switch { < 2 => 0, 2 => 3, _ => 5 };
        m_HasLampShadows = m_MostLampShadows > 0;
        // The areas of lamps bring their own.
        m_MostLampShadows = Mathf.Max(m_MostLampShadows, HasSoftLamps ? 3 : 0);
        m_UntilLampChoice = 0;
    }

    /// <summary>Shadows of a lamp come and go slowly. Without any it costs no more than before.</summary>
    private void UpdateLampShadows(float delta)
    {
        if (m_RoomLamps.Count == 0 || m_GameMap is null || GetViewport().GetCamera3D() is not Godot.Camera3D camera)
        {
            return;
        }

        Vector3 eye = camera.GlobalPosition;
        m_UntilLampChoice -= delta;
        if (m_UntilLampChoice <= 0)
        {
            m_UntilLampChoice = LampChoiceSeconds;
            List<int> before = m_ShadowLamps;
            m_ShadowLamps = LampChoice.Near(m_GameMap, m_RoomLampPlaces, new System.Numerics.Vector3(eye.X, eye.Y, eye.Z), before, m_MostLampShadows, lamp => m_Time - m_LampsSince[lamp] < LampChoice.LeastSeconds);
            foreach (int lamp in m_ShadowLamps.Except(before))
            {
                m_LampsSince[lamp] = m_Time;
            }
        }

        for (int i = 0; i < m_RoomLamps.Count; i++)
        {
            OmniLight3D lamp = m_RoomLamps[i];
            bool wanted = m_ShadowLamps.Contains(i);
            if (!wanted && !lamp.ShadowEnabled && m_SoftShares[i] == 0)
            {
                continue;
            }

            // After a jump to another place nobody looks at the old one any more.
            bool isGone = !wanted && lamp.Position.DistanceTo(eye) > LampChoice.Reach * 1.5f;
            wanted &= !ShowSoftLamp(i, wanted, isGone, delta) && m_HasLampShadows;
            float opacity = isGone ? 0 : Mathf.MoveToward(lamp.ShadowEnabled ? lamp.ShadowOpacity : 0, wanted ? LampShadowOpacity : 0, delta * LampShadowOpacity / LampFadeSeconds);
            if (lamp.ShadowOpacity != opacity)
            {
                lamp.ShadowOpacity = opacity;
            }

            // Every time this is set, even to the same value, the engine draws the shadows once more.
            if (lamp.ShadowEnabled != (wanted || opacity > 0))
            {
                lamp.ShadowEnabled = !lamp.ShadowEnabled;
            }
        }
    }

    /// <summary>A lamp that hangs around its own light must not hold it back.</summary>
    private void LetLightOut(Node3D detail)
    {
        foreach (MeshInstance3D mesh in ModAssets.FindAll<MeshInstance3D>(detail))
        {
            Godot.Aabb bounds = (mesh.GlobalTransform * mesh.GetAabb()).Grow(0.1f);
            if (m_RoomLamps.Any(lamp => bounds.HasPoint(lamp.Position)))
            {
                mesh.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
            }
        }
    }

    private static OmniLight3D CreateLamp(Vector3 position, string color, float energy, float range) => new()
    {
        Position = position,
        LightColor = Color.FromHtml(color),
        LightEnergy = energy,
        LightSpecular = LampSpecular,
        LightVolumetricFogEnergy = 0.3f,
        OmniRange = range,
        OmniAttenuation = 0.8f,
        ShadowEnabled = false,
        ShadowOpacity = 0,
        ShadowBlur = UsualBlur,
        ShadowCasterMask = AllLayers & ~(MovingLayer | ViewLayer),
    };

    /// <summary>Lamps and lit windows. They are created when they are needed for the first time.</summary>
    private void ShowNightThings()
    {
        if (m_IsNight && !m_IsDark && m_NightThings is null && m_GameMap is not null)
        {
            m_NightThings = new Node3D();
            m_Map.AddChild(m_NightThings);
            IReadOnlyList<NightLamp> lamps = NightLamps.Create(m_GameMap, m_MapModel?.Lamps ?? []);
            m_NightLamps.Clear();
            foreach (NightLamp lamp in lamps)
            {
                OmniLight3D light = CreateLamp(ToGodot(lamp.Position), lamp.Color, lamp.Energy, lamp.Range);
                m_NightThings.AddChild(light);
                m_NightLamps.Add(light);
            }

            AddLanterns(m_NightThings, lamps.Where(lamp => lamp.Wall is not null).ToList());
            if (m_MapModel is not null)
            {
                float share = (m_GameMap.Light.Night ?? new NightLight()).Windows;
                AddWindows(m_NightThings, m_MapModel.Windows.Where(window => NightLamps.IsLit(window, share)).ToList());
            }
        }

        WindowSurface.SetLit(m_IsNight ? NightOfNow.Windows : 0);
        if (m_NightThings is not null)
        {
            m_NightThings.Visible = m_IsNight && !m_IsDark;
        }
    }

    /// <summary>A small box of glass below a dark cap, for lamps that the model of the map does not have.</summary>
    private static void AddLanterns(Node3D parent, List<NightLamp> lamps)
    {
        var glass = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, VertexColorUseAsAlbedo = true };
        var iron = new StandardMaterial3D { AlbedoColor = new Color(0.1f, 0.1f, 0.11f), Roughness = 0.6f, Metallic = 0.5f };
        var light = new Color(0.9f, 0.66f, 0.36f);
        // The light is 20 cm in front of the wall and the lamp hangs around it. One on the ground stands below its light.
        static Vector3 Middle(NightLamp lamp) => ToGodot(lamp.Position) - new Vector3(0, lamp.Wall!.Value.Y * 0.33f, 0);
        AddBoxes(parent, glass, lamps.Select(lamp => (Middle(lamp), new Vector3(0.13f, 0.2f, 0.13f), light)).ToList());
        AddBoxes(parent, iron, lamps.SelectMany(lamp => new[]
        {
            (Middle(lamp) + new Vector3(0, 0.12f, 0), new Vector3(0.19f, 0.04f, 0.19f), Colors.White),
            (Middle(lamp) + new Vector3(0, -0.11f, 0), new Vector3(0.16f, 0.02f, 0.16f), Colors.White),
            // Its arm, or its handle.
            (Middle(lamp) - (ToGodot(lamp.Wall!.Value) * 0.1f * (1 - lamp.Wall.Value.Y)) + new Vector3(0, 0.16f, 0), new Vector3(0.05f, 0.05f, 0.05f) + (ToGodot(lamp.Wall.Value).Abs() * 0.17f * (1 - lamp.Wall.Value.Y)), Colors.White),
        }).ToList());
    }

    /// <summary>Thin plates right in front of the glass, in slightly different colors.</summary>
    private static void AddWindows(Node3D parent, List<Core.Aabb> windows)
    {
        var material = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, VertexColorUseAsAlbedo = true };
        AddBoxes(parent, material, windows.Select(window =>
        {
            Vector3 middle = ToGodot((window.Min + window.Max) / 2);
            float tone = Mathf.PosMod(middle.X * 3.7f + (middle.Z * 2.3f) + middle.Y, 1);
            return (middle, ToGodot(window.Max - window.Min) + (Vector3.One * 0.03f), new Color(0.52f, 0.31f + (tone * 0.08f), 0.13f + (tone * 0.1f)));
        }).ToList());
    }

    /// <summary>All of them in one step for the graphics card.</summary>
    private static void AddBoxes(Node3D parent, Material material, List<(Vector3 Middle, Vector3 Size, Color Color)> boxes)
    {
        if (boxes.Count == 0)
        {
            return;
        }

        var all = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, Mesh = new BoxMesh { Size = Vector3.One }, InstanceCount = boxes.Count };
        for (int i = 0; i < boxes.Count; i++)
        {
            all.SetInstanceTransform(i, new Transform3D(Basis.FromScale(boxes[i].Size), boxes[i].Middle));
            all.SetInstanceColor(i, boxes[i].Color);
        }

        parent.AddChild(new MultiMeshInstance3D { Multimesh = all, MaterialOverride = material, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
    }
}
