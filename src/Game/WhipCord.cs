using System;
using Godot;

namespace SubnetZero.Game;

/// <summary>
/// The cord of a whip during one blow: back over the shoulder, ahead in a loop that runs out, a crack at the end, and back to the hand. Before and after
/// that the cord is a part of the weapon and hangs down, see <see cref="WeaponModel.Loose"/>.
/// </summary>
public sealed partial class WhipCord : MeshInstance3D
{
    public const float Seconds = 0.62f;

    /// <summary>When the end of the cord is there. The arm, the sound and the script of the weapon have the same moment.</summary>
    public const float Crack = 0.25f;

    private const float Drawn = 0.15f;
    private const float Held = 0.3f;
    private const float Hanging = 0.33f;
    private const int Pieces = 36;
    private const int Sides = 6;
    private const float Radius = 0.009f;

    private static readonly StandardMaterial3D m_Cable = new() { AlbedoColor = new Color(0.12f, 0.42f, 0.85f), Roughness = 0.45f, CullMode = BaseMaterial3D.CullModeEnum.Disabled };
    private static readonly StandardMaterial3D m_Clear = new() { AlbedoColor = new Color(0.8f, 0.86f, 0.88f), Roughness = 0.15f };

    private readonly ImmediateMesh m_Mesh = new();
    private readonly WeaponModel? m_Weapon;
    private readonly Vector3 m_End;
    private readonly Action<Vector3, Vector3> m_Cracked;
    private readonly MeshInstance3D m_Plug = new() { Mesh = new BoxMesh { Size = new Vector3(0.028f, 0.022f, 0.05f) }, MaterialOverride = m_Clear, CastShadow = ShadowCastingSetting.Off };
    private readonly Vector3[] m_Way = new Vector3[Pieces + 1];
    private Vector3 m_Start;
    private float m_Age;

    /// <param name="weapon">Where the cord starts as long as somebody holds it.</param>
    /// <param name="cracked">Gets the place and the direction.</param>
    public WhipCord(WeaponModel? weapon, Vector3 start, Vector3 end, Action<Vector3, Vector3> cracked)
    {
        (m_Weapon, m_Start, m_End, m_Cracked) = (weapon, start, end, cracked);
        Mesh = m_Mesh;
        MaterialOverride = m_Cable;
        CastShadow = ShadowCastingSetting.Off;
        AddChild(m_Plug);
        weapon?.HideLoose(Seconds);
    }

    public override void _Process(double delta)
    {
        float before = m_Age;
        m_Age += (float)delta;
        if (m_Weapon is not null && IsInstanceValid(m_Weapon) && m_Weapon.IsInsideTree() && m_Weapon.LooseRoot is Vector3 root)
        {
            m_Start = root;
        }

        Visible = m_Age < Seconds;
        if (!Visible)
        {
            return;
        }

        FindWay();
        Draw();
        // Somebody right in front of the eyes would otherwise hide the whole view behind the plug.
        m_Plug.Visible = GetViewport().GetCamera3D() is not Camera3D eye || eye.GlobalPosition.DistanceTo(m_Way[Pieces]) > 0.45f;
        if (before < Crack && m_Age >= Crack)
        {
            m_Cracked(m_End, (m_End - m_Start).Normalized());
        }
    }

