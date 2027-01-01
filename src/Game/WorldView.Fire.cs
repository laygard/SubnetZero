using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SubnetZero.Core;

namespace SubnetZero.Game;

/// <summary>Muzzle flashes, explosions, and the smoke and the hot air of both. All of it is made once and used again and again.</summary>
public sealed partial class WorldView
{
    private const int FlashesAtOnce = 12;
    private const int BlastsAtOnce = 6;
    private const int BarrelsAtOnce = 14;

    /// <summary>Further away the smoke of a barrel is smaller than a pixel or two.</summary>
    private const float BarrelSmokeDistance = 35;

    /// <summary>How hot a barrel has to be until it smokes by itself.</summary>
    private const float SmokingHeat = 0.45f;

    private readonly MuzzleFlash[] m_Flashes = [.. Enumerable.Range(0, FlashesAtOnce).Select(_ => new MuzzleFlash(isOwn: false))];
    private readonly Blast[] m_Explosions = [.. Enumerable.Range(0, BlastsAtOnce).Select(_ => new Blast())];
    private readonly PuffCloud[] m_BarrelSmoke = [.. Enumerable.Range(0, BarrelsAtOnce).Select(_ => new PuffCloud(EffectMaterials.Smoke, 4, 3))];
    private readonly PuffCloud m_OwnBarrelSmoke = new(EffectMaterials.OwnSmoke, 28, 200) { Layers = ViewLayer };
    private readonly BurstPool m_PowderSparks = new(new BurstLook(new Color(1, 0.6f, 0.22f), new Vector3(0.004f, 0.05f, 0.004f), 7, 0.2f, 3, 11, 16, -6, Glow: true), 8);
    private readonly BurstPool m_BlastSparks = new(new BurstLook(new Color(1, 0.55f, 0.18f), new Vector3(0.012f, 0.24f, 0.012f), 46, 0.95f, 5, 19, 80, -13, Glow: true), 4);
    private readonly HeatHaze m_Haze = new();
    private int m_NextFlash;
    private int m_NextBlast;
    private int m_NextBarrel;
    private float m_NextWisp;

    private void AddFire()
    {
        foreach (Node node in (Node[])[.. m_Flashes, .. m_Explosions, .. m_BarrelSmoke, m_OwnBarrelSmoke, m_PowderSparks, m_BlastSparks, m_Haze])
        {
            AddChild(node);
        }
    }

    /// <summary>Light, fire and smoke at the muzzle, for weapons that have it.</summary>
    /// <param name="onlyLight">For the own weapon while it is not in the picture.</param>
    public void ShowMuzzle(Vector3 position, Vector3 forward, Weapon weapon, bool onlyLight = false)
    {
        if (weapon.FlashSize <= 0)
        {
            return;
        }

        MuzzleLook look = MuzzleLook.Of(weapon);
        m_Flashes[m_NextFlash].Fire(position, forward, weapon.FlashSize, look, onlyLight);
        m_NextFlash = (m_NextFlash + 1) % m_Flashes.Length;
        // Whoever shoots with a silencer stays hidden, so there is no smoke that others could see.
        if (onlyLight || weapon.Look == ShotLook.Hidden || position.DistanceTo(Eye) > BarrelSmokeDistance)
        {
            return;
        }

        PuffCloud cloud = m_BarrelSmoke[m_NextBarrel];
        m_NextBarrel = (m_NextBarrel + 1) % m_BarrelSmoke.Length;
        cloud.Clear();
        cloud.Position = position;
        for (int i = 0; i < 2; i++)
        {
            cloud.Add(ShotSmoke(Vector3.Zero, forward, look.Smoke, 0.62f, SunAt(position)));
        }

        cloud.Step(0.001f);
        ThrowSparks(position, forward, look);
    }

    /// <summary>The own weapon has its flash itself. This is what flies away from it.</summary>
    public void ShowOwnMuzzle(Vector3 position, Vector3 forward, Weapon weapon)
    {
        MuzzleLook look = MuzzleLook.Of(weapon);
        if (weapon.FlashSize > 0)
        {
            m_OwnBarrelSmoke.Add(ShotSmoke(position, forward, look.Smoke, 0.5f, m_SunShare));
            ThrowSparks(position, forward, look);
        }
    }

    /// <summary>For every picture: a hot barrel smokes, and the air above it trembles.</summary>
    /// <param name="muzzle">Of the own weapon, nothing if it is not in the picture.</param>
    /// <param name="heat">0 to 1.</param>
    public void ShowBarrel(Vector3? muzzle, float heat, float delta)
    {
        m_NextWisp -= delta;
        if (muzzle is not Vector3 place || heat < SmokingHeat)
        {
            return;
        }

        if (GetViewport().GetCamera3D() is Camera3D camera)
        {
            m_Haze.Glow(camera, place + (Vector3.Up * 0.03f), 0.13f, heat * 0.5f);
        }

        if (m_NextWisp <= 0)
        {
            m_NextWisp = 0.07f;
            m_OwnBarrelSmoke.Add(new Puff(place, Vector3.Up * 0.12f, 0.05f, 3.2f, 0.9f, GD.Randf() * 0.4f, 0.95f, 0.75f * heat, (Colors.White * 2) with { A = m_SunShare }, 0, 1, 0.22f, 0, 0.1f, GD.Randf() - 0.5f));
        }
    }

