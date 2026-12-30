using System.Collections.Generic;
using Godot;

namespace SubnetZero.Game;

/// <summary>
/// The look of walls and grounds of a map. Pictures are laid on from outside, so models need no texture coordinates.
/// Compared to the standard material it adds fine grain right in front of the eyes, joints with real depth, large soft
/// changes that hide the repetition, and wet places that reflect. Only for the two real renderers, not for Compatibility.
/// </summary>
public static class WorldSurface
{
    private const string Code = """
        shader_type spatial;
        render_mode blend_mix, depth_draw_opaque, cull_back, diffuse_burley, specular_schlick_ggx;

        uniform vec4 tint : source_color = vec4(1.0);
        uniform sampler2D albedo_map : source_color, filter_linear_mipmap_anisotropic, repeat_enable, hint_default_white;
        uniform sampler2D normal_map : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
        uniform sampler2D orm_map : filter_linear_mipmap_anisotropic, repeat_enable, hint_default_white;
        uniform sampler2D height_map : filter_linear_mipmap, repeat_enable, hint_default_white;
        uniform sampler2D grain_map : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
        uniform sampler2D stain_map : filter_linear_mipmap, repeat_enable, hint_default_white;
        uniform float scale = 0.5;
        uniform float rough = 1.0;
        uniform float metal = 1.0;
        // Depth of the joints in meters, 0 for flat surfaces
        uniform float depth = 0.0;
        uniform float grain = 0.2;
        // 0 to 1, how much of the ground is wet
        uniform float wet = 0.0;
        // 0 low, 1 medium, 2 high
        uniform int quality = 1;

        varying vec3 place;
        varying vec3 facing;

        void vertex() {
            place = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
            facing = normalize(mat3(MODEL_MATRIX) * NORMAL);
        }

        vec2 flat_place(vec3 p, int axis) {
            return axis == 0 ? vec2(-p.z, -p.y) : axis == 1 ? vec2(p.x, p.z) : vec2(p.x, -p.y);
        }

        // Turns a normal of a picture into the world. x runs along the picture, y up in it.
        vec3 to_world(vec3 n, int axis, vec3 base) {
            if (axis == 0) {
                return vec3(0.0, n.y, -n.x) + vec3(base.x, 0.0, 0.0) * n.z + vec3(0.0, base.y, base.z);
            }
            if (axis == 1) {
                return vec3(n.x, 0.0, -n.y) + vec3(0.0, base.y, 0.0) * n.z + vec3(base.x, 0.0, base.z);
            }
            return vec3(n.x, n.y, 0.0) + vec3(0.0, 0.0, base.z) * n.z + vec3(base.x, base.y, 0.0);
        }

        vec3 unpack(vec3 n) {
            vec2 xy = n.xy * 2.0 - 1.0;
            return vec3(xy, sqrt(max(0.0, 1.0 - dot(xy, xy))));
        }

        // Walks along the view into the relief until it is below the surface.
        vec2 sink(vec2 uv, vec3 view, int axis, vec2 dx, vec2 dy, float far, out float shade) {
            vec2 along = flat_place(view, axis);
            float into = max(abs(view[axis]), 0.18);
            float strength = depth * (1.0 - smoothstep(9.0, 15.0, far));
            float steps = mix(20.0, 8.0, clamp(far / 12.0, 0.0, 1.0));
            // view points from the eye into the scene
            vec2 way = along / into * strength * scale / steps;
            float level = 1.0;
            float before = 1.0;
            float found = textureGrad(height_map, uv, dx, dy).r;
            for (int i = 0; i < 20 && level > found && float(i) < steps; i++) {
                before = level - found;
                uv += way;
                level -= 1.0 / steps;
                found = textureGrad(height_map, uv, dx, dy).r;
            }
            float after = found - level;
            uv -= way * clamp(after / max(after + before, 0.001), 0.0, 1.0) * step(level, found);
            shade = found;
            return uv;
        }

        void fragment() {
            vec3 base = normalize(facing);
            vec3 weight = pow(abs(base), vec3(8.0));
            weight /= weight.x + weight.y + weight.z;
            float far = length(VERTEX);
            vec3 view = normalize(place - CAMERA_POSITION_WORLD);
            vec3 place_x = dFdx(place);
            vec3 place_y = dFdy(place);

            vec3 color = vec3(0.0);
            vec3 surface = vec3(0.0);
            vec3 normal = vec3(0.0);
            float height = 0.0;
            float near = quality > 0 ? 1.0 - smoothstep(5.0, 11.0, far) : 0.0;
            for (int axis = 0; axis < 3; axis++) {
                float share = weight[axis];
                if (share < 0.02) {
                    continue;
                }
                vec2 uv = flat_place(place, axis) * scale;
                vec2 dx = flat_place(place_x, axis) * scale;
                vec2 dy = flat_place(place_y, axis) * scale;
                float top = 1.0;
                if (quality > 1 && depth > 0.0 && far < 15.0 && share > 0.5) {
                    uv = sink(uv, view, axis, dx, dy, far, top);
                }
                vec3 orm = textureGrad(orm_map, uv, dx, dy).rgb;
                vec3 n = unpack(textureGrad(normal_map, uv, dx, dy).rgb);
                if (near > 0.0) {
                    // Fine grain, three times in every meter
                    float finer = 3.1 / scale;
                    vec3 g = unpack(textureGrad(grain_map, uv * finer, dx * finer, dy * finer).rgb);
                    n = normalize(vec3(n.xy + g.xy * grain * near * (1.0 - 0.8 * orm.b * metal), n.z));
                }
                color += textureGrad(albedo_map, uv, dx, dy).rgb * share;
                surface += orm * share;
                normal += to_world(n, axis, base) * share;
                height += top * share;
            }

            // Large soft stains in color and shine, so that the eye does not find the repetition.
            vec3 wide = place / 13.0;
            vec3 stain = texture(stain_map, wide.xz).rgb * weight.y + texture(stain_map, wide.zy).rgb * weight.x + texture(stain_map, wide.xy).rgb * weight.z;
            vec3 broad = place / 4.7;
            float patches = texture(stain_map, broad.xz + 0.37).r * weight.y + texture(stain_map, broad.zy + 0.37).r * weight.x + texture(stain_map, broad.xy + 0.37).r * weight.z;
            color *= tint.rgb * COLOR.rgb * pow(stain, vec3(1.9));
            float shine = clamp(surface.g * rough * mix(0.86, 1.1, patches), 0.04, 1.0);
            float ao = surface.r;
            float shiny = 0.5 * mix(0.35, 1.0, ao);

            // Wet ground: first dark, then a flat film of water in the lower places.
            float level_ground = smoothstep(0.86, 0.985, base.y);
            if (wet > 0.0 && level_ground > 0.0) {
                float pool = texture(stain_map, place.xz / 19.0 + 0.13).r * 0.62 + texture(stain_map, place.xz / 6.1 + 0.71).r * 0.38;
                float low = 1.0 - pool + (1.0 - ao) * 0.10;
                float damp = smoothstep(0.30 - wet * 0.30, 0.42 - wet * 0.30, low) * level_ground;
                float film = smoothstep(0.37 - wet * 0.30, 0.42 - wet * 0.30, low) * level_ground;
                color *= mix(1.0, 0.55, damp);
                shine = mix(shine, shine * 0.55, damp);
                shine = mix(shine, 0.07, film);
                // Water reflects half as much as stone or glass.
                shiny = mix(shiny, 0.24, film);
                normal = mix(normal, base, film * 0.94);
                ao = mix(ao, 1.0, film);
            }

            ALBEDO = color;
            NORMAL = normalize((VIEW_MATRIX * vec4(normalize(normal), 0.0)).xyz);
            ROUGHNESS = shine;
            METALLIC = surface.b * metal;
            SPECULAR = shiny;
            AO = ao;
            // Joints stay dark in the sun, too.
            AO_LIGHT_AFFECT = 0.45;
        }
        """;