    private void FindWay()
    {
        Vector3 whole = m_End - m_Start;
        float length = whole.Length();
        Vector3 ahead = length > 0.01f ? whole / length : Vector3.Forward;
        Vector3 side = Mathf.Abs(ahead.Y) > 0.98f ? Vector3.Right : ahead.Cross(Vector3.Up).Normalized();
        Vector3 rest = m_Start + (Vector3.Down * Hanging);
        Vector3 behind = m_Start - (ahead * 1.5f) + (Vector3.Up * 0.35f);
        Vector3 middle, tip;
        float ripple = 0;
        if (m_Age < Drawn)
        {
            float share = Mathf.SmoothStep(0, Drawn, m_Age);
            tip = rest.Lerp(behind, share);
            middle = m_Start + (((Vector3.Up * 0.45f) - (ahead * 0.4f)) * share) + (Vector3.Down * Hanging * 0.5f * (1 - share));
        }
        else if (m_Age < Crack)
        {
            float share = Mathf.Pow((m_Age - Drawn) / (Crack - Drawn), 1.4f);
            tip = Bent(behind, m_Start + (Vector3.Up * 1.3f) + (ahead * length * 0.3f), m_End, share);
            middle = m_Start + (ahead * length * 0.55f * share) + (Vector3.Up * 1.1f * (1 - share));
        }
        else if (m_Age < Held)
        {
            (tip, middle, ripple) = (m_End, m_Start + (whole * 0.5f) + (Vector3.Up * length * 0.05f), 0.02f);
        }
        else
        {
            float share = (m_Age - Held) / (Seconds - Held);
            float loop = Mathf.Min(0.5f, length * 0.3f);
            tip = m_End.Lerp(rest, Mathf.SmoothStep(0, 1, share));
            middle = ((m_Start + tip) * 0.5f) + (Vector3.Down * loop * Mathf.Sin(share * Mathf.Pi)) + (side * 0.5f * loop * Mathf.Sin(share * Mathf.Pi));
            ripple = 0.02f + (0.02f * Mathf.Sin(share * Mathf.Pi));
        }

        for (int i = 0; i <= Pieces; i++)
        {
            float share = i / (float)Pieces;
            float wave = ripple * length * Mathf.Sin(share * Mathf.Pi);
            m_Way[i] = Bent(m_Start, middle, tip, share)
                + (side * wave * Mathf.Sin((share * 15) - (m_Age * 45))) + (Vector3.Up * wave * Mathf.Cos((share * 12) - (m_Age * 38)));
        }
    }

    private static Vector3 Bent(Vector3 from, Vector3 over, Vector3 to, float share) => from.Lerp(over, share).Lerp(over.Lerp(to, share), share);

    private void Draw()
    {
        m_Mesh.ClearSurfaces();
        m_Mesh.SurfaceBegin(Godot.Mesh.PrimitiveType.Triangles);
        Span<Vector3> last = stackalloc Vector3[Sides];
        Span<Vector3> ring = stackalloc Vector3[Sides];
        Vector3 along = Vector3.Forward;
        for (int i = 0; i <= Pieces; i++)
        {
            Vector3 way = m_Way[Math.Min(i + 1, Pieces)] - m_Way[Math.Max(i - 1, 0)];
            along = way.LengthSquared() > 1e-8f ? way.Normalized() : along;
            Vector3 across = (Mathf.Abs(along.Y) > 0.95f ? Vector3.Right : Vector3.Up).Cross(along).Normalized();
            Vector3 other = along.Cross(across);
            for (int k = 0; k < Sides; k++)
            {
                float angle = k * Mathf.Tau / Sides;
                ring[k] = (across * Mathf.Cos(angle)) + (other * Mathf.Sin(angle));
            }

            for (int k = 0; i > 0 && k < Sides; k++)
            {
                int next = (k + 1) % Sides;
                Corner(i - 1, last[k]);
                Corner(i, ring[k]);
                Corner(i, ring[next]);
                Corner(i - 1, last[k]);
                Corner(i, ring[next]);
                Corner(i - 1, last[next]);
            }

            ring.CopyTo(last);
        }

        m_Mesh.SurfaceEnd();
        m_Plug.LookAtFromPosition(m_Way[Pieces] + (along * 0.014f), m_Way[Pieces] + along, Mathf.Abs(along.Y) > 0.95f ? Vector3.Right : Vector3.Up);
    }

    private void Corner(int place, Vector3 outwards)
    {
        m_Mesh.SurfaceSetNormal(outwards);
        m_Mesh.SurfaceAddVertex(m_Way[place] + (outwards * Radius * Math.Min(1, 0.4f + (place * 0.2f))));
    }
}
