using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using Godot;
using Godot.Collections;

namespace SubnetZero.Game;

/// <summary>
/// Real rays on the graphics card, for those whose card can do that. From every point of the picture one ray looks where light comes from:
/// the sky, or a wall that the sun or another wall shines on. Smooth surfaces send a second one for what they mirror. One ray is a lot
/// of noise, so the pictures before and the neighborhood help out. The result is no layer over the picture. All materials ask for it instead
/// of the even light of the shade, see <see cref="Receive"/>, so colors and relief stay as they are.
/// </summary>
public sealed partial class RayLight : CompositorEffect
{
    /// <summary>In work groups of the shader.</summary>
    private const int GroupSize = 8;
    private const int Rounds = 4;

    private const int MostLamps = 128;

    private static readonly StringName m_Own = "ray_light";
    private static readonly StringName m_Forward = "forward_clustered";
    private static readonly StringName m_NormalRoughness = "normal_roughness";
    private static readonly StringName m_Memory = "memory";
    private static readonly StringName[] m_Places = ["place_0", "place_1"];
    private static readonly StringName[] m_Lights = ["light_0", "light_1"];
    private static readonly StringName[] m_Mirrors = ["mirror_0", "mirror_1"];
    private static readonly StringName[] m_LightRounds = ["light_round_0", "light_round_1"];
    private static readonly StringName[] m_MirrorRounds = ["mirror_round_0", "mirror_round_1"];

    private readonly byte[] m_Bytes = new byte[Marshal.SizeOf<Values>()];
    private readonly byte[] m_Round = new byte[16];
    private readonly List<Rid> m_Owned = [];
    private RenderingDevice? m_Device;
    private Rid m_Trace;
    private Rid m_Gather;
    private Rid m_Spread;
    private Rid m_Remember;
    private Rid m_Average;
    private readonly System.Collections.Generic.Dictionary<Rid, Rid> m_Pipelines = [];
    private Rid m_Smooth;
    private Rid m_Sharp;
    private Rid m_Numbers;
    private Rid m_Looks;
    private Rid m_LampList;
    private float m_LampsBefore;
    private Rid m_Sky;
    private Rid m_White;
    private RayScene? m_KnownWorld;
    private int m_KnownLooks;
    private Transform3D? m_Before;
    private Vector4 m_EyeBefore;
    private uint m_Pictures;
    private bool m_Failed;
    private bool m_Rests;

    public RayLight()
    {
        EffectCallbackType = EffectCallbackTypeEnum.PreOpaque;
        AccessResolvedDepth = true;
        NeedsNormalRoughness = true;
        Enabled = false;
        Memory = new RayMemory(this);
    }

    /// <summary>For a second picture of the same world. It has the light, the map and the programs of the first one, and its own memory.</summary>
    public RayLight(RayLight lead) : this() => m_Lead = lead;

    private readonly RayLight? m_Lead;

    /// <summary>Keeps every finished picture, so that mirrors can show what was in it.</summary>
    public RayMemory Memory { get; }

    /// <summary>What the graphics card has to be able to do. Asked once.</summary>
    public static bool IsPossible => m_IsPossible ??= !AutoTest.Switch("--no-rays") && RenderingServer.GetRenderingDevice() is RenderingDevice device
        && device.HasFeature(RenderingDevice.Features.RayQuery) && device.HasFeature(RenderingDevice.Features.RaytracingPipeline) && WorldView.HasEverything;

    private static bool? m_IsPossible;

    public RayScene? Scene { get; set; }

    /// <summary>No ray is sent, but the engine prepares everything as if. While a map is loaded nothing around is what it seems.</summary>
    public bool IsHeld { get; set; } = true;

    /// <summary>Where the sun stands, and its light on a surface that faces it.</summary>
    public Vector3 SunWay { get; set; } = Vector3.Up;
    public Color SunLight { get; set; }

    /// <summary>What comes from everywhere, added to the sky, and how bright the sky shines.</summary>
    public Color EvenLight { get; set; }
    public float SkyLight { get; set; } = 1;

    /// <summary>For the middle of all directions, as a guess of what the last wall gets.</summary>
    public Color MeanLight { get; set; }

    /// <summary>Light in the shade is thrown back far more often than rays follow it. This makes up for it, so that the shade is as bright as without rays.</summary>
    public float Strength { get; set; } = 1;

    /// <summary>What even the darkest place gets.</summary>
    public Color Least { get; set; }

    /// <summary>Lamps whose light is thrown back by walls. What they shine at directly is up to the engine.</summary>
    public List<Lamp> Lamps { get; } = [];

    /// <summary>For the glass of lamps, whose color can change at any time.</summary>
    public Color LampTint { get; set; } = Colors.White;

    /// <summary>How often light is thrown back.</summary>
    public int Bounces { get; set; } = 1;
    public bool HasMirrors { get; set; }

    /// <summary>By how many pixels the engine may simplify a shape.</summary>
    public float Coarseness { get; set; } = 1;

    /// <summary>What the materials read. The effect fills them.</summary>
    public (Rid Light, Rid Mirror) Results { get; set; }

    /// <summary>Whether there is a result of the size that the materials expect.</summary>
    public bool HasResult { get; private set; }

    /// <summary>How many were calculated so far.</summary>
    public uint Pictures => m_Pictures;

    /// <param name="Light">Already with its energy.</param>
    [StructLayout(LayoutKind.Sequential)]
    public readonly record struct Lamp(Vector3 Place, float Range, Vector3 Light, float Fading);

    // ---------- Materials ----------

    /// <summary>Global numbers for the materials: size of the picture, share of the light, share of the mirrors.</summary>
    public static readonly StringName SizeName = "ray_size";
    /// <summary>How bright the shade is without rays.</summary>
    public static readonly StringName EvenName = "ray_even";
    /// <summary>How far rough surfaces, for which there is no ray of their own, mirror the light of the rays instead of the sky. From 0 to 1.</summary>
    public static readonly StringName RoughName = "ray_rough";
    public static readonly StringName LightName = "ray_light";
    public static readonly StringName MirrorName = "ray_mirror";
    /// <summary>The same three for the glass of a scope.</summary>
    public static readonly StringName LensSizeName = "ray_lens_size";
    public static readonly StringName LensLightName = "ray_lens_light";
    public static readonly StringName LensMirrorName = "ray_lens_mirror";

    private const string Declaration = """
        global uniform sampler2D ray_light : filter_linear, repeat_disable;
        global uniform sampler2D ray_mirror : filter_linear, repeat_disable;
        global uniform sampler2D ray_lens_light : filter_linear, repeat_disable;
        global uniform sampler2D ray_lens_mirror : filter_linear, repeat_disable;
        global uniform vec4 ray_lens_size;
        global uniform vec4 ray_size;
        global uniform float ray_even;
        global uniform float ray_rough;

        """;

