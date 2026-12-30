using Godot;

namespace SubnetZero.Game;

/// <summary>
/// The sheet with traces of time on the walls of a map (see wear_sheet() in tools/assets/decals.py). Where plaster came off,
/// it only says where: what shows is the brick wall itself, with the same rows and colors as at the edge of a hole.
/// </summary>
public static class PaintedSurface
{
    /// <summary>Name of the material in the models.</summary>
    public const string Name = "wear";

    private const string Code = """
        shader_type spatial;
        render_mode depth_draw_opaque, cull_back, diffuse_burley, specular_schlick_ggx;

        uniform sampler2D albedo_map : source_color, filter_linear_mipmap_anisotropic, repeat_disable;
        uniform sampler2D normal_map : hint_normal, filter_linear_mipmap_anisotropic, repeat_disable;
        uniform sampler2D orm_map : filter_linear_mipmap_anisotropic, repeat_disable, hint_default_white;
        uniform sampler2D brick_albedo : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
        uniform sampler2D brick_normal : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
        uniform sampler2D brick_orm : filter_linear_mipmap_anisotropic, repeat_enable, hint_default_white;
        uniform sampler2D stain_map : filter_linear_mipmap, repeat_enable, hint_default_white;
        uniform float brick_scale = 0.5;
        uniform vec3 brick_tint : source_color = vec3(1.0);
        uniform vec3 plaster : source_color = vec3(0.7);
        // The same soft stains as on the walls around it
        uniform float stain_size = 13.0;
        uniform float stain_strength = 1.9;

        varying vec3 place;
        varying vec3 facing;

        void vertex() {
            place = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
            facing = normalize(mat3(MODEL_MATRIX) * NORMAL);
        }

        // Places on the sheet: loss_1 and loss_2
        bool shows_wall(vec2 uv) {
            return uv.x > 0.25 && uv.x < 0.75 && uv.y < 0.25;
        }

        // These two and loss_3 are deep and have a hard edge.
        bool is_hollow(vec2 uv) {
            return shows_wall(uv) || (uv.x > 0.5 && uv.x < 0.75 && uv.y > 0.625 && uv.y < 0.875);
        }

        void fragment() {
            vec4 paint = texture(albedo_map, UV);
            vec3 orm = texture(orm_map, UV).rgb;
            // What has a color of its own keeps it, and the map only makes it brighter or darker.
            float most = max(paint.r, max(paint.g, paint.b));
            float own = smoothstep(0.25, 0.5, (most - min(paint.r, min(paint.g, paint.b))) / max(most, 0.001));
            vec3 color = paint.rgb * mix(COLOR.rgb, vec3(dot(COLOR.rgb, vec3(0.2126, 0.7152, 0.0722))), own);
            // The model carries no directions for the relief, so they come from the neighbouring pixels.
            vec2 relief = texture(normal_map, UV).xy * 2.0 - 1.0;
            vec3 base = normalize(NORMAL);
            vec3 side_x = cross(dFdy(VERTEX), base);
            vec3 side_y = cross(base, dFdx(VERTEX));
            vec3 along = side_x * dFdx(UV).x + side_y * dFdy(UV).x;
            vec3 below = side_x * dFdx(UV).y + side_y * dFdy(UV).y;
            float longest = max(dot(along, along), dot(below, below));
            // Far away or seen from the side the pixels say nothing any more.
            float size = longest > 0.0 ? inversesqrt(longest) : 0.0;
            // y goes up in the picture, the texture coordinate goes down
            vec3 raised = normalize(base * sqrt(max(0.05, 1.0 - dot(relief, relief))) + (along * relief.x - below * relief.y) * size);
            vec3 side = abs(facing);
            // Laid on from outside exactly like the walls, see WorldSurface.
            vec2 flat_place = side.y > side.x && side.y > side.z ? place.xz : side.x > side.z ? vec2(-place.z, -place.y) : vec2(place.x, -place.y);
            vec2 uv = flat_place * brick_scale;
            vec3 brick = texture(brick_albedo, uv).rgb;
            vec3 brick_surface = texture(brick_orm, uv).rgb;
            vec2 slope = texture(brick_normal, uv).xy * 2.0 - 1.0;
            vec2 wide = side.y > side.x && side.y > side.z ? place.xz : side.x > side.z ? place.zy : place.xy;
            vec3 stain = texture(stain_map, wide / stain_size).rgb;
            // Which way is up on the wall, read from the picture
            vec3 down_x = dFdx(place);
            vec3 down_y = dFdy(place);
            vec2 uv_x = dFdx(UV);
            vec2 uv_y = dFdy(UV);
            float turned = uv_x.x * uv_y.y - uv_x.y * uv_y.x;
            vec2 upwards = abs(turned) > 1e-12 ? vec2(uv_y.y * down_x.y - uv_x.y * down_y.y, uv_x.x * down_y.y - uv_y.x * down_x.y) / turned : vec2(0.0, -1.0);
            upwards /= max(length(upwards), 0.0001);
            if (shows_wall(UV)) {
                // The plaster above throws a shadow into the hollow, its broken edge is bright.
                float above = texture(albedo_map, UV + upwards * 0.006).a;
                float shade = 1.0 - 0.55 * clamp(paint.a - above, 0.0, 1.0);
                float inside = smoothstep(0.55, 0.85, paint.a);
                color = mix(plaster, brick * brick_tint * shade, inside) * pow(stain, vec3(stain_strength));
                orm = mix(vec3(1.0, 0.95, 0.0), brick_surface, inside);
                vec3 right = side.y > side.x && side.y > side.z ? vec3(1.0, 0.0, 0.0) : side.x > side.z ? vec3(0.0, 0.0, -1.0) : vec3(1.0, 0.0, 0.0);
                vec3 up = side.y > side.x && side.y > side.z ? vec3(0.0, 0.0, -1.0) : vec3(0.0, 1.0, 0.0);
                vec3 bumped = normalize(normalize(facing) + (right * slope.x + up * slope.y) * inside);
                NORMAL = normalize((VIEW_MATRIX * vec4(bumped, 0.0)).xyz);
            } else {
                NORMAL = raised;
            }
            ALBEDO = color;
            // See Create()
            #ifdef SOLID
            if (!is_hollow(UV) || paint.a * COLOR.a < 0.5) {
                discard;
            }
            #else
            ALPHA = is_hollow(UV) ? 0.0 : paint.a * COLOR.a;
            #endif
            ROUGHNESS = orm.g;
            METALLIC = orm.b;
            AO = orm.r;
            AO_LIGHT_AFFECT = 0.3;
        }
        """;