    /// <param name="radius">0 for a bang without destruction.</param>
    public void ShowExplosion(Vector3 position, float radius)
    {
        Blast blast = m_Explosions[m_NextBlast];
        m_NextBlast = (m_NextBlast + 1) % m_Explosions.Length;
        float reach = m_IsNight ? 1.6f : 1;
        if (radius <= 0)
        {
            blast.Bang(position, reach, SunAt(position));
            m_BlastSparks.Play(position, Vector3.Up, 0.35f);
            m_Haze.Wave(position, 2.5f, 0.14f);
            return;
        }

        if (FeelsBlasts)
        {
            Wind.Explode(position, radius);
            m_Swinging.Explode(position, radius, (from, to) => m_GameMap?.IsFreeLine(ToCore(from), ToCore(to - from)) != false);
        }

        m_Blasts.RemoveAll(old => m_Time - old.Time > HitMemory);
        m_Blasts.Add((position, radius, m_Time));
        BlastGround ground = m_Impacts.ShowExplosion(position, radius);
        blast.Explode(position, radius, ground.Dust, WaterLight, reach, ground.Water, SunAt);
        if (ground.Water is not > BlastGround.Deep)
        {
            m_BlastSparks.Play(position + (Vector3.Up * 0.1f), Vector3.Up, Mathf.Clamp(radius / 8, 0.6f, 1.6f));
            m_Haze.Wave(position + (Vector3.Up * 0.3f), radius * 0.9f, 0.24f);
            m_Haze.Heat(position + (Vector3.Up * radius * 0.16f), radius * 0.4f, 1, 1.5f);
        }
    }

    private Puff ShotSmoke(Vector3 place, Vector3 forward, float amount, float thickness, float sun)
    {
        Vector3 aside = new Vector3(GD.Randf() - 0.5f, GD.Randf() - 0.3f, GD.Randf() - 0.5f) * 0.6f;
        return new Puff(
            place + (forward * 0.05f), (forward * (1.6f + (GD.Randf() * 1.4f)) * Mathf.Sqrt(amount)) + aside, 0.17f * Mathf.Sqrt(amount), 2.6f, 0.5f + (GD.Randf() * 0.4f),
            GD.Randf() * 0.4f, 0.95f, thickness * Mathf.Min(1.6f, Mathf.Sqrt(amount) * 1.2f), (Colors.White * 1.9f) with { A = sun }, 0, 6, 0.25f, 0, 0.05f, GD.Randf() - 0.5f);
    }

    private void ThrowSparks(Vector3 position, Vector3 forward, MuzzleLook look)
    {
        // The pool always throws a handful. Weapons with fewer of them do it less often.
        if (GD.Randf() < look.Sparks / 9f)
        {
            m_PowderSparks.Play(position, forward, 0.9f);
        }
    }

    private void UpdateFire(float delta)
    {
        Camera3D? camera = GetViewport().GetCamera3D();
        foreach (PuffCloud cloud in m_BarrelSmoke.Append(m_OwnBarrelSmoke).Where(cloud => !cloud.IsOver))
        {
            cloud.Step(delta);
        }

        foreach (FirePatch fire in m_Fires.Where(fire => IsInstanceValid(fire) && !fire.IsOver))
        {
            if (camera is not null && IsInSight(fire.GlobalPosition + (Vector3.Up * 0.6f)))
            {
                m_Haze.Glow(camera, fire.GlobalPosition + (Vector3.Up * 0.9f), fire.Radius, 0.6f);
            }
        }

        m_Haze.Show(camera, delta, IsInSight);
    }

    private bool IsInSight(Vector3 place) => m_GameMap is null || m_GameMap.IsFreeLine(ToCore(Eye), ToCore(place - Eye));

    /// <summary>For pictures of the effects.</summary>
    public Vector3 GroundBelow(Vector3 place) => m_GameMap?.FirstHit(ToCore(place), -System.Numerics.Vector3.UnitY, 30) is (float down, _) ? place + (Vector3.Down * down) : place;

    /// <summary>For pictures of the effects: one bullet flies to the first wall.</summary>
    /// <param name="way">Length 1.</param>
    public void ShowHit(Vector3 from, Vector3 way, Weapon weapon)
    {
        if (m_GameMap?.FirstHit(ToCore(from), ToCore(way), 80) is (float distance, _))
        {
            ShowShot(from, [new TraceResult(ToCore(from + (way * distance)), 0, default, 0)], weapon, 0);
        }
    }

    private void ClearFire()
    {
        Array.ForEach(m_Explosions, blast => blast.Stop());
        Array.ForEach(m_BarrelSmoke, cloud => cloud.Clear());
        m_OwnBarrelSmoke.Clear();
        m_Haze.Clear();
    }

    /// <summary>The graphics card should know all of it before the first shot.</summary>
    private void ShowFireSamples(Vector3 place)
    {
        m_Explosions[0].ShowSample(place);
        m_OwnBarrelSmoke.Add(new Puff(place, Vector3.Zero, 0.0001f, 0, 60, 0, 1, 1, Colors.White));
        m_PowderSparks.ShowSample(place);
        m_BlastSparks.ShowSample(place);
        m_Haze.Heat(place, 0.01f, 0, 60);
        AddChild(m_SmokeSample = new SmokeCloud(0.01f, 60, m_SmokeLight, 1, _ => 1) { Position = place });
        AddChild(m_FireSample = new FirePatch(0.0001f, 60, null) { Position = place });
        ShaderPrograms.Keep(m_FireSample);
    }

    private FirePatch? m_FireSample;
    private SmokeCloud? m_SmokeSample;

    private void HideFireSamples()
    {
        m_FireSample?.QueueFree();
        m_FireSample = null;
        m_SmokeSample?.QueueFree();
        m_SmokeSample = null;
        m_PowderSparks.HideSample();
        m_BlastSparks.HideSample();
        ClearFire();
    }
}