    private const string Use = """

            // Real rays instead of the even light, on the screen and in the glass of a scope. Other pictures, such as in menus, have none.
            bool ray_in_lens = ray_lens_size.z > 0.0 && abs(VIEWPORT_SIZE.x - ray_lens_size.x) + abs(VIEWPORT_SIZE.y - ray_lens_size.y) < 0.5;
            if (ray_in_lens || (ray_size.z > 0.0 && abs(VIEWPORT_SIZE.x - ray_size.x) + abs(VIEWPORT_SIZE.y - ray_size.y) < 2.5)) {
                vec4 ray_shares = ray_in_lens ? ray_lens_size : ray_size;
                vec4 ray_shine = ray_in_lens ? textureLod(ray_lens_light, SCREEN_UV, 0.0) : textureLod(ray_light, SCREEN_UV, 0.0);
        #ifdef CROWDED
                // Rays go through leaves, so nobody else knows that they take the light away from each other.
                ray_shine.rgb *= mix(1.0, 0.72, CROWDED);
        #endif
        #ifdef WORN
                // Legs above sunny ground would look like the ground itself. Everybody has to stand out as well as without rays.
                float ray_bright = dot(ray_shine.rgb, vec3(0.2126, 0.7152, 0.0722));
                float ray_over = ray_bright / (ray_even * 1.2);
                ray_shine.rgb = mix(vec3(ray_bright), ray_shine.rgb, 0.65) / sqrt(1.0 + ray_over * ray_over);
        #endif
                IRRADIANCE = vec4(ray_shine.rgb, ray_shine.a * ray_shares.z);
                vec4 ray_image = ray_in_lens ? textureLod(ray_lens_mirror, SCREEN_UV, 0.0) : textureLod(ray_mirror, SCREEN_UV, 0.0);
                // The one of water in front of this
                ray_image.a = ray_image.a > 1.5 ? 0.0 : ray_image.a;
                // Inside no sky shines on anything, so worn and smooth places of one floor must not differ in where their shine comes from.
                float ray_whole = mix(ray_image.a, 1.0, ray_rough);
                RADIANCE = vec4(mix(ray_shine.rgb, ray_image.rgb, ray_image.a / max(ray_whole, 0.001)), ray_whole * ray_shares.w);
            }
        }
        """;

    /// <summary>Makes a program for a solid surface take the light of the rays. Without a card for that nothing changes.</summary>
    public static string Receive(string code)
    {
        if (!IsPossible || !code.Contains("shader_type spatial", StringComparison.Ordinal) || code.Contains("unshaded", StringComparison.Ordinal) || code.Contains("ambient_light_disabled", StringComparison.Ordinal)
            || code.Contains("depth_draw_never", StringComparison.Ordinal) || code.Contains("IRRADIANCE", StringComparison.Ordinal))
        {
            return code;
        }

        // Panes and water stand in front of what the rays know.
        if (code.Contains("ALPHA =", StringComparison.Ordinal) && !code.Contains("ALPHA_SCISSOR", StringComparison.Ordinal) && !code.Contains("ALPHA_HASH", StringComparison.Ordinal))
        {
            return code;
        }

        Match start = FragmentStart().Match(code);
        if (!start.Success)
        {
            return code;
        }

        int depth = 1, end = start.Index + start.Length;
        for (; end < code.Length && depth > 0; end++)
        {
            depth += code[end] switch { '{' => 1, '}' => -1, _ => 0 };
        }

        return depth > 0 ? code : code[..start.Index] + Declaration + code[start.Index..(end - 1)] + Use + code[end..];
    }

    [GeneratedRegex(@"void\s+fragment\s*\(\s*\)\s*\{")]
    private static partial Regex FragmentStart();

    // ---------- Preparing ----------

    /// <summary>For each piece of a scene the engine wants to know which program is called when a ray hits it. Nobody calls any here.</summary>
    public long Hit { get; private set; }

    /// <summary>Translates the programs for the graphics card, once.</summary>
    /// <returns>Whether it works here.</returns>
    public bool Prepare()
    {
        if (m_Device is not null || m_Failed)
        {
            return !m_Failed;
        }

        if (!IsPossible || m_Lead?.Prepare() == false)
        {
            m_Failed = true;
            return false;
        }

        if (m_Lead is not null)
        {
            m_Device = m_Lead.m_Device!;
            (m_Trace, m_Gather, m_Spread, m_Remember, m_Smooth, m_Sharp) = (m_Lead.m_Trace, m_Lead.m_Gather, m_Lead.m_Spread, m_Lead.m_Remember, m_Lead.m_Smooth, m_Lead.m_Sharp);
            foreach ((Rid shader, Rid pipeline) in m_Lead.m_Pipelines)
            {
                m_Pipelines[shader] = pipeline;
            }

            m_Numbers = Own(m_Device.UniformBufferCreate((uint)m_Bytes.Length));
            m_LampList = Own(m_Device.StorageBufferCreate(MostLamps * 32));
            return true;
        }

        m_Device = RenderingServer.GetRenderingDevice();
        try
        {
            (m_Trace, m_Gather, m_Spread) = (Translate(TraceCode), Translate(GatherCode), Translate(SpreadCode));
            (m_Remember, m_Average) = (Translate(RememberCode), Translate(AverageCode));
            PrepareHit();
        }
        catch (InvalidOperationException error)
        {
            GD.PushError($"Light of rays does not work here: {error.Message}");
            Release();
            return false;
        }

        using var smooth = new RDSamplerState { MinFilter = RenderingDevice.SamplerFilter.Linear, MagFilter = RenderingDevice.SamplerFilter.Linear, MipFilter = RenderingDevice.SamplerFilter.Linear, MaxLod = 32, RepeatU = RenderingDevice.SamplerRepeatMode.Repeat, RepeatV = RenderingDevice.SamplerRepeatMode.ClampToEdge };
        using var sharp = new RDSamplerState { MinFilter = RenderingDevice.SamplerFilter.Nearest, MagFilter = RenderingDevice.SamplerFilter.Nearest };
        m_Smooth = Own(m_Device.SamplerCreate(smooth));
        m_Sharp = Own(m_Device.SamplerCreate(sharp));
        m_Numbers = Own(m_Device.UniformBufferCreate((uint)m_Bytes.Length));
        m_Looks = Own(m_Device.StorageBufferCreate(256 * 32));
        m_LampList = Own(m_Device.StorageBufferCreate(MostLamps * 32));
        m_White = Own(CreatePicture(1, 1, [255, 255, 255, 255], RenderingDevice.DataFormat.R8G8B8A8Unorm));
        m_Sky = Own(CreatePicture(1, 1, MemoryMarshal.AsBytes<float>([1, 1, 1, 1]).ToArray(), RenderingDevice.DataFormat.R32G32B32A32Sfloat));
        return true;
    }

    private Rid Own(Rid thing)
    {
        m_Owned.Add(thing);
        return thing;
    }

    private Rid Translate(string code)
    {
        using var source = new RDShaderSource { SourceCompute = code };
        using RDShaderSpirV? translated = m_Device!.ShaderCompileSpirVFromSource(source);
        if (translated is null || translated.CompileErrorCompute.Length > 0)
        {
            throw new InvalidOperationException(translated?.CompileErrorCompute ?? "no program");
        }

        Rid shader = Own(m_Device.ShaderCreateFromSpirV(translated));
        m_Pipelines[shader] = m_Device.ComputePipelineCreate(shader);
        return shader;
    }

    private void PrepareHit()
    {
        const string start = "#version 460\n#extension GL_EXT_ray_tracing : require\n", carried = "layout(location = 0) rayPayloadInEXT float carried;\n", end = "void main() {}\n";
        using var source = new RDShaderSource { SourceRaygen = start + end, SourceMiss = start + carried + end, SourceClosestHit = start + carried + end };
        using RDShaderSpirV translated = m_Device!.ShaderCompileSpirVFromSource(source);
        Rid shader = Own(m_Device.ShaderCreateFromSpirV(translated));
        var program = new RDPipelineShader { Shader = shader };
        Rid pipeline = m_Device.RaytracingPipelineCreate([program], [program], [new RDHitGroup { ClosestHitShader = program }], 1);
        Rid table = m_Device.HitSbtCreate(pipeline, 1);
        Hit = m_Device.HitSbtRangeAlloc(table, 1);
        m_Device.HitSbtRangeUpdate(table, Hit, 0, [0]);
    }

