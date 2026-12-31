using System.Collections.Generic;
using Godot;

namespace SubnetZero.Game;

/// <summary>
/// The sheets with pictures that lie on the walls and grounds of a map: traces of time, signs, stains and painted lines (see
/// tools/assets/decals.py and scars.py). Each sheet has 8 by 8 cells, and a cell is drawn in one of three ways:
/// <list type="bullet">
/// <item>Solid things such as posters are cut out and take the light like the wall. Mixed with the wall they would get hardly any of
/// the light that comes back from the surroundings and would be black in the shade.</item>
/// <item>Stains only turn the light of the wall below darker or into another color, so they fit in the sun and in the shade.</item>
/// <item>What somebody can look through, such as wire, is mixed.</item>
/// </list>
/// Where plaster came off, the sheet only says where: what shows is the brick wall itself, with the same rows and colors as at
/// the edge of a hole.
/// </summary>
public static class PaintedSurface
{
    /// <summary>Name of the material in the models.</summary>
    public const string Name = "wear";

    private const int Solid = 0, Stain = 1, Mixed = 2;

    /// <summary>Cells that are not solid: column, row, width, height and how they are drawn.</summary>
    private static readonly Dictionary<string, (int X, int Y, int Width, int Height, int Way)[]> m_Sheets = new()
    {
        // Fine cracks, damp, dust, blotch, plants in joints, streaks, drift
        [Name] = [(2, 2, 2, 2, Stain), (4, 2, 2, 2, Stain), (4, 4, 4, 1, Stain), (3, 6, 1, 1, Stain), (3, 7, 3, 1, Stain), (6, 5, 2, 3, Stain), (0, 4, 4, 1, Stain)],
        // Oil, puddle, crack, rust and leaks, dirt, tyres and scuffs, grime, moss and chips
        ["decals"] = [(2, 0, 6, 2, Stain), (0, 2, 4, 2, Stain), (4, 3, 2, 1, Stain), (0, 5, 6, 1, Stain), (0, 6, 2, 2, Stain), (4, 6, 2, 2, Stain)],
        // Wire, net and broken glass, algae and lime, splits, soot, rust and water that ran down, sand
        ["scars"] = [(0, 0, 6, 2, Mixed), (0, 2, 4, 2, Stain), (0, 4, 2, 4, Stain), (2, 4, 2, 4, Stain), (4, 6, 4, 1, Stain)],
        ["markings"] = [],
    };

    // How a cell is drawn, two bits each, one number for every row
    private const string Cells = """
        uniform int cells[8];

        int way_of(vec2 uv) {
            ivec2 cell = clamp(ivec2(floor(uv * 8.0)), ivec2(0), ivec2(7));
            return (cells[cell.y] >> (cell.x * 2)) & 3;
        }

        // What has a color of its own keeps it, and the map only makes it brighter or darker. With MSAA the colors of the corners go on
        // beyond the edge of a triangle and can fall below 0 there. pow() of that is no number, and glow makes a white ball of it.
        vec3 painted(vec3 paint, vec3 corner) {
            corner = max(corner, vec3(0.0));
            float most = max(paint.r, max(paint.g, paint.b));
            float own = smoothstep(0.25, 0.5, (most - min(paint.r, min(paint.g, paint.b))) / max(most, 0.001));
            return paint * mix(corner, vec3(dot(corner, vec3(0.2126, 0.7152, 0.0722))), own);
        }

        """;

