using Godot;

namespace SubnetZero.Game;

/// <summary>
/// Moving water for surfaces of map models that are called "water". It only looks like water: what is solid is decided by the
/// boxes of the map. Steps, bullets and explosions send rings over it.
/// </summary>
public sealed class WaterSurface
{
    public const string Name = "water";
    private const int Rings = 24;

    private const string Code = """
        shader_type spatial;
        render_mode blend_mix, depth_draw_opaque, cull_disabled, diffuse_burley, specular_schlick_ggx;

        """ + Rain.Code + """
        const int RINGS = 24;
        // See RayLight
        global uniform sampler2D ray_mirror : filter_linear, repeat_disable;
        global uniform vec4 ray_size;
        global uniform sampler2D ray_lens_mirror : filter_linear, repeat_disable;
        global uniform vec4 ray_lens_size;

        vec4 mirrored(vec2 uv, bool in_lens) {
            return in_lens ? textureLod(ray_lens_mirror, uv, 0.0) : textureLod(ray_mirror, uv, 0.0);
        }
        uniform vec3 shallow : source_color = vec3(0.34, 0.68, 0.74);
        uniform vec3 deep : source_color = vec3(0.05, 0.25, 0.34);
        uniform float clock = 0.0;
        // 0 is clear like in a pool, 1 is a flood that hides the ground
        uniform float murk = 0.0;
        // How much the color of a flood shines by itself inside of a building
        uniform float glow = 1.5;
        // Light inside of a building. Without it the surface would mirror the sky, and each renderer in its own way.
        instance uniform vec4 room : source_color = vec4(0.0);
        // x, z, start time, strength
        uniform vec4 waves_of[RINGS];

        varying vec3 world_place;

        void vertex() {
            world_place = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
        }

        vec2 slope(vec2 place, vec2 direction, float waves, float speed, float height) {
            return direction * cos(dot(place, direction) * waves + TIME * speed) * height;
        }

        // Bright lines of light on the ground, where several waves meet
        float light_lines(vec2 place) {
            vec2 p = place * 2.6;
            float sum = 0.0;
            for (int i = 1; i < 4; i++) {
                float n = float(i);
                p += vec2(sin(p.y * 1.3 + TIME * 0.7 + n * 1.7), cos(p.x * 1.2 - TIME * 0.6 + n * 2.3)) * 0.62;
                sum += 1.0 - abs(sin(p.x + p.y * 0.6 + n));
            }
            return pow(clamp(sum / 3.0, 0.0, 1.0), 5.0);
        }

        void fragment() {
            vec2 place = world_place.xz;
            vec2 sum = slope(place, vec2(0.8, 0.6), 2.3, 1.1, 0.030);
            sum += slope(place, vec2(-0.6, 0.8), 3.7, 1.5, 0.028);
            sum += slope(place, vec2(0.28, -0.96), 6.1, 2.1, 0.022);
            sum += slope(place + sum * 2.0, vec2(-0.96, -0.28), 9.7, 2.9, 0.018);
            float foam = 0.0;
            float drops = 1.0;
            for (int i = 0; i < RINGS; i++) {
                float age = clock - waves_of[i].z;
                if (waves_of[i].w <= 0.0 || age < 0.0 || age > 5.0) {
                    continue;
                }
                vec2 way = place - waves_of[i].xy;
                float far = length(way);
                float front = 0.12 + age * 1.5;
                float gap = far - front;
                float wide = 0.16 + age * 0.22;
                float strength = waves_of[i].w * exp(-age * 0.8) * exp(-(gap * gap) / (wide * wide));
                sum += way / max(far, 0.02) * cos(gap * 15.0) * strength * 0.42;
                foam += smoothstep(0.45, 1.6, strength * (0.6 + 0.4 * sin(far * 31.0 + atan(way.y, way.x) * 9.0)));
            }
            if (rain.x > 0.0 && rain.w < 0.5) {
                // Below a roof there is nothing to calculate.
                float clear = (1.0 - smoothstep(10.0, 26.0, length(VERTEX))) * under_sky(world_place);
                if (clear > 0.0) {
                    // Larger ones than in a puddle, the water is deep.
                    vec3 lean = rings(place * 0.62) * clear * 0.28;
                    sum += lean.xy;
                    drops = ring_light(lean, world_place, CAMERA_POSITION_WORLD);
                }
            }
            vec3 up = normalize(vec3(-sum.x, 1.0, -sum.y));
            NORMAL = normalize((VIEW_MATRIX * vec4(up, 0.0)).xyz);
            // Flat views reflect, steep ones show the ground.
            float flat_view = pow(1.0 - clamp(abs(dot(NORMAL, VIEW)), 0.0, 1.0), 3.0);
            float bright = light_lines(place + sum * 1.5) * (1.0 - flat_view);
            ALBEDO = mix(mix(shallow, deep, flat_view), mix(vec3(0.045, 0.115, 0.105), vec3(0.02, 0.06, 0.062), flat_view), murk) + vec3(0.55, 0.62, 0.55) * bright * (1.0 - murk * 0.9) + vec3(foam * 0.28);
            ALBEDO *= drops;
            ROUGHNESS = mix(0.05, 0.5, clamp(foam, 0.0, 1.0));
            SPECULAR = 0.6;
            if (room.a > 0.0) {
                // The ceiling is dark, walls and windows are bright.
                float up_share = abs(reflect(-VIEW, NORMAL).x * INV_VIEW_MATRIX[0].y + reflect(-VIEW, NORMAL).y * INV_VIEW_MATRIX[1].y + reflect(-VIEW, NORMAL).z * INV_VIEW_MATRIX[2].y);
                RADIANCE = vec4(room.rgb * mix(1.0, 0.3, smoothstep(0.02, 0.6, up_share)), room.a);
                // Even light is not the same in all renderers, so the color of the water shines by itself.
                EMISSION = ALBEDO * room.rgb * glow;
                ALBEDO *= 0.15;
            }
            vec3 mirror = vec3(0.0);
            float share = 0.0;
            // Real rays know what is around it. The waves bend the picture, near ones more, and most of all up and down.
            bool in_lens = ray_lens_size.w > 0.0 && abs(VIEWPORT_SIZE.x - ray_lens_size.x) + abs(VIEWPORT_SIZE.y - ray_lens_size.y) < 0.5;
            if (in_lens || (ray_size.w > 0.0 && abs(VIEWPORT_SIZE.x - ray_size.x) + abs(VIEWPORT_SIZE.y - ray_size.y) < 2.5)) {
                vec2 lean = NORMAL.xy - (VIEW_MATRIX * vec4(0.0, 1.0, 0.0, 0.0)).xy;
                vec2 bend = vec2(lean.x, -lean.y * 1.6) * 0.8 / (1.0 + 0.12 * length(VERTEX));
                vec4 image = mirrored(SCREEN_UV + bend, in_lens);
                if (image.a < 1.9) {
                    image = mirrored(SCREEN_UV, in_lens);
                }
                if (image.a > 1.5) {
                    mirror = image.rgb;
                    share = 0.05 + 0.95 * pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 4.0);
                    share *= 1.0 - 0.7 * clamp(foam, 0.0, 1.0);
                    // Whatever is not mirrored goes into the water, so its own color is weaker.
                    ALBEDO *= 0.75 * (1.0 - share);
                    EMISSION *= 1.0 - share;
                    RADIANCE = vec4(0.0, 0.0, 0.0, 1.0);
                }
            }
            ALPHA = clamp(mix(mix(0.38, 0.88, flat_view), mix(0.8, 0.95, flat_view), murk) + bright * 0.18 * (1.0 - murk) + foam * 0.35 + abs(drops - 1.0) * 0.5, 0.0, 0.96);
            // Clear water mirrors as well as a murky one. Dividing takes away what the opacity would take.
            ALPHA = mix(ALPHA, 1.0, share * 0.9);
            EMISSION += mirror * share / ALPHA;
        }
        """;

