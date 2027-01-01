using System.Collections.Generic;
using Godot;
using SubnetZero.Core;
using SubnetZero.ModApi;
using Aabb = Godot.Aabb;

namespace SubnetZero.Game;

/// <summary>
/// Silhouettes of weapons. A picture with the name of the model lies next to it. Weapons without one, for example from mods,
/// are photographed from their own model.
/// </summary>
public sealed partial class WeaponIcons : Node
{
    private const int FramesUntilReady = 2;

    private static readonly Vector2I m_Size = new(512, 192);

    private readonly Dictionary<string, Texture2D?> m_Icons = [];
    private readonly Queue<Weapon> m_Waiting = new();
    private readonly SubViewport m_Studio = new()
    {
        Size = m_Size,
        OwnWorld3D = true,
        TransparentBg = true,
        RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled,
    };

    // The right side of a weapon: the barrel points along -Z, which is to the right in the picture.
    private readonly Camera3D m_Camera = new() { Projection = Camera3D.ProjectionType.Orthogonal, RotationDegrees = new Vector3(0, 90, 0), Near = 0.01f, Far = 20 };
    private readonly StandardMaterial3D m_White = new() { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = Colors.White, CullMode = BaseMaterial3D.CullModeEnum.Disabled };
    private ModAssets? m_Assets;
    private Weapon? m_Current;
    private Node3D? m_Model;
    private int m_Frames;

    public override void _Ready()
    {
        AddChild(m_Studio);
        m_Studio.AddChild(m_Camera);
    }

    /// <summary>Models come from the mods of the server, so they are only known after joining.</summary>
    public void Use(ModAssets assets) => m_Assets = assets;

    /// <summary>Null as long as the picture is not finished, or if the weapon has no model.</summary>
    public Texture2D? Of(Weapon weapon)
    {
        if (m_Icons.TryGetValue(weapon.Id, out Texture2D? icon))
        {
            return icon;
        }

        if (m_Assets?.PictureOf(weapon.Model) is Texture2D ready)
        {
            return m_Icons[weapon.Id] = ready;
        }

        if (m_Assets is not null)
        {
            m_Icons[weapon.Id] = null;
            m_Waiting.Enqueue(weapon);
        }

        return null;
    }

    /// <summary>Equipment has no model, only a picture.</summary>
    public Texture2D? Of(ItemInfo item) => m_Assets?.Picture(ModAssets.Join(item.Id, "assets/items/", ".png"));

    public override void _Process(double delta)
    {
        if (m_Current is null)
        {
            if (m_Waiting.TryDequeue(out Weapon? next))
            {
                Photograph(next);
            }
        }
        else if (++m_Frames >= FramesUntilReady)
        {
            m_Icons[m_Current.Id] = Develop();
            m_Model?.QueueFree();
            (m_Model, m_Current) = (null, null);
            m_Studio.RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled;
        }
    }

    private void Photograph(Weapon weapon)
    {
        // Without a screen there is nothing to photograph.
        if (DisplayServer.GetName() == "headless" || m_Assets!.CreateModel(weapon.Model) is not Node3D model)
        {
            return;
        }

        (m_Current, m_Model, m_Frames) = (weapon, model, 0);
        m_Studio.AddChild(model);
        if (model is MeshInstance3D root)
        {
            root.MaterialOverride = m_White;
        }

        foreach (MeshInstance3D mesh in ModAssets.FindAll<MeshInstance3D>(model))
        {
            mesh.MaterialOverride = m_White;
        }

        Aabb bounds = BoundsOf(model);
        m_Camera.Position = bounds.GetCenter() + new Vector3(10, 0, 0);
        m_Camera.Size = Mathf.Max(0.01f, Mathf.Max(bounds.Size.Y, bounds.Size.Z * m_Size.Y / m_Size.X) * 1.05f);
        WorldView.Smooth(m_Studio, GetViewport());
        m_Studio.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
    }

    /// <summary>Cuts off the empty border and makes everything white. The half transparent pixels of the edge would be grey otherwise.</summary>
    private ImageTexture? Develop()
    {
        if (m_Studio.GetTexture().GetImage() is not Image photo || photo.IsEmpty())
        {
            return null;
        }

        photo.Convert(Image.Format.Rgba8);
        Rect2I used = photo.GetUsedRect();
        if (used.Size.X < 2 || used.Size.Y < 2)
        {
            return null;
        }

        Image cut = photo.GetRegion(used);
        byte[] pixels = cut.GetData();
        for (int i = 0; i + 3 < pixels.Length; i += 4)
        {
            pixels[i] = pixels[i + 1] = pixels[i + 2] = byte.MaxValue;
        }

        Image icon = Image.CreateFromData(used.Size.X, used.Size.Y, false, Image.Format.Rgba8, pixels);
        icon.GenerateMipmaps();
        return ImageTexture.CreateFromImage(icon);
    }

    /// <summary>Box around all meshes of a model, relative to the model itself.</summary>
    public static Aabb BoundsOf(Node3D model)
    {
        Aabb? all = null;
        void Visit(Node node, Transform3D place)
        {
            if (node is MeshInstance3D { Mesh: not null } mesh)
            {
                Aabb box = place * mesh.Mesh.GetAabb();
                all = all is Aabb before ? before.Merge(box) : box;
            }

            foreach (Node child in node.GetChildren())
            {
                Visit(child, child is Node3D spatial ? place * spatial.Transform : place);
            }
        }

        Visit(model, Transform3D.Identity);
        return all ?? new Aabb(new Vector3(-0.2f, -0.2f, -0.2f), new Vector3(0.4f, 0.4f, 0.4f));
    }
}
