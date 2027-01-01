using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SubnetZero.Core;
using SubnetZero.ModApi;
using SubnetZero.Net;

namespace SubnetZero.Game;

/// <summary>What a figure is there for.</summary>
public enum FigureRole
{
    /// <summary>Another player.</summary>
    Other,

    /// <summary>The own body, of which only the shadow can be seen.</summary>
    Shadow,

    /// <summary>The own body from the hips down, for the view to the ground.</summary>
    Legs,
}

/// <summary>A player: animated model, weapon in the hands, footsteps and the name of friends. After death it stays as a body, see <see cref="Corpses"/>.</summary>
public sealed partial class PlayerFigure : Node3D
{
    private const string UpperPlayer = "UpperBody";

    /// <summary>If the second hand is closer to the first one than this, the weapon counts as compact.</summary>
    public const float CompactReach = 0.18f;
    private const int BladeSlot = 3;
    private const float LeanBack = 0.09f;

    private const float RunFrom = 2.6f;
    private const int MaxStains = 5;
    private const float FlinchSeconds = 0.3f;

    /// <summary>The message about a throw comes when the grenade leaves the hand. The clip starts there.</summary>
    private const double ThrowRelease = 0.42;
    private const double ThrowSeconds = 0.6;

    /// <summary>One clip for each <see cref="FallStyle"/>. Only the first one is necessary.</summary>
    private static readonly string[] m_Deaths = ["death", "death_2", "death_3", "death_funny"];

    /// <summary>Speed in meters per second at which the feet do not slide, for each movement clip.</summary>
    private static readonly Dictionary<string, float> m_ClipSpeeds = new() { ["walk"] = 1.42f, ["run"] = 3.71f, ["crouch_walk"] = 1.28f };

    /// <summary>These bones follow the weapon, all others follow the movement.</summary>
    private static readonly Dictionary<string, StringName> m_ClipNames = [];

    private static readonly string[] m_UpperBody = ["hips", "spine", "chest", "head"];
    private static readonly string[] m_UpperBones = ["chest", "shoulder", "upper_arm", "lower_arm", "hand", "weapon"];

    private readonly ModAssets m_Assets;
    private readonly Label3D m_Name = CreateName();

    /// <summary>An empty sign for a name, also to get the graphics card ready.</summary>
    public static Label3D CreateName() => new() { Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, FontSize = 40, PixelSize = 0.0028f };
    private readonly StepCounter m_Steps = new();
    private readonly FigureRole m_Role;
    private readonly Node3D m_Hand = new();
    private readonly List<Decal> m_Stains = [];
    private Skeleton3D? m_Bones;
    private Node3D? m_Model;
    private Node3D? m_Placeholder;
    private Node3D? m_Object;
    private DisguiseMessage? m_Disguise;
    private CreatureMotion? m_Creature;
    private const float GrowSpeed = 7;

    private float m_Size = 1;
    private IReadOnlyList<WornMessage> m_Worn = [];
    private readonly List<Node3D> m_WornModels = [];
    private AnimationPlayer? m_Legs;
    private AnimationPlayer? m_Upper;
    private AimModifier? m_Aim;
    private BlowModifier? m_Blow;
    private FigureLife? m_Life;
    private FigureHold? m_Hold;
    private List<StandardMaterial3D> m_TeamMaterials = [];
    private List<ShaderMaterial> m_TeamCloth = [];
    private Color m_TeamColor = Colors.Transparent;
    private Cosmetics? m_Cosmetics;
    private int m_Weapon = -1;
    private Vector3 m_LastPosition;
    private Vector3 m_Velocity;
    private float m_LegTurn;
    private float m_Flinch;
    private double m_ThrowFor;

    public PlayerFigure(ModAssets assets, FigureRole role = FigureRole.Other)
    {
        m_Assets = assets;
        m_Role = role;
        AddChild(m_Name);
    }

    /// <summary>The weapon in the hands, null while there is none.</summary>
    public WeaponModel? HeldWeapon => m_Hand.GetChildCount() > 0 ? m_Hand.GetChild(m_Hand.GetChildCount() - 1) as WeaponModel : null;

    /// <summary>Holds the weapon, null for characters without a skeleton.</summary>
    public FigureHold? Hold => m_Hold;

