namespace SubnetZero.Core;

/// <summary>
/// How steps and landings sound. Finer than <see cref="SurfaceKind"/>, because paving, asphalt and gravel break
/// alike under a bullet but not under a boot.
/// </summary>
public enum StepKind : byte
{
    Concrete,
    Asphalt,
    Stone,
    Gravel,
    Earth,
    Mud,
    Leaves,
    Sand,
    Snow,
    Grass,
    Wood,
    Metal,
    Tiles,
    Plastic,

    /// <summary>Up to the knees.</summary>
    Water,

    /// <summary>Wading up to the chest.</summary>
    Deep,
}

public static class StepKinds
{
    /// <summary>Water that is deeper than this above the feet sounds different and slows down.</summary>
    public const float DeepWater = 0.5f;

    /// <summary>In deeper water nobody walks any more.</summary>
    public const float Swimming = PlayerState.SwimDepth;

    /// <summary>For materials that do not say it themselves.</summary>
    public static StepKind Of(SurfaceKind kind) => kind switch
    {
        SurfaceKind.Wood => StepKind.Wood,
        SurfaceKind.Metal => StepKind.Metal,
        SurfaceKind.Sand => StepKind.Sand,
        SurfaceKind.Grass => StepKind.Grass,
        // Glass on the ground is a pane in a frame, that sounds like tiles.
        SurfaceKind.Tiles or SurfaceKind.Glass => StepKind.Tiles,
        SurfaceKind.Water => StepKind.Water,
        SurfaceKind.Plastic => StepKind.Plastic,
        _ => StepKind.Concrete,
    };
}
