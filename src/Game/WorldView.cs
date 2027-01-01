using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SubnetZero.Core;
using SubnetZero.ModApi;
using SubnetZero.Net;

namespace SubnetZero.Game;

/// <summary>Draws the map, the light, the other players, objects of mods and shots.</summary>
public sealed partial class WorldView : Node3D
{
    private const double TracerSeconds = 0.07;
    private const int MaxTemporary = 200;
    private const double PaintSeconds = 9;
    private const double WeightPerBox = 8_000;

    /// <summary>Seconds. Only a computer without a graphics card needs so long.</summary>
    public const double SlowPicture = 0.4;

    /// <summary>How much of what the graphics card has to learn is left after the first pictures of a map. About right for a new card, a known one has next to nothing left.</summary>
    private const double ShareOfFinish = 0.2;
    private const double WeightOfModel = 1_500_000;

    /// <summary>What everybody sees.</summary>
    public const uint WorldLayer = 1;

    /// <summary>In addition for figures, so that blood on clothes stays on the clothes.</summary>
    public const uint FigureLayer = 2;

    /// <summary>The own hands, weapon and legs. The shadow of the own body must not fall on them, because both are at the same place.</summary>
    public const uint ViewLayer = 4;

    /// <summary>What has leaves or water in it. Lamps in rooms must not draw it for their shadows, see <see cref="LampCasters"/>.</summary>
    public const uint MovingLayer = 8;

    /// <summary>What only throws shadows of lamps in rooms.</summary>
    public const uint LampLayer = 16;
    /// <summary>The sun that everybody sees, and the one that only shines in the glass of a scope.</summary>
    public const uint SunLayer = 128;
    public const uint LensSunLayer = 64;
    private const uint AllLayers = 0xFFFFF;

    /// <summary>What pictures on the ground may color: all but the own hands and weapon.</summary>
    public const uint OverlayLayers = AllLayers & ~ViewLayer;

    /// <summary>The message about a death can come a moment later than the picture of it.</summary>
    private const float DeathPatience = 0.25f;
    private const double HitMemory = 0.6;
    private const float LegsBehind = 0.26f;
    private const float LegsFrom = -0.45f;
    private const float ImpactDistance = 28;
    private const double ImpactPause = 0.04;
    private const float ScreamDistance = 50;

    /// <summary>Quieter than those of others: they would cover what matters.</summary>
    private const float OwnStepDecibel = -13;

    /// <summary>Where the ground is looked for: the middle first, then the corners of the body.</summary>
    private static readonly (float X, float Z)[] m_Soles = [(0, 0), (0.28f, 0.28f), (-0.28f, 0.28f), (0.28f, -0.28f), (-0.28f, -0.28f)];

    private static readonly string[] m_ConcreteSounds =
        ["base:assets/sounds/impact_1.wav", "base:assets/sounds/impact_2.wav", "base:assets/sounds/impact_3.wav", "base:assets/sounds/impact_4.wav"];
    private static readonly string[][] m_ImpactSounds = [.. Enum.GetValues<SurfaceKind>().Select(kind => kind == SurfaceKind.Concrete ? m_ConcreteSounds
        : [.. Enumerable.Range(1, 3).Select(take => $"base:assets/sounds/impact_{kind.ToString().ToLowerInvariant()}_{take}.ogg")])];
    private static readonly string[] m_SheetSounds = [.. Enumerable.Range(1, 3).Select(take => $"base:assets/sounds/impact_sheet_{take}.ogg")];

    /// <summary>A plate that somebody holds against the shots: heavier than sheet metal, and it hardly rings.</summary>
    private static readonly string[] m_ShieldSounds = [.. Enumerable.Range(1, 4).Select(take => $"base:assets/sounds/impact_shield_{take}.ogg")];
    private static readonly string[] m_FallSounds = ["base:assets/sounds/body_fall_1.ogg", "base:assets/sounds/body_fall_2.ogg", "base:assets/sounds/body_fall_3.ogg"];
    private static readonly string[] m_Screams = [.. Enumerable.Range(1, 6).Select(take => $"base:assets/sounds/scream_{take}.ogg")];

    private Dictionary<ushort, PlayerFigure> m_Figures = [];
    private readonly Dictionary<RemoteEntity, (Node3D Node, double Born)> m_Entities = [];
    private readonly MarkerView m_Markers = new();

    /// <summary>Those of them that walk and flap by themselves.</summary>
    private readonly Dictionary<RemoteEntity, CreatureMotion> m_Creatures = [];
    private const float HoverMeters = 0.07f;
    private const float HoverDegrees = 55;
    private const float KnifeTurnsPerSecond = 5;
    private readonly Dictionary<ushort, LastHit> m_LastHits = [];
    private readonly List<(Vector3 Position, float Radius, double Time)> m_Blasts = [];
    private readonly Impacts m_Impacts = new();
    private readonly HashSet<ulong> m_Wet = [];
    private readonly Corpses m_Corpses = new();
    private readonly SoundPool m_Sounds = new();
    private readonly AudioStreamPlayer m_OwnSteps = new() { VolumeDb = OwnStepDecibel };
    private readonly List<SmokeCloud> m_Clouds = [];
    private readonly List<FirePatch> m_Fires = [];
    private readonly List<(Node3D Node, double Left)> m_Temporary = [];
    private readonly StandardMaterial3D m_TracerMaterial = new()
    {
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        AlbedoColor = new Color(1f, 0.85f, 0.45f, 0.7f),
    };

    private readonly StandardMaterial3D m_SparkMaterial = new() { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = new Color(0.65f, 0.85f, 1) };
    private ModAssets? m_Assets;
    private GameMap? m_GameMap;
    private Node3D m_Map = new();
    private Godot.Environment? m_Environment;
    private readonly DirectionalLight3D m_Sun = new()
    {
        Layers = SunLayer,
        ShadowEnabled = true,
        ShadowCasterMask = AllLayers & ~LampLayer,
        LightAngularDistance = 0.5f,
        ShadowBlur = SunBlur,
    };

    /// <summary>The same sun for what is only close to the camera. It has no shadows, <see cref="UpdateViewLight"/> switches it off in the shade.</summary>
    private readonly DirectionalLight3D m_ViewSun = new()
    {
        Layers = ViewLayer,
        LightCullMask = ViewLayer,
        SkyMode = DirectionalLight3D.SkyModeEnum.LightOnly,
        LightBakeMode = Light3D.BakeMode.Disabled,
        LightVolumetricFogEnergy = 0,
        ShadowEnabled = false,
    };

    private PlayerFigure? m_Self;
    private PlayerFigure? m_OwnLegs;
    private readonly FilmLook m_Film = new();

    /// <summary>Makes the graphics card ready for a new map.</summary>
    public ShaderWarmUp WarmUp { get; } = new();

    private bool m_HasViewSun;
    /// <summary>Strong sun and calm shade look more like a real day than an even light.</summary>
    private const float SunStrength = 1.35f;

    private float m_SunShare = 1;
    private double m_Time;
    private double m_NextImpactSound;

    /// <summary>Every file that is played here, for automatic tests.</summary>
    public static IEnumerable<string> Sounds => m_ImpactSounds.Concat(Enum.GetValues<StepKind>().SelectMany(kind => new[] { Footsteps.FilesOf(kind), Footsteps.LandingsOf(kind) })).Append(m_SheetSounds).Append(m_ShieldSounds).Append(m_FallSounds).Append(m_Screams).Concat([m_GlassCrackSounds, m_GlassBreakSounds, m_CarGlassSounds, m_GlassStepSounds]).SelectMany(files => files).Concat(RainFiles).Concat(WaterSounds.Files)
        .Concat(m_BreakLooks.Values.SelectMany(look => BreakSounds(look.Sound)));

    /// <summary>Read all the time, so changes in the menu are seen at once.</summary>
    public UserSettings Settings { get; set; } = new();

    /// <summary>Where the picture is seen from.</summary>
    private Vector3 Eye => GetViewport().GetCamera3D() is Camera3D camera ? camera.GlobalPosition : Vector3.Zero;

    public static Color TeamColor(byte team) => team == 1 ? new Color(0.24f, 0.4f, 0.72f) : new Color(0.72f, 0.24f, 0.19f);

    public static Vector3 ToGodot(System.Numerics.Vector3 value) => new(value.X, value.Y, value.Z);

    /// <summary>Blades of grass for the map that is built next.</summary>
    public List<(Vector2I Chunk, float[] Clumps)> Sown { get; set; } = [];

    private GrassField? m_Grass;
    private Undergrowth? m_Undergrowth;
    private readonly SwingingThings m_Swinging = new();

    /// <summary>False where nothing may move after an explosion, because that would show who is only disguised as a thing.</summary>
    public bool FeelsBlasts { get; set; } = true;

    public override void _Ready()
    {
        SoundBank.PrepareOutput();
        foreach (Node node in (Node[])[m_Impacts, m_Corpses, m_Sounds, m_OwnSteps, m_Markers, m_RainView, m_RainSounds])
        {
            AddChild(node);
        }

        AddFire();
        m_Corpses.Landed += place => PlayAny(m_FallSounds, place, 30);
        m_Corpses.Rested += place =>
        {
            if (Settings.Blood > 1)
            {
                m_Impacts.ShowPool(place, Settings.Blood switch { 3 => 1.4f, 4 => 2, _ => 1 });
            }
        };
    }

