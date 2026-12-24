using Godot;
using SubnetZero.Core;

namespace SubnetZero.Game;

/// <summary>
/// What bored hands do: spin a knife around a finger, throw it up and catch it, twirl a pistol, look at a rifle from both sides
/// and check the chamber. Only for the own eyes, and every shot, blow, reload or look through the sights ends it at once.
/// </summary>
public sealed partial class ViewModel
{
    private const int Tricks = 3;
    private const float NoTrick = -1;

    private float m_PlayAge = NoTrick;
    private int m_Trick;

    public bool IsPlaying => m_PlayAge >= 0;

    /// <summary>Starts the next trick. Each time another one comes.</summary>
    public void Play()
    {
        if (m_Model is null || m_ReloadShare >= 0 || m_Aim > 0.05f || m_Raise > 0.2f || m_Shown is null or { IsGrenade: true })
        {
            return;
        }

        // Another press skips to the next one.
        m_Trick = (m_Trick + 1) % Tricks;
        m_PlayAge = 0;
    }

    private void StopPlaying()
    {
        m_PlayAge = NoTrick;
        if (m_Model is not null)
        {
            m_Model.Trick = Transform3D.Identity;
        }
    }

    private void Fidget(in ViewFrame frame, float delta, ref Vector3 position, ref Vector3 turn)
    {
        if (m_PlayAge < 0 || m_Model is null)
        {
            return;
        }

        Weapon weapon = frame.Weapon;
        bool busy = m_ReloadShare >= 0 || m_Aim > 0.05f || frame.State.CooldownTicks > 0 || frame.State.ReloadTicks > 0 || weapon.IsGrenade;
        bool blade = weapon.Class == WeaponClass.Melee;
        bool pistol = weapon.Slot == 2 && m_Model.LeftMuzzle is null;
        float seconds = blade ? (m_Trick == 0 ? 1.25f : m_Trick == 1 ? 1.15f : 2.4f) : pistol && m_Trick == 1 ? 1.1f : 2.9f;
        m_PlayAge += delta;
        float share = m_PlayAge / seconds;
        if (busy || share >= 1)
        {
            StopPlaying();
            return;
        }

        if (blade && m_Trick == 0)
        {
            Spin(share, 3, ref position, ref turn);
        }
        else if (blade && m_Trick == 1)
        {
            Toss(share, ref position, ref turn);
        }
        else if (pistol && m_Trick == 1)
        {
            // The other hand lets go first.
            MoveLeft(Track(share, (0, m_LeftRest), (0.16f, m_LeftRest + new Vector3(-0.12f, -0.3f, 0.1f)), (0.8f, m_LeftRest + new Vector3(-0.12f, -0.3f, 0.1f)), (1, m_LeftRest)));
            Spin(share, 2, ref position, ref turn);
        }
        else if (!blade && m_Trick == 2)
        {
            CheckChamber(weapon, share, ref position, ref turn);
        }
        else
        {
            // From both sides, slowly enough to see the skin.
            (Vector3 place, Vector3 angles) = Along(share, (0.2f, new(-0.09f, 0.05f, 0.02f), new(0.16f, 0.75f, 0.35f)), (0.46f, new(-0.08f, 0.055f, 0.02f), new(0.2f, 0.85f, 0.42f)), (0.64f, new(-0.05f, 0.04f, 0.05f), new(0.1f, -0.55f, -0.75f)), (0.86f, new(-0.05f, 0.045f, 0.05f), new(0.12f, -0.62f, -0.85f)));
            position += place;
            turn += angles;
        }
    }

    /// <summary>Whole turns around the finger, fast in the middle, and the hand swings along.</summary>
    private void Spin(float share, int turns, ref Vector3 position, ref Vector3 turn)
    {
        float up = Mathf.SmoothStep(0, 0.14f, share) * (1 - Mathf.SmoothStep(0.84f, 1, share));
        position += new Vector3(-0.06f, 0.07f, 0.02f) * up;
        turn += new Vector3(0.12f, 0.35f, 0.1f) * up;
        float round = Mathf.SmoothStep(0.12f, 0.88f, share) * turns * Mathf.Tau;
        position += new Vector3(0, Mathf.Sin(round), Mathf.Cos(round)) * 0.008f * up;
        var finger = new Vector3(0, 0.022f, -0.032f);
        m_Model!.Trick = new Transform3D(new Basis(Vector3.Right, round), finger) * new Transform3D(Basis.Identity, -finger);
    }

    /// <summary>Up into the air with two turns, and back into the hand.</summary>
    private void Toss(float share, ref Vector3 position, ref Vector3 turn)
    {
        const float leaves = 0.2f;
        const float returns = 0.8f;
        (Vector3 place, Vector3 angles) = Along(share, (0.1f, new(-0.05f, -0.03f, 0.02f), new(0.1f, 0.2f, 0)), (leaves, new(-0.06f, 0.09f, 0), new(0.25f, 0.25f, 0)), (0.5f, new(-0.06f, 0.03f, 0.01f), new(0.1f, 0.25f, 0)),
            (returns, new(-0.06f, 0.06f, 0), new(0.1f, 0.25f, 0)), (0.88f, new(-0.05f, -0.02f, 0.01f), new(-0.05f, 0.2f, 0)));
        position += place;
        turn += angles;
        float air = Mathf.Clamp((share - leaves) / (returns - leaves), 0, 1);
        var middle = new Vector3(0, 0.02f, -0.05f);
        // A flying thing: a parabola.
        var way = new Vector3(0, 4 * air * (1 - air) * 0.24f, 0);
        m_Model!.Trick = new Transform3D(new Basis(Vector3.Right, -air * 2 * Mathf.Tau), middle + way) * new Transform3D(Basis.Identity, -middle);
    }

    /// <summary>Tilts the weapon and pulls the handle a little way back.</summary>
    private void CheckChamber(Weapon weapon, float share, ref Vector3 position, ref Vector3 turn)
    {
        (Vector3 place, Vector3 angles) = Along(share, (0.18f, new(-0.07f, 0.05f, 0.03f), new(0.22f, 0.45f, 0.65f)), (0.82f, new(-0.07f, 0.05f, 0.03f), new(0.24f, 0.48f, 0.7f)));
        position += place;
        turn += angles;
        float pull = Mathf.SmoothStep(0.3f, 0.44f, share) * (1 - Mathf.SmoothStep(0.62f, 0.68f, share)) * 0.75f;
        m_Model!.PulledByHand = Mathf.Max(m_Model.PulledByHand, pull);
        if (m_Model.Handle is not { } handle || weapon.Cycle is WeaponCycle.Pump or WeaponCycle.Lever)
        {
            return;
        }

        Vector3 grip = handle.Bounds.GetCenter() + new Vector3(-0.02f, 0.01f, 0);
        MoveLeft(Track(share, (0.08f, m_LeftRest), (0.27f, grip), (0.3f, grip), (0.44f, grip + new Vector3(0, 0, 0.034f)), (0.62f, grip + new Vector3(0, 0, 0.034f)), (0.72f, grip + new Vector3(-0.04f, -0.02f, 0.02f)), (0.9f, m_LeftRest)));
    }
}