    /// <summary>A foot touches the ground.</summary>
    public event Action<PlayerFigure>? Stepped;

    /// <summary>After a jump or a fall, with its height in meters.</summary>
    public event Action<PlayerFigure, float>? Landed;

    /// <summary>Says what is below the feet. Without it nothing is heard of the figure.</summary>
    public Func<Vector3, Footing>? Ground { get; set; }

    /// <summary>True as long as the player is alive.</summary>
    public bool Lives { get; private set; }

    /// <summary>Seconds since the player was seen alive for the last time.</summary>
    public float DeadFor { get; private set; }

    public bool IsLow { get; private set; }

    /// <summary>Looks like a thing at the moment.</summary>
    public bool IsDisguised => m_Object is not null;

    /// <summary>In front of whatever is in the hand.</summary>
    public Vector3 TorchPlace => HeldWeapon is { } weapon && weapon.IsInsideTree() ? weapon.ToGlobal(weapon.Muzzle) : GlobalPosition + new Vector3(0, 1.4f, 0);

    public Vector3 NextMuzzle() => HeldWeapon is { } weapon && weapon.IsInsideTree() ? weapon.ToGlobal(weapon.NextMuzzle()) : GlobalPosition + new Vector3(0, 1.4f, 0);

    /// <summary>Only for pictures: this share of a blow, whatever the time says.</summary>
    public float? FixedBlow { set => m_Blow?.Fix(value); }

    /// <summary>A stab or a blow with the weapon in the hand.</summary>
    public void ShowBlow(Weapon weapon)
    {
        if (weapon.Shield is null)
        {
            m_Blow?.Start(weapon);
        }
        else
        {
            m_Shield?.Strike();
        }
    }

    /// <summary>The weapon jumps back into the shoulder.</summary>
    public void ShowShot(Weapon weapon) => m_Life?.Shoot(weapon.Class is WeaponClass.Sniper or WeaponClass.Shotgun ? 1 : weapon.Slot == 2 ? 0.8f : 0.6f);

    /// <summary>The place on the ground below a point. Without it the feet do not know of stairs.</summary>
    public Func<Vector3, Vector3>? GroundBelow { get; set; }

    /// <summary>The body jerks for a moment.</summary>
    public void ShowHurt() => m_Flinch = 1;

    public void ShowThrow()
    {
        if (m_Upper is not null && m_Upper.HasAnimation("throw"))
        {
            m_ThrowFor = ThrowSeconds;
            m_Upper.Play("throw", 0.08);
            m_Upper.Seek(ThrowRelease, true);
        }
    }

