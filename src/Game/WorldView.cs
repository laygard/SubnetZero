using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SubnetZero.Core;
using SubnetZero.Net;

namespace SubnetZero.Game;

/// <summary>Draws the map, the other players and shots. Placeholder graphics made of basic shapes.</summary>
public sealed partial class WorldView : Node3D
{
    private const double TracerSeconds = 0.07;
    private const double ImpactSeconds = 2.5;
    private const int MaxImpacts = 120;

    private readonly Dictionary<ushort, PlayerFigure> m_Figures = [];
    private readonly List<(Node3D Node, double Left)> m_Temporary = [];
    private readonly StandardMaterial3D m_TracerMaterial = new()
    {
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        AlbedoColor = new Color(1f, 0.85f, 0.45f, 0.7f),
    };

    private readonly StandardMaterial3D m_ImpactMaterial = new() { AlbedoColor = new Color(0.06f, 0.06f, 0.06f), Roughness = 1 };
    private readonly BoxMesh m_ImpactMesh = new() { Size = new Vector3(0.05f, 0.05f, 0.05f) };

    public static Color TeamColor(byte team) => team == 1 ? new Color(0.22f, 0.45f, 0.95f) : new Color(0.9f, 0.25f, 0.2f);

    public static Vector3 ToGodot(System.Numerics.Vector3 value) => new(value.X, value.Y, value.Z);

    public void Build(GameMap map)
    {
        var sky = new ProceduralSkyMaterial
        {
            SkyTopColor = new Color(0.24f, 0.4f, 0.62f),
            SkyHorizonColor = new Color(0.62f, 0.68f, 0.74f),
            GroundHorizonColor = new Color(0.45f, 0.45f, 0.44f),
            GroundBottomColor = new Color(0.25f, 0.25f, 0.25f),
        };
        AddChild(new WorldEnvironment
        {
            Environment = new Godot.Environment
            {
                BackgroundMode = Godot.Environment.BGMode.Sky,
                Sky = new Sky { SkyMaterial = sky },
                AmbientLightSource = Godot.Environment.AmbientSource.Sky,
                AmbientLightColor = new Color(0.62f, 0.61f, 0.58f),
                AmbientLightSkyContribution = 0.35f,
                AmbientLightEnergy = 0.75f,
                TonemapMode = Godot.Environment.ToneMapper.Aces,
                TonemapExposure = 0.9f,
                SsaoEnabled = true,
            },
        });
        AddChild(new DirectionalLight3D
        {
            RotationDegrees = new Vector3(-52, -35, 0),
            ShadowEnabled = true,
            LightEnergy = 0.95f,
            LightColor = new Color(1f, 0.95f, 0.87f),
        });

        Texture2D surface = CreateSurfaceTexture();
        var materials = new Dictionary<string, StandardMaterial3D>();
        foreach (MapBox box in map.Boxes)
        {
            if (!materials.TryGetValue(box.Material, out StandardMaterial3D? material))
            {
                materials[box.Material] = material = new StandardMaterial3D
                {
                    AlbedoColor = ColorOf(box.Material),
                    AlbedoTexture = surface,
                    Uv1Triplanar = true,
                    Uv1WorldTriplanar = true,
                    Uv1Scale = new Vector3(0.5f, 0.5f, 0.5f),
                    Roughness = 0.9f,
                };
            }

            Vector3 min = ToGodot(box.Bounds.Min);
            Vector3 max = ToGodot(box.Bounds.Max);
            AddChild(new MeshInstance3D
            {
                Mesh = new BoxMesh { Size = max - min },
                Position = (min + max) / 2f,
                MaterialOverride = material,
            });
        }
    }

    public void ShowPlayers(IReadOnlyList<PlayerSnapshot> players, GameClient client, float delta)
    {
        foreach (PlayerSnapshot player in players)
        {
            if (!m_Figures.TryGetValue(player.PlayerId, out PlayerFigure? figure))
            {
                m_Figures[player.PlayerId] = figure = new PlayerFigure();
                AddChild(figure);
            }

            bool friend = client.Session.HasTeams && player.Team == client.Team;
            string name = client.Roster.FirstOrDefault(entry => entry.PlayerId == player.PlayerId).Name ?? "";
            figure.Show(player, client.Weapons, name, friend, delta);
        }

        foreach (ushort gone in m_Figures.Keys.Where(id => players.All(player => player.PlayerId != id)).ToList())
        {
            m_Figures[gone].QueueFree();
            m_Figures.Remove(gone);
        }
    }

