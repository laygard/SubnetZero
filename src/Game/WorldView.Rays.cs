using System.Collections.Generic;
using System.Linq;
using Godot;
using SubnetZero.Core;

namespace SubnetZero.Game;

/// <summary>Light and mirrors of real rays, see <see cref="RayLight"/>.</summary>
public sealed partial class WorldView
{
    /// <summary>In pictures after another sky was hung up. The engine needs a few for it.</summary>
    private const int SkyTime = 4;

    /// <summary>What even the darkest corner gets of the light outside. Nobody may be hidden better than at other settings.</summary>
    private const float LeastLight = 0.1f;

    /// <summary>In the dark and in rooms there is more of it: everybody without rays has the same light everywhere there.</summary>
    private const float LeastLightInside = 0.4f;

    /// <summary>See <see cref="RayLight.Least"/>. Dark walls throw back so little that nobody would be seen in front of them.</summary>
    private const float DarkestInside = 0.75f;
    private const float DarkestOutside = 0.45f;

    /// <summary>See <see cref="RayLight.Strength"/>. By day outside, at night, and in maps without any outside. Measured so that a picture is as bright as without rays.</summary>
    private const float DayStrength = 2.9f;
    private static readonly float m_NightStrength = Tried("--ray-night", 1.2f);
    private static readonly float m_InsideStrength = Tried("--ray-inside", 1.8f);

    private static float Tried(string name, float usual) => float.TryParse(AutoTest.Argument(name), System.Globalization.CultureInfo.InvariantCulture, out float number) ? number : usual;

    /// <summary>How much of the light outside the last wall gets that a ray reaches.</summary>
    private const float LastWallLight = 0.4f;

    /// <summary>In rooms and at night lamps shine from many more walls than rays can find.</summary>
    private const float LastWallLightInside = 0.8f;

    /// <summary>And how much of the light of the sun, which by then was thrown back several times. After the first wall it is less, or "normal" would be brighter than "fine".</summary>
    private const float LastWallSun = 0.12f;
    private const float LastWallSunFine = 0.5f;

    /// <summary>Stronger than real, as only the first walls are followed. Otherwise nobody would be seen in the shade of a sunny street. Rain is not affected.</summary>
    private const float RaySunStrength = 3;

    /// <summary>Furniture, crates and whatever else does not belong to the map itself. Light falls on it and is thrown back, too.</summary>
    public Node? Loose { get; set; }

    private readonly RayLight m_Rays = new();
    private readonly Texture2Drd m_RayLightPicture = new();
    private readonly Texture2Drd m_RayMirrorPicture = new();
    private readonly List<(Rid Picture, int Left)> m_OldRayPictures = [];

    /// <summary>Maps of before. The graphics card may still be busy with the last picture of them.</summary>
    private readonly List<(RayScene Scene, int Left)> m_OldRayScenes = [];
    private Vector2I m_RaySize;
    private Node3D? m_RayMap;
    private Sky? m_RaySky;
    private uint? m_SkyDue;
    private Vector4 m_RayShares;
    private float m_RayEven;

    /// <summary>See <see cref="RayLight.RoughName"/>. Unknown at first, because the number outlives a map.</summary>
    private bool? m_RayRough;

    /// <summary>Whether rays do what the bounced light of the engine does otherwise.</summary>
    private bool HasRays => m_Graphics[GraphicsParts.Rays] > 0 && m_Rays.Prepare();

    /// <summary>
    /// Whether everything of the map is there and can be seen. In a match it comes in over many pictures. Rays that read it before
    /// would never hear of its walls and floors.
    /// </summary>
    private bool m_IsWhole;
    private bool m_KnowsLaterThings;
    private bool m_KnowsLaterThingsWithRays;
    private Node3D? m_LaterThings;
    private ulong m_LaterSince;

    /// <summary>Whether the loose things around are still those of the map before. Rays would take them along.</summary>
    public bool HasOldThings { get; set; }

    private readonly Queue<(MeshInstance3D Node, ulong Since)> m_NewNodes = [];
    private bool m_IsWatching;

