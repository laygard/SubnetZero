using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace SubnetZero.Game;

/// <summary>
/// Skin and cloth of the figures. The pictures of the models give color, seams and folds. On top of them come threads, creases, wear and the
/// dust of the ground on cloth, and pores, blood below the surface and moist eyes on skin. All of it sticks to the body, because
/// every corner carries the place it had before the body moved.
/// </summary>
public static class FigureSurface
{
    private const string Code = """
        shader_type spatial;
        // See RayLight
        #define WORN
        render_mode cull_disabled, diffuse_burley, specular_schlick_ggx;

        // 0 shows the pictures of the model and nothing else.
        global uniform float figure_detail;

        uniform sampler2D albedo_map : source_color, filter_linear_mipmap_anisotropic, repeat_enable, hint_default_white;
        uniform sampler2D orm_map : filter_linear_mipmap_anisotropic, repeat_enable, hint_default_white;
        uniform sampler2D normal_map : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
        // Slope to the right and up, height, and a second pattern
        uniform sampler2D fine_map : filter_linear_mipmap_anisotropic, repeat_enable;
        uniform sampler2D cloud_map : filter_linear_mipmap_anisotropic, repeat_enable;
        uniform vec3 tint : source_color = vec3(1.0);
        // Above 0 the picture only gives the pattern and the tint the color, see DyedCloth.
        uniform float pattern = 0.0;
        uniform float rough = 1.0;
        uniform float metal = 0.0;
        uniform float fine_meters = 0.04;
        uniform float fine_depth = 0.4;
        uniform float creases = 0.1;
        uniform float fuzz = 0.3;
        // No cloth is really black.
        uniform float lift = 0.012;
        uniform float worn = 0.3;
        // 1 if the figure stands on the ground of its model, so that its feet get dusty
        uniform float grounded = 1.0;
        const vec3 WEIGHTS = vec3(0.2126, 0.7152, 0.0722);

        varying vec3 rest;
        varying vec3 rest_facing;
        varying float known;

        void vertex() {
            rest = CUSTOM0.xyz;
            known = CUSTOM0.w;
            rest_facing = CUSTOM1.xyz;
        }

        // A picture from three sides: slope as a direction of the resting body, and the two patterns
        void around(sampler2D map, vec3 p, vec3 share, out vec3 slope, out vec2 height) {
            vec4 x = texture(map, p.zy), y = texture(map, p.xz), z = texture(map, p.xy);
            vec2 a = x.rg * 2.0 - 1.0, b = y.rg * 2.0 - 1.0, c = z.rg * 2.0 - 1.0;
            slope = share.x * vec3(0.0, a.y, a.x) + share.y * vec3(b.x, 0.0, b.y) + share.z * vec3(c.x, c.y, 0.0);
            height = x.ba * share.x + y.ba * share.y + z.ba * share.z;
        }

        // The same direction on the body as it stands now
        vec3 moved(vec3 slope, vec3 vertex) {
            vec3 right = dFdx(rest), up = dFdy(rest), facing = cross(right, up);
            vec3 across = cross(up, facing), along = cross(facing, right);
            float size = max(dot(facing, facing), 1e-20);
            return dFdx(vertex) * (dot(across, slope) / size) + dFdy(vertex) * (dot(along, slope) / size);
        }

        void fragment() {
            vec3 color = texture(albedo_map, UV).rgb;
            if (pattern > 0.0) {
                float here = dot(color, WEIGHTS), near = dot(textureLod(albedo_map, UV, 6.0).rgb, WEIGHTS);
                color = vec3(mix(1.0, clamp((here + 0.004) / (near + 0.004), 0.2, 1.8), pattern));
            }
            color = clamp(color * tint, 0.0, 1.0);
            vec3 orm = texture(orm_map, UV).rgb;
            float shine = orm.g * rough;
            vec3 bump = texture(normal_map, UV).rgb * 2.0 - 1.0;
            bump.z = sqrt(max(0.0, 1.0 - dot(bump.xy, bump.xy)));
            vec3 smooth_normal = NORMAL;
            vec3 normal = normalize(TANGENT * bump.x + BINORMAL * bump.y + NORMAL * bump.z);
            float detail = figure_detail * known;
            if (detail > 0.0) {
                vec3 share = pow(abs(rest_facing), vec3(5.0));
                share /= max(share.x + share.y + share.z, 0.0001);
                vec3 threads, folds;
                vec2 thread, cloud;
                around(fine_map, rest / fine_meters, share, threads, thread);
                around(cloud_map, rest * 2.3 + 0.31, share, folds, cloud);
                vec3 slope = threads * fine_depth;
        #ifdef SKIN
                // Blood and sun are not the same everywhere, and it shines most where it is thin.
                color *= mix(vec3(1.0), mix(vec3(0.93, 0.95, 0.98), vec3(1.1, 0.97, 0.93), cloud.x), 0.8);
                color *= 0.94 + 0.2 * thread.x;
                float gray = 1.0 - (max(color.r, max(color.g, color.b)) - min(color.r, min(color.g, color.b))) / max(max(color.r, max(color.g, color.b)), 0.001);
                // Nothing else in a face has so little color and is so bright.
                float eye = smoothstep(0.7, 0.86, gray) * smoothstep(0.1, 0.25, dot(color, WEIGHTS)) * smoothstep(1.5, 1.56, rest.y) * eyes;
                shine = clamp(mix(shine, 0.52, 0.6) + (cloud.y - 0.5) * 0.22 + (0.5 - thread.x) * 0.12, 0.3, 0.9);
                shine = mix(shine, 0.09, eye);
                color *= 1.0 - 0.3 * eye;
                slope *= 1.0 - eye;
                normal = normalize(mix(normal, smooth_normal, eye));
                moist = eye;
        #else
                slope += folds * creases;
                float dark = 1.0 - smoothstep(0.0, 0.08, dot(color, WEIGHTS));
                color += lift * dark * (0.5 + thread.x);
                // Bleached and rubbed in some places, soaked in others
                float age = (cloud.x - 0.5) * 1.6 + (cloud.y - 0.5) * 0.6;
                color *= 1.0 + worn * age;
                color = mix(vec3(dot(color, WEIGHTS)), color, 1.0 - 0.22 * worn - 0.3 * worn * max(age, 0.0));
                color *= 0.78 + 0.44 * thread.x;
                float dust = (1.0 - smoothstep(0.0, 0.6, rest.y + (cloud.x - 0.5) * 0.7)) * grounded;
                dust = clamp(dust * (0.35 + 0.9 * thread.y), 0.0, 0.75) + 0.1 * worn * smoothstep(0.55, 0.8, cloud.y);
                color = mix(color, vec3(0.2, 0.155, 0.105), dust * 0.75);
                shine = clamp(mix(shine + (cloud.y - 0.5) * 0.25, 0.95, dust), 0.05, 1.0);
                // The engine spreads the rim of rough things far over them.
                RIM = 0.22 * fuzz * (1.0 - dust * 0.5);
                RIM_TINT = 0.75;
        #endif
                normal = normalize(normal - moved(slope, VERTEX) * detail * (FRONT_FACING ? 1.0 : -1.0));
            }
            ALBEDO = color;
            AO = orm.r;
            AO_LIGHT_AFFECT = 0.25 * detail;
            ROUGHNESS = shine;
            METALLIC = orm.b * metal;
            NORMAL = normal;
        }
        """;

