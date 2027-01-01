using System.Collections.Generic;
using Godot;
using SubnetZero.Core;

namespace SubnetZero.Game;

/// <summary>
/// Pictures of whole rooms for what smooth surfaces mirror. Reflections in the picture only know what is in the picture. On maps that lie
/// indoors the engine takes the sky for all the rest, so floors and pipes would shine blue in a cellar. Each room is looked at once from its
/// middle, and again when something about it changes. That is why players are not in it.
/// </summary>
public sealed partial class WorldView
{
    /// <summary>In addition for parts of the map that the pictures of rooms show, see <see cref="MovingLayer"/> for the others.</summary>
    private const uint MirrorLayer = 32;

    /// <summary>Beyond the walls, so that they are in the room themselves.</summary>
    private const float MirrorMargin = 0.4f;

    /// <summary>Dust and pieces are gone by then.</summary>
    private const float MirrorDelay = 1.5f;

    /// <summary>
    /// A room is darker than the sky that was there before. This makes up for it, so that rooms are about as bright as without: nobody may
    /// see much less. "--mirror-strength 1" tries another one.
    /// </summary>
    private static readonly float m_MirrorStrength = float.TryParse(AutoTest.Argument("--mirror-strength"), System.Globalization.CultureInfo.InvariantCulture, out float strength) ? strength : 1.6f;

    private readonly List<(ReflectionProbe Probe, float Due)> m_Mirrors = [];
    private GameMap? m_MirrorMap;
    private (bool, bool) m_MirrorNight;
    private bool m_MirrorAlert;

    /// <summary>Rays show all of this, and people as well.</summary>
    private bool HasRoomMirrors => HasEverything && m_Graphics[GraphicsParts.RoomMirrors] > 0 && m_GameMap?.Light.Indoors == true && m_RayShares.W <= 0;

    /// <summary>How many pictures the engine needs at most until all rooms are known.</summary>
    public int MirrorPictures => m_Mirrors.Count * 9;

    /// <summary>Costs nothing while it is off, not even memory.</summary>
    private void UpdateMirrors(float delta)
    {
        if (!HasRoomMirrors)
        {
            ForgetMirrors();
            return;
        }

        if (m_MirrorMap != m_GameMap!.Original)
        {
            ForgetMirrors();
            BuildMirrors(m_GameMap);
        }

        if (m_MirrorNight != (m_IsNight, m_IsDark) || m_MirrorAlert != m_Alert > 0.5f)
        {
            (m_MirrorNight, m_MirrorAlert) = ((m_IsNight, m_IsDark), m_Alert > 0.5f);
            RenewMirrors(null);
        }

        for (int i = 0; i < m_Mirrors.Count; i++)
        {
            (ReflectionProbe probe, float due) = m_Mirrors[i];
            if (due > 0)
            {
                m_Mirrors[i] = (probe, due - delta);
                if (due <= delta)
                {
                    // The engine only looks again after a move.
                    probe.Position += Vector3.Up * (probe.Position.Y > probe.GetMeta(m_HeightName).AsSingle() ? -0.001f : 0.001f);
                }
            }
        }
    }

    private static readonly StringName m_HeightName = "height";

    private void BuildMirrors(GameMap map)
    {
        (m_MirrorMap, m_MirrorNight, m_MirrorAlert) = (map.Original, (m_IsNight, m_IsDark), m_Alert > 0.5f);
        foreach (MeshInstance3D mesh in ModAssets.FindAll<MeshInstance3D>(m_Map))
        {
            if (mesh.Layers == WorldLayer)
            {
                mesh.Layers |= MirrorLayer;
            }
        }

        foreach (RoomMirror room in RoomMirror.Find(map))
        {
            Vector3 min = ToGodot(room.Bounds.Min), max = ToGodot(room.Bounds.Max), middle = (min + max) / 2;
            var probe = new ReflectionProbe
            {
                Position = middle,
                Size = max - min + (Vector3.One * MirrorMargin * 2),
                OriginOffset = ToGodot(room.Eye) - middle,
                Intensity = m_MirrorStrength,
                BoxProjection = true,
                BlendDistance = MirrorMargin,
                // The even light stays as it is, so nobody sees more or less in a room.
                AmbientMode = ReflectionProbe.AmbientModeEnum.Disabled,
                UpdateMode = ReflectionProbe.UpdateModeEnum.Once,
                CullMask = MovingLayer | MirrorLayer,
                MeshLodThreshold = 4,
            };
            probe.SetMeta(m_HeightName, middle.Y);
            m_Map.AddChild(probe);
            m_Mirrors.Add((probe, 0));
        }
    }

    /// <summary>Looks at rooms again, a little later.</summary>
    /// <param name="place">Only those around it, or null for all.</param>
    private void RenewMirrors(Vector3? place)
    {
        for (int i = 0; i < m_Mirrors.Count; i++)
        {
            ReflectionProbe probe = m_Mirrors[i].Probe;
            if (place is not Vector3 changed || new Godot.Aabb(probe.Position - (probe.Size / 2), probe.Size).Grow(0.5f).HasPoint(changed))
            {
                m_Mirrors[i] = (probe, MirrorDelay);
            }
        }
    }

    private void ForgetMirrors()
    {
        m_Mirrors.ForEach(mirror =>
        {
            // The map may be gone already, together with everything in it.
            if (IsInstanceValid(mirror.Probe))
            {
                mirror.Probe.QueueFree();
            }
        });
        m_Mirrors.Clear();
        m_MirrorMap = null;
    }
}