    /// <summary>Whatever is hung up from now on gets a program that knows the rays, see <see cref="PlainSurface"/>.</summary>
    private void WatchNodes()
    {
        if (!m_IsWatching)
        {
            m_IsWatching = true;
            GetTree().NodeAdded += Meet;
            foreach (MeshInstance3D node in ModAssets.FindAll<MeshInstance3D>(GetTree().Root))
            {
                m_NewNodes.Enqueue((node, Engine.GetProcessFrames()));
            }
        }

        // Many get their materials only right after they were hung up.
        while (m_NewNodes.TryPeek(out (MeshInstance3D Node, ulong Since) first) && Engine.GetProcessFrames() > first.Since + 2)
        {
            MeshInstance3D node = m_NewNodes.Dequeue().Node;
            if (m_Rays.Scene is RayScene known && GodotObject.IsInstanceValid(node) && ((m_Breaks?.IsAncestorOf(node) ?? false) || (Loose?.IsAncestorOf(node) ?? false)))
            {
                // Only broken walls and loose things add something new.
                known.Take([node], _ => true);
            }

            if (GodotObject.IsInstanceValid(node))
            {
                Adopt(node);
                for (int i = 0; i < (node.Mesh?.GetSurfaceCount() ?? 0); i++)
                {
                    if (node.GetActiveMaterial(i) is BaseMaterial3D material)
                    {
                        PlainSurface.Check(material);
                    }
                }
            }
        }
    }

    private static void Adopt(MeshInstance3D node)
    {
        for (int i = 0; i < (node.Mesh?.GetSurfaceCount() ?? 0); i++)
        {
            if (node.GetActiveMaterial(i) is BaseMaterial3D material)
            {
                PlainSurface.Adopt(material);
            }
        }
    }

    /// <summary>
    /// The graphics card needs long for its programs at the first start, with rays seconds for some weapons. So it gets to know everything
    /// that only appears later while it is hidden, and nobody has to wait in the middle of a fight. Hang it up for a few pictures.
    /// </summary>
    private IEnumerable<LoadStep> HangLaterThings(Node3D hidden)
    {
        foreach (Node3D thing in (m_Assets?.Samples() ?? []).Concat(LooseParts.Samples()).Concat(ShardPile.Samples(m_Assets?.ClearLooks() ?? [])).Concat(SmallSamples()))
        {
            foreach (MeshInstance3D node in ModAssets.FindAll<MeshInstance3D>(thing).Concat(thing is MeshInstance3D self ? [self] : []))
            {
                if (PlainSurface.IsWanted)
                {
                    Adopt(node);
                }
            }

            ShaderPrograms.Keep(thing);
            hidden.AddChild(thing);
            yield return LoadStep.Next;
        }

        (m_KnowsLaterThings, m_KnowsLaterThingsWithRays) = (true, PlainSurface.IsWanted);
    }

