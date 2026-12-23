using System.Collections.Generic;
using Godot;
using SubnetZero.Core;
using SubnetZero.Net;

namespace SubnetZero.Game;

/// <summary>After the own death: watching others or flying around. Who may be watched is decided by <see cref="SpectatorRules"/>.</summary>
public sealed partial class GameSession
{
    private const float SecondsBeforeGhost = 2;

    /// <summary>With a quick return there is no time to look at the own death for long.</summary>
    private const float SecondsBeforeGhostWithRespawn = 0.5f;

    private const float GhostSpeed = 9;
    private const float GhostSlowSpeed = 3;

    /// <summary>How far the free camera can leave the map.</summary>
    private const float GhostRoom = 6;

    private bool m_IsGhost;
    private bool m_Flying;
    private ushort m_Watched;
    private Vector3 m_GhostPosition;
    private bool m_MouseBlocked;

    private byte OwnTeam => m_Client.Session.HasTeams ? m_Client.Team : (byte)0;

    /// <summary>Left and right mouse button go through the players, the space bar lets the camera fly.</summary>
    /// <returns>Whether the input is used up.</returns>
    private bool HandleGhostInput(InputEvent input)
    {
        if (!m_IsGhost)
        {
            return false;
        }

        switch (input)
        {
            case InputEventMouseButton { ButtonIndex: MouseButton.Left or MouseButton.Right, Pressed: true } button:
                Watch(m_Flying ? 0 : button.ButtonIndex == MouseButton.Left ? 1 : -1);
                return true;
            case InputEventKey { PhysicalKeycode: Key.Space, Pressed: true, Echo: false }:
                if (m_Flying)
                {
                    Watch(0);
                }
                else if (MayFly(m_Client.GetRemotePlayers()))
                {
                    StartFlying();
                }

                return true;
            default:
                return false;
        }
    }

    private bool MayFly(IReadOnlyList<PlayerSnapshot> players) => SpectatorRules.MayFly(players, OwnTeam, Mode.Respawn, Mode.Secret);

    /// <param name="step">0 returns to whoever was watched before.</param>
    private void Watch(int step)
    {
        ushort next = SpectatorRules.Step(SpectatorRules.Choices(m_Client.GetRemotePlayers(), OwnTeam), m_Watched, step);
        if (next != 0)
        {
            m_Watched = next;
            m_Flying = false;
        }
    }

    private void StartFlying()
    {
        // From the place and in the direction that is on the screen at the moment.
        m_Flying = true;
        m_GhostPosition = m_Camera.Position;
        m_Yaw = m_Camera.Rotation.Y;
        m_Pitch = Mathf.Clamp(m_Camera.Rotation.X, -PlayerInput.MaxPitch, PlayerInput.MaxPitch);
    }

    private void EndGhost()
    {
        m_IsGhost = false;
        m_Flying = false;
        m_Watched = 0;
    }

    /// <summary>Moves the camera of a dead player. Returns whose body must not be drawn, because the camera is inside of it.</summary>
    private ushort UpdateGhost(IReadOnlyList<PlayerSnapshot> players, float delta)
    {
        if (m_Client.Alive || m_DeadFor < (Mode.Respawn ? SecondsBeforeGhostWithRespawn : SecondsBeforeGhost))
        {
            m_IsGhost = false;
            return 0;
        }

        if (!m_IsGhost)
        {
            m_IsGhost = true;
            if (Mode.Respawn)
            {
                // It goes on in a moment. Jumping to somebody else would only confuse.
                StartFlying();
            }
        }

        // The rules can change while the camera flies, for example when somebody of the own team comes back.
        if (m_Flying && !MayFly(players))
        {
            m_Flying = false;
        }

        if (!m_Flying)
        {
            m_Watched = SpectatorRules.Step(SpectatorRules.Choices(players, OwnTeam), m_Watched, 0);
            foreach (PlayerSnapshot target in players)
            {
                if (target.PlayerId == m_Watched)
                {
                    float height = (target.Crouching ? PlayerState.CrouchingHeight : PlayerState.StandingHeight) - PlayerState.EyeBelowTop;
                    m_Camera.Position = WorldView.ToGodot(target.Position) + new Vector3(0, height, 0);
                    m_Camera.Rotation = new Vector3(target.Pitch, target.Yaw, 0);
                    m_Camera.Fov = NormalFov;
                    return m_Watched;
                }
            }

            return 0;
        }

        Fly(delta);
        return 0;
    }

    private void Fly(float delta)
    {
        m_Camera.Rotation = new Vector3(m_Pitch, m_Yaw, 0);
        m_Camera.Fov = NormalFov;
        if (HasControl && InputOverride is null)
        {
            float Held(Key forward, Key back) => (Input.IsPhysicalKeyPressed(forward) ? 1 : 0) - (Input.IsPhysicalKeyPressed(back) ? 1 : 0);
            Vector3 way = (m_Camera.Basis.X * Held(Key.D, Key.A)) - (m_Camera.Basis.Z * Held(Key.W, Key.S));
            m_GhostPosition += way.LimitLength(1) * (Input.IsPhysicalKeyPressed(Key.Shift) ? GhostSlowSpeed : GhostSpeed) * delta;
        }

        MapPlan plan = MapPicture.Of(m_Client.Map).Plan;
        m_GhostPosition = m_GhostPosition.Clamp(
            new Vector3(plan.Left - GhostRoom, -3, plan.Top - GhostRoom),
            new Vector3(plan.Left + (plan.Width / plan.PixelsPerMeter) + GhostRoom, 40, plan.Top + (plan.Height / plan.PixelsPerMeter) + GhostRoom));
        m_Camera.Position = m_GhostPosition;
    }

    private GhostState? DescribeGhost()
    {
        if (!m_IsGhost || m_Client.Status != ClientStatus.Connected)
        {
            return null;
        }

        IReadOnlyList<PlayerSnapshot> players = m_Client.GetRemotePlayers();
        return new GhostState(m_Flying || m_Watched == 0 ? "" : NameOf(m_Watched), SpectatorRules.Choices(players, OwnTeam).Count > (m_Flying ? 0 : 1), MayFly(players), m_Flying);
    }

    private HudView CurrentView()
    {
        Vector3 rotation = m_Camera.Rotation;
        return new HudView(m_Camera.Position, rotation.Y, rotation.X, m_Camera.Fov, m_World.HasSmoke ? place => m_World.SmokeAt(WorldView.ToGodot(place)) : null);
    }

    /// <summary>A click that has closed a menu or given the mouse back must not fire. The buttons count again after they were released.</summary>
    private bool MouseBelongsToGame()
    {
        bool pressed = Input.IsMouseButtonPressed(MouseButton.Left) || Input.IsMouseButtonPressed(MouseButton.Right);
        m_MouseBlocked = Input.MouseMode != Input.MouseModeEnum.Captured || (m_MouseBlocked && pressed);
        return !m_MouseBlocked;
    }
}
