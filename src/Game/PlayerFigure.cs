using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SubnetZero.Core;
using SubnetZero.ModApi;
using SubnetZero.Net;

namespace SubnetZero.Game;

/// <summary>Another player: animated model, weapon in the hands, footsteps and the name of friends.</summary>
public sealed partial class PlayerFigure : Node3D
{
    private const string UpperPlayer = "UpperBody";

    /// <summary>If the second hand is closer to the first one than this, the weapon counts as compact.</summary>
    public const float CompactReach = 0.18f;

    private const float StepLength = 2.1f;
    private const float AudibleStepSpeed = 3.2f;
    private const float RunFrom = 2.6f;
    private const double DeadSeconds = 4;
    private const float FlinchSeconds = 0.3f;

    /// <summary>The message about a throw comes when the grenade leaves the hand. The clip starts there.</summary>
    private const double ThrowRelease = 0.42;
    private const double ThrowSeconds = 0.6;

    /// <summary>Only the first one is necessary.</summary>
    private static readonly string[] m_Deaths = ["death", "death_2", "death_3"];

    /// <summary>Speed in meters per second at which the feet do not slide, for each movement clip.</summary>
    private static readonly Dictionary<string, float> m_ClipSpeeds = new() { ["walk"] = 1.42f, ["run"] = 3.71f, ["crouch_walk"] = 1.28f };

    /// <summary>These bones follow the weapon, all others follow the movement.</summary>
    private static readonly string[] m_UpperBones = ["chest", "shoulder", "upper_arm", "lower_arm", "hand", "weapon"];

    private static readonly string[] m_StepSounds =
    [
        "base:assets/sounds/step_1.wav", "base:assets/sounds/step_2.wav", "base:assets/sounds/step_3.wav",
        "base:assets/sounds/step_4.wav", "base:assets/sounds/step_5.wav", "base:assets/sounds/step_6.wav",
    ];

    private readonly ModAssets m_Assets;
    private readonly Label3D m_Name = new() { Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, FontSize = 40, PixelSize = 0.0028f };
    private readonly AudioStreamPlayer3D m_Steps = new() { Stream = SoundBank.Footstep, MaxDistance = 22, UnitSize = 3 };
    private readonly Node3D m_Hand = new();
    private Node3D? m_Model;
    private Node3D? m_Placeholder;
    private Node3D? m_Object;
    private DisguiseMessage? m_Disguise;
    private AnimationPlayer? m_Legs;
    private AnimationPlayer? m_Upper;
    private AimModifier? m_Aim;
    private BlowModifier? m_Blow;
    private List<StandardMaterial3D> m_TeamMaterials = [];
    private Cosmetics? m_Cosmetics;
    private int m_Weapon = -1;
    private Vector3 m_LastPosition;
    private Vector3 m_Velocity;
    private float m_LegTurn;
    private float m_Walked;
    private double m_DeadFor = DeadSeconds;
    private string m_Death = "";
    private float m_Flinch;
    private double m_ThrowFor;

    public PlayerFigure(ModAssets assets)
    {
        m_Assets = assets;
        AddChild(m_Name);
        AddChild(m_Steps);
    }

    /// <summary>The weapon in the hands, null while there is none.</summary>
    public WeaponModel? HeldWeapon => m_Hand.GetChildCount() > 0 ? m_Hand.GetChild(m_Hand.GetChildCount() - 1) as WeaponModel : null;

    public Vector3 NextMuzzle() => HeldWeapon is { } weapon && weapon.IsInsideTree() ? weapon.ToGlobal(weapon.NextMuzzle()) : GlobalPosition + new Vector3(0, 1.4f, 0);

    /// <summary>A stab or a blow with the weapon in the hand.</summary>
    public void ShowBlow(Weapon weapon) => m_Blow?.Start(weapon.Swing, 60 / weapon.FireRateRpm);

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