    /// <summary>Whoever leaves while the map still loads: what <see cref="Build"/> has not hung up yet belongs to nobody. The engine must not close over it, that crashed.</summary>
    public override void _ExitTree()
    {
        m_Lens.Release();
        ReleaseRays();
        foreach (Node node in (Node[])[m_Map, m_Film, m_WaterTint, m_SightGlass, m_HandLight, m_Sun, m_LensSun, m_Fill, m_ViewSun])
        {
            if (node.GetParent() is null)
            {
                node.Free();
            }
        }
    }

    /// <summary>What <see cref="Build"/> will take, compared to the files.</summary>
    public static double WeightOf(GameMap map) => (map.Boxes.Count(box => box.Visible) * WeightPerBox) + WeightOfModel;

    /// <summary>Replaces the old map, one step after the other.</summary>
    /// <param name="graphics">Only changes effects, never what can be seen.</param>
    public IEnumerable<LoadStep> Build(GameMap map, ModAssets assets, ModAssets.MapModel model, GraphicsChoice graphics, LoadingJob job)
    {
        m_Assets = assets;
        m_GameMap = map;
        m_Breaks = null;
        m_Glass = null;
        ClearField();
        m_Swinging.Clear();
        ForgetAlert();
        m_Map.QueueFree();
        m_IsWhole = false;
        m_Map = new Node3D();
        (m_MapModel, m_NightThings) = (model, null);
        AddChild(m_Map);
        ForgetMirrors();
        AddLight(graphics);
        UseCover(model.Cover);
        SetLight();
        m_RoomLamps.Clear();
        m_RoomLampPlaces.Clear();
        m_ShadowLamps = [];
        m_LampsSince.Clear();
        foreach (MapLamp lamp in map.Light.Lamps)
        {
            // The same at every quality, nobody may see less in a room than others.
            OmniLight3D light = CreateLamp(new Vector3(lamp.Position[0], lamp.Position[1], lamp.Position[2]), lamp.Color, lamp.Energy, lamp.Range);
            m_Map.AddChild(light);
            m_RoomLamps.Add(light);
            m_RoomLampPlaces.Add(new System.Numerics.Vector3(lamp.Position[0], lamp.Position[1], lamp.Position[2]));
        }

        AddSoftLights(map, model.Lamps);
        SetLampShadows(m_Graphics[GraphicsParts.Shadows]);
        foreach (MapFire fire in map.Light.Fires)
        {
            FirePatch flames = FirePatch.OfMap(fire.Radius, assets.Sound("base:assets/sounds/fire.wav"));
            flames.Position = new Vector3(fire.Position[0], fire.Position[1], fire.Position[2]);
            m_Map.AddChild(flames);
        }

        foreach (MapSound sound in map.Light.Sounds)
        {
            if (assets.Sound(sound.File) is not AudioStream recording)
            {
                continue;
            }

            if (recording is AudioStreamOggVorbis endless)
            {
                endless.Loop = true;
            }

            m_Map.AddChild(new AudioStreamPlayer3D
            {
                Stream = recording,
                Position = new Vector3(sound.Position[0], sound.Position[1], sound.Position[2]),
                MaxDistance = sound.Range,
                UnitSize = sound.Range / 5,
                VolumeDb = Mathf.LinearToDb(Mathf.Max(sound.Volume, 0.001f)),
                Autoplay = true,
            });
        }

        yield return LoadStep.Next;
        List<(int Box, MeshInstance3D Node)> crates = [];
        for (int i = 0; i < map.Boxes.Count; i++)
        {
            MapBox box = map.Boxes[i];
            if (!box.Visible)
            {
                continue;
            }

            Vector3 min = ToGodot(box.Bounds.Min);
            Vector3 max = ToGodot(box.Bounds.Max);
            var plain = new MeshInstance3D
            {
                Mesh = new BoxMesh { Size = max - min },
                Position = (min + max) / 2f,
                MaterialOverride = assets.Wall(map.LookOf(box.Material), map.Light.Wet),
                GIMode = GeometryInstance3D.GIModeEnum.Static,
            };
            m_Map.AddChild(plain);
            crates.Add((i, plain));
            job.Finish(WeightPerBox);
            yield return LoadStep.Next;
        }

        var fixtures = new MapFixtures(map, assets, assets.Content.Decor);
        m_Map.AddChild(fixtures);
        m_Impacts.UseMap(map, model.Surfaces, assets.Content, assets.Water, fixtures, model.Shots);
        var things = new ThingView(map, model.Things, fixtures, m_Swinging);
        things.Left += (_, space) => m_Impacts.Leave(new Godot.Aabb(ToGodot(space.Min), ToGodot(space.Max - space.Min)).Grow(0.05f) is var around ? new Godot.Aabb(around.Position + (Vector3.Up * 0.08f), around.Size - (Vector3.Up * 0.08f)) : default);
        things.Landed += (thing, impact) => LandLarge(thing, ToGodot(impact.Place), impact.Speed);
        crates.ForEach(crate => things.TakeBox(crate.Box, crate.Node));
        things.Settled += (fixture, change) => VehicleSettled?.Invoke(fixture, change);
        m_Map.AddChild(m_Things = things);
        BuildFlood(map, assets, model.Surfaces);
        if (model.Root is Node3D root)
        {
            foreach (LoadStep step in assets.UseMapMaterials(root, map))
            {
                yield return step;
            }

            foreach (MeshInstance3D mesh in ModAssets.FindAll<MeshInstance3D>(root))
            {
                mesh.GIMode = GeometryInstance3D.GIModeEnum.Static;
            }

            foreach (LoadStep step in assets.UseThingMaterials(things, map))
            {
                yield return step;
            }

            things.Prepare();
            fixtures.PrepareWear();
            WallBreaks.PrepareLight(map, model.Walls);
            yield return LoadStep.Next;
            m_Map.AddChild(root);
            LampCasters.PrepareWalls(root);
            foreach (ArrayMesh piece in model.Casters)
            {
                m_Map.AddChild(LampCasters.CreateNode(piece));
            }
        }

        foreach (MapOverlay overlay in WorldSurface.IsPossible ? map.Overlays : [])
        {
            m_Map.AddChild(assets.Overlay(overlay));
        }

        m_Undergrowth = null;
        if (model.Growth is Undergrowth.Plan growth)
        {
            m_Map.AddChild(m_Undergrowth = Undergrowth.Create(growth));
            m_Undergrowth.Visible = graphics[GraphicsParts.Grass] > 0;
            yield return LoadStep.Next;
        }

        m_Grass = null;
        if (map.Lawn is MapLawn lawn && Sown.Count > 0 && !AutoTest.Switch("--no-grass"))
        {
            m_Map.AddChild(m_Grass = assets.Grass(lawn, Sown));
            m_Grass.SetLevel(graphics[GraphicsParts.Grass]);
            Sown = [];
            yield return LoadStep.Next;
        }

        if (map.Forest is MapForest forest)
        {
            m_Map.AddChild(assets.Forest(forest));
        }

        const int detailsPerStep = 40;
        m_OnBreaches.Clear();
        for (int i = 0; i < map.Details.Count; i++)
        {
            // The same at every quality, a plant must not hide anybody for some players only.
            if (assets.Detail(map.Details[i]) is Node3D detail)
            {
                assets.UseMapMaterials(detail, map, map.Light.Wet);
                m_Map.AddChild(detail);
                m_Swinging.Add(detail, map.Details[i]);
                things.Take(i, detail);
                TakeFromWall(map, map.Details[i], detail);
                LetLightOut(detail);
                if (m_RoomLamps.Any(lamp => lamp.Position.DistanceTo(detail.Position) < lamp.OmniRange + 2))
                {
                    LampCasters.Prepare(detail);
                }
            }

            if (i % detailsPerStep == detailsPerStep - 1)
            {
                yield return LoadStep.Next;
            }
        }

        foreach (string sound in m_BreakLooks.Values.SelectMany(look => BreakSounds(look.Sound)))
        {
            assets.Sound(sound);
            yield return LoadStep.Next;
        }

        m_Breaks = new WallBreaks(map, model.Walls, model.Surfaces, id => assets.Wall(map.LookOf(id), map.Light.Wet), assets.BrickTones(map));
        m_Map.AddChild(m_Breaks);
        AddGlass(map, model);
        job.Finish(WeightOfModel);
        yield return LoadStep.Next;
        ShowNightThings();
        m_IsWhole = true;
    }