    private Rid CreatePicture(int width, int height, byte[] bytes, RenderingDevice.DataFormat kind)
    {
        using var format = new RDTextureFormat { Width = (uint)width, Height = (uint)height, Format = kind, UsageBits = RenderingDevice.TextureUsageBits.SamplingBit | RenderingDevice.TextureUsageBits.CanUpdateBit };
        using var view = new RDTextureView();
        return m_Device!.TextureCreate(format, view, [bytes]);
    }

    /// <summary>What the materials read, for a picture of this size.</summary>
    public Rid CreateResult(Vector2I size)
    {
        using var format = new RDTextureFormat { Width = (uint)size.X, Height = (uint)size.Y, Format = RenderingDevice.DataFormat.R16G16B16A16Sfloat, UsageBits = RenderingDevice.TextureUsageBits.SamplingBit | RenderingDevice.TextureUsageBits.StorageBit | RenderingDevice.TextureUsageBits.CanCopyToBit };
        using var view = new RDTextureView();
        Rid result = m_Device!.TextureCreate(format, view);
        m_Device.TextureClear(result, new Color(0, 0, 0, 0), 0, 1, 0, 1);
        return result;
    }

    /// <summary>The sky in all directions, as the engine bakes it.</summary>
    public void SetSky(Image picture)
    {
        picture.Convert(Image.Format.Rgbaf);
        m_Owned.Remove(m_Sky);
        m_Device!.FreeRid(m_Sky);
        m_Sky = Own(CreatePicture(picture.GetWidth(), picture.GetHeight(), picture.GetData(), RenderingDevice.DataFormat.R32G32B32A32Sfloat));
    }

    /// <summary>Everything on the graphics card. Nothing may use the effect any more.</summary>
    public void Release()
    {
        Enabled = false;
        Memory.Enabled = false;
        LeaveScene();
        if (m_Device is not null)
        {
            // The sets and pipelines disappear together with what they are made of.
            foreach (Rid thing in m_Owned)
            {
                m_Device.FreeRid(thing);
            }
        }

        m_Owned.Clear();
        m_Sets.Clear();
        m_Pipelines.Clear();
        m_Device = null;
        m_Failed = true;
    }

    /// <summary>Gives the memory for the pictures and the map back. The next picture is the last one that calls the effect.</summary>
    public void Rest()
    {
        Memory.Enabled = false;
        m_Rests = true;
        Results = default;
        m_KnownWorld = null;
        LeaveScene();
        Restart();
    }

    private void LeaveScene()
    {
        if (m_Lead is null)
        {
            Scene?.Release();
        }

        Scene = null;
    }

    private void FollowLead(RayLight lead)
    {
        (Scene, m_Looks, m_Sky) = (lead.Scene, lead.m_Looks, lead.m_Sky);
        (SunWay, SunLight, EvenLight, SkyLight, MeanLight, Strength, Least) = (lead.SunWay, lead.SunLight, lead.EvenLight, lead.SkyLight, lead.MeanLight, lead.Strength, lead.Least);
        (LampTint, Bounces, HasMirrors, Coarseness) = (lead.LampTint, lead.Bounces, lead.HasMirrors, lead.Coarseness);
        Lamps.Clear();
        Lamps.AddRange(lead.Lamps);
    }

    /// <summary>Forgets the pictures before.</summary>
    public void Restart()
    {
        m_Before = null;
        HasResult = false;
    }

    // ---------- Each picture ----------

    public override void _RenderCallback(int effectCallbackType, RenderData renderData)
    {
        // Given back at once. When a view such as the glass of a scope disappears, the last one who holds its pictures frees them, and the
        // garbage collector would do that on a thread that must not touch the graphics card.
        using RenderSceneBuffers? held = renderData.GetRenderSceneBuffers();
        if (m_Rests)
        {
            m_Rests = false;
            Enabled = false;
            (held as RenderSceneBuffersRD)?.ClearContext(m_Own);
            return;
        }

        if (m_Lead is not null)
        {
            FollowLead(m_Lead);
        }

        if (m_Failed || m_Device is null || IsHeld || Scene is not { IsReady: true } world || !Results.Light.IsValid || held is not RenderSceneBuffersRD buffers || renderData.GetRenderSceneData() is not RenderSceneData scene)
        {
            return;
        }

        Vector2I size = buffers.GetInternalSize();
        if (size.X == 0 || size.Y == 0 || !buffers.HasTexture(m_Forward, m_NormalRoughness))
        {
            return;
        }

        Transform3D now = scene.GetCamTransform();
        Projection lens = scene.GetCamProjection();
        // The projection already has the reversed depth and the flipped height of the graphics card.
        var eye = new Vector4(1 / lens.X.X, 1 / Mathf.Abs(lens.Y.Y), lens.Z.Z, lens.W.Z);
        if (!now.IsFinite() || !eye.IsFinite() || !SunWay.IsFinite())
        {
            return;
        }

        world.Update();
        if (!world.IsBuilt)
        {
            return;
        }

        if (m_Lead is null)
        {
            PrepareLooks(world);
        }

        CreateTextures(buffers, size);
        Transform3D before = (m_Before ?? now).AffineInverse();
        int lamps = Mathf.Min(Lamps.Count, MostLamps);
        float shining = 0;
        if (lamps > 0)
        {
            ReadOnlySpan<Lamp> list = CollectionsMarshal.AsSpan(Lamps)[..lamps];
            foreach (Lamp lamp in list)
            {
                shining += lamp.Light.X + lamp.Light.Y + lamp.Light.Z;
            }

            ReadOnlySpan<byte> bytes = MemoryMarshal.AsBytes(list);
            m_Device.BufferUpdate(m_LampList, 0, (uint)bytes.Length, bytes);
        }

        // Old light must not stay when lamps blink.
        bool blinks = Mathf.Abs(shining - m_LampsBefore) > 0.01f * shining;
        m_LampsBefore = shining;
        bool knows = m_Before is not null;
        Transform3D last = m_Before ?? now;
        float moved = last.Origin.DistanceTo(now.Origin) + last.Basis.Z.AngleTo(now.Basis.Z);
        var values = new Values
        {
            WorldX = Row(now, 0), WorldY = Row(now, 1), WorldZ = Row(now, 2),
            BeforeX = Row(before, 0), BeforeY = Row(before, 1), BeforeZ = Row(before, 2),
            Eye = eye,
            EyeBefore = knows ? m_EyeBefore : eye,
            Sun = new Vector4(SunWay.X, SunWay.Y, SunWay.Z, m_Pictures % 4096),
            SunLight = new Vector4(SunLight.R, SunLight.G, SunLight.B, Bounces),
            Even = new Vector4(EvenLight.R, EvenLight.G, EvenLight.B, SkyLight),
            Mean = new Vector4(MeanLight.R, MeanLight.G, MeanLight.B, HasMirrors ? 1 : 0),
            // How many pictures are mixed. What is mirrored moves in another way than the surface.
            Least = new Vector4(Least.R, Least.G, Least.B, world.HasWater && HasMirrors ? 1 : 0),
            Shine = new Vector4(LampTint.R, LampTint.G, LampTint.B, lamps),
            Mix = new Vector4(knows ? blinks ? 8 : 28 : 1, knows ? moved > 0.0005f ? 7 : 28 : 1, Memory.HasPicture ? 1 : 0, Coarseness),
        };
        MemoryMarshal.Write(m_Bytes, in values);
        m_Device.BufferUpdate(m_Numbers, 0, (uint)m_Bytes.Length, m_Bytes);
        (m_Before, m_EyeBefore) = (now, eye);

        int which = (int)(m_Pictures++ % 2), other = 1 - which;
        Rid Of(StringName name) => buffers.GetTexture(m_Own, name);
        Rid depth = buffers.GetDepthTexture(false), facing = buffers.GetTexture(m_Forward, m_NormalRoughness);
        Run(which, m_Trace, size, null, World(0, world.World), Buffer(1, world.Faces), Buffer(2, m_Looks), Picture(3, depth), Picture(4, facing), Picture(5, m_Sky, m_Smooth), Picture(6, Of(m_Memory), m_Smooth),
            Numbers(7), Target(8, Of(m_LightRounds[0])), Target(9, Of(m_MirrorRounds[0])), Target(10, Of(m_Places[which])), Buffer(11, m_LampList));
        Run(2 + which, m_Gather, size, null, Picture(0, Of(m_LightRounds[0])), Picture(1, Of(m_MirrorRounds[0])), Picture(2, Of(m_Places[which])), Picture(3, Of(m_Places[other])), Picture(4, Of(m_Lights[other])), Picture(5, Of(m_Mirrors[other])),
            Numbers(7), Target(8, Of(m_Lights[which])), Target(9, Of(m_Mirrors[which])));
        for (int i = 0; i < Rounds; i++)
        {
            bool isLast = i == Rounds - 1;
            BitConverter.TryWriteBytes(m_Round, 1 << i);
            BitConverter.TryWriteBytes(m_Round.AsSpan(4), isLast ? 1 : 0);
            BitConverter.TryWriteBytes(m_Round.AsSpan(8), isLast ? Strength : 1);
            Run(4 + (i * 2) + which, m_Spread, size, m_Round, Picture(0, i == 0 ? Of(m_Lights[which]) : Of(m_LightRounds[(i + 1) % 2])), Picture(1, i == 0 ? Of(m_Mirrors[which]) : Of(m_MirrorRounds[(i + 1) % 2])), Picture(2, Of(m_Places[which])), Picture(3, facing),
                Numbers(7), Target(8, isLast ? Results.Light : Of(m_LightRounds[i % 2])), Target(9, isLast ? Results.Mirror : Of(m_MirrorRounds[i % 2])));
        }

        HasResult = true;
    }

