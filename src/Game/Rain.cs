using System;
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
        vec2 one_ring(vec2 spot, float rate, int layer) {
            ivec2 cell = ivec2(floor(spot));
            float moment = TIME * rate + rain_random(ivec3(cell, layer)).x;
            vec3 chance = rain_random(ivec3(cell, layer + 8 * int(floor(moment))));
            float age = fract(moment);
            // It ends before it reaches the next cell.
            vec2 way = spot - vec2(cell) - 0.5 - (chance.xy - 0.5) * 0.36;
            float far = length(way);
            float gap = (far - age * 0.31) * 34.0;
            float wave = sin(gap) * smoothstep(5.5, 1.0, abs(gap)) * (1.0 - age) * (1.0 - age) * smoothstep(0.0, 0.05, age);
            return way / max(far, 0.01) * wave * step(chance.z, rain.x);
        }

        vec2 rings(vec2 spot) {
            const mat2 turn = mat2(vec2(0.8, 0.6), vec2(-0.6, 0.8));
            return one_ring(spot * 2.3, 1.7, 1) + one_ring(turn * spot * 3.1 + 0.37, 2.1, 2) + one_ring(turn * turn * spot * 4.3 + 0.71, 2.6, 3);
        }

        // For everything without puddles: darker where it soaks in, and with a shine.
        void soak(vec3 spot, vec3 out_side, float soaks, inout vec3 color, inout float rough) {
            if (rain.x > 0.0) {
                float wet_share = under_sky(spot + out_side * 0.3) * (0.55 + 0.45 * smoothstep(-0.2, 0.7, out_side.y));
                color *= 1.0 - 0.42 * soaks * wet_share;
                rough = mix(rough, rough * 0.55, wet_share);
            }
        }

        """;

    private static readonly StringName m_Rain = "rain";
    private static readonly StringName m_Area = "rain_area";
    private static readonly StringName m_Cover = "rain_cover";
    private static readonly StringName m_Storm = "storm";

    /// <summary>The graphics card only borrows it.</summary>
    private static ImageTexture? m_Picture;

    /// <summary>For one map. Can take a moment, so it belongs behind the loading screen.</summary>
    public static void SetCover(RainCover cover)
    {
        var halves = new Half[cover.Heights.Length];
        for (int i = 0; i < halves.Length; i++)
        {
            halves[i] = (Half)cover.Heights[i];
        }

        using Image image = Image.CreateFromData(cover.Width, cover.Depth, false, Image.Format.Rh, MemoryMarshal.AsBytes(halves.AsSpan()).ToArray());
        ImageTexture old = m_Picture!;
        m_Picture = ImageTexture.CreateFromImage(image);
        RenderingServer.GlobalShaderParameterSet(m_Cover, m_Picture);
        RenderingServer.GlobalShaderParameterSet(m_Area, new Vector4(cover.Min.X, cover.Min.Y, 1 / (cover.Width * cover.Cell), 1 / (cover.Depth * cover.Cell)));
        old?.Dispose();
    }

    public static void Set(Weather weather) => RenderingServer.GlobalShaderParameterSet(m_Rain, weather switch
    {
        Weather.Rain => new Vector4(0.65f, 0.72f, 0, 0),
        Weather.Storm => new Vector4(1, 0.88f, 0, 0),
        _ => Vector4.Zero,
    });

    /// <summary>Lightning behind the clouds, for the sky.</summary>
    /// <param name="light">Its brightness right now.</param>
    public static void Flash(Lightning flash, float light) => RenderingServer.GlobalShaderParameterSet(m_Storm, new Vector4(MathF.Sin(flash.Yaw), -MathF.Cos(flash.Yaw), light, flash.Shape + (flash.Meters < BoltReach ? 1 : 0)));

    /// <summary>Of those farther away one only sees the clouds glow.</summary>
    private const float BoltReach = 2600;
}