    public void ShowShot(Vector3 from, IReadOnlyList<System.Numerics.Vector3> ends, Weapon weapon)
    {
        foreach (System.Numerics.Vector3 end in ends)
        {
            Vector3 to = ToGodot(end);
            float length = from.DistanceTo(to);
            if (weapon.Class == WeaponClass.Melee || length < 0.5f)
            {
                continue;
            }

            var tracer = new MeshInstance3D
            {
                Mesh = new BoxMesh { Size = new Vector3(0.012f, 0.012f, length) },
                MaterialOverride = m_TracerMaterial,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            };
            AddChild(tracer);
            Vector3 up = Mathf.Abs((to - from).Normalized().Y) > 0.99f ? Vector3.Right : Vector3.Up;
            tracer.LookAtFromPosition((from + to) / 2f, to, up);
            m_Temporary.Add((tracer, TracerSeconds));

            if (length < weapon.Range - 1 && m_Temporary.Count < MaxImpacts)
            {
                var impact = new MeshInstance3D
                {
                    Mesh = m_ImpactMesh,
                    MaterialOverride = m_ImpactMaterial,
                    Position = to,
                    CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                };
                AddChild(impact);
                m_Temporary.Add((impact, ImpactSeconds));
            }
        }
    }

    public void PlayAt(Vector3 position, AudioStream sound, float maxDistance, float pitch = 1)
    {
        var player = new AudioStreamPlayer3D
        {
            Stream = sound,
            Position = position,
            MaxDistance = maxDistance,
            UnitSize = maxDistance / 10,
            PitchScale = pitch,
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

    private static Color ColorOf(string material) => material switch
    {
        "floor" => new Color(0.42f, 0.42f, 0.41f),
        "wall" => new Color(0.55f, 0.51f, 0.45f),
        "crate" => new Color(0.5f, 0.35f, 0.2f),
        "pillar" => new Color(0.36f, 0.42f, 0.5f),
        "platform" => new Color(0.47f, 0.48f, 0.5f),
        _ => new Color(0.4f, 0.47f, 0.43f),
    };

    /// <summary>Concrete-like panels of two meters, so distances and speed can be judged without real textures.</summary>
    private static ImageTexture CreateSurfaceTexture()
    {
        const int Size = 256;
        var noise = new FastNoiseLite { Seed = 4, Frequency = 0.012f, FractalOctaves = 6, FractalGain = 0.65f };
        Image image = Image.CreateEmpty(Size, Size, false, Image.Format.Rgb8);
        for (int y = 0; y < Size; y++)
        {
            for (int x = 0; x < Size; x++)
            {
                // Mirrored coordinates make the edges fit together.
                float value = 0.9f + (0.09f * noise.GetNoise2D(Math.Min(x, Size - x), Math.Min(y, Size - y)));
                bool joint = x < 2 || y < 2;
                value = joint ? value * 0.62f : value;
                image.SetPixel(x, y, new Color(value, value, value));
            }
        }

        image.GenerateMipmaps();
        return ImageTexture.CreateFromImage(image);
    }

    private sealed partial class PlayerFigure : Node3D
    {
        private const float StepLength = 2.1f;
        private const float AudibleStepSpeed = 3.2f;

        private readonly Node3D m_Body = new();
        private readonly Node3D m_Head = new();
        private readonly Node3D m_Hand = new() { Position = new Vector3(0.2f, -0.3f, -0.3f) };
        private readonly Label3D m_Name = new();
        private readonly AudioStreamPlayer3D m_Steps = new() { Stream = SoundBank.Footstep, MaxDistance = 22, UnitSize = 3 };
        private readonly StandardMaterial3D m_Cloth = new() { Roughness = 0.85f };
        private int m_Weapon = -1;
        private Vector3 m_LastPosition;
        private float m_Walked;

        public PlayerFigure()
        {
            var skin = new StandardMaterial3D { AlbedoColor = new Color(0.72f, 0.55f, 0.43f), Roughness = 0.7f };
            var dark = new StandardMaterial3D { AlbedoColor = new Color(0.13f, 0.14f, 0.16f), Roughness = 0.7f };
            var trousers = new StandardMaterial3D { AlbedoColor = new Color(0.24f, 0.25f, 0.24f), Roughness = 0.95f };
            m_Body.AddChild(Part(new BoxMesh { Size = new Vector3(0.17f, 0.72f, 0.2f) }, new Vector3(-0.12f, 0.38f, 0), trousers));
            m_Body.AddChild(Part(new BoxMesh { Size = new Vector3(0.17f, 0.72f, 0.2f) }, new Vector3(0.12f, 0.38f, 0), trousers));
            m_Body.AddChild(Part(new BoxMesh { Size = new Vector3(0.18f, 0.08f, 0.3f) }, new Vector3(-0.12f, 0.04f, -0.04f), dark));
            m_Body.AddChild(Part(new BoxMesh { Size = new Vector3(0.18f, 0.08f, 0.3f) }, new Vector3(0.12f, 0.04f, -0.04f), dark));
            m_Body.AddChild(Part(new BoxMesh { Size = new Vector3(0.46f, 0.68f, 0.26f) }, new Vector3(0, 1.08f, 0), m_Cloth));
            m_Body.AddChild(Part(new BoxMesh { Size = new Vector3(0.4f, 0.4f, 0.34f) }, new Vector3(0, 1.15f, 0), dark));
            m_Head.AddChild(Part(new BoxMesh { Size = new Vector3(0.21f, 0.25f, 0.23f) }, new Vector3(0, -0.02f, 0), skin));
            m_Head.AddChild(Part(new BoxMesh { Size = new Vector3(0.26f, 0.15f, 0.29f) }, new Vector3(0, 0.08f, 0.01f), m_Cloth));
            m_Head.AddChild(Part(new BoxMesh { Size = new Vector3(0.22f, 0.06f, 0.05f) }, new Vector3(0, 0, -0.11f), dark));
            m_Head.AddChild(Part(new BoxMesh { Size = new Vector3(0.11f, 0.11f, 0.42f) }, new Vector3(0.24f, -0.34f, -0.14f), m_Cloth));
            m_Head.AddChild(Part(new BoxMesh { Size = new Vector3(0.1f, 0.1f, 0.5f) }, new Vector3(-0.1f, -0.36f, -0.24f), m_Cloth));
            m_Head.AddChild(m_Hand);
            m_Name.Billboard = BaseMaterial3D.BillboardModeEnum.Enabled;
            m_Name.FontSize = 40;
            m_Name.PixelSize = 0.0028f;
            AddChild(m_Body);
            AddChild(m_Head);
            AddChild(m_Name);
            AddChild(m_Steps);
        }

        public void Show(in PlayerSnapshot player, WeaponCatalog weapons, string name, bool friend, float delta)
        {
            Visible = player.Alive;
            Vector3 position = ToGodot(player.Position);
            if (player.Alive)
            {
                PlaySteps(position, delta);
            }

            m_LastPosition = position;
            if (m_Weapon != player.Weapon && player.Weapon < weapons.All.Count)
            {
                m_Weapon = player.Weapon;
                foreach (Node old in m_Hand.GetChildren())
                {
                    old.QueueFree();
                }

                m_Hand.AddChild(new WeaponModel(weapons[player.Weapon]));
            }

            // Golden ratio steps give well distinguishable colors for any number of players.
            Color color = player.Team != 0 ? TeamColor(player.Team) : Color.FromHsv(player.PlayerId * 0.618f % 1f, 0.6f, 0.75f);
            m_Cloth.AlbedoColor = player.Protected ? color.Lerp(Colors.White, 0.6f) : color;
            float height = player.Crouching ? PlayerState.CrouchingHeight : PlayerState.StandingHeight;
            Position = position;
            Rotation = new Vector3(0, player.Yaw, 0);
            m_Body.Scale = new Vector3(1, (height - 0.32f) / (PlayerState.StandingHeight - 0.32f), 1);
            m_Head.Position = new Vector3(0, height - 0.15f, 0);
            m_Head.Rotation = new Vector3(player.Pitch, 0, 0);
            m_Name.Position = new Vector3(0, height + 0.25f, 0);
            m_Name.Text = name;
            // Enemy names would give away hiding places.
            m_Name.Visible = friend;
        }

        private void PlaySteps(Vector3 position, float delta)
        {
            float distance = new Vector2(position.X - m_LastPosition.X, position.Z - m_LastPosition.Z).Length();
            bool audible = distance / Mathf.Max(delta, 0.0001f) > AudibleStepSpeed && distance < 1 && Mathf.Abs(position.Y - m_LastPosition.Y) < 0.05f;
            m_Walked = audible ? m_Walked + distance : m_Walked;
            if (m_Walked >= StepLength)
            {
                m_Walked = 0;
                m_Steps.PitchScale = 0.9f + (GD.Randf() * 0.2f);
                m_Steps.Play();
            }
        }

        private static MeshInstance3D Part(Mesh mesh, Vector3 position, Material material) =>
            new() { Mesh = mesh, Position = position, MaterialOverride = material };
    }
}
