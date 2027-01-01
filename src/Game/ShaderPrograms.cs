using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;

namespace SubnetZero.Game;

/// <summary>
/// All shaders of the game. The engine has to translate each of them once, and the main thread waits for that in the first picture
/// after a material with it was made. <see cref="ShaderWarmUp"/> has them translated before anything is loaded, so everybody who
/// writes a new one adds it to <see cref="Known"/>. Whatever is missing there makes the automatic test of the loading fail.
/// </summary>
public static class ShaderPrograms
{
    private static readonly Dictionary<string, Shader> m_Shaders = [];
    private static readonly Dictionary<ulong, string> m_Sources = [];
    private static readonly HashSet<string> m_Missed = [];
    private static readonly List<StandardMaterial3D> m_Samples = [];

    /// <summary>For <see cref="Keep"/>, by kind. Only the main thread uses these two.</summary>
    private static readonly Dictionary<string, StandardMaterial3D> m_Kept = [];
    private static readonly HashSet<ulong> m_Seen = [];
    private static readonly System.Threading.Lock m_Lock = new();
    private static readonly ThreadShared m_Held = new();

    /// <summary>Prepared, but nobody has asked for them yet.</summary>
    private static readonly Dictionary<string, Shader> m_Waiting = [];
    private static readonly HashSet<string> m_Listed = [];
    private static readonly ThreadShared m_HeldWaiting = new();
    private static bool m_IsPrepared;

    /// <summary>Each class with shaders lists them in all the forms it uses.</summary>
    private static IEnumerable<string> Known =>
    [
        .. CableSurface.Programs, .. ClothSurface.Programs, .. CloudySky.Programs, .. DamagedSurface.Programs, .. DyedCloth.Programs, .. EffectMaterials.Programs, .. FarTrees.Programs, .. FigureSurface.Programs, .. FlagCloth.Programs, .. Foliage.Programs, .. GlassMaterials.Programs, .. GrassField.Programs, .. HeatHaze.Programs, .. HoleSurface.Programs, .. LandscapeSurface.Programs, .. MarkerView.Programs, .. NumberPlates.Programs, .. PaintedSurface.Programs, .. PhotoSky.Programs, .. RainView.Programs, .. TarpSurface.Programs, .. Undergrowth.Programs, .. VehiclePaint.Programs, .. WaterSurface.Programs, .. WindowSurface.Programs, .. WorldSurface.Programs, .. WreckedSurface.Programs, .. SmokeCloud.Programs, .. LampCasters.Programs,
    ];

    /// <summary>
    /// The engine writes a shader for every combination of switches of its own materials. These are the ones in the models, each as
    /// the switches that differ from a new material.
    /// </summary>
    private static readonly string[] m_KnownKinds =
    [
        "",
        "cull_mode=2 emission_enabled=1",
        "cull_mode=2 metallic_texture_channel=2 roughness_texture_channel=1 normal_enabled=1 ao_enabled=1",
        "cull_mode=2 metallic_texture_channel=2 roughness_texture_channel=1 normal_enabled=1",
        "cull_mode=2 metallic_texture_channel=2 roughness_texture_channel=1",
        "cull_mode=2 normal_enabled=1",
        "cull_mode=2 vertex_color_use_as_albedo=1 metallic_texture_channel=2 roughness_texture_channel=1 normal_enabled=1 ao_enabled=1",
        "cull_mode=2 vertex_color_use_as_albedo=1 metallic_texture_channel=2 roughness_texture_channel=1 normal_enabled=1",
        "cull_mode=2 vertex_color_use_as_albedo=1",
        "cull_mode=2",
        "emission_enabled=1",
        "metallic_texture_channel=2 roughness_texture_channel=1 normal_enabled=1 ao_enabled=1",
        "metallic_texture_channel=2 roughness_texture_channel=1 normal_enabled=1",
        "metallic_texture_channel=2 roughness_texture_channel=1",
        // The weapon and the arms in the own view, see CloseUp.
        "cull_mode=2 metallic_texture_channel=2 roughness_texture_channel=1 normal_enabled=1 ao_enabled=1 texture_filter=5",
        "metallic_texture_channel=2 roughness_texture_channel=1 normal_enabled=1 ao_enabled=1 texture_filter=5",
        "transparency=2 cull_mode=2 metallic_texture_channel=2 roughness_texture_channel=1 normal_enabled=1",
        "transparency=2 cull_mode=2 normal_enabled=1",
        "transparency=2 cull_mode=2 vertex_color_use_as_albedo=1 texture_repeat=0",
        "transparency=4 cull_mode=2 vertex_color_use_as_albedo=1 texture_repeat=0",
        "transparency=4 cull_mode=2 vertex_color_use_as_albedo=1",
        "transparency=4 cull_mode=2",
        "transparency=4 vertex_color_use_as_albedo=1 metallic_texture_channel=2 roughness_texture_channel=1 texture_repeat=0",
        "transparency=4 vertex_color_use_as_albedo=1",
        "vertex_color_use_as_albedo=1 emission_enabled=1 emission_operator=1 texture_repeat=0",
        "vertex_color_use_as_albedo=1 emission_enabled=1",
        "vertex_color_use_as_albedo=1 normal_enabled=1 texture_repeat=0",
        "vertex_color_use_as_albedo=1 texture_repeat=0",
        "vertex_color_use_as_albedo=1",
        "cull_mode=2 texture_filter=5",
        "cull_mode=2 metallic_texture_channel=2 roughness_texture_channel=1 normal_enabled=1 texture_filter=5",
        "cull_mode=2 normal_enabled=1 texture_filter=5",
        "texture_filter=5",
        "cull_mode=2 vertex_color_use_as_albedo=1 metallic_texture_channel=2 roughness_texture_channel=1 normal_enabled=1 ao_enabled=1 texture_filter=5",
        "emission_enabled=1 texture_filter=5",
        "transparency=4 cull_mode=2 texture_filter=5",
        "cull_mode=2 metallic_texture_channel=2 roughness_texture_channel=1 texture_filter=5",
    ];