    /// <summary>For <see cref="RayMemory"/>.</summary>
    internal void Remember(RenderSceneBuffersRD buffers)
    {
        if (m_Failed || m_Device is null || !buffers.HasTexture(m_Own, m_Memory))
        {
            return;
        }

        Run(4 + (Rounds * 2), m_Remember, buffers.GetInternalSize(), null, Picture(0, buffers.GetColorTexture(false)), Picture(1, buffers.GetDepthTexture(false)), Numbers(7), Target(8, buffers.GetTexture(m_Own, m_Memory)));
        Memory.HasPicture = true;
    }

    private void CreateTextures(RenderSceneBuffersRD buffers, Vector2I size)
    {
        if (buffers.HasTexture(m_Own, m_Memory))
        {
            return;
        }

        const RenderingDevice.TextureUsageBits usage = RenderingDevice.TextureUsageBits.SamplingBit | RenderingDevice.TextureUsageBits.StorageBit | RenderingDevice.TextureUsageBits.CanCopyToBit;
        foreach (StringName name in (StringName[])[m_Memory, .. m_Places, .. m_Lights, .. m_Mirrors, .. m_LightRounds, .. m_MirrorRounds])
        {
            buffers.CreateTexture(m_Own, name, RenderingDevice.DataFormat.R16G16B16A16Sfloat, (uint)usage, RenderingDevice.TextureSamples.Samples1, size, 1, 1, true, false);
            // Whatever was there before is still in it, and that can be anything.
            m_Device!.TextureClear(buffers.GetTexture(m_Own, name), new Color(0, 0, 0, 0), 0, 1, 0, 1);
        }

        m_Before = null;
        Memory.HasPicture = false;
    }

    /// <summary>One color for each material: the picture seen from so far away that only one pixel is left.</summary>
    private void PrepareLooks(RayScene world)
    {
        if (m_KnownWorld != world)
        {
            (m_KnownWorld, m_KnownLooks) = (world, 0);
        }

        for (int i = m_KnownLooks; i < world.Looks.Count; i++)
        {
            (Color tint, Texture2D? picture, Color glow, float thin, bool isLamp) = world.Looks[i];
            Rid known = picture is null ? default : RenderingServer.TextureGetRdTexture(picture.GetRid(), true);
            Color color = tint.SrgbToLinear(), shine = glow.SrgbToLinear();
            var numbers = new byte[48];
            MemoryMarshal.Write(numbers, new Vector4(color.R, color.G, color.B, i));
            MemoryMarshal.Write(numbers.AsSpan(16), new Vector4(shine.R, shine.G, shine.B, thin));
            MemoryMarshal.Write(numbers.AsSpan(32), new Vector4(isLamp ? 2 : 1, 0, 0, 0));
            Run(-1, m_Average, new Vector2I(1, 1), numbers, Picture(0, known.IsValid ? known : m_White, m_Smooth), Buffer(1, m_Looks));
        }

        m_KnownLooks = world.Looks.Count;
    }

    private static Vector4 Row(Transform3D space, int row) => new(space.Basis.X[row], space.Basis.Y[row], space.Basis.Z[row], space.Origin[row]);

    /// <summary>One thing that a program reads or writes. A structure, because they are listed anew for every picture.</summary>
    private readonly record struct Slot(RenderingDevice.UniformType Kind, int Binding, Rid Thing, Rid Sampler = default);

    /// <summary>The engine wants objects for that and throws a set away together with the pictures in it. So each is kept as long as it fits.</summary>
    private readonly System.Collections.Generic.Dictionary<int, (Rid Set, Slot[] Slots)> m_Sets = [];

    /// <param name="step">Another one for every set of things that comes back in later pictures.</param>
    private void Run(int step, Rid shader, Vector2I size, byte[]? numbers, params ReadOnlySpan<Slot> slots)
    {
        if (!m_Sets.TryGetValue(step, out (Rid Set, Slot[] Slots) known) || !slots.SequenceEqual(known.Slots) || !m_Device!.UniformSetIsValid(known.Set))
        {
            if (known.Set.IsValid && m_Device!.UniformSetIsValid(known.Set))
            {
                m_Device.FreeRid(known.Set);
            }

            var uniforms = new Array<RDUniform>();
            foreach (Slot slot in slots)
            {
                var uniform = new RDUniform { UniformType = slot.Kind, Binding = slot.Binding };
                if (slot.Sampler.IsValid)
                {
                    uniform.AddId(slot.Sampler);
                }

                uniform.AddId(slot.Thing);
                uniforms.Add(uniform);
            }

            m_Sets[step] = known = (m_Device!.UniformSetCreate(uniforms, shader, 0), slots.ToArray());
        }

        long list = m_Device!.ComputeListBegin();
        m_Device.ComputeListBindComputePipeline(list, m_Pipelines[shader]);
        m_Device.ComputeListBindUniformSet(list, known.Set, 0);
        if (numbers is not null)
        {
            m_Device.ComputeListSetPushConstant(list, numbers, (uint)numbers.Length);
        }

        m_Device.ComputeListDispatch(list, (uint)((size.X + GroupSize - 1) / GroupSize), (uint)((size.Y + GroupSize - 1) / GroupSize), 1);
        m_Device.ComputeListEnd();
    }