    private const string StainCode = """
        shader_type spatial;
        render_mode blend_mul, unshaded, fog_disabled, depth_draw_never, cull_disabled;

        uniform sampler2D albedo_map : source_color, filter_linear_mipmap_anisotropic, repeat_disable, hint_default_white;
        uniform bool srgb_corners = false;

        """ + Cells + Rain.Code + """
        varying vec3 place;
        varying float level_ground;

        void vertex() {
            place = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
            level_ground = smoothstep(0.8, 0.95, normalize(mat3(MODEL_MATRIX) * NORMAL).y);
        }

        void fragment() {
            vec4 paint = texture(albedo_map, UV);
            vec3 corner = COLOR.rgb;
            #ifdef ALONE
            if (srgb_corners) {
                corner = pow(max(corner, vec3(0.0)), vec3(2.2));
            }
            #else
            if (way_of(UV) != 1) {
                discard;
            }
            #endif
            // Walls and grounds give back about a quarter of the light.
            vec3 share = painted(paint.rgb, corner) / 0.25;
            // Dust and sand mostly have the color of what they lie on already, and they brighten it only a little.
            float light = dot(share, vec3(0.2126, 0.7152, 0.0722));
            share = mix(share, vec3(light), 0.65 * smoothstep(0.4, 1.2, light));
            share *= min(1.0, 1.45 / max(max(share.r, share.g), max(share.b, 0.001)));
            // Far away there is haze in front of the wall, and it stays bright.
            float clear = exp(-max(0.0, length(VERTEX) - 20.0) / 160.0);
            // They would lie on top of the mirror of a puddle like a dull film, and wet ground is dark by itself.
            if (rain.x > 0.0 && level_ground > 0.0) {
                clear *= 1.0 - 0.75 * level_ground * under_sky(place + vec3(0.0, 0.3, 0.0));
            }
            ALBEDO = mix(vec3(1.0), max(share, vec3(0.08)), paint.a * COLOR.a * clear);
        }
        """;

    // {0}: more render modes
    private const string Code = """
        shader_type spatial;
        render_mode depth_draw_opaque, diffuse_burley, specular_schlick_ggx{0};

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
        uniform float rough = 1.0;
        uniform float metal = 1.0;
        uniform bool has_relief = false;
        // The sheet knows how deep a place lies.
        uniform bool has_depth = false;
        // How much deeper colored paint on the ground gets. In full light the tints of the maps look washed out next to pale stone.
        uniform float deeper = 0.0;

        """ + Cells + """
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

        void fragment() {
            vec4 paint = texture(albedo_map, UV);
            vec3 orm = texture(orm_map, UV).rgb;
            vec3 color = painted(paint.rgb, COLOR.rgb);
            float strongest = max(color.r, max(color.g, color.b));
            float colored = smoothstep(0.25, 0.5, (strongest - min(color.r, min(color.g, color.b))) / max(strongest, 0.001));
            color = pow(color, vec3(1.0 + deeper * colored * smoothstep(0.6, 0.8, facing.y)));
            // The model carries no directions for the relief, so they come from the neighbouring pixels.
            vec2 relief = has_relief ? texture(normal_map, UV).xy * 2.0 - 1.0 : vec2(0.0);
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
            #ifdef BRICKS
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
            #else
            NORMAL = raised;
            #endif
            ALBEDO = color;
            #ifdef SOLID
            if (way_of(UV) != 0) {
                discard;
            }
            // Something weak covers less instead of being half there.
            ALPHA = paint.a * mix(0.55, 1.0, COLOR.a);
            // No smooth edges from MSAA here: with them the engine draws it like glass, and that misses most of the bounced light. In the shade
            // it would be nearly black next to its wall.
            ALPHA_SCISSOR_THRESHOLD = 0.5;
            #else
            if (way_of(UV) != 2) {
                discard;
            }
            ALPHA = paint.a * COLOR.a;
            #endif
            ROUGHNESS = orm.g * rough;
            METALLIC = orm.b * metal;
            AO = has_depth ? orm.r : 1.0;
            AO_LIGHT_AFFECT = 0.3;
        }
        """;

    /// <summary>Models are prepared by several threads at once while a map loads, so nobody touches this without the lock.</summary>
    private static readonly Dictionary<(int Way, bool Bricks), Shader> m_Shaders = [];
    private static Shader? m_Alone;
    private static readonly System.Threading.Lock m_ShadersLock = new();
    private static readonly ThreadShared m_ShadersHeld = new();

    /// <summary>Whether a material of a map model is one of the sheets.</summary>
    public static bool Knows(string name) => m_Sheets.ContainsKey(name);

