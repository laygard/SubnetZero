using Godot;
using SubnetZero.Core;
using SubnetZero.ModApi;

namespace SubnetZero.Game;

/// <summary>
/// Hills, fields and mountains behind a map, with photographs taken from the air. The model says what is forest, field or rock with its colors,
/// the pictures bring stones, bushes and trampled ground into them. Steep places show rock.
/// </summary>
public static class LandscapeSurface
{
    /// <summary>What the land far away is called in a map model.</summary>
    public const string Name = "far";

    private const string Code = """
        shader_type spatial;
        render_mode blend_mix, depth_draw_opaque, cull_back, diffuse_burley, specular_disabled;

        uniform sampler2D albedo_map : source_color, filter_linear_mipmap_anisotropic, repeat_enable, hint_default_white;
        uniform sampler2D normal_map : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
        uniform sampler2D rock_albedo : source_color, filter_linear_mipmap_anisotropic, repeat_enable, hint_default_white;
        uniform sampler2D rock_normal : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
        uniform sampler2D stain_map : filter_linear_mipmap, repeat_enable, hint_default_white;
        uniform float scale = 0.0111;
        uniform float rock_scale = 0.0111;
        // 1 for land under snow, whose pale blue would pass for water otherwise
        uniform float winter = 0.0;
        global uniform vec4 rain;

        varying vec3 place;
        varying vec3 facing;

        void vertex() {
            place = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
            facing = normalize(mat3(MODEL_MATRIX) * NORMAL);
        }

        vec3 unpack(vec3 n) {
            vec2 xy = n.xy * 2.0 - 1.0;
            return vec3(xy, sqrt(max(0.0, 1.0 - dot(xy, xy))));
        }

        // The picture and the same one turned and larger. A soft mask chooses, so nobody finds a pattern on a whole hill.
        void ground(sampler2D colors, sampler2D bumps, vec2 uv, float choice, out vec3 paint, out vec3 bump) {
            const mat2 turn = mat2(vec2(0.45, 0.36), vec2(-0.36, 0.45));
            vec2 other = turn * uv + 0.37;
            vec3 average = max(textureLod(colors, vec2(0.5), 20.0).rgb, vec3(0.01));
            paint = mix(texture(colors, uv).rgb, texture(colors, other).rgb, choice) / average;
            bump = unpack(mix(texture(bumps, uv).rgb, texture(bumps, other).rgb, choice));
        }

        // Bumps and hollows of a hillside, which the model is too coarse for: the larger ones 40 m wide, the smaller ones 12 m.
        float relief(vec2 spot) {
            return texture(stain_map, spot / 290.0 + 0.13).g * 5.0 + texture(stain_map, spot / 83.0 + 0.6).r * 1.1;
        }

        void fragment() {
            vec3 out_side = normalize(facing);
            vec3 tone = COLOR.rgb;
            // Water and houses in the distance have the same material, but nothing blue or grey grows.
            float strongest = max(tone.r, tone.g);
            float land = max(winter, smoothstep(0.1, 0.3, (strongest - tone.b) / max(strongest, 0.001)));

            float choice = smoothstep(0.7, 0.95, texture(stain_map, place.xz / 610.0).r);
            // Trees have the same material too. They are darker than any field and stand upright, stone on them would make them grey.
            float brightness = dot(tone, vec3(0.2126, 0.7152, 0.0722));
            float tree = (1.0 - smoothstep(0.045, 0.06, brightness)) * smoothstep(1.2, 1.4, tone.g / max(tone.b, 0.001)) * step(tone.r, tone.g) * smoothstep(0.12, 0.3, 1.0 - out_side.y);
            vec3 paint;
            vec3 bump;
            ground(albedo_map, normal_map, place.xz * scale, choice, paint, bump);

            // Rock lies free where it is steep, and in some other places.
            vec3 side = abs(out_side);
            vec2 wall = side.y > 0.6 ? place.xz : side.x > side.z ? place.zy : place.xy;
            float bare = texture(stain_map, place.xz / 170.0 + 0.4).g;
            float rocky = smoothstep(0.16, 0.5, 1.0 - out_side.y + (bare - 0.85) * 0.5) * (1.0 - tree);
            if (rocky > 0.01) {
                vec3 stone;
                vec3 edges;
                ground(rock_albedo, rock_normal, wall * rock_scale, choice, stone, edges);
                paint = mix(paint, stone, rocky);
                bump = mix(bump, edges, rocky);
            }

            // Grass stays green in the hollows and turns yellow on the bumps, shrubs stand together in dark spots. Under snow one sees only the bumps.
            float hollow = relief(place.xz);
            vec2 slope = vec2(relief(place.xz + vec2(3.0, 0.0)), relief(place.xz + vec2(0.0, 3.0))) - hollow;
            float meadow = land * (1.0 - tree) * smoothstep(0.55, 0.8, out_side.y);
            float grass = meadow * (1.0 - winter);
            float shrubs = smoothstep(0.62, 0.8, texture(stain_map, place.xz / 47.0 + 0.21).g * (0.55 + 0.6 * bare)) * grass;

            // Its own colors only a little, the model knows better what grows there.
            paint = mix(vec3(dot(paint, vec3(0.2126, 0.7152, 0.0722))), paint, 0.45);
            // Bright stones on all hills at once would be the pattern one sees first, and pale sand would be white in the sun.
            paint = mix(paint, 1.0 + (paint - 1.0) * 0.4, step(vec3(1.0), paint));
            float pale = smoothstep(0.3, 0.7, brightness);
            ALBEDO = tone * mix(vec3(1.0), clamp(paint, 0.0, 1.6) * (1.0 - 0.36 * pale), land);
            ALBEDO *= mix(vec3(1.0), mix(vec3(0.72, 0.84, 0.66), vec3(1.14, 1.05, 0.88), smoothstep(2.6, 5.0, hollow)), grass * 0.8);
            ALBEDO *= mix(vec3(1.0), vec3(0.42, 0.52, 0.38), shrubs * 0.8);
            // Between the twigs one sees leaves, not a dark body.
            ALBEDO *= mix(vec3(1.0), vec3(2.0, 2.3, 1.7), tree);
            // Dry grass and ripe fields only glow in the sun. Below rain clouds they are wet, dull and darker.
            float gloom = smoothstep(0.0, 1.0, rain.x);
            float grey = dot(ALBEDO, vec3(0.2126, 0.7152, 0.0722));
            ALBEDO = mix(ALBEDO, vec3(0.9, 1.0, 0.96) * grey, 0.6 * gloom) * (1.0 - 0.4 * gloom * smoothstep(0.03, 0.2, grey));
            vec3 right = abs(out_side.x) > 0.99 ? vec3(0.0, 0.0, 1.0) : normalize(vec3(1.0, 0.0, 0.0) - out_side * out_side.x);
            vec3 up = cross(out_side, right);
            vec3 bent = normalize(out_side * bump.z + (right * bump.x + up * bump.y) * land);
            bent = normalize(bent - vec3(slope.x, 0.0, slope.y) * 0.3 * meadow);
            NORMAL = normalize((VIEW_MATRIX * vec4(bent, 0.0)).xyz);
            ROUGHNESS = 1.0;
        }
        """;

