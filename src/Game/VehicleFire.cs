using System;
using Godot;
using SubnetZero.Core;

namespace SubnetZero.Game;

/// <summary>
/// Smoke from the engine of a damaged vehicle, flames as soon as it burns, and a thin trail for a while when it has burnt out.
/// It only shows what the server has said, so everybody sees the same stage.
/// </summary>
public sealed partial class VehicleFire : Node3D
{
    /// <summary>The wreck smokes on for so long.</summary>
    private const float AfterSeconds = 25;

    /// <summary>Further away nobody sees single clouds.</summary>
    private const float SeenMeters = 90;

    private readonly Vector3 m_Engine;
    private readonly Func<Vector3, Color> m_Light;
    private readonly AudioStream? m_Sound;
    private readonly PuffCloud m_Smoke = new(EffectMaterials.Smoke, 36, 200) { TopLevel = true };
    private readonly FirePatch?[] m_Flames = new FirePatch?[2];
    private float m_Next;
    private float m_Damage;
    private double m_Burns = -1;
    private Transform3D m_Place = Transform3D.Identity;

    /// <param name="engine">Seen from the model.</param>
    /// <param name="light">Brightness of smoke at a place, with the share of the sun as alpha.</param>
    public VehicleFire(Vector3 engine, Func<Vector3, Color> light, AudioStream? sound)
    {
        (m_Engine, m_Light, m_Sound) = (engine, light, sound);
        AddChild(m_Smoke);
    }

    /// <param name="place">Of the model.</param>
    /// <param name="damage">See <see cref="ThingPiece.Damage"/>.</param>
    /// <param name="burns">Seconds since it caught fire, less than 0 before that.</param>
    /// <returns>True if it has caught fire right now.</returns>
    public bool Show(Transform3D place, float damage, double burns)
    {
        bool starts = burns is >= 0 and < 1 && m_Burns < 0;
        (m_Place, m_Damage, m_Burns) = (place, damage, burns);
        // First the engine, a little later the seats
        ShowFlames(0, m_Engine + (Vector3.Down * 0.12f), 0.62f, 0, m_Sound);
        ShowFlames(1, new Vector3(0, m_Engine.Y * 0.72f, 0), 0.6f, 3.5f, null);
        return starts;
    }

    private void ShowFlames(int index, Vector3 at, float radius, float later, AudioStream? sound)
    {
        float left = (float)(ThingPiece.BurnSeconds - m_Burns);
        if (m_Flames[index] is FirePatch old && !IsInstanceValid(old))
        {
            m_Flames[index] = null;
        }

        if (m_Flames[index] is null && m_Burns >= later && left > 0.5f)
        {
            AddChild(m_Flames[index] = new FirePatch(radius, left, sound, 1.7f));
        }

        // Flames go up, however the vehicle lies.
        if (m_Flames[index] is FirePatch fire)
        {
            fire.GlobalPosition = m_Place * at;
        }
    }

    public override void _Process(double delta)
    {
        m_Next -= (float)delta;
        float after = (float)(m_Burns - ThingPiece.BurnSeconds);
        Vector3 from = m_Place * m_Engine;
        if (m_Next <= 0 && after < AfterSeconds && GetViewport().GetCamera3D() is Camera3D camera && camera.GlobalPosition.DistanceTo(from) < SeenMeters)
        {
            bool burning = m_Burns >= 0 && after < 0;
            float worse = Mathf.Clamp((m_Damage - ThingPiece.SmokesFrom) / (1 - ThingPiece.SmokesFrom), 0, 1);
            // Steam and a little oil at first, black smoke from rubber and paint later
            float bright = burning ? 0.10f : after >= 0 ? 0.28f : Mathf.Lerp(0.75f, 0.28f, worse);
            float thick = burning ? 0.85f : after >= 0 ? 0.35f * (1 - (after / AfterSeconds)) : Mathf.Lerp(0.6f, 0.95f, worse);
            float size = burning ? 0.95f : after >= 0 ? 0.4f : Mathf.Lerp(0.4f, 0.65f, worse);
            Color light = m_Light(from + (Vector3.Up * 1.5f));
            Color tint = new(light.R * bright * 2, light.G * bright * 2, light.B * bright * 2, light.A);
            if (burning && GD.Randf() < 0.35f && m_Burns > 3.5f)
            {
                from = m_Place * new Vector3(0, m_Engine.Y + 0.3f, 0);
            }

            var aside = new Vector3(GD.Randf() - 0.5f, 0, GD.Randf() - 0.5f);
            m_Smoke.Add(new Puff(
                from + (aside * 0.5f) + (Vector3.Up * (burning ? 0.7f : 0.05f)), (aside * 0.3f) + (Vector3.Up * (burning ? 2.2f : 0.9f)), size * (0.8f + (GD.Randf() * 0.4f)), burning ? 2.2f : 2.4f,
                burning ? 3.4f : 2.6f, GD.Randf() * 0.4f, 0.95f, thick, tint, 0, 0.8f, burning ? 1.5f : 0.8f, 0, 0.25f, (GD.Randf() - 0.5f) * 0.6f));
            m_Next = burning ? 0.12f : after >= 0 ? 0.35f : Mathf.Lerp(0.3f, 0.14f, worse);
        }

        if (!m_Smoke.IsOver)
        {
            m_Smoke.Step((float)delta);
        }
    }
}
