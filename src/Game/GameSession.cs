using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SubnetZero.Core;
using SubnetZero.Net;

namespace SubnetZero.Game;

/// <summary>One running game: connects the keyboard and mouse with the client and the client with the picture.</summary>
public sealed partial class GameSession : Node3D
{
    private const float RadiansPerPixel = 0.0022f;
    private const int MaxTicksPerFrame = 8;

    private static readonly (Key Key, InputButtons Button)[] m_Keys =
    [
        (Key.W, InputButtons.Forward),
        (Key.S, InputButtons.Back),
        (Key.A, InputButtons.Left),
        (Key.D, InputButtons.Right),
        (Key.Space, InputButtons.Jump),
        (Key.Ctrl, InputButtons.Crouch),
        (Key.Shift, InputButtons.Walk),
    ];

    private readonly GameClient m_Client;
    private readonly ServerHost? m_Host;
    private readonly UserSettings m_Settings;
    private readonly WorldView m_World = new();
    private readonly Hud m_Hud = new();
    private readonly Camera3D m_Camera = new() { Fov = 62, Near = 0.05f };
    private readonly string m_HostInfo = "";
    private InputButtons m_Tapped;
    private double m_TickTime;
    private float m_Yaw;
    private float m_Pitch;
    private float m_EyeHeight;
    private uint m_ShownLife;
    private bool m_WorldBuilt;

    public GameSession(GameClient client, ServerHost? host, UserSettings settings)
    {
        m_Client = client;
        m_Host = host;
        m_Settings = settings;
        if (host is not null)
        {
            string addresses = string.Join('\n', LanGuard.ReadLocalNetworks().Select(network => $"{network.Address}:{host.Port}"));
            m_HostInfo = Loca.Text("game.host_info", addresses);
            if (!host.IsDiscoverable)
            {
                m_HostInfo += $"\n{Loca.Text("game.not_discoverable")}";
            }
        }
    }

    public GameClient Client => m_Client;
    public ServerHost? Host => m_Host;
    public Hud Hud => m_Hud;

    /// <summary>False while a menu is open: the player stands still, but the game goes on.</summary>
    public bool HasControl { get; set; } = true;

    /// <summary>Replaces keyboard and mouse in automatic tests.</summary>
    public Func<GameClient, (InputButtons Buttons, float Yaw, float Pitch)>? InputOverride { get; set; }

    public List<ShotEvent> ReceivedShots { get; } = [];

    public override void _Ready()
    {
        AddChild(m_World);
        AddChild(m_Camera);
        var layer = new CanvasLayer();
        AddChild(layer);
        layer.AddChild(m_Hud);
    }

    public override void _ExitTree()
    {
        m_Client.Dispose();
        m_Host?.Dispose();
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (!HasControl)
        {
            return;
        }

        switch (@event)
        {
            case InputEventMouseMotion motion when Input.MouseMode == Input.MouseModeEnum.Captured:
                float scale = RadiansPerPixel * m_Settings.MouseSensitivity;
                m_Yaw = Mathf.Wrap(m_Yaw - (motion.ScreenRelative.X * scale), -Mathf.Pi, Mathf.Pi);
                m_Pitch = Mathf.Clamp(m_Pitch - (motion.ScreenRelative.Y * scale), -PlayerInput.MaxPitch, PlayerInput.MaxPitch);
                break;
            // Remember short presses, so nothing is lost between two ticks.
            case InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true }:
                m_Tapped |= InputButtons.Fire;
                break;
            case InputEventKey { PhysicalKeycode: Key.Space, Pressed: true, Echo: false }:
                m_Tapped |= InputButtons.Jump;
                break;
        }
    }

    public override void _Process(double delta)
    {
        m_Client.Poll();
        if (m_Client.Status == ClientStatus.Connected)
        {
            UpdateGame(delta);
        }

        m_Hud.ShowState(m_Client, m_HostInfo, HasControl && Input.IsPhysicalKeyPressed(Key.Tab));
    }

    private void UpdateGame(double delta)
    {
        if (!m_WorldBuilt)
        {
            m_World.Build(m_Client.Map);
            m_WorldBuilt = true;
        }

        if (m_ShownLife != m_Client.Life)
        {
            m_ShownLife = m_Client.Life;
            m_Yaw = m_Client.SpawnYaw;
            m_Pitch = 0;
        }

        double tickSeconds = m_Client.TickSeconds;
        m_TickTime = Math.Min(m_TickTime + delta, tickSeconds * MaxTicksPerFrame);
        while (m_TickTime >= tickSeconds)
        {
            m_TickTime -= tickSeconds;
            if (m_Client.Tick(ReadButtons(), m_Yaw, m_Pitch) is ShotEvent predicted)
            {
                ShowShot(predicted);
            }
        }

        while (m_Client.TryGetShot(out ShotEvent shot))
        {
            OnShot(shot);
        }

        m_Client.SmoothCorrection((float)delta);
        m_EyeHeight = Mathf.Lerp(
            m_EyeHeight, m_Client.State.Height - PlayerState.EyeBelowTop, 1f - Mathf.Exp(-18f * (float)delta));
        m_Camera.Position = WorldView.ToGodot(m_Client.GetRenderPosition((float)(m_TickTime / tickSeconds))) + new Vector3(0, m_EyeHeight, 0);
        m_Camera.Rotation = new Vector3(m_Pitch, m_Yaw, 0);
        m_World.ShowPlayers(m_Client.GetRemotePlayers(), m_Client.Roster);
    }

    private InputButtons ReadButtons()
    {
        if (InputOverride is not null)
        {
            (InputButtons buttons, m_Yaw, m_Pitch) = InputOverride(m_Client);
            return buttons;
        }

        InputButtons result = m_Tapped;
        m_Tapped = InputButtons.None;
        if (!HasControl)
        {
            return InputButtons.None;
        }

        foreach ((Key key, InputButtons button) in m_Keys)
        {
            // Physical keys: the positions stay the same on every keyboard layout.
            if (Input.IsPhysicalKeyPressed(key))
            {
                result |= button;
            }
        }

        return Input.IsMouseButtonPressed(MouseButton.Left) ? result | InputButtons.Fire : result;
    }

    private void OnShot(in ShotEvent shot)
    {
        ReceivedShots.Add(shot);
        bool own = shot.ShooterId == m_Client.Session.PlayerId;
        if (!own)
        {
            // The own tracer was already shown at the moment of the click.
            ShowShot(shot);
        }
        else if (shot.VictimId != 0)
        {
            m_Hud.ShowHitMarker();
        }

        if (shot.Killed)
        {
            m_Hud.AddMessage(Loca.Text("game.kill", NameOf(shot.ShooterId), NameOf(shot.VictimId)));
        }
    }

    private void ShowShot(in ShotEvent shot)
    {
        // Starts slightly below the eye, otherwise the own tracer would be an invisible point.
        m_World.ShowShot(WorldView.ToGodot(shot.Origin) + new Vector3(0, -0.12f, 0), WorldView.ToGodot(shot.End));
    }

    private string NameOf(ushort playerId) =>
        m_Client.Roster.FirstOrDefault(entry => entry.PlayerId == playerId).Name ?? "?";
}
