using System;
using System.Linq;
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
    private static readonly Vector3 m_Extent = new(1.38f, 1.24f, 1.38f);
    private const float MiddleHeight = 0.45f;

    private const string Mode = "shader_type spatial;\nrender_mode blend_mix, depth_draw_never, depth_test_disabled, cull_front, ambient_light_disabled, specular_disabled";

    /// <summary>Closer than this, in radii, lamps light the smoke through walls: up close shadows are not worth their price, and the smoke fills the picture.</summary>
    private const float NearShare = 1.2f;

    private const string Code = EffectMaterials.Depth + """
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
        // How much of the sun gets to 3 x 3 x 3 places: x first, then z, then y.
        uniform float sun_places[27];
        uniform vec3 extent = vec3(1.0);
        const float THICK = 3.6;
        const vec3 TONE = vec3(0.70, 0.705, 0.715);
        varying vec3 place;
        varying flat vec3 origin;
        varying float sunlit;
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

        // 1 in the middle, 0 at the edge. Big lumps, different for every cloud, and a wide foot on the ground.
        float inside_of(vec3 q) {
            vec3 a = sin(q.yzx * 3.9 + q.zxy * 2.3 + start * 9.0);
            float lump = 0.12 + 0.04 * (a.x + a.y + a.z) + 0.15 * smoothstep(-0.2, 0.3, q.y);
            return 1.0 - length(q) * (1.0 + lump);
        }

        // 0 to 1. The fine part only matters to the eye and not to the light, and right in front of the eye it is a blur anyway.
        float thickness(vec3 p, float inside, float fine) {
            if (inside <= 0.0) {
                return 0.0;
            }
            // The billows grow with the cloud, roll outwards and rise a little.
            vec3 at = p * 0.62 / (radius * mix(grown, 1.0, 0.25));
            at += vec3(0.013, -0.028, 0.009) * seconds + start;
            float d = inside * 5.4 - (1.0 - textureLod(billows, at, 0.0).r) * (0.95 + (1.0 - left) * 2.2);
            if (d < 0.9) {
                float torn = 0.5;
                if (fine > 0.0) {
                    torn = mix(torn, 1.0 - textureLod(billows, at * 3.7 + vec3(0.3, -0.03 * seconds, 0.7), 0.0).r, fine);
                }
                d -= torn * 0.42;
            }
            return clamp(d * 1.7, 0.0, 1.0);
        }

        // The shadow of a wall has no sharp edge in smoke, so a few places are enough.
        float sun_at(vec3 p) {
            vec3 at = clamp((p / radius - vec3(0.0, 0.1, 0.0)) / vec3(0.8, 0.45, 0.8) + 1.0, 0.0, 1.999);
            ivec3 low = ivec3(at);
            vec3 on = smoothstep(0.0, 1.0, fract(at));
            float sum = 0.0;
            for (int i = 0; i < 8; i++) {
                ivec3 step_on = ivec3(i & 1, (i >> 1) & 1, i >> 2);
                vec3 share = mix(1.0 - on, on, vec3(step_on));
                ivec3 place_of = low + step_on;
                sum += share.x * share.y * share.z * sun_places[place_of.x + place_of.z * 3 + place_of.y * 9];
            }
            return sum;
        }

        // Entry and exit of a ray through the round space around a middle, or nothing.
        vec2 through(vec3 from, vec3 way, vec3 size) {
            vec3 f = from / size, w = way / size;
            float a = dot(w, w), b = dot(f, w), c = dot(f, f) - 1.0, h = b * b - a * c;
            return h <= 0.0 ? vec2(1.0, 0.0) : (vec2(-sqrt(h), sqrt(h)) - b) / a;
        }

        void fragment() {
            vec3 middle = origin;
            vec3 eye = CAMERA_POSITION_WORLD - middle;
            vec3 way = normalize(place - CAMERA_POSITION_WORLD);
            float size = radius * grown;
            vec2 span = through(eye, way, size * extent * vec3(1.0, 1.67, 1.0));
            float ahead = -(VIEW_MATRIX * vec4(way, 0.0)).z;
            float room = room_behind(SCREEN_UV, 0.0, INV_PROJECTION_MATRIX) / ahead;
            span = vec2(max(span.x, 0.02), min(span.y, room));
            if (span.x >= span.y) {
                discard;
            }
            float pace = 0.055 * size;
            float dots = fract(52.9829189 * fract(dot(floor(FRAGCOORD.xy), vec2(0.06711056, 0.00583715))));
            float t = span.x + min(pace, span.y - span.x) * dots;
            float rest = 1.0, far = 0.0, sun = 0.0, lit = -1.0;
            // The smoke between two looks is as thick as both together, otherwise long steps show as a pattern of dots.
            float last = span.x, last_d = 0.0;
            vec2 open = vec2(0.0);
            for (int i = 0; i < 40 && rest > 0.05; i++) {
                vec3 p = eye + way * t;
                vec3 q = share_of(p);
                float inside = inside_of(q);
                // Deeper in, everything looks the same: long steps, and the light is known without looking.
                float deep = smoothstep(-0.3, 0.7, inside * 5.4 - 0.95 - (1.0 - left) * 2.2);
                float stride = pace * (1.0 + 2.5 * deep);
                float d = thickness(p, inside, smoothstep(0.6, 2.0, t));
                if (d + last_d > 0.003) {
                    float stopped = rest * (1.0 - exp(-0.5 * (d + last_d) * THICK * left * (t - last)));
                    if (stopped > 0.05 || lit < 0.0) {
                        // What lies between here and the sun. Light finds its way around some of it.
                        float shade = 0.2 * d + max(0.0, inside_of(q + to_sun * 0.4)) * 2.2;
                        float before = 1.0;
                        if (deep < 0.95) {
                            vec3 on = p + to_sun * 0.16 * size;
                            before = mix(thickness(on, inside_of(share_of(on)), 0.0), 1.0, deep);
                        }
                        shade += 2.2 * before;
                        lit = 0.92 * exp(-1.7 * shade) + 0.25 * exp(-0.3 * shade);
                    }
                    sun += stopped * lit;
                    float under = clamp(inside, 0.0, 1.0);
                    float crease = 1.0 - 0.5 * clamp(d - 0.25, 0.0, 1.0);
                    // Near the ground little of the sky is left.
                    float height = clamp((p.y / size + 0.45) * 2.2, 0.0, 1.0);
                    open += stopped * crease * mix(0.55, 1.0, height) * vec2(clamp(0.62 + 0.45 * q.y - under * 0.35, 0.3, 1.0), clamp(0.5 - 0.6 * q.y - under * 0.3, 0.16, 1.0));
                    far += stopped * 0.5 * (t + last);
                    rest -= stopped;
                }
                last = t;
                last_d = d;
                if (t >= span.y) {
                    break;
                }
                if (d > 0.003) {
                    t = min(t + stride, span.y);
                } else {
                    t = min(span.y, t + max(pace * 1.3, -inside * size * 0.7));
                }
            }
            float whole = 1.0 - rest;
            // The ground and the walls next to it get less light.
            float beside = 0.0;
            if (rest > 0.05 && span.y >= room - 0.001) {
                float gap = 1.0 - inside_of(share_of(eye + way * span.y));
                beside = 0.55 * rest * left * (1.0 - smoothstep(0.75, 1.12, gap));
            }
            if (whole + beside < 0.004) {
                discard;
            }
            whole = max(whole, 0.0001);
            float smoke = whole / (whole + beside);
            // Hides the rings that the few shades of a screen would show in an even surface.
            smoke *= 1.0 + 0.015 * (dots - 0.5);
            sunlit = sun / whole;
            ALBEDO = TONE * smoke;
            EMISSION = TONE * smoke * (sky_light * open.x + ground_light * open.y) / whole;
            ALPHA = clamp((whole + beside) / 0.95, 0.0, 1.0);
            ROUGHNESS = 1.0;
            // The shadows of lamps are asked for where most of the smoke is, but not within the shadow of the cloud itself.
            vec3 seen = eye + way * (far / whole);
            float inner = max(0.0, through(seen, to_sun, size * vec3(0.92)).y);
            seen += to_sun * (min(inner, 0.34 * size) + 0.12);
            rough_sun = sun_at(eye + way * (far / whole));
            NORMAL = normalize((VIEW_MATRIX * vec4(to_sun, 0.0)).xyz);
            LIGHT_VERTEX = (VIEW_MATRIX * vec4(seen + middle, 1.0)).xyz;
        }

        void light() {
            if (LIGHT_IS_DIRECTIONAL) {
                // A second sun without shadows fills the shade for other things.
                float is_sun = step(0.995, dot(LIGHT, normalize((VIEW_MATRIX * vec4(to_sun, 0.0)).xyz)));
                float along = max(0.0, dot(-VIEW, LIGHT));
                DIFFUSE_LIGHT += LIGHT_COLOR / PI * rough_sun * is_sun * sunlit * (1.0 + 0.9 * along * along * along * along);
            } else {
                DIFFUSE_LIGHT += LIGHT_COLOR / PI * ATTENUATION * 0.8;
            }
        }
        """;

    private const string FarCode = Mode + ";\n" + Code;
    private const string NearCode = Mode + ", shadows_disabled;\n" + Code;

    /// <summary>For <see cref="ShaderPrograms"/>.</summary>
    public static System.Collections.Generic.IEnumerable<string> Programs => [FarCode, NearCode, ShadowCode];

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
            if (dense + abs(NORMAL.z) * 1.5 < 0.85 + (1.0 - strength) * 2.4) {
                discard;
            }
        }
        """;

    private static readonly SphereMesh m_Ball = new() { Radius = 1.03f, Height = 2.06f, RadialSegments = 20, Rings = 10 };
    private static Shader? m_Shader;
    private static Shader? m_NearShader;
    private static Shader? m_ShadowShader;

    private readonly ShaderMaterial m_Material;
    private readonly ShaderMaterial m_NearMaterial;
    private readonly ShaderMaterial m_ShadowMaterial;
    private readonly MeshInstance3D m_Body;
    private readonly MeshInstance3D m_Near;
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
        m_Material = new ShaderMaterial { Shader = m_Shader ??= ShaderPrograms.Get(FarCode) };
        m_NearMaterial = new ShaderMaterial { Shader = m_NearShader ??= ShaderPrograms.Get(NearCode) };
        m_ShadowMaterial = new ShaderMaterial { Shader = m_ShadowShader ??= ShaderPrograms.Get(ShadowCode) };
        Set("billows", GD.Load<Texture3D>("res://effects/smoke_billows.png"));
        m_ShadowMaterial.SetShaderParameter("billows", GD.Load<Texture3D>("res://effects/smoke_billows.png"));
        Set("radius", radius);
        Set("extent", m_Extent);
        // Even a closed room is never black, lamps and doors light it for everything else too.
        float share = Mathf.Lerp(0.45f, 1, open);
        // Between two places a post could hide, so each looks at a second one as well.
        float[] places = new float[27];
        Vector3 inside = Vector3.Up * radius * 0.55f;
        for (int i = 0; i < places.Length; i++)
        {
            Vector3 aside = new Vector3(((i % 3) - 1) * 0.8f, ((i / 9) - 1) * 0.45f, ((i / 3 % 3) - 1) * 0.8f) * radius;
            places[i] = (sunAt(inside + aside) + sunAt(inside + (aside * 0.6f))) / 2;
        }

        // Light spreads in smoke: what the sun does not reach still gets some of it from the rest of the cloud.
        float mean = places.Average();
        places = Array.ConvertAll(places, share => Mathf.Lerp(mean, share, 0.7f));
        float middle = places[13];
        Set("sun_places", places);
        // Little gets to the middle: the same shares as in the shader, then as bright as the finished picture shows it.
        Vector3 inner = 0.7f * ((((light.Sky * 0.28f) + (light.Ground * 0.15f)) * share) + (light.Sun * 0.14f * middle));
        Inside = new Color(Mathf.Pow(inner.X, 0.45f), Mathf.Pow(inner.Y, 0.45f), Mathf.Pow(inner.Z, 0.45f)).Clamp();
        Set("to_sun", light.ToSun);
        Set("sky_light", light.Sky * share);
        Set("ground_light", light.Ground * share);
        m_Body = new MeshInstance3D { Mesh = m_Ball, MaterialOverride = m_Material, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, GIMode = GeometryInstance3D.GIModeEnum.Disabled };
        m_Near = new MeshInstance3D { Mesh = m_Ball, MaterialOverride = m_NearMaterial, Visible = radius < 0.1f, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, GIMode = GeometryInstance3D.GIModeEnum.Disabled };
        m_Shadow = new MeshInstance3D { Mesh = m_Ball, MaterialOverride = m_ShadowMaterial, CastShadow = GeometryInstance3D.ShadowCastingSetting.ShadowsOnly, GIMode = GeometryInstance3D.GIModeEnum.Disabled };
        AddChild(m_Body);
        AddChild(m_Near);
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

    public override void _EnterTree() => Set("start", Position * new Vector3(0.37f, 0.61f, 0.43f));

    public override void _Process(double delta)
    {
        m_Age += (float)delta;
        if (IsOver)
        {
            QueueFree();
            return;
        }

        Show();
        ShowNearOrFar();
    }

    private new void Show()
    {
        float size = m_Radius * Grown;
        Set("grown", Grown);
        Set("left", Visibility);
        Set("seconds", m_Age);
        m_ShadowMaterial.SetShaderParameter("strength", Visibility);
        m_Body.Position = m_Near.Position = m_Shadow.Position = Vector3.Up * size * MiddleHeight;
        // The lower half reaches further down than the ground, so it is wide where it touches it.
        m_Body.Scale = m_Near.Scale = size * m_Extent * new Vector3(1, 1.67f, 1);
        m_Shadow.Scale = Vector3.One * size * 0.82f;
    }

    private void Set(string name, Variant value)
    {
        m_Material.SetShaderParameter(name, value);
        m_NearMaterial.SetShaderParameter(name, value);
    }

    /// <summary>Both look the same at this distance. The tiny sample shows both, so that the graphics card knows them before the first grenade.</summary>
    private void ShowNearOrFar()
    {
        if (m_Radius < 0.1f || GetViewport()?.GetCamera3D() is not { } camera)
        {
            return;
        }

        bool near = camera.GlobalPosition.DistanceTo(m_Body.GlobalPosition) < NearShare * m_Radius * Grown;
        m_Near.Visible = near;
        m_Body.Visible = !near;
    }
}