    /// <summary>
    /// The graphics card prepares every material when it is drawn for the first time. All of them in one picture would stop everything
    /// once more, so the new map shows itself material by material, still behind the loading screen.
    /// </summary>
    /// <param name="pictures">How many pictures it takes.</param>
    /// <param name="known">Hears how much more the graphics card knows. All of it together is 1.</param>
    /// <param name="shown">After every picture.</param>
    public IEnumerable<LoadStep> Reveal(int pictures, Action<double> known, Action shown)
    {
        List<List<GeometryInstance3D>> groups = [.. ModAssets.FindAll<MeshInstance3D>(m_Map).Where(mesh => mesh.Visible && mesh.Mesh is not null)
            .GroupBy(mesh => (mesh.MaterialOverride ?? mesh.GetActiveMaterial(0))?.GetInstanceId() ?? 0).Select(group => group.ToList<GeometryInstance3D>())];
        // The rays leave out what is hidden.
        m_IsWhole = false;
        groups.ForEach(group => group.ForEach(mesh => mesh.Visible = false));
        bool isSlow = false;
        // Small samples of what only appears later, right in front of the camera
        Transform3D eye = GetViewport().GetCamera3D()?.GlobalTransform ?? Transform3D.Identity;
        MeshInstance3D? samples = m_Breaks?.CreateSamples();
        if (samples is not null)
        {
            m_Map.AddChild(samples);
            samples.GlobalTransform = eye.TranslatedLocal(new Vector3(0, 0, -1));
        }

        MeshInstance3D damaged = DecorView.CreateSample();
        m_Map.AddChild(damaged);
        damaged.GlobalPosition = eye * new Vector3(0.05f, 0, -1);
        Node3D? glass = m_Glass?.CreateSamples();
        if (glass is not null)
        {
            m_Map.AddChild(glass);
            glass.GlobalPosition = eye * new Vector3(0, 0, -1);
        }

        ShowEffectSamples(eye * new Vector3(0, 0, -1));
        var later = new Node3D { Visible = false };
        m_Map.AddChild(later);
        foreach (LoadStep step in HasLaterThings ? HangLaterThings(later) : [])
        {
            yield return step;
        }

        // Until here nothing of it was drawn.
        foreach (LoadStep step in WarmUp.Run(GetViewport(), m_Environment?.Sky, share => known(share * (1 - ShareOfFinish))))
        {
            yield return step;
        }

        later.QueueFree();
        // Some of them were over before they could be seen.
        HideEffectSamples();
        GetViewport().Disable3D = false;
        ShowEffectSamples(eye * new Vector3(0, 0, -1));
        for (int i = 0, visible = 0; i < pictures; i++)
        {
            // The first one only has sky and light. Without a real graphics card every picture takes long, then two have to be enough.
            i = isSlow ? pictures - 1 : i;
            for (int end = groups.Count * i / (pictures - 1); visible < end; visible++)
            {
                groups[visible].ForEach(mesh => mesh.Visible = true);
            }

            ulong start = Time.GetTicksMsec();
            yield return LoadStep.Wait;
            isSlow = Time.GetTicksMsec() - start > SlowPicture * 1000;
            shown();
            ShaderWarmUp.Mark("picture " + i);
        }

        // Now that everything can be seen
        for (int turn = 0; turn < (isSlow ? 1 : SightTurns) && m_Graphics[GraphicsParts.Scopes] > 0; turn++)
        {
            PrepareSight(turn);
            yield return LoadStep.Wait;
            ShaderWarmUp.Mark("glass of a scope " + turn);
        }

        PrepareSight(turn: null);
        foreach (LoadStep step in WarmUp.Finish(share => known(share * ShareOfFinish)))
        {
            yield return step;
        }

        samples?.QueueFree();
        damaged.QueueFree();
        glass?.QueueFree();
        HideEffectSamples();
        m_IsWhole = true;
    }

    private void ShowEffectSamples(Vector3 place)
    {
        m_Impacts.ShowSamples(place);
        ShowFireSamples(place);
    }

    private void HideEffectSamples()
    {
        m_Impacts.HideSamples();
        HideFireSamples();
    }

