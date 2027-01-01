using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;
using SubnetZero.Core;
using SubnetZero.ModApi;

namespace SubnetZero.Game;

/// <summary>
/// Turns the files of mods into models, materials and sounds while the game is running.
/// Everything is loaded once and shared. Broken files are reported and replaced by simple shapes.
/// </summary>
public sealed partial class ModAssets(ModContent content) : IDisposable
{
    private readonly Dictionary<string, Node3D?> m_Models = [];
    private const float StainMeters = 13;

    private readonly Dictionary<string, Texture2D?> m_Textures = [];
    private readonly Dictionary<string, string?> m_Texts = [];
    private readonly Dictionary<string, AudioStream?> m_Sounds = [];
    private readonly Dictionary<string, int> m_LastTake = [];
    private readonly Dictionary<(ulong Original, bool Stands), ShaderMaterial?> m_Worn = [];
    private readonly Dictionary<string, StandardMaterial3D> m_Surfaces = [];
    private readonly Dictionary<string, ShaderMaterial> m_Dyed = [];
    private readonly Dictionary<(string Id, float Wet), ShaderMaterial> m_Walls = [];

    /// <summary>All water of the map.</summary>
    public WaterSurface Water { get; } = new();

    private static readonly ImageTexture m_Stains = CreateStains();

    // The ones used last are at the end. A player carries only a few weapons at a time, and there are the own arms.
    private readonly List<(string Model, CloseUp Pictures)> m_CloseUps = [];

    public ModContent Content => content;

    /// <summary>Larger pictures for a model right in front of the eyes, or null if the mod brings none. They load in the background.</summary>
    public CloseUp? CloseUpOf(string? model)
    {
        const int most = 6;
        if (string.IsNullOrEmpty(model))
        {
            return null;
        }

        int index = m_CloseUps.FindIndex(entry => entry.Model == model);
        if (index >= 0)
        {
            (string Model, CloseUp Pictures) known = m_CloseUps[index];
            m_CloseUps.RemoveAt(index);
            m_CloseUps.Add(known);
            return known.Pictures;
        }

        string start = model[..^Path.GetExtension(model).Length];
        string[] files = [$"{start}_close_albedo.jpg", $"{start}_close_normal.jpg", $"{start}_close_orm.jpg"];
        if (!files.All(content.Exists))
        {
            return null;
        }

        var pictures = new CloseUp([.. files.Select(content.Locate)]);
        m_CloseUps.Add((model, pictures));
        if (m_CloseUps.Count > most)
        {
            m_CloseUps[0].Pictures.Dispose();
            m_CloseUps.RemoveAt(0);
        }

        return pictures;
    }

    public void Dispose()
    {
        foreach (Node3D? model in m_Models.Values)
        {
            model?.QueueFree();
        }

        m_Models.Clear();
    }

    /// <summary>What number plates are made of, or null if the pictures are missing.</summary>
    internal NumberPlates? NumberPlates => (m_NumberPlates ??= new Lazy<NumberPlates?>(() => NumberPlates.Create(
        Read("base:assets/vehicles/plates.json") is byte[] places ? System.Text.Encoding.UTF8.GetString(places) : null,
        Texture("base:assets/vehicles/plates_albedo.ktx2"), Texture("base:assets/vehicles/plates_normal.ktx2"), m_Stains))).Value;

    private Lazy<NumberPlates?>? m_NumberPlates;

    private sealed record ModelPart(ShardCutter.Source Source, Material? Look);

    private readonly Dictionary<string, List<ModelPart>> m_Parts = [];

    /// <summary>The shapes of a loose thing as they were read. Fetching them back from the graphics card would stop the picture. Null if nobody kept them.</summary>
    public IReadOnlyList<ShardCutter.Source>? SourcesOf(string model) => m_Parts.TryGetValue(model, out List<ModelPart>? parts) && parts.Count > 0 ? parts.ConvertAll(part => part.Source) : null;

    public Material? MaterialOf(string model, int part) => m_Parts.TryGetValue(model, out List<ModelPart>? parts) && part < parts.Count ? parts[part].Look : null;

    /// <summary>A new copy of a model, or null if there is none or it cannot be read.</summary>
    /// <param name="prepare">Called once for the original, before the first copy.</param>
    /// <param name="keepsShapes">For things that break into parts later, see <see cref="SourcesOf"/>.</param>
    public Node3D? CreateModel(string? reference, Action<Node3D>? prepare = null, bool keepsShapes = false)
    {
        if (string.IsNullOrEmpty(reference))
        {
            return null;
        }

        if (!m_Models.TryGetValue(reference, out Node3D? model))
        {
            ReadModelResult? read = ReadModel(reference, detailed: false, keepsShapes: keepsShapes, standsAround: true);
            model = read?.Root;
            if (keepsShapes && read is not null)
            {
                m_Parts[reference] = read.Parts;
            }

            if (model is not null)
            {
                prepare?.Invoke(model);
            }

            m_Models[reference] = model;
        }

        return model?.Duplicate() as Node3D;
    }

    public AudioStream? Sound(string? reference)
    {
        if (string.IsNullOrEmpty(reference))
        {
            return null;
        }

        if (!m_Sounds.TryGetValue(reference, out AudioStream? sound))
        {
            byte[]? data = Read(reference);
            sound = data is null ? null : Path.GetExtension(reference) == ".ogg" ? AudioStreamOggVorbis.LoadFromBuffer(data) : AudioStreamWav.LoadFromBuffer(data);
            m_Sounds[reference] = sound;
        }

        return sound;
    }

    /// <summary>One of several files for the same sound, never the same twice in a row. Null if there is none.</summary>
    public AudioStream? AnyOf(IReadOnlyList<string>? references)
    {
        if (references is null || references.Count == 0)
        {
            return null;
        }

        int last = m_LastTake.GetValueOrDefault(references[0], -1);
        int next = references.Count == 1 ? 0 : (last + 1 + (int)(GD.Randi() % (uint)(references.Count - 1))) % references.Count;
        m_LastTake[references[0]] = next;
        return Sound(references[next]);
    }

    /// <summary>A sound of a weapon such as "reload", or null if it has none.</summary>
    public AudioStream? SoundOf(Weapon weapon, string name) => AnyOf(weapon.Sounds.GetValueOrDefault(name));

    /// <summary>The bricks inside of every wall, whether a hole or missing plaster shows them.</summary>
    private const string Bricks = "base:brick";
    private const float FinePartMeters = 32;

    /// <summary>Colors of single bricks of the wall, so that loose ones look as if they came out of it. The first one who asks reads the picture, better not the main thread.</summary>
    public Lazy<Color[]> BrickTones(GameMap map)
    {
        string look = map.LookOf(Bricks);
        if (!m_BrickTones.TryGetValue(look, out Lazy<Color[]>? tones))
        {
            m_BrickTones[look] = tones = new(() => ReadBrickTones(content.Materials.GetValueOrDefault(look) ?? new MaterialInfo()));
        }

        return tones;
    }

