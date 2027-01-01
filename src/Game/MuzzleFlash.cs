using Godot;
using SubnetZero.Core;

namespace SubnetZero.Game;

/// <summary>
/// Burning gas at a muzzle and its light on the surroundings. The own one hangs on the weapon, so it stays there while the view
/// moves, and it leaves out the middle of the picture: whoever is aimed at is never behind it.
/// </summary>
public sealed partial class MuzzleFlash : Node3D
{
    public const float DayRange = 6;
    private const float Seconds = 0.05f;
    private const int Most = 6;

    /// <summary>In effects/muzzle.png.</summary>
    private const int Tongues = 4, Fronts = 4;

    private static readonly QuadMesh m_Quad = new() { Size = Vector2.One };
    private readonly MultiMeshInstance3D m_Fire;
    private readonly OmniLight3D m_Light = new() { LightColor = new Color(1, 0.72f, 0.4f), OmniRange = DayRange, OmniAttenuation = 1.3f, ShadowEnabled = false };
    private readonly float[] m_Heat = new float[Most];
    private readonly Color[] m_State = new Color[Most];
    private int m_Count;
    private bool m_IsNew;
    private float m_Left;
    private float m_Energy;

    /// <summary>How far the fire lights up the surroundings, further at night.</summary>
    public static float Range { get; set; } = DayRange;

    /// <param name="isOwn">At the weapon of the player who looks.</param>
    public MuzzleFlash(bool isOwn)
    {
        Visible = false;
        m_Fire = new MultiMeshInstance3D
        {
            Multimesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = m_Quad, InstanceCount = Most, VisibleInstanceCount = 0 },
            MaterialOverride = isOwn ? EffectMaterials.OwnFlash : EffectMaterials.Flash,
            // The glass of a scope sees nothing of it, there it would be large enough to hide everybody.
            Layers = isOwn ? WorldView.ViewLayer : WorldView.WorldLayer,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            GIMode = GeometryInstance3D.GIModeEnum.Disabled,
            CustomAabb = new Godot.Aabb(Vector3.One * -1.5f, Vector3.One * 3),
        };
        AddChild(m_Fire);
        AddChild(m_Light);
    }

    /// <param name="forward">Where the barrel points.</param>
    /// <param name="size">1 for a rifle. Below about 0.3 it is only a faint glow, as behind a suppressor.</param>
    /// <param name="onlyLight">For the own weapon while it is not in the picture.</param>
    public void Fire(Vector3 muzzle, Vector3 forward, float size, MuzzleLook look, bool onlyLight = false)
    {
        if (size <= 0)
        {
            return;
        }

        m_Left = Seconds;
        m_IsNew = true;
        Visible = true;
        Position = muzzle;
        m_Light.OmniRange = Range;
        m_Light.Position = forward * 0.12f;
        // No two shots burn alike.
        float burst = 0.72f + (GD.Randf() * 0.5f);
        m_Energy = 3.2f * Mathf.Min(size, 1.5f) * burst;
        m_Count = 0;
        m_Fire.Visible = !onlyLight;
        if (!onlyLight)
        {
            Basis along = Aim(forward);
            float heat = Mathf.Clamp(size * 1.5f, 0.3f, 1) * (0.85f + (burst * 0.15f));
            Add(Tongues + (int)(GD.Randi() % Fronts), Basis.FromScale(Vector3.One * (0.31f * size * look.Ball * burst)), Vector3.Zero, heat, false);
            if (look.Tongue > 0)
            {
                Add((int)(GD.Randi() % Tongues), Flame(along, 0.17f * size * look.Ball * burst, 0.42f * size * look.Tongue * burst), forward * -0.01f, heat, true);
            }

            float turn = look.Jets == 2 ? 0 : GD.Randf() * Mathf.Tau;
            for (int i = 0; i < look.Jets; i++)
            {
                Basis side = along * new Basis(Vector3.Back, turn + (i * Mathf.Tau / look.Jets)) * new Basis(Vector3.Up, Mathf.DegToRad(look.JetAngle));
                Add((int)(GD.Randi() % Tongues), Flame(side, 0.1f * size, size * (0.2f + (GD.Randf() * 0.1f))), forward * -0.02f, heat * 0.85f, true);
            }
        }

        m_Fire.Multimesh.VisibleInstanceCount = m_Count;
        Cool(1);
    }

    public override void _Process(double delta)
    {
        if (!Visible)
        {
            return;
        }

        // The first picture always shows all of it, however long the last one took.
        m_Left -= m_IsNew ? 0 : (float)delta;
        m_IsNew = false;
        Visible = m_Left > 0;
        Cool(Mathf.Clamp(m_Left / Seconds, 0, 1));
    }

    private void Cool(float share)
    {
        m_Light.LightEnergy = m_Energy * share;
        for (int i = 0; i < m_Count; i++)
        {
            m_Fire.Multimesh.SetInstanceCustomData(i, m_State[i] with { B = m_Heat[i] * (0.35f + (0.65f * share)) });
        }
    }

    private void Add(int picture, Basis shape, Vector3 place, float heat, bool isLong)
    {
        m_Heat[m_Count] = heat;
        m_State[m_Count] = new Color(picture, GD.Randf() * Mathf.Tau, heat, isLong ? 1 : 0);
        m_Fire.Multimesh.SetInstanceTransform(m_Count, new Transform3D(shape, place));
        m_Count++;
    }

    /// <summary>The flame runs along the Z axis of its place.</summary>
    private static Basis Flame(Basis along, float width, float length) => new(along.X * width, along.Y * width, along.Z * length);

    private static Basis Aim(Vector3 forward)
    {
        Vector3 z = forward.Normalized();
        Vector3 x = (Mathf.Abs(z.Y) > 0.95f ? Vector3.Right : Vector3.Up).Cross(z).Normalized();
        return new Basis(x, z.Cross(x), z);
    }
}
