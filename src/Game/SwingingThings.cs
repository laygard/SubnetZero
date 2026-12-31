using System;
using System.Collections.Generic;
using Godot;
using SubnetZero.Core;

namespace SubnetZero.Game;

/// <summary>
/// Stiff things of a map that an explosion sets in motion: lamps on chains, clothes on hooks and lines, and the fields of a fence.
/// Pictures and clocks on a wall hang askew afterwards, until the next round.
/// Only things that belong to the map and that nobody can disguise as. The light of a lamp stays where it is.
/// </summary>
public sealed class SwingingThings
{
    /// <param name="Pivot">Where it is held, in the model.</param>
    /// <param name="Push">Tilt in radians right beside an explosion.</param>
    /// <param name="Askew">Hangs on a nail and turns by up to this angle, in radians.</param>
    /// <param name="OneAxis">Hangs on a line or stands in a row, so it only tilts to the front and to the back.</param>
    private sealed record Thing(Node3D Node, Transform3D Rest, Vector3 Pivot, Swing Swing, float Push, bool OneAxis, float Askew = 0)
    {
        public Vector3 Place => Rest * Pivot;
    }

    private readonly List<Thing> m_Things = [];
    private readonly List<(Thing Thing, Vector3 Push, float Wait)> m_Coming = [];

    /// <summary>What lies around somewhere. It does not swing until it is back.</summary>
    private readonly HashSet<Node3D> m_Away = [];

    /// <summary>Something else moves this now, or not any more.</summary>
    public void Hold(Node3D node, bool away)
    {
        if (away ? m_Away.Add(node) : m_Away.Remove(node))
        {
            m_Things.Find(thing => thing.Node == node)?.Swing.Stop();
        }
    }

    public void Clear()
    {
        m_Away.Clear();
        m_Things.Clear();
        m_Coming.Clear();
    }

    public void Add(Node3D node, MapDetail detail)
    {
        float size = detail.Scale;
        Thing? thing = (System.IO.Path.GetFileNameWithoutExtension(detail.Model), detail.Part) switch
        {
            ("lamp_hanging", _) => new Thing(node, node.Transform, new Vector3(0, 1.356f, 0), new Swing(Swing.PaceOf(1.1f * size), 0.55f, 0.5f), 0.75f, false),
            ("chandelier_iron", _) => new Thing(node, node.Transform, new Vector3(0, 1.142f, 0), new Swing(Swing.PaceOf(0.9f * size), 0.5f, 0.35f), 0.5f, false),
            ("fabrics", "line_1" or "line_2") => new Thing(node, node.Transform, Vector3.Zero, new Swing(Swing.PaceOf(0.7f * size), 1.4f, 0.7f), 1.1f, true),
            ("painting", _) => new Thing(node, node.Transform, new Vector3(0, 0.44f, 0), new Swing(9, 3, 0.3f), 0.25f, false, 0.16f),
            ("clock_wall", _) => new Thing(node, node.Transform, new Vector3(0, 0.3f, 0), new Swing(11, 3, 0.45f), 0.3f, false, 0.3f),
            ("site_fence", not "foot") => new Thing(node, node.Transform, Vector3.Zero, new Swing(15, 4.5f, 0.07f), 0.11f, true),
            _ => null,
        };
        if (thing is not null)
        {
            m_Things.Add(thing);
        }
    }

    /// <param name="isFree">Whether nothing is between the explosion and a place.</param>
    public void Explode(Vector3 place, float radius, Func<Vector3, Vector3, bool> isFree)
    {
        float reach = Wind.ReachOf(radius);
        foreach (Thing thing in m_Things)
        {
            Vector3 middle = thing.Node.GlobalTransform * new Vector3(0, thing.Pivot.Y > 0 ? 0.3f : 0.9f * (thing.Push > 0.2f ? -0.5f : 1), 0);
            Vector3 way = middle - place;
            float far = way.Length();
            if (far >= reach)
            {
                continue;
            }

            // Around a corner only a draught is left.
            float power = Mathf.Pow(1 - (far / reach), 1.4f) * (isFree(place, middle) ? 1 : 0.25f);
            m_Coming.Add((thing, way / Mathf.Max(far, 0.2f) * power, far / Wind.MetersPerSecond));
        }
    }

    public void Step(float seconds)
    {
        for (int i = m_Coming.Count - 1; i >= 0; i--)
        {
            (Thing thing, Vector3 push, float wait) = m_Coming[i];
            if (wait > seconds)
            {
                m_Coming[i] = (thing, push, wait - seconds);
                continue;
            }

            m_Coming.RemoveAt(i);
            // As the thing sees it: x to its side, y to its front
            Vector3 own = thing.Rest.Basis.Orthonormalized().Inverse() * push;
            if (thing.Askew > 0)
            {
                // Flat on the wall it can only turn. Which way is chance, and nobody else has to see the same.
                float turn = (GD.Randf() < 0.5f ? -1 : 1) * Mathf.Min(1, push.Length() * 1.6f);
                thing.Swing.Home = new System.Numerics.Vector2(turn * thing.Askew * (float)GD.RandRange(0.5, 1), 0);
                thing.Swing.Push(new System.Numerics.Vector2(turn * thing.Push, 0));
                continue;
            }

            thing.Swing.Push(new System.Numerics.Vector2(thing.OneAxis ? 0 : own.X, own.Z) * thing.Push);
        }

        foreach (Thing thing in m_Things)
        {
            if (thing.Swing.IsResting || m_Away.Contains(thing.Node) || !GodotObject.IsInstanceValid(thing.Node))
            {
                continue;
            }

            thing.Swing.Step(seconds);
            Show(thing);
        }
    }

    /// <summary>For a new round.</summary>
    public void Calm()
    {
        m_Coming.Clear();
        foreach (Thing thing in m_Things)
        {
            thing.Swing.Stop();
            if (GodotObject.IsInstanceValid(thing.Node) && !m_Away.Contains(thing.Node))
            {
                Show(thing);
            }
        }
    }

    private static void Show(Thing thing)
    {
        System.Numerics.Vector2 tilt = thing.Swing.Tilt;
        // Something that hangs moves with its lower end, something that stands with its upper one.
        float hangs = thing.Push > 0.2f ? 1 : -1;
        Basis turn = new Basis(Vector3.Back, tilt.X * hangs) * new Basis(Vector3.Right, -tilt.Y * hangs);
        thing.Node.Transform = tilt == System.Numerics.Vector2.Zero ? thing.Rest : thing.Rest * new Transform3D(turn, thing.Pivot - (turn * thing.Pivot));
    }
}
