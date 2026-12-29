using System;
using Godot;
using SubnetZero.Core;
using SubnetZero.ModApi;
using SubnetZero.Net;

namespace SubnetZero.Game;

/// <summary>
/// The shield of a player as others see it. It stands exactly where the server stops bullets, so what looks covered is covered.
/// The nodes "damage_1" to "damage_3" of the model appear one after the other.
/// </summary>
public sealed partial class ShieldView : Node3D
{
    private const string DamageNode = "damage_";
    private const float BackTilt = 0.1f;

    private readonly ShieldInfo m_Info;
    private readonly Node3D? m_Model;
    private readonly Vector3 m_Middle;
    private float m_Raised;
    private int m_Damage = -1;

    public ShieldView(ModAssets assets, Weapon weapon, SkinInfo? skin)
    {
        m_Info = weapon.Shield!;
        m_Model = assets.CreateModel(weapon.Model);
        if (m_Model is null)
        {
            m_Model = new MeshInstance3D
            {
                Mesh = new BoxMesh { Size = new Vector3(m_Info.Width, m_Info.Height, 0.02f) },
                MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.12f, 0.12f, 0.13f), Roughness = 0.6f },
            };
        }
        else
        {
            assets.ApplySkin(m_Model, skin);
            // The plate and not the hand has to be in the right place.
            Vector3 middle = WeaponIcons.BoundsOf(m_Model).GetCenter();
            m_Middle = middle with { Z = m_Model.FindChild("sight", true, false) is Node3D window ? window.Position.Z : middle.Z };
        }

        AddChild(m_Model);
    }

    /// <summary>Seen from the feet of the player.</summary>
    public void Show(CarriedShield shield, bool inHands, bool crouching, float delta)
    {
        m_Raised = Mathf.Lerp(m_Raised, shield.Raised, 1 - Mathf.Exp(-25 * delta));
        ShieldCover cover = m_Info.Cover(inHands, m_Raised, crouching);
        // A low edge is cut off by the rule, but the plate stays as large as it is.
        Vector3 place = new(0, cover.Top - (m_Info.Height / 2), cover.OnBack ? cover.Distance * 0.6f : -cover.Distance);
        Basis turn = cover.OnBack ? new Basis(Vector3.Up, Mathf.Pi) * new Basis(Vector3.Right, BackTilt) : Basis.Identity;
        m_Model!.Transform = new Transform3D(turn, place - (turn * m_Middle));
        if (m_Damage != shield.Damage)
        {
            m_Damage = shield.Damage;
            ShowDamage(m_Model, m_Damage);
        }
    }

    /// <param name="level">0 for none.</param>
    public static void ShowDamage(Node model, int level)
    {
        for (int i = 1; i <= CarriedShield.WorstDamage; i++)
        {
            if (model.FindChild($"{DamageNode}{i}", true, false) is Node3D part)
            {
                part.Visible = i <= level;
            }
        }
    }
}
