using System;
using Godot;

namespace SubnetZero.Game;

/// <summary>What lights smoke. It is calculated the same way at every quality, so nobody sees more of a cloud, or of what is in it, than others.</summary>
/// <param name="ToSun">Length 1.</param>
/// <param name="Sun">Linear color with its strength.</param>
/// <param name="Sky">Light of the open sky from above.</param>
/// <param name="Ground">What the ground throws back.</param>
public readonly record struct SmokeLight(Vector3 ToSun, Vector3 Sun, Vector3 Sky, Vector3 Ground);

/// <summary>
/// The cloud of a smoke grenade. It fills a real space: the shader walks along every ray through it, so walls and players stand
/// in it instead of cutting pictures, and sun, shadows, lamps and explosions light it. It is equally thick on every graphics
/// setting, otherwise low settings would allow to look through it.
/// </summary>
public sealed partial class SmokeCloud : Node3D
{
    private const float GrowSeconds = 1.1f;
    private const float FadeSeconds = 2.2f;

    /// <summary>Half the width and height, in radii. The server lets nobody see through the inner 85 percent.</summary>
    private static readonly Vector3 m_Extent = new(1.2f, 0.94f, 1.2f);
    private const float MiddleHeight = 0.45f;

    private const string Code = "shader_type spatial;\nrender_mode blend_mix, depth_draw_never, depth_test_disabled, cull_front, ambient_light_disabled, specular_disabled;\n" + EffectMaterials.Depth + """
        uniform sampler3D billows : filter_linear, repeat_enable;
        // In meters
        uniform float radius = 3.6;
        // 0 to 1: how far it has grown, and how much of it is left.
        uniform float grown = 1.0;
        uniform float left = 1.0;
        uniform float seconds = 0.0;
        // No two clouds look the same, but every player sees the same one.
        uniform vec3 start = vec3(0.0);
        uniform vec3 to_sun = vec3(0.0, 1.0, 0.0);
        uniform vec3 sky_light = vec3(0.5);
        uniform vec3 ground_light = vec3(0.3);
        // Whether the sun gets to the eight corners: x first, then z, then y.
        uniform float sun_corners[8];
        uniform vec3 extent = vec3(1.0);
        uniform float middle_height = 0.45;
        const float THICK = 3.6;
        const vec3 TONE = vec3(0.70, 0.705, 0.715);
        varying vec3 place;
        varying flat vec3 origin;
        varying float sunlit;
        varying float outside;
        varying float rough_sun;

        void vertex() {
            place = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
            origin = MODEL_MATRIX[3].xyz;
        }

        // From the middle in all directions, 1 is the edge. Wide at the bottom, because smoke spreads on the ground.
        vec3 share_of(vec3 p) {
            vec3 q = p / (radius * grown * extent);
            q.y *= q.y < 0.0 ? 0.6 : 1.0;
            return q;
        }

        // 0 to 1. The fine part only matters to the eye, not to the light.
        float thickness(vec3 p, bool fine) {
            vec3 q = share_of(p);
            float inside = 1.0 - length(q);
            if (inside <= 0.0) {
                return 0.0;
            }
            // The billows grow with the cloud, roll outwards and rise a little.
            vec3 at = p * 0.62 / (radius * mix(grown, 1.0, 0.25));
            at += vec3(0.013, -0.028, 0.009) * seconds + start;
            float d = inside * 5.4 - (1.0 - textureLod(billows, at, 0.0).r) * (0.95 + (1.0 - left) * 2.2);
            if (fine && d < 0.9) {
                d -= (1.0 - textureLod(billows, at * 3.7 + vec3(0.3, -0.03 * seconds, 0.7), 0.0).r) * 0.42;
            }
            return clamp(d * 1.7, 0.0, 1.0);
        }

        // Entry and exit of a ray through the round space around a middle, or nothing.
        vec2 through(vec3 from, vec3 way, vec3 size) {
            vec3 f = from / size, w = way / size;
            float a = dot(w, w), b = dot(f, w), c = dot(f, f) - 1.0, h = b * b - a * c;
            return h <= 0.0 ? vec2(1.0, 0.0) : (vec2(-sqrt(h), sqrt(h)) - b) / a;
        }

        void fragment() {
            vec3 middle = origin + vec3(0.0, middle_height * radius * grown, 0.0);
            vec3 eye = CAMERA_POSITION_WORLD - middle;
            vec3 way = normalize(place - CAMERA_POSITION_WORLD);
            float size = radius * grown;
            vec2 span = through(eye, way, size * extent * vec3(1.0, 1.67, 1.0));
            float ahead = -(VIEW_MATRIX * vec4(way, 0.0)).z;
            span = vec2(max(span.x, 0.02), min(span.y, room_behind(SCREEN_UV, 0.0, INV_PROJECTION_MATRIX) / ahead));
            if (span.x >= span.y) {
                discard;
            }
            float pace = 0.042 * radius;
            float t = span.x + pace * fract(52.9829189 * fract(dot(floor(FRAGCOORD.xy), vec2(0.06711056, 0.00583715))));
            float rest = 1.0, far = 0.0, sun = 0.0, lit = -1.0;
            vec2 open = vec2(0.0);
            for (int i = 0; i < 48 && t < span.y && rest > 0.03; i++) {
                vec3 p = eye + way * t;
                float d = thickness(p, true);
                if (d > 0.003) {
                    float stopped = rest * (1.0 - exp(-d * THICK * left * min(pace, span.y - t + 0.02)));
                    vec3 q = share_of(p);
                    if (stopped > 0.012 || lit < 0.0) {
                        // What lies between here and the sun. Light finds its way around some of it.
                        float shade = 0.2 * d + 0.8 * thickness(p + to_sun * 0.1 * radius, false) + 1.5 * thickness(p + to_sun * 0.3 * radius, false);
                        shade += max(0.0, 1.0 - length(q + to_sun * 0.45)) * 2.2;
                        lit = 0.85 * exp(-2.3 * shade) + 0.25 * exp(-0.3 * shade);
                    }
                    sun += stopped * lit;
                    float deep = clamp(1.0 - length(q), 0.0, 1.0);
                    float crease = 1.0 - 0.5 * clamp(d - 0.25, 0.0, 1.0);
                    open += stopped * crease * vec2(clamp(0.62 + 0.45 * q.y - deep * 0.35, 0.3, 1.0), clamp(0.5 - 0.6 * q.y - deep * 0.3, 0.16, 1.0));
                    far += stopped * t;
                    rest -= stopped;
                    t += pace;
                } else {
                    t += pace * 2.0;
                }
            }
            float whole = 1.0 - rest;
            if (whole < 0.004) {
                discard;
            }
            sunlit = sun / whole;
            ALBEDO = TONE;
            EMISSION = TONE * (sky_light * open.x + ground_light * open.y) / whole;
            ALPHA = clamp(whole / 0.97, 0.0, 1.0);
            ROUGHNESS = 1.0;
            // Shadows and lamps are asked for where most of the smoke is, but not within the shadow of the cloud itself.
            vec3 seen = eye + way * (far / whole);
            float inner = max(0.0, through(seen, to_sun, size * vec3(0.92)).y);
            seen += to_sun * (min(inner, 0.34 * radius) + 0.12);
            // Inside of smoke no shadow has a sharp edge. On the far side of the sun a rough answer has to do. Moved out from there, a lamp would light another place.
            outside = 1.0 - smoothstep(0.12 * radius, 0.33 * radius, inner);
            vec3 c = clamp(share_of(eye + way * (far / whole)) * 0.8 + 0.5, 0.0, 1.0);
            vec4 rough = mix(vec4(sun_corners[0], sun_corners[1], sun_corners[2], sun_corners[3]), vec4(sun_corners[4], sun_corners[5], sun_corners[6], sun_corners[7]), c.y);
            rough_sun = mix(mix(rough.x, rough.y, c.x), mix(rough.z, rough.w, c.x), c.z);
        #if CURRENT_RENDERER == RENDERER_COMPATIBILITY
            // It reads the shadow at the hull and not where the smoke is.
            outside = 0.0;
        #endif
            NORMAL = normalize((VIEW_MATRIX * vec4(to_sun, 0.0)).xyz);
            LIGHT_VERTEX = (VIEW_MATRIX * vec4(seen + middle, 1.0)).xyz;
        }

        void light() {
            if (LIGHT_IS_DIRECTIONAL) {
                // A second sun without shadows fills the shade for other things.
                float is_sun = step(0.995, dot(LIGHT, normalize((VIEW_MATRIX * vec4(to_sun, 0.0)).xyz)));
                float along = max(0.0, dot(-VIEW, LIGHT));
                DIFFUSE_LIGHT += LIGHT_COLOR / PI * mix(rough_sun, ATTENUATION, outside * 0.72) * is_sun * sunlit * (1.0 + 0.9 * along * along * along * along);
            } else {
                DIFFUSE_LIGHT += LIGHT_COLOR / PI * ATTENUATION * 0.8;
            }
        }
        """;

