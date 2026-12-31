using System;
using System.Threading.Tasks;
using SubnetZero.ModApi;
using SubnetZero.Core;

namespace SubnetZero.Game;

/// <summary>Holes, stains and grain are calculated, which takes half a second. That happens once, in the background, while the player is still in the menu.</summary>
public static class SharedPictures
{
    private static Task? m_Task;

    public static Task Prepare() => m_Task ??= BackgroundWork.Start(() =>
    {
        foreach (SurfaceKind kind in Enum.GetValues<SurfaceKind>())
        {
            BreakPictures.Of(kind);
            BreakPictures.SurfaceOf(kind);
            HolePictures.Of(kind);
        }

        _ = MarkPictures.GlassHole;
        WorldSurface.PrepareGrain();
    });
}
