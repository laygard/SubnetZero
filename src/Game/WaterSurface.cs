using Godot;

namespace SubnetZero.Game;

/// <summary>Moving water for surfaces of map models that are called "water". It only looks like water: what is solid is decided by the boxes of the map.</summary>
public static class WaterSurface
{
    public const string Name = "water";

    private const string Code = """
        shader_type spatial;
        render_mode blend_mix, depth_draw_opaque, cull_disabled, diffuse_burley, specular_schlick_ggx;

        uniform vec3 shallow : source_color = vec3(0.34, 0.68, 0.74);
        uniform vec3 deep : source_color = vec3(0.05, 0.25, 0.34);

        varying vec3 world_place;

        void vertex() {
            world_place = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
        }

        vec2 slope(vec2 place, vec2 direction, float waves, float speed, float height) {
            return direction * cos(dot(place, direction) * waves + TIME * speed) * height;
        }

        void fragment() {
            vec2 place = world_place.xz;
            vec2 sum = slope(place, vec2(0.8, 0.6), 2.3, 1.1, 0.030);
            sum += slope(place, vec2(-0.6, 0.8), 3.7, 1.5, 0.028);
            sum += slope(place, vec2(0.28, -0.96), 6.1, 2.1, 0.022);
            sum += slope(place + sum * 2.0, vec2(-0.96, -0.28), 9.7, 2.9, 0.018);
            vec3 up = normalize(vec3(-sum.x, 1.0, -sum.y));
            NORMAL = normalize((VIEW_MATRIX * vec4(up, 0.0)).xyz);
            // Flat views reflect, steep ones show the ground.
            float flat_view = pow(1.0 - clamp(abs(dot(NORMAL, VIEW)), 0.0, 1.0), 3.0);
            ALBEDO = mix(shallow, deep, flat_view);
            ROUGHNESS = 0.05;
            SPECULAR = 0.6;
            ALPHA = mix(0.38, 0.88, flat_view);
        }
        """;

    public static ShaderMaterial Create() => new() { ResourceName = Name, Shader = new Shader { Code = Code } };
}
