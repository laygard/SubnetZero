using System;
using System.Collections.Generic;
using System.Linq;

namespace SubnetZero.Core;

/// <summary>One part of the picture that can be set by itself. The levels are the numbers of its names, the cheapest one first.</summary>
/// <param name="Id">Name in the file with the settings.</param>
/// <param name="Presets">Level at low, medium, high and ultra quality.</param>
/// <param name="Names">Keys of the names of all levels.</param>
public sealed record GraphicsPart(string Id, int[] Presets, string[] Names)
{
    public string NameKey => $"graphics.{Id}";

    /// <summary>A matter of taste and of the graphics card. What a player has chosen here stays when another quality is chosen.</summary>
    public bool IsFree { get; init; }

    /// <summary>Not possible with the simple renderer for old graphics cards.</summary>
    public bool IsDemanding { get; init; }
}

/// <param name="NameKey">Heading above the entries.</param>
public sealed record GraphicsGroup(string NameKey, GraphicsPart[] Parts);

/// <summary>
/// Everything below the simple choice of a quality. What a player has not changed follows that choice, so both ways can be used.
/// No level may show an enemy that another level hides, such as plants or walls that are missing.
/// </summary>
public static class GraphicsParts
{
    public const int Qualities = 4;

    private const string Off = "common.off";
    private const string Normal = "graphics.normal";
    private const string Fine = "graphics.fine";
    private const string Low = "options.low";
    private const string Medium = "options.medium";
    private const string High = "options.high";
    private const string Ultra = "options.ultra";

    // ---------- Resolution ----------

    public static readonly GraphicsPart Upscaling = new("upscaling", [0, 0, 2, 2], [Off, "graphics.fsr_1", "graphics.fsr_2"]) { IsFree = true, IsDemanding = true };

    /// <summary>See <see cref="ScaleOf"/>.</summary>
    public static readonly GraphicsPart Scale = new("scale", [2, 2, 4, 4], ["graphics.scale_performance", "graphics.scale_balanced", "graphics.scale_quality", "graphics.scale_best", "graphics.scale_native"]) { IsFree = true };

    public static readonly GraphicsPart Sharpness = new("sharpness", [1, 1, 1, 1], ["graphics.soft", Normal, "graphics.sharp"]) { IsFree = true };

    /// <summary>Several samples of each edge below FSR 2, for things thinner than a pixel such as the wires of a fence. With fewer pixels than the screen it does not help.</summary>
    public static readonly GraphicsPart Wires = new("wires", [0, 0, 0, 1], [Off, "graphics.only_msaa_2", "graphics.only_msaa_4"]) { IsFree = true };

    public static readonly GraphicsPart Edges = new("edges", [0, 2, 3, 3], [Off, "graphics.smaa", "graphics.msaa_2", "graphics.msaa_4", "graphics.msaa_8"]);

    // ---------- Shadows and light ----------

    public static readonly GraphicsPart Shadows = new("shadows", [0, 1, 2, 3], [Low, Medium, High, Ultra]);
    public static readonly GraphicsPart ShadowReach = new("shadow_reach", [0, 1, 2, 2], ["graphics.near", Medium, "graphics.far"]);

    /// <summary>Short shadows where things touch the ground, too fine for the shadows of the sun. Off at every quality until they have been seen on all maps.</summary>
    public static readonly GraphicsPart ContactShadows = new("contact_shadows", [0, 0, 0, 0], [Off, "common.on"]) { IsDemanding = true };

    /// <summary>
    /// Lamps in rooms shine with their whole area instead of from one point, at the finest level daylight comes in through the windows as well.
    /// Rooms are as bright as before with it, only in other places.
    /// </summary>
    public static readonly GraphicsPart SoftLamps = new("soft_lamps", [0, 0, 1, 2], [Off, "graphics.lamps", "graphics.lamps_and_windows"]) { IsDemanding = true };

    public static readonly GraphicsPart Corners = new("corners", [0, 1, 1, 2], [Off, Normal, Fine]);
    public static readonly GraphicsPart NearLight = new("near_light", [0, 0, 1, 2], [Off, Normal, Fine]) { IsDemanding = true };
    public static readonly GraphicsPart BouncedLight = new("bounced_light", [0, 0, 1, 2], [Off, Normal, Fine]) { IsDemanding = true };
    public static readonly GraphicsPart Reflections = new("reflections", [0, 0, 1, 2], [Off, Normal, Fine]) { IsDemanding = true };

