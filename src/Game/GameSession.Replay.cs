using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SubnetZero.Core;
using SubnetZero.Net;

namespace SubnetZero.Game;

/// <summary>The own death once more, seen by the killer. The server has decided before that it helps nobody, see <see cref="KillCam"/>.</summary>
public sealed partial class GameSession
{
    /// <summary>First the own eyes see what has happened.</summary>
    private const float SecondsBeforeReplay = 0.7f;
    private const float SecondsBeforeFinalReplay = 0.4f;

    private KillCamMessage? m_PlannedReplay;
    private float m_ReplayWait;
    private KillReplay? m_Replay;
    private int m_ReplayWeapon = -1;
    private float m_ReplayAim;
    private float m_ReplayEye;
    private Vector3 m_ReplayFeet;

    private void PlanReplay(KillCamMessage kill)
    {
        // The end of a match may come right after the own death. Once is enough.
        if (!m_Settings.KillCam || m_Replay?.Kill.Tick == kill.Tick)
        {
            return;
        }

        EndReplay();
        m_PlannedReplay = kill;
        m_ReplayWait = kill.Final ? SecondsBeforeFinalReplay : SecondsBeforeReplay;
    }

    private void EndReplay()
    {
        m_PlannedReplay = null;
        if (m_Replay is null)
        {
            return;
        }

        m_Replay = null;
        m_World.EndReplay();
        // The own weapon comes back into the hands, and the picture jumps to where the player is.
        m_ShownWeapon = -1;
        m_Camera.Fov = NormalFov;
    }

    /// <returns>Whether the input is used up.</returns>
    private bool HandleReplayInput(InputEvent input)
    {
        if ((m_Replay is null && m_PlannedReplay is null) || KeyInput.NameOf(input) is not string pressed || !KeyBindings.IsSame(KeyInput.Of(KeyIds.SkipReplay), pressed))
        {
            return false;
        }

        EndReplay();
        return true;
    }

    /// <summary>Returns false if the present has to be shown.</summary>
    private bool ShowReplay(float delta)
    {
        if (m_PlannedReplay is KillCamMessage planned && (m_ReplayWait -= delta) <= 0)
        {
            m_PlannedReplay = null;
            m_Replay = planned.Final || !m_Client.Alive ? KillReplay.Create(m_Client.Recorder, planned) : null;
            (m_ReplayWeapon, m_ReplayAim, m_ReplayEye) = (-1, 0, 0);
        }

        if (m_Replay is null)
        {
            return false;
        }

        IReadOnlyList<RecordedEvent> events = m_Replay.Advance(delta);
        IReadOnlyList<PlayerSnapshot> players = m_Replay.Players;
        PlayerSnapshot killer = players.FirstOrDefault(player => player.PlayerId == m_Replay.Kill.KillerId);
        if (m_Replay.IsOver || killer.PlayerId == 0)
        {
            EndReplay();
            return false;
        }

        float speed = (float)m_Replay.Speed;
        m_World.ShowReplay(players, m_Client, killer.PlayerId, delta, speed);
        if (killer.Alive)
        {
            ShowViewOf(killer, delta * speed);
        }

        foreach (RecordedEvent item in events)
        {
            ShowPast(item, players, killer.PlayerId);
        }

        return true;
    }

