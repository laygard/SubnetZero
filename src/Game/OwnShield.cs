using System;
using Godot;
using SubnetZero.Core;
using SubnetZero.Net;

namespace SubnetZero.Game;

/// <summary>The own shield in front of the eyes. A child of the camera, at the place where the others see it as well.</summary>
public sealed partial class OwnShield : Node3D
{
    /// <summary>The pistol looks past the right edge.</summary>
    public static readonly Vector3 WeaponAside = new(0.125f, 0.085f, 0.03f);

    private ShieldModel? m_Model;
    private OwnArms? m_Arms;
    private Weapon? m_Shown;
    private float m_Walked;
    private float m_Shake;

    public ShieldModel? Model => m_Model;

    /// <summary>For the check of the arms.</summary>
    public OwnArms? Arms => m_Arms;

    /// <summary>Returns true if there is a new model.</summary>
    /// <param name="createArms">The hands of the own figure.</param>
    public bool Show(ModAssets assets, Weapon? weapon, Func<Node3D?> createArms)
    {
        if (weapon == m_Shown)
        {
            return false;
        }

        m_Shown = weapon;
        m_Model?.QueueFree();
        m_Arms = null;
        m_Model = weapon is null ? null : new ShieldModel(assets, weapon);
        if (m_Model is null)
        {
            return false;
        }

        AddChild(m_Model);
        if (createArms() is Node3D arms)
        {
            m_Arms = new OwnArms(m_Model, arms);
        }

        return true;
    }

    public void Strike(Weapon weapon)
    {
        if (weapon.Shield is not null)
        {
            m_Model?.Strike();
        }
    }

    public void Hit(System.Numerics.Vector2 point)
    {
        m_Model?.AddMark(point);
        m_Shake = 1;
    }

    /// <param name="pitch">Of the camera.</param>
    /// <param name="alone">Nothing else is in the hands. Otherwise the view of the other weapon shows both arms.</param>
    public void Update(in PlayerState state, in ShieldLook look, float pitch, bool alone, float delta)
    {
        if (m_Model is null)
        {
            return;
        }

        float speed = state.OnGround ? new Vector2(state.Velocity.X, state.Velocity.Z).Length() : 0;
        m_Walked = Mathf.PosMod(m_Walked + (speed * delta * 1.5f), Mathf.Tau);
        m_Shake = Mathf.Max(0, m_Shake - (delta * 6));
        float eye = state.Height - PlayerState.EyeBelowTop;
        m_Model.ShowCracks(look.Cracks);
        m_Model.Place(ShieldPlace.Of(m_Model.Info, default, state.Crouching, 0, state.Pitch, look.Raised), new Vector3(0, eye, 0), new Basis(Vector3.Right, pitch), delta);
        float sway = Mathf.Min(1, speed / 5);
        m_Model.Position += new Vector3(Mathf.Sin(m_Walked) * 0.006f * sway, -Mathf.Abs(Mathf.Cos(m_Walked)) * 0.006f * sway, m_Shake * 0.018f);
        if (m_Arms is not null)
        {
            m_Arms.Show(alone ? m_Model.Hands?.Grip : null, alone || m_Arms.IsStiff ? m_Model.Hands?.Support : null, m_Model.Transform.AffineInverse());
        }
    }
}
