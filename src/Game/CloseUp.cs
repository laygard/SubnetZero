using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Godot;
using Godot.NativeInterop;
using SubnetZero.Core;

namespace SubnetZero.Game;

/// <summary>
/// The large pictures of one model: color, structure and shine. Only the weapon in the own hands and the arms that hold it are close enough to need them.
/// Reading takes too long for one frame, so it happens in the background, and the model keeps its small pictures until then.
/// </summary>
public sealed class CloseUp : IDisposable
{
    /// <summary>For what somebody holds. It is mostly seen from behind at a flat angle.</summary>
    public const BaseMaterial3D.TextureFilterEnum Filter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic;

    private const int LargestPlain = 2048;
    private const int MostThreads = 8;

    /// <summary>Lines of points that one thread packs in one go. Blocks are four points high.</summary>
    private const int BandHeight = 64;

    /// <summary>The game itself and often a server need the other half of the processor.</summary>
    private static readonly ParallelOptions m_Threads = new() { MaxDegreeOfParallelism = Math.Clamp(System.Environment.ProcessorCount / 2, 1, MostThreads) };

    /// <summary>One model after the other: together they would need the memory and the processor several times.</summary>
    private static readonly object m_OneByOne = new();

    private readonly Task<Image?[]> m_Reading;
    private readonly List<Texture2D?> m_Textures = [];
    private volatile bool m_Unwanted;

    private bool IsNeeded => !m_Unwanted && !BackgroundWork.IsStopping;

    /// <param name="files">Albedo, normal, orm.</param>
    public CloseUp(IReadOnlyList<string> files)
    {
        // Older graphics cards cannot read packed pictures.
        bool packs = RenderingServer.HasOsFeature("bptc") && RenderingServer.HasOsFeature("rgtc");
        m_Reading = BackgroundWork.Start(() =>
        {
            var images = new Image?[files.Count];
            lock (m_OneByOne)
            {
                if (IsNeeded)
                {
                    Parallel.For(0, files.Count, m_Threads, index => images[index] = Read(files[index], index == 1, packs));
                    if (packs)
                    {
                        Pack(images);
                    }
                }
            }

            return images;
        });
    }

    /// <summary>One step per frame, because each picture also has to travel to the graphics card. True as soon as all are there.</summary>
    public bool Advance()
    {
        if (m_Unwanted)
        {
            return true;
        }

        if (!m_Reading.IsCompletedSuccessfully)
        {
            return false;
        }

        Image?[] images = m_Reading.Result;
        if (m_Textures.Count < images.Length)
        {
            Image? image = images[m_Textures.Count];
            m_Textures.Add(image is null ? null : ImageTexture.CreateFromImage(image));
            image?.Dispose();
        }

        return m_Textures.Count == images.Length;
    }

    /// <summary>Replaces the small pictures of this one copy. Whatever a skin has changed stays as it is.</summary>
    public void Dress(Node3D model)
    {
        if (m_Unwanted)
        {
            return;
        }

        var copies = new Dictionary<ulong, StandardMaterial3D>();
        ModAssets.ForEachSurface(model, (mesh, index, _, original) =>
        {
            if (original is null || (mesh.GetSurfaceOverrideMaterial(index) ?? original) is not StandardMaterial3D shown)
            {
                return;
            }

            if (!copies.TryGetValue(shown.GetInstanceId(), out StandardMaterial3D? copy))
            {
                if (original.AlbedoTexture?.GetWidth() >= m_Textures[0]?.GetWidth())
                {
                    // A sleeve with a large picture of its own.
                    return;
                }

                copies[shown.GetInstanceId()] = copy = Sharpen(shown);
                copy.AlbedoTexture = Larger(shown.AlbedoTexture, original.AlbedoTexture, 0);
                copy.NormalTexture = Larger(shown.NormalTexture, original.NormalTexture, 1);
                copy.AOTexture = Larger(shown.AOTexture, original.AOTexture, 2);
                copy.RoughnessTexture = Larger(shown.RoughnessTexture, original.RoughnessTexture, 2);
                copy.MetallicTexture = Larger(shown.MetallicTexture, original.MetallicTexture, 2);
            }

            mesh.SetSurfaceOverrideMaterial(index, copy);
        });
    }

    /// <summary>A copy for something right in front of the eyes. It is mostly seen from behind at a flat angle, where letters would blur otherwise.</summary>
    public static StandardMaterial3D Sharpen(StandardMaterial3D material)
    {
        var copy = (StandardMaterial3D)material.Duplicate();
        copy.TextureFilter = Filter;
        PlainSurface.Follow(copy);
        return copy;
    }

