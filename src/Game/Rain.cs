using System;
using System.Linq;
using System.Runtime.InteropServices;
using Godot;
using SubnetZero.Core;

namespace SubnetZero.Game;

/// <summary>What all shaders know of the rain: how strong it is, where it reaches the ground, and where it flashes.</summary>
public static class Rain
{
    /// <summary>
    /// Goes to the start of a shader. "rain" is how heavy it rains in x (0 is dry) and how wet the ground gets in y. "under_sky" is 1 where
    /// the rain falls and 0 below a roof. "rings" are the slopes of the small rings that drops make on flat water, 0 without rain.
    /// </summary>
    public const string Code = """
        global uniform vec4 rain;
        global uniform vec4 rain_area;
        global uniform sampler2D rain_cover : filter_linear, repeat_disable;

        float rain_height(vec2 spot) {
            vec2 uv = (spot - rain_area.xy) * rain_area.zw;
            return any(lessThan(uv, vec2(0.0))) || any(greaterThan(uv, vec2(1.0))) ? -50.0 : textureLod(rain_cover, uv, 0.0).r;
        }

        // Height of the ground around a place and how close walls are, 0 to 1. For what age does to a map, see WorldSurface.
        vec2 rain_ground(vec2 spot) {
            vec2 uv = (spot - rain_area.xy) * rain_area.zw;
            return any(lessThan(uv, vec2(0.0))) || any(greaterThan(uv, vec2(1.0))) ? vec2(-50.0, 0.0) : textureLod(rain_cover, uv, 0.0).gb;
        }

        float under_sky(vec3 spot) {
            return smoothstep(-0.5, -0.2, spot.y - rain_height(spot.xz));
        }

        uvec3 rain_mix(uvec3 v) {
            v = v * 1664525u + 1013904223u;
            v.x += v.y * v.z;
            v.y += v.z * v.x;
            v.z += v.x * v.y;
            v ^= v >> 16u;
            v.x += v.y * v.z;
            v.y += v.z * v.x;
            v.z += v.x * v.y;
            return v;
        }

        vec3 rain_random(ivec3 cell) {
            return vec3(rain_mix(uvec3(cell)) >> 8u) / 16777216.0;
        }

        // One drop after the other in every cell, each at another place
        vec3 one_ring(vec2 spot, float rate, int layer) {
            ivec2 cell = ivec2(floor(spot));
            float moment = TIME * rate + rain_random(ivec3(cell, layer)).x;
            vec3 chance = rain_random(ivec3(cell, layer + 8 * int(floor(moment))));
            float age = fract(moment);
            // It ends before it reaches the next cell.
            vec2 way = spot - vec2(cell) - 0.5 - (chance.xy - 0.5) * 0.36;
            float far = length(way);
            float gap = (far - age * 0.31) * 34.0;
            float wave = sin(gap) * smoothstep(5.5, 1.0, abs(gap)) * (1.0 - age) * (1.0 - age) * smoothstep(0.0, 0.05, age);
            return vec3(way / max(far, 0.01), 1.0) * wave * step(chance.z, rain.x);
        }

        // The slope of the water and how high it stands
        vec3 rings(vec2 spot) {
            const mat2 turn = mat2(vec2(0.8, 0.6), vec2(-0.6, 0.8));
            return one_ring(spot * 2.3, 1.7, 1) + one_ring(turn * spot * 3.1 + 0.37, 2.1, 2) + one_ring(turn * turn * spot * 4.3 + 0.71, 2.6, 3);
        }

        // Closed clouds are almost equally bright everywhere, so a mirror of them would hide the rings. In truth they are much brighter
        // high up, and the side of a wave that leans away from the eye shows more of that.
        float ring_light(vec3 lean, vec3 spot, vec3 eye) {
            vec2 away = normalize(spot.xz - eye.xz + vec2(0.0001));
            return 1.0 + clamp(dot(lean.xy, away) * 1.3 + lean.z * 2.6, -0.5, 0.9);
        }

        """;

    /// <summary>Leaves out a part of the rain to measure what it costs, as in "--rain-without drops,sky". Only for measuring.</summary>
    public static bool Without(string part) => Left.Contains(part);

    /// <summary>See <see cref="Without"/>.</summary>
    public static string[] Left { get; set; } = ReadWithout();

    private static string[] ReadWithout()
    {
        string[] arguments = OS.GetCmdlineUserArgs();
        int index = Array.IndexOf(arguments, "--rain-without");
        return index >= 0 && index + 1 < arguments.Length ? arguments[index + 1].Split(',') : [];
    }

    private static readonly StringName m_Rain = "rain";
    private static readonly StringName m_Area = "rain_area";
    private static readonly StringName m_Cover = "rain_cover";
    private static readonly StringName m_Storm = "storm";

    /// <summary>The graphics card only borrows it.</summary>
    private static ImageTexture? m_Picture;

    /// <summary>For one map. Can take a moment, so it belongs behind the loading screen.</summary>
    public static void SetCover(RainCover cover)
    {
        // Red: the topmost surface, green: the ground around, blue: how close walls are
        var halves = new Half[cover.Heights.Length * 4];
        (float Ground, float Near)[] around = cover.Surroundings();
        for (int i = 0; i < around.Length; i++)
        {
            (halves[i * 4], halves[(i * 4) + 1], halves[(i * 4) + 2]) = ((Half)cover.Heights[i], (Half)around[i].Ground, (Half)around[i].Near);
        }

        using Image image = Image.CreateFromData(cover.Width, cover.Depth, false, Image.Format.Rgbah, MemoryMarshal.AsBytes(halves.AsSpan()).ToArray());
        ImageTexture old = m_Picture!;
        m_Picture = ImageTexture.CreateFromImage(image);
        RenderingServer.GlobalShaderParameterSet(m_Cover, m_Picture);
        RenderingServer.GlobalShaderParameterSet(m_Area, new Vector4(cover.Min.X, cover.Min.Y, 1 / (cover.Width * cover.Cell), 1 / (cover.Depth * cover.Cell)));
        old?.Dispose();
    }

    /// <summary>The last two numbers take the ground and the water out of it, see <see cref="Without"/>.</summary>
    /// <param name="snows">Snow makes nothing wet and no rings on the water.</param>
    public static void Set(Weather weather, bool snows)
    {
        (float heavy, float wet) = (snows ? Weather.Dry : weather) switch { Weather.Rain => (0.75f, 0.78f), Weather.Storm => (1, 0.94f), _ => (0f, 0f) };
        RenderingServer.GlobalShaderParameterSet(m_Rain, new Vector4(heavy, wet, Without("ground") ? 1 : 0, Without("water") ? 1 : 0));
    }

    /// <summary>Lightning behind the clouds, for the sky.</summary>
    /// <param name="light">Its brightness right now.</param>
    public static void Flash(Lightning flash, float light) => RenderingServer.GlobalShaderParameterSet(m_Storm, new Vector4(MathF.Sin(flash.Yaw), -MathF.Cos(flash.Yaw), light, flash.Shape + (flash.Meters < BoltReach ? 1 : 0)));

    /// <summary>Of those farther away one only sees the clouds glow.</summary>
    private const float BoltReach = 2600;
}