    /// <summary>Light goes into skin and comes out beside, red the furthest. So the edge of the shade is soft and red. The shine has two parts, skin and the oil on it.</summary>
    private const string SkinLight = """


        float shine_of(float roughness, float nh, float nl, float nv, float lh) {
            float a = roughness * roughness, a2 = a * a;
            float d = nh * nh * (a2 - 1.0) + 1.0;
            float k = a * 0.5 + 0.0001;
            float fresnel = 0.028 + 0.972 * pow(1.0 - lh, 5.0);
            return a2 / (PI * d * d) * fresnel / (4.0 * (nl * (1.0 - k) + k) * (nv * (1.0 - k) + k));
        }

        void light() {
            float way = dot(NORMAL, LIGHT), facing = clamp(way, 0.0, 1.0), seen = clamp(dot(NORMAL, VIEW), 0.001, 1.0);
            float depth = figure_detail * (1.0 - moist);
            vec3 width = vec3(0.42, 0.16, 0.09) * depth;
            vec3 soft = clamp((way + width) / ((1.0 + width) * (1.0 + width)), 0.0, 1.0);
            // The shade of other things has the same soft edge.
            vec3 lit = pow(vec3(clamp(ATTENUATION, 0.0, 1.0)), mix(vec3(1.0), vec3(0.72, 1.0, 1.12), depth)) * max(ATTENUATION, 1.0);
            DIFFUSE_LIGHT += soft * lit * LIGHT_COLOR / PI;
            vec3 between = normalize(LIGHT + VIEW);
            float nh = clamp(dot(NORMAL, between), 0.0, 1.0), lh = clamp(dot(LIGHT, between), 0.0, 1.0);
            float shines = mix(shine_of(ROUGHNESS, nh, facing, seen, lh), shine_of(max(ROUGHNESS * 0.6, 0.06), nh, facing, seen, lh), 0.25 * figure_detail);
            SPECULAR_LIGHT += shines * facing * ATTENUATION * LIGHT_COLOR * SPECULAR_AMOUNT;
        }
        """;