    public void Show(in PlayerSnapshot player, WeaponCatalog weapons, Cosmetics cosmetics, DisguiseMessage? disguise, string name, bool friend, float delta, float size = 1, float reloadTime = 1)
    {
        if (!player.Alive)
        {
            // Whoever is shown the player decides what becomes of the body.
            DeadFor += delta;
            Visible &= Lives;
            return;
        }

        DeadFor = 0;
        Visible = true;
        if (m_Cosmetics != cosmetics)
        {
            m_Cosmetics = cosmetics;
            m_Weapon = -1;
            BuildModel(cosmetics, player.PlayerId);
            ApplyRole();
            PutOn();
        }

        ShowDisguise(disguise);
        Vector3 position = WorldView.ToGodot(player.Position);
        bool landed = false;
        if (Lives && Ground is not null)
        {
            (bool step, float fall) = m_Steps.Move(WorldView.ToCore(m_LastPosition), WorldView.ToCore(position), player.Crouching, delta, Ground(position));
            if (step)
            {
                Stepped?.Invoke(this);
            }
            else if (fall > 0)
            {
                m_Life?.Land(fall);
                landed = true;
                Landed?.Invoke(this, fall);
            }
        }
        else
        {
            m_Steps.Reset();
        }

        m_LastPosition = Lives ? m_LastPosition : position;
        m_Size = Lives ? m_Size : size;
        Lives = true;
        IsLow = player.Crouching;
        Position = position;
        Rotation = new Vector3(0, player.Yaw, 0);
        // Growing and shrinking takes a moment. A disguise has its own size.
        m_Size = disguise is null ? Mathf.Lerp(m_Size, size, 1 - Mathf.Exp(-GrowSpeed * delta)) : 1;
        Scale = Vector3.One * (Mathf.Abs(m_Size - 1) < 0.005f ? 1 : m_Size);
        if (m_Creature is not null)
        {
            // The origin of animals lies in the middle, that of everything else on the ground.
            m_Object!.Position = position + new Vector3(0, disguise!.Size.Y / 2, 0);
            m_Creature.Update(delta);
        }

        UpdateVelocity(position, delta);
        // The average still falls for a moment, but the feet stand already.
        m_Velocity.Y = landed ? 0 : m_Velocity.Y;
        m_LastPosition = position;
        if (m_Weapon != player.Weapon && player.Weapon < weapons.All.Count)
        {
            m_Weapon = player.Weapon;
            foreach (Node old in m_Hand.GetChildren())
            {
                old.QueueFree();
            }

            Weapon weapon = weapons[player.Weapon];
            if (weapon.Shield is null)
            {
                var held = new WeaponModel(m_Assets, weapon, SkinFor(m_Assets.Content, cosmetics, weapon.Id));
                m_Hand.AddChild(held);
                m_Hold?.Equip(m_Assets, weapon, held);
            }
            else
            {
                m_Hold?.Equip(m_Assets, weapon, null);
            }

            ApplyRole();
        }

        ShowShield(player, weapons, delta);
        Animate(player, m_Weapon >= 0 ? weapons[(byte)m_Weapon].Slot : 0, delta, reloadTime);

        // Golden ratio steps give well distinguishable colors for any number of players.
        Color color = player.Team != 0 ? WorldView.TeamColor(player.Team) : Color.FromHsv(player.PlayerId * 0.618f % 1f, 0.55f, 0.8f);
        color = player.Protected ? color.Lerp(Colors.White, 0.6f) : color;
        foreach (StandardMaterial3D material in m_TeamMaterials)
        {
            material.AlbedoColor = color;
        }

        if (color != m_TeamColor)
        {
            m_TeamColor = color;
            // Cloth is never as bright as paint.
            Color dyed = color.Lerp(Colors.Gray, 0.15f).Darkened(0.12f);
            m_TeamCloth.ForEach(material => material.SetShaderParameter(FigureSurface.Tint, dyed));
        }

        float height = disguise?.Size.Y ?? (player.Crouching ? PlayerState.CrouchingHeight : PlayerState.StandingHeight);
        m_Name.Position = new Vector3(0, height + 0.25f, 0);
        m_Name.Text = name;
        // Enemy names would give away hiding places.
        m_Name.Visible = friend && m_Role == FigureRole.Other;
    }

    /// <summary>Things that scripts put on the body. Without a figure below it they would float in the air, so a disguise hides them.</summary>
    /// <param name="things">A new list after each change.</param>
    public void Wear(IReadOnlyList<WornMessage> things)
    {
        if (!ReferenceEquals(things, m_Worn) && !(things.Count == 0 && m_Worn.Count == 0))
        {
            m_Worn = things;
            PutOn();
        }

        m_WornModels.ForEach(model => model.Visible = !IsDisguised);
    }

    private void PutOn()
    {
        m_WornModels.ForEach(model => model.QueueFree());
        m_WornModels.Clear();
        Skeleton3D? skeleton = m_Model is null ? null : ModAssets.FindAll<Skeleton3D>(m_Model).FirstOrDefault();
        foreach (WornMessage thing in m_Worn)
        {
            if (m_Assets.CreateModel(thing.Model) is not Node3D model)
            {
                continue;
            }

            FlagCloth.Dress(model, thing.Color);
            Vector3 offset = WorldView.ToGodot(thing.Position);
            int bone = skeleton?.FindBone(thing.Bone) ?? -1;
            if (skeleton is null || bone < 0)
            {
                model.Position = offset + new Vector3(0, PlayerState.StandingHeight * 0.7f, 0);
                AddChild(model);
                m_WornModels.Add(model);
                continue;
            }

            var attachment = new BoneAttachment3D { BoneName = thing.Bone };
            skeleton.AddChild(attachment);
            // As for the weapon: seen from the bone the model stands upright and looks forward.
            Basis upright = skeleton.GetBoneGlobalRest(bone).Basis.Orthonormalized().Inverse();
            offset.Z += thing.Bone == "chest" ? BackProfile.MoveFor(m_Model!, skeleton.GetBoneGlobalRest(bone).Origin, model, offset) : 0;
            model.Transform = new Transform3D(upright, upright * offset);
            attachment.AddChild(model);
            m_WornModels.Add(attachment);
        }

        if (m_WornModels.Count > 0)
        {
            ApplyRole();
        }
    }

