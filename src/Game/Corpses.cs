using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SubnetZero.Core;

namespace SubnetZero.Game;

/// <summary>
/// Players who have fallen. Their figures come here and have nothing to do with the living player any more, who may already be
/// running around again. They are only decoration: nobody can touch them, and the server does not know them.
/// </summary>
public sealed partial class Corpses : Node3D
{
    private const float Gravity = 15;
    private const float SlideSeconds = 0.55f;
    private const float SinkSeconds = 1.6f;
    private const float SinkDepth = 0.5f;

    /// <summary>The own body starts around the camera, so for a moment only its shadow is shown.</summary>
    private const float RevealSeconds = 0.35f;

    private readonly List<Corpse> m_Bodies = [];
    private HashSet<Corpse> m_BeforeReplay = [];

    /// <summary>A body hits the ground, and its middle comes to rest there.</summary>
    public event Action<Vector3>? Landed;
    public event Action<Vector3>? Rested;

    /// <summary>From now on the figure is moved and removed here. It stays in its place in the tree, so its skeleton does not have to be set up again.</summary>
    /// <param name="seconds">How long the body stays, 0 to vanish as soon as it lies.</param>
    /// <param name="own">The own body, which could not be seen until now.</param>
    public void Add(PlayerFigure figure, FallPlan plan, float seconds, int limit, bool keepsWeapon, bool own)
    {
        // The first clip begins with some swaying, a little faster looks better.
        float length = figure.Fall(plan.Style, plan.Style == FallStyle.Forward ? 1.35f : 1.1f, keepsWeapon);
        m_Bodies.Add(new Corpse(figure, plan, length, seconds, own));
        foreach (Corpse old in m_Bodies.Where(body => body.Left > 0).Take(m_Bodies.Count(body => body.Left > 0) - limit).ToList())
        {
            old.Left = 0;
        }
    }

    /// <summary>Where somebody lies, or null if nobody does.</summary>
    public Vector3? NewestPlace => m_Bodies.LastOrDefault()?.Figure.Position;

    /// <summary>Whether somebody falls at a place right now who will vanish afterwards.</summary>
    public bool FallsAt(Vector3 position) => m_Bodies.Any(body => body.Vanishes && new Vector2(body.Start.X - position.X, body.Start.Z - position.Z).Length() < 0.8f);

    /// <summary>Whoever has fallen in the last seconds gets out of sight, because the replay shows how that happens.</summary>
    public void BeginReplay(float seconds)
    {
        m_BeforeReplay = [.. m_Bodies];
        foreach (Corpse body in m_Bodies.Where(body => body.Age < seconds))
        {
            body.Figure.Visible = false;
        }
    }

    /// <summary>Those of the replay vanish, the real ones are back.</summary>
    public void EndReplay()
    {
        foreach (Corpse body in m_Bodies.Where(body => !m_BeforeReplay.Contains(body)).ToList())
        {
            body.Figure.QueueFree();
            m_Bodies.Remove(body);
        }

        m_Bodies.ForEach(body => body.Figure.Visible = true);
        m_BeforeReplay = [];
    }

    public void Clear()
    {
        m_Bodies.ForEach(body => body.Figure.QueueFree());
        m_Bodies.Clear();
    }

    public override void _Process(double delta)
    {
        for (int i = m_Bodies.Count - 1; i >= 0; i--)
        {
            Corpse body = m_Bodies[i];
            if (Move(body, (float)delta))
            {
                body.Figure.QueueFree();
                m_Bodies.RemoveAt(i);
            }
        }
    }