    private static Shader? m_Soft;
    private static Shader? m_Solid;

    /// <summary>
    /// Two materials that draw one after the other. Everything soft is blended with the wall. The hollows are as solid as the wall:
    /// blended surfaces get hardly any of the light that comes back from the surroundings and would be black in the shade.
    /// </summary>
    /// <param name="bricks">What is behind the plaster.</param>
    public static ShaderMaterial Create(Texture2D? albedo, Texture2D? normal, Texture2D? orm, StandardMaterial3D bricks, Texture2D stains)
    {
        ShaderMaterial soft = Create(m_Soft ??= new Shader { Code = Code }, albedo, normal, orm, bricks, stains);
        soft.NextPass = Create(m_Solid ??= new Shader { Code = Code.Replace("shader_type spatial;", "shader_type spatial;\n#define SOLID", System.StringComparison.Ordinal) }, albedo, normal, orm, bricks, stains);
        return soft;
    }

    private static ShaderMaterial Create(Shader shader, Texture2D? albedo, Texture2D? normal, Texture2D? orm, StandardMaterial3D bricks, Texture2D stains)
    {
        var material = new ShaderMaterial { ResourceName = Name, Shader = shader };
        foreach ((string name, Texture2D? picture) in new[]
        {
            ("albedo_map", albedo), ("normal_map", normal), ("orm_map", orm), ("brick_albedo", bricks.AlbedoTexture), ("brick_normal", bricks.NormalTexture),
            ("brick_orm", bricks.AOTexture), ("stain_map", stains),
        })
        {
            if (picture is not null)
            {
                material.SetShaderParameter(name, picture);
            }
        }

        material.SetShaderParameter("brick_scale", bricks.Uv1Scale.X);
        material.SetShaderParameter("brick_tint", (HoleBuilder.BareBrick * bricks.AlbedoColor.SrgbToLinear()).LinearToSrgb());
        material.SetShaderParameter("plaster", HoleBuilder.BarePlaster.LinearToSrgb());
        // The simple walls of the Compatibility renderer have weaker stains.
        material.SetShaderParameter("stain_strength", WorldSurface.IsPossible ? 1.9f : 1);
        return material;
    }
}
