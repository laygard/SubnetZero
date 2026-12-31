using System;
using System.Runtime.InteropServices;
using Godot;
using Godot.Collections;

namespace SubnetZero.Game;

/// <summary>
/// What a real camera does: things right in front of the eye get blurry while aiming, and everything smears a little while
/// the view turns fast. Both only take something away from the picture of whoever wants that, never the other way round:
/// the background stays sharp while aiming, and the own weapon stays sharp while turning.
/// It runs before FSR 2, so it only has to work on the small picture, and FSR 2 smooths its noise.
/// </summary>
public sealed partial class LensBlur : CompositorEffect
{
    /// <summary>In work groups of the shader.</summary>
    private const int GroupSize = 8;

    /// <summary>In one picture. More than that is a jump to another place, not a movement.</summary>
    private const float LongestStep = 1.5f;
    private const float WidestTurn = 0.7f;

    /// <summary>In radians and meters. Less cannot be seen.</summary>
    private const float SmallestTurn = 0.002f;
    private const float SmallestStep = 0.02f;

    /// <summary>To measure what it costs while the camera stands still.</summary>
    private static readonly bool m_Always = AutoTest.Switch("--lens-always");

    private static readonly StringName m_Buffers = "render_buffers";
    private static readonly StringName m_Velocity = "velocity";
    private static readonly StringName m_Own = "lens_blur";
    private static readonly StringName m_Copy = "copy";

    private readonly byte[] m_Bytes = new byte[Marshal.SizeOf<Values>()];
    private RenderingDevice? m_Device;
    private Rid m_Shader;
    private Rid m_Pipeline;
    private Rid m_Sampler;
    private Rid m_Nothing;
    private Rid m_BlurSet;
    private Rid m_CopySet;
    private (Rid Color, Rid Depth, Rid Velocity, Rid Copy) m_SetsFor;
    private (Rid Color, Rid Copy) m_Checked;
    private bool m_IsWritable;
    private bool m_HasReported;
    private Transform3D? m_Before;
    private uint m_Pictures;
    private bool m_Failed;

    public LensBlur()
    {
        EffectCallbackType = EffectCallbackTypeEnum.PostTransparent;
        AccessResolvedColor = true;
        AccessResolvedDepth = true;
        Enabled = false;
    }

    /// <summary>0 to 1, how strongly things in front of the sights are blurred.</summary>
    public float Aim { get; set; }

    /// <summary>From the eye to the sights in meters. What is closer gets blurry.</summary>
    public float SightDistance { get; set; } = 0.16f;

    /// <summary>For how long the picture is exposed, in seconds. 0 is no blur of movements.</summary>
    public float Shutter { get; set; }

    /// <summary>The longest smear as a share of the height of the picture.</summary>
    public float LongestSmear { get; set; }

    /// <summary>Of the last picture, in seconds.</summary>
    public float Delta { get; set; } = 1f / 60;

    public override void _RenderCallback(int effectCallbackType, RenderData renderData)
    {
        if (m_Failed || renderData.GetRenderSceneBuffers() is not RenderSceneBuffersRD buffers || renderData.GetRenderSceneData() is not RenderSceneData scene)
        {
            return;
        }

        Transform3D now = scene.GetCamTransform();
        Transform3D before = m_Before ?? now;
        m_Before = now;
        float share = ShareOf(before, now);
        Vector2I size = buffers.GetInternalSize();
        if ((share <= 0 && Aim <= 0.01f) || size.X == 0 || size.Y == 0 || !Prepare())
        {
            return;
        }

        if (!buffers.HasTexture(m_Own, m_Copy))
        {
            const RenderingDevice.TextureUsageBits usage = RenderingDevice.TextureUsageBits.SamplingBit | RenderingDevice.TextureUsageBits.StorageBit;
            buffers.CreateTexture(m_Own, m_Copy, RenderingDevice.DataFormat.R16G16B16A16Sfloat, (uint)usage, RenderingDevice.TextureSamples.Samples1, size, 1, 1, true, false);
        }

        // With FSR 2 the engine knows how everything moves. Otherwise only the movement of the camera counts.
        bool knowsMovement = buffers.HasTexture(m_Buffers, m_Velocity);
        (Rid Color, Rid Depth, Rid Velocity, Rid Copy) pictures = (buffers.GetColorTexture(), buffers.GetDepthTexture(), knowsMovement ? buffers.GetVelocityTexture() : m_Nothing, buffers.GetTexture(m_Own, m_Copy));
        if (!IsWritable(pictures.Color, pictures.Copy, size))
        {
            return;
        }

        CreateSets(pictures);

        Projection eye = scene.GetCamProjection();
        // From the view of this picture to the one before.
        Transform3D way = before.AffineInverse() * now;
        var values = new Values
        {
            RowX = new Vector4(way.Basis.X.X, way.Basis.Y.X, way.Basis.Z.X, way.Origin.X),
            RowY = new Vector4(way.Basis.X.Y, way.Basis.Y.Y, way.Basis.Z.Y, way.Origin.Y),
            RowZ = new Vector4(way.Basis.X.Z, way.Basis.Y.Z, way.Basis.Z.Z, way.Origin.Z),
            // The projection already has the reversed depth and the flipped height of the graphics card.
            Eye = new Vector4(1 / eye.X.X, 1 / Mathf.Abs(eye.Y.Y), eye.Z.Z, eye.W.Z),
            Strength = new Vector4(share, LongestSmear, Aim, SightDistance),
            Picture = new Vector4(m_Pictures++ % 32, knowsMovement ? 1 : 0, 0, m_Always ? 1 : 0),
        };
        long list = m_Device!.ComputeListBegin();
        Dispatch(list, m_BlurSet, values, size);
        m_Device.ComputeListAddBarrier(list);
        values.Picture.Z = 1;
        Dispatch(list, m_CopySet, values, size);
        m_Device.ComputeListEnd();
    }

