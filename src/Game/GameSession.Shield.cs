using Godot;
using SubnetZero.Core;
using SubnetZero.Net;

namespace SubnetZero.Game;

public sealed partial class GameSession
{
    private readonly OwnShield m_OwnShield = new();

    private void ShowOwnShield(in PlayerState state, bool hidden, float delta)
    {
        ShieldInfo? info = ShieldHandling.Of(state, m_Client.Weapons);
        if (m_OwnShield.Show(m_Assets!, info is null ? null : m_Client.Weapons[state.Primary.Weapon], () => CreateArms(m_Look!, m_Client.Session.PlayerId, m_Client.Team, out _)))
        {
            m_World.PrepareViewModel(m_OwnShield);
        }

        m_ViewModel.Beside = info is null ? null : OwnShield.WeaponAside * state.ShieldRaised;
        m_ViewModel.Shield = m_OwnShield.Model;
        m_OwnShield.Visible = !hidden && info is not null;
        if (info is not null)
        {
            m_OwnShield.Update(state, ShieldLook.Of(state, m_Client.Weapons), m_Camera.Rotation.X, alone: state.Active.Weapon == state.Primary.Weapon, delta);
        }
    }

    private void OnShieldStruck(ushort playerId, System.Numerics.Vector2 point)
    {
        if (playerId == m_Client.Session.PlayerId)
        {
            m_OwnShield.Hit(point);
        }
    }
}