    private static Slot World(int binding, Rid world) => new(RenderingDevice.UniformType.AccelerationStructure, binding, world);
    private static Slot Buffer(int binding, Rid buffer) => new(RenderingDevice.UniformType.StorageBuffer, binding, buffer);
    private static Slot Target(int binding, Rid picture) => new(RenderingDevice.UniformType.Image, binding, picture);
    private Slot Picture(int binding, Rid picture, Rid? sampler = null) => new(RenderingDevice.UniformType.SamplerWithTexture, binding, picture, sampler ?? m_Sharp);
    private Slot Numbers(int binding) => new(RenderingDevice.UniformType.UniformBuffer, binding, m_Numbers);

    [StructLayout(LayoutKind.Sequential)]
    private struct Values
    {
        public Vector4 WorldX, WorldY, WorldZ, BeforeX, BeforeY, BeforeZ, Eye, EyeBefore, Sun, SunLight, Even, Mean, Mix, Shine, Least;
    }

    // ---------- Programs ----------

    private const string Common = """
        #version 460
        #extension GL_EXT_ray_query : enable
        layout(local_size_x = 8, local_size_y = 8) in;
        layout(set = 0, binding = 7, std140) uniform Values {
            vec4 world_x;     // from the view into the world
            vec4 world_y;
            vec4 world_z;
            vec4 before_x;    // from the world into the view of the picture before
            vec4 before_y;
            vec4 before_z;
            vec4 eye;         // half of the view at 1 m, two numbers of the projection for the depth
            vec4 eye_before;
            vec4 sun;         // the way to it, number of the picture
            vec4 sun_light;   // and how often light is thrown back
            vec4 even;        // light from everywhere, and the strength of the sky
            vec4 mean;        // the guess for the last wall, and whether there are mirrors
            vec4 mixing;      // how many pictures are mixed for light and mirrors, whether there is a picture before, how coarse shapes are
            vec4 shine;       // color of the glass of lamps, number of lamps
            vec4 least;       // what even the darkest place gets, and whether there is water
        } values;

        vec3 look_at(vec2 uv) {
            return vec3((uv * 2.0 - 1.0) * vec2(1.0, -1.0) * values.eye.xy, -1.0);
        }
        vec3 to_world(vec3 way) {
            return vec3(dot(values.world_x.xyz, way), dot(values.world_y.xyz, way), dot(values.world_z.xyz, way));
        }
        vec3 eye_place() {
            return vec3(values.world_x.w, values.world_y.w, values.world_z.w);
        }
        // Where something was in the picture before, and how far away
        vec3 seen_before(vec3 place) {
            vec4 at = vec4(place, 1.0);
            vec3 view = vec3(dot(values.before_x, at), dot(values.before_y, at), dot(values.before_z, at));
            if (view.z > -0.01) {
                return vec3(-1.0);
            }
            return vec3(view.xy / -view.z / values.eye_before.xy * vec2(0.5, -0.5) + 0.5, -view.z);
        }
        float brightness(vec3 color) {
            return dot(color, vec3(0.2126, 0.7152, 0.0722));
        }

        """;

