using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SubnetZero.Core;
using SubnetZero.ModApi;
using Aabb = Godot.Aabb;

namespace SubnetZero.Game;

/// <summary>
/// A weapon in somebody's hands. The origin is the grip, the barrel points along -Z.
/// Moves the parts that move by themselves: bolt or slide, drum, barrels. All of them are optional nodes of the model.
/// </summary>
public sealed partial class WeaponModel : Node3D
{
    private const float LongAgo = 100;
    private const float KickMeters = 0.028f;
    private const float SelfCycleSeconds = 0.085f;
    private const float FastestSpin = 34;

    private readonly Weapon m_Weapon;
    private readonly Node3D? m_Model;
    private readonly Transform3D m_ModelPlace;
    private readonly MovingPart? m_Bolt;
    private readonly MovingPart? m_Pump;
    private readonly MovingPart? m_Lever;
    private readonly Node3D? m_Rounds;
    private readonly Node3D? m_Follower;
    private readonly MovingPart? m_Cylinder;
    private readonly MovingPart? m_Barrels;
    private readonly MovingPart? m_Spinning;
    private readonly MovingPart? m_Round;
    private readonly MovingPart? m_Cover;
    private float m_SinceShot = LongAgo;
    private float m_Turned;
    private readonly List<Node3D> m_Loaded = [];

    /// <summary>Dark ends of the chambers of barrels that fold down, and the cartridges in the drum of a revolver. They belong to the model and cannot be taken out of it.</summary>
    private readonly List<MeshInstance3D> m_Empty = [];
    private readonly List<(MeshInstance3D Mesh, int Surface, Material? Before)> m_Darkened = [];
    private float m_SpinAngle;
    private bool m_LeftTurn;

