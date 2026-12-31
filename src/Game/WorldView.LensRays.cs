using Godot;
using SubnetZero.Core;

namespace SubnetZero.Game;

/// <summary>
/// Light of real rays in the glass of a scope. What the rays find out for the screen does not help there: in the middle of it stands the
/// scope itself. The picture in the glass is small, so that few more rays are needed.
/// </summary>
public sealed partial class WorldView
{
    private RayLight? m_LensRays;
    private readonly Texture2Drd m_LensLightPicture = new();
    private readonly Texture2Drd m_LensMirrorPicture = new();
    private Vector2I m_LensRaySize;
    private Vector4 m_LensRayShares;

    private void UpdateLensRays()
    {
        // Long before anybody aims, so that nobody waits for it then.
        if (m_LensRays is null && m_RayShares.Z > 0 && m_Graphics[GraphicsParts.Scopes] > 0)
        {
            m_LensRays = new RayLight(m_Rays);
            if (m_LensRays.Prepare())
            {
                m_SightGlass.SetEffects([m_LensRays, m_LensRays.Memory]);
            }
        }

        bool isOn = m_RayShares.Z > 0 && m_LensRays is not null && m_SightGlass.IsDrawn;
        if (!isOn)
        {
            if (m_LensRays is not null)
            {
                m_LensRays.Enabled = m_LensRays.Memory.Enabled = false;
            }

            ShareLensRays(default);
            return;
        }

        if (!m_LensRays!.Prepare())
        {
            return;
        }

        if (m_SightGlass.PictureSize != m_LensRaySize)
        {
            LeaveLensPictures();
            m_LensRaySize = m_SightGlass.PictureSize;
            m_LensRays.Restart();
            m_LensRays.Results = (m_LensRays.CreateResult(m_LensRaySize), m_LensRays.CreateResult(m_LensRaySize));
            (m_LensLightPicture.TextureRdRid, m_LensMirrorPicture.TextureRdRid) = m_LensRays.Results;
            RenderingServer.GlobalShaderParameterSet(RayLight.LensLightName, m_LensLightPicture);
            RenderingServer.GlobalShaderParameterSet(RayLight.LensMirrorName, m_LensMirrorPicture);
        }

        if (!m_LensRays.Enabled)
        {
            m_LensRays.Restart();
            m_LensRays.Enabled = m_LensRays.Memory.Enabled = true;
        }

        // While a map is loaded there are no rays here either.
        m_LensRays.IsHeld = m_Rays.IsHeld;
        if (m_LensRays.IsHeld)
        {
            m_LensRays.Restart();
        }

        ShareLensRays(m_LensRays.HasResult ? new Vector4(m_LensRaySize.X, m_LensRaySize.Y, m_RayShares.Z, m_RayShares.W) : default);
    }

    private void ShareLensRays(Vector4 shares)
    {
        if (m_LensRayShares != shares)
        {
            m_LensRayShares = shares;
            RenderingServer.GlobalShaderParameterSet(RayLight.LensSizeName, shares);
        }
    }

    /// <summary>Gives back what they need on the graphics card, together with the rays of the screen.</summary>
    private void PutLensRaysAway()
    {
        ShareLensRays(default);
        LeaveLensPictures();
        (m_LensLightPicture.TextureRdRid, m_LensMirrorPicture.TextureRdRid) = (default, default);
        m_LensRaySize = default;
        m_LensRays?.Rest();
    }

    private void LeaveLensPictures()
    {
        if (m_LensRays is null)
        {
            return;
        }

        foreach (Rid old in (Rid[])[m_LensRays.Results.Light, m_LensRays.Results.Mirror])
        {
            if (old.IsValid)
            {
                m_OldRayPictures.Add((old, 3));
            }
        }
    }

    /// <summary>Before the rays of the screen, whose programs it uses.</summary>
    private void ReleaseLensRays()
    {
        PutLensRaysAway();
        m_SightGlass.SetEffects([]);
        m_LensRays?.Release();
    }
}