    private const string TraceCode = Common + """
        layout(set = 0, binding = 0) uniform accelerationStructureEXT world;
        layout(set = 0, binding = 1, std430) restrict readonly buffer Faces { uvec2 faces[]; };
        struct Look { vec4 color; vec4 glow; };
        layout(set = 0, binding = 2, std430) restrict readonly buffer Looks { Look looks[]; };
        layout(set = 0, binding = 3) uniform sampler2D depth_picture;
        layout(set = 0, binding = 4) uniform sampler2D facing_picture;
        layout(set = 0, binding = 5) uniform sampler2D sky_picture;
        layout(set = 0, binding = 6) uniform sampler2D memory_picture;
        layout(rgba16f, set = 0, binding = 8) uniform restrict writeonly image2D light_result;
        layout(rgba16f, set = 0, binding = 9) uniform restrict writeonly image2D mirror_result;
        layout(rgba16f, set = 0, binding = 10) uniform restrict writeonly image2D place_result;

        struct Lamp { vec4 place; vec4 light; };   // and how far it reaches, how it fades
        layout(set = 0, binding = 11, std430) restrict readonly buffer Lamps { Lamp lamps[]; };

        const float FAR = 300.0;
        const float BRIGHTEST = 6.0;
        const float ROUGHEST_MIRROR = 0.5;
        // See RayScene
        const uint SOLID = 1u;
        const uint WATER = 2u;
        // Everything is solid for a ray, so a single step always finds the end. A loop around it could keep the graphics card forever.

        // A ray from nowhere or without a direction is not allowed, and may never come back.
        bool is_sound(vec3 from, vec3 way) {
            float size = dot(way, way);
            return size > 0.5 && size < 2.0 && all(lessThan(abs(from), vec3(100000.0)));
        }

        uint state;
        float random() {
            state = state * 747796405u + 2891336453u;
            uint word = ((state >> ((state >> 28u) + 4u)) ^ state) * 277803737u;
            return float((word >> 22u) ^ word) / 4294967296.0;
        }
        vec3 anywhere() {
            float height = random() * 2.0 - 1.0;
            float turn = random() * 6.2831853;
            return vec3(sqrt(max(0.0, 1.0 - height * height)) * vec2(cos(turn), sin(turn)), height);
        }
        // More of them upright, as light counts more from there
        vec3 around(vec3 normal) {
            vec3 way = normal + anywhere() * 0.999;
            return normalize(way);
        }

        vec3 sky_at(vec3 way) {
            vec2 uv = vec2(atan(-way.x, -way.z) / 6.2831853, acos(clamp(way.y, -1.0, 1.0)) / 3.14159265);
            return min(textureLod(sky_picture, uv, 0.0).rgb, vec3(BRIGHTEST));
        }

        vec3 facing_of(uint face) {
            vec2 folded = vec2(face & 0xFFFFu, face >> 16u) / 65535.0 * 2.0 - 1.0;
            vec3 normal = vec3(folded, 1.0 - abs(folded.x) - abs(folded.y));
            if (normal.z < 0.0) {
                normal.xy = (1.0 - abs(normal.yx)) * vec2(normal.x >= 0.0 ? 1.0 : -1.0, normal.y >= 0.0 ? 1.0 : -1.0);
            }
            return normalize(normal);
        }

        struct Found { bool any; float distance; vec3 normal; vec3 color; vec3 glow; float thin; bool is_lamp; };

        Found send(vec3 from, vec3 way) {
            Found found;
            found.any = false;
            found.distance = FAR;
            found.normal = -way;
            found.color = vec3(0.0);
            found.glow = vec3(0.0);
            found.thin = 0.0;
            found.is_lamp = false;
            if (!is_sound(from, way)) {
                return found;
            }
            rayQueryEXT ray;
            rayQueryInitializeEXT(ray, world, gl_RayFlagsOpaqueEXT | gl_RayFlagsCullBackFacingTrianglesEXT, SOLID, from, 0.0, way, FAR);
            rayQueryProceedEXT(ray);
            found.any = rayQueryGetIntersectionTypeEXT(ray, true) == gl_RayQueryCommittedIntersectionTriangleEXT;
            if (found.any) {
                found.distance = rayQueryGetIntersectionTEXT(ray, true);
                uvec2 face = faces[min(rayQueryGetIntersectionInstanceCustomIndexEXT(ray, true) + rayQueryGetIntersectionPrimitiveIndexEXT(ray, true), faces.length() - 1)];
                vec3 normal = normalize(mat3(rayQueryGetIntersectionObjectToWorldEXT(ray, true)) * facing_of(face.x));
                found.normal = dot(normal, way) > 0.0 ? -normal : normal;
                Look look = looks[face.y >> 24u];
                found.color = min(look.color.rgb * vec3(face.y & 0xFFu, (face.y >> 8u) & 0xFFu, (face.y >> 16u) & 0xFFu) / 255.0, vec3(0.85));
                found.glow = look.color.a > 1.5 ? look.glow.rgb * values.shine.rgb : look.glow.rgb;
                found.is_lamp = look.color.a > 1.5;
                found.thin = look.glow.a;
            }
            return found;
        }

        bool reaches_sun(vec3 from) {
            vec3 way = normalize(values.sun.xyz + anywhere() * 0.012);
            if (!is_sound(from, way)) {
                return false;
            }
            rayQueryEXT ray;
            rayQueryInitializeEXT(ray, world, gl_RayFlagsOpaqueEXT | gl_RayFlagsTerminateOnFirstHitEXT | gl_RayFlagsCullBackFacingTrianglesEXT, SOLID, from, 0.0, way, FAR);
            rayQueryProceedEXT(ray);
            return rayQueryGetIntersectionTypeEXT(ray, true) == gl_RayQueryCommittedIntersectionNoneEXT;
        }

        // One of the lamps, the brighter it is here the more often, and only if nothing stands in front of it
        vec3 from_lamps(vec3 at, vec3 normal) {
            int count = clamp(int(values.shine.w), 0, 128);
            float sum = 0.0;
            float chosen_share = 0.0;
            vec3 chosen_light = vec3(0.0);
            vec3 chosen_way = vec3(0.0);
            for (int i = 0; i < count; i++) {
                vec3 way = lamps[i].place.xyz - at;
                float distance = length(way);
                float upright = dot(way, normal) / max(distance, 0.0001);
                float reach = distance / lamps[i].place.w;
                if (upright <= 0.0 || reach >= 1.0) {
                    continue;
                }
                // The same as in the engine
                float left = 1.0 - reach * reach * reach * reach;
                vec3 light = lamps[i].light.rgb * upright * left * left * pow(max(distance, 0.1), -lamps[i].light.w);
                float share = brightness(light);
                sum += share;
                if (random() * sum < share) {
                    chosen_share = share;
                    chosen_light = light;
                    chosen_way = way;
                }
            }
            if (chosen_share <= 0.0) {
                return vec3(0.0);
            }
            // Its own body stands around it.
            float distance = length(chosen_way);
            if (!is_sound(at, chosen_way / distance)) {
                return vec3(0.0);
            }
            rayQueryEXT ray;
            rayQueryInitializeEXT(ray, world, gl_RayFlagsOpaqueEXT | gl_RayFlagsTerminateOnFirstHitEXT | gl_RayFlagsCullBackFacingTrianglesEXT, SOLID, at, 0.0, chosen_way / distance, max(distance - 0.35, 0.001));
            rayQueryProceedEXT(ray);
            return rayQueryGetIntersectionTypeEXT(ray, true) == gl_RayQueryCommittedIntersectionNoneEXT ? chosen_light * sum / chosen_share : vec3(0.0);
        }

        vec3 from_outside(vec3 way) {
            return values.even.rgb + sky_at(way) * values.even.w;
        }

        // What shines along a ray, from the sky or from walls that have light themselves
        vec3 light_along(vec3 from, vec3 way, Found found, bool is_image) {
            vec3 sum = vec3(0.0);
            vec3 left = vec3(1.0);
            int bounces = clamp(int(values.sun_light.w), 1, 2);
            for (int i = 0; i < bounces; i++) {
                if (!found.any) {
                    return sum + left * from_outside(way);
                }
                vec3 at = from + way * found.distance + found.normal * (0.004 + found.distance * 0.0004);
                // The light of a lamp is known already, its glass must not add to it.
                sum += left * (found.is_lamp && !(is_image && i == 0) ? vec3(0.0) : found.glow);
                left *= found.color;
                float faces_sun = dot(found.normal, values.sun.xyz);
                // The sun shines through cloth.
                float share = faces_sun > 0.0 ? 1.0 - found.thin : found.thin;
                if (share > 0.0 && values.sun_light.g > 0.0 && reaches_sun(faces_sun > 0.0 ? at : at - found.normal * (0.03 + found.distance * 0.0008))) {
                    sum += left * values.sun_light.rgb * abs(faces_sun) * share;
                }
                sum += left * from_lamps(at, found.normal);
                if (i == bounces - 1) {
                    return sum + left * values.mean.rgb;
                }
                from = at;
                way = around(found.normal);
                found = send(from, way);
            }
            return sum;
        }

        // How far it is to the surface of water, or nothing below zero
        float water_along(vec3 from, vec3 way, float most, out vec3 normal) {
            normal = vec3(0.0, 1.0, 0.0);
            // The far end of a ray must not be in front of its start.
            if (!(most > 0.05) || !is_sound(from, way)) {
                return -1.0;
            }
            rayQueryEXT ray;
            rayQueryInitializeEXT(ray, world, gl_RayFlagsOpaqueEXT, WATER, from, 0.05, way, most);
            rayQueryProceedEXT(ray);
            if (rayQueryGetIntersectionTypeEXT(ray, true) != gl_RayQueryCommittedIntersectionTriangleEXT) {
                return -1.0;
            }
            normal = facing_of(faces[min(rayQueryGetIntersectionInstanceCustomIndexEXT(ray, true) + rayQueryGetIntersectionPrimitiveIndexEXT(ray, true), faces.length() - 1)].x);
            if (abs(normal.y) > 0.9 && way.y >= 0.0) {
                // From below it is no mirror.
                return -1.0;
            }
            normal = dot(normal, way) > 0.0 ? -normal : normal;
            return rayQueryGetIntersectionTEXT(ray, true);
        }

        // Rays go through leaves. Trees that are in the picture anyway are found there, up to the wall that the ray has hit.
        bool find_in_picture(vec3 from, vec3 way, float most, out vec3 color) {
            color = vec3(0.0);
            float before = 0.0;
            float far = 0.25;
            float jump = random() * 0.12 + 1.12;
            for (int i = 0; i < 40 && before < most; i++) {
                vec3 seen = seen_before(from + way * min(far, most));
                if (seen.z <= 0.0 || any(lessThan(seen.xy, vec2(0.0))) || any(greaterThan(seen.xy, vec2(1.0)))) {
                    return false;
                }
                float there = textureLod(memory_picture, seen.xy, 0.0).a;
                float behind = seen.z - there;
                if (there > 0.0 && behind > 0.02 && behind < (far - before) * 1.5 + 0.3) {
                    float low = before;
                    float high = min(far, most);
                    for (int j = 0; j < 5; j++) {
                        float middle = (low + high) * 0.5;
                        seen = seen_before(from + way * middle);
                        there = textureLod(memory_picture, seen.xy, 0.0).a;
                        if (there > 0.0 && seen.z > there) {
                            high = middle;
                        } else {
                            low = middle;
                        }
                    }
                    seen = seen_before(from + way * high);
                    vec4 memory = textureLod(memory_picture, seen.xy, 0.0);
                    if (abs(memory.a - seen.z) < 0.03 * seen.z + 0.15) {
                        color = memory.rgb;
                        return true;
                    }
                }
                before = far;
                far = far * jump + 0.1;
            }
            return false;
        }

        // What is mirrored on that way
        vec3 image_along(vec3 start, vec3 way, bool is_water) {
            Found found = send(start, way);
            vec3 image;
            if (found.any) {
                // Whatever was in the picture before is there in all its details.
                vec3 before = seen_before(start + way * found.distance);
                if (values.mixing.z > 0.5 && before.z > 0.0 && all(greaterThan(before.xy, vec2(0.0))) && all(lessThan(before.xy, vec2(1.0)))) {
                    vec4 memory = textureLod(memory_picture, before.xy, 0.0);
                    if (abs(memory.a - before.z) < 0.04 * before.z + 0.03) {
                        return memory.rgb;
                    }
                }
            }
            if (is_water && values.mixing.z > 0.5 && find_in_picture(start, way, found.distance, image)) {
                return image;
            }
            return found.any ? light_along(start, way, found, true) : sky_at(way) * values.even.w;
        }

        void main() {
            ivec2 pixel = ivec2(gl_GlobalInvocationID.xy);
            ivec2 size = textureSize(depth_picture, 0);
            if (any(greaterThanEqual(pixel, size))) {
                return;
            }
            float depth = texelFetch(depth_picture, pixel, 0).r;
            state = uint(pixel.x) * 1973u + uint(pixel.y) * 9277u + uint(values.sun.w) * 26699u + 1u;
            random();
            vec3 look = look_at((vec2(pixel) + 0.5) / vec2(size));
            vec3 eye_way = normalize(to_world(look));
            float distance = depth <= 0.0 ? 0.0 : values.eye.w / max(depth + values.eye.z, 0.000001);

            // Water is not in the picture of the depth, because one sees through it. Its mirror takes the place of the one of its ground.
            float water = -1.0;
            vec3 water_normal;
            if (values.least.w > 0.5) {
                water = water_along(eye_place(), eye_way, depth <= 0.0 ? 2000.0 : distance * length(look), water_normal);
            }
            if (water > 0.0) {
                vec3 from = eye_place() + eye_way * water + water_normal * (0.01 + water * 0.0005);
                vec3 way = reflect(eye_way, water_normal);
                // Below zero: this is water.
                imageStore(mirror_result, pixel, vec4(min(image_along(from, way, true), vec3(BRIGHTEST * 2.0)), -1.0));
            }
            if (depth <= 0.0) {
                imageStore(light_result, pixel, vec4(0.0));
                imageStore(place_result, pixel, water > 0.0 ? vec4(water_normal, water / length(look)) : vec4(0.0));
                if (water <= 0.0) {
                    imageStore(mirror_result, pixel, vec4(0.0));
                }
                return;
            }
            vec3 place = eye_place() + to_world(look * distance);
            vec4 facing = texelFetch(facing_picture, pixel, 0);
            vec3 normal = normalize(to_world(facing.xyz * 2.0 - 1.0));
            float rough = facing.w > 0.5 ? 1.0 - facing.w : facing.w;
            rough /= 127.0 / 255.0;
            // The engine draws shapes with fewer corners once nobody can tell the difference, up to a few pixels. Rays know only the full
            // shape, so they start above both.
            float pixel_wide = 2.0 * values.eye.y / float(size.y) * distance * values.mixing.w;
            vec3 start = place + normal * (0.005 + pixel_wide * 1.6) - eye_way * pixel_wide * 0.4;

            vec3 way = around(normal);
            Found found = send(start, way);
            vec3 light = min(light_along(start, way, found, false), vec3(BRIGHTEST));
            imageStore(light_result, pixel, vec4(light, found.distance));
            if (water > 0.0) {
                imageStore(place_result, pixel, vec4(water_normal, water / length(look)));
                return;
            }
            imageStore(place_result, pixel, vec4(normal, distance));

            vec4 mirror = vec4(0.0);
            if (values.mean.w > 0.5 && rough < ROUGHEST_MIRROR) {
                vec3 bump = normalize(normal + anywhere() * rough * rough * 0.7);
                way = reflect(eye_way, bump);
                if (dot(way, normal) < 0.01) {
                    way = normalize(way + normal * (0.02 - dot(way, normal)));
                }
                vec3 image = image_along(start, way, false);
                mirror = vec4(min(image, vec3(BRIGHTEST * 2.0)), 1.0);
            }
            imageStore(mirror_result, pixel, mirror);
        }
        """;