    private static readonly List<System.WeakReference<ShaderMaterial>> m_All = [];
    private static Shader? m_Shader;
    private static ImageTexture? m_Grain;
    private static int m_Quality = 1;

    public static bool IsPossible => RenderingServer.GetCurrentRenderingMethod() != "gl_compatibility";

    /// <param name="like">The simple material, all pictures and numbers come from it.</param>
    /// <param name="height">Heights as grey picture, or null for a flat surface.</param>
    /// <param name="depth">Real depth of the picture in meters.</param>
    public static ShaderMaterial Create(StandardMaterial3D like, Texture2D stains, Texture2D? height, float depth, float wet)
    {
        m_Shader ??= new Shader { Code = Code };
        var material = new ShaderMaterial { ResourceName = like.ResourceName, Shader = m_Shader };
        material.SetShaderParameter("tint", like.AlbedoColor);
        foreach ((string name, Texture2D? picture) in new[] { ("albedo_map", like.AlbedoTexture), ("normal_map", like.NormalTexture), ("orm_map", like.AOTexture), ("height_map", height) })
        {
            if (picture is not null)
            {
                material.SetShaderParameter(name, picture);
            }
        }

        material.SetShaderParameter("grain_map", m_Grain ??= CreateGrain());
        material.SetShaderParameter("stain_map", stains);
        material.SetShaderParameter("scale", like.Uv1Scale.X);
        material.SetShaderParameter("rough", like.Roughness);
        material.SetShaderParameter("metal", like.Metallic);
        material.SetShaderParameter("depth", height is null ? 0 : depth);
        material.SetShaderParameter("wet", wet);
        material.SetShaderParameter("quality", m_Quality);
        m_All.RemoveAll(entry => !entry.TryGetTarget(out ShaderMaterial? old) || !GodotObject.IsInstanceValid(old));
        m_All.Add(new System.WeakReference<ShaderMaterial>(material));
        return material;
    }

    public static void PrepareGrain() => m_Grain ??= CreateGrain();

    public static void SetQuality(int quality)
    {
        m_Quality = quality;
        foreach (System.WeakReference<ShaderMaterial> entry in m_All)
        {
            if (entry.TryGetTarget(out ShaderMaterial? material) && GodotObject.IsInstanceValid(material))
            {
                material.SetShaderParameter("quality", quality);
            }
        }
    }

    /// <summary>Normals of a fine rough surface, without a visible edge where it repeats.</summary>
    private static ImageTexture CreateGrain()
    {
        const int size = 256;
        var heights = new float[size * size];
        for (int cells = 32; cells <= 128; cells *= 2)
        {
            for (int i = 0; i < heights.Length; i++)
            {
                heights[i] += ModAssets.SoftNoise(i % size / (float)size * cells, i / size / (float)size * cells, cells) * 8 / cells;
            }
        }

        var image = Image.CreateEmpty(size, size, true, Image.Format.Rgb8);
        float At(int x, int y) => heights[(((y + size) % size) * size) + ((x + size) % size)];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                Vector3 normal = new Vector3((At(x - 1, y) - At(x + 1, y)) * 5, (At(x, y + 1) - At(x, y - 1)) * 5, 1).Normalized();
                image.SetPixel(x, y, new Color((normal.X * 0.5f) + 0.5f, (normal.Y * 0.5f) + 0.5f, (normal.Z * 0.5f) + 0.5f));
            }
        }

        image.GenerateMipmaps(renormalize: true);
        return ImageTexture.CreateFromImage(image);
    }
}
