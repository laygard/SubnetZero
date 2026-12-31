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
        #ifndef STILL
            float t = clamp(age - CUSTOM1.w, 0.0, CUSTOM0.w);
            float share = t / max(CUSTOM0.w, 0.001);
            float angle = CUSTOM2.w * share;
            VERTEX = CUSTOM0.xyz + CUSTOM1.xyz * t - vec3(0.0, 4.905 * t * t, 0.0) + turned(VERTEX, CUSTOM2.xyz, angle);
            NORMAL = turned(NORMAL, CUSTOM2.xyz, angle);
        #endif
            edge = COLOR.a;
        }

        void fragment() {
            // A face is only seen by what it mirrors, more of it from the side. The broken edge is dark green like a bottle.
            float broken = step(0.5, edge);
            float mirror = 0.05 + 0.95 * pow(1.0 - clamp(abs(dot(NORMAL, VIEW)), 0.0, 1.0), 5.0);
            ALBEDO = mix(mix(COLOR.rgb, vec3(0.93, 1.0, 0.98), 0.6), COLOR.rgb, broken);
            METALLIC = mix(0.85, 0.0, broken);
            SPECULAR = 1.0;
            ROUGHNESS = mix(0.04, 0.12, broken);
            ALPHA = clamp(mix(edge + mirror, edge + mirror * 0.4, broken), 0.0, 0.95);
        }
        """;

    /// <summary>
    /// A room that is only calculated. A window and the hole that is left of it show the same one. The place is seen from the middle
    /// of the glass in meters, walls are those to the left, below, to the right and above, look is the depth, a number for the looks,
    /// the brightness and the light (0 dark, 1 a lamp, 2 the sky behind glass bricks).
    /// </summary>
    private const string RoomPart = """
        varying vec3 place;
        varying vec3 eye;
        varying flat vec4 walls;
        varying flat vec4 look;

        float noise(vec2 p) {
            return fract(sin(dot(floor(p), vec2(12.9898, 78.233))) * 43758.5453);
        }

        void room(out vec3 albedo, out vec3 shine) {
            shine = vec3(0.0);
            vec3 way = normalize(place - eye);
            way.z = min(way.z, -0.0001);
            vec3 side = vec3(way.x > 0.0 ? walls.z : walls.x, way.y > 0.0 ? walls.w : walls.y, -look.x);
            vec3 far = abs((side - place) / (abs(way) + 1e-5) * sign(way + 1e-6));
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
            float light = 0.5 / (1.0 + 0.1 * t * t) + 0.16;
            albedo = color * light * (0.55 + 0.45 * corner) * look.z;
            if (look.w > 1.5) {
                // Behind glass bricks there is only the sky.
                albedo = vec3(0.05, 0.06, 0.065);
                if (t == far.z) {
                    albedo = vec3(0.0);
                    shine = mix(vec3(0.78, 0.86, 0.9), vec3(0.36, 0.56, 0.8), clamp(way.y * 1.2 + 0.4, 0.0, 1.0));
                }
            } else if (look.w > 0.5) {
                shine = color * vec3(1.0, 0.76, 0.5) * (0.5 + 0.5 * corner) * 0.75;
            }
        }

        """;

    /// <summary>What one sees through a hole.</summary>
    private const string RoomLook = """
        void fragment() {
            vec3 albedo;
            vec3 shine;
            room(albedo, shine);
            ALBEDO = albedo;
            EMISSION = shine;
            ROUGHNESS = 1.0;
            AO = 0.5;
            NORMAL = normalize((VIEW_MATRIX * MODEL_MATRIX * vec4(0.0, 0.0, 1.0, 0.0)).xyz);
        }

        void light() {
            // The sun shines on the house, only a little of it gets into the room.
            DIFFUSE_LIGHT += clamp(dot(NORMAL, LIGHT), 0.0, 1.0) * ATTENUATION * LIGHT_COLOR / PI * 0.06;
        }
        """;

    /// <summary>Size and room of a sheet, from the place where it is drawn.</summary>
    private const string SheetPart = """
        uniform float lamp = 0.0;
        varying flat vec2 size;
        varying flat vec2 number;

        void vertex() {
            vec3 right = normalize(MODEL_MATRIX[0].xyz), up = normalize(MODEL_MATRIX[1].xyz), front = normalize(MODEL_MATRIX[2].xyz);
            vec3 away = CAMERA_POSITION_WORLD - MODEL_MATRIX[3].xyz;
            eye = vec3(dot(away, right), dot(away, up), dot(away, front));
            number = MODEL_MATRIX[3].xz + MODEL_MATRIX[3].yy;
        #ifdef CRACKED
            size = CUSTOM2.xy;
            place = VERTEX;
            walls = CUSTOM0;
            look = CUSTOM1;
        #else
            size = vec2(length(MODEL_MATRIX[0].xyz), length(MODEL_MATRIX[1].xyz));
            place = vec3(VERTEX.xy * size, 0.0);
            // The same numbers as in GlassPanes.RoomOf
            float along = dot(MODEL_MATRIX[3].xyz, right), height = MODEL_MATRIX[3].y;
            float column = floor(along / ROOM_WIDTH), row = floor(height / ROOM_HEIGHT);
            vec2 low = vec2(column * ROOM_WIDTH - along, row * ROOM_HEIGHT - height);
            float luck = float((int(column) * 73 + int(row) * 151 + int(round(front.x * 2.0)) * 17) & 63) / 63.0;
            walls = vec4(min(low, -size - 0.08), max(low + vec2(ROOM_WIDTH, ROOM_HEIGHT), size + 0.08));
            look = vec4(3.0 + luck * 1.5, luck, 0.8, lamp);
        #endif
        }

        """;

    /// <summary>A window that is gone from the start.</summary>
    private const string HoleCode = """
        shader_type spatial;
        render_mode specular_disabled;

        """ + RoomPart + SheetPart + RoomLook;

    private const string RoomCode = """
        shader_type spatial;
        render_mode specular_disabled;

        """ + RoomPart + """
        void vertex() {
            place = VERTEX;
            eye = (inverse(MODEL_MATRIX) * vec4(CAMERA_POSITION_WORLD, 1.0)).xyz;
            walls = CUSTOM0;
            look = CUSTOM1;
        }

        """ + RoomLook;

    /// <summary>
    /// A window as one sees it from the street: the sky and the houses in the glass, more of them from the side, the dark room
    /// behind it, dirt in the corners and streaks of rain. No pane is quite flat, so the reflection bends a little.
    /// </summary>
    private const string WindowCode = """
        shader_type spatial;

        """ + RoomPart + SheetPart + """
        // With bounced light the renderer would mirror the coarse blocks that it keeps of the houses, as colored bands. Then the glass
        // brings its own reflection: the houses across the street as a dark strip, haze above their roofs and the sky.
        uniform bool own_sky = false;
        uniform vec3 haze : source_color = vec3(0.7);
        uniform vec3 zenith : source_color = vec3(0.17, 0.33, 0.6);
        uniform float clouds = 0.5;
        varying float grime;

        float soft(vec2 p) {
            vec2 f = fract(p);
            f = f * f * (3.0 - 2.0 * f);
            return mix(mix(noise(p), noise(p + vec2(1.0, 0.0)), f.x), mix(noise(p + vec2(0.0, 1.0)), noise(p + vec2(1.0, 1.0)), f.x), f.y);
        }

        void fragment() {
            vec3 albedo;
            vec3 shine;
            room(albedo, shine);
            // The color of the map says how clean and how dark the window is, and its alpha how much of the sky is above it.
            float bright = dot(COLOR.rgb, vec3(0.3, 0.5, 0.2));
            vec3 tint = clamp(COLOR.rgb / max(bright, 0.02), 0.6, 1.5) * clamp(bright * 4.0, 0.15, 1.0);
            vec2 edge = size - abs(place.xy);
            vec2 spot = place.xy + number * 7.0;
            // Somebody cleaned one window last week and the next one years ago. Small panes have a narrow rim.
            float care = noise(number * 33.0);
            float narrow = 1.0 / clamp(min(size.x, size.y) * 2.5, 0.35, 1.0);
            float corner = (exp(-min(edge.x, edge.y) * 26.0 * narrow) + exp(-length(max(edge, 0.0)) * 9.0 * narrow) * 0.8) * mix(0.15, 1.0, care * care);
            float rain = smoothstep(0.55, 0.95, soft(vec2(spot.x * 34.0, spot.y * 1.6))) * smoothstep(0.25, 0.8, soft(spot * 2.3));
            grime = clamp(corner * (0.35 + 0.65 * soft(spot * 19.0)) * 0.7 + rain * mix(0.05, 0.22, noise(number * 71.0)) + soft(spot * 3.1) * soft(spot * 47.0) * 0.09 + 0.015, 0.0, 0.85);
            ALBEDO = mix(albedo * tint * vec3(0.86, 0.95, 0.92), vec3(0.3, 0.285, 0.25), grime);
            EMISSION = shine * tint * (1.0 - grime);
            AO = mix(0.5, 1.0, grime);
            METALLIC = 0.0;
            SPECULAR = 1.0;
            // Quite smooth where it is clean. A little rougher, and the bounced light would mirror the wall around the window in it.
            ROUGHNESS = mix(0.0, 0.6, smoothstep(0.08, 0.6, grime));
            // Old glass is wavy, and every pane sits a little differently in its frame.
            vec2 lean = vec2(noise(number * 91.0), noise(number * 57.0)) - 0.5;
            vec2 wave = vec2(soft(spot * 2.7), soft(spot * 2.7 + 40.0)) - 0.5;
            vec3 normal = normalize(NORMAL);
            vec3 right = normalize((VIEW_MATRIX * vec4(MODEL_MATRIX[0].xyz, 0.0)).xyz), up = normalize((VIEW_MATRIX * vec4(MODEL_MATRIX[1].xyz, 0.0)).xyz);
            NORMAL = normalize(normal + right * (lean.x * 0.03 + wave.x * 0.022) + up * (lean.y * 0.03 + wave.y * 0.022));
            if (own_sky) {
                // It is smooth, so the panes may sit more crooked in it than in the real one: some catch the sky and their neighbors the street.
                vec3 tilted = normalize(NORMAL + right * lean.x * 0.08 + up * (lean.y * 0.14 + 0.03));
                vec3 way = normalize((INV_VIEW_MATRIX * vec4(reflect(-VIEW, tilted), 0.0)).xyz);
                vec2 high = way.xz / (max(way.y, 0.0) + 0.25) * 2.2;
                float cloud = smoothstep(0.75 - clouds * 0.6, 1.0 - clouds * 0.3, soft(high) * 0.65 + soft(high * 2.7 + 9.0) * 0.35);
                vec3 sky = mix(haze, mix(zenith, haze, 0.25), smoothstep(0.05, 0.75, way.y));
                sky = mix(sky, vec3(1.0), cloud * 0.7 * smoothstep(0.05, 0.3, way.y));
                float roofs = 0.02 + 0.13 * soft(vec2(atan(way.x, way.z) * 9.0, number.x));
                vec3 street = haze * mix(0.52, 0.35, smoothstep(-0.25, 0.05, way.y));
                sky = mix(street, sky, smoothstep(roofs - 0.03, roofs + 0.05, way.y));
                float grazing = 1.0 - clamp(dot(tilted, VIEW), 0.0, 1.0);
                EMISSION += sky * (0.21 + 0.79 * pow(grazing, 3.5)) * (1.0 - grime) * mix(0.15, 1.0, COLOR.a);
                SPECULAR = 0.15;
                ROUGHNESS = max(ROUGHNESS, 0.5);
            }
        }

        void light() {
            DIFFUSE_LIGHT += clamp(dot(NORMAL, LIGHT), 0.0, 1.0) * ATTENUATION * LIGHT_COLOR / PI * mix(0.06, 1.0, grime);
            float glint = pow(clamp(dot(NORMAL, normalize(LIGHT + VIEW)), 0.0, 1.0), mix(1800.0, 60.0, grime));
            SPECULAR_LIGHT += glint * ATTENUATION * LIGHT_COLOR * SPECULAR_AMOUNT * mix(6.0, 0.15, grime);
        }
        """;

    /// <summary>Glass bricks: thick, with a dark joint around them, and the day behind them bends in their waves.</summary>
    private const string BrickCode = """
        shader_type spatial;
        varying vec2 at;
        varying flat float number;

        void vertex() {
            number = fract(sin(dot(MODEL_MATRIX[3].xyz, vec3(12.9, 78.2, 37.7))) * 43758.5);
        #ifdef CRACKED
            at = VERTEX.xy / CUSTOM2.xy;
        #else
            at = VERTEX.xy;
        #endif
        }

        void fragment() {
            float edge = 1.0 - max(abs(at.x), abs(at.y));
            vec2 bend = at + 0.05 * sin(at.yx * 9.0 + number * 6.28);
            float wave = 0.86 + 0.14 * sin(bend.x * 15.0) * (0.6 + 0.4 * sin(bend.y * 4.0 + number * 9.0));
            float thick = smoothstep(0.0, 0.32, edge);
            vec3 day = mix(vec3(0.16, 0.3, 0.27), vec3(0.6, 0.71, 0.73), thick) * wave * (0.82 + 0.3 * number);
            ALBEDO = vec3(0.1, 0.13, 0.125);
            EMISSION = day * COLOR.rgb;
            ROUGHNESS = 0.12;
            SPECULAR = 0.7;
            NORMAL = normalize(NORMAL + (VIEW_MATRIX * vec4(MODEL_MATRIX[0].xyz / length(MODEL_MATRIX[0].xyz), 0.0)).xyz * cos(bend.x * 15.0) * 0.12);
        }
        """;

    private static readonly System.Collections.Generic.Dictionary<(string Name, bool Cracked), ShaderMaterial> m_Sheets = [];

    /// <summary>What a sheet looks like that can break, or null if it keeps the material of the map.</summary>
    /// <param name="cracked">Drawn as single pieces that bring their size with them.</param>
    public static ShaderMaterial? SheetOf(string? name, bool cracked)
    {
        if (name is not (Core.PaneFinder.Window or Core.PaneFinder.Lit or Core.PaneFinder.Daylight))
        {
            return null;
        }

        if (!m_Sheets.TryGetValue((name, cracked), out ShaderMaterial? result))
        {
            result = new ShaderMaterial { Shader = ShaderPrograms.Get(SheetProgram(name == Core.PaneFinder.Daylight ? BrickCode : WindowCode, cracked)) };
            result.SetShaderParameter("lamp", name == Core.PaneFinder.Lit ? 1 : 0);
            Reflect(name, result);
            m_Sheets[(name, cracked)] = result;
        }

        return result;
    }

    private static (bool IsOwn, Color Haze, Color Zenith, float Clouds) m_Reflection = (false, new Color(0.7f, 0.7f, 0.7f), new Color(0.17f, 0.33f, 0.6f), 0.5f);

    /// <summary>What windows mirror while there is bounced light. Without it they mirror the real sky.</summary>
    public static void SetReflection(bool own, Color haze, Color zenith, float clouds)
    {
        m_Reflection = (own, haze, zenith, clouds);
        foreach (((string name, _), ShaderMaterial material) in m_Sheets)
        {
            Reflect(name, material);
        }
    }

    private static void Reflect(string name, ShaderMaterial material)
    {
        if (name == Core.PaneFinder.Daylight)
        {
            return;
        }

        material.SetShaderParameter("own_sky", m_Reflection.IsOwn);
        material.SetShaderParameter("haze", m_Reflection.Haze);
        material.SetShaderParameter("zenith", m_Reflection.Zenith);
        material.SetShaderParameter("clouds", m_Reflection.Clouds);
    }

    /// <summary>For <see cref="ShaderPrograms"/>.</summary>
    public static System.Collections.Generic.IEnumerable<string> Programs =>
        [ShardCode, RoomCode, WithRoom(HoleCode), TeethProgram, SheetProgram(WindowCode, false), SheetProgram(WindowCode, true), SheetProgram(BrickCode, false), SheetProgram(BrickCode, true)];

    private static string TeethProgram => ShardCode.Replace("shader_type spatial;", "shader_type spatial;\n#define STILL\n");

    private static string SheetProgram(string code, bool cracked) => cracked ? WithRoom(code).Replace("shader_type spatial;", "shader_type spatial;\n#define CRACKED\n") : WithRoom(code);

    private static string WithRoom(string code) => code.Replace("ROOM_WIDTH", GlassPanes.RoomWidth.ToString("0.0##", System.Globalization.CultureInfo.InvariantCulture)).Replace("ROOM_HEIGHT", GlassPanes.RoomHeight.ToString("0.0##", System.Globalization.CultureInfo.InvariantCulture));

    private static Shader? m_ShardShader;
    private static ShaderMaterial? m_Room;
    private static ShaderMaterial? m_Hole;
    private static StandardMaterial3D? m_Cracks;
    private static ShaderMaterial? m_Teeth;

    /// <summary>One for each window, because each of them has its own time.</summary>
    public static ShaderMaterial CreateShards() => new() { Shader = m_ShardShader ??= ShaderPrograms.Get(ShardCode) };

    public static ShaderMaterial Room => m_Room ??= new ShaderMaterial { Shader = ShaderPrograms.Get(RoomCode) };

    /// <summary>The same room for a sheet that brings only its place and size with it.</summary>
    public static ShaderMaterial Hole => m_Hole ??= new ShaderMaterial { Shader = ShaderPrograms.Get(WithRoom(HoleCode)) };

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
    public static ShaderMaterial Teeth => m_Teeth ??= new ShaderMaterial { Shader = ShaderPrograms.Get(TeethProgram) };
}