    /// <summary>An object takes the place of the body and turns with the player.</summary>
    private void ShowDisguise(DisguiseMessage? disguise)
    {
        if (disguise != m_Disguise)
        {
            m_Disguise = disguise;
            m_Object?.QueueFree();
            (m_Object, m_Creature) = (null, null);
            if (disguise is not null)
            {
                m_Object = m_Assets.CreateModel(disguise.Model) ?? new MeshInstance3D
                {
                    Mesh = new BoxMesh { Size = WorldView.ToGodot(disguise.Size) },
                    Position = new Vector3(0, disguise.Size.Y / 2, 0),
                };
                m_Object.Scale = Vector3.One * disguise.Scale;
                if (CreatureMotion.IsAnimal(m_Object))
                {
                    // An animal looks where it goes, not where the player looks. It is not as large as the figure was a moment ago either.
                    m_Object.TopLevel = true;
                    m_Object.Rotation = Rotation;
                    m_Creature = CreatureMotion.Find(m_Object);
                }

                AddChild(m_Object);
                LampCasters.Prepare(m_Object);
            }
        }

        bool person = m_Object is null;
        if (m_Model is not null)
        {
            m_Model.Visible = person;
        }

        if (m_Placeholder is not null && !person)
        {
            m_Placeholder.Visible = false;
        }

        // A thrown grenade is no longer in the hand.
        m_Hand.Visible = person && m_ThrowFor <= 0 && m_Role != FigureRole.Legs;
    }

    /// <summary>The skin a player has chosen for a weapon or character.</summary>
    public static SkinInfo? SkinFor(ModContent content, Cosmetics cosmetics, string target) => cosmetics.Skins
        .Where(number => number < content.Skins.Count).Select(number => content.Skins[number]).FirstOrDefault(skin => skin.Target == target);

    private void BuildModel(Cosmetics cosmetics, ushort playerId)
    {
        m_Hand.GetParent()?.RemoveChild(m_Hand);
        m_Model?.QueueFree();
        m_Placeholder?.QueueFree();
        m_Stains.Clear();
        (m_Model, m_Placeholder, m_Legs, m_Upper, m_Aim, m_Life, m_Blow, m_Hold) = (null, null, null, null, null, null, null, null);
        IReadOnlyList<CharacterInfo> characters = m_Assets.Content.Characters;
        CharacterInfo? character = cosmetics.Character < characters.Count ? characters[cosmetics.Character] : characters.FirstOrDefault();
        m_Model = m_Assets.CreateModel(character?.LookOf(playerId).Model, SplitAnimations);
        if (m_Model is null || ModAssets.FindAll<Skeleton3D>(m_Model).FirstOrDefault() is not Skeleton3D skeleton)
        {
            BuildPlaceholder();
            return;
        }

        AddChild(m_Model);
        // Leaning into the weapon brings the head forward. A step back puts it into the zone where the server counts hits.
        m_Model.Position = new Vector3(0, 0, LeanBack);
        m_Assets.ApplySkin(m_Model, SkinFor(m_Assets.Content, cosmetics, character!.Id));
        m_TeamCloth = m_Assets.DressFigure(m_Model, character.TeamMaterials, stands: true);
        m_TeamColor = Colors.Transparent;
        // Whatever is no cloth
        m_TeamMaterials = ModAssets.OwnMaterials(m_Model, [.. character.TeamMaterials.Where(name => m_TeamCloth.All(cloth => cloth.ResourceName != name))]);
        m_Upper = m_Model.FindChild(UpperPlayer, true, false) as AnimationPlayer;
        m_Legs = ModAssets.FindAll<AnimationPlayer>(m_Model).FirstOrDefault(player => player != m_Upper);
        m_Aim = new AimModifier();
        skeleton.AddChild(m_Aim);
        if (m_Role != FigureRole.Legs)
        {
            m_Life = new FigureLife();
            skeleton.AddChild(m_Life);
        }

        m_Blow = new BlowModifier();
        skeleton.AddChild(m_Blow);
        // Last, because the hands have to find the weapon wherever the others have moved it.
        m_Hold = new FigureHold { Blow = m_Blow, Life = m_Life };
        skeleton.AddChild(m_Hold);
        int bone = skeleton.FindBone("weapon");
        if (bone < 0)
        {
            m_Hand.Transform = new Transform3D(Basis.Identity, new Vector3(0.1f, 1.35f, -0.3f));
            AddChild(m_Hand);
            return;
        }

        var attachment = new BoneAttachment3D { BoneName = "weapon" };
        skeleton.AddChild(attachment);
        // Undoes the direction of the bone, so that weapons only have to point along -Z.
        m_Hand.Transform = new Transform3D(skeleton.GetBoneGlobalRest(bone).Basis.Orthonormalized().Inverse(), Vector3.Zero);
        attachment.AddChild(m_Hand);
    }