    /// <summary>Only for the shadow map: dense in the middle and torn at its edge.</summary>
    private const string ShadowCode = """
        shader_type spatial;
        render_mode unshaded, cull_back;
        uniform sampler3D billows : filter_linear, repeat_enable;
        uniform float strength = 1.0;
        varying vec3 at;

        void vertex() {
            at = VERTEX;
        }

        void fragment() {
            float dense = 0.65 * texture(billows, at * 0.9).r + 0.35 * texture(billows, at * 3.1).r;
            if (dense + abs(NORMAL.z) * 1.5 < 0.85 + (1.0 - strength) * 1.6) {
                discard;
            }
        }
        """;

    private static readonly SphereMesh m_Ball = new() { Radius = 1.03f, Height = 2.06f, RadialSegments = 20, Rings = 10 };
    private static Shader? m_Shader;
    private static Shader? m_ShadowShader;

    private readonly ShaderMaterial m_Material;
    private readonly ShaderMaterial m_ShadowMaterial;
    private readonly MeshInstance3D m_Body;
    private readonly MeshInstance3D m_Shadow;
    private readonly float m_Radius;
    private readonly float m_Seconds;
    private float m_Age;

    /// <summary>Soft round picture for flames and small dust.</summary>
    public static GradientTexture2D Puff { get; } = new()
    {
        Width = 128,
        Height = 128,
        Gradient = new Gradient { Colors = [Colors.White, new Color(1, 1, 1, 0.92f), new Color(1, 1, 1, 0)], Offsets = [0, 0.45f, 1] },
        Fill = GradientTexture2D.FillEnum.Radial,
        FillFrom = new Vector2(0.5f, 0.5f),
        FillTo = new Vector2(1, 0.5f),
    };