    /// <summary>How many of its own shaders the engine has to write.</summary>
    public static int Kinds => m_KnownKinds.Length;

    /// <summary>What was needed without being prepared, for automatic tests.</summary>
    public static IReadOnlyList<string> Missed
    {
        get
        {
            lock (m_Lock)
            {
                return [.. m_Missed.Order(StringComparer.Ordinal)];
            }
        }
    }

    /// <summary>Another form of a program. Every change has to fit, so nobody can edit the first one and forget the second.</summary>
    public static string Change(string code, params (string Before, string After)[] changes)
    {
        foreach ((string before, string after) in changes)
        {
            code = code.Contains(before, StringComparison.Ordinal) ? code.Replace(before, after, StringComparison.Ordinal) : throw new InvalidOperationException($"This is not in the program: {before}");
        }

        return code;
    }

    /// <summary>The same code always gives the same shader, from any thread.</summary>
    public static Shader Get(string code)
    {
        lock (m_Lock)
        {
            if (!m_Shaders.TryGetValue(code, out Shader? shader))
            {
                m_Waiting.Remove(code, out shader);
                m_Shaders[code] = shader = m_Held.Hold(shader ?? new Shader { Code = RayLight.Receive(code) });
                m_Sources[shader.GetInstanceId()] = code;
                if (m_IsPrepared && !m_Listed.Contains(code))
                {
                    Miss("shader: " + string.Join(' ', code.Split('\n').Select(line => line.Trim()).Where(line => line.Length > 0).Take(6)));
                }
            }

            return shader;
        }
    }

    /// <summary>What the shader was asked for with. Its own code has more in it as soon as the card can send rays, see <see cref="RayLight.Receive"/>.</summary>
    public static string CodeOf(Shader shader)
    {
        lock (m_Lock)
        {
            return m_Sources.GetValueOrDefault(shader.GetInstanceId()) ?? shader.Code;
        }
    }

    /// <summary>For a program that nobody can know before, because it depends on what the materials of mods look like.</summary>
    public static Shader GetLate(string code)
    {
        lock (m_Lock)
        {
            m_Listed.Add(code);
            return Get(code);
        }
    }

    /// <summary>
    /// One piece of work for each shader. The engine begins with it as soon as somebody asks for its id. It reads the code at once,
    /// so that belongs into the background, and translates it on its own threads.
    /// </summary>
    public static IReadOnlyCollection<LoadWork> Prepare()
    {
        List<Shader> shaders;
        lock (m_Lock)
        {
            m_IsPrepared = true;
            m_Listed.UnionWith(Known);
            foreach (string code in m_Listed.Where(code => !m_Shaders.ContainsKey(code) && !m_Waiting.ContainsKey(code)).ToList())
            {
                m_Waiting[code] = m_HeldWaiting.Hold(new Shader { Code = RayLight.Receive(code) });
            }

            // Those that some material already has are first, the next picture may wait for them.
            shaders = [.. m_Listed.OrderBy(m_Waiting.ContainsKey).Select(code => m_Shaders.GetValueOrDefault(code) ?? m_Waiting[code])];
        }

        return [.. shaders.Select(shader => new LoadWork(1, () =>
        {
            shader.GetRid();
            return new LoadResult(() => { });
        }))];
    }

    /// <summary>One material of each kind. The next picture waits for its shader, so each gets one of its own.</summary>
    public static IEnumerable<LoadStep> PrepareKinds()
    {
        foreach (string kind in m_KnownKinds.Skip(m_Samples.Count).ToList())
        {
            StandardMaterial3D sample = SampleOf(kind);
            sample.GetRid();
            m_Samples.Add(sample);
            yield return LoadStep.Wait;
        }
    }