    private readonly Dictionary<string, Lazy<Color[]>> m_BrickTones = [];

    private Color[] ReadBrickTones(MaterialInfo info)
    {
        if (info.Albedo is null || ReadImage(info.Albedo) is not Image image || (image.IsCompressed() && image.Decompress() != Error.Ok))
        {
            return [Color.FromString(info.Color ?? "#79493a", Colors.Gray).SrgbToLinear()];
        }

        const int count = 7;
        List<Color> result = [];
        for (int row = 0; row < count; row++)
        {
            for (int column = 0; column < count; column++)
            {
                // The middle of a brick, every second layer is moved by half of one.
                Vector2 middle = new(((column * 2) + 1 + (row % 2)) * Breach.HalfBrick, (row + 0.5f) * Breach.CourseHeight);
                Color sum = new(0, 0, 0, 0);
                for (int i = 0; i < 25; i++)
                {
                    Vector2 place = (middle + new Vector2(((i % 5) - 2) * 0.03f, ((i / 5) - 2) * 0.008f)) / Mathf.Max(info.Meters, 0.01f);
                    sum += image.GetPixel((int)(Mathf.PosMod(place.X, 1) * (image.GetWidth() - 1)), (int)(Mathf.PosMod(place.Y, 1) * (image.GetHeight() - 1))).SrgbToLinear();
                }

                result.Add((sum / 25) with { A = 1 });
            }
        }

        return [.. result];
    }

    /// <summary>Material for surfaces of the map. The texture is projected from outside, so boxes need no texture coordinates.</summary>
    public StandardMaterial3D Surface(string id)
    {
        if (!m_Surfaces.TryGetValue(id, out StandardMaterial3D? material))
        {
            m_Surfaces[id] = material = CreateMaterial(content.Materials.GetValueOrDefault(id) ?? new MaterialInfo(), world: true);
        }

        return material;
    }

    /// <summary>The material for walls and grounds of a map, with all details the renderer can show.</summary>
    /// <param name="wet">0 to 1, see <see cref="MapLight.Wet"/>.</param>
    public Material Wall(string id, float wet)
    {
        StandardMaterial3D simple = Surface(id);
        if (!WorldSurface.IsPossible || !simple.Uv1Triplanar)
        {
            return simple;
        }

        if (!m_Walls.TryGetValue((id, wet), out ShaderMaterial? material))
        {
            MaterialInfo info = content.Materials[id];
            m_Walls[(id, wet)] = material = WorldSurface.Create(simple, m_Stains, Texture(info.Height), info, wet, info.Worn is null ? null : Surface(info.Worn));
        }

        return material;
    }

    /// <summary>Gives what was cut out of the map the same materials, but so that the pictures move along with it.</summary>
    public IEnumerable<LoadStep> UseThingMaterials(Node3D things, GameMap map)
    {
        foreach (LoadStep step in UseMapMaterials(things, map))
        {
            yield return step;
        }

        Dictionary<Material, Material> loose = [];
        foreach (MeshInstance3D mesh in FindAll<MeshInstance3D>(things))
        {
            for (int i = 0; i < mesh.Mesh.GetSurfaceCount(); i++)
            {
                if (mesh.GetSurfaceOverrideMaterial(i) is Material still)
                {
                    if (!loose.TryGetValue(still, out Material? moving))
                    {
                        loose[still] = moving = OnTheShape(still);
                    }

                    mesh.SetSurfaceOverrideMaterial(i, moving);
                }
            }
        }
    }

    /// <summary>A material whose pictures are laid on from outside, but so that they stay on the thing when it moves.</summary>
    public static Material OnTheShape(Material still)
    {
        switch (still)
        {
            case ShaderMaterial wall when WorldSurface.Is(wall):
                return WorldSurface.Loosen(wall);
            case ShaderMaterial cloth when ClothSurface.Is(cloth):
                return ClothSurface.Loosen(cloth);
            case StandardMaterial3D { Uv1WorldTriplanar: true } simple:
                var copy = (StandardMaterial3D)simple.Duplicate();
                copy.Uv1WorldTriplanar = false;
                return copy;
            default:
                return still;
        }
    }

    /// <summary>Gives the surfaces of a map model the materials of the mods, wherever the names match.</summary>
    public IEnumerable<LoadStep> UseMapMaterials(Node3D model, GameMap map)
    {
        Dictionary<string, ShaderMaterial> foliage = [], painted = [];
        ShaderMaterial? cloth = null, land = null, windows = null;
        foreach ((MeshInstance3D mesh, int index, string name, StandardMaterial3D? original) in SurfacesIn(model))
        {
            string look = map.LookOf(name);
            if (Foliage.Knows(name))
            {
                if (!foliage.TryGetValue(name, out ShaderMaterial? material))
                {
                    // Another picture of the twigs, laid out as the one in the model.
                    MaterialInfo? other = name == Foliage.Leaves && content.Materials.GetValueOrDefault(look) is { Sheet: true } sheet ? sheet : null;
                    foliage[name] = material = Foliage.Create(name, Texture(other?.Albedo) ?? original?.AlbedoTexture, Texture(other?.Normal));
                }

                mesh.SetSurfaceOverrideMaterial(index, material);
            }
            else if (PaintedSurface.Knows(name) && original is not null && (WorldSurface.IsPossible || name == PaintedSurface.Name))
            {
                if (!painted.TryGetValue(name, out ShaderMaterial? sheet))
                {
                    // The Compatibility renderer keeps the picture from the model.
                    MaterialInfo? other = WorldSurface.IsPossible && content.Materials.GetValueOrDefault(look) is { Sheet: true } photo ? photo : null;
                    painted[name] = sheet = PaintedSurface.Create(name, Texture(other?.Albedo) ?? original.AlbedoTexture, Texture(other?.Normal), Texture(other?.Orm) ?? original.RoughnessTexture, other is null ? original : null, Surface(map.LookOf(Bricks)), m_Stains);
                }

                mesh.SetSurfaceOverrideMaterial(index, sheet);
            }
            else if (name == LandscapeSurface.Name && WorldSurface.IsPossible && content.Materials.GetValueOrDefault(look) is MaterialInfo ground)
            {
                MaterialInfo rock = content.Materials.GetValueOrDefault(ground.Worn ?? "") ?? ground;
                mesh.SetSurfaceOverrideMaterial(index, land ??= LandscapeSurface.Create((Texture(ground.Albedo), Texture(ground.Normal), ground), (Texture(rock.Albedo), Texture(rock.Normal), rock), m_Stains));
            }
            else if (name == ClothSurface.Name && WorldSurface.IsPossible && content.Materials.GetValueOrDefault(look) is MaterialInfo weave)
            {
                mesh.SetSurfaceOverrideMaterial(index, cloth ??= ClothSurface.Create(Texture(weave.Albedo), Texture(weave.Normal), Texture(weave.Orm), m_Stains, weave));
            }
            else if (name == CableSurface.Name)
            {
                mesh.SetSurfaceOverrideMaterial(index, CableSurface.Material);
            }
            else if (name == WindowSurface.Name && content.Materials.GetValueOrDefault(look) is { Sheet: true } windowed)
            {
                mesh.SetSurfaceOverrideMaterial(index, windows ??= WindowSurface.Create(Texture(windowed.Albedo), Texture(windowed.Normal), Texture(windowed.Orm), m_Stains));
            }
            else if (content.Materials.ContainsKey(look))
            {
                mesh.SetSurfaceOverrideMaterial(index, Wall(look, map.Light.Wet));
            }
            else if (name == WaterSurface.Name)
            {
                mesh.SetSurfaceOverrideMaterial(index, Water.Material);
            }

            if (GlassCutter.IsMark(name) && mesh.GetActiveMaterial(index) is Material mark)
            {
                mark.RenderPriority = MarkLayer.PaintedOrder;
            }

            yield return LoadStep.Next;
        }
    }