    /// <summary>One material for each way of drawing that the sheet needs. They are drawn one after the other.</summary>
    /// <param name="name">Name of the material in the model.</param>
    /// <param name="orm">Gloss and metal of the sheet, and with <paramref name="normal"/> its depth, too.</param>
    /// <param name="bricks">What is behind the plaster. Only the traces of time need it.</param>
    public static ShaderMaterial Create(string name, Texture2D? albedo, Texture2D? normal, Texture2D? orm, StandardMaterial3D? like, StandardMaterial3D bricks, Texture2D stains)
    {
        var rows = new int[8];
        bool mixed = false;
        foreach ((int x, int y, int width, int height, int way) in m_Sheets[name])
        {
            mixed |= way == Mixed;
            for (int i = 0; i < width * height; i++)
            {
                rows[y + (i / width)] |= way << ((x + (i % width)) * 2);
            }
        }

        ShaderMaterial Pass(int way)
        {
            var material = new ShaderMaterial { ResourceName = name, Shader = ShaderFor(way, name == Name) };
            material.SetShaderParameter("cells", rows);
            Set("albedo_map", albedo);
            if (way == Stain)
            {
                // Before smoke, water and glass, which may be in front of it.
                material.RenderPriority = -10;
                return material;
            }

            // Below water and glass, see MarkLayer.
            material.RenderPriority = MarkLayer.PaintedOrder;
            Set("normal_map", normal);
            Set("orm_map", orm);
            material.SetShaderParameter("deeper", name == "markings" ? 0.45f : 0);
            material.SetShaderParameter("has_relief", normal is not null);
            material.SetShaderParameter("has_depth", normal is not null && orm is not null);
            material.SetShaderParameter("rough", like?.Roughness ?? 1);
            material.SetShaderParameter("metal", like?.Metallic ?? 1);
            if (name == Name)
            {
                Set("brick_albedo", bricks.AlbedoTexture);
                Set("brick_normal", bricks.NormalTexture);
                Set("brick_orm", bricks.AOTexture);
                Set("stain_map", stains);
                material.SetShaderParameter("brick_scale", bricks.Uv1Scale.X);
                material.SetShaderParameter("brick_tint", (HoleBuilder.BareBrick * bricks.AlbedoColor.SrgbToLinear()).LinearToSrgb());
                material.SetShaderParameter("plaster", HoleBuilder.BarePlaster.LinearToSrgb());
                // The simple walls of the Compatibility renderer have weaker stains.
                material.SetShaderParameter("stain_strength", WorldSurface.IsPossible ? 1.9f : 1);
            }

            return material;

            void Set(string parameter, Texture2D? picture)
            {
                if (picture is not null)
                {
                    material.SetShaderParameter(parameter, picture);
                }
            }
        }

        ShaderMaterial solid = Pass(Solid);
        solid.NextPass = m_Sheets[name].Length > 0 ? Pass(Stain) : null;
        if (mixed)
        {
            solid.NextPass!.NextPass = Pass(Mixed);
        }

        return solid;
    }

    /// <summary>A stain that is not on a sheet, such as soot. The color and opacity come from the picture and the corners.</summary>
    public static ShaderMaterial CreateStain(Texture2D? picture, bool srgbCorners = false)
    {
        lock (m_ShadersLock)
        {
            m_Alone ??= m_ShadersHeld.Hold(new Shader { Code = StainCode.Replace("shader_type spatial;", "shader_type spatial;\n#define ALONE\n", System.StringComparison.Ordinal) });
        }

        var material = new ShaderMaterial { Shader = m_Alone, RenderPriority = -9 };
        material.SetShaderParameter("srgb_corners", srgbCorners);
        if (picture is not null)
        {
            material.SetShaderParameter("albedo_map", picture);
        }

        return material;
    }

    private static Shader ShaderFor(int way, bool bricks)
    {
        lock (m_ShadersLock)
        {
            if (!m_Shaders.TryGetValue((way, bricks), out Shader? shader))
            {
                string modes = way == Mixed ? ", cull_disabled" : "";
                string defines = "shader_type spatial;\n" + (way == Solid ? "#define SOLID\n" : "") + (bricks ? "#define BRICKS\n" : "");
                m_Shaders[(way, bricks)] = shader = m_ShadersHeld.Hold(new Shader
                {
                    Code = way == Stain ? StainCode : Code.Replace("{0}", modes, System.StringComparison.Ordinal).Replace("shader_type spatial;", defines, System.StringComparison.Ordinal),
                });
            }

            return shader;
        }
    }
}