    /// <summary>
    /// For samples that are only there while a map loads. The engine throws a program of its own materials away as soon as the last one
    /// that uses it is gone, together with everything the graphics card has made of it. Then the next one needs all of that once more.
    /// </summary>
    public static void Keep(Node sample)
    {
        foreach (GeometryInstance3D node in ModAssets.FindAll<GeometryInstance3D>(sample).Concat(sample is GeometryInstance3D self ? [self] : []))
        {
            Mesh? mesh = (node as MeshInstance3D)?.Mesh ?? (node as MultiMeshInstance3D)?.Multimesh?.Mesh ?? (node as CpuParticles3D)?.Mesh;
            for (int i = 0; i < (mesh?.GetSurfaceCount() ?? 0); i++)
            {
                // With rays most of them have a program of ours, which stays anyway.
                if ((node.MaterialOverride ?? (node as MeshInstance3D)?.GetActiveMaterial(i) ?? mesh!.SurfaceGetMaterial(i)) is not StandardMaterial3D material
                    || PlainSurface.Has(material) || !m_Seen.Add(material.GetInstanceId()))
                {
                    continue;
                }

                string kind = KindOf(material);
                if (!m_Kept.ContainsKey(kind))
                {
                    // A new one, so that no pictures stay in the memory.
                    StandardMaterial3D kept = SampleOf(kind);
                    kept.GetRid();
                    m_Kept[kind] = kept;
                }
            }
        }
    }

    /// <summary>A new material of each kind, for whoever writes an own program for it.</summary>
    public static IEnumerable<StandardMaterial3D> KindSamples() => m_KnownKinds.Select(SampleOf);

    private static StandardMaterial3D SampleOf(string kind)
    {
        var sample = new StandardMaterial3D();
        foreach (string[] change in kind.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(change => change.Split('=')))
        {
            sample.Set(change[0], int.Parse(change[1], CultureInfo.InvariantCulture));
        }

        return sample;
    }

    /// <summary>
    /// Gives back what the map did not need, because all of them together take a lot of memory. The engine has them on the disk from
    /// now on, so the next map gets them quickly. Nothing may be loading any more.
    /// </summary>
    public static void Release()
    {
        lock (m_Lock)
        {
            foreach (RefCounted unused in m_Waiting.Values.Concat<RefCounted>(m_Samples))
            {
                unused.Dispose();
            }

            m_Waiting.Clear();
            m_Samples.Clear();
            m_HeldWaiting.Clear();
        }
    }

    /// <summary>Automatic tests report the materials of every model.</summary>
    public static void Note(StandardMaterial3D material, string where)
    {
        if (!m_IsPrepared || !AutoTest.IsLoadingTest)
        {
            return;
        }

        string kind = KindOf(material);
        lock (m_Lock)
        {
            if (!m_KnownKinds.Contains(kind))
            {
                Miss("material: " + kind, where);
            }
        }
    }

    /// <summary>Automatic tests look into the models of all maps, not only of those that they load.</summary>
    public static void NoteModels(string folder)
    {
        foreach (string file in System.IO.Directory.EnumerateFiles(folder, "*.glb", System.IO.SearchOption.AllDirectories))
        {
            using var document = new GltfDocument();
            using var state = new GltfState();
            document.AppendFromFile(file, state);
            foreach (StandardMaterial3D material in state.GetMaterials().OfType<StandardMaterial3D>())
            {
                Note(material, file.GetFile());
            }
        }
    }

    private static void Miss(string what, string where = "")
    {
        if (AutoTest.IsLoadingTest && m_Missed.Add(what))
        {
            GD.Print($"LOADING without preparation: {what} {where}");
        }
    }

    /// <summary>The switches that differ from a new material.</summary>
    public static string KindOf(StandardMaterial3D material)
    {
        using var plain = new StandardMaterial3D();
        var changes = new List<string>();
        foreach (Godot.Collections.Dictionary property in material.GetPropertyList())
        {
            // Numbers and pictures are only values for the shader, everything that is switched or chosen changes the shader itself.
            string name = property["name"].AsString();
            if (property["type"].As<Variant.Type>() is Variant.Type.Bool or Variant.Type.Int && name is not ("render_priority" or "resource_local_to_scene") && ((PropertyUsageFlags)property["usage"].AsInt64()).HasFlag(PropertyUsageFlags.Storage)
                && material.Get(name).AsInt32() is int value && value != plain.Get(name).AsInt32())
            {
                changes.Add($"{name}={value.ToString(CultureInfo.InvariantCulture)}");
            }
        }

        return string.Join(' ', changes);
    }
}