    /// <summary>Light that is calculated live, so maps from mods look right without any preparation in the editor.</summary>
    /// <param name="graphics">What the player has chosen.</param>
    public void AddLight(GraphicsChoice graphics)
    {
        if (m_Environment is not null)
        {
            return;
        }

        AddChild(WarmUp);
        AddChild(m_Film);
        AddChild(m_WaterTint);
        AddChild(m_HandLight);
        m_Environment = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Sky,
            AmbientLightSource = Godot.Environment.AmbientSource.Sky,
            AmbientLightSkyContribution = DaySkyShare,
            ReflectedLightSource = Godot.Environment.ReflectionSource.Sky,
            TonemapMode = Godot.Environment.ToneMapper.Agx,
            TonemapExposure = 1.05f,
            AdjustmentEnabled = true,
            AdjustmentContrast = DayContrast,
            AdjustmentSaturation = 1.08f,
            SsaoRadius = 1.4f,
            SsaoIntensity = DayCorners,
            SsaoLightAffect = 0.12f,
            SsilRadius = 4,
            SsilIntensity = 1.2f,
            SdfgiUseOcclusion = true,
            GlowIntensity = 0.35f,
            GlowBloom = 0.02f,
            FogEnabled = true,
            FogSunScatter = 0.12f,
            FogSkyAffect = 0.15f,
            SsrMaxSteps = 48,
            SsrFadeOut = 2,
            VolumetricFogLength = 64,
            VolumetricFogAnisotropy = 0.6f,
            VolumetricFogGIInject = 0.6f,
            VolumetricFogSkyAffect = 0,
        };
        SetGraphics(graphics);
        AddChild(new WorldEnvironment { Environment = m_Environment, Compositor = new Compositor { CompositorEffects = [m_Rays, m_Rays.Memory, m_Lens] } });
        AddChild(m_SightGlass);
        AddChild(m_Sun);
        AddChild(m_LensSun);
        AddChild(m_Fill);
        // The Compatibility renderer would let both suns shine on everything.
        m_HasViewSun = RenderingServer.GetCurrentRenderingMethod() != "gl_compatibility";
        m_ViewSun.Visible = m_HasViewSun;
        AddChild(m_ViewSun);
        if (m_HasViewSun)
        {
            m_Sun.LightCullMask = AllLayers & ~ViewLayer;
        }
    }

    /// <summary>Every map brings its own weather.</summary>
    private void SetLight()
    {
        MapLight light = LightOfNow;
        static Color Read(string color) => Color.FromHtml(color);

        ShowAir(under: false);
        if (m_IsNight)
        {
            SetNightLight(light);
            KeepLightForSmoke();
            KeepCalmLight();
            return;
        }

        m_Environment!.AmbientLightSkyContribution = DaySkyShare;
        m_Environment.AdjustmentContrast = DayContrast;
        // What is far away takes on the color of the sky behind it. The same on all levels, because it changes how well one sees.
        m_Environment.FogAerialPerspective = 0.4f;
        m_Sun.RotationDegrees = new Vector3(-light.SunHeight, light.SunYaw, 0);
        m_Sun.LightColor = Read(light.SunColor);
        m_Sun.LightEnergy = light.SunEnergy * SunStrength;
        (m_ViewSun.Rotation, m_ViewSun.LightColor) = (m_Sun.Rotation, m_Sun.LightColor);
        HoleSurface.SetSun(m_Sun.Basis.Z);
        SetSunSoftness();
        Color haze = Read(light.HazeColor);
        Texture2D? photo = light.Sky is null ? null : m_Assets!.Picture(light.Sky);
        m_Environment.Sky = photo is null ? CloudySky.Create(Read(light.ZenithColor), Read(light.HorizonColor), light.Clouds, gloom: Snow > 0 && m_Weather != Weather.Dry ? (m_Weather == Weather.Storm ? 0.8f : 1) : m_Weather switch { Weather.Rain => 0.58f, Weather.Storm => 0.2f, _ => 1 }) : PhotoSky.Create(photo, light.SunYaw, light.SunHeight, haze, light.SkyLight);
        m_Environment.AmbientLightColor = new Color(0.72f, 0.7f, 0.66f).Lerp(Read(light.HorizonColor), m_Weather != Weather.Dry ? 0.6f : 0.25f);
        m_Environment.AmbientLightEnergy = light.Ambient;
        m_Environment.FogLightColor = haze;
        m_Environment.FogDensity = 0.0016f * light.Haze;
        // Only the higher levels have it. With more of it shadows would turn grey there, and one would see less than on the lower ones.
        m_Environment.VolumetricFogDensity = 0.003f * light.Haze;
        m_Environment.VolumetricFogAlbedo = haze.Lerp(Colors.White, 0.5f);
        SetBouncedLight();
        KeepLightForSmoke();
        KeepCalmLight();
    }

    public void SetGraphics(GraphicsChoice graphics)
    {
        if (m_Environment is null)
        {
            return;
        }

        m_Graphics = graphics;
        WorldSurface.SetQuality(graphics[GraphicsParts.Surfaces]);
        WorldSurface.SetAging(graphics[GraphicsParts.Aging] > 0);
        FigureSurface.SetDetail(graphics[GraphicsParts.Figures] > 0);
        m_Film.HasMood = graphics[GraphicsParts.Mood] > 0;
        m_Grass?.SetLevel(graphics[GraphicsParts.Grass]);
        if (m_Undergrowth is not null)
        {
            m_Undergrowth.Visible = graphics[GraphicsParts.Grass] > 0;
        }

        Wind.SetLevel(graphics[GraphicsParts.Wind]);
        m_RainView.SetLevel(graphics[GraphicsParts.Rain]);
        m_Film.Visible = graphics[GraphicsParts.Film] > 0;
        m_Environment.SsaoEnabled = graphics[GraphicsParts.Corners] > 0;
        m_Environment.GlowEnabled = graphics[GraphicsParts.Glow] > 0;
        m_Environment.SsilEnabled = graphics[GraphicsParts.NearLight] > 0;
        SetBouncedLight();
        m_Environment.SsrEnabled = graphics[GraphicsParts.Reflections] > 0;
        m_Environment.VolumetricFogEnabled = graphics[GraphicsParts.Haze] > 0;
        SetShadows(graphics[GraphicsParts.Shadows], graphics[GraphicsParts.ShadowReach]);
        SetLampShadows(graphics[GraphicsParts.Shadows]);
        m_Sun.ShadowContactShadowsAllow = graphics[GraphicsParts.ContactShadows] > 0;
        // The blur is noise, which stays visible as a pattern of dots.
        m_Sun.ShadowContactShadowsBlur = 0;
        SetFineness(graphics);
        PrepareLens(graphics);
        PrepareSoftLamps();
        PrepareRays();
        LeaveToRays();
        if (GetViewport() is Viewport viewport)
        {
            SetResolution(viewport, graphics);
            viewport.AnisotropicFilteringLevel = graphics[GraphicsParts.Filter] switch
            {
                0 => Viewport.AnisotropicFiltering.Anisotropy2X, 1 => Viewport.AnisotropicFiltering.Anisotropy4X, 2 => Viewport.AnisotropicFiltering.Anisotropy8X, _ => Viewport.AnisotropicFiltering.Anisotropy16X,
            };
            viewport.UseDebanding = graphics[GraphicsParts.Film] > 0;
            // Size in pixels of the mistake a simpler shape may make. 1 is what the engine does by itself.
            viewport.MeshLodThreshold = graphics[GraphicsParts.Shapes] switch { 0 => 4, 1 => 2, _ => 1 };
        }
    }

    /// <summary>Whether everything runs here. The simpler renderers of the engine have neither FSR nor reflections nor bounced light.</summary>
    public static bool HasEverything => RenderingServer.GetCurrentRenderingMethod() == "forward_plus";

    /// <summary>
    /// How many pixels are calculated and what makes a full picture out of them. FSR 1 only looks at the picture as it is, FSR 2 at the
    /// ones before as well. Menus and the display always have the full resolution.
    /// </summary>
    private static void SetResolution(Viewport viewport, GraphicsChoice graphics)
    {
        int upscaling = HasEverything ? graphics[GraphicsParts.Upscaling] : 0;
        bool smoothsItself = HasEverything && graphics.SmoothsItself;
        viewport.Scaling3DMode = upscaling switch { 0 => Viewport.Scaling3DModeEnum.Bilinear, 1 => Viewport.Scaling3DModeEnum.Fsr, _ => Viewport.Scaling3DModeEnum.Fsr2 };
        viewport.Scaling3DScale = upscaling == 0 ? 1 : GraphicsParts.ScaleOf(graphics[GraphicsParts.Scale]);
        // 0 is the sharpest, and every whole number halves it.
        viewport.FsrSharpness = graphics[GraphicsParts.Sharpness] switch { 0 => 1.6f, 1 => 0.8f, _ => 0.2f };
        int edges = smoothsItself ? 0 : graphics[GraphicsParts.Edges];
        viewport.ScreenSpaceAA = edges == 0 ? Viewport.ScreenSpaceAAEnum.Disabled : Viewport.ScreenSpaceAAEnum.Smaa;
        // FSR 2 only needs help with what is thinner than a pixel.
        int samples = smoothsItself && graphics.CanSampleWires && graphics[GraphicsParts.Wires] > 0 ? graphics[GraphicsParts.Wires] + 1 : edges;
        viewport.Msaa3D = samples switch { 2 => Viewport.Msaa.Msaa2X, 3 => Viewport.Msaa.Msaa4X, 4 => Viewport.Msaa.Msaa8X, _ => Viewport.Msaa.Disabled };
        // The engine prepares all materials for the number from the project, no matter what the picture really has. Another one would mean
        // that everything is prepared twice, the second time while somebody waits for the picture.
        if (ProjectSettings.GetSetting(SamplesSetting).AsInt32() != (int)viewport.Msaa3D)
        {
            ProjectSettings.SetSetting(SamplesSetting, (int)viewport.Msaa3D);
        }
    }

    private const string SamplesSetting = "rendering/anti_aliasing/quality/msaa_3d";

    /// <summary>
    /// Smooth edges for a small picture with a stage of its own. The number of samples is the one of the real picture, as everything is only
    /// prepared for that one and somebody would wait for the others in the middle of a match. Without any, it is drawn twice as large instead.
    /// </summary>
    public static void Smooth(SubViewport stage, Viewport like)
    {
        stage.Msaa3D = like.Msaa3D;
        stage.Scaling3DMode = Viewport.Scaling3DModeEnum.Bilinear;
        stage.Scaling3DScale = like.Msaa3D == Viewport.Msaa.Disabled ? 2 : 1;
    }

    /// <summary>
    /// The finest levels: reflections, corners and bounced light in full resolution and with more rays. The same light as
    /// on the level below, only cleaner, so nobody sees more with it. The other values are the usual ones of Godot.
    /// </summary>
    private void SetFineness(GraphicsChoice graphics)
    {
        bool reflections = graphics[GraphicsParts.Reflections] >= 2;
        RenderingServer.EnvironmentSetSsrHalfSize(!reflections);
        m_Environment!.SsrMaxSteps = reflections ? 128 : 48;
        bool corners = graphics[GraphicsParts.Corners] >= 2;
        RenderingServer.EnvironmentSetSsaoQuality(corners ? RenderingServer.EnvironmentSsaoQuality.High : RenderingServer.EnvironmentSsaoQuality.Medium, !corners, 0.5f, 2, 50, 300);
        bool nearLight = graphics[GraphicsParts.NearLight] >= 2;
        RenderingServer.EnvironmentSetSsilQuality(nearLight ? RenderingServer.EnvironmentSsilQuality.High : RenderingServer.EnvironmentSsilQuality.Medium, !nearLight, 0.5f, 4, 50, 300);
        RenderingServer.EnvironmentSetSdfgiRayCount(graphics[GraphicsParts.BouncedLight] >= 2 ? RenderingServer.EnvironmentSdfgiRayCount.Count64 : RenderingServer.EnvironmentSdfgiRayCount.Count16);
        // Finer pictures of the fog between the camera and the end of it
        bool haze = graphics[GraphicsParts.Haze] >= 2;
        RenderingServer.EnvironmentSetVolumetricFogVolumeSize(haze ? 128 : 64, haze ? 96 : 64);
    }

    /// <summary>How far the engine looks around for each quality of shadows. More samples also mean a wider blur there.</summary>
    private static readonly float[] m_FilterRadius = [1, 1.5f, 2, 2, 3, 4];

    /// <summary>Makes up for the narrower blur of fewer samples.</summary>
    private float m_SunFilterScale = 1;

    /// <summary>
    /// A closed sky makes soft shadows. An angle would do that better, but looking for it twice in every point costs more than all of the rain.
    /// With an angle the engine does not care for the radius of the filter.
    /// </summary>
    private void SetSunSoftness()
    {
        bool closed = HasSoftSun;
        m_Sun.LightAngularDistance = closed ? 0 : m_IsNight ? 0.9f : 0.3f + (LightOfNow.Clouds * 0.5f);
        bool even = m_GameMap?.Light.EvenShadows == true && m_Weather == Weather.Dry;
        m_Sun.ShadowBlur = closed ? (even ? EvenBlur : CloudBlur) * m_SunFilterScale : SunBlur;
        // The engine moves the place it looks at further away for a wider blur, so beams right below a roof would lie in the sun.
        m_Sun.ShadowNormalBias = even ? EvenNormalBias : UsualNormalBias;
    }

    /// <summary>
    /// No visible changes while walking: the shadows reach over the whole map, each stage fades into the next one,
    /// and what is left at the end fades away slowly.
    /// </summary>
    private void SetShadows(int sharpness, int reach)
    {
        int usual = sharpness switch { 0 => 1, 1 => 3, 2 => 4, _ => 5 };
        // FSR 2 looks at many pictures in a row, and the samples are other ones in each of them. A few are as smooth there as many are here.
        int filter = AutoTest.Argument("--sun-filter") is string number ? int.Parse(number, System.Globalization.CultureInfo.InvariantCulture)
            : HasEverything && m_Graphics.SmoothsItself ? Mathf.Min(usual, 3) : usual;
        RenderingServer.DirectionalSoftShadowFilterSetQuality((RenderingServer.ShadowQuality)filter);
        // For the soft shadows of lamps, which most people see through FSR 2 as well
        RenderingServer.PositionalSoftShadowFilterSetQuality(sharpness < 2 || m_Graphics.SmoothsItself ? RenderingServer.ShadowQuality.SoftLow : RenderingServer.ShadowQuality.SoftMedium);
        m_SunFilterScale = m_FilterRadius[usual] / m_FilterRadius[filter];
        SetSunSoftness();
        m_Sun.DirectionalShadowMaxDistance = reach switch { 0 => 70, 1 => 120, _ => 160 };
        m_Sun.DirectionalShadowMode = sharpness == 0 ? DirectionalLight3D.ShadowMode.Parallel2Splits : DirectionalLight3D.ShadowMode.Parallel4Splits;
        // The first stages end at about 9, 24 and 58 m, so that near shadows are as sharp as before. With only two stages the first one takes more.
        (m_Sun.DirectionalShadowSplit1, m_Sun.DirectionalShadowSplit2, m_Sun.DirectionalShadowSplit3) =
            sharpness == 0 ? (0.22f, 0.5f, 0.8f) : reach switch { 0 => (0.13f, 0.34f, 0.7f), 1 => (0.075f, 0.2f, 0.48f), _ => (0.06f, 0.16f, 0.4f) };
        m_Sun.DirectionalShadowBlendSplits = true;
        m_Sun.DirectionalShadowFadeStart = 0.6f;
        RenderingServer.DirectionalShadowAtlasSetSize(sharpness switch { 0 => 2048, 1 => 4096, _ => 8192 }, false);
        if (m_Environment is not null)
        {
            // Bounced light is calculated in boxes around the camera that jump along with it. More and larger boxes move the
            // places where that can be seen away from the player.
            m_Environment.SdfgiCascades = 6;
            m_Environment.SdfgiMinCellSize = 0.25f;
        }
    }

    /// <summary>Hands and weapon in front of the camera cast no shadow of their own, the shadow of the whole body takes their place.</summary>
    public void PrepareViewModel(Node3D model)
    {
        foreach (MeshInstance3D part in ModAssets.FindAll<MeshInstance3D>(model))
        {
            part.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
            part.Layers = ViewLayer;
        }
    }

    /// <summary>Position of the barrel as seen by everybody else.</summary>
    public Vector3? MuzzleOf(ushort playerId) => m_Figures.TryGetValue(playerId, out PlayerFigure? figure) && figure.Visible ? figure.NextMuzzle() : null;

    /// <summary>The weapon in the hands of another player, null if nobody can see it.</summary>
    public WeaponModel? HeldBy(ushort playerId) => m_Figures.TryGetValue(playerId, out PlayerFigure? figure) && figure.Visible ? figure.HeldWeapon : null;

    public void ShowBlow(ushort playerId, Weapon weapon)
    {
        if (m_Figures.TryGetValue(playerId, out PlayerFigure? figure))
        {
            figure.ShowBlow(weapon);
        }
    }

    public void ShowShotOf(ushort playerId, Weapon weapon)
    {
        if (m_Figures.TryGetValue(playerId, out PlayerFigure? figure))
        {
            figure.ShowShot(weapon);
        }
    }

    public void ShowHurt(ushort playerId)
    {
        if (m_Figures.TryGetValue(playerId, out PlayerFigure? figure))
        {
            figure.ShowHurt();
        }
    }

    /// <summary>Somebody was hit. Shows the blood and remembers the direction in case it was deadly.</summary>
    /// <param name="own">Id of the player at this computer.</param>
    public void ShowHit(in GameEvent hit, WeaponCatalog weapons, ushort own, int maxHealth)
    {
        ShowHurt(hit.VictimId);
        PlayerFigure? victim = FigureOf(hit.VictimId, own);
        if (victim is null)
        {
            return;
        }

        Weapon? weapon = hit.Shot.Weapon < weapons.All.Count ? weapons[hit.Shot.Weapon] : null;
        float height = hit.Zone switch { HitZone.Head => 1.62f, HitZone.Stomach => 1.05f, HitZone.Legs => 0.55f, _ => 1.32f };
        Vector3 point = victim.Position + new Vector3(0, height * (victim.IsLow ? PlayerState.CrouchingHeight / PlayerState.StandingHeight : 1), 0);
        bool blast = weapon is { IsGrenade: true } or { Projectile.Radius: > 0 } or null;
        Vector3 origin = point;
        if (blast && m_Blasts.Where(entry => m_Time - entry.Time < HitMemory && entry.Position.DistanceTo(point) < entry.Radius + 2)
            .OrderBy(entry => entry.Position.DistanceTo(point)).Select(entry => (Vector3?)entry.Position).FirstOrDefault() is Vector3 middle)
        {
            origin = middle;
        }
        else if (hit.ShooterId != hit.VictimId && FigureOf(hit.ShooterId, own) is PlayerFigure shooter)
        {
            origin = shooter.Position + new Vector3(0, 1.45f, 0);
        }

        Vector3 way = point - origin;
        Vector3 direction = way.Length() > 0.05f ? way.Normalized() : Vector3.Zero;
        float strength = blast && direction != Vector3.Zero ? 1 : weapon?.Class is WeaponClass.Shotgun or WeaponClass.Sniper ? 0.8f : Mathf.Clamp(hit.Damage / 150f, 0, 0.7f);
        if (hit.Killed)
        {
            m_LastHits[hit.VictimId] = new LastHit(direction, strength, m_Time);
        }

        // Paint, sparks and confetti hurt without a wound. A thing that bleeds would tell who hides in it.
        if (weapon is null || weapon.Look is not (ShotLook.Bullet or ShotLook.Hidden or ShotLook.Whip) || victim.IsDisguised || direction == Vector3.Zero || Settings.Blood <= 0)
        {
            return;
        }

        float share = hit.Damage / (float)Math.Max(1, maxHealth);
        if (hit.VictimId == own)
        {
            // Not in front of the own eyes. What flies onto the wall behind can be seen when turning around.
            point += direction * 0.45f;
        }

        // A kill counts like the strongest hit if somebody wants to see it.
        m_Impacts.ShowBlood(point, direction, hit.Killed && Settings.Blood > 2 ? 1 : share, Settings.Blood, Eye);
        // The bullet enters on the side of the shooter.
        victim.AddStain(hit.Zone, point - (direction * 0.18f), direction, (Settings.Blood == 1 ? 0.13f : 0.2f) + (share * 0.12f), Settings.Blood == 1 ? 2 : 5 + ((Settings.Blood - 2) * 4));
    }

    private PlayerFigure? FigureOf(ushort playerId, ushort own) => playerId == own ? m_Self : m_Figures.GetValueOrDefault(playerId);

    public void ShowThrow(ushort playerId)
    {
        if (m_Figures.TryGetValue(playerId, out PlayerFigure? figure))
        {
            figure.ShowThrow();
        }
    }

    /// <summary>A new figure takes a while. Behind the loading screen they come one after the other, so that the screen goes on.</summary>
    public bool OneFigurePerPicture { get; set; }

    /// <summary>Not everybody has a figure yet.</summary>
    public bool MissesFigures { get; private set; }

    /// <param name="client">Its mode may lay down bodies by script. They appear when the figure has finished falling.</param>
    public void ShowEntities(IReadOnlyCollection<RemoteEntity> entities, GameClient client, float delta)
    {
        bool scriptBodies = !ModeOf(client).Corpses;
        foreach (RemoteEntity entity in entities)
        {
            if (!m_Entities.TryGetValue(entity, out (Node3D Node, double Born) shown))
            {
                m_Entities[entity] = shown = (CreateEntity(entity.Description, client.Weapons), m_Time);
                AddChild(shown.Node);
                shown.Node.Position = ToGodot(entity.Position);
                if (CreatureMotion.Find(shown.Node) is CreatureMotion motion)
                {
                    m_Creatures[entity] = motion;
                }
            }

            Vector3 way = ToGodot(entity.Position) - shown.Node.Position;
            shown.Node.Position += way * (1 - Mathf.Exp(-20 * delta));
            if (entity.Description.Hovers)
            {
                // Each one a little different, so they do not dance in step.
                float time = (float)m_Time + entity.Description.Id;
                shown.Node.Position = ToGodot(entity.Position) + new Vector3(0, Mathf.Sin(time * 1.9f) * HoverMeters, 0);
                shown.Node.RotationDegrees = ToGodot(entity.Description.Rotation) + new Vector3(0, time * HoverDegrees % 360, 0);
            }

            if (entity.Description.Shape == "sphere" && client.Weapons.All.Any(weapon => weapon.IsThrown && weapon.Projectile!.Model == entity.Description.Model))
            {
                // Head over heels on its way, and with the point ahead as soon as it sticks.
                float turned = way.Length() > 0.05f ? (float)(m_Time - shown.Born) * KnifeTurnsPerSecond * Mathf.Tau : 0;
                shown.Node.Basis = Basis.FromEuler(ToGodot(entity.Description.Rotation) * (Mathf.Pi / 180)) * new Basis(Vector3.Right, -turned);
            }

            if (m_Creatures.TryGetValue(entity, out CreatureMotion? creature))
            {
                creature.Update(delta);
            }

            if (scriptBodies && m_Time - shown.Born < 5 && client.Weapons.All.All(weapon => weapon.Model != entity.Description.Model))
            {
                shown.Node.Visible = m_Time - shown.Born > 0.15 && !m_Corpses.FallsAt(ToGodot(entity.Position));
            }
        }

        foreach (RemoteEntity gone in m_Entities.Keys.Where(entity => !entities.Contains(entity)).ToList())
        {
            m_Entities[gone].Node.QueueFree();
            m_Entities.Remove(gone);
            m_Creatures.Remove(gone);
        }
    }

    /// <summary>Places that the mode has marked.</summary>
    public void ShowMarkers(IReadOnlyCollection<MarkerMessage> markers, float delta)
    {
        if (m_GameMap is not null)
        {
            m_Markers.Show(markers, m_GameMap, delta);
        }
    }

    public void ShowLine(Vector3 from, Vector3 to, Color color, float seconds)
    {
        if (from.DistanceTo(to) > 0.05f)
        {
            AddBeam(from, to, 0.02f, new StandardMaterial3D { AlbedoColor = color, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded }, seconds);
        }
    }

    public void ShowSmoke(Vector3 position, float radius, float seconds)
    {
        var cloud = new SmokeCloud(radius, seconds, m_SmokeLight, OpenSkyAt(position + (Vector3.Up * 1.2f)), place => SunAt(position + place)) { Position = position };
        AddChild(cloud);
        m_Clouds.Add(cloud);
    }

    /// <summary>A new round: nothing of the last one stays.</summary>
    public void ClearField()
    {
        m_Corpses.Clear();
        m_Impacts.Clear();
        m_LastHits.Clear();
        // Some of them are gone by themselves already.
        m_Clouds.Where(IsInstanceValid).ToList().ForEach(cloud => cloud.QueueFree());
        m_Clouds.Clear();
        m_Fires.Where(IsInstanceValid).ToList().ForEach(fire => fire.QueueFree());
        m_Fires.Clear();
        ClearFire();
        Wind.Calm();
        m_Swinging.Calm();
    }

    /// <param name="seconds">0 if the fire at this place goes out.</param>
    public void ShowFire(Vector3 position, float radius, float seconds, AudioStream? sound)
    {
        m_Fires.RemoveAll(fire => fire.IsOver);
        if (seconds <= 0)
        {
            m_Fires.Where(fire => fire.Position.DistanceTo(position) < 0.1f).ToList().ForEach(fire => fire.Extinguish());
            return;
        }

        var patch = new FirePatch(radius, seconds, sound) { Position = position };
        AddChild(patch);
        m_Fires.Add(patch);
    }

    public bool HasSmoke => m_Clouds.Count > 0;

    /// <summary>Of the last cloud. Two at once are nearly always close to each other.</summary>
    public Color SmokeColor => m_Clouds.Count > 0 && IsInstanceValid(m_Clouds[^1]) ? m_Clouds[^1].Inside : Colors.Gray;

    /// <summary>0 to 1, how thick the smoke is at one place.</summary>
    public float SmokeAt(Vector3 position)
    {
        m_Clouds.RemoveAll(cloud => cloud.IsOver);
        return m_Clouds.Select(cloud => cloud.DensityAt(position)).DefaultIfEmpty().Max();
    }

    /// <summary>Something has broken, and its parts lie around until the next round.</summary>
    /// <param name="few">Only crumbs, because there are real parts as well.</param>
    public void Litter(DecorPiece piece, bool few = false)
    {
        (int amount, Vector3 shape, Color color) = DecorView.RemainsOf(piece.Type);
        (amount, shape) = few ? (amount / 2, shape * 0.35f) : (amount, shape);
        m_Impacts.Litter(ToGodot(piece.Center), 0.35f + (piece.Type.Extent.X * 0.7f), amount, shape, color);
    }

    /// <summary>A shot or a blow has left a trace on a loose thing.</summary>
    public void HitThing(DecorMaterial material, Vector3 place, Vector3 direction)
    {
        SurfaceKind kind = SurfaceOf(material);
        m_Impacts.ShowDust(kind, place - (direction * 0.03f), (-direction + (Vector3.Up * 0.3f)).Normalized(), Eye);
        PlayImpact(kind, place, thin: true);
    }

    /// <summary>A loose thing has hit the ground. Heavy ones sound deeper.</summary>
    public void LandThing(DecorInfo type, Vector3 place, float speed) => Land(type.Kind, type.TumbleShape.Kilos, place, speed);

    /// <summary>A crate or a car falls down and stirs up dust.</summary>
    private void LandLarge(MapThing thing, Vector3 place, float speed)
    {
        Land(thing.Material, thing.Shape.Kilos, place, speed);
        if (speed > 1.5f)
        {
            m_Impacts.ShowDust(SurfaceKind.Concrete, place + (Vector3.Up * 0.1f), Vector3.Up, Eye);
        }
    }

    private ThingView? m_Things;

    /// <summary>See <see cref="ThingView.Settled"/>.</summary>
    public event Action<int, Transform3D>? VehicleSettled;

    /// <summary>Large things follow what the client knows.</summary>
    public void ShowThings(ThingField field, double seconds) => m_Things?.Show(field, seconds);

    private void Land(DecorMaterial material, float kilos, Vector3 place, float speed)
    {
        const float loudest = 5;
        SurfaceKind kind = SurfaceOf(material);
        string[] files = material == DecorMaterial.Metal ? m_SheetSounds : material == DecorMaterial.Cardboard ? m_ThudSounds : m_ImpactSounds[(int)kind];
        float distance = Mathf.Clamp(12 + (kilos * 0.7f), 12, 35), volume = Mathf.Clamp(speed / loudest, 0.12f, 1);
        if (m_Time >= m_NextLanding && place.DistanceTo(Eye) < distance && m_Assets!.AnyOf(files) is AudioStream sound)
        {
            m_NextLanding = m_Time + ImpactPause;
            m_Sounds.Play(place, sound, distance, (0.92f + (GD.Randf() * 0.12f)) * Mathf.Clamp(1.12f - (0.13f * Mathf.Log(1 + kilos)), 0.62f, 1.1f), volume);
        }
    }

    private static readonly string[] m_ThudSounds = [.. Enumerable.Range(1, 3).Select(take => $"base:assets/sounds/land_earth_{take}.ogg")];
    private double m_NextLanding;

    private static SurfaceKind SurfaceOf(DecorMaterial material) => material switch
    {
        DecorMaterial.Wood => SurfaceKind.Wood,
        DecorMaterial.Metal => SurfaceKind.Metal,
        DecorMaterial.Glass => SurfaceKind.Glass,
        DecorMaterial.Ceramic => SurfaceKind.Tiles,
        DecorMaterial.Cardboard => SurfaceKind.Sand,
        DecorMaterial.Plant => SurfaceKind.Grass,
        _ => SurfaceKind.Plastic,
    };

    public void Wade(Vector3 place)
    {
        for (int i = 0; i < 3; i++)
        {
            m_Impacts.Wade(place + new Vector3((i * 1.1f) - 1, -0.3f, (i % 2 * 0.8f) - 0.4f), 1.5f + i, Eye, 0.3f + (i * 0.35f));
        }
    }

    /// <summary>For the pictures of the automatic tour.</summary>
    public void Bleed(Vector3 place, Vector3 direction)
    {
        for (int i = 0; i < 3; i++)
        {
            m_Impacts.ShowBlood(place, direction, 1, 3, Eye);
        }

        m_Impacts.ShowPool(place - (direction * 0.4f) + (Vector3.Down * 1.2f));
    }

    /// <summary>For the pictures of the automatic tour: bullets that go through wood and end behind it.</summary>
    public void Pierce(Vector3 eye, Vector3 target, float behind)
    {
        for (int i = 0; i < 9; i++)
        {
            Vector3 aim = target + (new Vector3(GD.Randf() - 0.5f, GD.Randf() - 0.5f, GD.Randf() - 0.5f) * 0.7f);
            m_Impacts.ShowPassed(eye, aim + ((aim - eye).Normalized() * behind), eye);
        }
    }

    /// <summary>For the pictures of the automatic tour: many shots at one place, an explosion beside it, and steps in water.</summary>
    public void Demolish(Vector3 eye, Vector3 target)
    {
        if (m_GameMap is null)
        {
            return;
        }

        for (int i = 0; i < 150; i++)
        {
            Vector3 aim = target + (new Vector3(GD.Randf() + GD.Randf() - 1, (GD.Randf() + GD.Randf() - 1) * 0.7f, GD.Randf() + GD.Randf() - 1) * 1.1f);
            Vector3 way = (aim - eye).Normalized();
            if (m_GameMap.FirstHit(ToCore(eye), ToCore(way), 60) is (float distance, _))
            {
                m_Impacts.ShowPassed(eye, eye + (way * distance), eye);
                m_Impacts.ShowBullet(eye, eye + (way * distance), eye);
            }
        }

        Vector3 back = (eye - target).Normalized();
        Vector3 side = back.Cross(Vector3.Up).Normalized();
        Vector3 blast = target + (back * 0.6f) + (side * 1.9f);
        if (m_GameMap.FirstHit(ToCore(blast), -System.Numerics.Vector3.UnitY, 10) is (float down, _))
        {
            m_Impacts.ShowExplosion(blast + (Vector3.Down * (down - 0.15f)), 5);
        }

        for (int i = 0; i < 4; i++)
        {
            if (m_GameMap.FirstHit(ToCore(target + (side * ((i * 0.9f) - 1.3f)) + Vector3.Up), -System.Numerics.Vector3.UnitY, 10) is (float ground, _))
            {
                m_Impacts.Wade(target + (side * ((i * 0.9f) - 1.3f)) + (Vector3.Up * (1 - ground)), i == 3 ? 2.6f : 1, eye);
            }
        }
    }

    /// <summary>The end of a whip: a few short sparks across its way.</summary>
    private void ShowCrack(Vector3 place, Vector3 way)
    {
        if (place.DistanceTo(Eye) < 0.8f)
        {
            return;
        }

        Vector3 side = (Mathf.Abs(way.Y) > 0.95f ? Vector3.Right : Vector3.Up).Cross(way).Normalized();
        for (int i = 0; i < 6; i++)
        {
            Vector3 spark = ((side.Rotated(way, (i * Mathf.Tau / 6) + 0.3f) * 0.8f) - (way * 0.5f)).Normalized();
            AddBeam(place + (spark * 0.05f), place + (spark * (i % 2 == 0 ? 0.22f : 0.14f)), 0.007f, m_SparkMaterial, 0.07);
        }

        AddTemporary(new OmniLight3D { Position = place - (way * 0.15f), LightColor = new Color(0.7f, 0.85f, 1), LightEnergy = 1.2f, OmniRange = 2 }, 0.05);
    }

    private void AddTemporary(Node3D node, double seconds)
    {
        AddChild(node);
        m_Temporary.Add((node, seconds));
    }

    private void AddBeam(Vector3 from, Vector3 to, float width, Material material, double seconds)
    {
        var beam = new MeshInstance3D
        {
            Mesh = new BoxMesh { Size = new Vector3(width, width, from.DistanceTo(to)) },
            MaterialOverride = material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddTemporary(beam, seconds);
        Vector3 up = Mathf.Abs((to - from).Normalized().Y) > 0.99f ? Vector3.Right : Vector3.Up;
        beam.LookAtFromPosition((from + to) / 2f, to, up);
    }

    private Node3D CreateEntity(EntityMessage description, WeaponCatalog weapons)
    {
        Vector3 size = ToGodot(description.Size);
        if (m_Assets!.CreateModel(description.Model) is Node3D model)
        {
            // Scripts give the size for touching, the model has its natural size.
            model.RotationDegrees = ToGodot(description.Rotation);
            // What was thrown or shot keeps its own colors. The rag of a fire bottle is no flag.
            if (weapons.All.All(weapon => weapon.Model != description.Model && weapon.Projectile?.Model != description.Model))
            {
                FlagCloth.Dress(model, description.Color);
            }

            return model;
        }

        return new MeshInstance3D
        {
            Mesh = description.Shape == "sphere" ? new SphereMesh { Radius = size.X / 2, Height = size.Y } : new BoxMesh { Size = size },
            MaterialOverride = new StandardMaterial3D { AlbedoColor = Color.FromString(description.Color, Colors.Gray), Roughness = 0.6f },
            RotationDegrees = ToGodot(description.Rotation),
        };
    }

    /// <param name="disguiseOf">Only for a replay. Then size and worn things come from the players as well, and not from what is true right now.</param>
    public void ShowPlayers(IReadOnlyList<PlayerSnapshot> players, GameClient client, float delta, ushort hidden = 0, Func<ushort, DisguiseMessage?>? disguiseOf = null)
    {
        MissesFigures = false;
        bool created = false;
        foreach (PlayerSnapshot player in players)
        {
            if (!m_Figures.TryGetValue(player.PlayerId, out PlayerFigure? figure))
            {
                if (created && OneFigurePerPicture)
                {
                    MissesFigures = true;
                    continue;
                }

                created = true;
                m_Figures[player.PlayerId] = figure = new PlayerFigure(m_Assets!);
                figure.Stepped += PlayStep;
                figure.Landed += PlayLanding;
                figure.Ground = FootingAt;
                figure.GroundBelow = GroundBelow;
                AddChild(figure);
            }

            bool friend = client.Session.HasTeams && player.Team == client.Team;
            string name = client.Roster.FirstOrDefault(entry => entry.PlayerId == player.PlayerId).Name ?? "";
            figure.Show(player, client.Weapons, client.GetCosmetics(player.PlayerId), disguiseOf is null ? client.GetDisguise(player.PlayerId) : disguiseOf(player.PlayerId), name, friend, delta, disguiseOf is null ? client.GetSize(player.PlayerId) : player.Size, client.Session.Movement.ReloadTime);
            figure.Wear(disguiseOf is null ? client.GetWorn(player.PlayerId) : player.Worn);
            figure.Visible &= player.PlayerId != hidden;
            if (!player.Alive && figure.Lives && LayDown(figure, player.PlayerId, client, own: false))
            {
                // The next life gets a figure of its own.
                m_Figures.Remove(player.PlayerId);
            }
        }

        foreach (ushort gone in m_Figures.Keys.Where(id => players.All(player => player.PlayerId != id)).ToList())
        {
            m_Figures[gone].QueueFree();
            m_Figures.Remove(gone);
        }
    }

    /// <summary>The own body: its shadow with the weapon in the hands, and the legs when looking down.</summary>
    /// <param name="shown">False while the player looks like a thing.</param>
    public void ShowSelf(in PlayerSnapshot self, GameClient client, bool shown, float delta)
    {
        if (m_Self is null && self.Alive)
        {
            m_Self = new PlayerFigure(m_Assets!, FigureRole.Shadow);
            m_Self.Stepped += PlayOwnStep;
            m_Self.Landed += PlayOwnLanding;
            m_Self.Ground = FootingAt;
            m_Self.GroundBelow = GroundBelow;
            AddChild(m_Self);
        }

        Cosmetics cosmetics = client.GetCosmetics(self.PlayerId);
        m_Self?.Show(self, client.Weapons, cosmetics, client.GetDisguise(self.PlayerId), "", friend: false, delta, client.GetSize(self.PlayerId), client.Session.Movement.ReloadTime);
        m_Self?.Wear(client.GetWorn(self.PlayerId));
        if (m_Self is not null)
        {
            m_Self.Visible &= shown;
            if (!self.Alive && LayDown(m_Self, self.PlayerId, client, own: true))
            {
                m_Self = null;
            }
        }

        bool legs = shown && self.Alive && Settings.ShowOwnLegs && self.Pitch < LegsFrom;
        if (legs && m_OwnLegs is null)
        {
            m_OwnLegs = new PlayerFigure(m_Assets!, FigureRole.Legs);
            AddChild(m_OwnLegs);
        }

        if (m_OwnLegs is null)
        {
            return;
        }

        if (legs)
        {
            // A step back, otherwise the camera would look into the open waist.
            var back = new System.Numerics.Vector3(MathF.Sin(self.Yaw), 0, MathF.Cos(self.Yaw));
            m_OwnLegs.Show(self with { Position = self.Position + (back * LegsBehind) }, client.Weapons, cosmetics, null, "", friend: false, delta);
        }

        m_OwnLegs.Visible = legs;
        m_OwnLegs.ProcessMode = legs ? ProcessModeEnum.Inherit : ProcessModeEnum.Disabled;
    }

    private static GameModeInfo ModeOf(GameClient client) => client.Mode;

    /// <summary>Turns the figure of somebody who has died into a body. Returns false as long as it is not known what has happened.</summary>
    private bool LayDown(PlayerFigure figure, ushort playerId, GameClient client, bool own)
    {
        GameModeInfo mode = ModeOf(client);
        bool known = m_LastHits.Remove(playerId, out LastHit hit) && m_Time - hit.Time < HitMemory;
        if (!known && figure.DeadFor < DeathPatience)
        {
            return false;
        }

        // Without a deadly hit the player was only taken out of the game, or fell out of the world. In a secret mode nobody is told.
        if ((!known && !mode.Secret) || m_GameMap is null)
        {
            figure.QueueFree();
            return true;
        }

        System.Numerics.Vector3 place = ToCore(figure.Position);
        uint seed = FallPlan.SeedOf(playerId, place);
        if (!mode.Corpses)
        {
            FallLikeTheScript(figure, place, own);
            return true;
        }

        bool funny = FallPlan.Roll(seed, 10) < Settings.FunnyFallPercent && figure.CanFall(FallStyle.Funny);
        if (FallPlan.Create(m_GameMap, place, figure.Rotation.Y, ToCore(hit.Direction), hit.Strength, seed, funny) is not FallPlan plan)
        {
            figure.QueueFree();
            return true;
        }

        // The weapon of the hands may lie on the ground already.
        m_Corpses.Add(figure, plan, Settings.CorpseSeconds, Settings.MaxCorpses, keepsWeapon: !mode.Drops, own);
        if (FallPlan.Roll(seed, 11) < Settings.ScreamPercent && m_Assets!.Sound(m_Screams[FallPlan.Roll(seed, 12) * m_Screams.Length / 100]) is AudioStream scream)
        {
            m_Sounds.Play(figure.Position + (Vector3.Up * 1.4f), scream, ScreamDistance, 0.94f + (FallPlan.Roll(seed, 13) * 0.0014f), unit: 6);
        }

        return true;
    }

    /// <summary>The script puts its body where the player has died, lying forwards with its middle there. The figure falls exactly into it.</summary>
    private void FallLikeTheScript(PlayerFigure figure, System.Numerics.Vector3 place, bool own)
    {
        const float middle = 0.79f;
        float yaw = figure.Rotation.Y;
        float ground = m_GameMap!.FirstHit(place + new System.Numerics.Vector3(0, 0.5f, 0), -System.Numerics.Vector3.UnitY, 40)?.Distance - 0.5f ?? 0;
        System.Numerics.Vector3 rest = place + new System.Numerics.Vector3(MathF.Sin(yaw) * middle, -ground, MathF.Cos(yaw) * middle);
        m_Corpses.Add(figure, new FallPlan(FallStyle.Forward, yaw, rest, 0, 0, 0), 0, Settings.MaxCorpses, keepsWeapon: false, own);
    }

    private void PlayStep(PlayerFigure figure)
    {
        if (figure.Visible && !figure.IsDisguised)
        {
            Splash(figure);
            StepOnGlass(figure);
            if (m_Impacts.StepsAt(figure.Position) is StepKind kind)
            {
                PlayAny(Footsteps.FilesOf(kind), figure.Position, Footsteps.Distance, Footsteps.NearDistance);
            }
        }
    }

    private void PlayLanding(PlayerFigure figure, float fall)
    {
        if (figure.Visible && !figure.IsDisguised)
        {
            Splash(figure);
            StepOnGlass(figure);
            if (figure.Position.DistanceTo(Eye) < Footsteps.Distance && m_Assets!.AnyOf(Footsteps.LandingsOf(m_Impacts.StepsAt(figure.Position) ?? StepKind.Deep)) is AudioStream sound)
            {
                m_Sounds.Play(figure.Position, sound, Footsteps.Distance, PitchOfLanding(fall), LevelOfLanding(fall), Footsteps.NearDistance);
            }
        }
    }

    private void PlayOwnLanding(PlayerFigure figure, float fall)
    {
        Splash(figure);
        StepOnGlass(figure);
        if (m_Assets!.AnyOf(Footsteps.LandingsOf(m_Impacts.StepsAt(figure.Position) ?? StepKind.Deep)) is AudioStream sound)
        {
            PlayOwn(sound, PitchOfLanding(fall), LevelOfLanding(fall));
        }
    }

    /// <summary>A jump from the spot is about one meter high.</summary>
    private static float LevelOfLanding(float fall) => Mathf.Clamp(0.65f + (fall * 0.25f), 0.75f, 1);

    /// <summary>The deeper the fall, the heavier it sounds.</summary>
    private static float PitchOfLanding(float fall) => Mathf.Clamp(1.06f - (fall * 0.04f), 0.86f, 1.04f) * (0.97f + (GD.Randf() * 0.06f));

    private void PlayOwn(AudioStream sound, float pitch, float volume = 1)
    {
        m_OwnSteps.Stream = sound;
        m_OwnSteps.PitchScale = pitch;
        m_OwnSteps.VolumeDb = OwnStepDecibel + Mathf.LinearToDb(volume);
        m_OwnSteps.Play();
    }

    /// <summary>What is right below the feet. At an edge the middle of the body may already be over the hole.</summary>
    private Footing FootingAt(Vector3 feet)
    {
        const float above = 0.3f;
        const float below = 0.12f;
        if (m_GameMap is null)
        {
            return Footing.Air;
        }

        StepKind? kind = m_Impacts.StepsAt(feet);
        if (kind is null)
        {
            return Footing.Swims;
        }

        foreach ((float x, float z) in m_Soles)
        {
            if (m_GameMap.FirstHit(ToCore(feet) + new System.Numerics.Vector3(x, above, z), -System.Numerics.Vector3.UnitY, above + below) is not null)
            {
                return kind == StepKind.Deep ? Footing.Deep : Footing.Ground;
            }
        }

        return Footing.Air;
    }

    /// <summary>Rings and drops around feet in the water. The first step into it is the largest one.</summary>
    private void Splash(PlayerFigure figure)
    {
        bool wet = m_Impacts.GroundAt(figure.Position) == SurfaceKind.Water;
        if (wet)
        {
            m_Impacts.Wade(figure.Position, m_Wet.Contains(figure.GetInstanceId()) ? 1 : 2.6f, Eye);
            m_Wet.Add(figure.GetInstanceId());
        }
        else
        {
            m_Wet.Remove(figure.GetInstanceId());
        }
    }

    private void PlayOwnStep(PlayerFigure figure)
    {
        Splash(figure);
        StepOnGlass(figure);
        if (m_Impacts.StepsAt(figure.Position) is StepKind kind && m_Assets!.AnyOf(Footsteps.FilesOf(kind)) is AudioStream step)
        {
            PlayOwn(step, 0.94f + (GD.Randf() * 0.12f));
        }
    }

    private void PlayAny(string[] files, Vector3 position, float distance, float unit = 0)
    {
        if (position.DistanceTo(Eye) < distance && m_Assets!.AnyOf(files) is AudioStream sound)
        {
            m_Sounds.Play(position, sound, distance, 0.94f + (GD.Randf() * 0.12f), unit: unit);
        }
    }

    /// <summary>Light for the hands: like the place where the player stands.</summary>
    private void UpdateViewLight(float delta)
    {
        if (!m_HasViewSun || m_GameMap is null)
        {
            return;
        }

        bool inShade = m_Impacts.IsInShade(Eye - new Vector3(0, 0.15f, 0), m_Sun.Basis.Z);
        m_SunShare = Mathf.Lerp(m_SunShare, inShade ? 0 : 1, 1 - Mathf.Exp(-12 * delta));
        m_ViewSun.LightEnergy = m_Sun.LightEnergy * m_SunShare;
        m_ViewSun.Visible = m_SunShare > 0.01f;
    }

    /// <param name="held">What the shooter has in the hands.</param>
    /// <param name="aim">Where the shooter looks.</param>
    public void ShowShot(Vector3 from, IReadOnlyList<TraceResult> ends, Weapon weapon, uint seed, WeaponModel? held = null, Vector3 aim = default)
    {
        if (weapon.Projectile is not null || ends.Count == 0)
        {
            return;
        }

        Vector3 first = ToGodot(ends[0].End);
        switch (weapon.Look)
        {
            case ShotLook.Flame:
                AddTemporary(Effects.Jet(from, first), Effects.FlameSeconds + 0.1);
                AddTemporary(new OmniLight3D { Position = from.Lerp(first, 0.4f), LightColor = new Color(1, 0.5f, 0.16f), LightEnergy = 1.6f, OmniRange = 6 }, 0.12);
                return;
            case ShotLook.Confetti:
                AddTemporary(Effects.Confetti(from, (first - from).Normalized()), Effects.ConfettiSeconds + 0.2);
                return;
            case ShotLook.Spark:
                AddBeam(from, first, 0.006f, m_SparkMaterial, 0.35);
                AddBeam(from + new Vector3(0, -0.02f, 0), first + new Vector3(0, -0.12f, 0), 0.006f, m_SparkMaterial, 0.35);
                AddTemporary(new OmniLight3D { Position = from, LightColor = new Color(0.5f, 0.75f, 1), LightEnergy = 2, OmniRange = 3 }, 0.12);
                return;
            case ShotLook.Paint:
                ShowPaint(first, weapon, from, seed);
                return;
            case ShotLook.Whip:
                // The cord needs some room, also if somebody stands right in front of it.
                AddTemporary(new WhipCord(held, from, from.DistanceTo(first) < 1.5f ? from + (aim * 1.5f) : first, ShowCrack), WhipCord.Seconds);
                break;
        }

        foreach (TraceResult end in ends)
        {
            Vector3 to = ToGodot(end.End);
            float length = from.DistanceTo(to);
            if (end.ShieldOf != 0)
            {
                StrikeShield(end, from, to, weapon);
                continue;
            }

            if (weapon.Class == WeaponClass.Melee || length < 0.5f)
            {
                continue;
            }

            if (weapon.Look == ShotLook.Bullet)
            {
                AddBeam(from, to, 0.012f, m_TracerMaterial, TracerSeconds);
            }

            if (m_Impacts.ShowPassed(from, to, Eye) is (SurfaceKind skin, Vector3 hole) && weapon.Look == ShotLook.Bullet)
            {
                PlayImpact(skin, hole, thin: true);
            }

            if (length < weapon.Range - 1 && m_Impacts.ShowBullet(from, to, Eye) is (SurfaceKind kind, Vector3 place) && weapon.Look == ShotLook.Bullet)
            {
                PlayImpact(kind, place);
            }
        }
    }

    /// <summary>Not more than a few in a row, they would only cover each other.</summary>
    /// <param name="thin">Sheet metal with nothing behind it.</param>
    private void PlayImpact(SurfaceKind kind, Vector3 place, bool thin = false)
    {
        if (m_Time >= m_NextImpactSound && place.DistanceTo(Eye) < ImpactDistance)
        {
            m_NextImpactSound = m_Time + ImpactPause;
            PlayAny(thin && kind == SurfaceKind.Metal ? m_SheetSounds : kind == SurfaceKind.Glass ? m_GlassCrackSounds : m_ImpactSounds[(int)kind], place, ImpactDistance);
        }
    }

    private void ShowPaint(Vector3 to, Weapon weapon, Vector3 from, uint seed)
    {
        var material = new StandardMaterial3D { AlbedoColor = Effects.PartyColor(seed), Roughness = 0.35f };
        AddBeam(from.Lerp(to, 0.35f), from.Lerp(to, 0.55f), 0.03f, material, 0.06);
        if (from.DistanceTo(to) > weapon.Range - 1 || m_Temporary.Count >= MaxTemporary)
        {
            return;
        }

        // Some drops around the spot. Half of each one is inside of the wall.
        for (int i = 0; i < 5; i++)
        {
            float size = i == 0 ? 0.11f : 0.02f + (GD.Randf() * 0.04f);
            Vector3 offset = i == 0 ? Vector3.Zero : new Vector3(GD.Randf() - 0.5f, GD.Randf() - 0.5f, GD.Randf() - 0.5f) * 0.32f;
            AddTemporary(new MeshInstance3D
            {
                Mesh = new SphereMesh { Radius = size, Height = size, RadialSegments = 12, Rings = 6 },
                MaterialOverride = material,
                Position = to + offset,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            }, PaintSeconds);
        }
    }

    public void PlayAt(Vector3 position, AudioStream sound, float maxDistance, float pitch = 1, float volume = 1) =>
        m_Sounds.Play(position, sound, maxDistance, pitch, volume);

    public override void _Process(double delta)
    {
        ShaderWarmUp.MarkLongPicture(m_SightGlass.IsDrawn ? $"scope {m_SightGlass.PictureSize.X}" : "no scope");
        m_Time += delta;
        Wind.Step((float)delta);
        m_Swinging.Step((float)delta);
        UpdateViewLight((float)delta);
        UpdateLampShadows((float)delta);
        UpdateWindows((float)delta);
        UpdateLens((float)delta);
        UpdateRays((float)delta);
        UpdateMirrors((float)delta);
        UpdateFire((float)delta);
        UpdateRain((float)delta);
        KeepLeftovers();
        for (int i = m_Temporary.Count - 1; i >= 0; i--)
        {
            (Node3D node, double left) = m_Temporary[i];
            if (left <= delta)
            {
                node.QueueFree();
                m_Temporary.RemoveAt(i);
            }
            else
            {
                m_Temporary[i] = (node, left - delta);
            }
        }
    }

    /// <summary>What may lie around on this screen. Also for the map that was built a moment ago.</summary>
    private void KeepLeftovers()
    {
        m_Impacts.Keep(Settings.DebrisStays, Settings.MarksStay, Settings.BloodStays);
        if (m_Breaks is not null)
        {
            m_Breaks.Stays = Settings.DebrisStays;
        }

        if (m_Glass is not null)
        {
            m_Glass.Stays = Settings.ShardsStay;
        }
    }

    internal static System.Numerics.Vector3 ToCore(Vector3 value) => new(value.X, value.Y, value.Z);

    /// <param name="Direction">Of the bullet or the blast, zero if nobody knows it.</param>
    private readonly record struct LastHit(Vector3 Direction, float Strength, double Time);
}