    private static readonly string m_Skin = ShaderPrograms.Change(
        Code + SkinLight,
        ("shader_type spatial;", "shader_type spatial;\n#define SKIN\n"),
        ("varying float known;", "varying float known;\nvarying float moist;\nuniform float eyes = 1.0;"),
        ("vec3 color = texture(albedo_map, UV).rgb;", "moist = 0.0;\n    vec3 color = texture(albedo_map, UV).rgb;"));

    /// <summary>For <see cref="ShaderPrograms"/>.</summary>
    public static IEnumerable<string> Programs => [Code, m_Skin];

    /// <param name="Meters">Width of the picture with the threads or pores.</param>
    /// <param name="Depth">Of the threads.</param>
    /// <param name="Fuzz">Fibers that stand off and catch the light at the edge.</param>
    /// <param name="Lift">How bright the darkest dye still is.</param>
    private sealed record Kind(float Meters, float Depth, float Creases, float Fuzz, float Lift, float Worn);

    private static readonly Dictionary<string, Kind> m_Kinds = new()
    {
        ["clothes"] = new(0.035f, 0.35f, 0.16f, 0.35f, 0.012f, 0.35f),
        ["team"] = new(0.045f, 0.55f, 0.5f, 0.25f, 0, 0.6f),
        ["vest"] = new(0.05f, 0.55f, 0.1f, 0.15f, 0.014f, 0.35f),
        ["web"] = new(0.03f, 0.6f, 0.12f, 0.12f, 0.012f, 0.4f),
        ["knit"] = new(0.03f, 0.3f, 0.15f, 0.8f, 0.014f, 0.3f),
        ["mask"] = new(0.03f, 0.3f, 0.15f, 0.7f, 0.012f, 0.3f),
        ["cap"] = new(0.035f, 0.35f, 0.15f, 0.5f, 0.012f, 0.35f),
        ["scarf"] = new(0.045f, 0.5f, 0.4f, 0.5f, 0.01f, 0.4f),
        ["glove"] = new(0.03f, 0.2f, 0.12f, 0.2f, 0.01f, 0.3f),
        ["shell"] = new(0.09f, 0.04f, 0.03f, 0, 0.01f, 0.3f),
        ["skin"] = new(0.03f, 0.3f, 0, 0, 0, 0),
        ["hand"] = new(0.03f, 0.3f, 0, 0, 0, 0),
    };