    /// <summary>Everything on the graphics card. Nothing may use the effect any more.</summary>
    public void Release()
    {
        Enabled = false;
        if (m_Device is null)
        {
            return;
        }

        // The sets and the pipeline disappear together with what they are made of.
        foreach (Rid thing in (Rid[])[m_Shader, m_Sampler, m_Nothing])
        {
            if (thing.IsValid)
            {
                m_Device.FreeRid(thing);
            }
        }

        m_Device = null;
        m_Failed = true;
    }

    /// <summary>Forgets where the camera was, for example because it was switched off for a while.</summary>
    public void Restart() => m_Before = null;

    /// <summary>How much of the way since the last picture the exposure takes.</summary>
    private float ShareOf(Transform3D before, Transform3D now)
    {
        if (m_Always)
        {
            return Shutter > 0 ? 1 : 0;
        }

        float step = before.Origin.DistanceTo(now.Origin), turn = before.Basis.Z.AngleTo(now.Basis.Z);
        return Shutter <= 0 || step > LongestStep || turn > WidestTurn || (step < SmallestStep && turn < SmallestTurn) ? 0 : Mathf.Min(1, Shutter / Mathf.Max(Delta, 0.001f));
    }

    private void Dispatch(long list, Rid set, Values values, Vector2I size)
    {
        MemoryMarshal.Write(m_Bytes, in values);
        m_Device!.ComputeListBindComputePipeline(list, m_Pipeline);
        m_Device.ComputeListBindUniformSet(list, set, 0);
        m_Device.ComputeListSetPushConstant(list, m_Bytes, (uint)m_Bytes.Length);
        m_Device.ComputeListDispatch(list, (uint)((size.X + GroupSize - 1) / GroupSize), (uint)((size.Y + GroupSize - 1) / GroupSize), 1);
    }

    /// <summary>Translates the program for the graphics card, once.</summary>
    /// <returns>Whether it works here.</returns>
    public bool Prepare()
    {
        if (m_Device is not null || m_Failed)
        {
            return !m_Failed;
        }

        m_Device = RenderingServer.GetRenderingDevice();
        if (m_Device is null)
        {
            // Without a picture, as on a server for tests
            m_Failed = true;
            return false;
        }

        using var source = new RDShaderSource { SourceCompute = Code };
        using RDShaderSpirV? code = m_Device.ShaderCompileSpirVFromSource(source);
        if (code is null || code.CompileErrorCompute.Length > 0)
        {
            GD.PushError($"The blur of the lens does not work here: {code?.CompileErrorCompute}");
            m_Device = null;
            m_Failed = true;
            return false;
        }

        m_Shader = m_Device.ShaderCreateFromSpirV(code);
        m_Pipeline = m_Device.ComputePipelineCreate(m_Shader);
        using var smooth = new RDSamplerState { MinFilter = RenderingDevice.SamplerFilter.Linear, MagFilter = RenderingDevice.SamplerFilter.Linear };
        m_Sampler = m_Device.SamplerCreate(smooth);
        // Something has to be there, even if nobody reads it.
        using var format = new RDTextureFormat { Width = 1, Height = 1, Format = RenderingDevice.DataFormat.R16G16Sfloat, UsageBits = RenderingDevice.TextureUsageBits.SamplingBit };
        using var view = new RDTextureView();
        m_Nothing = m_Device.TextureCreate(format, view);
        return true;
    }

