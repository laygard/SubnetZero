using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SubnetZero.Core;
using SubnetZero.ModApi;
using SubnetZero.Net;

namespace SubnetZero.Game;

/// <summary>One running game: connects the keyboard and mouse with the client and the client with the picture.</summary>
public sealed partial class GameSession : Node3D
{
    private const float RadiansPerPixel = 0.0022f;
    private const int MaxTicksPerFrame = 8;
    private float NormalFov => m_Settings.FieldOfView;
    private const float ObjectCameraDistance = 2.6f;
    private const float AnimalCameraTilt = 0.35f;
    private const int OwnShotVoices = 12;
    private const float FarSoundFrom = 35;
    private const float OnlyFarSoundFrom = 75;
    private const float CaseDistance = 22;

    private static readonly string[] m_ExplosionSounds = ["base:assets/sounds/explosion.wav", "base:assets/sounds/explosion_2.wav", "base:assets/sounds/explosion_3.wav"];
    private static readonly string[] m_FlashSounds = ["base:assets/sounds/flash.wav"];

    private static readonly (string Id, InputButtons Button)[] m_Keys =
    [
        (KeyIds.Forward, InputButtons.Forward),
        (KeyIds.Back, InputButtons.Back),
        (KeyIds.Left, InputButtons.Left),
        (KeyIds.Right, InputButtons.Right),
        (KeyIds.Jump, InputButtons.Jump),
        (KeyIds.Crouch, InputButtons.Crouch),
        (KeyIds.Walk, InputButtons.Walk),
        (KeyIds.Fire, InputButtons.Fire),
        (KeyIds.ThrowGrenade, InputButtons.ThrowGrenade),
        (KeyIds.Aim, InputButtons.Zoom),
        (KeyIds.Reload, InputButtons.Reload),
        (KeyIds.Use, InputButtons.Use),
        (KeyIds.FireMode, InputButtons.FireMode),
        (KeyIds.Shield, InputButtons.Shield),
    ];

    private readonly GameClient m_Client;
    private ServerHost? m_Host;
    private ClientMods? m_ClientMods;
    private readonly UserSettings m_Settings;
    private readonly WorldView m_World = new();
    private readonly DecorView m_Decor = new();
    private readonly ShardPile m_Shards = new();

    /// <summary>More hits on loose things in one picture come from a list for somebody who has just joined.</summary>
    private const int MostHitsShown = 6;
    private int m_HitsShown;
    private (System.Numerics.Vector3 Position, float Radius, ulong Time) m_Blast;
    private readonly Hud m_Hud;
    private DisguiseMessage? m_Disguise;
    private Node3D? m_OwnObject;
    private CreatureMotion? m_OwnCreature;
    private float m_AnimalLift;
    private float m_AnimalRoom;
    private float m_AnimalTilt;
    private readonly WaterSounds m_WaterSounds = new();

    /// <summary>Name that the tactical mode gives the time in which a charge ticks.</summary>
    private const string ChargePhase = "planted";
    private readonly Camera3D m_Camera = new() { Fov = 62, Near = 0.03f };
    private readonly ViewModel m_ViewModel = new();
    private readonly LooseParts m_Loose;

    // Another file stops whatever a player still plays. With several of them in turn, the end of the last shots stays audible.
    private readonly AudioStreamPlayer[] m_OwnShots = [.. Enumerable.Range(0, OwnShotVoices).Select(_ => new AudioStreamPlayer { VolumeDb = -6 })];

    // Reloading and the motor of heavy weapons. These sounds are long and end when the weapon does something else.
    private const float HandlingVolume = -4;
    private readonly AudioStreamPlayer m_Handling = new() { VolumeDb = HandlingVolume };
    private static readonly string[] m_HitSounds = ["base:assets/sounds/hit.ogg"];
    private static readonly string[] m_KillSounds = ["base:assets/sounds/kill.ogg"];
    private static readonly string[] m_HurtSounds = ["base:assets/sounds/hurt_1.ogg", "base:assets/sounds/hurt_2.ogg", "base:assets/sounds/hurt_3.ogg"];

    private readonly AudioStreamPlayer m_Feedback = new() { MaxPolyphony = 4, VolumeDb = -8 };

    // Its own player, so that the next hit does not cut off the joke.
    private readonly AudioStreamPlayer m_Headshot = new() { MaxPolyphony = 2, VolumeDb = -8 };

    // Several seconds long, and shots go on meanwhile.
    private readonly AudioStreamPlayer m_Fanfare = new() { VolumeDb = -8 };

    private readonly StreakAnnouncer m_Announcer = new();
    private readonly KillStreaks m_Streaks = new();
    private readonly string m_HostInfo = "";
    private InputButtons m_Tapped;
    private double m_TickTime;
    private float m_Yaw;
    private float m_Pitch;
    private float m_EyeHeight;
    private float m_StepOffset;
    private System.Numerics.Vector2 m_RecoilBefore;
    private float m_Roll;
    private float m_RollShown;
    private float m_Drunk;
    private float m_DrunkTime;
    private Vector2 m_LookBefore;
    private (byte Weapon, FireMode Mode, string? Load) m_ShownMode;
    private byte m_Slot;
    private float m_DeadFor;
    private int m_LastMoney;
    private byte m_PreviousSlot = 2;
    private int m_ShownWeapon = -1;
    private int m_LastHealth;
    private bool m_WasReloading;
    private int m_NextOwnShot;
    private int m_LastSpin;
    private bool m_Spinning;
    private bool m_WasTriggered;
    private byte m_ChosenWeapon;
    private double m_ChoiceCheckLeft;
    private uint m_ShownLife;
    private ModAssets? m_Assets;
    private GameMap? m_ShownMap;
    private Cosmetics m_Look = Cosmetics.Default;
    private ushort m_ActionsHeld;

    // Keys of mods on the mouse wheel, which cannot be held.
    private ushort m_ActionsTapped;

