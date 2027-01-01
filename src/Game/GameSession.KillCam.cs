using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SubnetZero.Core;
using SubnetZero.ModApi;
using SubnetZero.Net;

namespace SubnetZero.Game;

/// <summary>What is written over a replay.</summary>
/// <param name="Progress">0 to 1.</param>
/// <param name="ScopeView">The killer looks through a scope.</param>
/// <param name="Crosshair">False over the sights, which show it themselves.</param>
public readonly record struct KillCamState(
    bool Final, string Killer, byte KillerTeam, string Victim, byte VictimTeam, Weapon? Weapon, bool Headshot, int Health, float Distance, float Progress, bool ScopeView, bool Crosshair)
{
    /// <summary>Null if nothing has flown in a straight line.</summary>
    public KillShot? Shot { get; init; }
}

/// <summary>The own death, or the last one of a match, through the eyes of the killer. The server has decided that it may be seen.</summary>
public sealed partial class GameSession
{
    /// <summary>A replay of a death that comes later than this belongs to something that is long over.</summary>
    private const float KillCamPatience = 3;

    /// <summary>The line of the shot appears a little before it, and is only bright once it has been fired.</summary>
    private const float ShotLineAhead = 1, ShotLineBefore = 0.35f;

    private const float KillCamAim = 0.4f, KillCamFlash = 0.4f;

    private KillClipPlayback? m_KillCam;
    private KillShot? m_KillShot;
    private Cosmetics m_KillerLook = Cosmetics.Default;
    private int m_KillCamWeapon = -1;
    private float m_KillCamEye;
    private float m_KillCamFov;
    private Vector2 m_KillCamLook;
    private bool m_KillCamReloads;
    private uint m_KillCamLife;
    private KillCamWish? m_SentWish;

    /// <summary>For automatic tests and pictures.</summary>
    public KillClipPlayback? KillCam => m_KillCam;

    private void SendKillCamWish()
    {
        var wish = (KillCamWish)m_Settings.KillCam;
        if (m_SentWish != wish)
        {
            m_SentWish = wish;
            m_Client.SendKillCamWish(wish);
        }
    }

    /// <returns>Whether the input is used up. During a replay nothing else can be done.</returns>
    private bool HandleKillCamInput(InputEvent input)
    {
        if (m_KillCam is null)
        {
            return false;
        }

        if (KeyInput.NameOf(input) is string pressed && KeyBindings.IsSame(KeyInput.Of(KeyIds.KillCamSkip), pressed))
        {
            StopKillCam();
            return true;
        }

        // The view would be somewhere else afterwards.
        return input is InputEventMouseMotion;
    }

    /// <summary>Returns true while a replay fills the screen, instead of everything that happens right now.</summary>
    private bool UpdateKillCam(float delta)
    {
        if (m_Client.NextKillClip is KillClip next)
        {
            m_Client.NextKillClip = null;
            bool late = !next.Final && (m_Client.Alive || m_DeadFor > KillCamPatience);
            if (m_Settings.KillCam != 0 && !late)
            {
                ulong start = Time.GetTicksUsec();
                StartKillCam(next);
                ShaderWarmUp.MarkWork(ref start, "the start of a replay");
            }
        }

        if (m_KillCam is null)
        {
            return false;
        }

        // The time of the game stands still during a stutter, the one of the server does not.
        m_KillCam.Follow(Time.GetTicksUsec() / 1e6);
        // A new life or the next round is more important.
        if (m_KillCam.IsOver || m_KillCamLife != m_Client.Life)
        {
            StopKillCam();
            return false;
        }

        ShowKillCam(m_KillCam, delta);
        return true;
    }

    private void StartKillCam(KillClip clip)
    {
        if (m_KillCam is null)
        {
            m_World.BeginReplay(clip.Seconds);
        }

        m_KillCam = new KillClipPlayback(clip, m_Client.Weapons) { Patience = !clip.Final && m_Settings.KillCam == (int)KillCamWish.Full ? 0.85 : 0.35 };
        m_KillShot = KillShot.Of(clip, m_Client.Weapons);
        m_World.RemoveShotLine();
        if (m_KillShot is KillShot shot)
        {
            m_World.PlaceShotLine(shot, HudTheme.Critical);
        }

        m_KillerLook = m_Client.GetCosmetics(clip.Killer);
        m_KillCamWeapon = -1;
        m_KillCamLife = m_Client.Life;
        m_KillCamReloads = false;
        PlayerState view = m_KillCam.View;
        m_KillCamEye = view.Height - PlayerState.EyeBelowTop;
        m_KillCamFov = NormalFov;
        m_KillCamLook = new Vector2(view.Yaw, view.Pitch);
        m_Handling.Stop();
        m_Hud.ForgetDamage();
    }

