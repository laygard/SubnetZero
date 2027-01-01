using System.Collections.Generic;
using System.Linq;
using Godot;
using SubnetZero.Core;

namespace SubnetZero.Game;

/// <summary>A shield with the cracks in its glass and the marks of the bullets that it has stopped. The front points along -Z.</summary>
public sealed partial class ShieldModel : Node3D
{
    private const int MostMarks = 40;
    private const float StrikeSeconds = 0.42f;
    private const float StrikeMeters = 0.3f;

    private static ImageTexture? m_MarkPicture;

    private readonly Node3D m_Body;
    private readonly List<(TriangleMesh Mesh, Transform3D Place)> m_Surfaces = [];
    private readonly List<MeshInstance3D> m_Marks = [];
    private readonly MeshInstance3D? m_Cracks;
    private readonly IReadOnlyList<Texture2D?> m_CrackPictures;
    private readonly StandardMaterial3D m_CrackMaterial = new()
    {
        Transparency = BaseMaterial3D.TransparencyEnum.Alpha, CullMode = BaseMaterial3D.CullModeEnum.Disabled, Roughness = 0.5f, RenderPriority = 1,
    };

    private byte m_Level;
    private float m_StrikeAge = 10;

    public ShieldModel(ModAssets assets, Weapon weapon)
    {
        Info = weapon.Shield!;
        m_Body = assets.CreateModel(weapon.Model) ?? new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(Info.Width, Info.Height, Info.Thickness) } };
        AddChild(m_Body);
        Hands = WeaponHands.LoadShield(assets, weapon, this);
        m_CrackPictures = [.. Info.Cracks.Select(assets.Picture)];
        foreach (MeshInstance3D part in ModAssets.FindAll<MeshInstance3D>(m_Body))
        {
            m_Surfaces.Add((part.Mesh.GenerateTriangleMesh(), PlaceIn(part)));
            if (part.Name == "glass")
            {
                m_Cracks = new MeshInstance3D { Mesh = part.Mesh, Transform = PlaceIn(part).Translated(new Vector3(0, 0, -0.004f)), MaterialOverride = m_CrackMaterial, Visible = false };
            }
        }

        if (m_Cracks is not null)
        {
            m_Body.AddChild(m_Cracks);
        }
    }

    public ShieldInfo Info { get; }

    public WeaponHands? Hands { get; }

    /// <summary>Where the hand holds it, in the space of this node.</summary>
    public Vector3 Grip => PointOf("grip_left") ?? new Vector3(0, 0.1f, 0.07f);

    /// <summary>For the other hand while nothing else is in it.</summary>
    public Vector3 Edge => PointOf("grip_right") ?? new Vector3(Info.Width / 2, 0, 0);

    /// <summary>How far a blow has pushed it forward right now, 0 to 1.</summary>
    public float StrikeShare
    {
        get
        {
            float share = m_StrikeAge / StrikeSeconds;
            return share >= 1 ? 0 : share < 0.3f ? Mathf.SmoothStep(0, 1, share / 0.3f) : 1 - Mathf.SmoothStep(0, 1, (share - 0.3f) / 0.7f);
        }
    }

    public void Strike() => m_StrikeAge = 0;

    /// <summary>Puts it to where the rules say it is, relative to a point.</summary>
    public void Place(in ShieldPlace place, Vector3 origin, Basis view, float delta)
    {
        m_StrikeAge += delta;
        Vector3 forward = WorldView.ToGodot(place.Forward);
        Vector3 center = WorldView.ToGodot(place.Center) + (forward * StrikeShare * StrikeMeters);
        var basis = new Basis(WorldView.ToGodot(place.Right), WorldView.ToGodot(place.Up), -forward);
        Transform = new Transform3D(view.Inverse() * basis, view.Inverse() * (center - origin));
    }

    public void ShowCracks(byte level)
    {
        if (level == m_Level)
        {
            return;
        }

        if (level < m_Level)
        {
            // Another one with whole glass.
            ClearMarks();
        }

        m_Level = level;
        if (m_Cracks is not null && m_CrackPictures.Count > 0)
        {
            m_Cracks.Visible = level > 0;
            m_CrackMaterial.AlbedoTexture = m_CrackPictures[Mathf.Clamp(level - 1, 0, m_CrackPictures.Count - 1)];
        }
    }

    public void ClearMarks()
    {
        m_Marks.ForEach(mark => mark.QueueFree());
        m_Marks.Clear();
    }

    /// <summary>A bullet has hit it from the front.</summary>
    /// <param name="point">From the middle to the right and up.</param>
    public void AddMark(System.Numerics.Vector2 point)
    {
        // On the glass the cracks show it.
        if (Info.IsWindow(point) || OnSurface(point) is not (Vector3 place, Vector3 normal))
        {
            return;
        }

        if (m_Marks.Count >= MostMarks)
        {
            m_Marks[0].QueueFree();
            m_Marks.RemoveAt(0);
        }

        float size = 0.032f + (GD.Randf() * 0.012f);
        Vector3 up = Mathf.Abs(normal.Y) > 0.9f ? Vector3.Right : Vector3.Up;
        GeometryInstance3D? like = ModAssets.FindAll<MeshInstance3D>(m_Body).FirstOrDefault();
        var mark = new MeshInstance3D
        {
            Mesh = new QuadMesh { Size = new Vector2(size, size) },
            MaterialOverride = MarkMaterial(),
            Transform = new Transform3D(Basis.LookingAt(-normal, up).Rotated(normal, GD.Randf() * Mathf.Tau), place + (normal * 0.0012f)),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Layers = like?.Layers ?? 1,
        };
        m_Marks.Add(mark);
        m_Body.AddChild(mark);
    }

    private (Vector3 Place, Vector3 Normal)? OnSurface(System.Numerics.Vector2 point)
    {
        var from = new Vector3(point.X, point.Y, -1);
        (Vector3 Place, Vector3 Normal)? nearest = null;
        foreach ((TriangleMesh mesh, Transform3D place) in m_Surfaces)
        {
            Transform3D back = place.AffineInverse();
            Godot.Collections.Dictionary hit = mesh.IntersectRay(back * from, (back.Basis * Vector3.Back).Normalized());
            if (hit.Count > 0 && place * hit["position"].AsVector3() is Vector3 found && (nearest is null || found.Z < nearest.Value.Place.Z))
            {
                Vector3 normal = (place.Basis * hit["normal"].AsVector3()).Normalized();
                nearest = (found, normal.Z > 0 ? -normal : normal);
            }
        }

        return nearest;
    }

    private Transform3D PlaceIn(Node3D part)
    {
        Transform3D place = Transform3D.Identity;
        for (Node3D? node = part; node is not null && node != this; node = node.GetParent() as Node3D)
        {
            place = node.Transform * place;
        }

        return place;
    }

    private Vector3? PointOf(string name) => m_Body.FindChild(name, true, false) is Node3D point ? PlaceIn(point).Origin : null;

    /// <summary>A new shield with a broken pane and a dent, to get the graphics card ready.</summary>
    public static ShieldModel CreateSample(ModAssets assets, Weapon weapon)
    {
        var sample = new ShieldModel(assets, weapon);
        sample.ShowCracks(1);
        sample.m_Body.AddChild(new MeshInstance3D { Mesh = new QuadMesh { Size = Vector2.One * 0.01f }, MaterialOverride = MarkMaterial() });
        return sample;
    }

    private static StandardMaterial3D? m_SharedMark;

    /// <summary>Bare metal around a small dent, with a dark ring of burnt paint.</summary>
    private static StandardMaterial3D MarkMaterial()
    {
        if (m_SharedMark is not null)
        {
            return m_SharedMark;
        }

        const int Size = 64;
        var picture = Image.CreateEmpty(Size, Size, false, Image.Format.Rgba8);
        for (int y = 0; y < Size; y++)
        {
            for (int x = 0; x < Size; x++)
            {
                var way = new Vector2(x - (Size / 2f) + 0.5f, y - (Size / 2f) + 0.5f);
                float angle = way.Angle();
                float radius = way.Length() / (Size / 2f) * (1 + (0.07f * Mathf.Sin(angle * 5)) + (0.05f * Mathf.Sin((angle * 11) + 1)));
                // Light from above on the rim, shade in the dent.
                float slope = way.Y / Mathf.Max(way.Length(), 0.1f);
                (float tone, float alpha) = radius < 0.26f ? (0.1f + (0.12f * slope), 1f) : radius < 0.6f ? (0.62f - (0.22f * slope * (radius < 0.42f ? -1 : 1)), 1f)
                    : (0.03f, Mathf.Clamp((1 - radius) / 0.4f, 0, 1) * 0.6f);
                picture.SetPixel(x, y, new Color(tone, tone, tone * 1.03f, alpha));
            }
        }

        picture.GenerateMipmaps();
        m_MarkPicture = ImageTexture.CreateFromImage(picture);
        m_SharedMark = new StandardMaterial3D { AlbedoTexture = m_MarkPicture, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.45f, Metallic = 0.4f };
        return m_SharedMark;
    }
}
