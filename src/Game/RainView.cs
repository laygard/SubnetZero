using System;
using Godot;
using SubnetZero.Core;

namespace SubnetZero.Game;

/// <summary>
/// Falling drops or flakes and the small splashes where they land. Both are one mesh each that never changes: the graphics card moves the drops
/// around the camera and lets them end on the first roof, so hardly anything has to be done for them.
/// </summary>
public sealed partial class RainView : Node3D
{
    private const string DropCode = """
        shader_type spatial;
        render_mode unshaded, blend_mix, depth_draw_never, cull_disabled, shadows_disabled, fog_disabled, skip_vertex_transform;

        """ + Rain.Code + """
        uniform vec3 light = vec3(0.6);
        uniform float strength = 1.0;
        global uniform vec4 wind;
        global uniform vec4 storm;

        varying float seen;

        void vertex() {
            // VERTEX is a place in a cube with a side of 1, UV one of the four corners, UV2 the size of the cube around the camera and chance.
            float chance = UV2.y;
            vec3 room = vec3(UV2.x, min(UV2.x * 0.8, 22.0), UV2.x);
            float speed = 8.0 + chance * 2.5;
            vec3 fall = vec3(wind.x * 1.3, -speed, wind.y * 1.3) * (1.0 + 0.4 * rain.x);
            vec3 eye = CAMERA_POSITION_WORLD;
            // Most of it in front of the camera, nobody sees the rest.
            vec3 middle = eye + INV_VIEW_MATRIX[2].xyz * -UV2.x * 0.36;
            vec3 spot = VERTEX * room + fall * TIME;
            spot = middle + mod(spot - middle, room) - room * 0.5;
            float ground = rain_height(spot.xz);
            vec3 way = normalize(fall);
            float far = distance(spot, eye);
            // As long as it falls while a picture is taken
            float tall = (0.16 + 0.22 * chance + far * 0.006) * mix(0.9, 1.45, smoothstep(0.75, 1.0, rain.x));
            vec3 side = normalize(cross(way, spot - eye));
            // As wide on a fine screen as on a coarse one, nobody should see less through the rain.
            float pixel = 2.0 * far / (abs(PROJECTION_MATRIX[1][1]) * min(VIEWPORT_SIZE.y, 800.0));
            float wide = 0.004;
            // Below a pixel a line falls apart into dots.
            float shown = max(wide, pixel * 1.25);
            vec3 place = spot - way * tall * UV.y + side * shown * (UV.x - 0.5);
            // Thinner than a pixel means fainter, but far drops stand for many.
            seen = pow(wide / shown, 0.6) * smoothstep(0.35, 1.2, far) * (1.0 - smoothstep(UV2.x * 0.55, UV2.x * 0.84, far)) * step(ground, spot.y);
            place = seen > 0.0 ? place : eye;
            VERTEX = (VIEW_MATRIX * vec4(place, 1.0)).xyz;
            NORMAL = vec3(0.0, 0.0, 1.0);
        }

        void fragment() {
            float across = 1.0 - abs(UV.x * 2.0 - 1.0);
            float along = smoothstep(0.0, 0.35, UV.y) * smoothstep(1.0, 0.6, UV.y);
            ALBEDO = light * (1.0 + storm.z * 3.0);
            ALPHA = seen * along * mix(1.0, across, 0.6) * strength;
        }
        """;

    private const string SplashCode = """
        shader_type spatial;
        render_mode unshaded, blend_mix, depth_draw_never, cull_disabled, shadows_disabled, fog_disabled, skip_vertex_transform;

        """ + Rain.Code + """
        uniform vec3 light = vec3(0.6);
        uniform float strength = 1.0;
        global uniform vec4 storm;

        const float ROOM = 20.0;
        varying float age;
        varying float seen;
        varying flat float kind;

        void vertex() {
            float moment = TIME * 3.4 + UV2.y * 57.0;
            age = fract(moment);
            // Another place each time
            vec3 chance = rain_random(ivec3(int(UV2.x), int(floor(moment)), 5));
            vec3 eye = CAMERA_POSITION_WORLD;
            vec2 middle = eye.xz + normalize(INV_VIEW_MATRIX[2].xz + vec2(0.0001)) * -ROOM * 0.38;
            vec2 spot = middle + mod(chance.xy * ROOM - middle, ROOM) - ROOM * 0.5;
            float ground = rain_height(spot);
            vec3 foot = vec3(spot.x, ground + 0.004, spot.y);
            float far = distance(foot, eye);
            kind = chance.z;
            float size = mix(0.035, 0.085, chance.z * chance.z) * (0.55 + 0.75 * age);
            vec3 side = normalize(cross(vec3(0.0, 1.0, 0.0), foot - eye + vec3(0.0001)));
            seen = smoothstep(ROOM * 0.8, ROOM * 0.4, far) * step(-40.0, ground);
            vec3 place = foot + (side * (UV.x - 0.5) * 1.6 + vec3(0.0, 1.0, 0.0) * UV.y) * size;
            VERTEX = (VIEW_MATRIX * vec4(seen > 0.0 ? place : eye, 1.0)).xyz;
            NORMAL = vec3(0.0, 0.0, 1.0);
        }

        void fragment() {
            // A crown that opens and small drops above it
            vec2 p = vec2(UV.x * 2.0 - 1.0, UV.y);
            float open = 0.15 + 0.75 * age;
            float rim = exp(-pow((abs(p.x) - open * (0.35 + 0.65 * p.y)) * 9.0, 2.0)) * smoothstep(0.62, 0.0, p.y) * (1.0 - age);
            float drops = 0.0;
            for (int i = 0; i < 4; i++) {
                float n = float(i);
                float lean = (n - 1.5) * 0.42 + (kind - 0.5) * 0.5;
                vec2 drop = vec2(lean * age * 1.5, (1.7 + 0.5 * sin(n * 2.4 + kind * 9.0)) * age * (1.15 - age));
                drops += smoothstep(0.11, 0.03, length((p - drop) * vec2(1.6, 1.0)));
            }
            float foot = smoothstep(0.1, 0.0, p.y) * smoothstep(open + 0.1, open - 0.2, abs(p.x)) * (1.0 - age) * 0.7;
            ALBEDO = light * (1.0 + storm.z * 3.0);
            ALPHA = clamp(rim * 0.8 + drops + foot, 0.0, 1.0) * seen * strength * smoothstep(1.0, 0.7, age);
        }
        """;