    /// <param name="open">Share of the sky that can be seen from there, 0 in a closed room.</param>
    /// <param name="sunAt">Share of the sun that gets to a place around the cloud, seen from its own place.</param>
    public SmokeCloud(float radius, float seconds, SmokeLight light, float open, Func<Vector3, float> sunAt)
    {
        m_Radius = radius;
        m_Seconds = seconds;
        m_Material = new ShaderMaterial { Shader = m_Shader ??= new Shader { Code = Code } };
        m_ShadowMaterial = new ShaderMaterial { Shader = m_ShadowShader ??= new Shader { Code = ShadowCode } };
        m_Material.SetShaderParameter("billows", GD.Load<Texture3D>("res://effects/smoke_billows.png"));
        m_ShadowMaterial.SetShaderParameter("billows", GD.Load<Texture3D>("res://effects/smoke_billows.png"));
        m_Material.SetShaderParameter("radius", radius);
        m_Material.SetShaderParameter("extent", m_Extent);
        m_Material.SetShaderParameter("middle_height", MiddleHeight);
        // Even a closed room is never black, lamps and doors light it for everything else too.
        float share = Mathf.Lerp(0.45f, 1, open);
        // The corners alone would miss the shadow of a post that falls between them.
        float[] corners = new float[8];
        Vector3 inside = Vector3.Up * radius * 0.55f;
        float middle = sunAt(inside);
        for (int i = 0; i < corners.Length; i++)
        {
            Vector3 aside = new Vector3((i % 2) - 0.5f, (i / 4 * 0.8f) - 0.4f, (i / 2 % 2) - 0.5f) * radius;
            corners[i] = (sunAt(inside + (aside * 1.3f)) + sunAt(inside + (aside * 0.7f)) + middle) / 3;
        }

        m_Material.SetShaderParameter("sun_corners", corners);
        // Little gets to the middle: the same shares as in the shader, then as bright as the finished picture shows it.
        Vector3 inner = 0.7f * ((((light.Sky * 0.28f) + (light.Ground * 0.15f)) * share) + (light.Sun * 0.14f * middle));
        Inside = new Color(Mathf.Pow(inner.X, 0.45f), Mathf.Pow(inner.Y, 0.45f), Mathf.Pow(inner.Z, 0.45f)).Clamp();
        m_Material.SetShaderParameter("to_sun", light.ToSun);
        m_Material.SetShaderParameter("sky_light", light.Sky * share);
        m_Material.SetShaderParameter("ground_light", light.Ground * share);
        m_Body = new MeshInstance3D { Mesh = m_Ball, MaterialOverride = m_Material, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, GIMode = GeometryInstance3D.GIModeEnum.Disabled };
        m_Shadow = new MeshInstance3D { Mesh = m_Ball, MaterialOverride = m_ShadowMaterial, CastShadow = GeometryInstance3D.ShadowCastingSetting.ShadowsOnly, GIMode = GeometryInstance3D.GIModeEnum.Disabled };
        AddChild(m_Body);
        AddChild(m_Shadow);
        Show();
    }