    private const string GatherCode = Common + """
        layout(set = 0, binding = 0) uniform sampler2D light_picture;
        layout(set = 0, binding = 1) uniform sampler2D mirror_picture;
        layout(set = 0, binding = 2) uniform sampler2D place_picture;
        layout(set = 0, binding = 3) uniform sampler2D place_before;
        layout(set = 0, binding = 4) uniform sampler2D light_before;
        layout(set = 0, binding = 5) uniform sampler2D mirror_before;
        layout(rgba16f, set = 0, binding = 8) uniform restrict writeonly image2D light_result;
        layout(rgba16f, set = 0, binding = 9) uniform restrict writeonly image2D mirror_result;

        void main() {
            ivec2 pixel = ivec2(gl_GlobalInvocationID.xy);
            ivec2 size = textureSize(light_picture, 0);
            if (any(greaterThanEqual(pixel, size))) {
                return;
            }
            vec4 here = texelFetch(place_picture, pixel, 0);
            vec4 light = texelFetch(light_picture, pixel, 0);
            vec4 mirror = texelFetch(mirror_picture, pixel, 0);
            if (here.w <= 0.0) {
                imageStore(light_result, pixel, vec4(0.0));
                imageStore(mirror_result, pixel, vec4(0.0));
                return;
            }
            vec3 place = eye_place() + to_world(look_at((vec2(pixel) + 0.5) / vec2(size)) * here.w);
            vec3 before = seen_before(place);
            vec4 light_sum = vec4(0.0);
            vec4 mirror_sum = vec4(0.0);
            float known = 0.0;
            float mirrors = 0.0;
            if (before.z > 0.0 && values.mixing.x > 1.5) {
                vec2 at = before.xy * vec2(size) - 0.5;
                ivec2 corner = ivec2(floor(at));
                vec2 part = at - vec2(corner);
                for (int i = 0; i < 4; i++) {
                    ivec2 step_to = ivec2(i & 1, i >> 1);
                    ivec2 there = corner + step_to;
                    if (any(lessThan(there, ivec2(0))) || any(greaterThanEqual(there, size))) {
                        continue;
                    }
                    vec4 was = texelFetch(place_before, there, 0);
                    if (!(abs(was.w - before.z) < 0.03 * before.z + 0.01 && dot(was.xyz, here.xyz) > 0.75)) {
                        continue;
                    }
                    float weight = mix(1.0 - part.x, part.x, float(step_to.x)) * mix(1.0 - part.y, part.y, float(step_to.y)) + 0.0001;
                    light_sum += texelFetch(light_before, there, 0) * weight;
                    known += weight;
                    vec4 image = texelFetch(mirror_before, there, 0);
                    if (image.a * mirror.a > 0.0) {
                        mirror_sum += vec4(image.rgb, abs(image.a)) * weight;
                        mirrors += weight;
                    }
                }
            }
            float count = 1.0;
            if (known > 0.01) {
                light_sum /= known;
                count = min(light_sum.a + 1.0, values.mixing.x);
            }
            imageStore(light_result, pixel, vec4(mix(light_sum.rgb, light.rgb, 1.0 / count), count));
            count = 1.0;
            if (mirrors > 0.01) {
                mirror_sum /= mirrors;
                count = min(mirror_sum.a + 1.0, values.mixing.y);
            }
            imageStore(mirror_result, pixel, mirror.a == 0.0 ? vec4(0.0) : vec4(mix(mirror_sum.rgb, mirror.rgb, 1.0 / count), count * sign(mirror.a)));
        }
        """;