    /// <summary>A picture that lies on the ground of a map.</summary>
    public Decal Overlay(MapOverlay overlay)
    {
        MaterialInfo info = content.Materials[overlay.Look];
        // Flat, so that it colors at most the soles of the players.
        return new Decal
        {
            TextureAlbedo = Texture(info.Albedo),
            TextureNormal = Texture(info.Normal),
            TextureOrm = Texture(info.Orm),
            Size = new Vector3(overlay.Size.X, 0.16f, overlay.Size.Y),
            Position = WorldView.ToGodot(overlay.Position),
            Rotation = new Vector3(0, overlay.Yaw, 0),
            NormalFade = 0.5f,
            CullMask = WorldView.OverlayLayers,
        };
    }

    /// <summary>A small thing for the eyes, or null if the model or its part does not exist.</summary>
    public Node3D? Detail(MapDetail detail)
    {
        if ((detail.Part.Length > 0 ? CreatePart(detail.Model, detail.Part) : CreateModel(detail.Model, PrepareDetail)) is not Node3D model)
        {
            return null;
        }

        model.Transform = new Transform3D(new Basis(Vector3.Up, detail.Yaw) * new Basis(Vector3.Right, detail.Lean) * Basis.FromScale(new Vector3(detail.Stretch, 1, 1) * detail.Scale), WorldView.ToGodot(detail.Position));
        return model;
    }

    /// <summary>Parts of the map that stand many times are details. Where their materials have names of the map, they look like the map.</summary>
    public void UseMapMaterials(Node3D detail, GameMap map, float wet)
    {
        foreach ((MeshInstance3D mesh, int index, string name, _) in SurfacesIn(detail))
        {
            string look = map.LookOf(name);
            if (name.Contains(':') && content.Materials.ContainsKey(look))
            {
                mesh.SetSurfaceOverrideMaterial(index, Wall(look, wet));
                // Bolts and dials nobody sees from there. The body of the machine belongs to the map and stays.
                mesh.VisibilityRangeEnd = FinePartMeters;
            }
        }
    }

    /// <summary>A copy of one part of a model. The part is kept by itself, so that a hundred small things do not copy the whole model a hundred times.</summary>
    private Node3D? CreatePart(string reference, string part)
    {
        string key = $"{reference}#{part}";
        if (!m_Models.TryGetValue(key, out Node3D? model))
        {
            model = CreateModel(reference, PrepareDetail);
            foreach (MeshInstance3D mesh in model is null ? [] : FindAll<MeshInstance3D>(model).ToList())
            {
                if (mesh.Name != part)
                {
                    mesh.Free();
                }
                else if (reference.Contains("/fittings.", StringComparison.Ordinal) || reference.Contains("/wall_things.", StringComparison.Ordinal))
                {
                    LimitSight(mesh, 60);
                }
                else if (reference.Contains("/plants/", StringComparison.Ordinal))
                {
                    // Nobody should see grass appear on an open place.
                    LimitSight(mesh, 110);
                }
            }

            m_Models[key] = model;
        }

        return model?.Duplicate() as Node3D;
    }

    /// <summary>Small things on walls and on the ground are not drawn from where it would only be a few pixels, and flat things cast no shadow.</summary>
    private static void LimitSight(MeshInstance3D mesh, float sightPerMeter)
    {
        Vector3 size = mesh.GetAabb().Size;
        mesh.VisibilityRangeEnd = Math.Clamp(size.Length() * sightPerMeter, 15, 120);
        if (size.Z < 0.08f)
        {
            mesh.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        }
    }

    /// <summary>All copies of a model share the material it gets here.</summary>
    public static void PrepareDetail(Node3D model)
    {
        var plants = new Dictionary<string, ShaderMaterial>();
        foreach ((MeshInstance3D mesh, int index, string name, StandardMaterial3D? original) in SurfacesIn(model))
        {
            // Too small for bounced light, and plants move.
            mesh.GIMode = GeometryInstance3D.GIModeEnum.Disabled;
            if (Foliage.Knows(name))
            {
                if (!plants.TryGetValue(name, out ShaderMaterial? material))
                {
                    plants[name] = material = Foliage.Create(name, original?.AlbedoTexture);
                }

                mesh.SetSurfaceOverrideMaterial(index, material);
            }
            else if (TarpSurface.Knows(name) && original is not null)
            {
                mesh.SetSurfaceOverrideMaterial(index, TarpSurface.Create(original));
                mesh.ExtraCullMargin = 0.4f;
            }
        }
    }

    /// <summary>
    /// Models store the colors of their corners linear. The Compatibility renderer multiplies them with the texture before it
    /// converts the result to linear, so there they would count twice: too dark and too strong. VertexColorIsSrgb has no effect in it.
    /// </summary>
    private static ImporterMesh WithSrgbCorners(ImporterMesh old)
    {
        const int colorIndex = (int)Mesh.ArrayType.Color;
        var result = new ImporterMesh();
        for (int i = 0; i < old.GetSurfaceCount(); i++)
        {
            Godot.Collections.Array arrays = old.GetSurfaceArrays(i);
            if (arrays[colorIndex].VariantType == Variant.Type.PackedColorArray)
            {
                Color[] colors = arrays[colorIndex].AsColorArray();
                for (int k = 0; k < colors.Length; k++)
                {
                    colors[k] = colors[k].LinearToSrgb();
                }

                arrays[colorIndex] = colors;
            }

            result.AddSurface(old.GetSurfacePrimitiveType(i), arrays, null, null, old.GetSurfaceMaterial(i), old.GetSurfaceName(i), old.GetSurfaceFormat(i));
        }

        return result;
    }

