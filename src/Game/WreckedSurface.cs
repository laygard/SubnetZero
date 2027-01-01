using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SubnetZero.Core;

namespace SubnetZero.Game;

/// <summary>
/// What a vehicle looks like after an explosion or with a flat tire: pushed in sheet metal, soot, bare metal where the paint is gone, and
/// tires that lie on the ground. Later it is scratched all over, and in the end it burns out. Only vehicles that have something get these materials.
/// </summary>
public static class WreckedSurface
{
    /// <summary>How far a wheel without air goes down, in meters.</summary>
    public const float SinkMeters = 0.055f;

    private const int MostPlates = 4;

    // All places are in meters on the model. What is pressed in only depends on the place, so no seam opens between two materials.
    private const string Code = """
        shader_type spatial;
        render_mode blend_mix, depth_draw_opaque, cull_back, diffuse_burley, specular_schlick_ggx;

        uniform sampler2D albedo_map : source_color, filter_linear_mipmap_anisotropic, repeat_enable, hint_default_white;
        uniform sampler2D normal_map : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
        uniform sampler2D orm_map : filter_linear_mipmap_anisotropic, repeat_enable, hint_default_white;
        uniform vec4 tint : source_color = vec4(1.0);
        uniform float rough = 1.0;
        uniform float metal = 1.0;
        // See VehiclePaint
        uniform bool repaint = false;
        uniform vec3 before = vec3(1.0);
        uniform vec3 after = vec3(1.0);
        const vec3 DIRT = vec3(0.115, 0.090, 0.062);

        // 1 paint on sheet metal, 0 everything else
        uniform float sheet = 0.0;
        // Broken glass of lamps
        uniform bool gone = false;
        // How much it has taken, and how far the fire has come: 1 is burnt out
        uniform float worn = 0.0;
        uniform float burnt = 0.0;
        // Where the fire begins
        uniform vec3 engine = vec3(0.0);
        uniform float height = 1.5;
        uniform float seed = 0.0;
        uniform int hit_count = 0;
        // Place and strength, and the way of an explosion
        uniform vec4 hit_at[12];
        uniform vec4 hit_way[12];
        uniform int wheel_count = 0;
        // Middle and radius
        uniform vec4 wheel_at[8];
        // 1 without air, and the width
        uniform vec4 wheel_state[8];
        uniform vec4 plate_at[4];

        varying vec3 place;
        varying vec3 facing;
        varying float pressed;

        float hash(vec3 p) {
            p = fract(p * vec3(0.1031, 0.1030, 0.0973) + 0.137);
            p += dot(p, p.yxz + 33.33);
            return fract((p.x + p.y) * p.z);
        }

        float noise(vec3 p) {
            vec3 cell = floor(p);
            vec3 f = p - cell;
            f = f * f * (3.0 - 2.0 * f);
            return mix(mix(mix(hash(cell), hash(cell + vec3(1.0, 0.0, 0.0)), f.x), mix(hash(cell + vec3(0.0, 1.0, 0.0)), hash(cell + vec3(1.0, 1.0, 0.0)), f.x), f.y),
                mix(mix(hash(cell + vec3(0.0, 0.0, 1.0)), hash(cell + vec3(1.0, 0.0, 1.0)), f.x), mix(hash(cell + vec3(0.0, 1.0, 1.0)), hash(cell + vec3(1.0)), f.x), f.y), f.z);
        }

        // Smooth hills from 0 to 1. Every corner asks many times, so it has to be cheap.
        float hills(vec3 p) {
            return 0.5 + 0.5 * sin(p.x * 2.1 + 1.7 * sin(p.y * 1.7 + p.z * 0.9)) * sin(p.z * 2.3 + p.y * 1.1 + 1.4 * sin(p.x * 1.3));
        }

        // Wheels keep their shape, and so does what holds a number plate. The frame of the windows gives way less than the doors.
        float softness(vec3 p) {
            float soft = 1.0 - 0.65 * smoothstep(0.58, 0.72, p.y / height);
            for (int i = 0; i < wheel_count; i++) {
                float aside = smoothstep(wheel_state[i].y * 0.5 + 0.02, wheel_state[i].y * 0.5 + 0.2, abs(p.x - wheel_at[i].x));
                soft *= max(smoothstep(wheel_at[i].w * 1.05, wheel_at[i].w * 1.6, length(p.yz - wheel_at[i].yz)), aside);
            }
            for (int i = 0; i < 4; i++) {
                if (plate_at[i].w > 0.0) {
                    soft *= smoothstep(plate_at[i].w, plate_at[i].w + 0.3, length(p - plate_at[i].xyz));
                }
            }
            return soft;
        }

        vec3 dent(vec3 p) {
            vec3 way = vec3(0.0);
            float close = 0.0;
            for (int i = 0; i < hit_count; i++) {
                float strength = hit_at[i].w;
                float far = length(p - hit_at[i].xyz) / (0.45 + 0.6 * strength);
                float near = exp(-far * far * 1.5) * strength;
                way += hit_way[i].xyz * near * 0.24 * (0.3 + 1.3 * hills(p * 2.7 + seed + float(i) * 3.7));
                close = max(close, near);
            }
            // Folds that run across the sheet
            vec3 q = p * 5.5 + seed;
            way += (vec3(hills(q), hills(q.yzx + 1.9), hills(q.zxy + 3.7)) - 0.5) * close * 0.09;
            way *= min(1.0, 0.27 / max(length(way), 0.0001));
            return way * softness(p);
        }

        void vertex() {
            place = VERTEX;
            facing = NORMAL;
            vec3 way = dent(place);
            pressed = length(way);
            if (hit_count > 0) {
                const float gap = 0.03;
                vec3 change = vec3(dot(dent(place + vec3(gap, 0.0, 0.0)) - way, NORMAL), dot(dent(place + vec3(0.0, gap, 0.0)) - way, NORMAL), dot(dent(place + vec3(0.0, 0.0, gap)) - way, NORMAL)) / gap;
                change -= NORMAL * dot(change, NORMAL);
                NORMAL = normalize(NORMAL - clamp(change, vec3(-1.2), vec3(1.2)));
            }
            VERTEX += way;
            if (burnt > 0.0) {
                // Hot sheet metal sags, the roof most of all.
                float high = smoothstep(0.45, 1.0, place.y / height);
                float weak = softness(place) * max(sheet, 0.3);
                VERTEX.y -= burnt * weak * high * (0.02 + 0.09 * hills(place * 1.9 + seed));
                VERTEX.x -= burnt * weak * sign(place.x) * smoothstep(0.1, 0.5, abs(place.x)) * 0.035 * hills(place.zxy * 2.6 + seed);
            }
            for (int i = 0; i < wheel_count; i++) {
                vec3 from = place - wheel_at[i].xyz;
                float low = SINK - place.y;
                if (wheel_state[i].x > 0.5 && low > -0.05 && abs(from.x) < wheel_state[i].y * 0.5 + 0.06 && abs(from.z) < wheel_at[i].w) {
                    // The rubber goes to both sides where the wheel stands on it.
                    float bulge = smoothstep(-0.05, SINK, low);
                    VERTEX.y = max(VERTEX.y, SINK);
                    VERTEX.x += sign(from.x) * bulge * 0.03;
                    VERTEX.z += sign(from.z) * bulge * 0.02;
                }
            }
        }

        void fragment() {
            if (gone) {
                discard;
            }
            vec3 color = texture(albedo_map, UV).rgb * tint.rgb;
            if (repaint) {
                vec3 way = before - DIRT;
                float share = clamp(dot(color - DIRT, way) / max(dot(way, way), 0.0001), 0.0, 1.2);
                color = clamp(color + (after - before) * share, 0.0, 1.0);
            }
            vec3 orm = texture(orm_map, UV).rgb;
            float shine = orm.g * rough;
            float metallic = orm.b * metal;
            float fine = noise(place * 130.0 + seed);
            float coarse = noise(place * 21.0 + seed);
            float wide = noise(place * 5.3 + seed);
            float soot = 0.0;
            float bare = 0.0;
            float holes = 0.0;
            for (int i = 0; i < hit_count; i++) {
                float strength = hit_at[i].w;
                vec3 to_here = place - hit_at[i].xyz;
                float far = length(to_here);
                float side = smoothstep(-0.35, 0.5, -dot(facing, hit_way[i].xyz));
                float reach = 0.5 + 1.1 * strength;
                float cloud = 1.0 - smoothstep(0.15, 1.0, far / reach + (wide - 0.5) * 0.55 + (coarse - 0.5) * 0.25);
                soot = max(soot, cloud * side * (0.35 + 0.65 * strength));
                // Splinters have gone through the paint.
                vec3 cell = floor(place * 27.0 + seed);
                float spot = length(fract(place * 27.0 + seed) - 0.5);
                float size = 0.1 + 0.2 * hash(cell + 9.0) * strength;
                float struck = step(0.92, hash(cell + 3.0)) * step(0.3, side) * (1.0 - smoothstep(0.5, 1.0, far / (reach * 1.3)));
                bare = max(bare, step(spot, size + (fine - 0.5) * 0.08) * struck);
                holes = max(holes, step(spot, size * 0.5) * struck);
            }
            // Paint flakes off where the sheet is bent.
            float bent = smoothstep(0.03, 0.2, pressed);
            float flakes = noise(place * 34.0 + seed) * 0.6 + fine * 0.25 + (1.0 - wide) * 0.4;
            bare = max(bare, smoothstep(0.0, 0.05, flakes - (1.12 - 0.42 * bent)) * step(0.01, bent)) * sheet;
            color = mix(color, vec3(0.5, 0.49, 0.47) * (0.6 + 0.5 * fine), bare);
            shine = mix(shine, 0.42, bare);
            metallic = mix(metallic, 0.85, bare);
            soot = clamp(max(soot, holes * sheet), 0.0, 0.93);
            color = mix(color, vec3(0.016, 0.014, 0.013) + color * 0.04, soot);
            shine = mix(shine, 0.92, soot);
            metallic *= 1.0 - soot;
            if (worn > 0.0 && sheet > 0.5 && burnt < 1.0) {
                // Long scratches through the paint, and grime around them
                float scratch = 0.0;
                for (int i = 0; i < 2; i++) {
                    float turned = place.z * (i == 0 ? 0.55 : -0.9) + seed;
                    vec2 along = vec2(place.z * 3.1 + place.y * 1.9 + place.x * 1.3, (place.y * 1.3 + place.x + turned) * 85.0);
                    float line = smoothstep(0.80, 0.95, noise(vec3(along, float(i) * 9.0)));
                    scratch = max(scratch, line * smoothstep(0.66 - 0.28 * worn, 0.78 - 0.28 * worn, noise(place * 2.9 + seed + float(i) * 17.0)));
                }
                float chips = smoothstep(0.0, 0.05, noise(place * 58.0 + seed) * 0.65 + wide * 0.45 - (1.0 - 0.2 * worn));
                float off = max(scratch * 0.75, chips) * (1.0 - soot);
                color = mix(color, vec3(0.42, 0.40, 0.38) * (0.6 + 0.5 * fine), off);
                shine = mix(shine, 0.5, off);
                color *= 1.0 - 0.35 * worn * smoothstep(0.35, 0.8, coarse * 0.5 + wide * 0.5);
                shine = mix(shine, 0.85, worn * 0.5 * wide);
            }
            if (burnt > 0.0) {
                // The fire goes from the engine to the back. Behind it lies what is left: bare steel, ash and the first rust.
                float front = burnt * 1.35 - length((place - engine) * vec3(0.7, 0.5, 1.0)) / 4.6 * 0.95 + (wide - 0.5) * 0.3 + (coarse - 0.5) * 0.12;
                float charred = smoothstep(-0.02, 0.10, front);
                float ash = smoothstep(0.12, 0.45, front);
                vec3 coal = vec3(0.022, 0.020, 0.019) * (0.7 + 0.8 * fine);
                float up = smoothstep(-0.1, 0.9, facing.y);
                // Large soft fields, torn up only at their edges
                float field = noise(place * 1.7 + seed) * 0.6 + noise(place * 4.1 + seed + 3.0) * 0.28 + coarse * 0.12;
                float other = noise(place * 2.3 + seed + 11.0) * 0.65 + noise(place * 9.0 + seed) * 0.2 + fine * 0.15;
                float open = smoothstep(0.30, 0.62, field + 0.16 * up + 0.08 * smoothstep(0.2, 0.7, place.y / height));
                vec3 rust = mix(vec3(0.075, 0.036, 0.021), vec3(0.19, 0.088, 0.044), smoothstep(0.3, 0.8, coarse * 0.6 + fine * 0.4));
                vec3 pale = vec3(0.155, 0.143, 0.133) * (0.75 + 0.4 * fine + 0.25 * coarse);
                vec3 left = mix(rust, pale, smoothstep(0.38, 0.68, other + 0.12 * up));
                left = mix(coal, left, open * sheet * 0.92);
                color = mix(color, mix(coal, left, ash), charred);
                shine = mix(shine, 0.94, charred);
                metallic *= 1.0 - charred;
                float torn = front + (fine - 0.5) * 0.05;
                float glow = burnt < 1.0 ? smoothstep(0.0, 0.02, torn) * (1.0 - smoothstep(0.02, 0.07, torn)) * smoothstep(0.3, 0.75, fine * 0.5 + coarse * 0.5) : 0.0;
                EMISSION = vec3(1.0, 0.22, 0.03) * glow * 1.1 * (1.0 - smoothstep(0.85, 1.0, burnt));
            }
            ALBEDO = color;
            AO = orm.r;
            ROUGHNESS = shine;
            METALLIC = metallic;
            NORMAL_MAP = texture(normal_map, UV).rgb;
        }
        """;