    private static readonly StringName m_Level = "figure_detail";

    /// <summary>The color of the whole material, for team colors.</summary>
    public static readonly StringName Tint = "tint";

    private static readonly Lazy<(ImageTexture Threads, ImageTexture Pores, ImageTexture Clouds)> m_Pictures = new(() => (Picture(ThreadHeight, 5), Picture(PoreHeight, 4), Picture(CloudHeight, 22)));

    public static void SetDetail(bool isOn) => RenderingServer.GlobalShaderParameterSet(m_Level, isOn ? 1f : 0f);

    public static bool Knows(string name) => m_Kinds.ContainsKey(name);

    /// <summary>A material with the same pictures, or null if it is nothing a figure wears.</summary>
    /// <param name="name">What the surface is called in the model.</param>
    /// <param name="stands">False for the arms in front of the eyes, which are no whole figure.</param>
    public static ShaderMaterial? Create(string name, Material original, bool stands)
    {
        if (!m_Kinds.TryGetValue(name, out Kind? kind))
        {
            return null;
        }

        bool skin = name is "skin" or "hand";
        var material = new ShaderMaterial { ResourceName = original.ResourceName, Shader = ShaderPrograms.Get(skin ? m_Skin : Code) };
        if (original is StandardMaterial3D simple)
        {
            if (simple.Uv1Triplanar || simple.EmissionEnabled || simple.Transparency != BaseMaterial3D.TransparencyEnum.Disabled)
            {
                return null;
            }

            Set(material, "albedo_map", simple.AlbedoTexture);
            Set(material, "normal_map", simple.NormalEnabled ? simple.NormalTexture : null);
            Set(material, "orm_map", simple.RoughnessTexture ?? simple.AOTexture);
            material.SetShaderParameter(Tint, simple.AlbedoColor);
            material.SetShaderParameter("rough", simple.Roughness);
            material.SetShaderParameter("metal", simple.Metallic);
        }
        else if (original is ShaderMaterial dyed && DyedCloth.Is(dyed))
        {
            Set(material, "albedo_map", dyed.GetShaderParameter("albedo_picture").As<Texture2D>());
            Set(material, "normal_map", dyed.GetShaderParameter("normal_picture").As<Texture2D>());
            Set(material, "orm_map", dyed.GetShaderParameter("orm_picture").As<Texture2D>());
            material.SetShaderParameter(Tint, dyed.GetShaderParameter("tint"));
            material.SetShaderParameter("pattern", dyed.GetShaderParameter("pattern"));
            material.SetShaderParameter("rough", dyed.GetShaderParameter("rough"));
            material.SetShaderParameter("metal", dyed.GetShaderParameter("metal"));
        }
        else
        {
            return null;
        }

        material.SetShaderParameter("fine_map", skin ? m_Pictures.Value.Pores : m_Pictures.Value.Threads);
        material.SetShaderParameter("cloud_map", m_Pictures.Value.Clouds);
        material.SetShaderParameter("fine_meters", kind.Meters);
        material.SetShaderParameter("fine_depth", kind.Depth);
        if (skin)
        {
            material.SetShaderParameter("eyes", stands ? 1 : 0);
        }

        material.SetShaderParameter("creases", kind.Creases);
        material.SetShaderParameter("fuzz", kind.Fuzz);
        material.SetShaderParameter("lift", kind.Lift);
        material.SetShaderParameter("worn", kind.Worn);
        material.SetShaderParameter("grounded", stands ? 1 : 0);
        return material;
    }

    private static void Set(ShaderMaterial material, string name, Texture2D? picture)
    {
        if (picture is not null)
        {
            material.SetShaderParameter(name, picture);
        }
    }

    // ---------- Shapes ----------

