using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Godot;
using SubnetZero.Core;

namespace SubnetZero.Game;

/// <summary>
/// The large pictures of one model: color, structure and shine. Only the weapon in the own hands and the arms that hold it are close enough to need them.
/// Reading takes too long for one frame, so it happens in the background, and the model keeps its small pictures until then.
/// </summary>
public sealed class CloseUp
{
    private const int LargestPlain = 2048;

    private readonly Task<Image?[]> m_Reading;
    private readonly List<Texture2D?> m_Textures = [];

    /// <param name="files">Albedo, normal, orm.</param>
    public CloseUp(IReadOnlyList<string> files)
    {
        // Older graphics cards cannot read packed pictures.
        bool packs = RenderingServer.HasOsFeature("bptc") && RenderingServer.HasOsFeature("rgtc");
        m_Reading = BackgroundWork.Start(() =>
        {
            var images = new Image?[files.Count];
            // Packing takes about half a second for each of them.
            Parallel.For(0, files.Count, index => images[index] = Read(files[index], index == 1, packs));
            return images;
        });
    }

    /// <summary>One step per frame, because each picture also has to travel to the graphics card. True as soon as all are there.</summary>
    public bool Advance()
    {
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
        var copies = new Dictionary<ulong, StandardMaterial3D>();
        ModAssets.ForEachSurface(model, (mesh, index, _, original) =>
        {
            if (original is null || (mesh.GetSurfaceOverrideMaterial(index) ?? original) is not StandardMaterial3D shown)
            {
                return;
            }

            if (!copies.TryGetValue(shown.GetInstanceId(), out StandardMaterial3D? copy))
            {
                copies[shown.GetInstanceId()] = copy = (StandardMaterial3D)shown.Duplicate();
                if (original.AlbedoTexture?.GetWidth() >= m_Textures[0]?.GetWidth())
                {
                    // A sleeve with a large picture of its own.
                    return;
                }

                // Mostly seen from behind at a flat angle, where letters would blur otherwise.
                copy.TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic;
                copy.AlbedoTexture = Larger(shown.AlbedoTexture, original.AlbedoTexture, 0);
                copy.NormalTexture = Larger(shown.NormalTexture, original.NormalTexture, 1);
                copy.AOTexture = Larger(shown.AOTexture, original.AOTexture, 2);
                copy.RoughnessTexture = Larger(shown.RoughnessTexture, original.RoughnessTexture, 2);
                copy.MetallicTexture = Larger(shown.MetallicTexture, original.MetallicTexture, 2);
            }

            mesh.SetSurfaceOverrideMaterial(index, copy);
        });
    }

    private Texture2D? Larger(Texture2D? shown, Texture2D? original, int kind) => shown is not null && shown == original ? m_Textures[kind] ?? shown : shown;

    /// <summary>The same picture in a quarter of the memory of the graphics card.</summary>
    private static Image Packed(Image image, bool isNormal)
    {
        if (image.GetFormat() != Image.Format.Rgb8)
        {
            image.Convert(Image.Format.Rgb8);
        }

        byte[] plain = image.GetData();
        int width = image.GetWidth(), height = image.GetHeight(), levels = image.GetMipmapCount() + 1;
        int total = 0;
        for (int level = 0; level < levels; level++)
        {
            total += PictureBlocks.SizeOf(Math.Max(1, width >> level), Math.Max(1, height >> level));
        }

        byte[] result = new byte[total];
        int at = 0;
        for (int level = 0; level < levels; level++)
        {
            int w = Math.Max(1, width >> level), h = Math.Max(1, height >> level);
            PictureBlocks.Pack(plain.AsSpan((int)image.GetMipmapOffset(level), w * h * 3), w, h, result.AsSpan(at), isNormal);
            at += PictureBlocks.SizeOf(w, h);
        }

        image.Dispose();
        return Image.CreateFromData(width, height, true, isNormal ? Image.Format.RgtcRg : Image.Format.BptcRgba, result);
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

            image.GenerateMipmaps(isNormal);
            return packs ? Packed(image, isNormal) : image;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