    /// <summary>A picture of every room for smooth surfaces on maps that lie indoors, instead of the sky. Off at every quality until it has been measured.</summary>
    public static readonly GraphicsPart RoomMirrors = new("room_mirrors", [0, 0, 0, 0], [Off, "common.on"]) { IsDemanding = true };

    /// <summary>
    /// Real rays on the graphics card instead of <see cref="BouncedLight"/>, <see cref="NearLight"/> and <see cref="Corners"/>. The finer
    /// level follows the light over one more wall. Off at every quality until it has been measured.
    /// </summary>
    public static readonly GraphicsPart Rays = new("rays", [0, 0, 0, 0], [Off, Normal, Fine]) { IsFree = true, IsDemanding = true };

    /// <summary>Mirrors of the same rays instead of <see cref="Reflections"/>. They also show what is not in the picture.</summary>
    public static readonly GraphicsPart RayMirrors = new("ray_mirrors", [1, 1, 1, 1], [Off, "common.on"]) { IsFree = true, IsDemanding = true };

    public static readonly GraphicsPart Haze = new("haze", [0, 0, 1, 2], [Off, Normal, Fine]) { IsDemanding = true };
    public static readonly GraphicsPart Glow = new("glow", [0, 1, 1, 1], [Off, "common.on"]);

    // ---------- Sights and blur ----------

    /// <summary>A scope shows its larger picture on the whole screen or only in its glass. The second one draws the world twice while aiming.</summary>
    public static readonly GraphicsPart Scopes = new("scopes", [1, 1, 1, 1], ["graphics.scope_screen", "graphics.scope_glass"]) { IsFree = true };

    /// <summary>Only what is closer to the eye than the sights: the back of the own weapon. Nothing that matters is ever out of focus.</summary>
    public static readonly GraphicsPart AimBlur = new("aim_blur", [0, 0, 1, 1], [Off, "common.on"]) { IsFree = true, IsDemanding = true };

    /// <summary>While looking around. Never the own weapon, and nobody who is followed with the eyes.</summary>
    public static readonly GraphicsPart MotionBlur = new("motion_blur", [0, 0, 1, 1], [Off, "graphics.little", "graphics.strong"]) { IsFree = true, IsDemanding = true };

    // ---------- Details ----------

    public static readonly GraphicsPart Textures = new("textures", [2, 2, 2, 2], [Low, Medium, High]);
    public static readonly GraphicsPart Filter = new("filter", [1, 1, 1, 3], ["graphics.times_2", "graphics.times_4", "graphics.times_8", "graphics.times_16"]);
    public static readonly GraphicsPart Surfaces = new("surfaces", [0, 1, 2, 2], [Low, Medium, High]) { IsDemanding = true };
    /// <summary>Dirt, moss and runs of rain on walls and grounds outside.</summary>
    public static readonly GraphicsPart Aging = new("aging", [0, 1, 1, 1], [Off, "common.on"]) { IsDemanding = true };

    /// <summary>Threads, creases and dust on the clothes of the figures, pores and soft light on their skin.</summary>
    public static readonly GraphicsPart Figures = new("figures", [0, 1, 1, 1], [Off, "common.on"]);

    public static readonly GraphicsPart Grass = new("grass", [0, 1, 2, 2], [Off, "graphics.less", "graphics.full"]) { IsDemanding = true };
    public static readonly GraphicsPart Wind = new("wind", [2, 2, 2, 2], [Off, "graphics.less", "graphics.full"]) { IsFree = true };

    /// <summary>How many drops fall and splash. How far one sees and how wet everything is are the same at every level.</summary>
    public static readonly GraphicsPart Rain = new("rain", [0, 1, 2, 2], ["graphics.less", Normal, "graphics.full"]);

    /// <summary>Whether lightning flickers or glows softly once. Both light up the map as much.</summary>
    public static readonly GraphicsPart Lightning = new("lightning", [1, 1, 1, 1], ["graphics.calm", "graphics.flicker"]) { IsFree = true };