    /// <summary>Now and then the engine has a picture that nobody may write to, mostly while a map changes. Then this one stays sharp.</summary>
    private bool IsWritable(Rid color, Rid copy, Vector2I size)
    {
        if (m_Checked == (color, copy))
        {
            return m_IsWritable;
        }

        m_Checked = (color, copy);
        m_IsWritable = true;
        foreach ((string name, Rid picture) in new[] { ("color", color), ("copy", copy) })
        {
            using RDTextureFormat? format = m_Device!.TextureIsValid(picture) ? m_Device.TextureGetFormat(picture) : null;
            if (format is null || !format.UsageBits.HasFlag(RenderingDevice.TextureUsageBits.StorageBit))
            {
                m_IsWritable = false;
                if (!m_HasReported)
                {
                    m_HasReported = true;
                    GD.Print($"No blur for a picture of {size.X} x {size.Y}: {name} is {(format is null ? "missing" : $"{format.Width} x {format.Height}, {format.Format}, {format.UsageBits}")}");
                }
            }
        }

        return m_IsWritable;
    }

    /// <summary>The engine makes new pictures if the size changes, and removes sets of old ones by itself.</summary>
    private void CreateSets((Rid Color, Rid Depth, Rid Velocity, Rid Copy) pictures)
    {
        if (m_SetsFor == pictures && m_Device!.UniformSetIsValid(m_BlurSet) && m_Device.UniformSetIsValid(m_CopySet))
        {
            return;
        }

        foreach (Rid old in (Rid[])[m_BlurSet, m_CopySet])
        {
            if (old.IsValid && m_Device!.UniformSetIsValid(old))
            {
                m_Device.FreeRid(old);
            }
        }

        m_SetsFor = pictures;
        m_BlurSet = CreateSet(pictures.Color, pictures.Depth, pictures.Velocity, pictures.Copy);
        m_CopySet = CreateSet(pictures.Copy, pictures.Depth, pictures.Velocity, pictures.Color);
    }

