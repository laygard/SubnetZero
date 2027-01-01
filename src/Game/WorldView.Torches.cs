using System.Collections.Generic;
using System.Linq;
using Godot;
using SubnetZero.Core;

namespace SubnetZero.Game;

/// <summary>
/// Torches at the weapons. Everybody sees all of them, the same on every quality level: whoever uses one sees more and is seen from
/// far away. Only the nearest throw shadows, the light of the others ends at the first wall.
/// </summary>
public sealed partial class WorldView
{
    private const float TorchRange = 32;
    private const float TorchEnergy = 9;
    private const float TorchAngle = 21;
    private const int MostTorches = 12;
    private const int MostTorchShadows = 3;

    /// <summary>Share of the light that a wall throws back into the room.</summary>
    private const float TorchBounce = 0.05f;
    private const float TorchBounceRange = 6;
    private const float TorchChoiceSeconds = 0.1f;
    private static readonly Color m_TorchColor = new("#fff1d6");

    /// <summary>To the right of the eye and below it, where the barrel is. Further ahead it would be inside of walls.</summary>
    private static readonly Vector3 m_OwnTorchPlace = new(0.14f, -0.12f, -0.05f);

    private sealed record Torch(SpotLight3D Light, MeshInstance3D Glow)
    {
        public ushort PlayerId { get; set; }
        public bool HasShadow { get; set; }
        public float Reach { get; set; } = TorchRange;
    }

    private readonly List<Torch> m_Torches = [];
    private SpotLight3D? m_OwnTorch;
    private OmniLight3D? m_TorchBounce;

    /// <summary>What falls back on the own weapon and hands.</summary>
    private OmniLight3D? m_TorchOnHands;
    private float m_UntilTorchChoice;

    /// <summary>Once for every picture, after the camera and the figures are at their places.</summary>
    /// <param name="own">Whether the one through whose eyes the camera looks has the torch on.</param>
    public void ShowTorches(Camera3D camera, bool own, IReadOnlyList<Net.PlayerSnapshot> players, float delta) =>
        ShowTorches(camera, own, players.Where(player => m_Figures.ContainsKey(player.PlayerId)).Select(player => (m_Figures[player.PlayerId], player)), delta);

    public void ShowTorches(Camera3D camera, bool own, IEnumerable<(PlayerFigure Figure, Net.PlayerSnapshot Player)> people, float delta)
    {
        ShowOwnTorch(camera, own);
        Vector3 eye = camera.GlobalPosition;
        List<(PlayerFigure Figure, Net.PlayerSnapshot Player)> shining = [.. people.Where(entry => entry.Player.Torch && entry.Player.Alive && entry.Figure.Visible)
            .OrderBy(entry => entry.Figure.GlobalPosition.DistanceSquaredTo(eye)).Take(MostTorches)];
        m_UntilTorchChoice -= delta;
        bool chooses = m_UntilTorchChoice <= 0;
        m_UntilTorchChoice = chooses ? TorchChoiceSeconds : m_UntilTorchChoice;
        foreach (Torch gone in m_Torches.Where(torch => torch.PlayerId != 0 && !shining.Any(entry => entry.Player.PlayerId == torch.PlayerId)))
        {
            gone.PlayerId = 0;
            (gone.Light.Visible, gone.Glow.Visible) = (false, false);
        }

        for (int i = 0; i < shining.Count; i++)
        {
            (PlayerFigure figure, Net.PlayerSnapshot player) = shining[i];
            Torch? torch = m_Torches.Find(torch => torch.PlayerId == player.PlayerId);
            bool isNew = torch is null;
            torch ??= m_Torches.Find(torch => torch.PlayerId == 0) ?? AddTorch();
            torch.PlayerId = player.PlayerId;
            Vector3 place = figure.TorchPlace;
            var turn = new Basis(Vector3.Up, player.Yaw) * new Basis(Vector3.Right, Mathf.Clamp(player.Pitch, -1.5f, 1.5f));
            torch.Light.GlobalTransform = new Transform3D(turn, place);
            torch.Glow.GlobalPosition = place - (turn.Z * 0.03f);
            // Blinding for whoever it points at, from the side only a small point.
            float towards = Mathf.Max(0, (-turn.Z).Dot((eye - place).Normalized()));
            torch.Glow.SetInstanceShaderParameter("towards", towards);
            if (chooses || isNew)
            {
                torch.HasShadow = i < MostTorchShadows;
                torch.Reach = torch.HasShadow ? TorchRange : Mathf.Min(TorchRange, FreeWay(place, -turn.Z) + 1.5f);
            }

            if (torch.Light.ShadowEnabled != torch.HasShadow)
            {
                torch.Light.ShadowEnabled = torch.HasShadow;
            }

            torch.Light.SpotRange = torch.Reach;
            (torch.Light.Visible, torch.Glow.Visible) = (true, true);
        }
    }