    /// <summary>For <see cref="ShaderPrograms"/>.</summary>
    public static System.Collections.Generic.IEnumerable<string> Programs => [Code];

    private static Shader? m_Shader;

    /// <param name="ground">Grass and earth from above.</param>
    /// <param name="rock">What the steep places show.</param>
    public static ShaderMaterial Create((Texture2D? Albedo, Texture2D? Normal, MaterialInfo Info) ground, (Texture2D? Albedo, Texture2D? Normal, MaterialInfo Info) rock, Texture2D stains)
    {
        m_Shader ??= ShaderPrograms.Get(Code);
        var material = new ShaderMaterial { ResourceName = Name, Shader = m_Shader };
        foreach ((string name, Texture2D? picture) in new[] { ("albedo_map", ground.Albedo), ("normal_map", ground.Normal), ("rock_albedo", rock.Albedo), ("rock_normal", rock.Normal), ("stain_map", stains) })
        {
            if (picture is not null)
            {
                material.SetShaderParameter(name, picture);
            }
        }

        material.SetShaderParameter("scale", 1 / Mathf.Max(ground.Info.Meters, 1));
        material.SetShaderParameter("rock_scale", 1 / Mathf.Max(rock.Info.Meters, 1));
        material.SetShaderParameter("winter", ground.Info.StepKind == StepKind.Snow ? 1f : 0f);
        return material;
    }
}