    public void ApplySkin(Node3D model, SkinInfo? skin)
    {
        if (skin is null)
        {
            return;
        }

        ForEachSurface(model, (mesh, index, name, original) =>
        {
            if (!skin.Materials.TryGetValue(name, out MaterialInfo? info))
            {
                return;
            }

            // The people of one figure have pictures of their own.
            string key = $"{skin.Id}/{name}/{original?.AlbedoTexture?.GetInstanceId()}/{original?.NormalTexture?.GetInstanceId()}";
            if (info.Pattern > 0 && info.Albedo is null && original?.AlbedoTexture is not null)
            {
                if (!m_Dyed.TryGetValue(key, out ShaderMaterial? dyed))
                {
                    m_Dyed[key] = dyed = DyedCloth.Create(original, info);
                }

                mesh.SetSurfaceOverrideMaterial(index, dyed);
                return;
            }

            if (!m_Surfaces.TryGetValue(key, out StandardMaterial3D? material))
            {
                material = CreateMaterial(info, world: false);
                if (info.Normal is null && original is not null)
                {
                    // A new color keeps the fine structure and the dark gaps of the model.
                    material.NormalEnabled = original.NormalEnabled && !material.Uv1Triplanar;
                    material.NormalTexture = material.NormalEnabled ? original.NormalTexture : null;
                    material.AOEnabled = original.AOEnabled && !material.Uv1Triplanar;
                    material.AOTexture = material.AOEnabled ? original.AOTexture : null;
                }

                m_Surfaces[key] = material;
            }

            mesh.SetSurfaceOverrideMaterial(index, material);
        });
    }

    /// <summary>The arms in front of the eyes without a skin for them, for the stages that show single things.</summary>
    public Node3D? CreateArms(CharacterLook look)
    {
        Node3D? arms = CreateModel(look.Arms, OwnArms.Prepare);
        if (arms is not null)
        {
            DressFigure(arms, [], stands: false);
        }

        return arms;
    }

    /// <summary>Skin and cloth of a figure or of arms, after <see cref="ApplySkin"/>. Returns the materials with these names, which only this model has.</summary>
    /// <param name="own">What gets the color of the team.</param>
    /// <param name="stands">False for arms without a figure.</param>
    public List<ShaderMaterial> DressFigure(Node3D model, IReadOnlyCollection<string> own, bool stands)
    {
        var copies = new Dictionary<string, ShaderMaterial>();
        ForEachSurface(model, (mesh, index, name, _) =>
        {
            if (mesh.GetActiveMaterial(index) is not Material worn || !FigureSurface.Knows(name))
            {
                return;
            }

            ShaderMaterial? material;
            if (own.Contains(name))
            {
                if (!copies.TryGetValue(name, out material) && FigureSurface.Create(name, worn, stands) is ShaderMaterial copy)
                {
                    copies[name] = material = copy;
                }
            }
            else if (!m_Worn.TryGetValue((worn.GetInstanceId(), stands), out material))
            {
                m_Worn[(worn.GetInstanceId(), stands)] = material = FigureSurface.Create(name, worn, stands);
            }

            if (material is not null)
            {
                mesh.SetSurfaceOverrideMaterial(index, material);
            }
        });
        return [.. copies.Values];
    }

    /// <summary>Copies the named materials, so that this one figure can have its own color.</summary>
    public static List<StandardMaterial3D> OwnMaterials(Node3D model, IReadOnlyCollection<string> names)
    {
        var copies = new Dictionary<string, StandardMaterial3D>();
        ForEachSurface(model, (mesh, index, name, original) =>
        {
            if (original is null || !names.Contains(name))
            {
                return;
            }

            if (!copies.TryGetValue(name, out StandardMaterial3D? copy))
            {
                copies[name] = copy = (StandardMaterial3D)original.Duplicate();
                PlainSurface.Follow(copy);
            }

            mesh.SetSurfaceOverrideMaterial(index, copy);
        });
        return [.. copies.Values];
    }

    /// <summary>Everything of a map that steps and bullets can touch, with its material.</summary>
    private SurfaceMap SurfacesOf(GameMap map, ReadModelResult? read, RainCover cover)
    {
        var result = new SurfaceMap(SurfaceMap.AreaOf(map));
        if (read is null)
        {
            return result;
        }

        Node3D model = read.Root;
        ForEachSurface(model, (mesh, index, name, _) =>
        {
            bool isPlant = Foliage.Knows(name);
            if (content.SurfaceOf(name) is not SurfaceKind kind || mesh.Mesh is not ArrayMesh shape || shape.SurfaceGetPrimitiveType(index) != Mesh.PrimitiveType.Triangles)
            {
                return;
            }

            Godot.Collections.Array arrays = read.ArraysOf(shape, index);
            if (arrays.Count == 0)
            {
                return;
            }

            (System.Numerics.Vector3[] points, int[] order) = TrianglesOf(arrays, mesh, model);
            StepKind? steps = content.StepsOf(name);
            bool isWindow = name == WindowSurface.Name;
            Color[] colors = kind == SurfaceKind.Wood || isWindow ? arrays[(int)Mesh.ArrayType.Color].AsColorArray() : [];
            for (int i = 0; i + 2 < order.Length; i += 3)
            {
                float alpha = colors.Length > 0 ? colors[order[i]].A : 1;
                SurfaceKind own = isWindow && PaneFinder.IsBoard(alpha) ? SurfaceKind.Wood : kind;
                result.Add(points[order[i]], points[order[i + 1]], points[order[i + 2]], own, steps, isWindow ? 1 : alpha);
                if (!isPlant)
                {
                    cover.Add(points[order[i]], points[order[i + 1]], points[order[i + 2]]);
                }
            }
        });
        return result;
    }

    /// <summary>Each separate part of all surfaces with this material, for example every single window.</summary>
    private static List<Core.Aabb> PartsOf(ReadModelResult read, string material)
    {
        var result = new List<Core.Aabb>();
        Node3D model = read.Root;
        ForEachSurface(model, (mesh, index, name, _) =>
        {
            if (name == material && mesh.Mesh is ArrayMesh shape && shape.SurfaceGetPrimitiveType(index) == Mesh.PrimitiveType.Triangles
                && read.ArraysOf(shape, index) is { Count: > 0 } arrays)
            {
                (System.Numerics.Vector3[] points, int[] order) = TrianglesOf(arrays, mesh, model);
                Color[] colors = arrays[(int)Mesh.ArrayType.Color].AsColorArray();
                result.AddRange(NightLamps.Islands(points, colors.Length == 0 ? order : [.. order.Chunk(3).Where(three => !PaneFinder.IsPicture(colors[three[0]].A)).SelectMany(three => three)]));
            }
        });
        return result;
    }