    public WeaponModel(ModAssets assets, Weapon weapon, SkinInfo? skin)
    {
        m_Weapon = weapon;
        bool small = weapon.Slot != 1;
        m_Model = assets.CreateModel(weapon.Model);
        if (m_Model is null)
        {
            // Mods without a model still get something visible.
            float length = weapon.Slot switch { 1 => 0.7f, 2 => 0.22f, _ => 0.3f };
            AddChild(new MeshInstance3D
            {
                Mesh = new BoxMesh { Size = new Vector3(0.04f, 0.07f, length) },
                Position = new Vector3(0, 0.03f, -length / 3),
                MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.25f, 0.25f, 0.27f), Roughness = 0.5f },
            });
            Muzzle = new Vector3(0, 0.04f, -length * 0.85f);
        }
        else
        {
            AddChild(m_Model);
            m_ModelPlace = m_Model.Transform;
            assets.ApplySkin(m_Model, skin);
            Muzzle = PositionOf("muzzle") ?? new Vector3(0, 0.05f, -0.5f);
            SupportHand = PositionOf("support_hand");
            LeftMuzzle = PositionOf("muzzle_left");
            m_Bolt = PartOf("bolt");
            m_Pump = PartOf("pump");
            m_Lever = PartOf("lever");
            m_Cylinder = PartOf("cylinder");
            if (m_Cylinder is not null && weapon.ReloadStyle == ReloadStyle.Shells)
            {
                LoadDrum(m_Cylinder);
            }

            m_Barrels = PartOf("barrels");
            if (m_Barrels is not null && weapon.ReloadStyle == ReloadStyle.Break)
            {
                CoverBarrels(m_Barrels, Math.Clamp((int)weapon.Magazine, 1, 2));
            }

            m_Spinning = PartOf("spinning");
            m_Round = PartOf("round");
            m_Cover = PartOf("cover");
            Magazine = PartOf("magazine");
            m_Rounds = m_Model.FindChild("rounds", true, false) as Node3D;
            m_Follower = m_Model.FindChild("follower", true, false) as Node3D;
            HasRounds = true;
        }

        Aabb whole = m_Model is null ? new Aabb(new Vector3(0, 0, -0.5f), new Vector3(0, 0.07f, 0.55f)) : BoundsOf(m_Model);
        Stock = whole.End.Z;
        float top = whole.End.Y;
        Sight = weapon.Aim?.Sight is { Length: 3 } sight ? new Vector3(sight[0], sight[1], sight[2])
            : PositionOf("sight") ?? new Vector3(Muzzle.X, Mathf.Max(top, Muzzle.Y) + 0.004f, small ? 0.03f : 0.05f);
        EjectPoint = PositionOf("eject") ?? (small ? new Vector3(0.014f, 0.057f, -0.03f) : new Vector3(0.024f, 0.057f, -0.05f));
        if (Magazine is null && weapon.Magazine > 0 && !weapon.IsGrenade && weapon.ReloadStyle is ReloadStyle.Magazine or ReloadStyle.Belt)
        {
            Magazine = GeneratedMagazine(small);
        }
    }

    public Vector3 Muzzle { get; }

    /// <summary>Only for a pair of weapons, one in each hand. They fire in turns.</summary>
    public Vector3? LeftMuzzle { get; }

    /// <summary>Where the second hand holds the weapon, or null for weapons held with one hand.</summary>
    public Vector3? SupportHand { get; }

    /// <summary>The eye looks through this point while aiming.</summary>
    public Vector3 Sight { get; }

    /// <summary>From the grip to the end of the stock.</summary>
    public float Stock { get; }

    /// <summary>Where empty cases leave the weapon.</summary>
    public Vector3 EjectPoint { get; }

    /// <summary>Null for weapons that have nothing to change. Without a node in the model it is a simple shape that only shows while it is outside.</summary>
    public MovingPart? Magazine { get; }

    public MovingPart? Cylinder => m_Cylinder;
    public MovingPart? Barrels => m_Barrels;

    /// <summary>Distance of the chambers of a drum from its axis.</summary>
    public const float ChamberDistance = 0.0335f;

    /// <summary>Two barrels side by side: from their middle to the axis of each, and the size of the end of a shell.</summary>
    public const float BarrelSide = 0.0128f;
    private const float BarrelEnd = 0.012f;

    /// <summary>Material of the cartridges that are part of a drum.</summary>
    private const string Brass = "brass";

    /// <summary>Whether <see cref="ShowChambers"/> has something to show.</summary>
    public bool HasChambers => m_Loaded.Count > 0;

    /// <summary>A drum that gets its grenades one after another: how many are in it. The next empty chamber is always at the top.</summary>
    /// <param name="turning">Share of the way to the next chamber.</param>
    public void ShowChambers(int loaded, float turning)
    {
        m_Turned = Mathf.Tau / 6 * (loaded + turning);
        for (int i = 0; i < m_Loaded.Count; i++)
        {
            m_Loaded[i].Visible = i < loaded;
        }
    }

    /// <summary>Barrels that fold down: whether the one from the left with this number has neither a cartridge nor a case in it.</summary>
    public void EmptyBarrel(int index, bool isEmpty)
    {
        if (index < m_Empty.Count)
        {
            m_Empty[index].Visible = isEmpty;
        }
    }

    /// <summary>The drum of a revolver: all its cases have fallen out.</summary>
    public bool IsDrumEmpty
    {
        get;
        set
        {
            if (field == value)
            {
                return;
            }

            field = value;
            if (!value)
            {
                m_Darkened.ForEach(part => part.Mesh.SetSurfaceOverrideMaterial(part.Surface, part.Before));
                m_Darkened.Clear();
            }
            else if (m_Cylinder is not null)
            {
                IEnumerable<MeshInstance3D> meshes = ModAssets.FindAll<MeshInstance3D>(m_Cylinder.Node);
                foreach (MeshInstance3D mesh in m_Cylinder.Node is MeshInstance3D self ? meshes.Prepend(self) : meshes)
                {
                    for (int i = 0; i < (mesh.Mesh?.GetSurfaceCount() ?? 0); i++)
                    {
                        if (mesh.Mesh!.SurfaceGetMaterial(i)?.ResourceName == Brass)
                        {
                            m_Darkened.Add((mesh, i, mesh.GetSurfaceOverrideMaterial(i)));
                            mesh.SetSurfaceOverrideMaterial(i, Hollow());
                        }
                    }
                }
            }
        }
    }

    /// <summary>So little light comes back out of a barrel that its end is simply dark.</summary>
    private static StandardMaterial3D Hollow() => new() { AlbedoColor = new Color(0.004f, 0.004f, 0.005f), Roughness = 1, MetallicSpecular = 0 };

    private void CoverBarrels(MovingPart barrels, int count)
    {
        StandardMaterial3D dark = Hollow();
        for (int i = 0; i < count; i++)
        {
            var end = new MeshInstance3D
            {
                Mesh = new CylinderMesh { TopRadius = BarrelEnd, BottomRadius = BarrelEnd, Height = 0.0008f, RadialSegments = 24, Rings = 1 },
                MaterialOverride = dark,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                Rotation = new Vector3(Mathf.Pi / 2, 0, 0),
                Position = PlaceOf(barrels.Node).AffineInverse() * new Vector3(count == 1 ? 0 : i == 0 ? -BarrelSide : BarrelSide, Muzzle.Y, barrels.Bounds.End.Z),
                Visible = false,
            };
            barrels.Node.AddChild(end);
            m_Empty.Add(end);
        }
    }

    private void LoadDrum(MovingPart drum)
    {
        Vector3 rear = drum.Bounds.GetCenter() + new Vector3(0, 0, drum.Bounds.Size.Z / 2);
        for (int i = 0; i < 6; i++)
        {
            Node3D grenade = LooseParts.CreateGrenade();
            float angle = (Mathf.Pi / 2) - (i * Mathf.Tau / 6);
            // The rim of its case lies at the rear end of the chamber.
            grenade.Position = rear + new Vector3(Mathf.Cos(angle) * ChamberDistance, Mathf.Sin(angle) * ChamberDistance, -LooseParts.GrenadeLength / 2);
            grenade.Rotation = new Vector3(-Mathf.Pi / 2, 0, 0);
            drum.Node.AddChild(grenade);
            m_Loaded.Add(grenade);
        }
    }

    /// <summary>Whether cartridges lie in the magazine. Without them the plate below them has come up to its opening.</summary>
    public bool HasRounds
    {
        get;
        set
        {
            field = value;
            m_Rounds?.Visible = value;
            m_Follower?.Visible = !value;
        }
    }

    /// <summary>The thing in the barrel of weapons that show it, for example the bolt of a crossbow.</summary>
    public MovingPart? Round => m_Round;

    /// <summary>Lid over the belt of a machine gun.</summary>
    public MovingPart? Cover => m_Cover;

    /// <summary>What the hand has to pull before the next shot.</summary>
    public MovingPart? Handle => m_Pump ?? m_Lever ?? m_Bolt;

    /// <summary>The model itself, without hands and additions.</summary>
    public Node3D? Body => m_Model;

    /// <summary>How the model has moved away from its rest, for example during a trick.</summary>
    public Transform3D BodyPlace => m_Model is null ? Transform3D.Identity : m_Model.Transform * m_ModelPlace.AffineInverse();

    /// <summary>In the first person the whole weapon already moves with the arms.</summary>
    public bool KicksItself { get; set; } = true;

    /// <summary>Moves the weapon without the hands, for tricks.</summary>
    public Transform3D Trick
    {
        set
        {
            if (m_Model is not null)
            {
                m_Model.Transform = value * m_ModelPlace;
            }
        }
    }

    /// <summary>0 to 1, how far a hand pulls the handle, for reloading.</summary>
    public float PulledByHand { get; set; }

    /// <summary>A pistol without ammunition stays open.</summary>
    public bool HeldOpen { get; set; }

    /// <summary>0 to 1: the drum swings out or the barrels fold down.</summary>
    public float Opened { get; set; }

    /// <summary>0 to 1: the lid over the belt stands up.</summary>
    public float CoverOpened { get; set; }

    /// <summary>0 to 1, speed of turning barrels.</summary>
    public float Spin { get; set; }

    /// <summary>0 to 1, how far the handle is back at the moment, whatever moves it.</summary>
    public float Pull { get; private set; }

    public bool CyclesByHand => m_Weapon.Cycle is WeaponCycle.Pump or WeaponCycle.Bolt or WeaponCycle.Lever;

    private float ShotSeconds => 60 / m_Weapon.FireRateRpm;

    private float CycleStart => Mathf.Min(0.2f, ShotSeconds * 0.25f);

    private float CycleSeconds => Mathf.Min(0.55f, ShotSeconds * 0.6f);

    /// <summary>Time from the shot until the empty case comes out.</summary>
    public float EjectDelay => CyclesByHand ? CycleStart + (CycleSeconds * 0.4f) : 0.012f;

    /// <summary>0 to 1, how close the hand has to be to a handle that is worked between two shots. It gets there before the handle moves.</summary>
    public float Reach
    {
        get
        {
            float lead = Mathf.Min(0.14f, CycleStart * 0.8f);
            float end = CycleStart + CycleSeconds;
            return m_SinceShot >= end + 0.2f ? 0 : Mathf.SmoothStep(CycleStart - lead, CycleStart, m_SinceShot) * (1 - Mathf.SmoothStep(end, end + 0.2f, m_SinceShot));
        }
    }

    /// <summary>How the handle has moved away from its rest when it is pulled this far.</summary>
    public Transform3D HandleOffset(float pull)
    {
        if (m_Weapon.Cycle == WeaponCycle.Bolt)
        {
            // First up, then back.
            float up = Mathf.Clamp(pull / 0.3f, 0, 1);
            float back = Mathf.Clamp((pull - 0.3f) / 0.7f, 0, 1);
            return MovingPart.Turned(new Vector3(0, Muzzle.Y, 0), Vector3.Back, up, new Vector3(0, 0, back * 0.075f));
        }

        // A lever hangs at its upper front end.
        return m_Pump is not null ? new Transform3D(Basis.Identity, new Vector3(0, 0, pull * 0.085f))
            : m_Lever is not null ? MovingPart.Turned(new Vector3(0, m_Lever.Bounds.End.Y, m_Lever.Bounds.Position.Z), Vector3.Right, pull * 0.75f, Vector3.Zero)
            : new Transform3D(Basis.Identity, new Vector3(0, 0, pull * (m_Weapon.Slot == 2 ? 0.03f : 0.045f)));
    }

    /// <summary>The same for barrels that fold down.</summary>
    public Transform3D BarrelsOffset(float opened) => m_Barrels is null ? Transform3D.Identity
        : MovingPart.Turned(new Vector3(0, m_Barrels.Bounds.Position.Y + 0.01f, m_Barrels.Bounds.End.Z - 0.035f), Vector3.Right, -0.55f * opened, Vector3.Zero);

    /// <summary>The same for the lid, which has its hinge at the front.</summary>
    public Transform3D CoverOffset(float opened) => m_Cover is null ? Transform3D.Identity
        : MovingPart.Turned(new Vector3(0, m_Cover.Bounds.Position.Y + 0.005f, m_Cover.Bounds.Position.Z), Vector3.Right, -1.15f * opened, Vector3.Zero);

    /// <summary>The muzzle of the next shot.</summary>
    public Vector3 NextMuzzle()
    {
        m_LeftTurn = !m_LeftTurn;
        return !m_LeftTurn && LeftMuzzle is Vector3 left ? left : Muzzle;
    }

    /// <summary>Starts everything that moves with a shot.</summary>
    public void Shoot()
    {
        m_SinceShot = 0;
        m_Turned = Mathf.PosMod(m_Turned + (Mathf.Tau / 6), Mathf.Tau);
    }

    public override void _Process(double delta)
    {
        m_SinceShot = Mathf.Min(m_SinceShot + (float)delta, LongAgo);
        float shot = m_Weapon.Cycle == WeaponCycle.None ? 0
            : CyclesByHand ? BackAndForth((m_SinceShot - CycleStart) / CycleSeconds)
            : BackAndForth(m_SinceShot / Mathf.Min(SelfCycleSeconds, ShotSeconds * 0.85f));
        Pull = Mathf.Max(Mathf.Max(shot, PulledByHand), HeldOpen ? 0.9f : 0);
        (m_Weapon.Cycle == WeaponCycle.Bolt ? m_Bolt : Handle)?.Place(HandleOffset(Pull));
        if (m_Bolt is not null && Handle != m_Bolt)
        {
            m_Bolt.Move(new Vector3(0, 0, Pull * 0.045f));
        }

        m_Cover?.Place(CoverOffset(CoverOpened));
        if (m_Cylinder is not null)
        {
            float turn = m_Turned - (Mathf.Tau / 6 * (1 - Mathf.Clamp(m_SinceShot / 0.12f, 0, 1)));
            float side = m_Cylinder.Bounds.Size.X * 0.85f;
            m_Cylinder.Turn(m_Cylinder.Bounds.GetCenter(), Vector3.Back, turn, new Vector3(-side, -side * 0.3f, 0) * Opened);
        }

        m_Barrels?.Place(BarrelsOffset(Opened));
        // Nobody tells how fast the barrels of the others turn, but while they shoot they do.
        float spin = Mathf.Max(Spin, KicksItself ? Mathf.Clamp(1.2f - (m_SinceShot * 1.5f), 0, 1) : 0);
        if (m_Spinning is not null && spin > 0)
        {
            m_SpinAngle = Mathf.PosMod(m_SpinAngle + (spin * FastestSpin * (float)delta), Mathf.Tau);
            m_Spinning.Turn(m_Spinning.Bounds.GetCenter(), Vector3.Back, m_SpinAngle, Vector3.Zero);
        }

        if (m_Model is not null)
        {
            float kick = KicksItself ? Mathf.Exp(-m_SinceShot * 14) : 0;
            m_Model.Position = new Vector3(0, 0, kick * KickMeters);
            m_Model.Rotation = new Vector3(kick * 0.05f, 0, 0);
        }
    }

    /// <summary>0 at both ends, 1 in the middle.</summary>
    private static float BackAndForth(float share) =>
        share is <= 0 or >= 1 ? 0 : share < 0.4f ? Mathf.SmoothStep(0, 1, share / 0.4f) : share < 0.5f ? 1 : Mathf.SmoothStep(0, 1, (1 - share) / 0.5f);

    private MovingPart GeneratedMagazine(bool small)
    {
        var material = new StandardMaterial3D { AlbedoColor = new Color(0.07f, 0.07f, 0.075f), Roughness = 0.55f, Metallic = 0.4f };
        var node = new MeshInstance3D
        {
            Mesh = new BoxMesh { Size = small ? new Vector3(0.02f, 0.1f, 0.036f) : new Vector3(0.024f, 0.15f, 0.056f) },
            MaterialOverride = material,
            Position = small ? new Vector3(0, -0.045f, 0.022f) : new Vector3(0, -0.05f, -0.1f),
            Visible = false,
        };
        AddChild(node);
        return new MovingPart(node, node.Transform * node.GetAabb(), isGenerated: true);
    }

    private MovingPart? PartOf(string name) => m_Model?.FindChild(name, true, false) is Node3D node ? new MovingPart(node, BoundsOf(node), isGenerated: false) : null;

    private Vector3? PositionOf(string name) => m_Model?.FindChild(name, true, false) is Node3D anchor ? PlaceOf(anchor).Origin : null;

    private Transform3D PlaceOf(Node3D child)
    {
        Transform3D place = child.Transform;
        for (Node? parent = child.GetParent(); parent is Node3D node && parent != this; parent = parent.GetParent())
        {
            place = node.Transform * place;
        }

        return place;
    }

    /// <summary>Box around all meshes of a part, in the space of the weapon.</summary>
    private Aabb BoundsOf(Node3D part)
    {
        IEnumerable<MeshInstance3D> meshes = ModAssets.FindAll<MeshInstance3D>(part);
        List<Aabb> boxes = (part is MeshInstance3D self ? meshes.Prepend(self) : meshes).Select(mesh => PlaceOf(mesh) * mesh.GetAabb()).ToList();
        return boxes.Count == 0 ? new Aabb(PlaceOf(part).Origin, Vector3.Zero) : boxes.Aggregate((a, b) => a.Merge(b));
    }
}

/// <summary>A node of a weapon that moves on its own and always finds back to its place.</summary>
public sealed class MovingPart(Node3D node, Aabb bounds, bool isGenerated)
{
    private readonly Transform3D m_Rest = node.Transform;

    public Node3D Node => node;

    /// <summary>In the space of the weapon, at rest.</summary>
    public Aabb Bounds => bounds;

    public bool IsGenerated => isGenerated;

    /// <summary>How far it is away from its rest, seen from the weapon.</summary>
    public Transform3D Offset => node.Transform * m_Rest.AffineInverse();

    public void Move(Vector3 offset) => node.Transform = new Transform3D(m_Rest.Basis, m_Rest.Origin + offset);

    /// <param name="by">Seen from the weapon.</param>
    public void Place(Transform3D by) => node.Transform = by * m_Rest;

    public void Turn(Vector3 pivot, Vector3 axis, float angle, Vector3 offset) => Place(Turned(pivot, axis, angle, offset));

    public static Transform3D Turned(Vector3 pivot, Vector3 axis, float angle, Vector3 offset)
    {
        var turn = new Basis(axis, angle);
        return new Transform3D(turn, pivot - (turn * pivot) + offset);
    }
}
