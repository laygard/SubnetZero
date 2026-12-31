using System.Collections.Generic;
using Godot;

namespace SubnetZero.Game;

/// <summary>
/// Hot air above fire and barrels, and the pressure wave of an explosion. It bends the finished picture by a few pixels and works on
/// that alone: glass, smoke and players behind it stay as visible as they were, on every graphics setting. While nothing is hot it costs nothing.
/// </summary>
public sealed partial class HeatHaze : CanvasLayer
{
    private const int Most = 8;

    private const string Code = """
        shader_type canvas_item;
        render_mode unshaded, blend_disabled;

        uniform sampler2D screen : hint_screen_texture, filter_linear, repeat_disable;
        // Place, size as share of the height, strength
        uniform vec4 spots[8];
        uniform vec4 rings[8];
        uniform int spot_count = 0;
        uniform int ring_count = 0;
        uniform float seconds = 0.0;

        float grain(vec2 p) {
            vec2 cell = floor(p), part = smoothstep(0.0, 1.0, fract(p));
            vec4 n = fract(sin(vec4(dot(cell, vec2(12.99, 78.23)), dot(cell + vec2(1.0, 0.0), vec2(12.99, 78.23)), dot(cell + vec2(0.0, 1.0), vec2(12.99, 78.23)), dot(cell + vec2(1.0), vec2(12.99, 78.23)))) * 4375.85);
            return mix(mix(n.x, n.y, part.x), mix(n.z, n.w, part.x), part.y) - 0.5;
        }

        void fragment() {
            float aspect = SCREEN_PIXEL_SIZE.y / SCREEN_PIXEL_SIZE.x;
            vec2 bend = vec2(0.0);
            for (int i = 0; i < spot_count; i++) {
                vec2 way = (SCREEN_UV - spots[i].xy) * vec2(aspect, 1.0) / spots[i].z;
                float near = 1.0 - smoothstep(0.2, 1.0, length(way * vec2(1.0, way.y < 0.0 ? 0.6 : 1.4)));
                vec2 air = way * 5.0 + vec2(0.0, seconds * 5.0);
                bend += near * spots[i].w * vec2(grain(air) + grain(air * 2.3) * 0.5, grain(air + 17.0) + grain(air * 2.3 + 9.0) * 0.5);
            }
            for (int i = 0; i < ring_count; i++) {
                vec2 way = (SCREEN_UV - rings[i].xy) * vec2(aspect, 1.0);
                float far = length(way), wide = 0.02 + rings[i].z * 0.16;
                float off = (far - rings[i].z) / wide;
                bend -= way / max(far, 0.001) * exp(-off * off) * rings[i].w;
            }
            COLOR = vec4(textureLod(screen, SCREEN_UV + bend / vec2(aspect, 1.0), 0.0).rgb, 1.0);
        }
        """;

    /// <summary>For <see cref="ShaderPrograms"/>.</summary>
    public static IEnumerable<string> Programs => [Code];

    private sealed class Source
    {
        public Vector3 Place;
        public float Radius, Strength, Seconds, Age, Speed;
        public bool IsWave;
    }

    private readonly ShaderMaterial m_Material = new() { Shader = ShaderPrograms.Get(Code) };
    private readonly List<Source> m_Sources = [];
    private readonly Vector4[] m_Spots = new Vector4[Most];
    private readonly Vector4[] m_Rings = new Vector4[Most];
    private int m_SpotCount;
    private int m_RingCount;
    private float m_Time;

    public HeatHaze()
    {
        // Below the last touch of the picture and the display.
        Layer = -2;
        Visible = false;
        var area = new ColorRect { MouseFilter = Control.MouseFilterEnum.Ignore, Material = m_Material };
        area.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(area);
    }

    /// <summary>Hot air that cools down.</summary>
    /// <param name="strength">1 for the fire of an explosion.</param>
    public void Heat(Vector3 place, float radius, float strength, float seconds) =>
        Keep(new Source { Place = place, Radius = radius, Strength = strength, Seconds = seconds });

    /// <summary>A wave of pressure that runs outwards.</summary>
    public void Wave(Vector3 place, float reach, float seconds) =>
        Keep(new Source { Place = place, Radius = 0.3f, Speed = reach / seconds, Strength = 1, Seconds = seconds, IsWave = true });

    public void Clear() => m_Sources.Clear();

    /// <summary>For something that stays hot. To be called for every picture, before <see cref="Show"/>.</summary>
    public void Glow(Camera3D camera, Vector3 place, float radius, float strength) => Put(camera, place, radius, strength, false);

    /// <param name="canSee">Whether nothing stands between the camera and a place.</param>
    public void Show(Camera3D? camera, float delta, System.Func<Vector3, bool> canSee)
    {
        m_Time = (m_Time + delta) % 100;
        for (int i = m_Sources.Count - 1; i >= 0; i--)
        {
            Source source = m_Sources[i];
            float left = 1 - (source.Age / source.Seconds);
            if (left <= 0)
            {
                m_Sources.RemoveAt(i);
                continue;
            }

            if (camera is not null && canSee(source.Place))
            {
                Put(camera, source.Place, source.Radius + (source.Speed * source.Age), source.Strength * left, source.IsWave);
            }

            source.Age += delta;
        }

        Visible = m_SpotCount + m_RingCount > 0;
        if (Visible)
        {
            m_Material.SetShaderParameter("spots", m_Spots);
            m_Material.SetShaderParameter("rings", m_Rings);
            m_Material.SetShaderParameter("spot_count", m_SpotCount);
            m_Material.SetShaderParameter("ring_count", m_RingCount);
            m_Material.SetShaderParameter("seconds", m_Time);
        }

        (m_SpotCount, m_RingCount) = (0, 0);
    }

    private void Keep(Source source)
    {
        if (m_Sources.Count >= Most)
        {
            m_Sources.RemoveAt(0);
        }

        m_Sources.Add(source);
    }

    private void Put(Camera3D camera, Vector3 place, float radius, float strength, bool isWave)
    {
        if (camera.IsPositionBehind(place) || (isWave ? m_RingCount : m_SpotCount) >= Most)
        {
            return;
        }

        Vector2 screen = camera.GetViewport().GetVisibleRect().Size;
        Vector2 at = camera.UnprojectPosition(place) / screen;
        float far = Mathf.Max(0.3f, camera.GlobalPosition.DistanceTo(place));
        float size = radius / (far * 2 * Mathf.Tan(Mathf.DegToRad(camera.Fov) / 2));
        // Air that is far away bends less, and never so much that somebody could not be hit where they are seen.
        float bend = isWave ? 0.012f * Mathf.Min(1, 8 / far) : 0.006f * Mathf.Min(1, 10 / far);
        var state = new Vector4(at.X, at.Y, Mathf.Clamp(size, 0.005f, 1.2f), strength * bend);
        if (isWave)
        {
            m_Rings[m_RingCount++] = state;
        }
        else
        {
            m_Spots[m_SpotCount++] = state;
        }
    }
}