    /// <summary>What somebody sees who stands in the middle of it.</summary>
    public Color Inside { get; }

    public bool IsOver => m_Age >= m_Seconds;

    public float DensityAt(Vector3 position)
    {
        Vector3 middle = Position + new Vector3(0, m_Radius * MiddleHeight, 0);
        float share = position.DistanceTo(middle) / (m_Radius * Grown);
        return share >= 1 ? 0 : Mathf.Clamp((1 - share) * 3, 0, 0.97f) * Visibility;
    }

    /// <summary>Fast at first, then the air slows it down.</summary>
    private float Grown
    {
        get
        {
            float left = Mathf.Clamp(1 - (m_Age / GrowSeconds), 0, 1);
            return 1 - (0.75f * left * left);
        }
    }

    private float Visibility => Mathf.Clamp((m_Seconds - m_Age) / Mathf.Min(FadeSeconds, m_Seconds), 0, 1);

    public override void _EnterTree() => m_Material.SetShaderParameter("start", Position * new Vector3(0.37f, 0.61f, 0.43f));

    public override void _Process(double delta)
    {
        m_Age += (float)delta;
        if (IsOver)
        {
            QueueFree();
            return;
        }

        Show();
    }

    private new void Show()
    {
        float size = m_Radius * Grown;
        m_Material.SetShaderParameter("grown", Grown);
        m_Material.SetShaderParameter("left", Visibility);
        m_Material.SetShaderParameter("seconds", m_Age);
        m_ShadowMaterial.SetShaderParameter("strength", Visibility);
        m_Body.Position = m_Shadow.Position = Vector3.Up * size * MiddleHeight;
        // The lower half reaches further down than the ground, so it is wide where it touches it.
        m_Body.Scale = size * m_Extent * new Vector3(1, 1.67f, 1);
        m_Shadow.Scale = Vector3.One * size * 0.82f;
    }
}
