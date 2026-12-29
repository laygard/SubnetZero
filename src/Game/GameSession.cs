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
        (KeyIds.Aim, InputButtons.Zoom),
        (KeyIds.Reload, InputButtons.Reload),
        (KeyIds.Use, InputButtons.Use),
        (KeyIds.FireMode, InputButtons.FireMode),
    ];

    private readonly GameClient m_Client;
    private ServerHost? m_Host;
    private ClientMods? m_ClientMods;
    private readonly UserSettings m_Settings;
    private readonly WorldView m_World = new();
    private readonly DecorView m_Decor = new();
    private readonly Hud m_Hud;
    private DisguiseMessage? m_Disguise;
    private Node3D? m_OwnObject;
    private readonly Camera3D m_Camera = new() { Fov = 62, Near = 0.03f };
    private readonly ViewModel m_ViewModel = new();
    private readonly LooseParts m_Loose;

    // Another file stops whatever a player still plays. With several of them in turn, the end of the last shots stays audible.
    private readonly AudioStreamPlayer[] m_OwnShots = [.. Enumerable.Range(0, OwnShotVoices).Select(_ => new AudioStreamPlayer { VolumeDb = -6 })];

    // Reloading and the motor of heavy weapons. These sounds are long and end when the weapon does something else.
    private readonly AudioStreamPlayer m_Handling = new() { VolumeDb = -4 };
    private readonly AudioStreamPlayer m_Feedback = new() { MaxPolyphony = 4, VolumeDb = -8 };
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
    /// <summary>Only for the pictures of the automatic tour.</summary>
    public void Demolish(Vector3 eye, Vector3 target) => m_World.Demolish(eye, target);

    /// <summary>Also only for the tour: somebody steps into water.</summary>
    public void Wade(Vector3 place) => m_World.Wade(place);

    public IReadOnlyList<string> FindSilentSounds() => m_Client.Weapons.All.SelectMany(weapon => weapon.Sounds.Values.SelectMany(files => files)).Concat(WorldView.Sounds)
        .Distinct().Where(file => m_Assets!.Sound(file) is not AudioStream sound || sound.GetLength() < 0.05).ToList();

    /// <summary>A menu of a mod wants to be shown.</summary>
    public event Action<MenuMessage>? MenuRequested;

    public bool MenuOpen { get; set; }

    /// <summary>A trick with the weapon is going on.</summary>
    public bool IsPlayingWithWeapon => m_ViewModel.IsPlaying;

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
        AddChild(m_Decor);
        AddChild(m_Loose);
        AddChild(m_Camera);
        m_Camera.AddChild(m_ViewModel);
        foreach (AudioStreamPlayer player in m_OwnShots)
        {
            AddChild(player);
        }

        AddChild(m_Handling);
        AddChild(m_Feedback);
        var layer = new CanvasLayer();
        AddChild(layer);
        layer.AddChild(m_Hud);
    }

    public override void _ExitTree()
    {
        m_Assets?.Dispose();
        m_ClientMods?.Dispose();
        m_Client.Dispose();
        m_Host?.Dispose();
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        // With a visible mouse the buttons belong to a menu.
        if (!HasControl || (@event is InputEventMouseButton && Input.MouseMode != Input.MouseModeEnum.Captured) || HandleReplayInput(@event) || HandleGhostInput(@event))
        {
            return;
        }

        if (@event is InputEventMouseMotion motion)
        {
            if (Input.MouseMode == Input.MouseModeEnum.Captured && m_Replay is null)
            {
                float scale = RadiansPerPixel * m_Settings.MouseSensitivity * m_Camera.Fov / NormalFov;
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
            case KeyIds.Drop:
                m_Client.DropWeapon();
                break;
            case KeyIds.LastWeapon:
                SelectSlot(m_PreviousSlot);
                break;
            // Remember short presses, so nothing is lost between two ticks. The wheel only knows short ones.
            case KeyIds.Fire or KeyIds.Jump or KeyIds.FireMode:
            case not null when wheel:
                m_Tapped |= m_Keys.FirstOrDefault(entry => entry.Id == id).Button;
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

        m_Hud.ShowState(m_Client, m_HostInfo, ShowScore || (HasControl && KeyInput.IsHeld(KeyIds.Score)), CurrentView(), MenuOpen, MenuOpen && !HasControl, DescribeGhost(), DescribeReplay());
    }

    /// <summary>Everything that needs the content of the server's mods.</summary>
    private void Prepare()
    {
        m_Assets = new ModAssets(m_Client.Content);
        Loca.Mods = m_Client.Content;
        m_Hud.UseAssets(m_Assets);
        m_ShownMap = m_Client.Map;
        m_World.Build(m_Client.Map, m_Assets, m_Settings.Quality);
        m_Loose.Map = m_Client.Map;
        m_ClientMods = new ClientMods(m_Client.Libraries, m_Settings.TrustedLibraries.ContainsKey, this, m_Client, problem => m_Hud.ShowNotice(Loca.Text("mods.problem", problem)));
        foreach (string id in new[] { m_Settings.Primary, m_Settings.Secondary, m_Settings.Melee })
        {
            if (m_Client.Weapons.All.Any(weapon => weapon.Id == id))
            {
                byte number = m_Client.Weapons.NumberOf(id);
                m_Client.WantedPrimary = m_Client.Weapons[number].Slot == 1 ? number : m_Client.WantedPrimary;
                m_Client.WantedSecondary = m_Client.Weapons[number].Slot == 2 ? number : m_Client.WantedSecondary;
                m_Client.WantedMelee = m_Client.Weapons[number].Slot == 3 ? number : m_Client.WantedMelee;
            }
        }

        // Loaded now, so that the picture does not stop when a weapon appears for the first time.
        foreach (Weapon weapon in m_Client.Weapons.All)
        {
            m_Assets.CreateModel(weapon.Model)?.QueueFree();
        }

        UpdateLook();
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
    public void SetQuality(int quality) => m_World.SetQuality(quality);

    public void ApplySettings()
    {
        m_World.SetQuality(m_Settings.Quality);
        m_Hud.ApplySettings();
        m_Loose.CaseSeconds = m_Settings.CaseSeconds;
    }

    private void ShowMessages()
    {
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
                    break;
                case DecoyMessage decoy when decoy.Weapon < m_Client.Weapons.All.Count:
                    PlayShotAt(WorldView.ToGodot(decoy.Position), m_Client.Weapons[decoy.Weapon]);
                    break;
                case ExplosionMessage explosion:
                    m_World.ShowExplosion(WorldView.ToGodot(explosion.Position), explosion.Radius);
                    if (m_Assets!.AnyOf(explosion.Radius > 0 ? m_ExplosionSounds : m_FlashSounds) is AudioStream bang)
                    {
                        m_World.PlayAt(WorldView.ToGodot(explosion.Position), bang, 120);
                    }

                    break;
                case DecorBrokenMessage broken when broken.Index < m_Client.Decor.Count:
                    DecorPiece piece = m_Client.Decor[broken.Index];
                    m_World.Litter(piece);
                    if (m_Decor.Burst(piece, WorldView.ToGodot(broken.Direction)))
                    {
                        PlayAt(DecorView.SoundOf(piece.Type), piece.Center, DecorView.DistanceOf(piece.Type));
                    }

                    break;
                case DebrisMessage debris:
                    m_World.ShowDebris(WorldView.ToGodot(debris.Position), HudTheme.MarkerColor(debris.Color));
                    break;
                case FieldClearedMessage:
                    m_World.ClearField();
                    break;
                case KillCamMessage kill:
                    PlanReplay(kill);
                    break;
                case MenuMessage menu:
                    MenuRequested?.Invoke(menu);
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
        if (m_Assets is null)
        {
            Prepare();
        }
        else if (m_ShownMap != m_Client.Map)
        {
            m_ShownMap = m_Client.Map;
            m_World.Build(m_Client.Map, m_Assets, m_Settings.Quality);
            m_Loose.Map = m_Client.Map;
            m_Loose.Clear();
        }

        m_World.SetNight(m_Client.IsNight);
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
            EndReplay();
            EndGhost();
        }

        if (m_Client.Health < m_LastHealth)
        {
            float whole = Math.Max(1, m_Client.Session.MaxHealth);
            m_Hud.ShowPain((m_LastHealth - m_Client.Health) / whole, m_Client.Health / whole);
            Play(m_Feedback, SoundBank.Hurt);
        }

        m_LastHealth = m_Client.Health;

        ShowMessages();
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
                m_EyeHeight = m_Client.State.Height - PlayerState.EyeBelowTop;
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
        m_DeadFor = m_Client.Alive ? 0 : m_DeadFor + (float)delta;
        if (ShowReplay((float)delta))
        {
            m_World.ShowEntities(m_Client.Entities, m_Client, (float)delta);
            m_World.ShowMarkers(m_Client.Markers, (float)delta);
            m_Decor.ShowField(m_Client.Decor, m_Assets!);
            return;
        }

        UpdateCamera((float)delta, (float)(m_TickTime / tickSeconds));
        UpdateViewModel((float)delta, (float)(m_TickTime / tickSeconds));
        IReadOnlyList<PlayerSnapshot> players = m_Client.GetRemotePlayers();
        ushort watched = UpdateGhost(players, (float)delta);
        m_Hud.ShowSmoke(m_World.SmokeAt(m_Camera.Position));
        if (m_Client.Own.Money < m_LastMoney && m_Client.Own.ShopOpen && m_Assets!.Sound("base:assets/sounds/buy.wav") is AudioStream bought)
        {
            Play(m_Feedback, bought);
        }

        m_LastMoney = m_Client.Own.Money;
        m_World.ShowPlayers(players, m_Client, (float)delta, hidden: watched);
        ShowOwnBody((float)delta, (float)(m_TickTime / tickSeconds));
        m_World.ShowEntities(m_Client.Entities, m_Client, (float)delta);
        m_World.ShowMarkers(m_Client.VisibleMarkers, (float)delta);
        m_Decor.ShowField(m_Client.Decor, m_Assets!);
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
            3 => m_Client.State.Melee.Weapon,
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
        if (slot != ActiveSlot && !m_Client.State.SlotAt(slot).IsEmpty)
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
        while (m_Client.State.SlotAt(slot).IsEmpty);
        SelectSlot((byte)slot);
    }

    /// <summary>The same key goes through all grenades that are carried.</summary>
    private void SelectGrenade()
    {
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
        m_EyeHeight = Mathf.Lerp(m_EyeHeight, state.Height - PlayerState.EyeBelowTop, Approach(18, delta));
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
        float fov = state.Zoomed ? weapon.ZoomFov : Mathf.Lerp(NormalFov, aimFov, Mathf.SmoothStep(0, 1, state.AimShare));
        m_Camera.Fov = Mathf.Lerp(m_Camera.Fov, fov, Approach(28, delta));
        ShowOwnDisguise(WorldView.ToGodot(m_Client.GetRenderPosition(alpha)));
    }

    /// <summary>The same as everybody else sees, for the shadow and the legs.</summary>
    private void ShowOwnBody(float delta, float alpha)
    {
        m_World.ShowSelf(SelfSnapshot(alpha), m_Client, m_Disguise is null, delta);
    }

    private PlayerSnapshot SelfSnapshot(float alpha)
    {
        PlayerState state = m_Client.State;
        return new PlayerSnapshot(
            m_Client.Session.PlayerId, m_Client.GetRenderPosition(alpha), m_Yaw, m_Pitch, state.Crouching, m_Client.Alive, m_Client.Team, m_Client.Protected, state.Active.Weapon,
            Shield: CarriedShield.Of(state, m_Client.Weapons));
    }

    /// <summary>Whoever looks like an object sees it from behind instead of the own hands.</summary>
    private void ShowOwnDisguise(Vector3 feet)
    {
        DisguiseMessage? disguise = m_Client.Alive ? m_Client.GetDisguise(m_Client.Session.PlayerId) : null;
        if (disguise != m_Disguise)
        {
            m_Disguise = disguise;
            m_OwnObject?.QueueFree();
            m_OwnObject = disguise is null ? null : m_Assets!.CreateModel(disguise.Model);
            if (m_OwnObject is not null)
            {
                AddChild(m_OwnObject);
            }
        }

        if (disguise is null)
        {
            return;
        }

        if (m_OwnObject is not null)
        {
            m_OwnObject.Position = feet;
            m_OwnObject.Rotation = new Vector3(0, m_Yaw, 0);
        }

        Vector3 middle = feet + new Vector3(0, disguise.Size.Y + 0.35f, 0);
        Vector3 back = m_Camera.Basis.Z;
        float room = m_Client.Map.FirstHit(
            new System.Numerics.Vector3(middle.X, middle.Y, middle.Z), new System.Numerics.Vector3(back.X, back.Y, back.Z), ObjectCameraDistance + 0.2f)?.Distance ?? ObjectCameraDistance + 0.2f;
        m_Camera.Position = middle + (back * Mathf.Max(0.1f, room - 0.2f));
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
            m_ViewModel.Equip(m_Assets!, weapon, PlayerFigure.SkinFor(m_Client.Content, m_Look, weapon.Id), CreateArms(m_Look, m_Client.Team, out string? armsModel), armsModel, sharp: m_Settings.Quality >= 1);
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
            }
        }

        m_ViewModel.ShieldDamage = m_Client.ActiveWeapon.Shield is null ? 0 : CarriedShield.Of(state, m_Client.Weapons)?.Damage ?? 0;
        PlayMotor(state);
        PlayFireMode(state);
        var turned = new Vector2(Mathf.Wrap(m_Yaw - m_LookBefore.X, -Mathf.Pi, Mathf.Pi), m_Pitch - m_LookBefore.Y);
        m_LookBefore = new Vector2(m_Yaw, m_Pitch);
        m_ViewModel.Update(new ViewFrame(state, m_Client.ActiveWeapon, m_Client.Session.TickRate, alpha, turned, Hidden: !m_Client.Alive || m_Disguise is not null), delta);
    }

    private Node3D? CreateArms(Cosmetics look, byte team, out string? model)
    {
        IReadOnlyList<CharacterInfo> characters = m_Client.Content.Characters;
        CharacterInfo? character = look.Character < characters.Count ? characters[look.Character] : null;
        model = character?.Arms;
        if (m_Assets!.CreateModel(model) is not Node3D arms)
        {
            return null;
        }

        m_Assets.ApplySkin(arms, PlayerFigure.SkinFor(m_Client.Content, look, character!.Id));
        foreach (StandardMaterial3D material in ModAssets.OwnMaterials(arms, character.TeamMaterials))
        {
            material.AlbedoColor = team != 0 ? WorldView.TeamColor(team).Darkened(0.35f) : new Color(0.42f, 0.44f, 0.4f);
        }

        return arms;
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
        bool mouse = MouseBelongsToGame();
        if (m_Replay is not null || (m_PlannedReplay is not null && !m_Client.Alive))
        {
            return InputButtons.Watch;
        }

        if (!HasControl)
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
        if (m_Replay is not null)
        {
            // The present goes on, but nobody could tell it from the past.
            TellKill(item, own);
            return;
        }

        if (!item.IsHit)
        {
            // The own shot was already shown at the moment of the click.
            if (!own && item.Shot.Weapon < m_Client.Weapons.All.Count)
            {
                Weapon weapon = m_Client.Weapons[item.Shot.Weapon];
                ShowHandling(item.ShooterId, weapon);
                Vector3 muzzle = m_World.MuzzleOf(item.ShooterId) ?? (WorldView.ToGodot(item.Shot.Origin) + new Vector3(0, -0.15f, 0));
                m_World.ShowMuzzle(muzzle, weapon);
                if (weapon.IsGrenade)
                {
                    m_World.ShowThrow(item.ShooterId);
                }
                else
                {
                    IReadOnlyList<System.Numerics.Vector3> ends = m_Client.TraceForDisplay(item.Shot, item.ShooterId);
                    m_World.ShowShot(muzzle, ends, weapon, item.Shot.Seed);
                }

                PlayShotAt(muzzle, weapon);
            }

            return;
        }

        if (item.Zone == HitZone.Shield)
        {
            ShowBlock(item, own);
            return;
        }

        ReceivedHits.Add(item);
        m_World.ShowHit(item, m_Client.Weapons, m_Client.Session.PlayerId, m_Client.Session.MaxHealth);
        if (own)
        {
            m_Hud.ShowHitMarker(item.Killed ? HitKind.Kill : item.Zone == HitZone.Head ? HitKind.Head : item.Armored ? HitKind.Armor : HitKind.Body);
            Play(m_Feedback, item.Killed ? SoundBank.Kill : SoundBank.Hit);
        }

        if (item.VictimId == m_Client.Session.PlayerId && item.From is float bearing)
        {
            m_Hud.ShowDamageFrom(bearing, item.Damage / (float)Math.Max(1, m_Client.Session.MaxHealth));
        }

        TellKill(item, own);
    }

    /// <summary>A shield has stopped it. The shooter hears that at once, the holder feels it.</summary>
    private void ShowBlock(in GameEvent item, bool own)
    {
        ushort holder = item.VictimId;
        bool self = holder == m_Client.Session.PlayerId;
        m_World.ShowBlock(item, m_Client.Weapons, self ? SelfSnapshot(1) : m_Client.GetRemotePlayers().Where(player => player.PlayerId == holder).Cast<PlayerSnapshot?>().FirstOrDefault(), m_Client.Session.PlayerId);
        if (own)
        {
            m_Hud.ShowHitMarker(HitKind.Armor);
        }

        if (self)
        {
            m_ViewModel.Shake(m_Client.ActiveWeapon.Shield is null ? 0.2f : 0.8f);
        }
    }

    private void TellKill(in GameEvent item, bool own)
    {
        if (item.Killed && item.Shot.Weapon >= m_Client.Weapons.All.Count)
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

    private void ShowOwnShot(in Shot shot)
    {
        Weapon weapon = m_Client.Weapons[shot.Weapon];
        m_ViewModel.Shoot(weapon);
        m_Roll = Mathf.Clamp(m_Roll + (((GD.Randf() * 2) - 1) * weapon.RecoilAt(1).Length() * 0.22f), -0.025f, 0.025f);
        Play(m_OwnShots[m_NextOwnShot], SoundOf(weapon));
        m_NextOwnShot = (m_NextOwnShot + 1) % m_OwnShots.Length;
        bool zoomed = m_Client.State.Zoomed;
        Vector3 muzzle = zoomed || m_ViewModel.Model is null ? m_Camera.ToGlobal(new Vector3(0, -0.1f, -0.3f)) : m_ViewModel.Flash(weapon.FlashSize);
        if (weapon.IsGrenade)
        {
            return;
        }

        if (zoomed)
        {
            // The weapon is not in the picture, but it still lights up the surroundings.
            m_World.ShowMuzzle(muzzle, weapon, onlyLight: true);
        }

        if (m_ViewModel.Model is WeaponModel model)
        {
            m_Loose.Eject(model, weapon.CaseKind, OwnVelocity);
        }

        IReadOnlyList<System.Numerics.Vector3> ends = m_Client.TraceForDisplay(shot, m_Client.Session.PlayerId);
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
        else if (weapon.Strikes)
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
            Play(m_Handling, motor);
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