    /// <summary>Writes into every corner of a shape with bones where it is while the body rests.</summary>
    public static ImporterMesh Remember(ImporterMesh shape)
    {
        if (!Enumerable.Range(0, shape.GetSurfaceCount()).Any(i => shape.GetSurfaceArrays(i)[(int)Mesh.ArrayType.Bones].VariantType != Variant.Type.Nil))
        {
            return shape;
        }

        var result = new ImporterMesh { ResourceName = shape.ResourceName };
        for (int i = 0; i < shape.GetSurfaceCount(); i++)
        {
            // Without a copy the shape it came from would change as well.
            Godot.Collections.Array arrays = shape.GetSurfaceArrays(i).Duplicate();
            if (shape.GetSurfaceMaterial(i)?.ResourceName == "team")
            {
                TightenBands(arrays, [.. Enumerable.Range(0, shape.GetSurfaceCount()).Where(other => shape.GetSurfaceMaterial(other)?.ResourceName is "clothes" or "skin").Select(shape.GetSurfaceArrays)]);
            }

            result.AddSurface(shape.GetSurfacePrimitiveType(i), arrays, null, null, shape.GetSurfaceMaterial(i), shape.GetSurfaceName(i), (ulong)((long)shape.GetSurfaceFormat(i) | (long)Remember(arrays)));
        }

        return result;
    }

    /// <summary>The same for the arrays of one surface. Returns what has to be added to its format.</summary>
    public static Mesh.ArrayFormat Remember(Godot.Collections.Array arrays)
    {
        Vector3[] places = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array(), normals = arrays[(int)Mesh.ArrayType.Normal].AsVector3Array();
        if (normals.Length != places.Length)
        {
            return 0;
        }

        var rests = new float[places.Length * 4];
        var facings = new byte[places.Length * 4];
        for (int i = 0; i < places.Length; i++)
        {
            (rests[i * 4], rests[(i * 4) + 1], rests[(i * 4) + 2], rests[(i * 4) + 3]) = (places[i].X, places[i].Y, places[i].Z, 1);
            (facings[i * 4], facings[(i * 4) + 1], facings[(i * 4) + 2]) = (Signed(normals[i].X), Signed(normals[i].Y), Signed(normals[i].Z));
        }

        arrays[(int)Mesh.ArrayType.Custom0] = rests;
        arrays[(int)Mesh.ArrayType.Custom1] = facings;
        return Mesh.ArrayFormat.FormatCustom0 | Mesh.ArrayFormat.FormatCustom1
            | (Mesh.ArrayFormat)(((long)Mesh.ArrayCustomFormat.RgbaFloat << (int)Mesh.ArrayFormat.FormatCustom0Shift) | ((long)Mesh.ArrayCustomFormat.Rgba8Snorm << (int)Mesh.ArrayFormat.FormatCustom1Shift));
    }