    /// <summary>Gives the memory back at once. A model that still wears the pictures keeps them.</summary>
    public void Dispose()
    {
        m_Unwanted = true;
        m_Textures.ForEach(texture => texture?.Dispose());
        // Also what was read and never got to the graphics card.
        m_Reading.ContinueWith(done => Array.ForEach(done.Result, image => image?.Dispose()), TaskContinuationOptions.OnlyOnRanToCompletion);
    }

    private Texture2D? Larger(Texture2D? shown, Texture2D? original, int kind) => shown is not null && shown == original ? m_Textures[kind] ?? shown : shown;

    /// <summary>
    /// The same pictures in a quarter of the memory of the graphics card. Reads them where the engine keeps them and writes into memory that is given back at
    /// once: with arrays every weapon left 250 MB behind until the next garbage collection.
    /// </summary>
    private unsafe void Pack(Image?[] images)
    {
        var plain = new Variant[images.Length];
        nint[] packed = new nint[images.Length];
        int[] sizes = new int[images.Length];
        var bands = new List<(nint From, int Width, int Height, nint To, bool IsNormal)>();
        try
        {
            for (int i = 0; i < images.Length; i++)
            {
                if (images[i] is not Image image)
                {
                    continue;
                }

                int width = image.GetWidth(), height = image.GetHeight(), levels = image.GetMipmapCount() + 1;
                for (int level = 0; level < levels; level++)
                {
                    sizes[i] += PictureBlocks.SizeOf(Math.Max(1, width >> level), Math.Max(1, height >> level));
                }

                // As a variant it stays with the engine, Image.GetData() would copy it.
                plain[i] = image.Call(Image.MethodName.GetData);
                using godot_variant shared = plain[i].CopyNativeVariant();
                using godot_packed_byte_array points = NativeFuncs.godotsharp_variant_as_packed_byte_array(shared);
                packed[i] = (nint)NativeMemory.Alloc((nuint)sizes[i]);
                nint to = packed[i];
                for (int level = 0; level < levels; level++)
                {
                    int w = Math.Max(1, width >> level), h = Math.Max(1, height >> level);
                    nint from = (nint)points.Buffer + (nint)image.GetMipmapOffset(level);
                    for (int y = 0; y < h; y += BandHeight)
                    {
                        int high = Math.Min(BandHeight, h - y);
                        bands.Add((from + ((nint)y * w * 3), w, high, to, i == 1));
                        to += PictureBlocks.SizeOf(w, high);
                    }
                }
            }

            Parallel.ForEach(bands, m_Threads, (band, loop) =>
            {
                if (!IsNeeded)
                {
                    // Nobody will see these pictures, so it does not matter that they are not complete.
                    loop.Stop();
                    return;
                }

                PictureBlocks.Pack(
                    new ReadOnlySpan<byte>((void*)band.From, band.Width * band.Height * 3), band.Width, band.Height,
                    new Span<byte>((void*)band.To, PictureBlocks.SizeOf(band.Width, band.Height)), band.IsNormal);
            });
            for (int i = 0; i < images.Length; i++)
            {
                if (images[i] is Image image)
                {
                    images[i] = Image.CreateFromData(image.GetWidth(), image.GetHeight(), true, i == 1 ? Image.Format.RgtcRg : Image.Format.BptcRgba, new ReadOnlySpan<byte>((void*)packed[i], sizes[i]));
                    image.Dispose();
                }
            }
        }
        finally
        {
            for (int i = 0; i < images.Length; i++)
            {
                plain[i].Dispose();
                NativeMemory.Free((void*)packed[i]);
            }
        }
    }

    private static Image? Read(string file, bool isNormal, bool packs)
    {
        try
        {
            var image = new Image();
            if (image.LoadJpgFromBuffer(File.ReadAllBytes(file)) != Error.Ok)
            {
                return null;
            }

            // Without packing the largest pictures would need more memory than they are worth.
            if (!packs && image.GetWidth() > LargestPlain)
            {
                image.Resize(LargestPlain, LargestPlain, Image.Interpolation.Trilinear);
            }

            if (packs && image.GetFormat() != Image.Format.Rgb8)
            {
                image.Convert(Image.Format.Rgb8);
            }

            image.GenerateMipmaps(isNormal);
            return image;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
