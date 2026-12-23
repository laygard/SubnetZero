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
    private const double TracerSeconds = 0.12;

    private readonly Dictionary<ushort, PlayerFigure> m_Figures = [];
    private readonly List<(MeshInstance3D Mesh, double Left)> m_Tracers = [];
    private readonly StandardMaterial3D m_TracerMaterial = new()
    {
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        AlbedoColor = new Color(1f, 0.85f, 0.4f),
    };

    public static Vector3 ToGodot(System.Numerics.Vector3 value) => new(value.X, value.Y, value.Z);

    public void Build(GameMap map)
    {
        var environment = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Sky,
            Sky = new Sky { SkyMaterial = new ProceduralSkyMaterial() },
            AmbientLightSource = Godot.Environment.AmbientSource.Sky,
            TonemapMode = Godot.Environment.ToneMapper.Filmic,
            SsaoEnabled = true,
        };
        AddChild(new WorldEnvironment { Environment = environment });
        AddChild(new DirectionalLight3D
        {
            RotationDegrees = new Vector3(-55, -35, 0),
            ShadowEnabled = true,
            LightEnergy = 1.2f,
        });

        Texture2D grid = CreateGridTexture();
        var materials = new Dictionary<string, StandardMaterial3D>();
        foreach (MapBox box in map.Boxes)
        {
            if (!materials.TryGetValue(box.Material, out StandardMaterial3D? material))
            {
                materials[box.Material] = material = new StandardMaterial3D
                {
                    AlbedoColor = ColorOf(box.Material),
                    AlbedoTexture = grid,
                    Uv1Triplanar = true,
                    Uv1WorldTriplanar = true,
                    Roughness = 0.85f,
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

    public void ShowPlayers(IReadOnlyList<PlayerSnapshot> players, IReadOnlyList<RosterEntry> roster)
    {
        foreach (PlayerSnapshot player in players)
        {
            if (!m_Figures.TryGetValue(player.PlayerId, out PlayerFigure? figure))
            {
                m_Figures[player.PlayerId] = figure = new PlayerFigure(player.PlayerId);
                AddChild(figure);
            }

            figure.Show(player, roster.FirstOrDefault(entry => entry.PlayerId == player.PlayerId).Name ?? "");
        }

        foreach (ushort gone in m_Figures.Keys.Where(id => players.All(player => player.PlayerId != id)).ToList())
        {
            m_Figures[gone].QueueFree();
            m_Figures.Remove(gone);
        }
    }

    public void ShowShot(Vector3 from, Vector3 to)
    {
        float length = from.DistanceTo(to);
        if (length < 0.5f)
        {
            return;
        }

        var tracer = new MeshInstance3D
        {
            Mesh = new BoxMesh { Size = new Vector3(0.015f, 0.015f, length) },
            MaterialOverride = m_TracerMaterial,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(tracer);
        Vector3 up = Mathf.Abs((to - from).Normalized().Y) > 0.99f ? Vector3.Right : Vector3.Up;
        tracer.LookAtFromPosition((from + to) / 2f, to, up);
        m_Tracers.Add((tracer, TracerSeconds));
    }

    public override void _Process(double delta)
    {
        for (int i = m_Tracers.Count - 1; i >= 0; i--)
        {
            (MeshInstance3D mesh, double left) = m_Tracers[i];
            if (left <= delta)
            {
                mesh.QueueFree();
                m_Tracers.RemoveAt(i);
            }
            else
            {
                m_Tracers[i] = (mesh, left - delta);
            }
        }
    }

    private static Color ColorOf(string material) => material switch
    {
        "floor" => new Color(0.55f, 0.56f, 0.58f),
        "wall" => new Color(0.75f, 0.73f, 0.68f),
        "crate" => new Color(0.65f, 0.48f, 0.3f),
        "pillar" => new Color(0.5f, 0.55f, 0.65f),
        _ => new Color(0.6f, 0.65f, 0.6f),
    };

    /// <summary>One line per meter, so distances and speed can be judged without real textures.</summary>
    private static ImageTexture CreateGridTexture()
    {
        const int Size = 128;
        Image image = Image.CreateEmpty(Size, Size, false, Image.Format.Rgb8);
        for (int y = 0; y < Size; y++)
        {
            for (int x = 0; x < Size; x++)
            {
                bool line = x < 2 || y < 2;
                image.SetPixel(x, y, line ? new Color(0.72f, 0.72f, 0.72f) : Colors.White);
            }
        }

        image.GenerateMipmaps();
        return ImageTexture.CreateFromImage(image);
    }

    private sealed partial class PlayerFigure : Node3D
    {
        private readonly Node3D m_Body = new();
        private readonly Node3D m_Head = new();
        private readonly Label3D m_Name = new();

        public PlayerFigure(ushort playerId)
        {
            // Golden ratio steps give well distinguishable colors for any number of players.
            Color color = Color.FromHsv(playerId * 0.618f % 1f, 0.65f, 0.85f);
            var cloth = new StandardMaterial3D { AlbedoColor = color, Roughness = 0.8f };
            var skin = new StandardMaterial3D { AlbedoColor = new Color(0.85f, 0.68f, 0.55f), Roughness = 0.7f };
            var metal = new StandardMaterial3D { AlbedoColor = new Color(0.15f, 0.15f, 0.17f), Metallic = 0.6f, Roughness = 0.4f };
            m_Body.AddChild(Part(new CapsuleMesh { Radius = 0.3f, Height = 1.48f }, new Vector3(0, 0.74f, 0), cloth));
            m_Head.AddChild(Part(new SphereMesh { Radius = 0.17f, Height = 0.34f }, Vector3.Zero, skin));
            m_Head.AddChild(Part(new BoxMesh { Size = new Vector3(0.3f, 0.07f, 0.12f) }, new Vector3(0, 0.04f, -0.12f), metal));
            m_Head.AddChild(Part(new BoxMesh { Size = new Vector3(0.06f, 0.1f, 0.65f) }, new Vector3(0.22f, -0.3f, -0.4f), metal));
            m_Name.Billboard = BaseMaterial3D.BillboardModeEnum.Enabled;
            m_Name.FontSize = 40;
            m_Name.PixelSize = 0.004f;
            AddChild(m_Body);
            AddChild(m_Head);
            AddChild(m_Name);
        }

        public void Show(in PlayerSnapshot player, string name)
        {
            Visible = player.Alive;
            float height = player.Crouching ? PlayerState.CrouchingHeight : PlayerState.StandingHeight;
            Position = ToGodot(player.Position);
            Rotation = new Vector3(0, player.Yaw, 0);
            m_Body.Scale = new Vector3(1, height / PlayerState.StandingHeight, 1);
            m_Head.Position = new Vector3(0, height - 0.17f, 0);
            m_Head.Rotation = new Vector3(player.Pitch, 0, 0);
            m_Name.Position = new Vector3(0, height + 0.25f, 0);
            m_Name.Text = name;
        }

        private static MeshInstance3D Part(Mesh mesh, Vector3 position, Material material) =>
            new() { Mesh = mesh, Position = position, MaterialOverride = material };
    }
}