    private const string SpreadCode = Common + """
        layout(set = 0, binding = 0) uniform sampler2D light_picture;
        layout(set = 0, binding = 1) uniform sampler2D mirror_picture;
        layout(set = 0, binding = 2) uniform sampler2D place_picture;
        layout(set = 0, binding = 3) uniform sampler2D facing_picture;
        layout(rgba16f, set = 0, binding = 8) uniform restrict writeonly image2D light_result;
        layout(rgba16f, set = 0, binding = 9) uniform restrict writeonly image2D mirror_result;
        layout(push_constant, std430) uniform Round { int wide; int is_last; float strength; int unused; } round_of;

        // What materials find instead of a share where the mirror belongs to water in front of them
        const float WATER = 2.0;

        float roughness(ivec2 pixel) {
            float rough = texelFetch(facing_picture, pixel, 0).w;
            return (rough > 0.5 ? 1.0 - rough : rough) / (127.0 / 255.0);
        }

        void main() {
            ivec2 pixel = ivec2(gl_GlobalInvocationID.xy);
            ivec2 size = textureSize(light_picture, 0);
            if (any(greaterThanEqual(pixel, size))) {
                return;
            }
            vec4 here = texelFetch(place_picture, pixel, 0);
            if (here.w <= 0.0) {
                imageStore(light_result, pixel, vec4(0.0));
                imageStore(mirror_result, pixel, vec4(0.0));
                return;
            }
            vec4 light = texelFetch(light_picture, pixel, 0);
            vec4 mirror = texelFetch(mirror_picture, pixel, 0);
            // Water has waves, but those are up to its material.
            bool is_water = mirror.a < 0.0;
            float rough = is_water ? 0.0 : roughness(pixel);
            vec3 place = look_at((vec2(pixel) + 0.5) / vec2(size)) * here.w;
            vec3 facing = vec3(dot(vec3(values.world_x.x, values.world_y.x, values.world_z.x), here.xyz), dot(vec3(values.world_x.y, values.world_y.y, values.world_z.y), here.xyz), dot(vec3(values.world_x.z, values.world_y.z, values.world_z.z), here.xyz));
            // Only a few pictures yet: take more from the neighbors.
            float doubt = 1.2 / sqrt(max(light.a, 1.0)) + 0.12;
            float bright = brightness(light.rgb);
            vec3 sum = light.rgb;
            float weights = 1.0;
            vec3 image = mirror.rgb;
            float images = 1.0;
            // How far a rough mirror blurs, in pixels
            float blur = rough * rough * 60.0 + 0.6 / max(abs(mirror.a), 1.0);
            for (int y = -1; y <= 1; y++) {
                for (int x = -1; x <= 1; x++) {
                    ivec2 there = pixel + ivec2(x, y) * round_of.wide;
                    if ((x == 0 && y == 0) || any(lessThan(there, ivec2(0))) || any(greaterThanEqual(there, size))) {
                        continue;
                    }
                    vec4 other = texelFetch(place_picture, there, 0);
                    if (other.w <= 0.0) {
                        continue;
                    }
                    vec3 other_place = look_at((vec2(there) + 0.5) / vec2(size)) * other.w;
                    float aside = abs(dot(other_place - place, facing));
                    float fits = pow(max(dot(other.xyz, here.xyz), 0.0), 24.0) * exp(-aside / (0.004 * here.w + 0.006)) * (x == 0 || y == 0 ? 0.6 : 0.36);
                    vec4 other_light = texelFetch(light_picture, there, 0);
                    float other_bright = brightness(other_light.rgb);
                    float weight = fits * exp(-abs(other_bright - bright) / (doubt * (max(bright, other_bright) + 0.02)));
                    sum += other_light.rgb * weight;
                    weights += weight;
                    if (mirror.a != 0.0) {
                        vec4 other_image = texelFetch(mirror_picture, there, 0);
                        if (other_image.a * mirror.a > 0.0) {
                            float far = length(vec2(x, y)) * float(round_of.wide);
                            float weight_of = fits * exp(-far * far / (2.0 * blur * blur + 0.001));
                            image += other_image.rgb * weight_of;
                            images += weight_of;
                        }
                    }
                }
            }
            bool is_last = round_of.is_last > 0;
            vec3 result = sum / weights * round_of.strength;
            if (is_last) {
                // Bright light stays as it is, and what is darker comes softly to a rest there.
                result = sqrt(result * result + values.least.rgb * values.least.rgb);
            }
            imageStore(light_result, pixel, vec4(result, is_last ? 1.0 : light.a));
            imageStore(mirror_result, pixel, vec4(image / images, mirror.a == 0.0 || !is_last ? mirror.a : is_water ? WATER : 1.0 - smoothstep(0.35, 0.5, rough)));
        }
        """;

    private const string RememberCode = Common + """
        layout(set = 0, binding = 0) uniform sampler2D color_picture;
        layout(set = 0, binding = 1) uniform sampler2D depth_picture;
        layout(rgba16f, set = 0, binding = 8) uniform restrict writeonly image2D result;

        void main() {
            ivec2 pixel = ivec2(gl_GlobalInvocationID.xy);
            if (any(greaterThanEqual(pixel, textureSize(color_picture, 0)))) {
                return;
            }
            float depth = texelFetch(depth_picture, pixel, 0).r;
            float distance = depth <= 0.0 ? 0.0 : values.eye.w / max(depth + values.eye.z, 0.000001);
            imageStore(result, pixel, vec4(min(texelFetch(color_picture, pixel, 0).rgb, vec3(16.0)), distance));
        }
        """;

    private const string AverageCode = """
        #version 460
        layout(local_size_x = 1, local_size_y = 1) in;
        layout(set = 0, binding = 0) uniform sampler2D picture;
        struct Look { vec4 color; vec4 glow; };
        layout(set = 0, binding = 1, std430) restrict buffer Looks { Look looks[]; };
        layout(push_constant, std430) uniform Values { vec4 color; vec4 glow; vec4 kind; } values;

        void main() {
            // Not every picture has all of the smaller ones down to a single pixel.
            vec3 sum = vec3(0.0);
            for (int i = 0; i < 16; i++) {
                sum += textureLod(picture, (vec2(i & 3, i >> 2) + 0.5) / 4.0, 20.0).rgb;
            }
            looks[int(values.color.w)] = Look(vec4(values.color.rgb * sum / 16.0, values.kind.x), values.glow);
        }
        """;
}

/// <summary>Second half of <see cref="RayLight"/>, at the end of a picture.</summary>
public sealed partial class RayMemory : CompositorEffect
{
    private readonly RayLight? m_Light;

    public RayMemory()
    {
        EffectCallbackType = EffectCallbackTypeEnum.PostTransparent;
        AccessResolvedColor = true;
        AccessResolvedDepth = true;
        Enabled = false;
    }

    public RayMemory(RayLight light) : this() => m_Light = light;

    public bool HasPicture { get; set; }

    public override void _RenderCallback(int effectCallbackType, RenderData renderData)
    {
        using RenderSceneBuffers? held = renderData.GetRenderSceneBuffers();
        if (held is RenderSceneBuffersRD buffers)
        {
            m_Light?.Remember(buffers);
        }
    }
}
