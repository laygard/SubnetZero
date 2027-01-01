using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Godot;
using SubnetZero.Core;
using SubnetZero.ModApi;

namespace SubnetZero.Game;

/// <summary>Loading in the background. Only the last step of each file, taking it over, belongs to the main thread.</summary>
public sealed partial class ModAssets
{
    /// <summary>A small file takes time, too.</summary>
    private const double WeightPerFile = 60_000;

    /// <summary>The model of a map with everything that is calculated from it. There is only one, it is not copied.</summary>
    /// <param name="Lamps">Parts that shine at night, and windows that may.</param>
    /// <param name="Walls">The parts of the model that can break.</param>
    /// <param name="Glass">One for each of <see cref="GameMap.Panes"/>, or none without a model.</param>
    /// <param name="Things">Crates and parasols that can fly away, by their number in <see cref="GameMap.Things"/> and in the space of the map.</param>
    /// <param name="Cover">Where rain is held back.</param>
    /// <param name="Casters">Walls and ceilings once more, only for the shadows of lamps in rooms.</param>
    public sealed record MapModel(Node3D? Root, SurfaceMap Surfaces, IReadOnlyList<Core.Aabb> Lamps, IReadOnlyList<Core.Aabb> Windows, WallCutter.Parts Walls, GlassCutter.Paint[] Glass, IReadOnlyList<MapPane> Holes, IReadOnlyList<ArrayMesh> Casters, RainCover Cover, IReadOnlyList<OldShot> Shots, IReadOnlyDictionary<int, ArrayMesh> Things, Undergrowth.Plan? Growth);

    /// <summary>All models that are not there yet.</summary>
    /// <param name="prepare">As in <see cref="CreateModel"/>, but it runs in the background.</param>
    /// <param name="keepsShapes">For things that break into parts later, see <see cref="SourcesOf"/>.</param>
    /// <param name="standsAround">Whether it belongs to the map, so that rays have to know its shape. Weapons and players do without.</param>
    public IEnumerable<LoadWork> ModelWork(IEnumerable<string?> references, Action<Node3D>? prepare = null, bool keepsShapes = false, bool standsAround = true) =>
        references.OfType<string>().Where(reference => reference.Length > 0 && !m_Models.ContainsKey(reference)).Distinct().Select(reference => new LoadWork(WeightOf(reference), () =>
        {
            ReadModelResult? read = ReadModel(reference, detailed: false, keepsShapes: keepsShapes, standsAround: standsAround);
            Node3D? model = read?.Root;
            if (model is not null)
            {
                prepare?.Invoke(model);
            }

            return new LoadResult(
                () =>
                {
                    if (!m_Models.TryAdd(reference, model))
                    {
                        model?.QueueFree();
                    }

                    if (keepsShapes && read is not null)
                    {
                        m_Parts[reference] = read.Parts;
                    }
                },
                () => Throw(model));
        }));

    /// <summary>The model of a map. Its shapes stay exactly as they are, because walls have to stay where the collision is.</summary>
    public LoadWork MapWork(GameMap map, Action<MapModel> done) => new(map.Model is null ? WeightPerFile : WeightOf(map.Model), () =>
    {
        ReadModelResult? read = string.IsNullOrEmpty(map.Model) ? null : ReadModel(map.Model, detailed: true, map);
        RainCover cover = RainCover.Of(map);
        System.Threading.Tasks.Task<Undergrowth.Plan?> growth = System.Threading.Tasks.Task.Run(() => Undergrowth.PlanFor(map, cover));
        var model = new MapModel(read?.Root, SurfacesOf(map, read, cover), read is null ? [] : PartsOf(read, "lamp"), read is null ? [] : PartsOf(read, "window"),
            WallCutter.Parts.None, read?.Glass ?? [], read?.Holes ?? [], read?.Casters ?? [], cover, read?.Shots ?? [], read?.Things ?? [], growth.Result);
        // Only now, everything before looks at the whole walls.
        model = read is null || map.Breaches.Count == 0 ? model : model with { Walls = WallCutter.AddRings(read.Root, map, read.Pieces, content.Materials.ContainsKey) };
        return new LoadResult(() => done(model), () => Throw(model.Root));
    });