    private void StopKillCam()
    {
        if (m_KillCam is not KillClipPlayback clip)
        {
            return;
        }

        m_KillCam = null;
        m_World.EndReplay();
        m_World.RemoveShotLine();
        m_Handling.Stop();
        // The own weapon comes back into the hands.
        m_ShownWeapon = -1;
        if (!clip.Clip.Final)
        {
            m_Client.SkipKillCam();
        }
    }

    private void ShowKillCam(KillClipPlayback clip, float delta)
    {
        PlayerState state = clip.View;
        Weapon weapon = m_Client.Weapons[state.Active.Weapon];
        m_KillCamEye = Mathf.Lerp(m_KillCamEye, state.Height - PlayerState.EyeBelowTop, Approach(18, delta));
        m_Camera.Position = WorldView.ToGodot(state.Position) + new Vector3(0, m_KillCamEye, 0);
        m_Camera.Rotation = new Vector3(Mathf.Clamp(state.Pitch, -1.56f, 1.56f), state.Yaw, 0);
        float aimFov = weapon.CanAim ? weapon.AimFov : NormalFov * 0.88f;
        float fov = state.Zoomed && !ShowsKillerGlass(weapon) ? weapon.ZoomFov : Mathf.Lerp(NormalFov, aimFov, Mathf.SmoothStep(0, 1, state.AimShare));
        m_KillCamFov = Mathf.Lerp(m_KillCamFov, fov, Approach(28, delta));
        m_Camera.Fov = m_KillCamFov;

        m_World.FadeShotLine(clip.IsAfterKill ? 1 : ShotLineBefore * Mathf.SmoothStep(-ShotLineAhead, 0, clip.SecondsAfterKill));
        IReadOnlyList<PlayerSnapshot> players = clip.Players;
        ulong start = Time.GetTicksUsec();
        m_World.ShowPlayers(players, m_Client, delta, disguiseOf: clip.DisguiseOf);
        ShaderWarmUp.MarkWork(ref start, "the players of a replay");
        // The own body of somebody who has survived would stand in the picture.
        ShowOwnBody(delta, 1, hidden: true);
        start = Time.GetTicksUsec();
        ShowKillerHands(clip, state, weapon, delta);
        ShaderWarmUp.MarkWork(ref start, "the hands of a replay");
        while (clip.TryGetBlast(out KillClipBlast blast))
        {
            ShowExplosion(blast.Position, blast.Radius);
        }

        while (clip.TryGetEvent(out GameEvent item))
        {
            ShowReplayed(clip, item, players);
        }

        ShaderWarmUp.MarkWork(ref start, "the events of a replay");
        // Things on the ground stay, as long as they were there at that time.
        List<RemoteEntity> entities = [.. m_Client.Entities.Where(entity => entity.BornTick < clip.Clip.FirstTick && !IsFlying(entity)), .. clip.Things];
        m_World.ShowEntities(entities, m_Client, delta);
        ShaderWarmUp.MarkWork(ref start, "the things of a replay");
        m_World.ShowMarkers([], delta);
        m_Hud.ShowSmoke(m_World.SmokeAt(m_Camera.Position), m_World.SmokeColor);
    }

    private bool ShowsKillerGlass(Weapon weapon) => weapon.HasLens && m_Settings.Graphics[GraphicsParts.Scopes] > 0;

    private static bool IsFlying(RemoteEntity entity) => entity.Description.Shape == "sphere";