    private static readonly string m_Code = ShaderPrograms.Change(Code, ("SINK", SinkMeters.ToString(System.Globalization.CultureInfo.InvariantCulture)));

    /// <summary>For <see cref="ShaderPrograms"/>.</summary>
    public static IEnumerable<string> Programs => [m_Code];

    private static readonly StringName m_CountName = "hit_count", m_PlacesName = "hit_at", m_WaysName = "hit_way", m_WheelsName = "wheel_state", m_WornName = "worn", m_BurntName = "burnt";

    public static void Burn(ShaderMaterial material, float burnt) => material.SetShaderParameter(m_BurntName, burnt);

    /// <summary>Above the engine, where smoke and fire come out. Everything is seen from the origin of the model, its front is at -Z.</summary>
    public static Vector3 EngineOf(DecorInfo type)
    {
        float z = type.Extent.Z * -0.33f;
        float top = (type.Solids ?? []).Where(part => MathF.Abs(part.Center[2] - z) < part.Size[2] / 2 && MathF.Abs(part.Center[0]) < 0.3f).Select(part => part.Center[1] + (part.Size[1] / 2)).DefaultIfEmpty(type.Extent.Y / 2).Max();
        return new Vector3(0, MathF.Min(top, 1.15f), z);
    }

    /// <summary>The same surface, ready for damage. Null for what cannot show any.</summary>
    /// <param name="toShape">From the model to the shape with this material.</param>
    /// <param name="number">So that no two vehicles look alike.</param>
    public static ShaderMaterial? Create(Material? original, DecorInfo type, Transform3D toShape, int number)
    {
        if (original is null)
        {
            return null;
        }

        var material = new ShaderMaterial { ResourceName = original.ResourceName, Shader = ShaderPrograms.Get(m_Code) };
        bool isPaint = original.ResourceName == "paint";
        switch (original)
        {
            case StandardMaterial3D { Transparency: BaseMaterial3D.TransparencyEnum.Disabled } plain:
                Use("albedo_map", plain.AlbedoTexture);
                Use("normal_map", plain.NormalEnabled ? plain.NormalTexture : null);
                Use("orm_map", plain.RoughnessTexture ?? plain.MetallicTexture);
                material.SetShaderParameter("tint", plain.AlbedoColor);
                material.SetShaderParameter("rough", plain.Roughness);
                material.SetShaderParameter("metal", plain.Metallic);
                break;
            case StandardMaterial3D:
                material.SetShaderParameter("gone", true);
                break;
            case ShaderMaterial painted when isPaint:
                Use("albedo_map", painted.GetShaderParameter("albedo_picture").As<Texture2D>());
                Use("normal_map", painted.GetShaderParameter("normal_picture").As<Texture2D>());
                Use("orm_map", painted.GetShaderParameter("orm_picture").As<Texture2D>());
                material.SetShaderParameter("before", painted.GetShaderParameter("before"));
                material.SetShaderParameter("after", painted.GetShaderParameter("after"));
                material.SetShaderParameter("repaint", true);
                break;
            default:
                return null;
        }

        material.SetShaderParameter("sheet", isPaint ? 1 : 0);
        material.SetShaderParameter("height", type.Extent.Y);
        material.SetShaderParameter("engine", toShape * EngineOf(type));
        material.SetShaderParameter("seed", number * 7.3f % 50);
        var plates = new Vector4[MostPlates];
        foreach ((PlateInfo plate, int index) in (type.Plates ?? []).Take(MostPlates).Select((plate, index) => (plate, index)))
        {
            Vector3 middle = toShape * new Vector3(plate.Position[0], plate.Position[1], plate.Position[2]);
            plates[index] = new Vector4(middle.X, middle.Y, middle.Z, 0.28f);
        }

        material.SetShaderParameter("plate_at", plates);
        List<WheelInfo> wheels = WheelInfo.Of(type);
        var places = new Vector4[WheelInfo.Most];
        for (int i = 0; i < wheels.Count; i++)
        {
            Vector3 middle = toShape * WorldView.ToGodot(wheels[i].Center);
            places[i] = new Vector4(middle.X, middle.Y, middle.Z, wheels[i].Radius);
        }

        material.SetShaderParameter("wheel_count", wheels.Count);
        material.SetShaderParameter("wheel_at", places);
        return material;

        void Use(string name, Texture2D? picture)
        {
            if (picture is not null)
            {
                material.SetShaderParameter(name, picture);
            }
        }
    }