    /// <summary>For <see cref="ShaderPrograms"/>.</summary>
    public static System.Collections.Generic.IEnumerable<string> Programs => [Code];

    private readonly Vector4[] m_Rings = new Vector4[Rings];
    private float m_Clock = 10;
    private int m_Next;
    private float m_Quiet = 10;

    public ShaderMaterial Material { get; } = new() { ResourceName = Name, Shader = ShaderPrograms.Get(Code) };

    /// <param name="strength">1 for a step, 5 for an explosion.</param>
    /// <param name="age">Seconds since it began, for pictures.</param>
    public void AddRing(Vector3 place, float strength, float age = 0)
    {
        m_Rings[m_Next] = new Vector4(place.X, place.Z, m_Clock - age, strength);
        m_Next = (m_Next + 1) % Rings;
        m_Quiet = 0;
        Material.SetShaderParameter("waves_of", m_Rings);
        Material.SetShaderParameter("clock", m_Clock);
    }

    /// <summary>The same water comes out darker with Compatibility. Both numbers are measured in pictures of the same place.</summary>
    public WaterSurface() => Material.SetShaderParameter("glow", RenderingServer.GetCurrentRenderingMethod() == "gl_compatibility" ? 4 : 1.5f);

    /// <param name="murk">0 for a pool, 1 for a flood.</param>
    public void SetMurk(float murk) => Material.SetShaderParameter("murk", murk);

    public void Advance(float delta)
    {
        // Without rings nothing has to be sent to the graphics card.
        m_Clock += delta;
        m_Quiet += delta;
        if (m_Quiet < 6)
        {
            Material.SetShaderParameter("clock", m_Clock);
        }
    }
}
