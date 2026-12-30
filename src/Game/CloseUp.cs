using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace SubnetZero.Game;

/// <summary>
/// The large pictures of one model: color, structure and shine. Only the weapon in the own hands and the arms that hold it are close enough to need them.
/// Reading takes too long for one frame, so it happens in the background, and the model keeps its small pictures until then.
/// </summary>
public sealed class CloseUp
{
    private readonly Task<Image?[]> m_Reading;
    private readonly List<Texture2D?> m_Textures = [];

    /// <param name="files">Albedo, normal, orm.</param>
    public CloseUp(IReadOnlyList<string> files) => m_Reading = BackgroundWork.Start(() => files.Select((file, index) => Read(file, isNormal: index == 1)).ToArray());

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

    private static Image? Read(string file, bool isNormal)
    {
        try
        {
            var image = new Image();
            if (image.LoadJpgFromBuffer(File.ReadAllBytes(file)) != Error.Ok)
            {
                return null;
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