    public void Show(in PlayerSnapshot player, WeaponCatalog weapons, Cosmetics cosmetics, DisguiseMessage? disguise, string name, bool friend, float delta)
    {
        if (m_Cosmetics != cosmetics)
        {
            m_Cosmetics = cosmetics;
            m_Weapon = -1;
            BuildModel(cosmetics);
        }

        ShowDisguise(disguise);
        m_DeadFor = player.Alive ? 0 : m_DeadFor + delta;
        Visible = m_DeadFor < DeadSeconds;
        Vector3 position = WorldView.ToGodot(player.Position);
        if (player.Alive)
        {
            PlaySteps(position, delta);
            Position = position;
            Rotation = new Vector3(0, player.Yaw, 0);
        }

        UpdateVelocity(position, delta);
        m_LastPosition = position;
        if (m_Weapon != player.Weapon && player.Weapon < weapons.All.Count)
        {
            m_Weapon = player.Weapon;
            foreach (Node old in m_Hand.GetChildren())
            {
                old.QueueFree();
            }

            Weapon weapon = weapons[player.Weapon];
            m_Hand.AddChild(new WeaponModel(m_Assets, weapon, SkinFor(m_Assets.Content, cosmetics, weapon.Id)));
        }

        Animate(player, m_Weapon >= 0 && weapons[(byte)m_Weapon].Slot == 1, delta);

        // Golden ratio steps give well distinguishable colors for any number of players.
        Color color = player.Team != 0 ? WorldView.TeamColor(player.Team) : Color.FromHsv(player.PlayerId * 0.618f % 1f, 0.55f, 0.8f);
        foreach (StandardMaterial3D material in m_TeamMaterials)
        {
            material.AlbedoColor = player.Protected ? color.Lerp(Colors.White, 0.6f) : color;
        }

        float height = disguise?.Size.Y ?? (player.Crouching ? PlayerState.CrouchingHeight : PlayerState.StandingHeight);
        m_Name.Position = new Vector3(0, height + 0.25f, 0);
        m_Name.Text = name;
        // Enemy names would give away hiding places.
        m_Name.Visible = friend && player.Alive;
    }