    private void ShowOwnTorch(Camera3D camera, bool on)
    {
        if (!on && m_OwnTorch is not { Visible: true })
        {
            return;
        }

        if (m_OwnTorch is null)
        {
            m_OwnTorch = CreateTorchLight();
            // The own body would stand in the light.
            m_OwnTorch.ShadowCasterMask = WorldLayer | MovingLayer;
            m_OwnTorch.ShadowEnabled = true;
            m_TorchBounce = new OmniLight3D { LightColor = m_TorchColor, LightSpecular = 0, OmniAttenuation = 1, LightVolumetricFogEnergy = 0, LightCullMask = AllLayers & ~ViewLayer };
            m_TorchOnHands = new OmniLight3D { LightColor = m_TorchColor, LightEnergy = 0.3f, LightSpecular = 0.3f, OmniRange = 1.6f, LightVolumetricFogEnergy = 0, LightCullMask = ViewLayer };
            AddChild(m_OwnTorch);
            AddChild(m_TorchBounce);
            AddChild(m_TorchOnHands);
        }

        (m_OwnTorch.Visible, m_TorchBounce!.Visible, m_TorchOnHands!.Visible) = (on, on, on && m_HasViewSun);
        if (!on)
        {
            return;
        }

        Transform3D view = camera.GlobalTransform.Orthonormalized();
        Vector3 place = view * m_OwnTorchPlace, way = -view.Basis.Z;
        m_OwnTorch.GlobalTransform = new Transform3D(view.Basis, place);
        float free = Mathf.Min(FreeWay(place, way), TorchRange);
        m_TorchBounce.GlobalPosition = place + (way * Mathf.Max(0, free - 0.5f));
        m_TorchBounce.OmniRange = TorchBounceRange;
        m_TorchBounce.LightEnergy = TorchEnergy * TorchBounce * (1 - (free / TorchRange));
        m_TorchOnHands.GlobalPosition = view * new Vector3(0.25f, 0.15f, -0.85f);
    }

    private float FreeWay(Vector3 from, Vector3 way) => m_GameMap?.FirstHit(ToCore(from), ToCore(way), TorchRange)?.Distance ?? TorchRange;

    private Torch AddTorch()
    {
        var torch = new Torch(CreateTorchLight(), new MeshInstance3D { Mesh = new QuadMesh { Size = Vector2.One }, MaterialOverride = EffectMaterials.TorchGlow, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, GIMode = GeometryInstance3D.GIModeEnum.Disabled });
        AddChild(torch.Light);
        AddChild(torch.Glow);
        m_Torches.Add(torch);
        return torch;
    }

    private static SpotLight3D CreateTorchLight() => new()
    {
        LightColor = m_TorchColor,
        LightEnergy = TorchEnergy,
        LightSpecular = 0.4f,
        LightVolumetricFogEnergy = 0.5f,
        SpotRange = TorchRange,
        SpotAngle = TorchAngle,
        SpotAngleAttenuation = 0.8f,
        SpotAttenuation = 1,
        ShadowBlur = UsualBlur,
        ShadowCasterMask = AllLayers & ~(LampLayer | ViewLayer),
        LightCullMask = AllLayers & ~ViewLayer,
        LightBakeMode = Light3D.BakeMode.Disabled,
    };
}