    private Rid CreateSet(Rid from, Rid depth, Rid velocity, Rid to)
    {
        var uniforms = new Array<RDUniform>();
        foreach (Rid picture in (Rid[])[from, depth, velocity])
        {
            var uniform = new RDUniform { UniformType = RenderingDevice.UniformType.SamplerWithTexture, Binding = uniforms.Count };
            uniform.AddId(m_Sampler);
            uniform.AddId(picture);
            uniforms.Add(uniform);
        }

        var result = new RDUniform { UniformType = RenderingDevice.UniformType.Image, Binding = uniforms.Count };
        result.AddId(to);
        uniforms.Add(result);
        return m_Device!.UniformSetCreate(uniforms, m_Shader, 0);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Values
    {
        public Vector4 RowX, RowY, RowZ, Eye, Strength, Picture;
    }

    private const string Code = """
        #version 450
        layout(local_size_x = 8, local_size_y = 8) in;
        layout(set = 0, binding = 0) uniform sampler2D color_picture;
        layout(set = 0, binding = 1) uniform sampler2D depth_picture;
        layout(set = 0, binding = 2) uniform sampler2D velocity_picture;
        layout(rgba16f, set = 0, binding = 3) uniform restrict writeonly image2D result;
        layout(push_constant, std430) uniform Values {
            vec4 row_x;
            vec4 row_y;
            vec4 row_z;
            vec4 eye;       // half of the view at 1 m, two numbers of the projection for the depth
            vec4 strength;  // share of the movement, longest smear, aim, distance of the sights
            vec4 picture;   // number of the picture, whether the velocity is known, whether to copy only, whether everything moves (to measure)
        } values;

        // Nothing but the own hands and weapon is ever this close.
        const float OWN = 0.55;
        // Its barrel is longer. It must not smear into the background.
        const float OWN_LONGEST = 1.0;
        const float AIM_RADIUS = 0.013;
        const int AIM_SAMPLES = 24;
        const int SMEAR_SAMPLES = 10;

        float away(vec2 uv) {
            float depth = textureLod(depth_picture, uv, 0.0).r;
            return values.eye.w / max(depth + values.eye.z, 0.000001);
        }

        // 0 is sharp. The sights and everything behind them stay so, and what is close to the crosshair too.
        float blur_at(vec2 uv, float distance, float aspect) {
            if (distance > OWN) {
                return 0.0;
            }
            float sights = values.strength.w;
            float close = 1.0 - smoothstep(sights * 0.55, sights * 0.98, distance);
            float aside = smoothstep(0.16, 0.5, length((uv - 0.5) * vec2(aspect, 1.0))) * 0.6;
            return max(close, aside) * values.strength.z;
        }

        float noise(vec2 place) {
            return fract(52.9829189 * fract(dot(place + 5.588238 * values.picture.x, vec2(0.06711056, 0.00583715))));
        }

        vec2 movement(vec2 uv, float distance) {
            if (values.picture.y > 0.5) {
                vec2 known = textureLod(velocity_picture, uv, 0.0).xy;
                if (known.x > -0.99 || known.y > -0.99) {
                    return known;
                }
            }
            vec3 place = vec3((uv * 2.0 - 1.0) * vec2(1.0, -1.0) * values.eye.xy, -1.0) * distance;
            vec4 at = vec4(place, 1.0);
            vec3 before = vec3(dot(values.row_x, at), dot(values.row_y, at), dot(values.row_z, at));
            if (before.z > -0.01) {
                return vec2(0.0);
            }
            return before.xy / -before.z / values.eye.xy * vec2(0.5, -0.5) + 0.5 - uv;
        }

        void main() {
            ivec2 pixel = ivec2(gl_GlobalInvocationID.xy);
            ivec2 size = textureSize(color_picture, 0);
            if (any(greaterThanEqual(pixel, size))) {
                return;
            }
            vec4 color = texelFetch(color_picture, pixel, 0);
            if (values.picture.z > 0.5) {
                imageStore(result, pixel, color);
                return;
            }

            vec2 uv = (vec2(pixel) + 0.5) / vec2(size);
            float aspect = float(size.x) / float(size.y);
            float distance = away(uv);
            float random = noise(vec2(pixel));

            if (values.strength.x > 0.0 && distance > OWN_LONGEST) {
                vec2 way = movement(uv, distance) * values.strength.x;
                if (values.picture.w > 0.5) {
                    way = vec2(0.03 / aspect, 0.0);
                }
                float far = length(way * vec2(aspect, 1.0));
                way *= min(1.0, values.strength.y / max(far, 0.00001));
                if (far * float(size.y) > 1.0) {
                    vec3 sum = color.rgb;
                    float count = 1.0;
                    for (int i = 0; i < SMEAR_SAMPLES; i++) {
                        vec2 there = uv + way * ((float(i) + random) / float(SMEAR_SAMPLES) - 0.5);
                        if (any(lessThan(there, vec2(0.0))) || any(greaterThan(there, vec2(1.0))) || away(there) < OWN_LONGEST) {
                            continue;
                        }
                        // Very bright points would otherwise leave dots.
                        sum += min(textureLod(color_picture, there, 0.0).rgb, vec3(8.0));
                        count += 1.0;
                    }
                    color.rgb = sum / count;
                }
            }

            if (values.strength.z > 0.01) {
                float own = blur_at(uv, distance, aspect);
                vec3 sum = vec3(0.0);
                float count = 0.0;
                for (int i = 0; i < AIM_SAMPLES; i++) {
                    float radius = sqrt((float(i) + 0.5) / float(AIM_SAMPLES));
                    float angle = (float(i) + random) * 2.39996323;
                    vec2 there = uv + vec2(cos(angle) / aspect, sin(angle)) * radius * AIM_RADIUS;
                    float blur = blur_at(there, away(there), aspect);
                    // Only what is blurry reaches over to here, and only as far as it is blurry.
                    float weight = smoothstep(max(radius - 0.25, 0.0), radius + 0.05, blur);
                    sum += min(textureLod(color_picture, there, 0.0).rgb, vec3(8.0)) * weight;
                    count += weight;
                }
                if (count > 0.0) {
                    // How much of the neighborhood is covered by it. Inside of the weapon all of it is.
                    float cover = count / float(AIM_SAMPLES) / max(own > 0.0 ? own * own : 1.0, 0.08);
                    color.rgb = mix(color.rgb, sum / count, clamp(cover, 0.0, 1.0));
                }
            }

            imageStore(result, pixel, color);
        }
        """;
}