    /// <summary>Places all blades of grass of a map, or does nothing.</summary>
    public IEnumerable<LoadWork> LawnWork(GameMap map, Action<List<(Vector2I Chunk, float[] Clumps)>> done) => map.Lawn is not MapLawn lawn || !GrassField.IsPossible ? [] :
    [
        new LoadWork(WeightOf(lawn.Picture), () =>
        {
            Image? plan = ReadImage(lawn.Picture);
            List<(Vector2I, float[])> sown = plan is null || plan.GetWidth() != plan.GetHeight() * 2 ? [] : GrassField.Sow(lawn, plan, new Vector2(map.EdgeMax.X + 2, map.EdgeMax.Z + 2));
            return new LoadResult(() => done(sown));
        }),
    ];

    public GrassField Grass(MapLawn lawn, List<(Vector2I Chunk, float[] Clumps)> sown) => GrassField.Create(sown, Texture(content.Materials[lawn.Look].Albedo));

    public MultiMeshInstance3D Forest(MapForest forest) => FarTrees.Create(forest, Texture(content.Materials[forest.Look].Albedo), Texture(content.Materials[forest.Look].Normal));

    /// <summary>All pictures for the walls and grounds of a map.</summary>
    public IEnumerable<LoadWork> TextureWork(GameMap map)
    {
        IEnumerable<string> names = map.Boxes.Where(box => box.Visible).Select(box => box.Material).Concat(MaterialNamesOf(map.Model))
            .Concat(map.Breaches.Count == 0 ? [] : WallBreaks.MaterialNames).SelectMany(name => name == PaintedSurface.Name ? [name, Bricks] : (string[])[name])
            .Select(map.LookOf).Concat(map.Overlays.Select(overlay => overlay.Look)).Concat(GrassField.IsPossible && map.Lawn is MapLawn lawn ? [lawn.Look] : []).Concat(map.Forest is MapForest forest ? [forest.Look] : []).Distinct();
        names = names.Concat(names.Select(name => content.Materials.GetValueOrDefault(name)?.Worn).OfType<string>()).Distinct();
        IEnumerable<string?> pictures = names.Select(name => content.Materials.GetValueOrDefault(name)).OfType<MaterialInfo>()
            .SelectMany(info => new[] { info.Albedo, info.Normal, info.Orm, WorldSurface.IsPossible ? info.Height : null });
        return pictures.Append(map.Light.Sky).OfType<string>().Distinct().Where(reference => !m_Textures.ContainsKey(reference)).Select(reference => new LoadWork(WeightOf(reference), () =>
        {
            Texture2D? texture = ReadTexture(reference, whole: reference == map.Light.Sky);
            return new LoadResult(() => m_Textures.TryAdd(reference, texture));
        }));
    }

    /// <summary>The first part of the file lists them, so the large rest does not have to be read for that.</summary>
    private IReadOnlyList<string> MaterialNamesOf(string? model)
    {
        if (string.IsNullOrEmpty(model) || !content.Exists(model))
        {
            return [];
        }

        try
        {
            using FileStream file = File.OpenRead(content.Locate(model));
            using var reader = new BinaryReader(file);
            const uint magic = 0x46546C67;
            const uint json = 0x4E4F534A;
            if (reader.ReadUInt32() != magic)
            {
                return [];
            }

            file.Position = 12;
            uint length = reader.ReadUInt32();
            if (reader.ReadUInt32() != json || length > file.Length)
            {
                return [];
            }

            using JsonDocument document = JsonDocument.Parse(reader.ReadBytes((int)length));
            return !document.RootElement.TryGetProperty("materials", out JsonElement materials) ? []
                : [.. materials.EnumerateArray().Select(material => material.TryGetProperty("name", out JsonElement name) ? name.GetString() : null).OfType<string>()];
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException)
        {
            // Whoever reads the whole model reports it. The pictures are loaded later then.
            return [];
        }
    }

    private double WeightOf(string reference)
    {
        try
        {
            return WeightPerFile + (content.Exists(reference) ? new FileInfo(content.Locate(reference)).Length : 0);
        }
        catch (IOException)
        {
            return WeightPerFile;
        }
    }

    private static void Throw(Node? model) => model?.CallDeferred(GodotObject.MethodName.Free);
}