    /// <summary>Flakes sink slowly and swing on their way. In a storm the wind takes them along.</summary>
    private const string FlakeCode = """
        shader_type spatial;
        render_mode unshaded, blend_mix, depth_draw_never, cull_disabled, shadows_disabled, fog_disabled, skip_vertex_transform;

        """ + Rain.Code + """
        uniform vec3 light = vec3(0.9);
        // How many of the flakes fall, and how hard the wind blows
        uniform float amount = 1.0;
        uniform float gale = 0.0;
        global uniform vec4 wind;

        varying float seen;
        varying flat float form;

        void vertex() {
            float chance = UV2.y;
            vec3 room = vec3(UV2.x, min(UV2.x * 0.8, 22.0), UV2.x);
            float speed = 0.9 + chance * 0.8 + gale * 1.6;
            vec3 fall = vec3(wind.x * (0.5 + gale * 2.2) + gale * 5.0, -speed, wind.y * (0.5 + gale * 2.2) + gale * 1.8);
            vec3 eye = CAMERA_POSITION_WORLD;
            vec3 middle = eye + INV_VIEW_MATRIX[2].xyz * -UV2.x * 0.36;
            float phase = chance * 91.0 + VERTEX.x * 37.0;
            vec3 swing = vec3(sin(TIME * (0.9 + chance) + phase), 0.0, cos(TIME * (0.7 + chance * 0.8) + phase * 1.7)) * (0.22 + 0.2 * chance);
            vec3 spot = VERTEX * room + fall * TIME + swing;
            spot = middle + mod(spot - middle, room) - room * 0.5;
            float ground = rain_height(spot.xz);
            float far = distance(spot, eye);
            form = fract(chance * 17.3);
            float pixel = 2.0 * far / (abs(PROJECTION_MATRIX[1][1]) * min(VIEWPORT_SIZE.y, 800.0));
            float wide = mix(0.014, 0.046, form * form);
            // Smaller than two pixels it would flicker, so it gets fainter instead.
            float shown = max(wide, pixel * 2.6);
            seen = pow(wide / shown, 0.8) * smoothstep(0.35, 1.3, far) * (1.0 - smoothstep(UV2.x * 0.55, UV2.x * 0.84, far)) * step(ground, spot.y) * step(fract(chance * 7.7), amount);
            vec3 side = INV_VIEW_MATRIX[0].xyz;
            vec3 up = INV_VIEW_MATRIX[1].xyz;
            vec3 place = seen > 0.0 ? spot + (side * (UV.x - 0.5) + up * (UV.y - 0.5)) * shown : eye;
            VERTEX = (VIEW_MATRIX * vec4(place, 1.0)).xyz;
            NORMAL = vec3(0.0, 0.0, 1.0);
        }

        void fragment() {
            // Not a disc: several crystals that hang together
            vec2 p = UV * 2.0 - 1.0;
            float turn = atan(p.y, p.x) + form * 6.28;
            float edge = 0.72 + 0.14 * sin(turn * 3.0) + 0.1 * sin(turn * 5.0 + form * 20.0);
            ALBEDO = light;
            ALPHA = smoothstep(edge, edge * 0.35, length(p)) * seen * 0.92;
        }
        """;

    /// <summary>For <see cref="ShaderPrograms"/>.</summary>
    public static System.Collections.Generic.IEnumerable<string> Programs => [DropCode, SplashCode, FlakeCode];

    /// <summary>Drops near the camera, those in the distance and splashes, for each level of <see cref="GraphicsParts.Rain"/>.</summary>
    private static readonly (int Near, int Far, int Splashes)[] m_Amounts = [(2600, 2400, 500), (5200, 5200, 1100), (6800, 8000, 1900)];

    private const float NearRoom = 14;
    private const float FarRoom = 46;