    /// <summary>Returns true if the body is gone.</summary>
    private bool Move(Corpse body, float delta)
    {
        body.Age += delta;
        FallPlan plan = body.Plan;
        ShowUnlessAround(body);
        if (body.IsLying)
        {
            body.Left -= delta;
            if (body.Left > 0)
            {
                return false;
            }

            // Into the ground, that works with every material.
            body.Figure.Position = WorldView.ToGodot(plan.Rest) + (Vector3.Down * SinkDepth * Mathf.Min(1, -body.Left / SinkSeconds));
            return body.Vanishes || body.Left <= -SinkSeconds;
        }

        float slide = 1 - Mathf.Pow(1 - Mathf.Min(1, body.Age / SlideSeconds), 3);
        Vector3 rest = WorldView.ToGodot(plan.Rest);
        float jump = Mathf.Sqrt(2 * Gravity * plan.Hop);
        float height = body.Start.Y + (jump * body.Age) - (Gravity / 2 * body.Age * body.Age);
        bool down = height <= rest.Y;
        // Turns end with the flight, but even without one they take a moment.
        float flight = Mathf.Max(0.7f, jump * 2 / Gravity);
        float share = Mathf.SmoothStep(0, 1, Mathf.Min(1, body.Age / flight));
        float yaw = body.StartYaw + (Mathf.AngleDifference(body.StartYaw, plan.Yaw) * slide) + (plan.Turns * Mathf.Tau * share);
        // Along the ground, once the body starts to lie down.
        float lying = body.Length > 0 ? Mathf.SmoothStep(0.45f, 0.85f, body.Age / body.Length) : 1;
        float tilt = plan.Tilt * lying * (plan.Style == FallStyle.Forward ? 1 : -1);
        Vector3 place = body.Start.Lerp(rest, slide);
        body.Figure.Position = place with { Y = Mathf.Max(height, down ? Mathf.Lerp(Mathf.Min(body.Start.Y, rest.Y), rest.Y, slide) : rest.Y) };
        body.Figure.Basis = new Basis(Vector3.Up, yaw) * new Basis(Vector3.Right, tilt);
        if (!body.HasLanded && down && body.Age > HitTime(plan.Style) * body.Length)
        {
            body.HasLanded = true;
            Landed?.Invoke(body.Figure.Position);
        }

        if (down && body.HasLanded && body.Age > Mathf.Max(body.Length + 0.15f, flight))
        {
            body.IsLying = true;
            body.Figure.Freeze();
            Rested?.Invoke(MiddleOf(body.Figure, plan.Style));
        }

        return false;
    }

    /// <summary>
    /// A camera inside a body sees the head and the clothes from within. That happens after the own death in a narrow place, where
    /// a wall holds the body back, and when somebody falls into the own view. Then only the shadow is left until the way is free.
    /// </summary>
    private void ShowUnlessAround(Corpse body)
    {
        bool hidden = (body.IsOwn && body.Age <= RevealSeconds) || (GetViewport().GetCamera3D() is Camera3D camera && body.Figure.Surrounds(camera.GlobalPosition));
        if (hidden == body.IsHidden)
        {
            return;
        }

        body.IsHidden = hidden;
        if (hidden)
        {
            body.Figure.Conceal();
        }
        else
        {
            body.Figure.Reveal();
        }
    }

    /// <summary>Share of the clip after which most of the body is on the ground.</summary>
    private static float HitTime(FallStyle style) => style switch
    {
        FallStyle.Forward => 0.80f,
        FallStyle.Backward => 0.62f,
        FallStyle.Thrown => 0.55f,
        _ => 0.24f,
    };

    /// <summary>The chest, on the ground.</summary>
    private static Vector3 MiddleOf(PlayerFigure figure, FallStyle style) =>
        figure.Position + (figure.Basis * new Vector3(0, 0, style switch { FallStyle.Forward => -1.05f, FallStyle.Backward => 0.8f, FallStyle.Thrown => 0.45f, _ => 0.3f }));

    private sealed class Corpse(PlayerFigure figure, FallPlan plan, float length, float seconds, bool isOwn)
    {
        public PlayerFigure Figure { get; } = figure;
        public FallPlan Plan { get; } = plan;
        public float Length { get; } = length;
        public Vector3 Start { get; } = figure.Position;
        public float StartYaw { get; } = figure.Rotation.Y;

        /// <summary>The script of the mode lays down a body of its own, which takes over.</summary>
        public bool Vanishes { get; } = seconds <= 0;
        public float Age { get; set; }
        public float Left { get; set; } = seconds;
        public bool IsHidden { get; set; } = isOwn;
        public bool IsOwn { get; } = isOwn;
        public bool HasLanded { get; set; }
        public bool IsLying { get; set; }
    }
}