    /// <summary>Separates every clip into one for the body and one for the arms, so both can run independently.</summary>
    public static void SplitAnimations(Node3D model)
    {
        if (ModAssets.FindAll<AnimationPlayer>(model).FirstOrDefault() is not AnimationPlayer legs)
        {
            return;
        }

        var lower = new AnimationLibrary();
        var upper = new AnimationLibrary();
        foreach (StringName name in legs.GetAnimationList())
        {
            Animation source = legs.GetAnimation(name);
            source.LoopMode = m_Deaths.Contains(name.ToString()) || name == "throw" ? Animation.LoopModeEnum.None : Animation.LoopModeEnum.Linear;
            lower.AddAnimation(name, Without(source, IsUpper));
            upper.AddAnimation(name, Without(source, bone => !IsUpper(bone)));
        }

        foreach (StringName library in legs.GetAnimationLibraryList())
        {
            legs.RemoveAnimationLibrary(library);
        }

        legs.AddAnimationLibrary("", lower);
        var arms = new AnimationPlayer { Name = UpperPlayer };
        legs.GetParent().AddChild(arms);
        arms.Owner = legs.Owner;
        arms.RootNode = legs.RootNode;
        arms.AddAnimationLibrary("", upper);
    }

    private static bool IsUpper(string bone) => m_UpperBones.Any(name => bone.StartsWith(name, StringComparison.Ordinal));

    private static Animation Without(Animation source, Func<string, bool> removed)
    {
        var copy = (Animation)source.Duplicate();
        for (int i = copy.GetTrackCount() - 1; i >= 0; i--)
        {
            NodePath path = copy.TrackGetPath(i);
            if (removed(path.GetSubNameCount() > 0 ? path.GetSubName(0) : ""))
            {
                copy.RemoveTrack(i);
            }
        }

        return copy;
    }

