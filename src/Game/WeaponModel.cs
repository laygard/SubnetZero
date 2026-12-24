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
    private readonly MovingPart? m_Cylinder;
    private readonly MovingPart? m_Barrels;
    private readonly MovingPart? m_Spinning;
    private readonly MovingPart? m_Round;
    private float m_SinceShot = LongAgo;
    private float m_Turned;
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
            m_Barrels = PartOf("barrels");
            m_Spinning = PartOf("spinning");
            m_Round = PartOf("round");
            Magazine = PartOf("magazine");
        }

        float top = m_Model is null ? 0.07f : BoundsOf(m_Model).End.Y;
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

    /// <summary>Where empty cases leave the weapon.</summary>
    public Vector3 EjectPoint { get; }

    /// <summary>Null for weapons that have nothing to change. Without a node in the model it is a simple shape that only shows while it is outside.</summary>
    public MovingPart? Magazine { get; }

    public MovingPart? Cylinder => m_Cylinder;
    public MovingPart? Barrels => m_Barrels;

    /// <summary>The thing in the barrel of weapons that show it, for example the bolt of a crossbow.</summary>
    public MovingPart? Round => m_Round;

    /// <summary>What the hand has to pull before the next shot.</summary>
    public MovingPart? Handle => m_Pump ?? m_Lever ?? m_Bolt;

    /// <summary>The model itself, without hands and additions.</summary>
    public Node3D? Body => m_Model;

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
        if (m_Weapon.Cycle == WeaponCycle.Bolt)
        {
            // First up, then back.
            float up = Mathf.Clamp(Pull / 0.3f, 0, 1);
            float back = Mathf.Clamp((Pull - 0.3f) / 0.7f, 0, 1);
            m_Bolt?.Turn(new Vector3(0, Muzzle.Y, 0), Vector3.Back, up, new Vector3(0, 0, back * 0.075f));
        }
        else
        {
            m_Bolt?.Move(new Vector3(0, 0, Pull * (m_Weapon.Slot == 2 ? 0.03f : 0.045f)));
        }

        m_Pump?.Move(new Vector3(0, 0, Pull * 0.085f));
        if (m_Lever is not null)
        {
            // It hangs at its upper front end.
            m_Lever.Turn(new Vector3(0, m_Lever.Bounds.End.Y, m_Lever.Bounds.Position.Z), Vector3.Right, Pull * 0.75f, Vector3.Zero);
        }

        if (m_Cylinder is not null)
        {
            float turn = m_Turned - (Mathf.Tau / 6 * (1 - Mathf.Clamp(m_SinceShot / 0.12f, 0, 1)));
            float side = m_Cylinder.Bounds.Size.X * 0.85f;
            m_Cylinder.Turn(m_Cylinder.Bounds.GetCenter(), Vector3.Back, turn, new Vector3(-side, -side * 0.3f, 0) * Opened);
        }

        if (m_Barrels is not null)
        {
            m_Barrels.Turn(new Vector3(0, m_Barrels.Bounds.Position.Y + 0.01f, m_Barrels.Bounds.End.Z - 0.035f), Vector3.Right, -0.55f * Opened, Vector3.Zero);
        }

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

    public void Move(Vector3 offset) => node.Transform = new Transform3D(m_Rest.Basis, m_Rest.Origin + offset);

    public void Turn(Vector3 pivot, Vector3 axis, float angle, Vector3 offset)
    {
        var turn = new Basis(axis, angle);
        node.Transform = new Transform3D(turn * m_Rest.Basis, pivot + (turn * (m_Rest.Origin - pivot)) + offset);
    }
}