    private void ShowKillerHands(KillClipPlayback clip, in PlayerState state, Weapon weapon, float delta)
    {
        if (m_KillCamWeapon != state.Active.Weapon)
        {
            m_KillCamWeapon = state.Active.Weapon;
            m_ViewModel.Equip(
                m_Assets!, weapon, PlayerFigure.SkinFor(m_Client.Content, m_KillerLook, weapon.Id), CreateArms(m_KillerLook, clip.Clip.Killer, clip.Clip.KillerTeam, out string? arms), arms, sharp: m_Settings.Quality >= 1);
            m_World.PrepareViewModel(m_ViewModel);
        }

        bool reloads = state.ReloadTicks > 0;
        if (reloads && !m_KillCamReloads && m_Assets!.SoundOf(weapon, "reload") is AudioStream steps)
        {
            // Often it was already going on when the replay begins.
            m_Handling.Stream = steps;
            float whole = WeaponHandling.ReloadTicksOf(weapon, state.Active.Magazine, m_Client.Session.Movement, m_Client.Session.TickRate);
            m_Handling.PitchScale = weapon.ReloadSeconds * m_Client.Session.TickRate / Math.Max(1, whole);
            m_Handling.Play(weapon.ReloadSeconds * Math.Max(0, 1 - (state.ReloadTicks / Math.Max(1, whole))));
        }

        m_KillCamReloads = reloads;
        var turned = new Vector2(Mathf.Wrap(state.Yaw - m_KillCamLook.X, -Mathf.Pi, Mathf.Pi), state.Pitch - m_KillCamLook.Y);
        m_KillCamLook = new Vector2(state.Yaw, state.Pitch);
        ShowOwnShield(state, hidden: false, delta);
        // Sights in front of the eye would hide the victim, which is what this is about. The weapon only comes halfway up.
        // In the glass of a scope the victim is even larger.
        m_ViewModel.HasRealScopes = m_Settings.Graphics[GraphicsParts.Scopes] > 0;
        PlayerState shown = state with { AimShare = state.AimShare * (ShowsKillerGlass(weapon) ? 1 : KillCamAim) };
        m_ViewModel.Update(new ViewFrame(shown, weapon, m_Client.Session.TickRate, 0, turned, Hidden: false, m_Client.Session.Movement), delta);
        m_World.ShowSight(m_Camera, m_ViewModel.Glass);
        m_Handling.VolumeDb = reloads && m_ViewModel.HandsSkipStep ? -80 : HandlingVolume;
    }

    private void ShowReplayed(KillClipPlayback clip, in GameEvent item, IReadOnlyList<PlayerSnapshot> players)
    {
        bool byKiller = item.ShooterId == clip.Clip.Killer;
        if (item.IsHit)
        {
            m_World.ShowHit(item, m_Client.Weapons, own: 0, m_Client.Session.MaxHealth);
            if (byKiller)
            {
                m_Hud.ShowHitMarker(item.Killed ? HitKind.Kill : item.Zone == HitZone.Head ? HitKind.Head : item.Armored ? HitKind.Armor : HitKind.Body);
                PlayHit(item);
            }

            return;
        }

        if (item.Shot.Weapon >= m_Client.Weapons.All.Count)
        {
            return;
        }

        if (!byKiller)
        {
            ShowShotOf(item, players);
            return;
        }

        Weapon weapon = m_Client.Weapons[item.Shot.Weapon];
        m_ViewModel.Shoot(weapon);
        m_OwnShield.Strike(weapon);
        Play(m_OwnShots[m_NextOwnShot], SoundOf(weapon));
        m_NextOwnShot = (m_NextOwnShot + 1) % m_OwnShots.Length;
        if (weapon.IsGrenade)
        {
            return;
        }

        bool zoomed = clip.View.Zoomed && !m_ViewModel.ShowsGlass;
        (Vector3 muzzle, Vector3 forward) = zoomed || m_ViewModel.Model is null
            ? (m_Camera.ToGlobal(new Vector3(0, -0.1f, -0.3f)), -m_Camera.GlobalBasis.Z) : m_ViewModel.Flash(weapon, Mathf.Lerp(1, KillCamFlash, clip.View.AimShare));
        if (zoomed)
        {
            m_World.ShowMuzzle(muzzle, forward, weapon, onlyLight: true);
        }
        else
        {
            m_World.ShowOwnMuzzle(muzzle, forward, weapon);
        }

        if (m_ViewModel.Model is WeaponModel model)
        {
            m_Loose.Eject(model, weapon.CaseKind, WorldView.ToGodot(clip.View.Velocity), m_ViewModel.Aimed);
        }

        m_World.ShowShot(muzzle, m_Client.TraceForDisplay(item.Shot, item.ShooterId, players, clip.DisguiseOf), weapon, item.Shot.Seed);
    }

    private KillCamState? DescribeKillCam()
    {
        if (m_KillCam is not KillClipPlayback clip)
        {
            return null;
        }

        KillClip kill = clip.Clip;
        PlayerState view = clip.View;
        return new KillCamState(
            kill.Final, kill.KillerName, kill.KillerTeam, kill.VictimName, kill.VictimTeam, kill.Weapon < m_Client.Weapons.All.Count ? m_Client.Weapons[kill.Weapon] : null,
            kill.Headshot, kill.KillerHealth, kill.Distance, clip.Progress, view.Zoomed && !m_ViewModel.ShowsGlass, Crosshair: !(view.AimShare > 0.5f && m_ViewModel.ShowsGlass)) { Shot = m_KillShot };
    }
}
