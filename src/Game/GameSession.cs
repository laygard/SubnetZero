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
    private const float NormalFov = 62;

    private static readonly (Key Key, InputButtons Button)[] m_Keys =
    [
        (Key.W, InputButtons.Forward),
        (Key.S, InputButtons.Back),
        (Key.A, InputButtons.Left),
        (Key.D, InputButtons.Right),
        (Key.Space, InputButtons.Jump),
        (Key.Ctrl, InputButtons.Crouch),
        (Key.Shift, InputButtons.Walk),
        (Key.R, InputButtons.Reload),
    ];

    private readonly GameClient m_Client;
    private readonly ServerHost? m_Host;
    private readonly UserSettings m_Settings;
    private readonly WorldView m_World = new();
    private readonly Hud m_Hud = new();
    private readonly Camera3D m_Camera = new() { Fov = NormalFov, Near = 0.03f };
    private readonly Node3D m_ViewModel = new();
    private readonly AudioStreamPlayer m_OwnShot = new() { MaxPolyphony = 6, VolumeDb = -6 };
    private readonly AudioStreamPlayer m_Feedback = new() { MaxPolyphony = 4, VolumeDb = -8 };
    private readonly string m_HostInfo = "";
    private InputButtons m_Tapped;
    private double m_TickTime;
    private float m_Yaw;
    private float m_Pitch;
    private float m_EyeHeight;
    private float m_StepOffset;
    private float m_Kick;
    private float m_ReloadPose;
    private Vector2 m_ShownRecoil;
    private byte m_Slot;
    private byte m_PreviousSlot = 2;
    private int m_ShownWeapon = -1;
    private int m_LastHealth;
    private bool m_WasReloading;
    private byte m_ChosenWeapon;
    private double m_ChoiceCheckLeft;
    private uint m_ShownLife;
    private bool m_WorldBuilt;

    public GameSession(GameClient client, ServerHost? host, UserSettings settings)
    {
        m_Client = client;
        m_Host = host;
        m_Settings = settings;
        foreach (string id in new[] { settings.Primary, settings.Secondary })
        {
            if (client.Weapons.All.Any(weapon => weapon.Id == id))
            {
                byte number = client.Weapons.NumberOf(id);
                client.WantedPrimary = client.Weapons[number].Slot == 1 ? number : client.WantedPrimary;
                client.WantedSecondary = client.Weapons[number].Slot == 2 ? number : client.WantedSecondary;
            }
        }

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

    public bool MenuOpen { get; set; }

    /// <summary>False while a full menu is open: the player stands still, but the game goes on.</summary>
    public bool HasControl { get; set; } = true;

    /// <summary>Replaces keyboard and mouse in automatic tests.</summary>
    public Func<GameClient, (InputButtons Buttons, float Yaw, float Pitch, byte Slot)>? InputOverride { get; set; }

    /// <summary>Shows the score table without holding Tab, for automatic tests.</summary>
    public bool ShowScore { get; set; }

    public List<GameEvent> ReceivedHits { get; } = [];

    public override void _Ready()
    {
        AddChild(m_World);
        AddChild(m_Camera);
        m_Camera.AddChild(m_ViewModel);
        AddChild(m_OwnShot);
        AddChild(m_Feedback);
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
                float scale = RadiansPerPixel * m_Settings.MouseSensitivity * m_Camera.Fov / NormalFov;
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
            case InputEventMouseButton { ButtonIndex: MouseButton.WheelUp, Pressed: true }:
                SelectSlot((byte)(ActiveSlot == 1 ? 3 : ActiveSlot - 1));
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.WheelDown, Pressed: true }:
                SelectSlot((byte)(ActiveSlot == 3 ? 1 : ActiveSlot + 1));
                break;
            case InputEventKey { PhysicalKeycode: >= Key.Key1 and <= Key.Key3, Pressed: true, Echo: false } key:
                SelectSlot((byte)(key.PhysicalKeycode - Key.Key0));
                break;
            case InputEventKey { PhysicalKeycode: Key.Q, Pressed: true, Echo: false }:
                SelectSlot(m_PreviousSlot);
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

        m_Hud.ShowState(m_Client, m_HostInfo, ShowScore || (HasControl && Input.IsPhysicalKeyPressed(Key.Tab)), m_Camera.Fov, MenuOpen);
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
            m_Slot = 1;
            m_PreviousSlot = 2;
            m_StepOffset = 0;
            m_LastHealth = m_Client.Health;
        }

        if (m_Client.Health < m_LastHealth)
        {
            m_Hud.ShowPain((m_LastHealth - m_Client.Health) / (float)m_Client.Session.MaxHealth);
            Play(m_Feedback, SoundBank.Hurt);
        }

        m_LastHealth = m_Client.Health;

        double tickSeconds = m_Client.TickSeconds;
        m_TickTime = Math.Min(m_TickTime + delta, tickSeconds * MaxTicksPerFrame);
        while (m_TickTime >= tickSeconds)
        {
            m_TickTime -= tickSeconds;
            PlayerState before = m_Client.State;
            if (m_Client.Tick(ReadButtons(), m_Yaw, m_Pitch, m_Slot) is Shot predicted)
            {
                ShowOwnShot(predicted);
            }

            float climbed = m_Client.State.Position.Y - before.Position.Y;
            if (before.OnGround && m_Client.State.OnGround && Mathf.Abs(climbed) > 0.05f)
            {
                // Stairs: the player moves up in one tick, the eyes follow smoothly.
                m_StepOffset -= climbed;
            }
        }

        while (m_Client.TryGetEvent(out GameEvent item))
        {
            OnEvent(item);
        }

        CheckWeaponChoice(delta);
        m_Client.SmoothCorrection((float)delta);
        UpdateCamera((float)delta, (float)(m_TickTime / tickSeconds));
        UpdateViewModel((float)delta);
        m_World.ShowPlayers(m_Client.GetRemotePlayers(), m_Client, (float)delta);
    }

    /// <summary>Remembers the choice. The server decides whether it still counts for this life.</summary>
    public void ChooseWeapon(byte number)
    {
        Weapon weapon = m_Client.Weapons[number];
        if (weapon.Slot == 1)
        {
            m_Client.WantedPrimary = number;
            m_Settings.Primary = weapon.Id;
        }
        else if (weapon.Slot == 2)
        {
            m_Client.WantedSecondary = number;
            m_Settings.Secondary = weapon.Id;
        }

        SelectSlot((byte)weapon.Slot);
        m_ChosenWeapon = number;
        m_ChoiceCheckLeft = 0.5;
    }

    private void CheckWeaponChoice(double delta)
    {
        if (m_ChoiceCheckLeft <= 0 || (m_ChoiceCheckLeft -= delta) > 0)
        {
            return;
        }

        Weapon weapon = m_Client.Weapons[m_ChosenWeapon];
        byte held = weapon.Slot switch
        {
            1 => m_Client.State.Primary.Weapon,
            2 => m_Client.State.Secondary.Weapon,
            _ => m_ChosenWeapon,
        };
        if (held != m_ChosenWeapon)
        {
            m_Hud.ShowNotice(Loca.Text("game.next_life", Loca.Text(weapon.NameKey)));
        }
    }

    private byte ActiveSlot => m_Client.State.ActiveSlot;

    private void SelectSlot(byte slot)
    {
        if (slot != m_Slot)
        {
            m_PreviousSlot = m_Slot;
            m_Slot = slot;
        }
    }

    private void UpdateCamera(float delta, float alpha)
    {
        PlayerState state = m_Client.State;
        Weapon weapon = m_Client.ActiveWeapon;
        m_EyeHeight = Mathf.Lerp(m_EyeHeight, state.Height - PlayerState.EyeBelowTop, Approach(18, delta));
        m_StepOffset = Mathf.Lerp(m_StepOffset, 0, Approach(14, delta));
        System.Numerics.Vector2 recoil = weapon.RecoilAt(state.RecoilShots);
        // The view climbs with the recoil, so the crosshair always shows where the next bullet goes.
        m_ShownRecoil = m_ShownRecoil.Lerp(new Vector2(recoil.X, recoil.Y), Approach(30, delta));
        m_Camera.Position = WorldView.ToGodot(m_Client.GetRenderPosition(alpha)) + new Vector3(0, m_EyeHeight + m_StepOffset, 0);
        m_Camera.Rotation = new Vector3(Mathf.Clamp(m_Pitch + m_ShownRecoil.Y, -1.56f, 1.56f), m_Yaw + m_ShownRecoil.X, 0);
        m_Camera.Fov = Mathf.Lerp(m_Camera.Fov, state.Zoomed ? weapon.ZoomFov : NormalFov, Approach(25, delta));
    }

    private void UpdateViewModel(float delta)
    {
        PlayerState state = m_Client.State;
        if (m_ShownWeapon != state.Active.Weapon)
        {
            m_ShownWeapon = state.Active.Weapon;
            foreach (Node old in m_ViewModel.GetChildren())
            {
                old.QueueFree();
            }

            m_ViewModel.AddChild(new WeaponModel(m_Client.ActiveWeapon));
            m_ReloadPose = 1;
        }

        bool reloading = state.ReloadTicks > 0;
        if (reloading != m_WasReloading)
        {
            Play(m_Feedback, SoundBank.Reload);
            m_WasReloading = reloading;
        }

        m_Kick = Mathf.Lerp(m_Kick, 0, Approach(16, delta));
        m_ReloadPose = Mathf.Lerp(m_ReloadPose, reloading ? 0.7f : 0, Approach(10, delta));
        m_ViewModel.Visible = m_Client.Alive && !state.Zoomed;
        m_ViewModel.Position = new Vector3(0.17f, -0.17f - (m_ReloadPose * 0.16f), -0.36f + (m_Kick * 0.07f));
        m_ViewModel.Rotation = new Vector3((m_Kick * 0.07f) - (m_ReloadPose * 0.7f), 0.03f, 0);
    }

    private static float Approach(float speed, float delta) => 1f - Mathf.Exp(-speed * delta);

    private InputButtons ReadButtons()
    {
        if (InputOverride is not null)
        {
            (InputButtons buttons, m_Yaw, m_Pitch, m_Slot) = InputOverride(m_Client);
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

        result |= Input.IsMouseButtonPressed(MouseButton.Left) ? InputButtons.Fire : InputButtons.None;
        return Input.IsMouseButtonPressed(MouseButton.Right) ? result | InputButtons.Zoom : result;
    }

    private void OnEvent(in GameEvent item)
    {
        bool own = item.ShooterId == m_Client.Session.PlayerId;
        if (!item.IsHit)
        {
            // The own shot was already shown at the moment of the click.
            if (!own && item.Shot.Weapon < m_Client.Weapons.All.Count)
            {
                Weapon weapon = m_Client.Weapons[item.Shot.Weapon];
                Vector3 muzzle = WorldView.ToGodot(item.Shot.Origin) + new Vector3(0, -0.15f, 0);
                m_World.ShowShot(muzzle, m_Client.TraceForDisplay(item.Shot, item.ShooterId), weapon);
                m_World.PlayAt(muzzle, SoundBank.ShotOf(weapon), SoundBank.DistanceOf(weapon), 0.96f + (GD.Randf() * 0.08f));
            }

            return;
        }

        ReceivedHits.Add(item);
        if (own)
        {
            m_Hud.ShowHitMarker();
            Play(m_Feedback, item.Killed ? SoundBank.Kill : SoundBank.Hit);
        }

        if (item.Killed && item.Shot.Weapon < m_Client.Weapons.All.Count)
        {
            string key = item.Zone == HitZone.Head ? "game.killed_headshot" : "game.killed_with";
            string weapon = Loca.Text(m_Client.Weapons[item.Shot.Weapon].NameKey);
            m_Hud.AddMessage(Loca.Text(key, NameOf(item.ShooterId), weapon, NameOf(item.VictimId)));
        }
    }

    private void ShowOwnShot(in Shot shot)
    {
        Weapon weapon = m_Client.Weapons[shot.Weapon];
        m_Kick = 1;
        Play(m_OwnShot, SoundBank.ShotOf(weapon));
        Vector3 muzzle = m_Camera.ToGlobal(m_Client.State.Zoomed ? new Vector3(0, -0.1f, -0.3f) : new Vector3(0.17f, -0.13f, -0.8f));
        m_World.ShowShot(muzzle, m_Client.TraceForDisplay(shot, m_Client.Session.PlayerId), weapon);
    }

    private static void Play(AudioStreamPlayer player, AudioStream sound)
    {
        player.Stream = sound;
        player.Play();
    }

    private string NameOf(ushort playerId) =>
        m_Client.Roster.FirstOrDefault(entry => entry.PlayerId == playerId).Name ?? "?";
}
