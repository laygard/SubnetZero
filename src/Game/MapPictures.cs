using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using Godot;
using SubnetZero.Core;

namespace SubnetZero.Game;

/// <summary>Maps from above, calculated once when they are needed for the first time.</summary>
public sealed class MapPicture
{
    private const string SitePrefix = "site_";

    private static readonly ConditionalWeakTable<GameMap, MapPicture> m_All = [];

    private readonly Dictionary<float, MapPicture> m_Storeys = [];

    private MapPicture(GameMap map, float? floor)
    {
        Plan = MapPlan.Create(map, floor);
        Texture = ImageTexture.CreateFromImage(Image.CreateFromData(Plan.Width, Plan.Height, false, Image.Format.Rgba8, Plan.Paint()));
        Sites = map.Zones.Where(zone => zone.Name.StartsWith(SitePrefix, StringComparison.Ordinal))
            .Select(zone => (zone.Name[SitePrefix.Length..].ToUpperInvariant(), (zone.Bounds.Min + zone.Bounds.Max) / 2)).ToList();
    }

    public MapPlan Plan { get; }
    public Texture2D Texture { get; }

    /// <summary>Places that matter for the mode, with the letter painted on them in the map.</summary>
    public IReadOnlyList<(string Letter, System.Numerics.Vector3 Position)> Sites { get; }

    public static MapPicture Of(GameMap map) => m_All.GetValue(map.Original, key => new MapPicture(key, null));

    /// <summary>The plan of the storey somebody at this height is on.</summary>
    public static MapPicture Of(GameMap map, float height)
    {
        MapPicture picture = Of(map);
        if (map.FloorAt(height) is not float floor)
        {
            return picture;
        }

        if (!picture.m_Storeys.TryGetValue(floor, out MapPicture? storey))
        {
            picture.m_Storeys[floor] = storey = new MapPicture(map.Original, floor);
        }

        return storey;
    }
}

/// <summary>A whole map with its starting points, for the selection in the menus.</summary>
public sealed partial class MapPlanView : Control
{
    private const float LetterSize = 26;

    private readonly GameMap m_Map;

    public MapPlanView(GameMap map)
    {
        m_Map = map;
        MouseFilter = MouseFilterEnum.Ignore;
        TextureFilter = TextureFilterEnum.Linear;
    }

    /// <summary>Most modes do not use the places A and B.</summary>
    public bool ShowsSites { get; set; } = true;

    public override void _Draw()
    {
        MapPicture picture = MapPicture.Of(m_Map);
        Vector2 size = picture.Texture.GetSize();
        float scale = Mathf.Min(Size.X / size.X, Size.Y / size.Y);
        Vector2 corner = (Size - (size * scale)) / 2;
        DrawTextureRect(picture.Texture, new Rect2(corner, size * scale), false);
        Vector2 At(System.Numerics.Vector3 position) => corner + (new Vector2(picture.Plan.ToPixel(position).X, picture.Plan.ToPixel(position).Y) * scale);
        foreach (SpawnPoint spawn in m_Map.Spawns)
        {
            // The side of a starting point is part of the map. Which team it belongs to changes during a match.
            Color color = spawn.Group switch { "attack" => HudTheme.TeamColor(2), "defend" => HudTheme.TeamColor(1), _ => HudTheme.Accent };
            DrawCircle(At(spawn.Position), 3, color);
        }

        foreach ((string letter, System.Numerics.Vector3 position) in ShowsSites ? picture.Sites : [])
        {
            Vector2 place = At(position);
            DrawCircle(place, LetterSize * 0.7f, new Color(0.04f, 0.05f, 0.06f, 0.85f));
            DrawString(HudTheme.Font, place + new Vector2(-LetterSize, LetterSize * 0.36f), letter, HorizontalAlignment.Center, LetterSize * 2, (int)LetterSize, HudTheme.Accent);
        }
    }
}