    public GameSession(GameClient client, ServerHost? host, UserSettings settings)
    {
        m_Client = client;
        m_Host = host;
        m_Settings = settings;
        m_Loose = new LooseParts(PlayLoose) { CaseSeconds = settings.CaseSeconds };
        m_ViewModel.MagazineFell += (part, place, center, height) => m_Loose.Drop(part, place, center, height, OwnVelocity + new Vector3(0, -0.6f, 0));
        m_ViewModel.CasesPoured += (kind, count, from, direction) => m_Loose.Pour(kind, count, from, direction + OwnVelocity);
        m_Hud = new Hud(settings);
        m_World.Settings = settings;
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

    /// <summary>The server goes on without this session, for example while its mods change.</summary>
    public ServerHost? ReleaseHost()
    {
        ServerHost? host = m_Host;
        m_Host = null;
        return host;
    }

    /// <summary>Sounds of weapons, steps and hits that cannot be played, for automatic tests of the exported game.</summary>
    /// <summary>See <see cref="WorldView.MissingForRays"/>.</summary>
    public string? MissingForRays() => m_World.MissingForRays();

    /// <summary>Whether light of rays is wanted and not there yet, for tests.</summary>
    public bool WaitsForRays => m_World.WantsRays && !m_World.ShowsRays;

    /// <summary>Only for the pictures of the automatic tour.</summary>
    public void Pierce(Vector3 eye, Vector3 target, float behind) => m_World.Pierce(eye, target, behind);

    public void Demolish(Vector3 eye, Vector3 target) => m_World.Demolish(eye, target);

    /// <summary>Also only for the tour: much blood on a wall and a magazine full of cases in front of it.</summary>
    public void Bleed(Vector3 place, Vector3 direction)
    {
        m_World.Bleed(place, direction);
        m_Loose.Pour(CaseKind.Rifle, 30, place - (direction * 0.6f), -direction);
    }

    /// <summary>Also only for the tour: somebody steps into water.</summary>
    public void Wade(Vector3 place) => m_World.Wade(place);

    public IReadOnlyList<string> FindSilentSounds() => m_Client.Weapons.All.SelectMany(weapon => weapon.Sounds.Values.SelectMany(files => files)).Concat(WorldView.Sounds)
        .Concat([.. m_HitSounds, .. m_KillSounds, .. HeadshotSounds.AllFiles, .. FanfareSounds.AllFiles, .. StreakAnnouncer.AllFiles, .. m_HurtSounds, "base:assets/sounds/fire_start.ogg", "base:assets/sounds/menu.ogg"])
        .Distinct().Where(file => m_Assets!.Sound(file) is not AudioStream sound || sound.GetLength() < 0.05).ToList();

    /// <summary>A menu of a mod wants to be shown.</summary>
    public event Action<MenuMessage>? MenuRequested;

    public bool MenuOpen { get; set; }

    /// <summary>The open menu leaves only a narrow stripe at the top.</summary>
    public bool MenuIsHigh { get; set; }

    /// <summary>For pictures from another camera, in which the weapon and arms of the own view would hang in the air.</summary>
    public bool HidesHands { get; set; }

    /// <summary>Stays as the player left it, also in the next life.</summary>
    private bool m_Torch;

    /// <summary>For automatic tests.</summary>
    public void SwitchTorch(bool on) => m_Torch = on;

    /// <summary>The same, after another camera was used.</summary>
    public void UseOwnEyes() => m_Camera.MakeCurrent();

    /// <summary>A trick with the weapon is going on.</summary>
    public bool IsPlayingWithWeapon => m_ViewModel.IsPlaying;

    /// <summary>False while a full menu is open: the player stands still, but the game goes on.</summary>
    public bool HasControl { get; set; } = true;

    /// <summary>Replaces keyboard and mouse in automatic tests.</summary>
    public Func<GameClient, (InputButtons Buttons, float Yaw, float Pitch, byte Slot)>? InputOverride { get; set; }

    /// <summary>Shows the score table without holding Tab, for automatic tests.</summary>
    public bool ShowScore { get; set; }

    public StreakAnnouncer Announcer => m_Announcer;

    public List<GameEvent> ReceivedHits { get; } = [];

    public override void _Ready()
    {
        AddChild(m_World);
        AddChild(m_Decor);
        m_World.Loose = m_Decor;
        AddChild(m_Shards);
        m_Decor.Ruined += piece => PlayAt(DecorView.SoundOf(piece.Type), piece.Center, DecorView.DistanceOf(piece.Type));
        m_World.VehicleSettled += (fixture, change) => m_Decor.Settle(m_Client.Decor.PanesOf(m_Client.Map, fixture), change);
        m_Decor.Landed += (piece, impact) => m_World.LandThing(piece.Type, WorldView.ToGodot(impact.Place), impact.Speed);
        AddChild(m_Loose);
        AddChild(m_Camera);
        AddChild(m_WaterSounds);
        m_Camera.AddChild(m_ViewModel);
        m_Camera.AddChild(m_OwnShield);
        m_World.ShieldStruck += OnShieldStruck;
        foreach (AudioStreamPlayer player in m_OwnShots)
        {
            AddChild(player);
        }

        AddChild(m_Handling);
        AddChild(m_Feedback);
        AddChild(m_Headshot);
        AddChild(m_Fanfare);
        AddChild(m_Announcer);
        m_Announcer.SoundOf = call => m_Settings.KillStreaks == StreakAnnouncer.Voice ? m_Assets?.Sound(StreakAnnouncer.FileOf(call)) : null;
        m_Announcer.Called += m_Hud.ShowStreak;
        m_Hud.Evening.Revealed += PlayAward;
        var layer = new CanvasLayer();
        AddChild(layer);
        layer.AddChild(m_Hud);
        m_Hud.Visible = false;
    }

    public override void _ExitTree()
    {
        StopLoading();
        m_Assets?.Dispose();
        m_ClientMods?.Dispose();
        m_Client.Dispose();
        m_Host?.Dispose();
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        // With a visible mouse the buttons belong to a menu.
        if (IsLoading || !HasControl || (@event is InputEventMouseButton && Input.MouseMode != Input.MouseModeEnum.Captured) || HandleKillCamInput(@event) || HandleGhostInput(@event))
        {
            return;
        }

        if (@event is InputEventMouseMotion motion)
        {
            if (Input.MouseMode == Input.MouseModeEnum.Captured)
            {
                float scale = RadiansPerPixel * m_Settings.MouseSensitivity * (m_Client.State.Zoomed ? m_Client.ActiveWeapon.ZoomFov : m_Camera.Fov) / NormalFov;
                m_Yaw = Mathf.Wrap(m_Yaw - (motion.ScreenRelative.X * scale), -Mathf.Pi, Mathf.Pi);
                m_Pitch = Mathf.Clamp(m_Pitch - (motion.ScreenRelative.Y * scale), -PlayerInput.MaxPitch, PlayerInput.MaxPitch);
            }

            return;
        }

        if (KeyInput.NameOf(@event) is not string pressed)
        {
            return;
        }

        bool wheel = KeyBindings.IsWheel(pressed);
        foreach (GameKey key in KeyBindings.All.Where(key => KeyBindings.IsSame(KeyInput.Of(key.Id), pressed)))
        {
            UseKey(key.Id, wheel);
        }

        for (int i = 0; wheel && i < m_Client.Actions.Count; i++)
        {
            m_ActionsTapped |= (ushort)(KeyBindings.IsSame(KeyInput.Of(m_Client.Actions[i]), pressed) ? 1 << i : 0);
        }
    }

    /// <summary>What happens at the moment a key goes down. Everything that is held is read in <see cref="ReadButtons"/>.</summary>
    private void UseKey(string id, bool wheel)
    {
        switch (id)
        {
            case KeyIds.Inspect:
                m_ViewModel.Play();
                break;
            case KeyIds.PreviousWeapon:
                SelectNextSlot(-1);
                break;
            case KeyIds.NextWeapon:
                SelectNextSlot(1);
                break;
            case KeyIds.Primary or KeyIds.Secondary or KeyIds.Melee:
                SelectSlot((byte)(Array.IndexOf(KeyIds.Slots, id) + 1));
                break;
            case KeyIds.Grenades:
                SelectGrenade();
                break;
            case KeyIds.Torch:
                m_Torch = !m_Torch;
                Play(m_Feedback, m_Assets!.SoundOf(m_Client.ActiveWeapon, "dry") ?? SoundBank.Reload);
                break;
            case KeyIds.Drop:
                m_Client.DropWeapon();
                break;
            case KeyIds.LastWeapon:
                SelectSlot(m_PreviousSlot);
                break;
            // Remember short presses, so nothing is lost between two ticks. The wheel only knows short ones.
            case KeyIds.ThrowGrenade when WeaponHandling.GrenadeToThrow(m_Client.State) == 0:
                m_Hud.ShowNotice(Loca.Text("game.no_grenade"));
                break;
            case KeyIds.ThrowGrenade or KeyIds.Fire or KeyIds.Jump or KeyIds.FireMode or KeyIds.Shield:
            case not null when wheel:
                m_Tapped |= m_Keys.FirstOrDefault(entry => entry.Id == id).Button;
                break;
        }
    }

    public override void _Process(double delta)
    {
        m_Client.Poll();
        if (UpdateLoading(delta))
        {
            return;
        }

        if (m_Client.Status == ClientStatus.Connected)
        {
            UpdateGame(delta);
        }

        m_Hud.ShowState(m_Client, m_HostInfo, ShowScore || (HasControl && KeyInput.IsHeld(KeyIds.Score)), CurrentView(), MenuOpen, MenuOpen && !HasControl, MenuOpen && MenuIsHigh, DescribeGhost(), DescribeKillCam());
    }

    /// <summary>Tells everybody which character and skins this player has chosen.</summary>
    public void UpdateLook()
    {
        IReadOnlyList<CharacterInfo> characters = m_Client.Content.Characters;
        IReadOnlyList<SkinInfo> skins = m_Client.Content.Skins;
        int character = Math.Max(0, characters.ToList().FindIndex(entry => entry.Id == m_Settings.Character));
        var wish = new Cosmetics((byte)character, Enumerable.Range(0, Math.Min(skins.Count, byte.MaxValue))
            .Where(i => m_Settings.Skins.GetValueOrDefault(skins[i].Target) == skins[i].Id).Take(Cosmetics.MaxSkins).Select(i => (byte)i).ToList());
        m_Client.SendCosmetics(wish);
    }

    /// <summary>A weapon as this player would hold it, for the menus.</summary>
    public Node3D? CreateWeaponModel(Weapon weapon)
    {
        Node3D? model = m_Assets?.CreateModel(weapon.Model);
        if (model is not null)
        {
            m_Assets!.ApplySkin(model, PlayerFigure.SkinFor(m_Client.Content, m_Look, weapon.Id));
        }

        return model;
    }

    /// <summary>For the automatic tour, without a change of the settings.</summary>
    public void SetQuality(int quality) => m_World.SetGraphics(m_Settings.Graphics with { Quality = quality });

    /// <summary>For measuring, without a change of the settings.</summary>
    public void SetGraphics(GraphicsChoice graphics) => m_World.SetGraphics(graphics);

    public void ApplySettings()
    {
        m_World.SetGraphics(m_Settings.Graphics);
        m_Hud.ApplySettings();
        m_Loose.CaseSeconds = m_Settings.CaseSeconds;
        if (m_Assets is not null)
        {
            SendKillCamWish();
        }
    }

    private void ShowMessages()
    {
        m_HitsShown = 0;
        while (m_Client.TryGetMessage(out ServerMessage? message))
        {
            switch (message)
            {
                case HudMessage hud:
                    m_Hud.SetModLine(hud.Key, Loca.Message(hud.Text));
                    break;
                case NoticeMessage notice:
                    m_Hud.ShowNotice(Loca.Message(notice.Text));
                    break;
                case ChatMessage chat:
                    m_Hud.AddMessage(Loca.Message(chat.Text));
                    break;
                case BannerMessage banner:
                    m_Hud.ShowBanner(Loca.Message(banner.Text), banner.Seconds);
                    break;
                case FlashMessage flash:
                    m_Hud.ShowFlash(flash.Seconds);
                    break;
                case CoverMessage cover:
                    m_Hud.ShowCover(Color.FromString(cover.Color, Colors.Black), cover.Seconds);
                    break;
                case SmokeMessage smoke:
                    m_World.ShowSmoke(WorldView.ToGodot(smoke.Position), smoke.Radius, smoke.Seconds);
                    PlayAt("base:assets/sounds/smoke.wav", smoke.Position, 30);
                    break;
                case FireMessage fire:
                    m_World.ShowFire(WorldView.ToGodot(fire.Position), fire.Radius, fire.Seconds, m_Assets!.Sound("base:assets/sounds/fire.wav"));
                    if (fire.Seconds > 0)
                    {
                        PlayAt("base:assets/sounds/fire_start.ogg", fire.Position, 35);
                    }

                    break;
                case DecoyMessage decoy when decoy.Weapon < m_Client.Weapons.All.Count:
                    PlayShotAt(WorldView.ToGodot(decoy.Position), m_Client.Weapons[decoy.Weapon]);
                    break;
                case ExplosionMessage explosion:
                    if (m_KillCam is null)
                    {
                        ShowExplosion(explosion.Position, explosion.Radius);
                    }

                    break;
                case DecorBrokenMessage broken when broken.Index < m_Client.Decor.Count:
                    DecorPiece piece = m_Client.Decor[broken.Index];
                    if (piece.Type.Outside is not null)
                    {
                        m_World.BreakCarWindow(piece, WorldView.ToGodot(broken.Direction));
                        break;
                    }

                    bool parts = m_Shards.Break(piece, WorldView.ToGodot(broken.Direction), BlastAt(piece.Center), m_Client.Map, m_Assets!);
                    m_World.Litter(piece, parts);
                    if (m_Decor.Burst(piece, WorldView.ToGodot(broken.Direction), parts))
                    {
                        PlayAt(DecorView.SoundOf(piece.Type), piece.Center, DecorView.DistanceOf(piece.Type));
                    }

                    break;
                case DecorHurtMessage hurt when hurt.Index < m_Client.Decor.Count:
                    if (hurt.Hit is DecorHit hit && hit.Kind != DecorHitKind.Blast && m_HitsShown++ < MostHitsShown)
                    {
                        DecorPiece damaged = m_Client.Decor[hurt.Index];
                        m_World.HitThing(damaged.Type.Kind, WorldView.ToGodot(damaged.ToMap(hit.At)), WorldView.ToGodot(damaged.WayToMap(hit.Way)));
                    }

                    break;
                case BreachMessage breach:
                    m_World.BreakWall(m_Client.Map, breach.Index, breach.Stage == (byte)BreachStage.Open, WorldView.ToGodot(breach.Direction));
                    break;
                case PaneMessage pane:
                    m_World.HitGlass(pane.Index, pane.Stage, pane.Place, WorldView.ToGodot(pane.Direction));
                    break;
                case FieldClearedMessage:
                    m_World.ClearField();
                    m_Shards.Clear();
                    break;
                case EveningMessage evening:
                    m_EveningTable = evening;
                    break;
                case EveningAwardsMessage awards:
                    OnEvening(awards);
                    break;
                case MenuMessage menu:
                    MenuRequested?.Invoke(menu);
                    break;
                case SoundMessage sound when FanfareSounds.IsFanfare(sound.File):
                    if (m_Assets!.AnyOf(FanfareSounds.FilesOf(m_Settings.FanfareSound)) is AudioStream fanfare)
                    {
                        Play(m_Fanfare, fanfare);
                    }

                    break;
                case SoundMessage sound when m_Assets!.Sound(sound.File) is AudioStream stream:
                    Play(m_Feedback, stream);
                    break;
                case SoundAtMessage sound when m_Assets!.Sound(sound.File) is AudioStream stream:
                    m_World.PlayAt(WorldView.ToGodot(sound.Position), stream, sound.Distance);
                    break;
                case LineMessage line:
                    m_World.ShowLine(WorldView.ToGodot(line.From), WorldView.ToGodot(line.To), Color.FromString(line.Color, Colors.White), line.Seconds);
                    break;
            }
        }
    }

    /// <summary>How strong the explosion was there that a moment ago has reached this place, from 0 to 1.</summary>
    private float BlastAt(System.Numerics.Vector3 place) => m_Blast.Radius <= 0 || Time.GetTicksMsec() - m_Blast.Time > 200 ? 0
        : Math.Clamp(1.15f - (System.Numerics.Vector3.Distance(place, m_Blast.Position) / m_Blast.Radius), 0, 1);

    private void ShowExplosion(System.Numerics.Vector3 position, float radius)
    {
        m_World.ShowExplosion(WorldView.ToGodot(position), radius);
        m_Blast = (position, radius, Time.GetTicksMsec());
        if (m_Assets!.AnyOf(radius > 0 ? m_ExplosionSounds : m_FlashSounds) is AudioStream bang)
        {
            m_World.PlayAt(WorldView.ToGodot(position), bang, 120);
        }
    }

    private void PlayAt(string file, System.Numerics.Vector3 position, float distance)
    {
        if (m_Assets!.Sound(file) is AudioStream stream)
        {
            m_World.PlayAt(WorldView.ToGodot(position), stream, distance);
        }
    }

    private ushort ReadActions()
    {
        if (!HasControl || InputOverride is not null)
        {
            return InputOverride is null ? (ushort)0 : m_ActionsHeld;
        }

        int held = 0;
        for (int i = 0; i < m_Client.Actions.Count; i++)
        {
            held |= KeyInput.IsPressed(KeyInput.Of(m_Client.Actions[i])) ? 1 << i : 0;
        }

        return (ushort)(held | m_ActionsTapped);
    }

    /// <summary>Presses keys of mod actions in automatic tests.</summary>
    public void HoldAction(string id, bool held)
    {
        int index = m_Client.Actions.ToList().FindIndex(action => action.Id == id);
        if (index >= 0)
        {
            m_ActionsHeld = (ushort)(held ? m_ActionsHeld | (1 << index) : m_ActionsHeld & ~(1 << index));
        }
    }

    private void UpdateGame(double delta)
    {
        m_World.SetNight(m_Client.IsNight, m_Client.IsDark);
        m_World.SetWeather(m_Client.Weather);
        m_World.WorldSeconds = m_Client.WorldSeconds;
        m_World.FeelsBlasts = !Mode.Still;
        if (m_ShownLife != m_Client.Life)
        {
            m_ShownLife = m_Client.Life;
            m_Yaw = m_Client.SpawnYaw;
            m_Pitch = 0;
            m_Slot = 0;
            m_PreviousSlot = 2;
            m_DeadFor = 0;
            m_StepOffset = 0;
            m_LastHealth = m_Client.Health;
            m_Hud.ForgetDamage();
            EndGhost();
        }

        if (m_Client.Health < m_LastHealth)
        {
            float whole = Math.Max(1, m_Client.Session.MaxHealth);
            m_Hud.ShowPain((m_LastHealth - m_Client.Health) / whole, m_Client.Health / whole);
            PlayFeedback(m_HurtSounds);
        }

        m_LastHealth = m_Client.Health;

        ShowMessages();
        m_World.ShowWalls(m_Client.Map);
        m_World.ShowGlass(m_Client.Panes);
        m_ClientMods?.Update(delta);
        m_Client.HeldActions = ReadActions();
        double tickSeconds = m_Client.TickSeconds;
        m_TickTime = Math.Min(m_TickTime + delta, tickSeconds * MaxTicksPerFrame);
        while (m_TickTime >= tickSeconds)
        {
            m_TickTime -= tickSeconds;
            PlayerState before = m_Client.State;
            m_RecoilBefore = before.RecoilOffset;
            m_ActionsTapped = 0;
            InputButtons buttons = ReadButtons();
            CheckEmpty(before, buttons);
            if (m_Client.Tick(buttons, m_Yaw, m_Pitch, m_Slot) is Shot predicted)
            {
                ShowOwnShot(predicted);
            }

            // Only a wish. Once it is fulfilled, the server may change the weapon without being overruled.
            m_Slot = m_Client.State.ActiveSlot == m_Slot || m_Client.State.SlotAt(m_Slot).IsEmpty ? (byte)0 : m_Slot;

            if (before.Crouching != m_Client.State.Crouching && !before.OnGround && !m_Client.State.OnGround)
            {
                // Only the legs move, the eyes stay where they are.
                m_EyeHeight = m_Client.State.Height - PlayerState.EyeBelowTop + m_Client.State.EyeLift;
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

        if (m_Client.Match.Phase != MatchPhase.Running)
        {
            m_Streaks.Reset();
            m_Announcer.Clear();
        }

        CheckWeaponChoice(delta);
        m_Client.SmoothCorrection((float)delta);
        UpdateCamera((float)delta, (float)(m_TickTime / tickSeconds));
        ShowWater((float)delta);
        m_DeadFor = m_Client.Alive ? 0 : m_DeadFor + (float)delta;
        if (UpdateKillCam((float)delta))
        {
            ShowDecor();
            return;
        }

        UpdateViewModel((float)delta, (float)(m_TickTime / tickSeconds));
        IReadOnlyList<PlayerSnapshot> players = m_Client.GetRemotePlayers();
        ushort watched = UpdateGhost(players, (float)delta);
        m_Hud.ShowSmoke(m_World.SmokeAt(m_Camera.Position), m_World.SmokeColor);
        if (m_Client.Own.Money < m_LastMoney && m_Client.Own.ShopOpen && m_Assets!.Sound("base:assets/sounds/buy.wav") is AudioStream bought)
        {
            Play(m_Feedback, bought);
        }

        m_LastMoney = m_Client.Own.Money;
        m_World.ShowPlayers(players, m_Client, (float)delta, hidden: watched);
        ShowOwnBody((float)delta, (float)(m_TickTime / tickSeconds));
        bool torch = m_Client.Alive ? m_Torch && m_Disguise is null : players.Any(player => player.PlayerId == watched && player.Torch);
        m_World.ShowTorches(m_Camera, torch, players, (float)delta);
        m_World.ShowEntities(m_Client.Entities, m_Client, (float)delta);
        m_World.ShowMarkers(m_Client.OtherMarkers, (float)delta);
        ShowDecor();
    }

    private void ShowDecor()
    {
        m_Client.FloatDecor();
        m_World.ShowThings(m_Client.Things, m_Client.DecorSeconds);
        m_Decor.ShowField(m_Client.Decor, m_Assets!);
        m_Decor.ShowChanges(m_Client.DecorSeconds);
        m_Shards.Stays = m_Settings.DebrisStays;
    }

    private void ShowWater(float delta)
    {
        PlayerState state = m_Client.State;
        m_World.ShowFlood(state.WaterLevel, m_Client.Water, (GetViewport().GetCamera3D() ?? m_Camera).GlobalPosition, delta);
        bool alert = m_Client.Alarm && m_Client.Map.Light.RedAlert;
        m_World.ShowAlert(alert && !m_Client.IsDark, delta, m_Client.AlarmAlways);
        m_WaterSounds.SoundAlert(m_Assets!, alert, m_Client.AlarmAlways);
        m_WaterSounds.Update(m_Assets!, state, m_Client.Alive, m_World.IsUnderWater, m_Client.Own.Air, m_Client.Water, delta);
    }

    /// <summary>Takes a weapon into the hands, if the player has it.</summary>
    public bool Hold(string id)
    {
        for (byte slot = 1; slot <= WeaponHandling.LastSlot; slot++)
        {
            WeaponSlot content = m_Client.State.SlotAt(slot);
            if (!content.IsEmpty && m_Client.Weapons[content.Weapon].Id == id)
            {
                SelectSlot(slot);
                return true;
            }
        }

        return false;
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
        else if (weapon.Slot == 3)
        {
            m_Client.WantedMelee = number;
            m_Settings.Melee = weapon.Id;
        }

        SelectSlot(weapon.Shield is null ? (byte)weapon.Slot : (byte)2);
        m_ChosenWeapon = number;
        m_ChoiceCheckLeft = 0.5;
    }

    /// <summary>Numbers of the wanted grenades. Kinds from mods that are not active here are left out.</summary>
    public IEnumerable<byte> WishedGrenades() =>
        m_Settings.Grenades.Where(id => m_Client.Weapons.All.Any(weapon => weapon.Id == id && weapon.IsGrenade)).Select(m_Client.Weapons.NumberOf);

    /// <summary>One more of a kind at the start of a life, instead of the one chosen first.</summary>
    public void WishGrenade(Weapon weapon)
    {
        GrenadeSet.Wish(m_Settings.Grenades, weapon.Id, weapon.Magazine);
        m_Client.WishGrenades([.. WishedGrenades()]);
        m_ChosenWeapon = m_Client.Weapons.NumberOf(weapon.Id);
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
            3 => m_Client.State.Melee.Weapon,
            _ => Enumerable.Range(WeaponHandling.FirstGrenadeSlot, WeaponHandling.LastSlot - WeaponHandling.FirstGrenadeSlot + 1).Any(slot => m_Client.State.SlotAt(slot).Weapon == m_ChosenWeapon) ? m_ChosenWeapon : WeaponSlot.NoWeapon,
        };
        if (held != m_ChosenWeapon)
        {
            m_Hud.ShowNotice(Loca.Text("game.next_life", Loca.Text(weapon.NameKey)));
        }
    }

    private byte ActiveSlot => m_Client.State.ActiveSlot;

    private void SelectSlot(byte slot)
    {
        if (slot != ActiveSlot && !m_Client.State.SlotAt(slot).IsEmpty && !WeaponHandling.CanHold(m_Client.State, m_Client.Weapons, slot))
        {
            m_Hud.ShowNotice(Loca.Text("game.shield_one_hand"));
        }
        else if (slot != ActiveSlot && !m_Client.State.SlotAt(slot).IsEmpty)
        {
            m_PreviousSlot = ActiveSlot;
            m_Slot = slot;
        }
    }

    private void SelectNextSlot(int step)
    {
        int slot = m_Slot != 0 ? m_Slot : ActiveSlot;
        do
        {
            slot = Mathf.PosMod(slot - 1 + step, WeaponHandling.LastSlot) + 1;
        }
        while (!WeaponHandling.CanHold(m_Client.State, m_Client.Weapons, slot));
        SelectSlot((byte)slot);
    }

    /// <summary>First the one chosen last, then the same key goes through all grenades that are carried.</summary>
    private void SelectGrenade()
    {
        if (ActiveSlot < WeaponHandling.FirstGrenadeSlot)
        {
            SelectSlot((byte)Math.Max(1, WeaponHandling.GrenadeToThrow(m_Client.State)));
            return;
        }

        int count = WeaponHandling.LastSlot - WeaponHandling.FirstGrenadeSlot + 1;
        int start = ActiveSlot >= WeaponHandling.FirstGrenadeSlot ? ActiveSlot - WeaponHandling.FirstGrenadeSlot : -1;
        for (int i = 1; i <= count; i++)
        {
            int slot = WeaponHandling.FirstGrenadeSlot + ((start + i + count) % count);
            if (!m_Client.State.SlotAt(slot).IsEmpty)
            {
                SelectSlot((byte)slot);
                return;
            }
        }
    }

    private GameModeInfo Mode => m_Client.Mode;

    private void UpdateCamera(float delta, float alpha)
    {
        PlayerState state = m_Client.State;
        Weapon weapon = m_Client.ActiveWeapon;
        m_EyeHeight = Mathf.Lerp(m_EyeHeight, state.Height - PlayerState.EyeBelowTop + state.EyeLift, Approach(18, delta));
        m_StepOffset = Mathf.Lerp(m_StepOffset, 0, Approach(14, delta));
        // The view climbs with the recoil, so the crosshair always shows where the next bullet goes. All of the movement comes from the rules.
        var recoil = System.Numerics.Vector2.Lerp(m_RecoilBefore, state.RecoilOffset, alpha);
        // Leaning to the side does not move the crosshair, so this may be only for the eye.
        m_Roll = Mathf.Lerp(m_Roll, 0, Approach(9, delta));
        m_RollShown = Mathf.Lerp(m_RollShown, m_Roll, Approach(40, delta));
        m_Camera.Position = WorldView.ToGodot(m_Client.GetRenderPosition(alpha)) + new Vector3(0, m_EyeHeight + m_StepOffset, 0);
        m_Camera.Rotation = new Vector3(Mathf.Clamp(m_Pitch + recoil.Y, -1.56f, 1.56f), m_Yaw + recoil.X, m_RollShown);
        // A scope begins with a slight approach while it comes to the eye.
        float aimFov = weapon.CanAim ? weapon.AimFov : NormalFov * 0.88f;
        float fov = state.Zoomed && !m_ViewModel.ShowsGlass ? weapon.ZoomFov : Mathf.Lerp(NormalFov, aimFov, Mathf.SmoothStep(0, 1, state.AimShare));
        // Everything turns around the crosshair, so aiming stays honest.
        m_Drunk = Mathf.MoveToward(m_Drunk, m_Client.Effects.Any(running => running.Effect.View == "drunk") ? 1 : 0, delta * 1.5f);
        if (m_Drunk > 0)
        {
            m_DrunkTime += delta;
            m_Camera.Rotation += new Vector3(0, 0, m_Drunk * ((Mathf.Sin(m_DrunkTime * 1.7f) * 0.3f) + (Mathf.Sin(m_DrunkTime * 2.9f) * 0.1f)));
            fov *= 1 + (m_Drunk * 0.16f * Mathf.Sin(m_DrunkTime * 2.3f));
        }

        m_Camera.Fov = Mathf.Lerp(m_Camera.Fov, fov, Approach(28, delta));
        ShowOwnDisguise(WorldView.ToGodot(m_Client.GetRenderPosition(alpha)), delta);
    }

    /// <summary>The same as everybody else sees, for the shadow and the legs.</summary>
    private void ShowOwnBody(float delta, float alpha, bool hidden = false)
    {
        PlayerState state = m_Client.State;
        var self = new PlayerSnapshot(
            m_Client.Session.PlayerId, m_Client.GetRenderPosition(alpha), m_Yaw, m_Pitch, state.Crouching, m_Client.Alive, m_Client.Team, m_Client.Protected, state.Active.Weapon)
        {
            Shield = ShieldLook.Of(state, m_Client.Weapons),
        };
        m_World.ShowSelf(self, m_Client, m_Disguise is null && !hidden, delta);
    }

    /// <summary>Whoever looks like an object sees it from behind instead of the own hands.</summary>
    private void ShowOwnDisguise(Vector3 feet, float delta)
    {
        DisguiseMessage? disguise = m_Client.Alive ? m_Client.GetDisguise(m_Client.Session.PlayerId) : null;
        if (disguise != m_Disguise)
        {
            m_Disguise = disguise;
            m_OwnObject?.QueueFree();
            m_OwnObject = disguise is null ? null : m_Assets!.CreateModel(disguise.Model);
            m_OwnCreature = null;
            m_AnimalLift = 0;
            m_AnimalRoom = float.PositiveInfinity;
            m_AnimalTilt = 0;
            if (m_OwnObject is not null)
            {
                m_OwnObject.Scale = Vector3.One * disguise!.Scale;
                m_OwnObject.Position = feet;
                m_OwnObject.Rotation = new Vector3(0, m_Yaw, 0);
                AddChild(m_OwnObject);
                m_OwnCreature = CreatureMotion.Find(m_OwnObject);
            }
        }

        if (disguise is null)
        {
            return;
        }

        if (m_OwnObject is not null)
        {
            m_OwnObject.Position = feet + new Vector3(0, m_OwnCreature is null ? 0 : disguise.Size.Y / 2, 0);
            if (m_OwnCreature is null)
            {
                m_OwnObject.Rotation = new Vector3(0, m_Yaw, 0);
            }
            else
            {
                m_OwnCreature.Update(delta);
            }
        }

        // From above the head, but not from above the ceiling. Something large needs more distance.
        float knee = Mathf.Min(1, disguise.Size.Y), above = disguise.Size.Y + 0.35f - knee;
        above = Mathf.Min(above, (m_Client.Map.FirstHit(new System.Numerics.Vector3(feet.X, feet.Y + knee, feet.Z), System.Numerics.Vector3.UnitY, above + 0.2f)?.Distance ?? above + 0.2f) - 0.2f);
        Vector3 middle = feet + new Vector3(0, knee + Mathf.Max(0, above), 0);
        float distance = Mathf.Max(ObjectCameraDistance, disguise.Size.Y * 1.9f);
        if (m_OwnCreature is not null)
        {
            // Looks down on the back of an animal instead of at its tail. It cannot aim, so nothing has to be in the middle.
            m_Camera.Rotation = m_Camera.Rotation with { X = Mathf.Max(m_Camera.Rotation.X - AnimalCameraTilt, -1.5f) };
            distance = Mathf.Max(ObjectCameraDistance, disguise.Size.Y * 2.6f);
        }

        Vector3 back = m_Camera.Basis.Z;
        (float Distance, System.Numerics.Vector3 Normal)? hit = m_Client.Map.FirstHit(
            new System.Numerics.Vector3(middle.X, middle.Y, middle.Z), new System.Numerics.Vector3(back.X, back.Y, back.Z), distance + 0.2f);
        float room = Mathf.Max(0.1f, (hit?.Distance ?? distance + 0.2f) - 0.2f);
        m_Camera.Position = middle + (back * room);
        if (m_OwnCreature is not null)
        {
            RiseAtWall(middle, feet + new Vector3(0, disguise.Size.Y / 2, 0), back, distance, room, hit?.Normal, delta);
        }
    }

    /// <summary>
    /// A wall in the back of an animal takes away the distance, so the camera also goes up and looks down on it.
    /// The ground does not count, then somebody looks up.
    /// </summary>
    private void RiseAtWall(Vector3 middle, Vector3 body, Vector3 back, float distance, float room, System.Numerics.Vector3? normal, float delta)
    {
        // A low wall lets the camera pass above it, but hides the animal.
        float open = room;
        Vector3 way = middle + (back * room) - body;
        if (m_Client.Map.FirstHit(
            new System.Numerics.Vector3(body.X, body.Y, body.Z), System.Numerics.Vector3.Normalize(new System.Numerics.Vector3(way.X, way.Y, way.Z)), way.Length()) is { } low)
        {
            room = Mathf.Max(0.1f, (room * low.Distance / way.Length()) - 0.2f);
            normal = low.Normal;
        }

        float missing = normal is { } wall && MathF.Abs(wall.Y) < 0.5f ? distance - room : 0;
        m_AnimalLift = Mathf.Lerp(m_AnimalLift, missing * 0.35f, Approach(9, delta));

        // Glides where a wall ends or a low one begins. Only what is really in the way moves the camera at once.
        m_AnimalRoom = float.IsFinite(m_AnimalRoom) ? Mathf.Min(open, Mathf.Lerp(m_AnimalRoom, room, Approach(9, delta))) : room;
        Vector3 from = middle + (back * m_AnimalRoom);
        float free = m_Client.Map.FirstHit(new System.Numerics.Vector3(from.X, from.Y, from.Z), System.Numerics.Vector3.UnitY, m_AnimalLift + 0.2f)?.Distance ?? m_AnimalLift + 0.2f;
        float lift = Mathf.Max(0, free - 0.2f);
        m_Camera.Position = from + new Vector3(0, lift, 0);

        // Down just far enough that the animal stays in the lower part of the picture.
        Vector3 view = body - m_Camera.Position;
        float pitch = Mathf.Atan2(view.Y, new Vector2(view.X, view.Z).Length()) + 0.42f;
        float usual = m_Camera.Rotation.X;
        float tilt = Mathf.Min(0, pitch - usual) * Mathf.Min(1, m_AnimalLift / 0.2f);
        m_AnimalTilt = Mathf.Min(tilt, Mathf.Lerp(m_AnimalTilt, tilt, Approach(12, delta)));
        m_Camera.Rotation = m_Camera.Rotation with { X = Mathf.Clamp(usual + m_AnimalTilt, -1.5f, 1.5f) };
    }

    private void UpdateViewModel(float delta, float alpha)
    {
        PlayerState state = m_Client.State;
        // The server decides, because the figure can depend on the side and the mode.
        Cosmetics look = m_Client.GetCosmetics(m_Client.Session.PlayerId);
        if (m_Look != look)
        {
            m_Look = look;
            m_ShownWeapon = -1;
        }

        if (m_ShownWeapon != state.Active.Weapon && !state.Active.IsEmpty)
        {
            m_ShownWeapon = state.Active.Weapon;
            m_Handling.Stop();
            m_Spinning = false;
            m_LastSpin = 0;
            Weapon weapon = m_Client.ActiveWeapon;
            m_ViewModel.Equip(m_Assets!, weapon, PlayerFigure.SkinFor(m_Client.Content, m_Look, weapon.Id), CreateArms(m_Look, m_Client.Session.PlayerId, m_Client.Team, out string? armsModel), armsModel, sharp: m_Settings.Quality >= 1);
            m_World.PrepareViewModel(m_ViewModel);
        }

        bool reloading = state.ReloadTicks > 0;
        if (reloading != m_WasReloading)
        {
            m_WasReloading = reloading;
            if (m_Assets!.SoundOf(m_Client.ActiveWeapon, "reload") is not AudioStream steps)
            {
                Play(m_Feedback, SoundBank.Reload);
            }
            else if (reloading)
            {
                Play(m_Handling, steps);
                // The steps of the hands and the sounds take longer together.
                m_Handling.PitchScale = m_Client.ActiveWeapon.ReloadSeconds * m_Client.Session.TickRate / Math.Max((ushort)1, state.ReloadTicks);
            }
        }

        PlayMotor(state);
        PlayFireMode(state);
        var turned = new Vector2(Mathf.Wrap(m_Yaw - m_LookBefore.X, -Mathf.Pi, Mathf.Pi), m_Pitch - m_LookBefore.Y);
        m_LookBefore = new Vector2(m_Yaw, m_Pitch);
        m_Handling.VolumeDb = reloading && m_ViewModel.HandsSkipStep ? -80 : HandlingVolume;
        if (reloading && m_ViewModel.HandsAreQuiet && m_Handling.Playing)
        {
            // A round is still in the chamber, so nobody pulls a handle.
            m_Handling.Stop();
        }

        bool hidden = !m_Client.Alive || m_Disguise is not null || HidesHands;
        m_ViewModel.HasRealScopes = m_Settings.Graphics[GraphicsParts.Scopes] > 0;
        ShowOwnShield(state, hidden, delta);
        m_ViewModel.Update(new ViewFrame(state, m_Client.ActiveWeapon, m_Client.Session.TickRate, alpha, turned, hidden, m_Client.Session.Movement), delta);
        m_World.ShowBarrel(m_ViewModel.Muzzle, m_ViewModel.Heat, delta);
        m_World.ShowAim(m_ViewModel.Aimed, m_ViewModel.SightDistance);
        m_World.ShowSight(m_Camera, m_ViewModel.Glass);
    }

    private Node3D? CreateArms(Cosmetics look, ushort playerId, byte team, out string? model)
    {
        IReadOnlyList<CharacterInfo> characters = m_Client.Content.Characters;
        CharacterInfo? character = look.Character < characters.Count ? characters[look.Character] : null;
        CharacterLook? person = character?.LookOf(playerId);
        model = person?.Gloves ?? person?.Arms;
        if (m_Assets!.CreateModel(person?.Arms, OwnArms.Prepare) is not Node3D arms)
        {
            return null;
        }

        m_Assets.ApplySkin(arms, PlayerFigure.SkinFor(m_Client.Content, look, character!.Id));
        foreach (StandardMaterial3D material in ModAssets.OwnMaterials(arms, character.TeamMaterials))
        {
            material.AlbedoColor = team != 0 ? WorldView.TeamColor(team).Darkened(0.35f) : new Color(0.42f, 0.44f, 0.4f);
        }

        m_Assets.DressFigure(arms, character.TeamMaterials, stands: false);

        return arms;
    }

    private static float Approach(float speed, float delta) => 1f - Mathf.Exp(-speed * delta);

    /// <summary>Also while a menu is open the torch stays as it is.</summary>
    private InputButtons ReadButtons() => ReadHeldButtons() | (m_Torch ? InputButtons.Torch : InputButtons.None);

    private InputButtons ReadHeldButtons()
    {
        if (InputOverride is not null)
        {
            (InputButtons buttons, m_Yaw, m_Pitch, m_Slot) = InputOverride(m_Client);
            return m_KillCam is null ? buttons : InputButtons.None;
        }

        InputButtons result = m_Tapped;
        m_Tapped = InputButtons.None;
        bool mouse = MouseBelongsToGame();
        if (!HasControl || m_KillCam is not null)
        {
            return InputButtons.None;
        }

        foreach ((string id, InputButtons button) in m_Keys)
        {
            string input = KeyInput.Of(id);
            if ((mouse || !KeyInput.IsMouse(input)) && KeyInput.IsPressed(input))
            {
                result |= button;
            }
        }

        return result;
    }

    private void OnEvent(in GameEvent item)
    {
        bool own = item.ShooterId == m_Client.Session.PlayerId;
        if (!item.IsHit)
        {
            // The own shot was already shown at the moment of the click. A replay has shots of its own.
            if (!own && m_KillCam is null && item.Shot.Weapon < m_Client.Weapons.All.Count)
            {
                ShowShotOf(item);
            }

            return;
        }

        ReceivedHits.Add(item);
        if (m_KillCam is null)
        {
            m_World.ShowHit(item, m_Client.Weapons, m_Client.Session.PlayerId, m_Client.Session.MaxHealth);
        }

        if (own && m_KillCam is null)
        {
            m_Hud.ShowHitMarker(item.Killed ? HitKind.Kill : item.Zone == HitZone.Head ? HitKind.Head : item.Armored ? HitKind.Armor : HitKind.Body);
            PlayHit(item);
        }

        if (item.Killed)
        {
            CountStreak(item);
        }

        if (item.VictimId == m_Client.Session.PlayerId && item.From is float bearing)
        {
            m_Hud.ShowDamageFrom(bearing, item.Damage / (float)Math.Max(1, m_Client.Session.MaxHealth));
        }

        if (item is { Killed: true, Zone: HitZone.Drowned })
        {
            m_Hud.AddKill(new KillEntry(
                item.ShooterId == 0 ? "" : NameOf(item.ShooterId), TeamOf(item.ShooterId), null, false,
                NameOf(item.VictimId), TeamOf(item.VictimId), own || item.VictimId == m_Client.Session.PlayerId));
        }
        else if (item.Killed && item.Shot.Weapon >= m_Client.Weapons.All.Count)
        {
            // Not with a weapon, but by the script of a mod.
            m_Hud.AddMessage(item.ShooterId == 0 ? Loca.Text("game.died", NameOf(item.VictimId)) : Loca.Text("game.killed", NameOf(item.ShooterId), NameOf(item.VictimId)));
        }
        else if (item.Killed)
        {
            m_Hud.AddKill(new KillEntry(
                item.ShooterId == 0 ? "" : NameOf(item.ShooterId), TeamOf(item.ShooterId), m_Client.Weapons[item.Shot.Weapon], item.Zone == HitZone.Head,
                NameOf(item.VictimId), TeamOf(item.VictimId), own || item.VictimId == m_Client.Session.PlayerId));
        }
    }

    /// <param name="players">Where everybody is, if it is not what happens right now.</param>
    private void ShowShotOf(in GameEvent item, IReadOnlyList<PlayerSnapshot>? players = null)
    {
        Weapon weapon = m_Client.Weapons[item.Shot.Weapon];
        ShowHandling(item.ShooterId, weapon);
        Vector3 muzzle = m_World.MuzzleOf(item.ShooterId) ?? (WorldView.ToGodot(item.Shot.Origin) + new Vector3(0, -0.15f, 0));
        m_World.ShowMuzzle(muzzle, WorldView.ToGodot(PlayerState.DirectionFromAngles(item.Shot.Yaw, item.Shot.Pitch)), weapon);
        m_World.ShowShotOf(item.ShooterId, weapon);
        if (weapon.IsGrenade)
        {
            m_World.ShowThrow(item.ShooterId);
        }
        else
        {
            m_World.ShowShot(muzzle, m_Client.TraceForDisplay(item.Shot, item.ShooterId, players, m_KillCam is null ? null : m_KillCam.DisguiseOf), weapon, item.Shot.Seed);
        }

        PlayShotAt(muzzle, weapon);
    }

    private void ShowOwnShot(in Shot shot)
    {
        Weapon weapon = m_Client.Weapons[shot.Weapon];
        m_ViewModel.Shoot(weapon);
        m_OwnShield.Strike(weapon);
        m_Roll = Mathf.Clamp(m_Roll + (((GD.Randf() * 2) - 1) * weapon.RecoilAt(1).Length() * 0.22f), -0.025f, 0.025f);
        Play(m_OwnShots[m_NextOwnShot], SoundOf(weapon));
        m_NextOwnShot = (m_NextOwnShot + 1) % m_OwnShots.Length;
        bool zoomed = m_Client.State.Zoomed && !m_ViewModel.ShowsGlass;
        (Vector3 muzzle, Vector3 forward) = zoomed || m_ViewModel.Model is null ? (m_Camera.ToGlobal(new Vector3(0, -0.1f, -0.3f)), -m_Camera.GlobalBasis.Z) : m_ViewModel.Flash(weapon);
        if (weapon.IsGrenade)
        {
            return;
        }

        if (zoomed)
        {
            // The weapon is not in the picture, but it still lights up the surroundings.
            m_World.ShowMuzzle(muzzle, forward, weapon, onlyLight: true);
        }
        else
        {
            m_World.ShowOwnMuzzle(muzzle, forward, weapon);
        }

        if (m_ViewModel.Model is WeaponModel model)
        {
            m_Loose.Eject(model, weapon.CaseKind, OwnVelocity, m_ViewModel.Aimed);
        }

        IReadOnlyList<TraceResult> ends = m_Client.TraceForDisplay(shot, m_Client.Session.PlayerId);
        m_World.ShowShot(muzzle, ends, weapon, shot.Seed);
    }

    private Vector3 OwnVelocity => WorldView.ToGodot(m_Client.State.Velocity);

    /// <summary>The hands and the weapon of another player: bolt, blow and empty cases.</summary>
    private void ShowHandling(ushort shooterId, Weapon weapon)
    {
        if (weapon.IsThrown)
        {
            m_World.ShowThrow(shooterId);
        }
        else if (weapon.Class == WeaponClass.Melee)
        {
            m_World.ShowBlow(shooterId, weapon);
        }
        else if (!weapon.IsGrenade && m_World.HeldBy(shooterId) is WeaponModel held)
        {
            held.Shoot();
            if (held.IsInsideTree() && held.GlobalPosition.DistanceTo(m_Camera.GlobalPosition) < CaseDistance)
            {
                m_Loose.Eject(held, weapon.CaseKind, Vector3.Zero);
            }
        }
    }

    private void PlayLoose(Vector3 position, IReadOnlyList<string> sounds, float distance)
    {
        if (position.DistanceTo(m_Camera.GlobalPosition) < distance && m_Assets?.AnyOf(sounds) is AudioStream sound)
        {
            m_World.PlayAt(position, sound, distance, 0.94f + (GD.Randf() * 0.12f), 0.6f);
        }
    }

    /// <summary>A small click when the lever moves.</summary>
    private void PlayFireMode(in PlayerState state)
    {
        (byte Weapon, FireMode Mode, string? Load) shown = (state.Active.Weapon, m_Client.ActiveFireMode, m_Client.ActiveLoad);
        if (shown != m_ShownMode && shown.Weapon == m_ShownMode.Weapon)
        {
            Play(m_Feedback, m_Assets!.SoundOf(m_Client.ActiveWeapon, "dry") ?? SoundBank.Reload);
        }

        m_ShownMode = shown;
        m_Hud.FireMode = shown.Load is string load ? Loca.Text(m_Client.Weapons[m_Client.Weapons.NumberOf(load)].NameKey)
            : m_Client.ActiveWeapon.Projectile is { Loads.Count: > 0 } ? Loca.Text("firemode.blast")
            : m_Client.HasFireModes
            ? Loca.Text(shown.Mode switch
            {
                FireMode.Automatic => "firemode.automatic",
                FireMode.Burst => "firemode.burst",
                _ => "firemode.single",
            })
            : null;
    }

    private AudioStream SoundOf(Weapon weapon) => m_Assets!.SoundOf(weapon, "shot") ?? SoundBank.ShotOf(weapon);

    /// <summary>From far away the duller recording takes over, if the weapon has one.</summary>
    private void PlayShotAt(Vector3 position, Weapon weapon)
    {
        float range = SoundBank.DistanceOf(weapon);
        float pitch = 0.98f + (GD.Randf() * 0.04f);
        float distance = position.DistanceTo(m_Camera.GlobalPosition);
        float share = Mathf.Clamp((distance - FarSoundFrom) / (OnlyFarSoundFrom - FarSoundFrom), 0, 1);
        if (share > 0 && distance < range && m_Assets!.SoundOf(weapon, "shot_far") is AudioStream far)
        {
            m_World.PlayAt(position, far, range, pitch, Mathf.Sqrt(share));
            if (share >= 1)
            {
                return;
            }

            m_World.PlayAt(position, SoundOf(weapon), range, pitch, Mathf.Sqrt(1 - share));
            return;
        }

        m_World.PlayAt(position, SoundOf(weapon), range, pitch);
    }

    /// <summary>The trigger is pulled, but there is nothing left to shoot or to reload.</summary>
    private void CheckEmpty(in PlayerState state, InputButtons buttons)
    {
        bool triggered = buttons.HasFlag(InputButtons.Fire);
        bool pulled = triggered && !m_WasTriggered;
        m_WasTriggered = triggered;
        if (!pulled || !m_Client.Alive || state.Frozen || state.Active.IsEmpty || state.ReloadTicks > 0 || state.CooldownTicks > 0)
        {
            return;
        }

        Weapon weapon = m_Client.ActiveWeapon;
        if (!weapon.IsGrenade && weapon.Magazine > 0 && state.Active.Magazine == 0 && state.Active.Reserve == 0 && m_Assets!.SoundOf(weapon, "dry") is AudioStream click)
        {
            Play(m_Feedback, click);
        }
    }

    /// <summary>Only for weapons whose barrels have to turn first.</summary>
    private void PlayMotor(in PlayerState state)
    {
        int spin = state.SpinTicks;
        bool spinning = spin > m_LastSpin || (spin > 0 && spin == m_LastSpin && m_Spinning);
        m_LastSpin = spin;
        if (spinning == m_Spinning)
        {
            return;
        }

        m_Spinning = spinning;
        if (state.ReloadTicks == 0 && m_Assets!.SoundOf(m_Client.ActiveWeapon, spinning ? "spin_up" : "spin_down") is AudioStream motor)
        {
            m_Handling.PitchScale = 1;
            Play(m_Handling, motor);
        }
    }

    /// <summary>What whoever hit somebody hears. A head has a sound of its own if that is wanted, and a kill still sounds like a kill.</summary>
    private void PlayHit(in GameEvent item)
    {
        AudioStream? sound = item.Zone == HitZone.Head ? m_Assets!.AnyOf(HeadshotSounds.FilesOf(m_Settings.HeadshotSound)) : null;
        if (sound is not null)
        {
            Play(m_Headshot, sound);
        }

        if (item.Killed || sound is null)
        {
            PlayFeedback(item.Killed ? m_KillSounds : m_HitSounds);
        }
    }

    /// <summary>Only what the player has done. Teammates and oneself do not count, as in the table.</summary>
    private void CountStreak(in GameEvent item)
    {
        ushort self = m_Client.Session.PlayerId;
        if (item.VictimId == self)
        {
            m_Streaks.Die();
            return;
        }

        byte team = TeamOf(self);
        if (item.ShooterId != self || (team != 0 && team == TeamOf(item.VictimId)))
        {
            return;
        }

        IReadOnlyList<StreakCall> calls = m_Streaks.Kill(Time.GetTicksMsec() / 1000.0, m_Client.Alive);
        if (m_Settings.KillStreaks != StreakAnnouncer.Off && m_KillCam is null)
        {
            m_Announcer.Announce(calls, m_Headshot.Playing ? m_Headshot.Stream.GetLength() - m_Headshot.GetPlaybackPosition() : 0);
        }
    }

    private void PlayFeedback(string[] files)
    {
        if (m_Assets!.AnyOf(files) is AudioStream sound)
        {
            Play(m_Feedback, sound);
        }
    }

    private static void Play(AudioStreamPlayer player, AudioStream sound)
    {
        player.Stream = sound;
        player.Play();
    }

    private byte TeamOf(ushort playerId) => m_Client.Session.HasTeams ? m_Client.Roster.FirstOrDefault(entry => entry.PlayerId == playerId).Team : (byte)0;

    private string NameOf(ushort playerId) =>
        m_Client.Roster.FirstOrDefault(entry => entry.PlayerId == playerId).Name ?? "?";
}
