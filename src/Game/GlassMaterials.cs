using Godot;

namespace SubnetZero.Game;

/// <summary>What broken glass looks like: shards that fly and stay on the ground, cracks, and the room behind a window.</summary>
public static class GlassMaterials
{
    /// <summary>
    /// Every shard flies on its own, but all shards of a window are one mesh: the graphics card moves them. CUSTOM0 is the start
    /// and the second it lands, CUSTOM1 the speed and the second it begins to fall, CUSTOM2 the axis and the angle that it has turned when it lies flat.
    /// </summary>
    private const string ShardCode = """
        shader_type spatial;
        render_mode cull_disabled, depth_draw_never;
        uniform float age = 100.0;
        varying float edge;

        vec3 turned(vec3 v, vec3 axis, float angle) {
            return v * cos(angle) + cross(axis, v) * sin(angle) + axis * dot(axis, v) * (1.0 - cos(angle));
        }

        void vertex() {
            float t = clamp(age - CUSTOM1.w, 0.0, CUSTOM0.w);
            float share = t / max(CUSTOM0.w, 0.001);
            float angle = CUSTOM2.w * share;
            VERTEX = CUSTOM0.xyz + CUSTOM1.xyz * t - vec3(0.0, 4.905 * t * t, 0.0) + turned(VERTEX, CUSTOM2.xyz, angle);
            NORMAL = turned(NORMAL, CUSTOM2.xyz, angle);
            edge = COLOR.a;
        }

        void fragment() {
            float facing = abs(dot(NORMAL, VIEW));
            float rim = pow(1.0 - facing, 4.0);
            ALBEDO = COLOR.rgb;
            ROUGHNESS = 0.05;
            METALLIC = 0.0;
            SPECULAR = 0.85;
            ALPHA = clamp(edge + rim * 0.5, 0.0, 0.95);
        }
        """;

    /// <summary>
    /// A room that is only calculated. UV is the place on the glass in meters, CUSTOM0 the walls to the left, below, to the right
    /// and above, CUSTOM1 the depth, a number for the looks and the brightness.
    /// </summary>
    private const string RoomCode = """
        shader_type spatial;
        render_mode specular_disabled;
        varying vec3 place;
        varying vec3 eye;
        varying flat vec4 walls;
        varying flat vec4 look;

        float noise(vec2 p) {
            return fract(sin(dot(floor(p), vec2(12.9898, 78.233))) * 43758.5453);
        }

        void vertex() {
            place = VERTEX;
            eye = (inverse(MODEL_MATRIX) * vec4(CAMERA_POSITION_WORLD, 1.0)).xyz;
            walls = CUSTOM0;
            look = CUSTOM1;
        }

        void fragment() {
            vec3 way = normalize(place - eye);
            way.z = min(way.z, -0.0001);
            vec3 side = vec3(way.x > 0.0 ? walls.z : walls.x, way.y > 0.0 ? walls.w : walls.y, -look.x);
            vec3 far = (side - place) / (abs(way) + 1e-5) * sign(way + 1e-6);
            far = abs(far);
            float t = min(far.x, min(far.y, far.z));
            vec3 hit = place + way * t;
            vec3 color = mix(vec3(0.42, 0.38, 0.31), vec3(0.34, 0.37, 0.36), look.y);
            float corner = 1.0;
            if (t == far.z) {
                // A door in the back wall and a cupboard next to it
                float door = walls.x + (walls.z - walls.x) * (0.25 + 0.4 * look.y);
                vec2 q = vec2(hit.x - door, hit.y - walls.y);
                if (abs(q.x) < 0.45 && q.y < 2.05) {
                    color = abs(q.x) < 0.39 && q.y < 1.99 ? vec3(0.05, 0.045, 0.04) : vec3(0.3, 0.24, 0.17);
                } else if (abs(q.x - 1.25) < 0.5 && q.y < 1.7) {
                    color = vec3(0.17, 0.11, 0.07) * (abs(q.x - 1.25) < 0.012 ? 0.4 : 1.0);
                }
                corner = smoothstep(0.0, 0.5, min(hit.x - walls.x, walls.z - hit.x));
            } else if (t == far.y) {
                color = way.y > 0.0 ? vec3(0.5, 0.49, 0.45) : vec3(0.24, 0.16, 0.1) * (0.8 + 0.3 * noise(vec2(hit.x * 7.0, floor(hit.x * 7.0) + hit.z * 0.7)));
                corner = smoothstep(0.0, 0.5, min(look.x + hit.z, min(hit.x - walls.x, walls.z - hit.x)));
            } else {
                corner = smoothstep(0.0, 0.5, look.x + hit.z);
            }
            // Daylight only comes in through the window.
            float light = 0.5 / (1.0 + 0.1 * t * t) + 0.1;
            ALBEDO = color * light * (0.55 + 0.45 * corner) * look.z;
            if (look.w > 1.5) {
                // Behind glass bricks there is only the sky.
                ALBEDO = vec3(0.0);
                EMISSION = mix(vec3(0.62, 0.7, 0.76), vec3(0.42, 0.58, 0.8), clamp(way.y + 0.5, 0.0, 1.0));
            } else if (look.w > 0.5) {
                EMISSION = color * vec3(1.0, 0.76, 0.5) * (0.5 + 0.5 * corner) * 0.75;
            }
            ROUGHNESS = 1.0;
            NORMAL = normalize((VIEW_MATRIX * MODEL_MATRIX * vec4(0.0, 0.0, 1.0, 0.0)).xyz);
        }
        """;

    private static Shader? m_ShardShader;
    private static ShaderMaterial? m_Room;
    private static StandardMaterial3D? m_Cracks;
    private static StandardMaterial3D? m_Teeth;

    /// <summary>One for each window, because each of them has its own time.</summary>
    public static ShaderMaterial CreateShards() => new() { Shader = m_ShardShader ??= new Shader { Code = ShardCode } };

    public static ShaderMaterial Room => m_Room ??= new ShaderMaterial { Shader = new Shader { Code = RoomCode } };

    /// <summary>White lines and crushed glass. The strength is the alpha of the corners.</summary>
    public static StandardMaterial3D Cracks => m_Cracks ??= new StandardMaterial3D
    {
        VertexColorUseAsAlbedo = true,
        Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        Roughness = 0.35f,
        MetallicSpecular = 0.8f,
        CullMode = BaseMaterial3D.CullModeEnum.Disabled,
    };

    /// <summary>What is left in the frame.</summary>
    public static StandardMaterial3D Teeth => m_Teeth ??= new StandardMaterial3D
    {
        VertexColorUseAsAlbedo = true,
        Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        Roughness = 0.05f,
        MetallicSpecular = 0.85f,
        CullMode = BaseMaterial3D.CullModeEnum.Disabled,
    };
}