    /// <summary>
    /// The bands around the arms were made wide enough for every sleeve and stand off from most of them, even more so once the arm is
    /// bent. Here they are laid onto what the body wears there, and bend with exactly that.
    /// </summary>
    private static void TightenBands(Godot.Collections.Array arrays, List<Godot.Collections.Array> below)
    {
        const float gap = 0.006f, reach = 0.025f, slope = 0.15f, widest = 0.26f, narrowest = 0.04f;
        Vector3[] places = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array(), normals = arrays[(int)Mesh.ArrayType.Normal].AsVector3Array();
        int[] bones = arrays[(int)Mesh.ArrayType.Bones].AsInt32Array();
        float[] weights = arrays[(int)Mesh.ArrayType.Weights].AsFloat32Array();
        int each = places.Length == 0 ? 0 : bones.Length / places.Length;
        foreach (int side in new[] { -1, 1 })
        {
            int[] band = [.. Enumerable.Range(0, places.Length).Where(i => places[i].X * side > 0)];
            if (band.Length < 12 || normals.Length != places.Length)
            {
                return;
            }

            Vector3 low = band.Select(i => places[i]).Aggregate((a, b) => a.Min(b)), high = band.Select(i => places[i]).Aggregate((a, b) => a.Max(b)), middle = (low + high) / 2;
            // Everything on a band looks away from the arm, so the arm runs across all of these directions.
            Vector3 along = Vector3.Zero;
            for (int i = 0; i < band.Length; i++)
            {
                Vector3 across = normals[band[i]].Cross(normals[band[(i + (band.Length / 3)) % band.Length]]);
                along += across.X * side < 0 ? -across : across;
            }

            along = along.Normalized();
            if ((high - low).Length() > widest * 1.5f || band.Any(i => Beside(places[i] - middle, along).Length() < narrowest))
            {
                // Something else that shows the color of the team
                return;
            }

            float end = band.Max(i => Mathf.Abs((places[i] - middle).Dot(along))) + reach, wide = band.Max(i => Beside(places[i] - middle, along).Length());
            var arm = new List<(Vector3 Way, float Along, float Radius, int Of, int Corner)>();
            for (int of = 0; of < below.Count; of++)
            {
                Vector3[] corners = below[of][(int)Mesh.ArrayType.Vertex].AsVector3Array();
                for (int i = 0; i < corners.Length; i++)
                {
                    Vector3 way = corners[i] - middle, beside = Beside(way, along);
                    if (Mathf.Abs(way.Dot(along)) < end && beside.Length() < wide)
                    {
                        arm.Add((beside.Normalized(), way.Dot(along), beside.Length(), of, i));
                    }
                }
            }

            (int[] Bones, float[] Weights)[] holds = [.. below.Select(other => (other[(int)Mesh.ArrayType.Bones].AsInt32Array(), other[(int)Mesh.ArrayType.Weights].AsFloat32Array()))];
            foreach (int i in band)
            {
                Vector3 way = places[i] - middle, beside = Beside(way, along), facing = beside.Normalized();
                float height = way.Dot(along), radius = 0;
                (int Of, int Corner)? holder = null;
                foreach ((Vector3 other, float otherHeight, float otherRadius, int of, int corner) in arm)
                {
                    float distance = new Vector2(otherHeight - height, (other - facing).Length() * otherRadius).Length();
                    if (distance > reach || otherRadius - (distance * slope) < radius)
                    {
                        continue;
                    }

                    // The outermost layer counts, a little less the farther away it is. That keeps the band smooth.
                    radius = otherRadius - (distance * slope);
                    holder = (of, corner);
                }

                if (holder is not (int from, int place) || holds[from].Bones.Length < (place + 1) * each)
                {
                    continue;
                }

                places[i] += facing * (radius + gap - beside.Length());
                for (int k = 0; k < each; k++)
                {
                    (bones[(i * each) + k], weights[(i * each) + k]) = (holds[from].Bones[(place * each) + k], holds[from].Weights[(place * each) + k]);
                }
            }
        }

        arrays[(int)Mesh.ArrayType.Vertex] = places;
        arrays[(int)Mesh.ArrayType.Bones] = bones;
        arrays[(int)Mesh.ArrayType.Weights] = weights;
    }

    private static Vector3 Beside(Vector3 way, Vector3 along) => way - (along * way.Dot(along));

    private static byte Signed(float value) => unchecked((byte)(sbyte)Mathf.RoundToInt(Mathf.Clamp(value, -1, 1) * 127));

    // ---------- Pictures ----------

    private const int Size = 256;

    /// <summary>Slopes, height and a finer pattern, without a visible edge where it repeats.</summary>
    private static ImageTexture Picture(Func<int, int, float> height, float steep)
    {
        var heights = new float[Size * Size];
        for (int i = 0; i < heights.Length; i++)
        {
            heights[i] = height(i % Size, i / Size);
        }

        float least = heights.Min(), most = heights.Max();
        float At(int x, int y) => (heights[(Mathf.PosMod(y, Size) * Size) + Mathf.PosMod(x, Size)] - least) / (most - least);
        var bytes = new byte[Size * Size * 4];
        for (int i = 0; i < heights.Length; i++)
        {
            int x = i % Size, y = i / Size;
            float right = (At(x + 1, y) - At(x - 1, y)) * steep, up = (At(x, y + 1) - At(x, y - 1)) * steep;
            bytes[i * 4] = Byte((right * 0.5f) + 0.5f);
            bytes[(i * 4) + 1] = Byte((up * 0.5f) + 0.5f);
            bytes[(i * 4) + 2] = Byte(At(x, y));
            bytes[(i * 4) + 3] = Byte(Clouds(x, y, 6, 4, 7));
        }

        var image = Image.CreateFromData(Size, Size, false, Image.Format.Rgba8, bytes);
        image.GenerateMipmaps();
        return ImageTexture.CreateFromImage(image);
    }