    public static readonly GraphicsPart Shapes = new("shapes", [2, 2, 2, 2], [Low, Medium, High]);
    public static readonly GraphicsPart Film = new("film", [0, 1, 1, 1], [Off, "common.on"]);

    /// <summary>Colors like in a film: warm light, cool shade. A matter of taste, the shade stays within a few percent as bright as it was.</summary>
    public static readonly GraphicsPart Mood = new("mood", [0, 1, 1, 1], [Off, "common.on"]) { IsFree = true };

    public static IReadOnlyList<GraphicsGroup> Groups { get; } =
    [
        new("graphics.group_resolution", [Upscaling, Scale, Sharpness, Wires, Edges]),
        new("graphics.group_light", [Shadows, ShadowReach, ContactShadows, SoftLamps, Corners, NearLight, BouncedLight, Reflections, RoomMirrors, Rays, RayMirrors, Haze, Glow]),
        new("graphics.group_blur", [Scopes, AimBlur, MotionBlur]),
        new("graphics.group_details", [Textures, Filter, Surfaces, Aging, Figures, Grass, Wind, Rain, Lightning, Shapes, Film, Mood]),
    ];

    public static IEnumerable<GraphicsPart> All => Groups.SelectMany(group => group.Parts);

    /// <summary>Share of the lines of the screen that is really calculated. These are the steps AMD recommends.</summary>
    public static float ScaleOf(int level) => level switch { 0 => 0.5f, 1 => 0.59f, 2 => 0.67f, 3 => 0.77f, _ => 1 };
}

/// <summary>The quality together with everything that was changed by hand.</summary>
/// <param name="Changes">Levels by the id of the part. What is missing follows the quality.</param>
public sealed record GraphicsChoice(int Quality, IReadOnlyDictionary<string, int> Changes)
{
    /// <summary>One of the four qualities as it is meant.</summary>
    public GraphicsChoice(int quality) : this(quality, new Dictionary<string, int>())
    {
    }

    public int this[GraphicsPart part] => Changes.TryGetValue(part.Id, out int level) ? Math.Clamp(level, 0, part.Names.Length - 1) : Preset(part);

    /// <summary>Whether it is not simply one of the four qualities.</summary>
    public bool IsAdjusted => GraphicsParts.All.Any(part => !part.IsFree && this[part] != Preset(part));

    /// <summary>The level that belongs to the quality.</summary>
    public int Preset(GraphicsPart part) => part == GraphicsParts.Scale && this[GraphicsParts.Upscaling] == 1
        // FSR 1 does nothing at full resolution.
        ? part.Presets[0] : part.Presets[Math.Clamp(Quality, 0, GraphicsParts.Qualities - 1)];

    /// <summary>FSR 2 smooths the edges itself. SMAA as well would only make the picture soft, and MSAA has a setting of its own there.</summary>
    public bool SmoothsItself => this[GraphicsParts.Upscaling] == 2;

    /// <summary>Whether <see cref="GraphicsParts.Wires"/> has an effect.</summary>
    public bool CanSampleWires => SmoothsItself && GraphicsParts.ScaleOf(this[GraphicsParts.Scale]) >= 1;

    /// <summary>With another level. The one of the quality is not kept as a change, so it follows the quality again.</summary>
    public GraphicsChoice With(GraphicsPart part, int level)
    {
        Dictionary<string, int> changes = new(Changes);
        changes.Remove(part.Id);
        if (level != Preset(part))
        {
            changes[part.Id] = level;
        }

        return this with { Changes = changes };
    }

    /// <summary>Another quality takes back what was changed by hand, except for the free parts.</summary>
    public GraphicsChoice WithQuality(int quality) => new(quality, Changes.Where(change => GraphicsParts.All.Any(part => part.IsFree && part.Id == change.Key)).ToDictionary());

    /// <summary>The file with the settings can be edited by hand or come from another version.</summary>
    public GraphicsChoice Repaired()
    {
        var repaired = new GraphicsChoice(Math.Clamp(Quality, 0, GraphicsParts.Qualities - 1));
        return GraphicsParts.All.Where(part => Changes.ContainsKey(part.Id)).Aggregate(repaired, (choice, part) => choice.With(part, this[part]));
    }
}