    /// <summary>An object takes the place of the body and turns with the player.</summary>
    private void ShowDisguise(DisguiseMessage? disguise)
    {
        if (disguise != m_Disguise)
        {
            m_Disguise = disguise;
            m_Object?.QueueFree();
            m_Object = null;
            if (disguise is not null)
            {
                m_Object = m_Assets.CreateModel(disguise.Model) ?? new MeshInstance3D
                {
                    Mesh = new BoxMesh { Size = WorldView.ToGodot(disguise.Size) },
                    Position = new Vector3(0, disguise.Size.Y / 2, 0),
                };
                AddChild(m_Object);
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
        m_Hand.Visible = person && m_ThrowFor <= 0;
    }

    /// <summary>The skin a player has chosen for a weapon or character.</summary>
    public static SkinInfo? SkinFor(ModContent content, Cosmetics cosmetics, string target) => cosmetics.Skins
        .Where(number => number < content.Skins.Count).Select(number => content.Skins[number]).FirstOrDefault(skin => skin.Target == target);

    private void BuildModel(Cosmetics cosmetics)
    {
        m_Hand.GetParent()?.RemoveChild(m_Hand);
        m_Model?.QueueFree();
        m_Placeholder?.QueueFree();
        (m_Model, m_Placeholder, m_Legs, m_Upper, m_Aim, m_Blow) = (null, null, null, null, null, null);
        IReadOnlyList<CharacterInfo> characters = m_Assets.Content.Characters;
        CharacterInfo? character = cosmetics.Character < characters.Count ? characters[cosmetics.Character] : characters.FirstOrDefault();
        m_Model = m_Assets.CreateModel(character?.Model, SplitAnimations);
        if (m_Model is null || ModAssets.FindAll<Skeleton3D>(m_Model).FirstOrDefault() is not Skeleton3D skeleton)
        {
            BuildPlaceholder();
            return;
        }

        AddChild(m_Model);
        m_Assets.ApplySkin(m_Model, SkinFor(m_Assets.Content, cosmetics, character!.Id));
        m_TeamMaterials = ModAssets.OwnMaterials(m_Model, character.TeamMaterials);
        m_Upper = m_Model.FindChild(UpperPlayer, true, false) as AnimationPlayer;
        m_Legs = ModAssets.FindAll<AnimationPlayer>(m_Model).FirstOrDefault(player => player != m_Upper);
        m_Aim = new AimModifier();
        skeleton.AddChild(m_Aim);
        m_Blow = new BlowModifier();
        skeleton.AddChild(m_Blow);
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
    private static void SplitAnimations(Node3D model)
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

    private void Animate(in PlayerSnapshot player, bool longWeapon, float delta)
    {
        if (m_Placeholder is not null)
        {
            float height = player.Crouching ? PlayerState.CrouchingHeight : PlayerState.StandingHeight;
            m_Placeholder.Scale = new Vector3(1, height / PlayerState.StandingHeight, 1);
            m_Placeholder.Visible = player.Alive && m_Object is null;
            return;
        }

        if (m_Aim is not null)
        {
            m_Aim.Pitch = player.Alive ? player.Pitch : 0;
            m_Aim.Flinch = player.Alive ? m_Flinch : 0;
        }

        m_Flinch = Mathf.Max(0, m_Flinch - (delta / FlinchSeconds));
        m_ThrowFor = Math.Max(0, m_ThrowFor - delta);
        if (!player.Alive)
        {
            m_ThrowFor = 0;
            if (m_Death.Length == 0)
            {
                string[] choice = m_Deaths.Where(name => m_Legs?.HasAnimation(name) == true).ToArray();
                m_Death = choice.Length > 0 ? choice[GD.RandRange(0, choice.Length - 1)] : m_Deaths[0];
            }

            Play(m_Legs, m_Death, 0.1, 1);
            Play(m_Upper, m_Death, 0.1, 1);
            return;
        }

        m_Death = "";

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
        if (m_Aim is not null)
        {
            m_Aim.LegTurn = m_LegTurn;
        }

        float rate = m_ClipSpeeds.TryGetValue(clip, out float natural) ? Mathf.Clamp(speed / natural, 0.5f, 2.2f) * direction : 1;
        Play(m_Legs, clip, 0.16, rate);
        if (m_ThrowFor > 0)
        {
            return;
        }

        // Characters of older mods do not have the poses for pairs and compact weapons.
        string hold = HeldWeapon?.LeftMuzzle is not null ? "hold_dual" : !longWeapon ? "hold_short" : HeldWeapon?.SupportHand is { Z: > -CompactReach } ? "hold_compact" : "hold_long";
        Play(m_Upper, m_Upper?.HasAnimation(hold) == true ? hold : longWeapon ? "hold_long" : "hold_short", 0.2, 1);
    }

    private static void Play(AnimationPlayer? player, string clip, double blend, float speed)
    {
        if (player is null || !player.HasAnimation(clip))
        {
            return;
        }

        if (player.AssignedAnimation != clip)
        {
            player.Play(clip, blend);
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

    private void PlaySteps(Vector3 position, float delta)
    {
        float distance = new Vector2(position.X - m_LastPosition.X, position.Z - m_LastPosition.Z).Length();
        bool audible = distance / Mathf.Max(delta, 0.0001f) > AudibleStepSpeed && distance < 1 && Mathf.Abs(position.Y - m_LastPosition.Y) < 0.05f;
        m_Walked = audible ? m_Walked + distance : m_Walked;
        if (m_Walked >= StepLength)
        {
            m_Walked = 0;
            m_Steps.Stream = m_Assets.AnyOf(m_StepSounds) ?? SoundBank.Footstep;
            m_Steps.PitchScale = 0.94f + (GD.Randf() * 0.12f);
            m_Steps.Play();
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

    public override void _ProcessModificationWithDelta(double delta)
    {
        Skeleton3D skeleton = GetSkeleton();
        Turn(skeleton, "hips", new Basis(Vector3.Up, LegTurn));
        Turn(skeleton, "spine", new Basis(Vector3.Right, Pitch * 0.35f) * new Basis(Vector3.Up, -LegTurn));
        Turn(skeleton, "chest", new Basis(Vector3.Right, (Pitch * 0.65f) + (Flinch * 0.12f)) * new Basis(Vector3.Up, Flinch * 0.1f));
        Turn(skeleton, "head", new Basis(Vector3.Right, (Pitch * -0.2f) + (Flinch * 0.16f)));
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