    /// <summary>Points of a surface where they are on the map, and which three of them belong together.</summary>
    private static (System.Numerics.Vector3[] Points, int[] Order) TrianglesOf(Godot.Collections.Array arrays, MeshInstance3D mesh, Node3D model)
    {
        Transform3D place = mesh.Transform;
        for (Node? parent = mesh == model ? null : mesh.GetParent(); parent is Node3D node; parent = node == model ? null : node.GetParent())
        {
            place = node.Transform * place;
        }

        System.Numerics.Vector3[] points = Array.ConvertAll(arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array(), point =>
        {
            Vector3 moved = place * point;
            return new System.Numerics.Vector3(moved.X, moved.Y, moved.Z);
        });
        Variant list = arrays[(int)Mesh.ArrayType.Index];
        return (points, list.VariantType == Variant.Type.PackedInt32Array ? list.AsInt32Array() : [.. Enumerable.Range(0, points.Length)]);
    }

    public static IEnumerable<T> FindAll<T>(Node root)
        where T : Node => root.FindChildren("*", typeof(T).Name, true, false).OfType<T>();

    internal static void ForEachSurface(Node3D model, Action<MeshInstance3D, int, string, StandardMaterial3D?> action)
    {
        foreach ((MeshInstance3D mesh, int index, string name, StandardMaterial3D? original) in SurfacesIn(model))
        {
            action(mesh, index, name, original);
        }
    }

    private static IEnumerable<(MeshInstance3D Mesh, int Index, string Name, StandardMaterial3D? Original)> SurfacesIn(Node3D model)
    {
        IEnumerable<MeshInstance3D> meshes = FindAll<MeshInstance3D>(model);
        foreach (MeshInstance3D mesh in model is MeshInstance3D self ? meshes.Prepend(self) : meshes)
        {
            for (int i = 0; i < (mesh.Mesh?.GetSurfaceCount() ?? 0); i++)
            {
                Material? original = mesh.Mesh!.SurfaceGetMaterial(i);
                yield return (mesh, i, original?.ResourceName ?? "", original as StandardMaterial3D);
            }
        }
    }

    private StandardMaterial3D CreateMaterial(MaterialInfo info, bool world)
    {
        Texture2D? orm = Texture(info.Orm);
        Texture2D? normal = Texture(info.Normal);
        bool textured = info.Albedo is not null || normal is not null || orm is not null;
        float scale = 1 / Mathf.Max(info.Meters, 0.01f);
        var material = new StandardMaterial3D
        {
            ResourceName = info.Id,
            AlbedoColor = Color.FromString(info.Color ?? "#ffffff", Colors.Gray),
            AlbedoTexture = Texture(info.Albedo),
            // Models of maps can bring paint, dirt and shade as colors of their corners. Without them everything stays white.
            VertexColorUseAsAlbedo = world,
            NormalEnabled = normal is not null,
            NormalTexture = normal,
            AOEnabled = orm is not null,
            AOTexture = orm,
            AOTextureChannel = BaseMaterial3D.TextureChannel.Red,
            // With a texture the numbers are factors, and the texture alone should decide.
            Roughness = orm is null ? info.Roughness : 1,
            RoughnessTexture = orm,
            RoughnessTextureChannel = BaseMaterial3D.TextureChannel.Green,
            Metallic = orm is null ? info.Metallic : 1,
            MetallicTexture = orm,
            MetallicTextureChannel = BaseMaterial3D.TextureChannel.Blue,
            Uv1Triplanar = textured,
            Uv1WorldTriplanar = textured && world,
            Uv1TriplanarSharpness = 8,
            Uv1Scale = new Vector3(scale, scale, scale),
            TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic,
        };
        if (textured && world)
        {
            // Large soft stains over everything, so that the eye does not find the repetition of the picture.
            material.DetailEnabled = true;
            material.DetailBlendMode = BaseMaterial3D.BlendModeEnum.Mul;
            material.DetailAlbedo = m_Stains;
            material.DetailUVLayer = BaseMaterial3D.DetailUV.UV2;
            material.UV2Triplanar = true;
            material.UV2WorldTriplanar = true;
            material.UV2TriplanarSharpness = 2;
            material.UV2Scale = Vector3.One / StainMeters;
        }

        return material;
    }

