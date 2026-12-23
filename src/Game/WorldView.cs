using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SubnetZero.Core;
using SubnetZero.Net;

namespace SubnetZero.Game;

/// <summary>Draws the map, the light, the other players, objects of mods and shots.</summary>
public sealed partial class WorldView : Node3D
{
    private const double TracerSeconds = 0.07;
    private const double ImpactSeconds = 20;
    private const int MaxImpacts = 200;
    private const double FlashSeconds = 0.045;
    private const double PaintSeconds = 9;

    private readonly Dictionary<ushort, PlayerFigure> m_Figures = [];
    private readonly Dictionary<RemoteEntity, Node3D> m_Entities = [];
    private readonly List<SmokeCloud> m_Clouds = [];
    private readonly List<SmokeCloud> m_Dust = [];
    private readonly List<FirePatch> m_Fires = [];
    private readonly List<(Node3D Node, double Left)> m_Temporary = [];
    private readonly StandardMaterial3D m_TracerMaterial = new()
    {
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        AlbedoColor = new Color(1f, 0.85f, 0.45f, 0.7f),
    };

    private readonly StandardMaterial3D m_SparkMaterial = new() { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = new Color(0.65f, 0.85f, 1) };
    private readonly StandardMaterial3D m_HoleMaterial = new()
    {
        Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        Roughness = 1,
        // Dark in the middle, broken light edge around it.
        AlbedoTexture = new GradientTexture2D
        {
            Width = 64,
            Height = 64,
            Gradient = new Gradient
            {
                Colors = [new Color(0.02f, 0.02f, 0.02f), new Color(0.05f, 0.05f, 0.05f), new Color(0.6f, 0.58f, 0.55f, 0.75f), new Color(0.5f, 0.48f, 0.46f, 0.3f), new Color(0.4f, 0.4f, 0.4f, 0)],
                Offsets = [0, 0.26f, 0.36f, 0.62f, 1],
            },
            Fill = GradientTexture2D.FillEnum.Radial,
            FillFrom = new Vector2(0.5f, 0.5f),
            FillTo = new Vector2(1, 0.5f),
        },
    };

    private readonly StandardMaterial3D m_FlashMaterial = new()
    {
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        BlendMode = BaseMaterial3D.BlendModeEnum.Add,
        BillboardMode = BaseMaterial3D.BillboardModeEnum.Enabled,
        AlbedoTexture = new GradientTexture2D
        {
            Gradient = new Gradient { Colors = [new Color(1, 0.95f, 0.8f), new Color(1, 0.6f, 0.2f, 0.6f), new Color(1, 0.4f, 0.1f, 0)], Offsets = [0, 0.3f, 1] },
            Fill = GradientTexture2D.FillEnum.Radial,
            FillFrom = new Vector2(0.5f, 0.5f),
            FillTo = new Vector2(1, 0.5f),
        },
    };

    private readonly QuadMesh m_HoleMesh = new() { Size = Vector2.One * 0.11f };
    private ModAssets? m_Assets;
    private GameMap? m_GameMap;
    private Node3D m_Map = new();
    private Godot.Environment? m_Environment;
    private readonly DirectionalLight3D m_Sun = new()
    {
        ShadowEnabled = true,
        LightAngularDistance = 0.5f,
        ShadowBlur = 1.2f,
    };

    public static Color TeamColor(byte team) => team == 1 ? new Color(0.24f, 0.4f, 0.72f) : new Color(0.72f, 0.24f, 0.19f);

    public static Vector3 ToGodot(System.Numerics.Vector3 value) => new(value.X, value.Y, value.Z);

    /// <param name="quality">0 = low, 1 = medium, 2 = high. Only changes effects, never what can be seen.</param>
    public void Build(GameMap map, ModAssets assets, int quality)
    {
        // A second call replaces the old map.
        m_Assets = assets;
        m_GameMap = map;
        ClearSmoke();
        m_Map.QueueFree();
        m_Map = new Node3D();
        AddChild(m_Map);
        if (m_Environment is null)
        {
            AddLight(quality);
        }

        SetLight(map.Light);
        foreach (MapBox box in map.Boxes)
        {
            if (!box.Visible)
            {
                continue;
            }

            Vector3 min = ToGodot(box.Bounds.Min);
            Vector3 max = ToGodot(box.Bounds.Max);
            m_Map.AddChild(new MeshInstance3D
            {
                Mesh = new BoxMesh { Size = max - min },
                Position = (min + max) / 2f,
                MaterialOverride = assets.Surface(box.Material),
                GIMode = GeometryInstance3D.GIModeEnum.Static,
            });
        }

        if (assets.CreateModel(map.Model) is Node3D model)
        {
            assets.UseMapMaterials(model);
            foreach (MeshInstance3D mesh in ModAssets.FindAll<MeshInstance3D>(model))
            {
                mesh.GIMode = GeometryInstance3D.GIModeEnum.Static;
            }

            m_Map.AddChild(model);
        }
    }