    private void Animate(in PlayerSnapshot player, int slot, float delta, float reloadTime)
    {
        bool longWeapon = slot == 1 && m_Shield is null;
        if (m_Placeholder is not null)
        {
            float height = player.Crouching ? PlayerState.CrouchingHeight : PlayerState.StandingHeight;
            m_Placeholder.Scale = new Vector3(1, height / PlayerState.StandingHeight, 1);
            m_Placeholder.Visible = m_Object is null;
            return;
        }

        if (m_Aim is not null)
        {
            m_Aim.Pitch = player.Pitch;
            m_Aim.Flinch = m_Flinch;
        }

        if (m_Hold is not null)
        {
            m_Hold.Reloading = player.Reloading;
            m_Hold.ReloadTime = reloadTime;
            m_Hold.Strength = m_ThrowFor <= 0 ? 1 : 0;
            m_Hold.Active = m_Role != FigureRole.Legs;
        }

        m_Flinch = Mathf.Max(0, m_Flinch - (delta / FlinchSeconds));
        m_ThrowFor = Math.Max(0, m_ThrowFor - delta);
        var flat = new Vector2(m_Velocity.X, m_Velocity.Z);
        float speed = flat.Length();
        bool inAir = Mathf.Abs(m_Velocity.Y) > 1.2f && speed < 12;
        string clip = player.Crouching ? speed > 0.4f ? "crouch_walk" : "crouch" : inAir ? "jump" : speed > RunFrom ? "run" : speed > 0.4f ? "walk" : "idle";

        // Sideways steps: turn the legs into the direction of the movement, at most 60 degrees, and walk backwards if needed.
        float wantedTurn = 0;
        float direction = 1;
        if (m_ClipSpeeds.ContainsKey(clip))
        {
            Vector2 local = flat.Rotated(player.Yaw);
            float angle = Mathf.Atan2(-local.X, -local.Y);
            if (Mathf.Abs(angle) > 1.75f)
            {
                direction = -1;
                angle = Mathf.Wrap(angle + Mathf.Pi, -Mathf.Pi, Mathf.Pi);
            }

            wantedTurn = Mathf.Clamp(angle, -1.05f, 1.05f);
        }

        m_LegTurn = Mathf.Lerp(m_LegTurn, wantedTurn, 1 - Mathf.Exp(-10 * delta));
        if (m_Life is not null)
        {
            m_Life.GroundBelow = GroundBelow;
            m_Life.Follow(this, player.Yaw, m_Velocity, m_ClipSpeeds.ContainsKey(clip), clip == "jump", delta);
        }

        if (m_Aim is not null)
        {
            m_Aim.LegTurn = m_LegTurn + (m_Life?.FeetTurn ?? 0);
        }

        float rate = m_ClipSpeeds.TryGetValue(clip, out float natural) ? Mathf.Clamp(speed / natural, 0.5f, 2.2f) * direction : 1;
        Play(m_Legs, clip, 0.16, rate);
        if (m_ThrowFor > 0)
        {
            return;
        }

        // Characters of older mods do not have the poses for pairs, compact weapons and blades.
        string hold = slot == BladeSlot ? "hold_melee" : HeldWeapon?.LeftMuzzle is not null ? "hold_dual" : !longWeapon ? "hold_short" : HeldWeapon?.SupportHand is { Z: > -CompactReach } ? "hold_compact" : "hold_long";
        if (m_Aim is not null)
        {
            m_Aim.Upright = Mathf.Lerp(m_Aim.Upright, hold is "hold_long" or "hold_compact" ? 0 : 1, 1 - Mathf.Exp(-10 * delta));
        }

        Play(m_Upper, m_Upper?.HasAnimation(NameOf(hold)) == true ? hold : longWeapon ? "hold_long" : "hold_short", 0.2, 1);
    }

    /// <summary>
    /// The engine would make a name out of every text again. For all figures in every picture these are thousands in a second, and
    /// cleaning them up stops the game for a moment.
    /// </summary>
    private static StringName NameOf(string clip) => m_ClipNames.TryGetValue(clip, out StringName? name) ? name : m_ClipNames[clip] = clip;

    private static void Play(AnimationPlayer? player, string clip, double blend, float speed)
    {
        if (player is null || !player.HasAnimation(NameOf(clip)))
        {
            return;
        }

        if (player.AssignedAnimation != clip)
        {
            player.Play(NameOf(clip), blend);
        }

        player.SpeedScale = speed;
    }

    private void UpdateVelocity(Vector3 position, float delta)
    {
        Vector3 way = position - m_LastPosition;
        // Larger jumps are a new start and not a movement.
        Vector3 velocity = way.Length() > 2 ? Vector3.Zero : way / Mathf.Max(delta, 0.001f);
        m_Velocity = m_Velocity.Lerp(velocity, 1 - Mathf.Exp(-14 * delta));
    }

    private void BuildPlaceholder()
    {
        var material = new StandardMaterial3D { Roughness = 0.85f };
        m_TeamMaterials = [material];
        m_Placeholder = new Node3D();
        m_Placeholder.AddChild(new MeshInstance3D
        {
            Mesh = new CapsuleMesh { Radius = 0.3f, Height = PlayerState.StandingHeight },
            Position = new Vector3(0, PlayerState.StandingHeight / 2, 0),
            MaterialOverride = material,
        });
        m_Hand.Transform = new Transform3D(Basis.Identity, new Vector3(0.25f, 1.3f, -0.3f));
        m_Placeholder.AddChild(m_Hand);
        AddChild(m_Placeholder);
    }