    private static byte Byte(float share) => (byte)Mathf.RoundToInt(Mathf.Clamp(share, 0, 1) * 255);

    /// <summary>Threads that go over and under each other, none exactly like the next one.</summary>
    private static float ThreadHeight(int x, int y)
    {
        const int threads = 32;
        float u = (x + 0.5f) * threads / Size, v = (y + 0.5f) * threads / Size;
        int column = (int)u, row = (int)v;
        float across = (u - column - 0.5f) * 2, along = (v - row - 0.5f) * 2;
        // Every thread lies over two others and then under two, which gives the slanted lines of twill.
        bool upright = Mathf.PosMod(column + row, 4) < 2;
        float side = upright ? across : along, end = upright ? along : across;
        float round = Mathf.Sqrt(Mathf.Max(0, 1 - (side * side * 0.9f)));
        float own = Random(upright ? column : row, upright ? 91 : 17);
        return (round * (0.75f + (0.25f * own))) - (0.18f * end * end) + (0.22f * Clouds(x, y, 24, 2, 3));
    }

    /// <summary>Small fields with lines between them, and a pore where the lines meet.</summary>
    private static float PoreHeight(int x, int y)
    {
        const int cells = 26;
        float u = (x + 0.5f) * cells / Size, v = (y + 0.5f) * cells / Size;
        float first = 9, second = 9;
        for (int i = -1; i <= 1; i++)
        {
            for (int k = -1; k <= 1; k++)
            {
                int column = (int)u + i, row = (int)v + k;
                int a = Mathf.PosMod(column, cells), b = Mathf.PosMod(row, cells);
                float far = new Vector2(column + Random(a, b) - u, row + Random(b + 71, a) - v).Length();
                (first, second) = far < first ? (far, first) : (first, Mathf.Min(second, far));
            }
        }

        return Mathf.SmoothStep(0, 0.35f, second - first) + (0.5f * Clouds(x, y, 8, 3, 5));
    }

    private static float CloudHeight(int x, int y) => Clouds(x, y, 3, 5, 1);

    /// <summary>Noise that repeats with the picture, from 0 to 1.</summary>
    private static float Clouds(int x, int y, int cells, int layers, int seed)
    {
        float sum = 0, all = 0, strength = 1;
        for (int layer = 0; layer < layers; layer++, cells *= 2, strength *= 0.5f)
        {
            float u = (float)x * cells / Size, v = (float)y * cells / Size;
            int column = (int)u, row = (int)v;
            float a = Mathf.SmoothStep(0, 1, u - column), b = Mathf.SmoothStep(0, 1, v - row);
            float At(int i, int k) => Random(((column + i) % cells) + (seed * 131), ((row + k) % cells) + (layer * 57));
            sum += strength * Mathf.Lerp(Mathf.Lerp(At(0, 0), At(1, 0), a), Mathf.Lerp(At(0, 1), At(1, 1), a), b);
            all += strength;
        }

        return sum / all;
    }

    private static float Random(int x, int y)
    {
        uint mixed = unchecked(((uint)x * 374761393u) + ((uint)y * 668265263u));
        mixed = unchecked((mixed ^ (mixed >> 13)) * 1274126177u);
        return ((mixed ^ (mixed >> 16)) & 0xFFFF) / 65535f;
    }
}
