using Godot;
using SubnetZero.Core;

namespace SubnetZero.Game;

/// <summary>Placeholder weapon made of boxes. The origin is the grip, the barrel points along -Z.</summary>
public sealed partial class WeaponModel : Node3D
{
    private static readonly StandardMaterial3D m_Metal = new()
    {
        AlbedoColor = new Color(0.13f, 0.135f, 0.15f),
        Metallic = 0.75f,
        Roughness = 0.38f,
    };

    private static readonly StandardMaterial3D m_Grip = new() { AlbedoColor = new Color(0.22f, 0.2f, 0.18f), Roughness = 0.9f };
    private static readonly StandardMaterial3D m_Wood = new() { AlbedoColor = new Color(0.36f, 0.22f, 0.12f), Roughness = 0.6f };
    private static readonly StandardMaterial3D m_Steel = new() { AlbedoColor = new Color(0.75f, 0.77f, 0.8f), Metallic = 0.9f, Roughness = 0.25f };

    public WeaponModel(Weapon weapon)
    {
        switch (weapon.Class)
        {
            case WeaponClass.Pistol:
                bool large = weapon.Damage > 40;
                Add(0.035f, 0.045f, large ? 0.26f : 0.19f, 0, 0.05f, large ? -0.1f : -0.06f, large ? m_Steel : m_Metal);
                Add(0.032f, 0.11f, 0.045f, 0, -0.02f, 0.01f, large ? m_Wood : m_Grip, 12);
                if (large)
                {
                    Add(0.05f, 0.05f, 0.05f, 0, 0.035f, -0.03f, m_Steel);
                }

                MuzzleDistance = large ? 0.24f : 0.16f;
                break;
            case WeaponClass.Melee:
                Add(0.025f, 0.03f, 0.12f, 0, 0, 0, m_Grip);
                Add(0.006f, 0.035f, 0.2f, 0, 0.003f, -0.16f, m_Steel);
                MuzzleDistance = 0.26f;
                break;
            case WeaponClass.Shotgun:
                Add(0.045f, 0.06f, 0.24f, 0, 0.03f, -0.04f, m_Metal);
                Add(0.028f, 0.028f, 0.5f, 0, 0.05f, -0.4f, m_Metal);
                Add(0.045f, 0.04f, 0.16f, 0, 0.015f, -0.36f, m_Wood);
                Stock(m_Wood);
                MuzzleDistance = 0.65f;
                break;
            case WeaponClass.Smg:
                Add(0.045f, 0.07f, 0.26f, 0, 0.03f, -0.08f, m_Metal);
                Add(0.02f, 0.02f, 0.1f, 0, 0.04f, -0.25f, m_Metal);
                Add(0.028f, 0.19f, 0.04f, 0, -0.09f, -0.12f, m_Metal);
                Add(0.03f, 0.1f, 0.04f, 0, -0.04f, 0.02f, m_Grip, 12);
                Add(0.02f, 0.05f, 0.14f, 0, 0.03f, 0.12f, m_Metal);
                MuzzleDistance = 0.3f;
                break;
            case WeaponClass.Sniper:
                Add(0.045f, 0.06f, 0.36f, 0, 0.03f, -0.08f, m_Grip);
                Add(0.024f, 0.024f, 0.6f, 0, 0.045f, -0.55f, m_Metal);
                Add(0.045f, 0.045f, 0.26f, 0, 0.11f, -0.08f, m_Metal);
                Add(0.028f, 0.09f, 0.07f, 0, -0.03f, -0.1f, m_Metal);
                Stock(m_Grip);
                MuzzleDistance = 0.86f;
                break;
            default:
                bool heavy = weapon.Id.EndsWith("heavy");
                Material furniture = heavy ? m_Wood : m_Grip;
                Add(0.045f, 0.07f, 0.28f, 0, 0.03f, -0.06f, m_Metal);
                Add(0.048f, 0.05f, 0.2f, 0, 0.035f, -0.29f, furniture);
                Add(0.02f, 0.02f, 0.2f, 0, 0.045f, -0.48f, m_Metal);
                Add(0.028f, 0.17f, 0.06f, 0, -0.08f, -0.14f, m_Metal, heavy ? -18 : -6);
                Add(0.03f, 0.1f, 0.04f, 0, -0.04f, 0.02f, furniture, 14);
                Add(0.012f, 0.035f, 0.02f, 0, 0.08f, -0.36f, m_Metal);
                Stock(furniture);
                MuzzleDistance = 0.58f;
                break;
        }
    }

    public float MuzzleDistance { get; }

    private void Stock(Material material)
    {
        Add(0.036f, 0.05f, 0.1f, 0, 0.02f, 0.12f, material);
        Add(0.036f, 0.1f, 0.13f, 0, -0.005f, 0.22f, material);
    }

    private void Add(float width, float height, float length, float x, float y, float z, Material material, float tilt = 0) => AddChild(new MeshInstance3D
    {
        Mesh = new BoxMesh { Size = new Vector3(width, height, length) },
        Position = new Vector3(x, y, z),
        RotationDegrees = new Vector3(tilt, 0, 0),
        MaterialOverride = material,
    });
}