    private void ShowViewOf(in PlayerSnapshot killer, float delta)
    {
        Weapon weapon = m_Client.Weapons[killer.Weapon < m_Client.Weapons.All.Count ? killer.Weapon : (byte)0];
        Cosmetics look = m_Client.GetCosmetics(killer.PlayerId);
        if (m_ReplayWeapon != killer.Weapon)
        {
            m_ReplayWeapon = killer.Weapon;
            m_ViewModel.Equip(m_Assets!, weapon, PlayerFigure.SkinFor(m_Client.Content, look, weapon.Id), CreateArms(look, killer.Team, out string? armsModel), armsModel, sharp: false);
            m_World.PrepareViewModel(m_ViewModel);
        }

        m_ViewModel.ShieldDamage = weapon.Shield is null ? 0 : killer.Shield?.Damage ?? 0;

        float eye = (killer.Crouching ? PlayerState.CrouchingHeight : PlayerState.StandingHeight) - PlayerState.EyeBelowTop;
        bool first = m_ReplayEye == 0;
        m_ReplayEye = first ? eye : Mathf.Lerp(m_ReplayEye, eye, Approach(18, delta));
        m_ReplayAim = Mathf.MoveToward(m_ReplayAim, killer.Aiming ? 1 : 0, delta / Mathf.Max(0.05f, weapon.AimSeconds));
        Vector3 feet = WorldView.ToGodot(killer.Position);
        Vector3 velocity = first || delta <= 0 ? Vector3.Zero : ((feet - m_ReplayFeet) / delta).LimitLength(12);
        m_ReplayFeet = feet;
        var turned = new Vector2(Mathf.Wrap(killer.Yaw - m_Camera.Rotation.Y, -Mathf.Pi, Mathf.Pi), killer.Pitch - m_Camera.Rotation.X);
        m_Camera.Position = feet + new Vector3(0, m_ReplayEye, 0);
        m_Camera.Rotation = new Vector3(killer.Pitch, killer.Yaw, 0);
        bool zoomed = weapon.HasZoom && killer.Aiming;
        m_Camera.Fov = zoomed ? weapon.ZoomFov : Mathf.Lerp(NormalFov, weapon.CanAim ? weapon.AimFov : NormalFov, Mathf.SmoothStep(0, 1, m_ReplayAim));
        // Only what everybody could see is known. The rest does not matter for the picture.
        var slot = new WeaponSlot(killer.Weapon, (short)weapon.Magazine, (short)weapon.Reserve);
        var state = new PlayerState
        {
            Position = killer.Position,
            Velocity = new System.Numerics.Vector3(velocity.X, velocity.Y, velocity.Z),
            OnGround = Mathf.Abs(velocity.Y) < 1.2f,
            Crouching = killer.Crouching,
            Yaw = killer.Yaw,
            Pitch = killer.Pitch,
            ActiveSlot = (byte)weapon.Slot,
            Primary = slot,
            Secondary = slot,
            Melee = slot,
            Grenade1 = slot,
            AimShare = m_ReplayAim,
            Zoomed = zoomed,
        };
        m_ViewModel.Update(new ViewFrame(state, weapon, m_Client.Session.TickRate, 0, turned, Hidden: m_Client.GetDisguise(killer.PlayerId) is not null), delta);
    }

    private void ShowPast(in RecordedEvent past, IReadOnlyList<PlayerSnapshot> players, ushort killer)
    {
        if (past.Blast is ExplosionMessage blast)
        {
            m_World.ShowExplosion(WorldView.ToGodot(blast.Position), blast.Radius);
            if (m_Assets!.AnyOf(blast.Radius > 0 ? m_ExplosionSounds : m_FlashSounds) is AudioStream bang)
            {
                m_World.PlayAt(WorldView.ToGodot(blast.Position), bang, 120);
            }

            return;
        }

        if (past.Event is not GameEvent item)
        {
            return;
        }

        bool own = item.ShooterId == killer;
        if (item.Zone == HitZone.Shield)
        {
            ushort holder = item.VictimId;
            m_World.ShowBlock(item, m_Client.Weapons, players.Where(player => player.PlayerId == holder).Cast<PlayerSnapshot?>().FirstOrDefault(), killer);
            return;
        }

        if (item.IsHit)
        {
            m_World.ShowHit(item, m_Client.Weapons, own: 0, m_Client.Session.MaxHealth);
            if (own)
            {
                m_Hud.ShowHitMarker(item.Killed ? HitKind.Kill : item.Zone == HitZone.Head ? HitKind.Head : item.Armored ? HitKind.Armor : HitKind.Body);
                Play(m_Feedback, item.Killed ? SoundBank.Kill : SoundBank.Hit);
            }

            return;
        }

        if (item.Shot.Weapon >= m_Client.Weapons.All.Count)
        {
            return;
        }

        Weapon weapon = m_Client.Weapons[item.Shot.Weapon];
        Vector3 muzzle = m_World.ReplayMuzzleOf(item.ShooterId) ?? (WorldView.ToGodot(item.Shot.Origin) + new Vector3(0, -0.15f, 0));
        if (own)
        {
            m_ViewModel.Shoot(weapon);
            muzzle = m_ViewModel.Visible && m_ViewModel.Model is not null ? m_ViewModel.Flash(weapon.FlashSize) : muzzle;
        }
        else
        {
            m_World.ShowMuzzle(muzzle, weapon);
        }

        if (!weapon.IsGrenade)
        {
            m_World.ShowShot(muzzle, m_Client.TraceForDisplay(item.Shot, item.ShooterId, players), weapon, item.Shot.Seed);
        }

        PlayShotAt(muzzle, weapon);
    }

    private ReplayState? DescribeReplay()
    {
        if (m_Replay is null || m_Client.Status != ClientStatus.Connected)
        {
            return null;
        }

        KillCamMessage kill = m_Replay.Kill;
        return new ReplayState(
            NameOf(kill.KillerId), TeamOf(kill.KillerId), kill.Weapon < m_Client.Weapons.All.Count ? m_Client.Weapons[kill.Weapon] : null, kill.Health, kill.Distance, kill.Final);
    }
}
