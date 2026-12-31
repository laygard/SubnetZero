using System;
using System.Collections.Generic;
using Godot;

namespace SubnetZero.Game;

/// <summary>One picture of fire or smoke that moves, grows and passes.</summary>
/// <param name="Start">First moment of the moving picture, 0 to 1.</param>
/// <param name="End">Last moment. It is reached fast at first and slower later, as an explosion does.</param>
/// <param name="Drag">How fast the air stops it.</param>
/// <param name="Rise">Meters per second at the end of its life.</param>
/// <param name="Delay">Seconds until it appears.</param>
/// <param name="FadeFrom">Share of its life after which it gets thinner.</param>
/// <param name="FadeTo">Share of its life at which nothing is left to see.</param>
/// <param name="Even">The moving picture runs at the same speed all the time.</param>
public sealed record Puff(
    Vector3 Place, Vector3 Speed, float Size, float Growth, float Seconds, float Start, float End, float Opacity, Color Tint,
    float Glow = 0, float Drag = 3, float Rise = 0.3f, float Delay = 0, float FadeFrom = 0.35f, float Spin = 0, float FadeTo = 1, bool Even = false);

/// <summary>A handful of such pictures at one place, drawn at once and from back to front.</summary>
public sealed partial class PuffCloud : MultiMeshInstance3D
{
    private sealed class Living
    {
        public required Puff Puff;
        public Vector3 Place;
        public Vector3 Speed;
        public float Turn;
        public float Age;
    }

    private static readonly QuadMesh m_Quad = new() { Size = Vector2.One };
    private readonly List<Living> m_Alive = [];
    private readonly int m_Most;

    public PuffCloud(Material material, int most, float reach)
    {
        m_Most = most;
        Multimesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, UseCustomData = true, Mesh = m_Quad, InstanceCount = most, VisibleInstanceCount = 0 };
        MaterialOverride = material;
        CastShadow = ShadowCastingSetting.Off;
        GIMode = GIModeEnum.Disabled;
        CustomAabb = new Aabb(Vector3.One * -reach, Vector3.One * reach * 2);
        Visible = false;
    }

    public bool IsOver => m_Alive.Count == 0;

    public void Clear()
    {
        m_Alive.Clear();
        Visible = false;
    }

    public void Add(Puff puff)
    {
        if (m_Alive.Count == m_Most)
        {
            m_Alive.RemoveAt(0);
        }

        m_Alive.Add(new Living { Puff = puff, Place = puff.Place, Speed = puff.Speed, Turn = GD.Randf() * Mathf.Tau, Age = -puff.Delay });
        Visible = true;
    }

    /// <summary>Moves everything on, also for the first picture.</summary>
    public void Step(float delta)
    {
        for (int i = m_Alive.Count - 1; i >= 0; i--)
        {
            Living one = m_Alive[i];
            one.Age += delta;
            if (one.Age >= one.Puff.Seconds)
            {
                m_Alive.RemoveAt(i);
            }
            else if (one.Age > 0)
            {
                one.Speed *= Mathf.Exp(-one.Puff.Drag * delta);
                one.Place += (one.Speed + (Vector3.Up * one.Puff.Rise * Mathf.Min(1, one.Age * 3))) * delta;
                one.Turn += one.Puff.Spin * delta;
            }
        }

        Visible = m_Alive.Count > 0;
        if (!Visible || !IsInsideTree())
        {
            return;
        }

        Vector3 eye = GetViewport().GetCamera3D() is Camera3D camera ? ToLocal(camera.GlobalPosition) : Vector3.Zero;
        m_Alive.Sort((a, b) => b.Place.DistanceSquaredTo(eye).CompareTo(a.Place.DistanceSquaredTo(eye)));
        int shown = 0;
        foreach (Living one in m_Alive)
        {
            if (one.Age < 0)
            {
                continue;
            }

            Puff puff = one.Puff;
            float share = one.Age / puff.Seconds;
            float quick = 1 - ((1 - share) * (1 - share));
            float size = puff.Size * (1 + (puff.Growth * quick));
            float thickness = puff.Opacity * (1 - Mathf.SmoothStep(puff.FadeFrom, puff.FadeTo, share)) * (puff.Start > 0.3f || puff.Glow == 0 ? Mathf.Min(1, (one.Age + 0.02f) * 14) : 1);
            Multimesh.SetInstanceTransform(shown, new Transform3D(Basis.FromScale(Vector3.One * size), one.Place));
            Multimesh.SetInstanceColor(shown, puff.Tint);
            Multimesh.SetInstanceCustomData(shown, new Color(Mathf.Lerp(puff.Start, puff.End, puff.Even ? share : quick), one.Turn, thickness, puff.Glow));
            shown++;
        }

        Multimesh.VisibleInstanceCount = shown;
    }
}