    /// <summary>One after the other: what is made but not yet hung up would never be freed if the game closes in between.</summary>
    private IEnumerable<Node3D> SmallSamples()
    {
        Label3D name = PlayerFigure.CreateName();
        name.Text = "0";
        yield return name;
        yield return Effects.Jet(Vector3.Zero, Vector3.Forward);
        yield return Effects.Confetti(Vector3.Zero, Vector3.Up);
        yield return DecorView.CreateDebrisSample();
        yield return MarkerView.CreateSample();
        // The last one is the dot of a sight.
        foreach (StandardMaterial3D material in new[] { m_TracerMaterial, m_SparkMaterial, LineMaterial(Colors.White), new StandardMaterial3D(), new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded } })
        {
            yield return new MeshInstance3D { Mesh = new BoxMesh { Size = Vector3.One * 0.004f }, MaterialOverride = material };
        }
    }

    /// <summary>Whether <see cref="HangLaterThings"/> still has something to do.</summary>
    private bool HasLaterThings => HasEverything && (!m_KnowsLaterThings || (WantsRays && !m_KnowsLaterThingsWithRays));

    /// <summary>Somebody has switched the rays on in the middle of a match. Then the picture stops now, while the menu is open, and not in the next fight.</summary>
    private void LearnLaterThings()
    {
        if (m_LaterThings is not null && Engine.GetProcessFrames() > m_LaterSince + 3)
        {
            m_LaterThings.QueueFree();
            m_LaterThings = null;
        }

        if (HasLaterThings && m_IsWhole && !HasOldThings && !GetViewport().Disable3D)
        {
            m_LaterSince = Engine.GetProcessFrames();
            AddChild(m_LaterThings = new Node3D { Visible = false });
            foreach (LoadStep _ in HangLaterThings(m_LaterThings))
            {
                // All at once
            }
        }
    }

    private void Meet(Node node)
    {
        if (node is MeshInstance3D shown)
        {
            // Before its first picture, which would need the program of the engine otherwise.
            Adopt(shown);
            m_NewNodes.Enqueue((shown, Engine.GetProcessFrames()));
        }
    }

    /// <summary>Before any file is read: the programs of the usual materials, or the main thread waits for them as soon as a model is there.</summary>
    public IEnumerable<LoadStep> LearnRays() => HasRays && PlainSurface.IsNew ? WarmUp.Learn(PlainSurface.Prepare()) : [];

    private void PrepareRays()
    {
        if (HasRays)
        {
            PlainSurface.IsWanted = true;
            // While a map is loading somebody waits for it, see LearnRays.
            if (m_IsWhole)
            {
                PlainSurface.Prepare();
            }
        }
    }

    private void UpdateRays(float delta)
    {
        for (int i = m_OldRayPictures.Count - 1; i >= 0; i--)
        {
            (Rid picture, int left) = m_OldRayPictures[i];
            if (left > 0)
            {
                m_OldRayPictures[i] = (picture, left - 1);
                continue;
            }

            RenderingServer.GetRenderingDevice().FreeRid(picture);
            m_OldRayPictures.RemoveAt(i);
        }

        ForgetOldScenes();
        if (m_IsWatching)
        {
            WatchNodes();
        }

        bool isOn = m_Environment is not null && HasRays;
        if (!isOn)
        {
            if (m_RaySize != default)
            {
                PutRaysAway();
            }

            ShareRays(default);
            UpdateLensRays();
            return;
        }

        WatchNodes();
        LearnLaterThings();
        FollowMap(delta);
        m_Rays.IsHeld = !m_IsWhole || HasOldThings || GetViewport().Disable3D || m_Rays.Scene is not { IsReady: true };
        if (m_Rays.IsHeld)
        {
            m_Rays.Restart();
        }

        FollowSky();
        Vector2I size = (Vector2I)((Vector2)GetViewport().GetVisibleRect().Size * GetViewport().Scaling3DScale);
        if (GetViewport() is Window window)
        {
            size = (Vector2I)((Vector2)window.Size * window.Scaling3DScale);
        }

        if (size != m_RaySize && size.X > 0 && size.Y > 0)
        {
            ReplaceRayPictures(size);
        }

        MapLight light = LightOfNow;
        Color sun = m_Sun.LightColor.SrgbToLinear() * m_Sun.LightEnergy, even = m_Environment!.AmbientLightColor.SrgbToLinear();
        float energy = m_Environment.AmbientLightEnergy, share = m_Environment.AmbientLightSkyContribution;
        Color mean = (even * (1 - share) + (m_SkyMean * share)) * energy;
        m_Rays.SunWay = m_Sun.GlobalBasis.Z;
        m_Rays.SunLight = m_Sun.Visible ? sun : Colors.Black;
        m_Rays.EvenLight = even * (1 - share) * energy;
        m_Rays.SkyLight = share * energy;
        m_Rays.Bounces = m_Graphics[GraphicsParts.Rays] > 1 ? 2 : 1;
        bool isInside = m_GameMap?.Light.Indoors == true;
        if (m_RayEven != mean.Luminance)
        {
            m_RayEven = mean.Luminance;
            RenderingServer.GlobalShaderParameterSet(RayLight.EvenName, Mathf.Max(m_RayEven, 0.01f));
        }

        if (m_RayRough != isInside)
        {
            m_RayRough = isInside;
            RenderingServer.GlobalShaderParameterSet(RayLight.RoughName, isInside ? 1.0f : 0.0f);
        }

        m_Rays.MeanLight = (mean * (isInside || m_IsNight ? LastWallLightInside : LastWallLight)) + (m_Rays.SunLight * (m_Rays.Bounces > 1 ? LastWallSunFine : LastWallSun));
        m_Rays.SunLight *= m_IsNight ? 1 : RaySunStrength;
        m_Rays.Strength = isInside ? m_InsideStrength : m_IsNight ? m_NightStrength : DayStrength;
        m_Rays.Least = mean * (isInside || m_IsNight ? DarkestInside : DarkestOutside);
        ListLamps();
        m_Rays.Coarseness = GetViewport().MeshLodThreshold;
        m_Rays.HasMirrors = m_Graphics[GraphicsParts.RayMirrors] > 0;
        if (!m_Rays.Enabled)
        {
            m_Rays.Restart();
            m_Rays.Enabled = m_Rays.Memory.Enabled = true;
        }

        ShareRays(m_Rays.HasResult && m_KnowsSky ? new Vector4(m_RaySize.X, m_RaySize.Y, 1 - (isInside || m_IsNight ? LeastLightInside : LeastLight), m_Rays.HasMirrors ? 1 : 0) : default);
        UpdateLensRays();
    }

    /// <summary>All lamps that shine now. Near ones may share their light with an area, but walls throw back all of it.</summary>
    private void ListLamps()
    {
        m_Rays.Lamps.Clear();
        for (int i = 0; i < m_RoomLamps.Count; i++)
        {
            Add(m_RoomLamps[i], m_LampEnergies[i]);
        }

        if (m_TorchBounce is { Visible: true })
        {
            Add(m_TorchBounce, m_TorchBounce.LightEnergy);
        }

        if (m_IsNight && !m_IsDark && m_NightThings is not null)
        {
            foreach (OmniLight3D lamp in m_NightLamps)
            {
                Add(lamp, lamp.LightEnergy);
            }
        }

        void Add(OmniLight3D lamp, float energy)
        {
            Color light = lamp.LightColor.SrgbToLinear() * energy;
            m_Rays.Lamps.Add(new RayLight.Lamp(lamp.GlobalPosition, lamp.OmniRange, new Vector3(light.R, light.G, light.B), lamp.OmniAttenuation));
        }
    }

    private Color m_SkyMean = Colors.White;
    private bool m_KnowsSky;

    /// <summary>Whether the picture has light of rays by now. Reading the map takes a while.</summary>
    public bool ShowsRays => m_RayShares.Z > 0;

    /// <summary>Whether the graphics card has the shape of the whole map.</summary>
    public bool KnowsRayMap => m_Rays.Scene is { IsReady: true };

    /// <summary>What rays should meet and do not know, for tests. Null if there are none.</summary>
    public string? MissingForRays()
    {
        if (!WantsRays)
        {
            return null;
        }

        if (m_Rays.Scene is not { IsReady: true } scene)
        {
            return "the rays know nothing of the map";
        }

        // A wall that has just broken is told about in a moment.
        HashSet<MeshInstance3D> soon = [.. m_NewNodes.Select(fresh => fresh.Node)];
        List<MeshInstance3D> missing = [.. MapForRays().Where(node => node.IsVisibleInTree() && !soon.Contains(node) && scene.Misses(node))];
        int triangles = scene.StillTriangles;
        GD.Print($"The rays know {triangles} triangles that stay and {scene.Pieces} things.");
        return missing.Count > 0 ? $"{missing.Count} parts of the map, such as {missing[0].GetPath()} of {missing[0].GetParent().GetType().Name}" : triangles < 100 ? $"walls and floors, there are only {triangles} triangles" : null;
    }

    /// <summary>Whether it should have some.</summary>
    public bool WantsRays => m_Environment is not null && HasRays;

    private void ShareRays(Vector4 shares)
    {
        if (m_RayShares != shares)
        {
            m_RayShares = shares;
            RenderingServer.GlobalShaderParameterSet(RayLight.SizeName, shares);
            SetBouncedLight();
            LeaveToRays();
        }
    }

    /// <summary>What the engine guesses from the picture is part of the rays: light from close by, dark corners and mirrors.</summary>
    private void LeaveToRays()
    {
        bool isOn = m_RayShares.Z > 0;
        m_Environment!.SsaoEnabled = !isOn && m_Graphics[GraphicsParts.Corners] > 0;
        m_Environment.SsilEnabled = !isOn && m_Graphics[GraphicsParts.NearLight] > 0;
        m_Environment.SsrEnabled = m_RayShares.W <= 0 && m_Graphics[GraphicsParts.Reflections] > 0;
    }

    /// <summary>Glass lets light through, whole or broken. Whole sheets are drawn all at once anyway and cannot be found here.</summary>
    private IEnumerable<MeshInstance3D> MapForRays() => ModAssets.FindAll<MeshInstance3D>(m_Map!).Where(node => m_Glass?.IsAncestorOf(node) != true);

    private void FollowMap(float delta)
    {
        if (m_RayMap != m_Map)
        {
            m_RayMap = m_Map;
            LeaveRayScene();
        }

        if (!m_IsWhole || HasOldThings)
        {
            return;
        }

        if (m_Rays.Scene is null)
        {
            m_Rays.Scene = new RayScene(RenderingServer.GetRenderingDevice(), m_Rays.Hit);
            HashSet<Node> walls = m_MapModel is null ? [] : [.. m_MapModel.Walls.Rings.Cast<Node>().Where(ring => ring is not null)];
            m_Rays.Scene.Take(MapForRays(), node => node.GIMode != GeometryInstance3D.GIModeEnum.Static || node == m_Flood || walls.Contains(node) || (m_Breaks?.IsAncestorOf(node) ?? false) || (m_Things?.IsAncestorOf(node) ?? false));
            if (Loose is not null)
            {
                m_Rays.Scene.Take(ModAssets.FindAll<MeshInstance3D>(Loose), _ => true);
            }
        }

        m_Rays.Scene.Step(m_Figures.Values.Where(figure => figure.Visible).Select(figure => (figure.GlobalPosition, 1.8f)), delta);
    }

    private void FollowSky()
    {
        if (m_RaySky != m_Environment!.Sky)
        {
            m_RaySky = m_Environment.Sky;
            m_SkyDue = m_Rays.Pictures + SkyTime;
        }

        if (m_SkyDue is not uint due || m_RaySky is null || m_Rays.Pictures < due)
        {
            return;
        }

        if (RenderingServer.SkyBakePanorama(m_RaySky.GetRid(), 1, false, new Vector2I(128, 64)) is not Image picture)
        {
            m_SkyDue = m_Rays.Pictures + SkyTime;
            return;
        }

        m_SkyDue = null;
        m_KnowsSky = true;

        m_Rays.SetSky(picture);
        var small = (Image)picture.Duplicate();
        small.Resize(1, 1, Image.Interpolation.Trilinear);
        m_SkyMean = small.GetPixel(0, 0);
    }

    /// <summary>Until somebody wants rays again, their memory on the graphics card belongs to everything else.</summary>
    private void PutRaysAway()
    {
        RenderingServer.GlobalShaderParameterSet(RayLight.SizeName, default(Vector4));
        LeaveRayPictures();
        (m_RayLightPicture.TextureRdRid, m_RayMirrorPicture.TextureRdRid) = (default, default);
        (m_RaySize, m_RayMap) = (default, null);
        PutLensRaysAway();
        LeaveRayScene();
        m_Rays.Rest();
    }

    /// <summary>From now on no ray is sent into it, and a moment later it is gone.</summary>
    private void LeaveRayScene()
    {
        m_Rays.IsHeld = true;
        if (m_Rays.Scene is RayScene old)
        {
            m_OldRayScenes.Add((old, 4));
            m_Rays.Scene = null;
        }
    }

    private void ForgetOldScenes()
    {
        for (int i = m_OldRayScenes.Count - 1; i >= 0; i--)
        {
            (RayScene scene, int left) = m_OldRayScenes[i];
            if (left > 0)
            {
                m_OldRayScenes[i] = (scene, left - 1);
                continue;
            }

            scene.Release();
            m_OldRayScenes.RemoveAt(i);
        }
    }

    /// <summary>The last pictures may still be read for a moment.</summary>
    private void LeaveRayPictures()
    {
        foreach (Rid old in (Rid[])[m_Rays.Results.Light, m_Rays.Results.Mirror])
        {
            if (old.IsValid)
            {
                m_OldRayPictures.Add((old, 3));
            }
        }
    }

    private void ReplaceRayPictures(Vector2I size)
    {
        LeaveRayPictures();
        m_RaySize = size;
        m_Rays.Restart();
        m_Rays.Results = (m_Rays.CreateResult(size), m_Rays.CreateResult(size));
        (m_RayLightPicture.TextureRdRid, m_RayMirrorPicture.TextureRdRid) = m_Rays.Results;
        RenderingServer.GlobalShaderParameterSet(RayLight.LightName, m_RayLightPicture);
        RenderingServer.GlobalShaderParameterSet(RayLight.MirrorName, m_RayMirrorPicture);
    }

    private void ReleaseRays()
    {
        ReleaseLensRays();
        (Rid light, Rid mirror) = m_Rays.Results;
        m_OldRayScenes.ForEach(old => old.Scene.Release());
        m_OldRayScenes.Clear();
        m_Rays.Release();
        if (m_IsWatching)
        {
            m_IsWatching = false;
            GetTree().NodeAdded -= Meet;
        }

        if (m_RaySize != default)
        {
            RenderingServer.GlobalShaderParameterSet(RayLight.SizeName, default(Vector4));
            (m_RayLightPicture.TextureRdRid, m_RayMirrorPicture.TextureRdRid) = (default, default);
            m_OldRayPictures.AddRange([(light, 0), (mirror, 0)]);
        }

        foreach ((Rid old, _) in m_OldRayPictures)
        {
            RenderingServer.GetRenderingDevice().FreeRid(old);
        }

        m_OldRayPictures.Clear();
        m_RaySize = default;
    }
}