    /// <summary>The player has died: the figure falls and stays as it is afterwards. Returns the length of the movement in seconds.</summary>
    /// <param name="keepsWeapon">False if the weapon lies on the ground by itself.</param>
    public float Fall(FallStyle style, float speed, bool keepsWeapon)
    {
        Lives = false;
        ShowDisguise(null);
        Wear([]);
        Visible = true;
        m_Name.Visible = false;
        m_Hand.Visible = keepsWeapon;
        LayShieldDown(keepsWeapon);
        if (m_Aim is not null)
        {
            m_Aim.Active = false;
        }

        if (m_Life is not null)
        {
            m_Life.Active = false;
        }

        if (m_Hold is not null)
        {
            m_Hold.Active = false;
        }

        string clip = m_Deaths[(int)style];
        clip = m_Legs?.HasAnimation(clip) == true ? clip : m_Deaths[0];
        if (m_Legs is null || !m_Legs.HasAnimation(clip))
        {
            return 0;
        }

        Play(m_Legs, clip, 0.1, speed);
        Play(m_Upper, clip, 0.1, speed);
        return (float)m_Legs.GetAnimation(clip).Length / speed;
    }

    /// <summary>False for characters of mods that can only fall forwards.</summary>
    public bool CanFall(FallStyle style) => m_Legs is null || m_Legs.HasAnimation(m_Deaths[(int)style]);

    /// <summary>Nothing moves any more, so nothing has to be calculated.</summary>
    public void Freeze()
    {
        if (m_Model is not null)
        {
            m_Model.ProcessMode = ProcessModeEnum.Disabled;
        }
    }