    /// <param name="hits">Seen from the shape.</param>
    public static void Show(ShaderMaterial material, IReadOnlyList<(Vector3 At, Vector3 Way, float Strength)> hits, byte flatTires, IReadOnlyList<WheelInfo> wheels, float worn)
    {
        material.SetShaderParameter(m_WornName, worn);
        var places = new Vector4[ThingPiece.MaxHits];
        var ways = new Vector4[ThingPiece.MaxHits];
        for (int i = 0; i < Math.Min(hits.Count, places.Length); i++)
        {
            (Vector3 at, Vector3 way, float strength) = hits[i];
            places[i] = new Vector4(at.X, at.Y, at.Z, strength);
            ways[i] = new Vector4(way.X, way.Y, way.Z, 0);
        }

        var states = new Vector4[WheelInfo.Most];
        for (int i = 0; i < wheels.Count; i++)
        {
            states[i] = new Vector4((flatTires & (1 << i)) == 0 ? 0 : 1, wheels[i].Width, 0, 0);
        }

        material.SetShaderParameter(m_PlacesName, places);
        material.SetShaderParameter(m_WaysName, ways);
        material.SetShaderParameter(m_WheelsName, states);
        material.SetShaderParameter(m_CountName, Math.Min(hits.Count, places.Length));
    }

    /// <summary>How a vehicle with flat tires stands, compared to one with air in all of them.</summary>
    public static Transform3D LeanOf(IReadOnlyList<WheelInfo> wheels, byte flatTires)
    {
        if (flatTires == 0 || wheels.Count == 0)
        {
            return Transform3D.Identity;
        }

        // The plane that fits best to how far each wheel has gone down
        float depth = 0, x = 0, z = 0, wide = 0, deep = 0;
        for (int i = 0; i < wheels.Count; i++)
        {
            float down = (flatTires & (1 << i)) == 0 ? 0 : SinkMeters;
            System.Numerics.Vector3 place = wheels[i].Center - new System.Numerics.Vector3(wheels.Average(wheel => wheel.Center.X), 0, wheels.Average(wheel => wheel.Center.Z));
            depth += down / wheels.Count;
            (x, z) = (x + (down * place.X), z + (down * place.Z));
            (wide, deep) = (wide + (place.X * place.X), deep + (place.Z * place.Z));
        }

        Vector3 up = new Vector3(wide > 0 ? x / wide : 0, 1, deep > 0 ? z / deep : 0).Normalized();
        return new Transform3D(new Basis(new Quaternion(Vector3.Up, up)), new Vector3(0, -depth, 0));
    }
}