    /// <summary>Light that is calculated live, so maps from mods look right without any preparation in the editor.</summary>
    private void AddLight(int quality)
    {
        m_Environment = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Sky,
            AmbientLightSource = Godot.Environment.AmbientSource.Sky,
            AmbientLightSkyContribution = 0.55f,
            ReflectedLightSource = Godot.Environment.ReflectionSource.Sky,
            TonemapMode = Godot.Environment.ToneMapper.Agx,
            TonemapExposure = 1.15f,
            AdjustmentEnabled = true,
            AdjustmentContrast = 1.08f,
            AdjustmentSaturation = 1.05f,
            SsaoRadius = 1.4f,
            SsaoIntensity = 2.4f,
            SdfgiUseOcclusion = true,
            GlowIntensity = 0.35f,
            GlowBloom = 0.02f,
            FogEnabled = true,
            FogSunScatter = 0.12f,
            FogSkyAffect = 0.15f,
            SsrMaxSteps = 48,
            SsrFadeOut = 2,
            VolumetricFogLength = 48,
            VolumetricFogAnisotropy = 0.45f,
            VolumetricFogSkyAffect = 0,
        };
        SetQuality(quality);
        AddChild(new WorldEnvironment { Environment = m_Environment });
        AddChild(m_Sun);
    }

    /// <summary>Every map brings its own weather.</summary>
    private void SetLight(MapLight light)
    {
        static Color Read(string color) => Color.FromHtml(color);

        m_Sun.RotationDegrees = new Vector3(-light.SunHeight, light.SunYaw, 0);
        m_Sun.LightColor = Read(light.SunColor);
        m_Sun.LightEnergy = light.SunEnergy;
        // A closed sky makes soft shadows.
        m_Sun.LightAngularDistance = 0.3f + (light.Clouds * 0.5f);
        Color haze = Read(light.HazeColor);
        m_Environment!.Sky = CloudySky.Create(Read(light.ZenithColor), Read(light.HorizonColor), light.Clouds);
        m_Environment.AmbientLightColor = new Color(0.72f, 0.7f, 0.66f).Lerp(Read(light.HorizonColor), 0.25f);
        m_Environment.AmbientLightEnergy = light.Ambient;
        m_Environment.FogLightColor = haze;
        m_Environment.FogDensity = 0.0016f * light.Haze;
        m_Environment.VolumetricFogDensity = 0.006f * light.Haze;
        m_Environment.VolumetricFogAlbedo = haze.Lerp(Colors.White, 0.5f);
    }

    public void SetQuality(int quality)
    {
        if (m_Environment is not null)
        {
            m_Environment.SsaoEnabled = quality >= 1;
            m_Environment.GlowEnabled = quality >= 1;
            m_Environment.SsilEnabled = quality >= 2;
            m_Environment.SdfgiEnabled = quality >= 2;
            m_Environment.SsrEnabled = quality >= 2;
            m_Environment.VolumetricFogEnabled = quality >= 2;
            m_Sun.DirectionalShadowMaxDistance = quality == 0 ? 40 : 70;
            m_Sun.DirectionalShadowMode = quality == 0 ? DirectionalLight3D.ShadowMode.Orthogonal : DirectionalLight3D.ShadowMode.Parallel4Splits;
            RenderingServer.DirectionalShadowAtlasSetSize(quality switch { 0 => 1024, 1 => 4096, _ => 8192 }, false);
            if (GetViewport() is Viewport viewport)
            {
                viewport.Msaa3D = quality switch { 0 => Viewport.Msaa.Disabled, 1 => Viewport.Msaa.Msaa2X, _ => Viewport.Msaa.Msaa4X };
            }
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

    public void ShowHurt(ushort playerId)
    {
        if (m_Figures.TryGetValue(playerId, out PlayerFigure? figure))
        {
            figure.ShowHurt();
        }
    }

    public void ShowThrow(ushort playerId)
    {
        if (m_Figures.TryGetValue(playerId, out PlayerFigure? figure))
        {
            figure.ShowThrow();
        }
    }

    public void ShowEntities(IReadOnlyCollection<RemoteEntity> entities, float delta)
    {
        foreach (RemoteEntity entity in entities)
        {
            if (!m_Entities.TryGetValue(entity, out Node3D? node))
            {
                m_Entities[entity] = node = CreateEntity(entity.Description);
                AddChild(node);
                node.Position = ToGodot(entity.Position);
            }

            node.Position = node.Position.Lerp(ToGodot(entity.Position), 1 - Mathf.Exp(-20 * delta));
        }

        foreach (RemoteEntity gone in m_Entities.Keys.Where(entity => !entities.Contains(entity)).ToList())
        {
            m_Entities[gone].QueueFree();
            m_Entities.Remove(gone);
        }
    }

    public void ShowLine(Vector3 from, Vector3 to, Color color, float seconds)
    {
        if (from.DistanceTo(to) > 0.05f)
        {
            AddBeam(from, to, 0.02f, new StandardMaterial3D { AlbedoColor = color, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded }, seconds);
        }
    }

    /// <param name="size">1 for a rifle, less for small or silenced weapons.</param>
    /// <param name="onlyLight">For the own weapon while it is not in the picture.</param>
    public void ShowFlash(Vector3 position, float size = 1, bool onlyLight = false)
    {
        AddTemporary(new OmniLight3D { Position = position, LightColor = new Color(1, 0.75f, 0.4f), LightEnergy = 2.2f * size, OmniRange = 5, ShadowEnabled = false }, FlashSeconds);
        if (onlyLight)
        {
            return;
        }

        AddTemporary(new MeshInstance3D
        {
            Position = position,
            Mesh = new QuadMesh { Size = Vector2.One * size * (0.22f + (GD.Randf() * 0.1f)) },
            MaterialOverride = m_FlashMaterial,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        }, FlashSeconds);
    }

    public void ShowSmoke(Vector3 position, float radius, float seconds)
    {
        var cloud = new SmokeCloud(radius, seconds) { Position = position };
        AddChild(cloud);
        m_Clouds.Add(cloud);
    }

    public void ClearSmoke()
    {
        m_Clouds.ForEach(cloud => cloud.QueueFree());
        m_Clouds.Clear();
        m_Fires.ForEach(fire => fire.QueueFree());
        m_Fires.Clear();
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

    /// <summary>0 to 1, how thick the smoke is at one place.</summary>
    public float SmokeAt(Vector3 position)
    {
        m_Clouds.RemoveAll(cloud => cloud.IsOver);
        return m_Clouds.Select(cloud => cloud.DensityAt(position)).DefaultIfEmpty().Max();
    }

    /// <param name="radius">0 for a bang without destruction.</param>
    public void ShowExplosion(Vector3 position, float radius)
    {
        AddTemporary(new OmniLight3D
        {
            Position = position + new Vector3(0, 0.6f, 0),
            LightColor = radius > 0 ? new Color(1, 0.62f, 0.28f) : Colors.White,
            LightEnergy = radius > 0 ? 9 : 14,
            OmniRange = radius > 0 ? radius * 2.2f : 14,
        }, 0.12);
        if (radius <= 0)
        {
            return;
        }

        float size = Mathf.Min(radius * 0.32f, 6);
        for (int i = 0; i < 14; i++)
        {
            var direction = new Vector3(GD.Randf() - 0.5f, GD.Randf() * 0.7f, GD.Randf() - 0.5f);
            AddTemporary(new MeshInstance3D
            {
                Position = position + (direction * size * 1.3f),
                Mesh = new QuadMesh { Size = Vector2.One * size * (0.6f + (GD.Randf() * 0.7f)) },
                MaterialOverride = m_FlashMaterial,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            }, 0.1 + (GD.Randf() * 0.22));
        }

        var dust = new SmokeCloud(size * 0.8f, 1.6f, dark: true) { Position = position };
        AddChild(dust);
        m_Dust.Add(dust);
        m_Dust.RemoveAll(old => old.IsOver);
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

    private Node3D CreateEntity(EntityMessage description)
    {
        Vector3 size = ToGodot(description.Size);
        if (m_Assets!.CreateModel(description.Model) is Node3D model)
        {
            // Scripts give the size for touching, the model has its natural size.
            model.RotationDegrees = ToGodot(description.Rotation);
            return model;
        }

        return new MeshInstance3D
        {
            Mesh = description.Shape == "sphere" ? new SphereMesh { Radius = size.X / 2, Height = size.Y } : new BoxMesh { Size = size },
            MaterialOverride = new StandardMaterial3D { AlbedoColor = Color.FromString(description.Color, Colors.Gray), Roughness = 0.6f },
            RotationDegrees = ToGodot(description.Rotation),
        };
    }

    public void ShowPlayers(IReadOnlyList<PlayerSnapshot> players, GameClient client, float delta, ushort hidden = 0)
    {
        foreach (PlayerSnapshot player in players)
        {
            if (!m_Figures.TryGetValue(player.PlayerId, out PlayerFigure? figure))
            {
                m_Figures[player.PlayerId] = figure = new PlayerFigure(m_Assets!);
                AddChild(figure);
            }

            bool friend = client.Session.HasTeams && player.Team == client.Team;
            string name = client.Roster.FirstOrDefault(entry => entry.PlayerId == player.PlayerId).Name ?? "";
            figure.Show(player, client.Weapons, client.GetCosmetics(player.PlayerId), client.GetDisguise(player.PlayerId), name, friend, delta);
            figure.Visible &= player.PlayerId != hidden;
        }

        foreach (ushort gone in m_Figures.Keys.Where(id => players.All(player => player.PlayerId != id)).ToList())
        {
            m_Figures[gone].QueueFree();
            m_Figures.Remove(gone);
        }
    }

    /// <summary>Light and fire at the muzzle, for weapons that have it.</summary>
    public void ShowMuzzle(Vector3 position, Weapon weapon, bool onlyLight = false)
    {
        if (weapon.FlashSize > 0)
        {
            ShowFlash(position, weapon.FlashSize, onlyLight);
        }
    }

    public void ShowShot(Vector3 from, IReadOnlyList<System.Numerics.Vector3> ends, Weapon weapon, uint seed)
    {
        if (weapon.Projectile is not null || ends.Count == 0)
        {
            return;
        }

        Vector3 first = ToGodot(ends[0]);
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
        }

        foreach (System.Numerics.Vector3 end in ends)
        {
            Vector3 to = ToGodot(end);
            float length = from.DistanceTo(to);
            if (weapon.Class == WeaponClass.Melee || length < 0.5f)
            {
                continue;
            }

            if (weapon.Look == ShotLook.Bullet)
            {
                AddBeam(from, to, 0.012f, m_TracerMaterial, TracerSeconds);
            }

            if (length < weapon.Range - 1 && m_Temporary.Count < MaxImpacts)
            {
                ShowImpact(from, to);
            }
        }
    }

    /// <summary>Hole and a little dust, if a wall was hit and not a player.</summary>
    private void ShowImpact(Vector3 from, Vector3 to)
    {
        Vector3 way = to - from;
        float length = way.Length();
        Vector3 direction = way / length;
        var start = new System.Numerics.Vector3(from.X, from.Y, from.Z);
        if (m_GameMap?.FirstHit(start, new System.Numerics.Vector3(direction.X, direction.Y, direction.Z), length + 0.3f) is not (float distance, System.Numerics.Vector3 side)
            || Mathf.Abs(distance - length) > 0.25f)
        {
            return;
        }

        Vector3 normal = ToGodot(side);
        var hole = new MeshInstance3D
        {
            Mesh = m_HoleMesh,
            MaterialOverride = m_HoleMaterial,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddTemporary(hole, ImpactSeconds);
        // A quad looks along its positive Z axis.
        hole.LookAtFromPosition(to + (normal * 0.006f), to - normal, Mathf.Abs(normal.Y) > 0.9f ? Vector3.Right : Vector3.Up);
        hole.RotateObjectLocal(Vector3.Back, GD.Randf() * Mathf.Tau);
        hole.Scale = Vector3.One * (0.8f + (GD.Randf() * 0.5f));
        AddTemporary(Effects.Dust(to, normal), Effects.DustSeconds + 0.1);
    }

    private void ShowPaint(Vector3 to, Weapon weapon, Vector3 from, uint seed)
    {
        var material = new StandardMaterial3D { AlbedoColor = Effects.PartyColor(seed), Roughness = 0.35f };
        AddBeam(from.Lerp(to, 0.35f), from.Lerp(to, 0.55f), 0.03f, material, 0.06);
        if (from.DistanceTo(to) > weapon.Range - 1 || m_Temporary.Count >= MaxImpacts)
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

    public void PlayAt(Vector3 position, AudioStream sound, float maxDistance, float pitch = 1, float volume = 1)
    {
        var player = new AudioStreamPlayer3D
        {
            Stream = sound,
            Position = position,
            MaxDistance = maxDistance,
            UnitSize = maxDistance / 10,
            PitchScale = pitch,
            VolumeDb = Mathf.LinearToDb(volume),
        };
        AddChild(player);
        player.Play();
        m_Temporary.Add((player, sound.GetLength() / pitch + 0.1));
    }

    public override void _Process(double delta)
    {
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
}