    /// <summary>Whether a point is in the upper body, or so close to it that it would fill the picture of a camera there.</summary>
    public bool Surrounds(Vector3 point)
    {
        const float rough = 2.5f, close = 0.5f;
        if (m_Model is null || !IsInsideTree() || GlobalPosition.DistanceSquaredTo(point) > rough * rough)
        {
            return false;
        }

        m_Bones ??= ModAssets.FindAll<Skeleton3D>(m_Model).FirstOrDefault();
        if (m_Bones is not Skeleton3D skeleton)
        {
            return false;
        }

        foreach (string name in m_UpperBody)
        {
            int bone = skeleton.FindBone(name);
            if (bone >= 0 && (skeleton.GlobalTransform * skeleton.GetBoneGlobalPose(bone).Origin).DistanceSquaredTo(point) < close * close)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>From now on only the shadow is left.</summary>
    public void Conceal() => ForEachPart(part => part.CastShadow = GeometryInstance3D.ShadowCastingSetting.ShadowsOnly);

    /// <summary>Something that was only a shadow can be seen from now on.</summary>
    public void Reveal() => ForEachPart(part =>
    {
        part.CastShadow = GeometryInstance3D.ShadowCastingSetting.On;
        part.Layers = LayersOf(part);
    });

    /// <summary>Blood on the clothes where a bullet has hit. It moves with the body.</summary>
    /// <param name="direction">Where the bullet went.</param>
    public void AddStain(HitZone zone, Vector3 point, Vector3 direction, float size, int limit)
    {
        // The Compatibility renderer cannot draw it.
        if (m_Model is null || m_Object is not null || !IsInsideTree() || RenderingServer.GetCurrentRenderingMethod() == "gl_compatibility"
            || ModAssets.FindAll<Skeleton3D>(m_Model).FirstOrDefault() is not Skeleton3D skeleton)
        {
            return;
        }

        string bone = zone switch { HitZone.Head => "head", HitZone.Stomach => "spine", HitZone.Legs => "hips", _ => "chest" };
        if (skeleton.FindBone(bone) < 0)
        {
            return;
        }

        if (m_Stains.Count >= Math.Min(limit, MaxStains))
        {
            m_Stains[0].GetParent().QueueFree();
            m_Stains.RemoveAt(0);
        }

        var place = new BoneAttachment3D { BoneName = bone };
        skeleton.AddChild(place);
        var stain = new Decal
        {
            TextureAlbedo = MarkPictures.Splashes[GD.Randi() % (uint)MarkPictures.Splashes.Length],
            Modulate = Impacts.BloodTone(),
            Size = new Vector3(size, 0.3f, size),
            UpperFade = 0.1f,
            LowerFade = 0.1f,
            NormalFade = 0.2f,
            CullMask = WorldView.FigureLayer,
            DistanceFadeEnabled = true,
            DistanceFadeBegin = 25,
            DistanceFadeLength = 8,
        };
        place.AddChild(stain);
        // A decal is projected along its negative Y axis.
        Vector3 up = -direction;
        Vector3 side = up.Cross(Mathf.Abs(up.Y) > 0.9f ? Vector3.Right : Vector3.Up).Normalized();
        // The new attachment only moves to its bone with the next frame, so the place on the bone is calculated here.
        Transform3D bonePlace = skeleton.GlobalTransform * skeleton.GetBoneGlobalPose(skeleton.FindBone(bone));
        stain.Transform = bonePlace.AffineInverse() * new Transform3D(new Basis(side, up, side.Cross(up)), point);
        m_Stains.Add(stain);
    }

    private void ApplyRole()
    {
        if (m_Role == FigureRole.Other)
        {
            ForEachPart(part => part.Layers = LayersOf(part));
        }
        else if (m_Role == FigureRole.Shadow)
        {
            // On a layer of their own, because the own torch must not meet the own body.
            ForEachPart(part => (part.CastShadow, part.Layers) = (GeometryInstance3D.ShadowCastingSetting.ShadowsOnly, WorldView.FigureLayer));
        }
        else
        {
            m_Hand.Visible = false;
            m_Shield?.Hide();
            if (m_Aim is not null)
            {
                m_Aim.OnlyLegs = true;
            }

            ForEachPart(part =>
            {
                part.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
                part.Layers = WorldView.ViewLayer;
            });
        }
    }

    /// <summary>What lamps leave out for their shadows stays left out.</summary>
    private static uint LayersOf(GeometryInstance3D part) => (part.Layers == WorldView.MovingLayer ? WorldView.MovingLayer : WorldView.WorldLayer) | WorldView.FigureLayer;

    private void ForEachPart(Action<GeometryInstance3D> change)
    {
        foreach (MeshInstance3D part in ModAssets.FindAll<MeshInstance3D>(this).Where(part => part.Layers != WorldView.LampLayer))
        {
            change(part);
        }
    }
}

/// <summary>Bends the upper body up and down with the view and turns the legs into the walking direction.</summary>
public sealed partial class AimModifier : SkeletonModifier3D
{
    public float Pitch { get; set; }
    public float LegTurn { get; set; }

    /// <summary>1 right after a hit, 0 when it is over.</summary>
    public float Flinch { get; set; }

    /// <summary>1 without a stock at the cheek: the neck stands straighter, and the eyes keep their direction.</summary>
    public float Upright { get; set; }

    private const float NeckBack = 0.3f;

    /// <summary>Everything above the hips shrinks to a point. The clothes close the gap.</summary>
    public bool OnlyLegs { get; set; }

    public override void _ProcessModificationWithDelta(double delta)
    {
        Skeleton3D skeleton = GetSkeleton();
        Turn(skeleton, "hips", new Basis(Vector3.Up, LegTurn));
        if (OnlyLegs)
        {
            int spine = skeleton.FindBone("spine");
            Transform3D pose = skeleton.GetBoneGlobalPose(spine);
            skeleton.SetBoneGlobalPose(spine, new Transform3D(pose.Basis.Scaled(Vector3.One * 0.001f), pose.Origin));
            return;
        }

        Turn(skeleton, "spine", new Basis(Vector3.Right, Pitch * 0.35f) * new Basis(Vector3.Up, -LegTurn));
        Turn(skeleton, "chest", new Basis(Vector3.Right, (Pitch * 0.65f) + (Flinch * 0.12f)) * new Basis(Vector3.Up, Flinch * 0.1f));
        Turn(skeleton, "neck", new Basis(Vector3.Right, Upright * NeckBack));
        Turn(skeleton, "head", new Basis(Vector3.Right, (Pitch * -0.2f) + (Flinch * 0.16f) - (Upright * NeckBack)));
    }

    private static void Turn(Skeleton3D skeleton, string name, Basis turn)
    {
        int bone = skeleton.FindBone(name);
        if (bone >= 0)
        {
            Transform3D pose = skeleton.GetBoneGlobalPose(bone);
            skeleton.SetBoneGlobalPose(bone, new Transform3D(turn * pose.Basis, pose.Origin));
        }
    }
}