    private readonly MeshInstance3D m_Drops = CreatePart(DropCode);
    private readonly MeshInstance3D m_Splashes = CreatePart(SplashCode);
    private readonly MeshInstance3D m_Flakes = CreatePart(FlakeCode);
    private int m_Level = -1;
    private int m_Built = -1;
    private Weather m_Weather;
    private float m_Snow;

    public override void _Ready()
    {
        AddChild(m_Flakes);
        AddChild(m_Drops);
        AddChild(m_Splashes);
        Visible = false;
    }

    /// <summary>One of the levels of <see cref="GraphicsParts.Rain"/>.</summary>
    public void SetLevel(int level)
    {
        m_Level = Math.Clamp(level, 0, m_Amounts.Length - 1);
        Update();
    }

    /// <param name="light">Color and brightness of the drops, they shine in the light of the sky.</param>
    /// <param name="snow">See <see cref="MapLight.Snow"/>.</param>
    public void Show(Weather weather, float snow, Color light)
    {
        (m_Weather, m_Snow) = (weather, snow);
        // Flakes are white themselves and as bright as the ground they fall on.
        ((ShaderMaterial)m_Flakes.MaterialOverride).SetShaderParameter("light", new Vector3(light.R, light.G, light.B) * (weather == Weather.Dry ? 1.5f : 1.3f));
        foreach (MeshInstance3D part in (MeshInstance3D[])[m_Drops, m_Splashes])
        {
            var material = (ShaderMaterial)part.MaterialOverride;
            material.SetShaderParameter("light", new Vector3(light.R, light.G, light.B));
        }

        Update();
    }

    private void Update()
    {
        Visible = (m_Weather != Weather.Dry || m_Snow > 0) && !Rain.Without("drops");
        if (!Visible || m_Level < 0)
        {
            return;
        }

        if (m_Built != m_Level)
        {
            m_Built = m_Level;
            (int near, int far, int splashes) = m_Amounts[m_Level];
            m_Drops.Mesh = CreateQuads([(near, NearRoom), (far, FarRoom)], isSplash: false);
            m_Splashes.Mesh = CreateQuads([(splashes, 0)], isSplash: true);
            m_Flakes.Mesh = CreateQuads([(near, NearRoom), (far, FarRoom)], isSplash: false);
        }

        m_Flakes.Visible = m_Snow > 0;
        m_Drops.Visible = m_Splashes.Visible = m_Snow <= 0;
        var flakes = (ShaderMaterial)m_Flakes.MaterialOverride;
        flakes.SetShaderParameter("amount", m_Weather == Weather.Dry ? m_Snow : m_Weather == Weather.Rain ? Mathf.Max(m_Snow, 0.75f) : 1);
        flakes.SetShaderParameter("gale", m_Weather == Weather.Storm ? 1f : 0f);

        // Fewer drops are a little stronger, so that it looks like the same rain.
        float heavy = (m_Weather == Weather.Storm ? 1.1f : 0.85f) * (m_Level switch { 0 => 1.35f, 1 => 1.15f, _ => 1 });
        ((ShaderMaterial)m_Drops.MaterialOverride).SetShaderParameter("strength", 0.44f * heavy);
        ((ShaderMaterial)m_Splashes.MaterialOverride).SetShaderParameter("strength", 0.6f * heavy);
    }

    private static MeshInstance3D CreatePart(string code) => new()
    {
        MaterialOverride = new ShaderMaterial { Shader = ShaderPrograms.Get(code) },
        CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        GIMode = GeometryInstance3D.GIModeEnum.Disabled,
        // The shader puts it around the camera.
        CustomAabb = new Godot.Aabb(new Vector3(-500, -500, -500), new Vector3(1000, 1000, 1000)),
    };

    private static ArrayMesh CreateQuads((int Count, float Room)[] groups, bool isSplash)
    {
        int count = 0;
        foreach ((int part, _) in groups)
        {
            count += part;
        }

        var random = new Random(4711);
        var places = new Vector3[count * 4];
        var corners = new Vector2[count * 4];
        var others = new Vector2[count * 4];
        var order = new int[count * 6];
        int number = 0;
        foreach ((int part, float room) in groups)
        {
            for (int i = 0; i < part; i++, number++)
            {
                var place = new Vector3(random.NextSingle(), random.NextSingle(), random.NextSingle());
                float chance = random.NextSingle();
                for (int corner = 0; corner < 4; corner++)
                {
                    places[(number * 4) + corner] = place;
                    corners[(number * 4) + corner] = new Vector2(corner & 1, corner >> 1);
                    others[(number * 4) + corner] = new Vector2(isSplash ? number : room, chance);
                }

                ReadOnlySpan<int> triangles = [0, 1, 2, 2, 1, 3];
                for (int corner = 0; corner < 6; corner++)
                {
                    order[(number * 6) + corner] = (number * 4) + triangles[corner];
                }
            }
        }

        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = places;
        arrays[(int)Mesh.ArrayType.TexUV] = corners;
        arrays[(int)Mesh.ArrayType.TexUV2] = others;
        arrays[(int)Mesh.ArrayType.Index] = order;
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }
}
