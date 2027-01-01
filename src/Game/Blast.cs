using System;
using Godot;

namespace SubnetZero.Game;

/// <summary>The fire, the smoke and the light of one explosion. What it does to the ground is in <see cref="Impacts"/>.</summary>
public sealed partial class Blast : Node3D
{
    /// <summary>After this time nothing of it is in the way any more, whoever looks through it.</summary>
    public const float Seconds = 1.7f;

    private const float LightSeconds = 0.45f;
    private readonly PuffCloud m_Smoke = new(EffectMaterials.Smoke, 16, 14) { SortingOffset = -0.5f };
    private readonly PuffCloud m_Spray = new(EffectMaterials.Spray, 10, 14) { SortingOffset = 0.5f };
    private readonly PuffCloud m_Fountain = new(EffectMaterials.Fountain, 4, 14) { SortingOffset = 1 };
    private readonly PuffCloud m_Fire = new(EffectMaterials.Explosion, 12, 14);
    private readonly MultiMeshInstance3D m_Star;
    private readonly OmniLight3D m_Light = new() { ShadowEnabled = false, Visible = false };
    private float m_Age = 99;
    private float m_Energy;
    private float m_StarSeconds;

    public Blast()
    {
        m_Star = new MultiMeshInstance3D
        {
            Multimesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = new QuadMesh { Size = Vector2.One }, InstanceCount = 2 },
            MaterialOverride = EffectMaterials.Flash,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            GIMode = GeometryInstance3D.GIModeEnum.Disabled,
            CustomAabb = new Aabb(Vector3.One * -8, Vector3.One * 16),
            Visible = false,
        };
        foreach (Node3D node in (Node3D[])[m_Smoke, m_Spray, m_Fountain, m_Fire, m_Star, m_Light])
        {
            AddChild(node);
        }
    }

    public bool IsOver => m_Age > LightSeconds && m_Fire.IsOver && m_Smoke.IsOver && m_Spray.IsOver && m_Fountain.IsOver;

    /// <param name="radius">Reach of the explosion.</param>
    /// <param name="dust">Color of what it tears out of the ground, or nothing in the air.</param>
    /// <param name="light">Brightness of water and fire, less at night.</param>
    /// <param name="sun">Share of the sun that gets to a place near the explosion.</param>
    /// <param name="water">Height of the water above it, a little below 0 if it floats, or nothing on land.</param>
    public void Explode(Vector3 position, float radius, Color? dust, float light, float lightReach, float? water, Func<Vector3, float> sun)
    {
        Start(position, new Color(1, 0.62f, 0.3f), 13, Mathf.Min(radius, 20) * 2.2f * lightReach);
        float size = Mathf.Min(radius * 0.34f, 6.5f);
        if (water is float level)
        {
            Splash(Vector3.Up * level, size, light);
        }

        if (water > BlastGround.Deep)
        {
            // Only the glow gets through, the rest is water.
            m_Energy *= 0.4f;
            Step(0.001f);
            return;
        }

        if (water is not null)
        {
            // The water swallows most of the fire.
            size *= 0.6f;
        }

        ShowStar(size * 1.5f, 0.05f);
        // The two halves of the cloud are enough, see the shadow of a wall falls on one of them.
        float low = sun(position + (Vector3.Up * 0.4f)), high = sun(position + (Vector3.Up * size));
        Color fire = (Colors.White * light) with { A = (low + high) / 2 };
        m_Fire.Add(new Puff(Vector3.Up * size * 0.32f, Vector3.Up * size * 0.5f, size * 1.35f, 0.45f, 1.15f, 0.06f, 0.98f, 1, fire, 5, 2.5f, 0.5f, FadeFrom: water is null ? 0.2f : 0.03f, Spin: 0.12f, FadeTo: water is null ? 0.58f : 0.22f));
        for (int i = 0; water is null && i < 7; i++)
        {
            Vector3 way = new Vector3(0, 0, 1).Rotated(Vector3.Up, (i + GD.Randf()) * Mathf.Tau / 7) + (Vector3.Up * (0.15f + (GD.Randf() * 0.95f)));
            m_Fire.Add(new Puff(
                way * size * 0.26f, way * size * (1.4f + (GD.Randf() * 1.6f)), size * (0.5f + (GD.Randf() * 0.35f)), 0.7f, 0.65f + (GD.Randf() * 0.35f),
                0.1f + (GD.Randf() * 0.08f), 0.98f, 1, fire, 5, 5, 0.6f, GD.Randf() * 0.04f, 0.26f, GD.Randf() - 0.5f, 0.76f));
        }

        Color earth = (dust ?? new Color(0.5f, 0.47f, 0.43f));
        for (int i = 0; water is null && i < 10; i++)
        {
            bool isLow = i % 2 == 0;
            Vector3 way = new Vector3(0, 0, 1).Rotated(Vector3.Up, (i + GD.Randf()) * Mathf.Tau / 10) * (isLow ? 1 : 0.35f);
            way.Y = isLow ? 0.12f : 0.8f + (GD.Randf() * 0.5f);
            float seconds = 1.15f + (GD.Randf() * (Seconds - 1.2f));
            m_Smoke.Add(new Puff(
                way * size * 0.3f, way * size * (2.2f + (GD.Randf() * 1.6f)), size * (0.65f + (GD.Randf() * 0.35f)), 1.2f, seconds,
                GD.Randf() * 0.4f, 0.95f, isLow ? 0.65f : 0.45f, (isLow ? earth * 2 : earth.Lerp(new Color(0.42f, 0.41f, 0.4f), 0.6f) * 2) with { A = isLow ? low : high }, 0, 3.4f, 0.35f, 0.03f, 0.15f, (GD.Randf() - 0.5f) * 0.8f, 0.9f));
        }

        if (radius > 10)
        {
            // A large charge: a second wave of fire above the first one.
            for (int i = 0; i < 4; i++)
            {
                Vector3 way = new Vector3(0.3f, 1, 0).Rotated(Vector3.Up, i * Mathf.Tau / 4);
                m_Fire.Add(new Puff(way * size * 0.45f, way * size * 1.8f, size * 0.9f, 0.6f, 1.3f, 0.12f, 0.98f, 1, fire, 5, 2.5f, 1, 0.07f + (i * 0.03f), 0.35f));
            }
        }

        Step(0.001f);
    }

    /// <summary>A white column that shoots up and falls apart, and spray all around it.</summary>
    private void Splash(Vector3 surface, float size, float light)
    {
        for (int i = 0; i < 3; i++)
        {
            float high = size * (2.1f - (i * 0.32f)) * (0.92f + (GD.Randf() * 0.16f));
            var aside = new Vector3((GD.Randf() - 0.5f) * 0.3f * i, high * 0.47f, (GD.Randf() - 0.5f) * 0.3f * i);
            m_Fountain.Add(new Puff(surface + aside, Vector3.Zero, high, 0, 1.3f - (i * 0.12f), 0, 1, 1.15f, (Colors.White * light) with { A = 1 }, 0, 0, 0, i * 0.03f, 0.55f, Even: true));
        }

        // Mist hangs around its foot.
        Color spray = (new Color(2.1f, 2.25f, 2.35f) * light) with { A = 1 };
        for (int i = 0; i < 8; i++)
        {
            Vector3 way = new Vector3(0, 0.5f, i % 2 == 0 ? 1.5f : 0.5f).Rotated(Vector3.Up, (i + GD.Randf()) * Mathf.Tau / 8);
            m_Spray.Add(new Puff(
                surface + (way * size * 0.12f), way * size * 1.6f, size * 0.35f, 1.3f, 0.8f + (GD.Randf() * 0.4f),
                0.1f + (GD.Randf() * 0.35f), 0.9f, 0.45f, spray, 0, 3.2f, -0.6f, 0.03f, 0.1f, GD.Randf() - 0.5f, 0.9f));
        }
    }

    /// <summary>A bang without destruction: white light, a little smoke, no fire.</summary>
    public void Bang(Vector3 position, float lightReach, float sun)
    {
        Start(position, new Color(0.95f, 0.97f, 1), 16, 14 * lightReach);
        ShowStar(2.6f, 0.07f);
        for (int i = 0; i < 6; i++)
        {
            Vector3 way = new(GD.Randf() - 0.5f, GD.Randf() * 0.7f, GD.Randf() - 0.5f);
            m_Smoke.Add(new Puff(way * 0.3f, way * 3.5f, 0.5f + (GD.Randf() * 0.3f), 1.2f, 0.8f + (GD.Randf() * 0.5f), GD.Randf() * 0.4f, 0.9f, 1.2f, (Colors.White * 1.75f) with { A = sun }, 0, 4, 0.5f, 0.02f, 0.2f));
        }

        Step(0.001f);
    }

    /// <summary>So small that nobody sees it, for the first pictures of a map.</summary>
    public void ShowSample(Vector3 position)
    {
        Start(position, Colors.White, 0.001f, 0.1f);
        ShowStar(0.0001f, 1);
        m_Fire.Add(new Puff(Vector3.Zero, Vector3.Zero, 0.0001f, 0, 60, 0, 1, 1, Colors.White));
        m_Spray.Add(new Puff(Vector3.Zero, Vector3.Zero, 0.0001f, 0, 60, 0, 1, 1, Colors.White));
        m_Fountain.Add(new Puff(Vector3.Zero, Vector3.Zero, 0.0001f, 0, 60, 0, 1, 1, Colors.White));
        m_Smoke.Add(new Puff(Vector3.Zero, Vector3.Zero, 0.0001f, 0, 60, 0, 1, 1, Colors.White));
        Step(0.001f);
    }

    public void Stop()
    {
        m_Age = 99;
        m_Fire.Clear();
        m_Smoke.Clear();
        m_Spray.Clear();
        m_Fountain.Clear();
        (m_Star.Visible, m_Light.Visible) = (false, false);
    }

    public override void _Process(double delta) => Step((float)delta);

    private void Step(float delta)
    {
        if (IsOver)
        {
            m_Star.Visible = false;
            m_Light.Visible = false;
            return;
        }

        m_Fire.Step(delta);
        m_Smoke.Step(delta);
        m_Spray.Step(delta);
        m_Fountain.Step(delta);
        m_Star.Visible = m_Age <= m_StarSeconds;
        m_Light.Visible = m_Age < LightSeconds;
        float share = Mathf.Clamp(1 - (m_Age / LightSeconds), 0, 1);
        m_Light.LightEnergy = m_Energy * share * share * (0.85f + (GD.Randf() * 0.15f));
        m_Age += delta;
    }

    private void Start(Vector3 position, Color color, float energy, float reach)
    {
        Stop();
        Position = position;
        m_Age = 0;
        (m_Light.LightColor, m_Light.OmniRange, m_Energy) = (color, reach, energy);
        m_Light.Position = new Vector3(0, 0.6f, 0);
    }

    private void ShowStar(float size, float seconds)
    {
        m_StarSeconds = seconds;
        for (int i = 0; i < 2; i++)
        {
            m_Star.Multimesh.SetInstanceTransform(i, new Transform3D(Basis.FromScale(Vector3.One * size * (1 + (i * 0.4f))), Vector3.Up * size * 0.12f));
            m_Star.Multimesh.SetInstanceCustomData(i, new Color(4 + (GD.Randi() % 4), GD.Randf() * Mathf.Tau, 1.3f, 0));
        }
    }
}