    /// <summary>Between light grey and white, without a visible edge where it repeats.</summary>
    private static ImageTexture CreateStains()
    {
        const int size = 256;
        var image = Image.CreateEmpty(size, size, false, Image.Format.Rgb8);
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float value = 0;
                float strength = 0.5f;
                for (int cells = 3; cells <= 48; cells *= 2)
                {
                    value += strength * SoftNoise(x / (float)size * cells, y / (float)size * cells, cells);
                    strength *= 0.5f;
                }

                float light = Mathf.Lerp(0.62f, 1, Mathf.SmoothStep(0.25f, 0.62f, value));
                image.SetPixel(x, y, new Color(light, light * 0.99f, light * 0.97f));
            }
        }

        image.GenerateMipmaps();
        return ImageTexture.CreateFromImage(image);
    }

    internal static float SoftNoise(float x, float y, int cells)
    {
        (int column, int row) = ((int)x, (int)y);
        (float right, float down) = (Mathf.SmoothStep(0, 1, x - column), Mathf.SmoothStep(0, 1, y - row));
        float At(int c, int r)
        {
            uint value = ((uint)(c % cells) * 374761393u) + ((uint)(r % cells) * 668265263u) + ((uint)cells * 2246822519u);
            value = (value ^ (value >> 13)) * 1274126177u;
            return (value ^ (value >> 16)) / (float)uint.MaxValue;
        }

        return Mathf.Lerp(Mathf.Lerp(At(column, row), At(column + 1, row), right), Mathf.Lerp(At(column, row + 1), At(column + 1, row + 1), right), down);
    }

    /// <summary>The picture next to a model, or null if there is none.</summary>
    public Texture2D? PictureOf(string? model) => string.IsNullOrEmpty(model) ? null : Picture(Path.ChangeExtension(model, ".png"));

    /// <summary>A picture that may be missing.</summary>
    public Texture2D? Picture(string reference) => content.Exists(reference) ? Texture(reference) : null;

    /// <summary>"mod:name" becomes "mod:folder/name.ending".</summary>
    public static string Join(string id, string folder, string ending) => id.Insert(id.IndexOf(':') + 1, folder) + ending;

    private Texture2D? Texture(string? reference)
    {
        if (reference is null)
        {
            return null;
        }

        if (!m_Textures.TryGetValue(reference, out Texture2D? texture))
        {
            texture = ReadTexture(reference);
            m_Textures[reference] = texture;
        }

        return texture;
    }

    /// <summary>0 = a quarter of the width and height, 1 = half, 2 = everything. For surfaces and models, not for skies and menus.</summary>
    public int TextureLevel { get; init; } = 2;

    /// <summary>Does not need the large steps of a compressed picture at all. They stay in the file, and the memory of the graphics card stays free.</summary>
    /// <param name="halvings">How often width and height are halved.</param>
    private static Image WithoutLargeSteps(Image image, int halvings)
    {
        for (int step = halvings; step > 0; step--)
        {
            (int width, int height) = (image.GetWidth() >> step, image.GetHeight() >> step);
            // Compressed pictures consist of blocks with 4 pixels. Small ones stay as they are, they would hardly save anything.
            if (width < 64 || height < 64 || width % 4 != 0 || height % 4 != 0)
            {
                continue;
            }

            byte[] rest = image.GetData()[(int)image.GetMipmapOffset(step)..];
            Image smaller = Image.CreateFromData(width, height, true, image.GetFormat(), rest);
            return smaller is null || smaller.IsEmpty() ? image : smaller;
        }

        return image;
    }

    /// <param name="whole">Even if the player wants smaller ones.</param>
    private Texture2D? ReadTexture(string reference, bool whole = false)
    {
        if (ReadImage(reference) is not Image image)
        {
            return null;
        }

        if (!image.IsCompressed() && !image.HasMipmaps())
        {
            image.GenerateMipmaps();
        }

        if (!whole && TextureLevel < 2 && image.IsCompressed() && image.HasMipmaps())
        {
            image = WithoutLargeSteps(image, 2 - TextureLevel);
        }

        return ImageTexture.CreateFromImage(image);
    }

    private Image? ReadImage(string reference)
    {
        var image = new Image();
        Error error = Read(reference) is not byte[] data ? Error.FileCantRead : Path.GetExtension(reference) switch
        {
            ".png" => image.LoadPngFromBuffer(data),
            ".jpg" => image.LoadJpgFromBuffer(data),
            ".ktx2" => image.LoadKtxFromBuffer(data),
            _ => Error.FileUnrecognized,
        };
        if (error != Error.Ok)
        {
            GD.PushWarning($"{reference}: {error}");
            return null;
        }

        return image;
    }

    /// <summary>Touches nothing that is shared, so it may run in the background.</summary>
    /// <param name="map">Cuts its breakable walls out of the model.</param>
    /// <param name="keepsShapes">For things that break into parts later.</param>
    private ReadModelResult? ReadModel(string reference, bool detailed, GameMap? map = null, bool keepsShapes = false, bool standsAround = false)
    {
        if (Read(reference) is not byte[] data)
        {
            return null;
        }

        // No base path: the model cannot refer to any other file.
        var document = new GltfDocument();
        var state = new GltfState();
        Error error = document.AppendFromBuffer(data, "", state);
        if (error != Error.Ok)
        {
            GD.PushWarning($"{reference}: {error}");
            return null;
        }

        // All of this happens before the shapes travel to the graphics card. Fetching them back from there would stop the picture.
        List<ImporterMesh> shapes = [];
        bool bends = !detailed && content.Decor.Any(type => type.Solids is { Count: > 0 } && type.Model == reference);
        foreach (GltfMesh mesh in state.GetMeshes())
        {
            if (mesh.Mesh is null)
            {
                continue;
            }

            if (detailed && RenderingServer.GetCurrentRenderingMethod() == "gl_compatibility")
            {
                mesh.Mesh = WithSrgbCorners(mesh.Mesh);
            }
            else if (!detailed)
            {
                mesh.Mesh = keepsShapes ? BoardGrain.Add(mesh.Mesh) : mesh.Mesh;
                mesh.Mesh = bends ? SheetMetal.Refine(mesh.Mesh) : mesh.Mesh;
                mesh.Mesh = FigureSurface.Remember(mesh.Mesh);
                // Parts of a map that wear its materials disappear before a simpler shape would pay off, and dials have to stay round.
                if (mesh.Mesh.GetSurfaceCount() == 0 || mesh.Mesh.GetSurfaceMaterial(0) is not Material first || !content.Materials.ContainsKey(first.ResourceName))
                {
                    AddDistantShapes(mesh.Mesh);
                }
            }

            shapes.Add(mesh.Mesh);
        }

        // Surfaces are still looked up in the shapes as they were, with all walls.
        Dictionary<ImporterMesh, ImporterMesh> uncut = [];
        List<WallCutter.Piece> pieces = [];
        List<(Breach Breach, WallLine[] Lines, Godot.Aabb Bounds)> lines = map is null ? [] : WallCutter.LinesOf(map);
        Godot.Collections.Array<GltfNode> nodes = state.GetNodes();
        List<OldShot> shots = [];
        foreach (IGrouping<int, GltfNode> users in map is null ? [] : nodes.Where(node => node.Mesh >= 0).GroupBy(node => node.Mesh).Where(users => users.Count() == 1))
        {
            GltfMesh mesh = state.GetMeshes()[users.Key];
            if (mesh.Mesh is ImporterMesh shot && OldShots.TakeOut(shot, PlaceOf(users.First()), shots) is ImporterMesh clean)
            {
                mesh.Mesh = clean;
                shapes.Remove(shot);
                shapes.Add(clean);
            }
        }

        // Crates and parasols that can fly away. Before the walls, so that no wall takes a part of them along.
        ThingCutter.Finds? finds = map is { Things.Count: > 0 } ? new ThingCutter.Finds(map) : null;
        foreach (IGrouping<int, GltfNode> users in finds is null ? [] : nodes.Where(node => node.Mesh >= 0).GroupBy(node => node.Mesh).Where(users => users.Count() == 1))
        {
            GltfMesh mesh = state.GetMeshes()[users.Key];
            if (mesh.Mesh is ImporterMesh full && ThingCutter.Cut(full, PlaceOf(users.First()), finds!) is ImporterMesh rest)
            {
                uncut[rest] = full;
                mesh.Mesh = rest;
                shapes.Remove(full);
                shapes.Add(rest);
            }
        }

        Dictionary<int, GltfMesh> loose = finds is null ? [] : ThingCutter.Join(finds).ToDictionary(entry => entry.Key, entry => new GltfMesh { Mesh = entry.Value });
        foreach (IGrouping<int, GltfNode> users in lines.Count == 0 ? [] : nodes.Where(node => node.Mesh >= 0).GroupBy(node => node.Mesh))
        {
            // A shape that is there several times would be open everywhere, so it stays whole.
            GltfMesh mesh = state.GetMeshes()[users.Key];
            if (users.Count() == 1 && mesh.Mesh is ImporterMesh whole && WallCutter.Cut(whole, PlaceOf(users.First()), lines, pieces) is ImporterMesh cut)
            {
                uncut[cut] = uncut.GetValueOrDefault(whole, whole);
                mesh.Mesh = cut;
                shapes.Remove(whole);
                shapes.Add(cut);
            }
        }

        // Glass that can break is drawn by itself.
        IReadOnlyList<MapPane> panes = map?.Panes ?? [];
        GlassCutter.Paint[] paints = [.. panes.Select(_ => new GlassCutter.Paint())];
        List<MapPane> holes = [];
        foreach (IGrouping<int, GltfNode> users in panes.Count == 0 ? [] : nodes.Where(node => node.Mesh >= 0).GroupBy(node => node.Mesh))
        {
            GltfMesh mesh = state.GetMeshes()[users.Key];
            if (users.Count() == 1 && mesh.Mesh is ImporterMesh before && GlassCutter.Cut(before, PlaceOf(users.First()), panes, paints, holes) is ImporterMesh open)
            {
                uncut[open] = uncut.GetValueOrDefault(before, before);
                mesh.Mesh = open;
                shapes.Remove(before);
                shapes.Add(open);
            }
        }

        // Last, because every cut makes new shapes.
        List<(GltfMesh Mesh, Transform3D Place)> single = [.. map is null || !WorldSurface.IsPossible ? [] : nodes.Where(node => node.Mesh >= 0).GroupBy(node => node.Mesh)
            .Where(users => users.Count() == 1 && state.GetMeshes()[users.Key].Mesh is not null).Select(users => (state.GetMeshes()[users.Key], PlaceOf(users.First()))),
            .. loose.Values.Where(_ => WorldSurface.IsPossible).Select(mesh => (mesh, Transform3D.Identity))];
        foreach (Func<IReadOnlyList<(ImporterMesh, Transform3D)>, Dictionary<ImporterMesh, ImporterMesh>> loosen in new[] { CableSurface.Cut, ClothWeights.Add })
        {
            Dictionary<ImporterMesh, ImporterMesh> moving = loosen([.. single.Select(user => (user.Mesh.Mesh, user.Place))]);
            foreach ((GltfMesh mesh, _) in single)
            {
                if (mesh.Mesh is ImporterMesh stiff && moving.TryGetValue(stiff, out ImporterMesh? swaying))
                {
                    mesh.Mesh = swaying;
                    if (shapes.Remove(stiff))
                    {
                        uncut[swaying] = uncut.GetValueOrDefault(stiff, stiff);
                        shapes.Add(swaying);
                    }
                }
            }
        }

        List<ArrayMesh> casters = map is null ? [] : LampCasters.Create(nodes.Where(node => node.Mesh >= 0 && state.GetMeshes()[node.Mesh].Mesh is not null).Select(node => (state.GetMeshes()[node.Mesh].Mesh, PlaceOf(node))), map.Light.Lamps);
        if (document.GenerateScene(state) is not Node3D model)
        {
            GD.PushWarning($"{reference}: {error}");
            return null;
        }

        // Pots and jugs show every corner of their outline, so the simpler shapes of things that stand around come later than for everything else.
        foreach (MeshInstance3D thing in !detailed && content.Decor.Any(type => type.Model == reference) ? FindAll<MeshInstance3D>(model) : [])
        {
            thing.LodBias = 2;
        }

        foreach (MeshInstance3D large in map is null ? [] : FindAll<MeshInstance3D>(model))
        {
            large.Layers = WorldView.MovingLayer;
            // The sun never gets there, so its shadow would only fall where there is one already. Lamps have shapes of their own, see LampCasters.
            if (large.Name.ToString().EndsWith("_shade", StringComparison.Ordinal))
            {
                large.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
            }
            else if (large.Name.ToString().EndsWith("_roof", StringComparison.Ordinal))
            {
                LiftShadow(large, map!.Light);
            }
        }

        foreach (StandardMaterial3D material in state.GetMaterials().OfType<StandardMaterial3D>())
        {
            if (map is null && !standsAround)
            {
                // Weapons, arms and figures. The own ones have this anyway, and another filter would be a second set of programs for all of them.
                material.TextureFilter = CloseUp.Filter;
            }

            ShaderPrograms.Note(material, reference);
        }

        SharePictures(state);
        AddMipmaps(state);
        foreach (StandardMaterial3D material in state.GetMaterials().OfType<StandardMaterial3D>())
        {
            PlainSurface.Follow(material);
        }

        List<ModelPart> parts = [];
        foreach (GltfNode node in keepsShapes ? nodes.Where(node => node.Mesh >= 0) : [])
        {
            if (state.GetMeshes()[node.Mesh].Mesh is ImporterMesh shape)
            {
                parts.AddRange(Enumerable.Range(0, shape.GetSurfaceCount()).Where(index => shape.GetSurfacePrimitiveType(index) == Mesh.PrimitiveType.Triangles)
                    .Select(index => new ModelPart(new ShardCutter.Source(shape.GetSurfaceArrays(index), PlaceOf(node)), shape.GetSurfaceMaterial(index))));
            }
        }

        if ((map is not null || standsAround) && RayLight.IsPossible)
        {
            foreach (ImporterMesh shape in state.GetMeshes().Select(mesh => mesh.Mesh).Concat(loose.Values.Select(mesh => mesh.Mesh)).OfType<ImporterMesh>())
            {
                RayScene.Keep(shape.GetMesh(), shape.GetSurfaceArrays);
            }
        }

        return new ReadModelResult(model, detailed ? shapes.DistinctBy(shape => shape.GetMesh().GetInstanceId()).ToDictionary(shape => shape.GetMesh().GetInstanceId(), shape => uncut.GetValueOrDefault(shape, shape)) : [], pieces, paints, holes, casters, parts, shots, loose.ToDictionary(entry => entry.Key, entry => entry.Value.Mesh.GetMesh()));

        Transform3D PlaceOf(GltfNode node)
        {
            Transform3D place = node.Xform;
            for (int parent = node.Parent; parent >= 0; parent = nodes[parent].Parent)
            {
                place = nodes[parent].Xform * place;
            }

            return place;
        }
    }

    /// <summary>
    /// The engine looks for shadows a bit away from a surface, so beams right below a thin roof get stripes of sun. The shadow of such a
    /// roof comes from higher up, moved exactly towards the sun, so it falls where it always did.
    /// </summary>
    private static void LiftShadow(MeshInstance3D roof, MapLight light)
    {
        const float lift = 0.5f;
        Vector3 toSun = Basis.FromEuler(new Vector3(-Mathf.DegToRad(light.SunHeight), Mathf.DegToRad(light.SunYaw), 0)).Z;
        roof.AddChild(new MeshInstance3D
        {
            Mesh = roof.Mesh, Position = toSun * lift, Layers = roof.Layers,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.ShadowsOnly, GIMode = GeometryInstance3D.GIModeEnum.Disabled,
        });
    }

    /// <summary>
    /// Simpler shapes of heavy models. The engine takes them as soon as the difference is smaller than a pixel, so nobody sees a
    /// change, and nothing has to be faded. Disguised players use the same models as real things and cannot be told apart by it.
    /// </summary>
    private static void AddDistantShapes(ImporterMesh shape)
    {
        const int enough = 1500;
        const float mergedAngle = 60;
        if (shape.GetBlendShapeCount() == 0 && Enumerable.Range(0, shape.GetSurfaceCount()).Sum(index => IndexCountOf(shape.GetSurfaceArrays(index))) >= enough * 3)
        {
            shape.GenerateLods(mergedAngle, 0, []);
        }
    }

    private static int IndexCountOf(Godot.Collections.Array arrays) => arrays.Count > 0 && arrays[(int)Mesh.ArrayType.Index].VariantType == Variant.Type.PackedInt32Array
        ? arrays[(int)Mesh.ArrayType.Index].AsInt32Array().Length : 0;

    /// <param name="Shapes">Only for maps: the shapes as they were read, by the instance id of the finished one.</param>
    /// <param name="Pieces">What was cut out of them.</param>
    /// <param name="Glass">Colors of the glass that can break.</param>
    /// <param name="Casters">Only for the shadows of lamps in rooms.</param>
    /// <param name="Parts">Only if somebody has asked for them.</param>
    /// <param name="Things">The crates and parasols of a map, by their number.</param>
    private sealed record ReadModelResult(Node3D Root, Dictionary<ulong, ImporterMesh> Shapes, List<WallCutter.Piece> Pieces, GlassCutter.Paint[] Glass, List<MapPane> Holes, List<ArrayMesh> Casters, List<ModelPart> Parts, List<OldShot> Shots, Dictionary<int, ArrayMesh> Things)
    {
        public Godot.Collections.Array ArraysOf(ArrayMesh shape, int index) =>
            Shapes.TryGetValue(shape.GetInstanceId(), out ImporterMesh? source) ? source.GetSurfaceArrays(index) : shape.SurfaceGetArrays(index);
    }

    /// <summary>Pictures that several models have in common, such as those of the gloves. Models are read by several threads.</summary>
    private readonly ConcurrentDictionary<string, Lazy<Texture2D?>> m_Shared = [];
    private readonly ThreadShared m_SharedHeld = new();

    /// <summary>
    /// A picture in a model whose name is a file of a mod, such as "base:assets/characters/gloves_albedo.ktx2", only stands for that file.
    /// So it is on the disk and on the graphics card once, no matter how many models use it, and it can be compressed.
    /// </summary>
    private void SharePictures(GltfState state)
    {
        Godot.Collections.Array images = state.Json.TryGetValue("images", out Variant list) ? list.AsGodotArray() : [];
        Godot.Collections.Array<Texture2D> textures = state.GetImages();
        Dictionary<Texture2D, Texture2D> large = [];
        for (int i = 0; i < Math.Min(images.Count, textures.Count); i++)
        {
            string name = images[i].AsGodotDictionary().TryGetValue("name", out Variant text) ? text.AsString() : "";
            if (content.Exists(name) && m_Shared.GetOrAdd(name, file => new Lazy<Texture2D?>(() => ReadTexture(file) is Texture2D read ? m_SharedHeld.Hold(read) : null)).Value is Texture2D picture)
            {
                large[textures[i]] = picture;
            }
        }

        foreach (StandardMaterial3D material in large.Count == 0 ? [] : state.GetMaterials().OfType<StandardMaterial3D>())
        {
            material.AlbedoTexture = Larger(material.AlbedoTexture);
            material.NormalTexture = Larger(material.NormalTexture);
            material.AOTexture = Larger(material.AOTexture);
            material.RoughnessTexture = Larger(material.RoughnessTexture);
            material.MetallicTexture = Larger(material.MetallicTexture);
        }

        Texture2D? Larger(Texture2D? small) => small is null ? null : large.GetValueOrDefault(small, small);
    }

    /// <summary>
    /// The engine only creates them for imported files, not for those loaded while the game is running. The pictures are read from the
    /// file once more, because fetching them back from the graphics card would make it wait, and the screen with it.
    /// </summary>
    private void AddMipmaps(GltfState state)
    {
        Godot.Collections.Array<Texture2D> textures = state.GetImages();
        for (int i = 0; i < textures.Count; i++)
        {
            if (textures[i] is ImageTexture picture && !picture.HasMipmaps() && (ReadImage(state, i) ?? picture.GetImage()) is Image image && !image.IsCompressed())
            {
                if (!image.HasMipmaps())
                {
                    image.GenerateMipmaps();
                }

                picture.SetImage(TextureLevel < 2 ? WithoutLargeSteps(image, 2 - TextureLevel) : image);
            }
        }
    }

    /// <summary>One of the pictures inside the file, or null if it is stored in an unusual way.</summary>
    private static Image? ReadImage(GltfState state, int index)
    {
        Godot.Collections.Array images = state.Json.TryGetValue("images", out Variant list) ? list.AsGodotArray() : [];
        if (index >= images.Count || !images[index].AsGodotDictionary().TryGetValue("bufferView", out Variant number) || number.AsInt32() >= state.GetBufferViews().Count)
        {
            return null;
        }

        byte[] data = state.GetBufferViews()[number.AsInt32()].LoadBufferViewData(state);
        var image = new Image();
        Error error = data is [0x89, (byte)'P', ..] ? image.LoadPngFromBuffer(data) : data is [0xFF, 0xD8, ..] ? image.LoadJpgFromBuffer(data) : Error.FileUnrecognized;
        return error == Error.Ok ? image : null;
    }

    /// <summary>The content of a small file, or null if the mod has none.</summary>
    public string? ReadText(string reference)
    {
        if (!m_Texts.TryGetValue(reference, out string? text))
        {
            text = content.Exists(reference) && Read(reference) is byte[] data ? System.Text.Encoding.UTF8.GetString(data) : null;
            m_Texts[reference] = text;
        }

        return text;
    }

    private byte[]? Read(string reference)
    {
        try
        {
            return File.ReadAllBytes(content.Locate(reference));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ModException or KeyNotFoundException or ArgumentException)
        {
            GD.PushWarning($"{reference}: {exception.Message}");
            return null;
        }
    }
}
