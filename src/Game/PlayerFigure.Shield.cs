using Godot;
using SubnetZero.Core;
using SubnetZero.Net;

namespace SubnetZero.Game;

public sealed partial class PlayerFigure
{
    private ShieldModel? m_Shield;
    private int m_ShieldWeapon = WeaponSlot.NoWeapon;

    public ShieldModel? Shield => m_Shield;

    /// <summary>The shield is exactly where bullets stop at it.</summary>
    private void ShowShield(in PlayerSnapshot player, WeaponCatalog weapons, float delta)
    {
        int wanted = m_Object is null && player.Shield.Weapon < weapons.All.Count && weapons[player.Shield.Weapon].Shield is not null ? player.Shield.Weapon : WeaponSlot.NoWeapon;
        if (wanted != m_ShieldWeapon)
        {
            m_ShieldWeapon = wanted;
            m_Shield?.QueueFree();
            m_Shield = wanted == WeaponSlot.NoWeapon ? null : new ShieldModel(m_Assets, weapons[(byte)wanted]);
            if (m_Shield is not null)
            {
                AddChild(m_Shield);
                ApplyRole();
            }
        }

        m_Hold?.Carry(this, m_Shield, player.Shield.Raised, player.Weapon == player.Shield.Weapon);
        if (m_Shield is null)
        {
            return;
        }

        m_Shield.Place(ShieldPlace.Of(m_Shield.Info, default, player.Crouching, 0, player.Pitch, player.Shield.Raised), Vector3.Zero, Basis.Identity, delta);
        m_Shield.ShowCracks(player.Shield.Cracks);
        m_Shield.Visible = m_Role != FigureRole.Legs;
    }

    /// <summary>It falls down beside the body, unless it lies on the ground by itself already.</summary>
    private void LayShieldDown(bool keepsWeapon)
    {
        if (m_Shield is null)
        {
            return;
        }

        m_Shield.Visible = keepsWeapon;
        if (keepsWeapon && IsInsideTree())
        {
            Tween fall = CreateTween().SetParallel().SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
            fall.TweenProperty(m_Shield, "position", new Vector3(-0.75f, 0.05f, -0.1f), 0.5);
            fall.TweenProperty(m_Shield, "rotation", new Vector3(Mathf.Pi / 2, 0.5f, 0), 0.5);
        }
    }
}
